// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;
using Economicon.Core;
using Economicon.Sim;
using NUnit.Framework;

namespace Economicon.Audio.Tests;

/// <summary>
/// Playing a pack's music by ID: the def binds through the content loader like any other, its file is found
/// over the load order the way a sound's is, it plays on the music bus, a later pack replaces it, and
/// whatever a pack ships wrong is reported with the pack, the file and what was wrong
/// (goal.md, *Music streams*; work/engine-audio/progress.md, T6).
/// </summary>
internal sealed class PackMusicTests
{
    private const int VoiceLimit = 4;
    private const int BlockFrames = 512;
    private const string ThemeFile = "audio/base/theme.ogg";
    private const string MusicBus = "economicon.audio:music";

    // The one defs file a test pack holds, which every fault over a def points at.
    private const string DefsPath = "defs/audio.json";

    // The committed pair's worst sample is out by 0.015 (OggVorbisTests); the same room is left here.
    private const float CompressedTolerance = 0.03f;

    // Short enough that a test can render a whole cross-fade in one buffer, long enough to come back to a
    // track part way through one (work/engine-audio/progress.md, T11).
    private const float FadeSeconds = 0.01f;
    private const int FadeFrames = (int)(FadeSeconds * Mixer.SampleRate);

    private static readonly NamespacedId Theme = new("base:theme");
    private static readonly NamespacedId Battle = new("base:battle");
    private static readonly NamespacedId Chase = new("base:chase");
    private static readonly TimeSpan DecodingPatience = TimeSpan.FromSeconds(10);

    private AudioPacks _packs = null!;

    [SetUp]
    public void WriteThePacks() => _packs = new AudioPacks();

    [TearDown]
    public void RemoveThePacks() => _packs.Dispose();

    [Test]
    public void Play_ForATrackOnePackHolds_PlaysThatPacksFileOnTheMusicBus()
    {
        _packs.Write("base", DefsOf(AudioDefs.Music("base:theme", "theme.ogg")), (ThemeFile, Fixture.Bytes("chime.ogg")));
        using var packs = _packs.OpenBesideTheEnginesOwn("base");
        var mixer = new Mixer(VoiceLimit);
        using var music = new PackMusic(packs.Lookup, mixer);
        var load = Load(packs, mixer, music);

        var voice = music.Play(Theme);

        Assert.Multiple(() =>
        {
            Assert.That(load.Ok, Is.True, Faults(load));
            Assert.That(music.Tracks, Is.EqualTo(1));
            Assert.That(voice.Exists, Is.True);
            Assert.That(mixer.PlayingMusic, Is.EqualTo(1));
            Assert.That(mixer.Buses.IdOf(mixer.BusOf(voice)).ToString(), Is.EqualTo(MusicBus));
            Assert.That(mixer.PlayingAt(0).Streams, Is.True);
        });
    }

    [Test]
    public void Play_ForATrackOnePackHolds_MixesTheSamplesOfItsFile()
    {
        _packs.Write("base", DefsOf(AudioDefs.Music("base:theme", "theme.ogg")), (ThemeFile, Fixture.Bytes("chime.ogg")));
        using var packs = _packs.OpenBesideTheEnginesOwn("base");
        var mixer = new Mixer(VoiceLimit);
        using var music = new PackMusic(packs.Lookup, mixer);
        Load(packs, mixer, music);

        var voice = music.Play(Theme);
        Decoded(mixer, BlockFrames);
        var mixed = new float[BlockFrames * Mixer.Channels];
        mixer.Render(mixed);

        // The track is the committed sound in the compressed format, recorded at the mixer's own rate, so
        // what it mixes to is that file's own samples.
        var file = OggVorbis.Read(Fixture.Open("chime.ogg")).Sound.Samples.ToArray();
        Assert.Multiple(() =>
        {
            Assert.That(voice.Exists, Is.True);
            Assert.That(mixed[..32], Is.EqualTo(file[..32]).AsCollection.Within(CompressedTolerance));
            Assert.That(mixed.Any(sample => sample != 0f), Is.True, "the track mixed to silence");
        });
    }

    [Test]
    public void Play_ForATrackALaterPackShipsTheSameFilePathFor_PlaysTheLaterPacksFile()
    {
        _packs.Write("base", DefsOf(AudioDefs.Music("base:theme", "theme.ogg")), (ThemeFile, Fixture.Bytes("chime.ogg")));
        _packs.Write("mod", defs: null, (ThemeFile, Fixture.Bytes("tone-long.ogg")));
        using var packs = _packs.OpenBesideTheEnginesOwn("base", "mod");
        var mixer = new Mixer(VoiceLimit);
        using var music = new PackMusic(packs.Lookup, mixer);
        var load = Load(packs, mixer, music);

        music.Play(Theme);
        Decoded(mixer, BlockFrames);
        var mixed = new float[BlockFrames * Mixer.Channels];
        mixer.Render(mixed);

        // The mod's track is 22,050 Hz where the base pack's is 48,000, and is far too long to be kept
        // whole: a mod replaces a track the same way it replaces any other file of a pack.
        var mod = FirstFramesOf("tone-long.ogg");
        Assert.Multiple(() =>
        {
            Assert.That(load.Ok, Is.True, Faults(load));
            Assert.That(mixed[0], Is.EqualTo(mod[0]).Within(CompressedTolerance));
            Assert.That(mixed[1], Is.EqualTo(mod[1]).Within(CompressedTolerance));
        });
    }

    [Test]
    public void Play_ForATrackAlreadyPlaying_GivesBackTheVoiceItIsOnRatherThanStartingItAgain()
    {
        _packs.Write("base", DefsOf(AudioDefs.Music("base:theme", "theme.ogg")), (ThemeFile, Fixture.Bytes("chime.ogg")));
        using var packs = _packs.OpenBesideTheEnginesOwn("base");
        var mixer = new Mixer(VoiceLimit);
        using var music = new PackMusic(packs.Lookup, mixer);
        Load(packs, mixer, music);

        var first = music.Play(Theme);
        var again = music.Play(Theme);

        Assert.Multiple(() =>
        {
            Assert.That(again, Is.EqualTo(first));
            Assert.That(mixer.PlayingMusic, Is.EqualTo(1));
        });
    }

    [Test]
    public void Play_ForAnIdNoPackHolds_PlaysNothingAndIsRememberedAsARefusal()
    {
        _packs.Write("base", DefsOf(AudioDefs.Music("base:theme", "theme.ogg")), (ThemeFile, Fixture.Bytes("chime.ogg")));
        using var packs = _packs.OpenBesideTheEnginesOwn("base");
        var mixer = new Mixer(VoiceLimit);
        using var music = new PackMusic(packs.Lookup, mixer);
        Load(packs, mixer, music);

        var voice = music.Play(Battle);

        Assert.Multiple(() =>
        {
            Assert.That(voice.Exists, Is.False);
            Assert.That(mixer.Refusals, Is.EqualTo(1));
            Assert.That(mixer.RefusalAt(0).Cause, Is.EqualTo(SoundRefused.UnknownSound));
            Assert.That(mixer.RefusalAt(0).Sound, Is.EqualTo(Battle));
        });
    }

    [Test]
    public void CrossFadeTo_FromOneTrackToAnother_LeavesOnlyTheNewOnePlaying()
    {
        _packs.Write(
            "base",
            DefsOf(AudioDefs.Music("base:theme", "theme.ogg"), AudioDefs.Music("base:battle", "battle.ogg")),
            (ThemeFile, Fixture.Bytes("chime.ogg")),
            ("audio/base/battle.ogg", Fixture.Bytes("chime.ogg")));
        using var packs = _packs.OpenBesideTheEnginesOwn("base");
        var mixer = new Mixer(VoiceLimit);
        using var music = new PackMusic(packs.Lookup, mixer);
        var load = Load(packs, mixer, music);
        var going = music.Play(Theme);

        var coming = music.CrossFadeTo(Battle, seconds: 0.01f);
        Decoded(mixer, BlockFrames);
        var bothPlaying = mixer.PlayingMusic;
        var mixed = new float[BlockFrames * Mixer.Channels];
        mixer.Render(mixed);

        Assert.Multiple(() =>
        {
            Assert.That(load.Ok, Is.True, Faults(load));
            Assert.That(bothPlaying, Is.EqualTo(2), "both tracks did not run through the fade");
            Assert.That(mixer.IsPlaying(going), Is.False, "the old track was still playing after the fade");
            Assert.That(mixer.IsPlaying(coming), Is.True);
            Assert.That(mixer.PlayingMusic, Is.EqualTo(1));
        });
    }

    [Test]
    public void CrossFadeTo_TheTrackAlreadyPlaying_LeavesItWhereItIs()
    {
        _packs.Write("base", DefsOf(AudioDefs.Music("base:theme", "theme.ogg")), (ThemeFile, Fixture.Bytes("chime.ogg")));
        using var packs = _packs.OpenBesideTheEnginesOwn("base");
        var mixer = new Mixer(VoiceLimit);
        using var music = new PackMusic(packs.Lookup, mixer);
        Load(packs, mixer, music);
        var playing = music.Play(Theme);
        Decoded(mixer, BlockFrames);

        var again = music.CrossFadeTo(Theme, seconds: 1f);
        var mixed = new float[Mixer.Channels];
        mixer.Render(mixed);

        var file = OggVorbis.Read(Fixture.Open("chime.ogg")).Sound.Samples.ToArray();
        Assert.Multiple(() =>
        {
            Assert.That(again, Is.EqualTo(playing));
            Assert.That(mixer.PlayingMusic, Is.EqualTo(1));
            Assert.That(
                mixed[0],
                Is.EqualTo(file[0]).Within(CompressedTolerance),
                "the track already playing was faded in again from silence");
        });
    }

    [Test]
    public void CrossFadeTo_BackToATrackStillFadingOut_LeavesItTheOnlyOnePlaying()
    {
        using var packs = LoopingTracks("theme", "battle");
        var mixer = new Mixer(VoiceLimit);
        using var music = new PackMusic(packs.Lookup, mixer);
        var load = Load(packs, mixer, music);
        var first = music.Play(Theme);
        music.CrossFadeTo(Battle, FadeSeconds);
        Rendered(mixer, FadeFrames / 4);

        var back = music.CrossFadeTo(Theme, FadeSeconds);
        Rendered(mixer, FadeFrames * 2);

        Assert.Multiple(() =>
        {
            Assert.That(load.Ok, Is.True, Faults(load));
            Assert.That(back, Is.EqualTo(first), "the track came back on a new voice rather than the one it was on");
            Assert.That(mixer.IsPlaying(first), Is.True, "the track asked for again was left to die");
            Assert.That(mixer.PlayingMusic, Is.EqualTo(1), "a track other than the one asked for was still playing");
        });
    }

    [Test]
    public void CrossFadeTo_RoundThreeTracksAndBackToTheFirst_LeavesItTheOnlyOnePlaying()
    {
        using var packs = LoopingTracks("theme", "battle", "chase");
        var mixer = new Mixer(VoiceLimit);
        using var music = new PackMusic(packs.Lookup, mixer);
        var load = Load(packs, mixer, music);
        var first = music.Play(Theme);
        music.CrossFadeTo(Battle, FadeSeconds);
        Rendered(mixer, FadeFrames / 4);
        music.CrossFadeTo(Chase, FadeSeconds);
        Rendered(mixer, FadeFrames / 4);

        var back = music.CrossFadeTo(Theme, FadeSeconds);
        Rendered(mixer, FadeFrames * 4);

        Assert.Multiple(() =>
        {
            Assert.That(load.Ok, Is.True, Faults(load));
            Assert.That(back, Is.EqualTo(first), "the track came back on a new voice rather than the one it was on");
            Assert.That(mixer.IsPlaying(first), Is.True, "the track the round trip came back to was left to die");
            Assert.That(mixer.PlayingMusic, Is.EqualTo(1), "a track the round trip passed through was still playing");
        });
    }

    [Test]
    public void Play_OfATrackStillFadingOut_LeavesItPlaying()
    {
        using var packs = LoopingTracks("theme", "battle");
        var mixer = new Mixer(VoiceLimit);
        using var music = new PackMusic(packs.Lookup, mixer);
        var load = Load(packs, mixer, music);
        var first = music.Play(Theme);
        music.CrossFadeTo(Battle, FadeSeconds);
        Rendered(mixer, FadeFrames / 2);

        var again = music.Play(Theme);
        Rendered(mixer, FadeFrames * 2);

        Assert.Multiple(() =>
        {
            Assert.That(load.Ok, Is.True, Faults(load));
            Assert.That(again, Is.EqualTo(first), "the track was played on a new voice rather than the one it was on");
            Assert.That(mixer.IsPlaying(first), Is.True, "the track played again was handed back as a dying voice");

            // Play fades nothing out, so the track the cross-fade brought in is still playing beside it.
            Assert.That(mixer.PlayingMusic, Is.EqualTo(2));
        });
    }

    [TestCase("theme.mp3", "is not a .wav or .ogg file", TestName = "Load_OfATrackInAFormatTheEngineDoesNotRead_ReportsTheFile")]
    [TestCase("sub/theme.ogg", "names a folder", TestName = "Load_OfATrackWhoseFileNamesAFolder_ReportsTheFile")]
    public void Load_OfATrackWhoseFileFieldIsWrong_ReportsItAtTheDefsOwnLine(string file, string says)
    {
        _packs.Write("base", DefsOf(AudioDefs.Music("base:theme", file)), (ThemeFile, Fixture.Bytes("chime.ogg")));

        var fault = OneFault();

        Assert.Multiple(() =>
        {
            Assert.That(fault.Message, Does.Contain(says));
            Assert.That(fault.Where.Pack, Is.EqualTo("base"));
            Assert.That(fault.Where.Line, Is.GreaterThan(0), "the fault did not say which line");
        });
    }

    [Test]
    public void Load_OfATrackNoPackHoldsTheFileOf_ReportsThePathItLookedFor()
    {
        _packs.Write("base", DefsOf(AudioDefs.Music("base:theme", "missing.ogg")));

        var fault = OneFault();

        Assert.Multiple(() =>
        {
            Assert.That(fault.Message, Does.Contain("audio/base/missing.ogg"));
            Assert.That(fault.Where.Pack, Is.EqualTo("base"));
        });
    }

    [Test]
    public void Load_OfATrackWhoseFileIsDamaged_ReportsThePackTheFileAndTheTrack()
    {
        var damaged = Fixture.Bytes("chime.ogg");
        Array.Fill(damaged, (byte)0, 400, damaged.Length - 400);
        _packs.Write("base", DefsOf(AudioDefs.Music("base:theme", "theme.ogg")), (ThemeFile, damaged));

        var fault = OneFault();

        Assert.Multiple(() =>
        {
            Assert.That(fault.Kind, Is.EqualTo(ContentErrorKind.FileUnreadable));
            Assert.That(fault.Message, Does.Contain("base:theme").And.Contain(ThemeFile));
            Assert.That(fault.Where.Pack, Is.EqualTo("base"));
        });
    }

    [Test]
    public void Load_OfATrackNamingABusNoPackHolds_ReportsTheBusField()
    {
        _packs.Write(
            "base",
            DefsOf(AudioDefs.Music("base:theme", "theme.ogg", bus: "base:nowhere")),
            (ThemeFile, Fixture.Bytes("chime.ogg")));

        var fault = OneFault();

        Assert.Multiple(() =>
        {
            Assert.That(fault.Message, Does.Contain("base:nowhere"));
            Assert.That(fault.Kind, Is.EqualTo(ContentErrorKind.FieldOutOfRange));
        });
    }

    /// <summary>
    /// A load whose packs hold music and no bus def at all. The music bus is a bus like any other, so each
    /// track is reported for the bus no pack holds, the way a sound naming no known bus is; left out, such a
    /// pack validated clean and then played nothing (adversary round 1, finding 3).
    /// </summary>
    [Test]
    public void Load_OfAPackHoldingMusicAndNoBusDef_ReportsEachTrackForTheBusNoPackHolds()
    {
        _packs.Write(
            "base",
            DefsOf(AudioDefs.Music("base:theme", "theme.ogg"), AudioDefs.Music("base:battle", "battle.ogg")),
            (ThemeFile, Fixture.Bytes("chime.ogg")),
            ("audio/base/battle.ogg", Fixture.Bytes("chime.ogg")));
        using var packs = _packs.Open("base");
        var mixer = new Mixer(VoiceLimit);
        using var music = new PackMusic(packs.Lookup, mixer);

        var load = Load(packs, mixer, music);

        Assert.Multiple(() =>
        {
            Assert.That(music.Tracks, Is.Zero, "a track whose bus no pack holds was opened anyway");
            Assert.That(load.Errors, Has.Length.EqualTo(2), Faults(load));
            Assert.That(load.Errors.Select(fault => fault.Message), Has.All.Contains(MusicBus), Faults(load));
            Assert.That(load.Errors.Select(fault => fault.Kind), Has.All.EqualTo(ContentErrorKind.FieldOutOfRange));
            Assert.That(load.Errors.Select(fault => fault.Where.Pack), Has.All.EqualTo("base"));
            Assert.That(load.Errors.Select(fault => fault.Where.Path), Has.All.EqualTo(DefsPath));
            Assert.That(load.Errors.Select(fault => fault.Where.Line), Has.All.Positive);
            Assert.That(
                load.Errors.Select(fault => fault.Message),
                Has.One.Contains("base:theme").And.One.Contains("base:battle"),
                "each track is named by its own fault");
        });
    }

    /// <summary>
    /// The other half: a pack whose bus defs are themselves wrong leaves no tree, and the tracks are not
    /// blamed for a mistake the buses made, however many of them name no bus of their own.
    /// </summary>
    [Test]
    public void Load_OfAPackWhoseBusDefsAreWrong_ReportsThoseAndNotTheTracks()
    {
        _packs.Write(
            "base",
            DefsOf(
                AudioDefs.Bus("base:master"),
                AudioDefs.Bus("base:effects", feeds: "base:nowhere"),
                AudioDefs.Music("base:theme", "theme.ogg")),
            (ThemeFile, Fixture.Bytes("chime.ogg")));
        using var packs = _packs.Open("base");
        var mixer = new Mixer(VoiceLimit);
        using var music = new PackMusic(packs.Lookup, mixer);

        var load = Load(packs, mixer, music);

        Assert.Multiple(() =>
        {
            Assert.That(load.Errors, Has.Length.EqualTo(1), Faults(load));
            Assert.That(load.Errors[0].Message, Does.Contain("base:nowhere"));
            Assert.That(load.Errors[0].Message, Does.Not.Contain("base:theme"));
            Assert.That(music.Tracks, Is.Zero);
        });
    }

    [Test]
    public void Load_OverAPackLoadedAgain_ClosesTheTracksTheFirstLoadOpened()
    {
        _packs.Write("base", DefsOf(AudioDefs.Music("base:theme", "theme.ogg")), (ThemeFile, Fixture.Bytes("chime.ogg")));
        using var packs = _packs.OpenBesideTheEnginesOwn("base");
        var mixer = new Mixer(VoiceLimit);
        using var music = new PackMusic(packs.Lookup, mixer);
        Load(packs, mixer, music);
        music.Play(Theme);

        var load = Load(packs, mixer, music);

        Assert.Multiple(() =>
        {
            Assert.That(load.Ok, Is.True, Faults(load));
            Assert.That(music.Tracks, Is.EqualTo(1), "the load did not open the track again");
            Assert.That(mixer.PlayingMusic, Is.Zero, "a voice was left playing a track that had been closed");
        });
    }

    // Waits until every playing track has decoded enough to mix a block, which is what a test does where a
    // device would simply play what is there.
    private static void Decoded(Mixer mixer, int frames)
    {
        Assert.That(
            SpinWait.SpinUntil(
                () =>
                {
                    for (var at = mixer.Playing - mixer.PlayingMusic; at < mixer.Playing; at++)
                    {
                        if (mixer.PlayingAt(at).Ahead < frames)
                        {
                            return false;
                        }
                    }

                    return true;
                },
                DecodingPatience),
            Is.True,
            $"a decoder gave fewer than {frames} frames in time");
    }

    // Renders <paramref name="frames"/> frames of whatever is playing, waiting for each track's decoder as a
    // device playing in real time would.
    private static void Rendered(Mixer mixer, int frames)
    {
        Decoded(mixer, frames);
        mixer.Render(new float[frames * Mixer.Channels]);
    }

    private static float[] FirstFramesOf(string file)
    {
        using var blocks = OggVorbisBlocks.Open(Fixture.Open(file)).Blocks!;
        var first = new float[64 * Mixer.Channels];
        blocks.Read(first);
        return first;
    }

    private static string DefsOf(params string[] defs) => AudioDefs.File(defs);

    private static string Faults(ContentLoad load) => string.Join("; ", load.Errors.Select(fault => fault.Message));

    private static ContentLoad Load(PackSet packs, Mixer mixer, PackMusic music)
    {
        var sounds = new PackSounds(packs.Lookup, mixer);
        return ContentLoad.Of(
            packs,
            ModuleDefTypes.Of(new SoundModule()),
            new RuleValueCatalogue([]),
            (defs, faults) =>
            {
                sounds.Load(defs, faults);
                music.Load(defs, faults);
            });
    }

    // One pack of looping tracks, one per name, every one the committed chime: a looping track never plays
    // out, so a test can render as far past a cross-fade as it likes.
    private PackSet LoopingTracks(params string[] names)
    {
        _packs.Write(
            "base",
            DefsOf([.. names.Select(name => AudioDefs.Music($"base:{name}", $"{name}.ogg", loops: "true"))]),
            [.. names.Select(name => ($"audio/base/{name}.ogg", Fixture.Bytes("chime.ogg")))]);
        return _packs.OpenBesideTheEnginesOwn("base");
    }

    private ContentError OneFault()
    {
        using var packs = _packs.OpenBesideTheEnginesOwn("base");
        var mixer = new Mixer(VoiceLimit);
        using var music = new PackMusic(packs.Lookup, mixer);
        var load = Load(packs, mixer, music);
        Assert.That(load.Errors, Has.Length.EqualTo(1), Faults(load));
        Assert.That(music.Tracks, Is.Zero, "a track the load refused was opened anyway");
        return load.Errors[0];
    }
}
