// SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics;
using System.Globalization;
using Economicon.Content;
using Economicon.Core;
using Economicon.Sim;
using NUnit.Framework;

namespace Economicon.Audio.Tests;

/// <summary>
/// The volume buses a load builds out of a pack's defs: the one tree every sound plays under, what a pack is
/// told when it writes a bus nothing holds or a bus under itself, and the volume and mute a game sets on a
/// bus while sound is playing (work/engine-audio/progress.md, T3).
/// </summary>
internal sealed class BusTests
{
    private const int VoiceLimit = 4;

    // Longer than a bus call takes on the busiest machine, and only reached by one that waited on the
    // device's own thread: a passing test never comes near it.
    private const int NeverWaitsThisLongMilliseconds = 2_000;

    private const string Master = "economicon.audio:master";
    private const string Music = "economicon.audio:music";
    private const string Effects = "economicon.audio:effects";

    private const string ThunderFile = "audio/base/thunder.wav";

    private static readonly NamespacedId Thunder = new("base:thunder");

    // Eight stereo frames climbing by an eighth, so a test can name the frame a voice has got to: every one
    // of these values is a number both sixteen-bit PCM and float hold exactly.
    private static readonly short[] RampFrames =
        [0, 0, 4_096, 4_096, 8_192, 8_192, 12_288, 12_288, 16_384, 16_384, 20_480, 20_480, 24_576, 24_576, 28_672, 28_672];

    // The ramp's third and fourth frames at half gain, which is what a bus set to half plays them at.
    private static readonly float[] TheThirdAndFourthFramesAtHalf = [0.125f, 0.125f, 0.1875f, 0.1875f];

    // The ramp's fifth and sixth frames, which a voice reaches by playing on through two muted ones.
    private static readonly float[] TheFifthAndSixthFrames = [0.5f, 0.5f, 0.625f, 0.625f];

    // What a muted bus leaves behind.
    private static readonly float[] TwoFramesOfSilence = [0f, 0f, 0f, 0f];

    private AudioPacks _packs = null!;

    // The pack set a test left open, so the files a sound was read out of outlive the call that played it.
    private PackSet? _opened;

    [SetUp]
    public void WriteThePacks() => _packs = new AudioPacks();

    [TearDown]
    public void RemoveThePacks()
    {
        _opened?.Dispose();
        _opened = null;
        _packs.Dispose();
    }

    [Test]
    public void Load_OfTheEnginesOwnAudioPack_HoldsMasterWithMusicAndEffectsUnderIt()
    {
        using var packs = PackSet.Open([AudioPacks.TheEnginesOwn]);
        var mixer = new Mixer(VoiceLimit);

        var load = Load(packs, mixer);

        Assert.Multiple(() =>
        {
            Assert.That(load.Ok, Is.True, Faults(load));
            Assert.That(mixer.Buses.Count, Is.EqualTo(3));
            Assert.That(mixer.Buses.Find(new NamespacedId(Master)).Exists, Is.True);
            Assert.That(mixer.Buses.Find(new NamespacedId(Music)).Exists, Is.True);
            Assert.That(mixer.Buses.Find(new NamespacedId(Effects)).Exists, Is.True);
        });
    }

    [Test]
    public void Find_ForAnIdNoPackHoldsABusFor_GivesNoBus()
    {
        using var packs = PackSet.Open([AudioPacks.TheEnginesOwn]);
        var mixer = new Mixer(VoiceLimit);
        Load(packs, mixer);

        var bus = mixer.Buses.Find(new NamespacedId("economicon.audio:voices"));

        Assert.That(bus.Exists, Is.False);
    }

    [Test]
    public void SetVolume_OnTheBusAVoiceIsPlayingUnder_ChangesTheSamplesRenderedNext()
    {
        var mixer = Playing(Music, out var buses);
        var mixed = new float[4];

        mixer.Render(mixed);
        buses.SetVolume(buses.Find(new NamespacedId(Music)), 0.5f);
        mixer.Render(mixed);

        Assert.That(mixed, Is.EqualTo(TheThirdAndFourthFramesAtHalf).AsCollection,
            "the third and fourth frames of the ramp, each at half");
    }

    [Test]
    public void SetVolume_OnTheBusThatAVoicesOwnBusFeeds_ChangesTheSamplesRenderedNext()
    {
        var mixer = Playing(Music, out var buses);
        var mixed = new float[4];

        mixer.Render(mixed);
        buses.SetVolume(buses.Find(new NamespacedId(Master)), 0.5f);
        mixer.Render(mixed);

        Assert.That(mixed, Is.EqualTo(TheThirdAndFourthFramesAtHalf).AsCollection,
            "music feeds master, so master's volume reaches a voice on music");
    }

    [Test]
    public void SetMuted_OnABusAVoiceIsPlayingUnder_SilencesItAndLeavesItPlayingOnWhereItGotTo()
    {
        var mixer = Playing(Music, out var buses);
        var music = buses.Find(new NamespacedId(Music));
        var mixed = new float[4];

        mixer.Render(mixed);
        buses.SetMuted(music, muted: true);
        mixer.Render(mixed);
        var whileMuted = mixed.ToArray();
        buses.SetMuted(music, muted: false);
        mixer.Render(mixed);

        Assert.Multiple(() =>
        {
            Assert.That(whileMuted, Is.EqualTo(TwoFramesOfSilence).AsCollection);
            Assert.That(mixed, Is.EqualTo(TheFifthAndSixthFrames).AsCollection,
                "the fifth and sixth frames: the voice played on through the two frames it was muted for");
            Assert.That(mixer.Playing, Is.EqualTo(1), "muting a bus ends no voice");
        });
    }

    [Test]
    public void SetVolumeAndSetMuted_OnABus_AreWhatTheBusReadsBackAs()
    {
        using var packs = PackSet.Open([AudioPacks.TheEnginesOwn]);
        var mixer = new Mixer(VoiceLimit);
        Load(packs, mixer);
        var music = mixer.Buses.Find(new NamespacedId(Music));

        mixer.Buses.SetVolume(music, 0.25f);
        mixer.Buses.SetMuted(music, muted: true);

        Assert.Multiple(() =>
        {
            Assert.That(mixer.Buses.VolumeOf(music), Is.EqualTo(0.25f));
            Assert.That(mixer.Buses.IsMuted(music), Is.True);
            Assert.That(mixer.Buses.IsMuted(mixer.Buses.Find(new NamespacedId(Effects))), Is.False,
                "muting one bus mutes no other");
        });
    }

    [Test]
    public void SetVolumeAndSetMuted_WhileASoundDevicesCallbackIsInside_ReturnWithoutWaitingOnIt()
    {
        // A bus a player turns down while the device's thread is taking samples: it must not wait on that
        // thread, which it would if the two shared a lock (work/engine-audio/progress.md, T7).
        using var packs = PackSet.Open([AudioPacks.TheEnginesOwn]);
        var mixer = new Mixer(VoiceLimit);
        Load(packs, mixer);
        var music = mixer.Buses.Find(new NamespacedId(Music));
        using var device = new TestSoundDevice();
        device.Play(mixer);
        device.LetTheCallbackGo.Reset();
        var inTheCallback = Task.Run(() => device.TheCallback(new float[Mixer.Channels]));
        Assert.That(device.TheCallbackIsIn.Wait(NeverWaitsThisLongMilliseconds), Is.True);

        var watch = Stopwatch.StartNew();
        mixer.Buses.SetVolume(music, 0.25f);
        mixer.Buses.SetMuted(music, muted: true);
        watch.Stop();

        device.LetTheCallbackGo.Set();
        Assert.That(inTheCallback.Wait(NeverWaitsThisLongMilliseconds), Is.True);
        Assert.Multiple(() =>
        {
            Assert.That(watch.ElapsedMilliseconds, Is.LessThan(NeverWaitsThisLongMilliseconds));
            Assert.That(mixer.Buses.VolumeOf(music), Is.EqualTo(0.25f));
            Assert.That(mixer.Buses.IsMuted(music), Is.True);
        });
    }

    [TestCase(-0.5f)]
    [TestCase(1.5f)]
    public void SetVolume_OutsideTheRangeABusTakes_IsRefusedWithAMessageNamingTheBus(float volume)
    {
        using var packs = PackSet.Open([AudioPacks.TheEnginesOwn]);
        var mixer = new Mixer(VoiceLimit);
        Load(packs, mixer);
        var music = mixer.Buses.Find(new NamespacedId(Music));

        var refused = Assert.Throws<ArgumentOutOfRangeException>(() => mixer.Buses.SetVolume(music, volume));

        Assert.Multiple(() =>
        {
            Assert.That(refused.Message, Does.Contain(Music));
            Assert.That(mixer.Buses.VolumeOf(music), Is.EqualTo(1f), "the bus is left at the volume it had");
        });
    }

    [Test]
    public void Load_WhenABusFeedsOneNoPackHoldsABusFor_FaultsNamingTheBusAndTheOneItNames()
    {
        var fault = OneFault(AudioDefs.File(
            AudioDefs.Bus("base:master"),
            AudioDefs.Bus("base:music", feeds: "base:nothing")));

        Assert.Multiple(() =>
        {
            Assert.That(fault.Kind, Is.EqualTo(ContentErrorKind.FieldOutOfRange));
            Assert.That(fault.Ids, Is.EqualTo(TheFeedsFieldOf("base:music")).AsCollection);
            Assert.That(fault.Message, Does.Contain("base:music").And.Contain("base:nothing"));
        });
    }

    [Test]
    public void Load_WhenTwoBusesFeedEachOther_FaultsNamingEachOfThem()
    {
        var faults = Faults(AudioDefs.File(
            AudioDefs.Bus("base:master"),
            AudioDefs.Bus("base:music", feeds: "base:effects"),
            AudioDefs.Bus("base:effects", feeds: "base:music")));

        Assert.Multiple(() =>
        {
            Assert.That(faults, Has.Length.EqualTo(2));
            Assert.That(faults[0].Message, Does.Contain("base:music").And.Contain("base:effects"));
            Assert.That(faults[1].Message, Does.Contain("base:effects").And.Contain("base:music"));
        });
    }

    [Test]
    public void Load_WhenABusFeedsItself_FaultsNamingIt()
    {
        var fault = OneFault(AudioDefs.File(
            AudioDefs.Bus("base:master"),
            AudioDefs.Bus("base:music", feeds: "base:music")));

        Assert.Multiple(() =>
        {
            Assert.That(fault.Kind, Is.EqualTo(ContentErrorKind.FieldOutOfRange));
            Assert.That(fault.Ids, Is.EqualTo(TheFeedsFieldOf("base:music")).AsCollection);
            Assert.That(fault.Message, Does.Contain("base:music"));
        });
    }

    [Test]
    public void Load_WithASecondBusThatFeedsNoOther_FaultsNamingTheBusThatAlreadyFeedsNone()
    {
        var fault = OneFault(AudioDefs.File(
            AudioDefs.Bus("base:master"),
            AudioDefs.Bus("base:somewhere-else")));

        Assert.Multiple(() =>
        {
            Assert.That(fault.Kind, Is.EqualTo(ContentErrorKind.FieldOutOfRange));
            Assert.That(fault.Ids, Is.EqualTo(TheFeedsFieldOf("base:somewhere-else")).AsCollection);
            Assert.That(fault.Message, Does.Contain("base:somewhere-else").And.Contain("base:master"));
        });
    }

    [Test]
    public void Load_WhenABusIsNestedDeeperThanTheEngineAllows_FaultsNamingTheOneTooDeep()
    {
        var defs = new string[Buses.DeepestNesting + 2];
        defs[0] = AudioDefs.Bus("base:bus-0");
        for (var bus = 1; bus < defs.Length; bus++)
        {
            defs[bus] = AudioDefs.Bus($"base:bus-{bus}", feeds: $"base:bus-{bus - 1}");
        }

        var fault = OneFault(AudioDefs.File(defs));

        Assert.Multiple(() =>
        {
            Assert.That(fault.Kind, Is.EqualTo(ContentErrorKind.FieldOutOfRange));
            Assert.That(fault.Message, Does.Contain($"base:bus-{Buses.DeepestNesting + 1}"));
            Assert.That(fault.Message, Does.Contain(Buses.DeepestNesting.ToString(CultureInfo.InvariantCulture)));
        });
    }

    [TestCase("1.5")]
    [TestCase("-0.5")]
    public void Load_WhenABusVolumeIsOutsideTheRangeTheMixerTakes_FaultsNamingTheBusAndTheField(string volume)
    {
        var fault = OneFault(AudioDefs.File(AudioDefs.Bus("base:master", volume: volume)));

        Assert.Multiple(() =>
        {
            Assert.That(fault.Kind, Is.EqualTo(ContentErrorKind.FieldOutOfRange));
            Assert.That(fault.Ids, Is.EqualTo(TheVolumeFieldOfMaster).AsCollection);
            Assert.That(fault.Message, Does.Contain("base:master"));
        });
    }

    [Test]
    public void Load_ThatWasRefused_LeavesNoBusForAnythingToPlayUnder()
    {
        _packs.Write("base", AudioDefs.File(AudioDefs.Bus("base:master", feeds: "base:nothing")));
        using var packs = _packs.Open("base");
        var mixer = new Mixer(VoiceLimit);

        Load(packs, mixer);

        Assert.That(mixer.Buses.Count, Is.Zero, "a half-built tree would play sounds at gains nobody wrote");
    }

    // The def type, the bus and the field a fault about a bus's own volume names.
    private static readonly string[] TheVolumeFieldOfMaster = ["engine:bus", "base:master", "volume"];

    // The def type, the bus and the field a fault about the bus it feeds names.
    private static string[] TheFeedsFieldOf(string bus) => ["engine:bus", bus, "feeds"];

    private static string Faults(ContentLoad load) => string.Join("; ", load.Errors.Select(fault => fault.Message));

    private static ContentLoad Load(PackSet packs, Mixer mixer) =>
        ContentLoad.Of(
            packs,
            ModuleDefTypes.Of(new SoundModule()),
            new RuleValueCatalogue([]),
            new PackSounds(packs.Lookup, mixer).Load);

    // A mixer playing the ramp on the bus named, under the buses the engine's own pack ships.
    private Mixer Playing(string bus, out Buses buses)
    {
        _packs.Write(
            "base",
            AudioDefs.File(AudioDefs.Sound("base:thunder", "thunder.wav", loops: "true", bus: bus)),
            (ThunderFile, WaveFile.Stereo(RampFrames)));
        _opened = _packs.OpenBesideTheEnginesOwn("base");
        var mixer = new Mixer(VoiceLimit);
        var sounds = new PackSounds(_opened.Lookup, mixer);
        var load = ContentLoad.Of(
            _opened,
            ModuleDefTypes.Of(new SoundModule()),
            new RuleValueCatalogue([]),
            sounds.Load);
        Assert.That(load.Ok, Is.True, Faults(load));
        Assert.That(sounds.Play(Thunder).Exists, Is.True);
        buses = mixer.Buses;
        return mixer;
    }

    private ContentError[] Faults(string defs)
    {
        _packs.Write("base", defs);
        using var packs = _packs.Open("base");
        var mixer = new Mixer(VoiceLimit);
        return [.. Load(packs, mixer).Errors];
    }

    private ContentError OneFault(string defs)
    {
        var faults = Faults(defs);
        Assert.That(faults, Has.Length.EqualTo(1), string.Join("; ", faults.Select(fault => fault.Message)));
        return faults[0];
    }
}
