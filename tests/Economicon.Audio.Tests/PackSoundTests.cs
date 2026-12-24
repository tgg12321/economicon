// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;
using Economicon.Core;
using Economicon.Sim;
using NUnit.Framework;

namespace Economicon.Audio.Tests;

/// <summary>
/// Playing a pack's sound by ID: the def binds through the content loader like any other, its file is found
/// over the load order the way a texture's is, it plays under the bus it names, and whatever a pack ships
/// wrong is reported with the pack, the file and what was wrong (work/engine-audio/progress.md, T2 and T3).
/// </summary>
internal sealed class PackSoundTests
{
    private const int VoiceLimit = 4;

    private const string ThunderFile = "audio/base/thunder.wav";

    private const string ChimeFile = "audio/base/chime.ogg";

    // The committed pair's worst sample is out by 0.015 (OggVorbisTests); the same room is left here.
    private const float CompressedTolerance = 0.03f;

    private const string Music = "economicon.audio:music";

    private static readonly NamespacedId Thunder = new("base:thunder");

    // Two stereo frames as 16-bit values, and the samples they decode to.
    private static readonly short[] BaseFrames = [16_384, -16_384, 8_192, -8_192];
    private static readonly float[] BaseSamples = [0.5f, -0.5f, 0.25f, -0.25f];

    private static readonly short[] ModFrames = [-16_384, 16_384, -8_192, 8_192];
    private static readonly float[] ModSamples = [-0.5f, 0.5f, -0.25f, 0.25f];

    // The file's two frames read at double pitch and half volume, over and over because the def loops.
    private static readonly float[] LoopedAtHalfVolumeAndDoublePitch =
        [0.25f, -0.25f, 0.25f, -0.25f, 0.25f, -0.25f, 0.25f, -0.25f];

    private AudioPacks _packs = null!;

    [SetUp]
    public void WriteThePacks() => _packs = new AudioPacks();

    [TearDown]
    public void RemoveThePacks() => _packs.Dispose();

    [Test]
    public void Play_ForASoundOnePackHolds_PlaysTheSamplesOfThatPacksFile()
    {
        Write("base", DefOfThunder("thunder.wav"), (ThunderFile, Wave(BaseFrames)));
        using var packs = _packs.OpenBesideTheEnginesOwn("base");
        var mixer = new Mixer(VoiceLimit);
        var sounds = new PackSounds(packs.Lookup, mixer);
        var load = Load(packs, sounds);

        var voice = sounds.Play(Thunder);

        var mixed = new float[BaseSamples.Length];
        mixer.Render(mixed);

        Assert.Multiple(() =>
        {
            Assert.That(load.Ok, Is.True, Faults(load));
            Assert.That(voice.Exists, Is.True);
            Assert.That(mixed, Is.EqualTo(BaseSamples).AsCollection);
        });
    }

    [Test]
    public void Play_ForASoundALaterPackShipsTheSameFilePathFor_PlaysTheLaterPacksFile()
    {
        Write("base", DefOfThunder("thunder.wav"), (ThunderFile, Wave(BaseFrames)));
        Write("mod", defs: null, (ThunderFile, Wave(ModFrames)));
        using var packs = _packs.OpenBesideTheEnginesOwn("base", "mod");
        var mixer = new Mixer(VoiceLimit);
        var sounds = new PackSounds(packs.Lookup, mixer);
        var load = Load(packs, sounds);

        sounds.Play(Thunder);

        var mixed = new float[ModSamples.Length];
        mixer.Render(mixed);

        Assert.Multiple(() =>
        {
            Assert.That(load.Ok, Is.True, Faults(load));
            Assert.That(mixed, Is.EqualTo(ModSamples).AsCollection, "the last pack in the load order wins");
        });
    }

    [Test]
    public void Play_OfTheSameSoundIdTwice_GivesTwoVoicesThatBothSound()
    {
        Write("base", DefOfThunder("thunder.wav", volume: "0.25"), (ThunderFile, Wave(BaseFrames)));
        using var packs = _packs.OpenBesideTheEnginesOwn("base");
        var mixer = new Mixer(VoiceLimit);
        var sounds = new PackSounds(packs.Lookup, mixer);
        Load(packs, sounds);

        var first = sounds.Play(Thunder);
        var second = sounds.Play(Thunder);

        var mixed = new float[2];
        mixer.Render(mixed);

        Assert.Multiple(() =>
        {
            Assert.That(first, Is.Not.EqualTo(second));
            Assert.That(mixer.Playing, Is.EqualTo(2));
            Assert.That(mixed[0], Is.EqualTo(0.25f), "a quarter of the file's first sample, twice over");
        });
    }

    [Test]
    public void Play_ForASoundWhoseDefAsksForVolumePitchAndLooping_PlaysItThatWay()
    {
        Write(
            "base",
            DefOfThunder("thunder.wav", volume: "0.5", pitch: "2", loops: "true"),
            (ThunderFile, Wave(BaseFrames)));
        using var packs = _packs.OpenBesideTheEnginesOwn("base");
        var mixer = new Mixer(VoiceLimit);
        var sounds = new PackSounds(packs.Lookup, mixer);
        var load = Load(packs, sounds);

        sounds.Play(Thunder);

        var mixed = new float[LoopedAtHalfVolumeAndDoublePitch.Length];
        mixer.Render(mixed);

        Assert.Multiple(() =>
        {
            Assert.That(load.Ok, Is.True, Faults(load));
            Assert.That(mixed, Is.EqualTo(LoopedAtHalfVolumeAndDoublePitch).AsCollection);
        });
    }

    [Test]
    public void Play_ForASoundWhoseDefNamesABus_PlaysItUnderThatBus()
    {
        Write("base", DefOfThunder("thunder.wav", bus: Music), (ThunderFile, Wave(BaseFrames)));
        using var packs = _packs.OpenBesideTheEnginesOwn("base");
        var mixer = new Mixer(VoiceLimit);
        var sounds = new PackSounds(packs.Lookup, mixer);
        var load = Load(packs, sounds);

        var voice = sounds.Play(Thunder);

        Assert.Multiple(() =>
        {
            Assert.That(load.Ok, Is.True, Faults(load));
            Assert.That(mixer.BusOf(voice), Is.EqualTo(mixer.Buses.Find(new NamespacedId(Music))));
        });
    }

    [Test]
    public void Play_ForASoundWhoseDefNamesNoBus_PlaysItUnderTheBusASoundThatNamesNonePlaysOn()
    {
        Write("base", DefOfThunder("thunder.wav"), (ThunderFile, Wave(BaseFrames)));
        using var packs = _packs.OpenBesideTheEnginesOwn("base");
        var mixer = new Mixer(VoiceLimit);
        var sounds = new PackSounds(packs.Lookup, mixer);
        var load = Load(packs, sounds);

        var voice = sounds.Play(Thunder);

        Assert.Multiple(() =>
        {
            Assert.That(load.Ok, Is.True, Faults(load));
            Assert.That(mixer.BusOf(voice), Is.EqualTo(mixer.Buses.Find(Buses.DefaultBus)));
            Assert.That(mixer.BusOf(voice).Exists, Is.True);
        });
    }

    [Test]
    public void Play_ForAnIdNoPackHoldsASoundFor_GivesNoVoiceAndNoSound()
    {
        Write("base", DefOfThunder("thunder.wav"), (ThunderFile, Wave(BaseFrames)));
        using var packs = _packs.OpenBesideTheEnginesOwn("base");
        var mixer = new Mixer(VoiceLimit);
        var sounds = new PackSounds(packs.Lookup, mixer);
        Load(packs, sounds);

        var voice = sounds.Play(new NamespacedId("base:nothing"));

        Assert.Multiple(() =>
        {
            Assert.That(voice.Exists, Is.False);
            Assert.That(mixer.Playing, Is.Zero);
        });
    }

    [Test]
    public void Load_WhenNoPackHoldsTheSoundsFile_FaultsAtTheDefsOwnFileFieldNamingThePathItLookedFor()
    {
        Write("base", DefOfThunder("thunder.wav"), ("audio/base/other.wav", Wave(BaseFrames)));

        var fault = OneFault();

        Assert.Multiple(() =>
        {
            Assert.That(fault.Kind, Is.EqualTo(ContentErrorKind.FileNotInPack));

            // No pack holds that file, so the place to fix is the line that asked for it.
            Assert.That(fault.Where.Pack, Is.EqualTo("base"));
            Assert.That(fault.Where.Path, Is.EqualTo("defs/audio.json"));
            Assert.That(fault.Where.Line, Is.Positive);
            Assert.That(fault.Message, Does.Contain("base:thunder").And.Contain(ThunderFile));
        });
    }

    [Test]
    public void Load_WhenTheFileIsNotAFormTheEngineReads_FaultsNamingThePackTheFileAndWhatWasWrong()
    {
        Write("base", DefOfThunder("thunder.wav"), (ThunderFile, "this is not a sound"u8.ToArray()));

        var fault = OneFault();

        Assert.Multiple(() =>
        {
            Assert.That(fault.Kind, Is.EqualTo(ContentErrorKind.FileUnreadable));
            Assert.That(fault.Where.Pack, Is.EqualTo("base"));
            Assert.That(fault.Where.Path, Is.EqualTo(ThunderFile));
            Assert.That(fault.Message, Does.Contain("base:thunder").And.Contain("RIFF"));
        });
    }

    [TestCase("sub/thunder.wav", "folder")]
    // T5 added the compressed format, so a '.ogg' name is one the engine does look for now; an '.mp3' is
    // the name that stands for a format it reads neither of.
    [TestCase("thunder.mp3", ".wav")]
    public void Load_WhenTheFilesNameIsNotOneTheEngineWillLookFor_FaultsNamingTheNameAndWhy(
        string name, string said)
    {
        Write("base", DefOfThunder(name), (ThunderFile, Wave(BaseFrames)));

        var fault = OneFault();

        Assert.Multiple(() =>
        {
            Assert.That(fault.Kind, Is.EqualTo(ContentErrorKind.WrongFieldType));
            Assert.That(fault.Ids, Is.EqualTo(TheFileFieldOfThunder).AsCollection);
            Assert.That(fault.Message, Does.Contain(said));
        });
    }

    [TestCase("volume", "1.5")]
    [TestCase("volume", "-0.5")]
    [TestCase("pitch", "0.1")]
    [TestCase("pitch", "8")]
    public void Load_WhenAFieldIsOutsideTheRangeTheMixerTakes_FaultsNamingTheFieldAndTheSound(
        string field, string value)
    {
        Write(
            "base",
            string.Equals(field, "volume", StringComparison.Ordinal)
                ? DefOfThunder("thunder.wav", volume: value)
                : DefOfThunder("thunder.wav", pitch: value),
            (ThunderFile, Wave(BaseFrames)));

        var fault = OneFault();

        Assert.Multiple(() =>
        {
            Assert.That(fault.Kind, Is.EqualTo(ContentErrorKind.FieldOutOfRange));
            Assert.That(fault.Ids, Is.EqualTo(TheFieldOfThunder(field)).AsCollection);
            Assert.That(fault.Message, Does.Contain("base:thunder").And.Contain(field));
        });
    }

    [Test]
    public void Load_WhenASoundNamesABusNoPackHoldsOneFor_FaultsNamingTheSoundAndTheBus()
    {
        Write("base", DefOfThunder("thunder.wav", bus: "base:nowhere"), (ThunderFile, Wave(BaseFrames)));

        var fault = OneFault();

        Assert.Multiple(() =>
        {
            Assert.That(fault.Kind, Is.EqualTo(ContentErrorKind.FieldOutOfRange));
            Assert.That(fault.Ids, Is.EqualTo(TheFieldOfThunder("bus")).AsCollection);
            Assert.That(fault.Message, Does.Contain("base:thunder").And.Contain("base:nowhere"));
        });
    }

    [Test]
    public void Load_WithNoBusAtAllAndASoundThatNamesNone_FaultsNamingTheBusItWouldHavePlayedOn()
    {
        Write("base", DefOfThunder("thunder.wav"), (ThunderFile, Wave(BaseFrames)));
        using var packs = _packs.Open("base");
        var mixer = new Mixer(VoiceLimit);

        var load = Load(packs, new PackSounds(packs.Lookup, mixer));

        Assert.Multiple(() =>
        {
            Assert.That(load.Errors, Has.Length.EqualTo(1));
            Assert.That(load.Errors[0].Message, Does.Contain(Buses.DefaultBus.ToString()));
        });
    }

    [Test]
    public void Load_WithOneSoundFaultedAndAnotherSound_ReportsTheOneAndStillPlaysTheOther()
    {
        Write(
            "base",
            AudioDefs.File(
                AudioDefs.Sound("base:thunder", "thunder.wav"),
                AudioDefs.Sound("base:missing", "nowhere.wav")),
            (ThunderFile, Wave(BaseFrames)));
        using var packs = _packs.OpenBesideTheEnginesOwn("base");
        var mixer = new Mixer(VoiceLimit);
        var sounds = new PackSounds(packs.Lookup, mixer);

        var load = Load(packs, sounds);

        sounds.Play(Thunder);
        var mixed = new float[BaseSamples.Length];
        mixer.Render(mixed);

        Assert.Multiple(() =>
        {
            Assert.That(load.Errors, Has.Length.EqualTo(1), "one fault for the one sound that has no file");
            Assert.That(load.Errors[0].Message, Does.Contain("base:missing"));
            Assert.That(mixed, Is.EqualTo(BaseSamples).AsCollection, "the sound that was fine still plays");
        });
    }

    [Test]
    public void Play_ForASoundWhoseFileIsTheCompressedFormat_PlaysTheSameAudioAsTheWaveOfIt()
    {
        Write("base", DefOfThunder("chime.ogg"), (ChimeFile, Fixture.Bytes("chime.ogg")));
        using var packs = _packs.OpenBesideTheEnginesOwn("base");
        var mixer = new Mixer(VoiceLimit);
        var sounds = new PackSounds(packs.Lookup, mixer);
        var load = Load(packs, sounds);

        var voice = sounds.Play(Thunder);

        var wave = Wav.Read(Fixture.Bytes("chime.wav")).Sound.Samples.ToArray();
        var mixed = new float[wave.Length];
        mixer.Render(mixed);

        Assert.Multiple(() =>
        {
            Assert.That(load.Ok, Is.True, Faults(load));
            Assert.That(voice.Exists, Is.True);
            Assert.That(mixed, Is.EqualTo(wave).Within(CompressedTolerance).AsCollection);
        });
    }

    [TestCase("empty", TestName = "Load_WhenTheCompressedFileIsEmpty_FaultsNamingThePackAndTheFile")]
    [TestCase("cut short", TestName = "Load_WhenTheCompressedFileIsCutShort_FaultsNamingThePackAndTheFile")]
    [TestCase("garbled", TestName = "Load_WhenTheCompressedFileIsGarbled_FaultsNamingThePackAndTheFile")]
    public void Load_WhenTheCompressedFileIsDamaged_FaultsNamingThePackAndTheFile(string damage)
    {
        Write("base", DefOfThunder("chime.ogg"), (ChimeFile, Damaged(damage)));
        using var packs = _packs.OpenBesideTheEnginesOwn("base");
        var mixer = new Mixer(VoiceLimit);
        var sounds = new PackSounds(packs.Lookup, mixer);

        var load = Load(packs, sounds);
        var voice = sounds.Play(Thunder);

        Assert.Multiple(() =>
        {
            Assert.That(load.Errors, Has.Length.EqualTo(1), Faults(load));
            Assert.That(load.Errors[0].Kind, Is.EqualTo(ContentErrorKind.FileUnreadable));
            Assert.That(load.Errors[0].Where.Pack, Is.EqualTo("base"));
            Assert.That(load.Errors[0].Where.Path, Is.EqualTo(ChimeFile));
            Assert.That(load.Errors[0].Message, Does.Contain("base:thunder").And.Contain(ChimeFile));
            Assert.That(voice.Exists, Is.False, "a sound whose file was refused plays nothing");
        });
    }

    // The committed file damaged the three ways a copy of it can go wrong: nothing at all, half of it, and
    // all of it with the bytes past its middle flipped.
    private static byte[] Damaged(string damage)
    {
        var whole = Fixture.Bytes("chime.ogg");
        switch (damage)
        {
            case "empty":
                return [];
            case "cut short":
                return whole[..(whole.Length / 2)];
            default:
                for (var at = whole.Length / 2; at < whole.Length; at++)
                {
                    whole[at] = (byte)(whole[at] ^ 0xFF);
                }

                return whole;
        }
    }

    // The def type, the sound and the field a fault about one of the sound's fields names.
    private static string[] TheFieldOfThunder(string field) => ["engine:sound", "base:thunder", field];

    private static readonly string[] TheFileFieldOfThunder = TheFieldOfThunder("file");

    private static byte[] Wave(short[] frames) => WaveFile.Stereo(frames);

    // The one sound def these tests play, as a def file holding it alone.
    private static string DefOfThunder(
        string file, string volume = "1", string pitch = "1", string loops = "false", string? bus = null) =>
        AudioDefs.File(AudioDefs.Sound("base:thunder", file, volume, pitch, loops, bus));

    private static string Faults(ContentLoad load) => string.Join("; ", load.Errors.Select(fault => fault.Message));

    private static ContentLoad Load(PackSet packs, PackSounds sounds) =>
        ContentLoad.Of(
            packs,
            ModuleDefTypes.Of(new SoundModule()),
            new RuleValueCatalogue([]),
            sounds.Load);

    private void Write(string pack, string? defs, params (string Path, byte[] Bytes)[] files) =>
        _packs.Write(pack, defs, files);

    private ContentError OneFault()
    {
        using var packs = _packs.OpenBesideTheEnginesOwn("base");
        var mixer = new Mixer(VoiceLimit);
        var load = Load(packs, new PackSounds(packs.Lookup, mixer));
        Assert.That(load.Errors, Has.Length.EqualTo(1), Faults(load));
        return load.Errors[0];
    }
}
