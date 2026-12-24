// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;
using Economicon.Core;
using Economicon.Sim;
using NUnit.Framework;

namespace Economicon.Audio.Tests;

/// <summary>
/// Playing a pack's sound by ID: the def binds through the content loader like any other, its file is found
/// over the load order the way a texture's is, and whatever a pack ships wrong is reported with the pack,
/// the file and what was wrong (work/engine-audio/progress.md, T2).
/// </summary>
internal sealed class PackSoundTests
{
    private const int VoiceLimit = 4;

    private const string ThunderFile = "audio/base/thunder.wav";

    private static readonly NamespacedId Thunder = new("base:thunder");

    // Two stereo frames as 16-bit values, and the samples they decode to.
    private static readonly short[] BaseFrames = [16_384, -16_384, 8_192, -8_192];
    private static readonly float[] BaseSamples = [0.5f, -0.5f, 0.25f, -0.25f];

    private static readonly short[] ModFrames = [-16_384, 16_384, -8_192, 8_192];
    private static readonly float[] ModSamples = [-0.5f, 0.5f, -0.25f, 0.25f];

    // The file's two frames read at double pitch and half volume, over and over because the def loops.
    private static readonly float[] LoopedAtHalfVolumeAndDoublePitch =
        [0.25f, -0.25f, 0.25f, -0.25f, 0.25f, -0.25f, 0.25f, -0.25f];

    private string _folder = string.Empty;

    [SetUp]
    public void CreateTheFolder() =>
        _folder = Directory.CreateTempSubdirectory("economicon-pack-sounds-").FullName;

    [TearDown]
    public void RemoveTheFolder() => Directory.Delete(_folder, recursive: true);

    [Test]
    public void Play_ForASoundOnePackHolds_PlaysTheSamplesOfThatPacksFile()
    {
        Write("base", Defs(Sound("thunder", "thunder.wav")), (ThunderFile, Wave(BaseFrames)));
        using var packs = Open("base");
        var mixer = new Mixer(VoiceLimit);
        var sounds = new PackSounds(packs.Lookup, mixer);
        var load = Load(packs, sounds);

        var voice = sounds.Play(Thunder);

        var mixed = new float[BaseSamples.Length];
        mixer.Render(mixed);

        Assert.Multiple(() =>
        {
            Assert.That(load.Ok, Is.True);
            Assert.That(voice.Exists, Is.True);
            Assert.That(mixed, Is.EqualTo(BaseSamples).AsCollection);
        });
    }

    [Test]
    public void Play_ForASoundALaterPackShipsTheSameFilePathFor_PlaysTheLaterPacksFile()
    {
        Write("base", Defs(Sound("thunder", "thunder.wav")), (ThunderFile, Wave(BaseFrames)));
        Write("mod", defs: null, (ThunderFile, Wave(ModFrames)));
        using var packs = Open("base", "mod");
        var mixer = new Mixer(VoiceLimit);
        var sounds = new PackSounds(packs.Lookup, mixer);
        var load = Load(packs, sounds);

        sounds.Play(Thunder);

        var mixed = new float[ModSamples.Length];
        mixer.Render(mixed);

        Assert.Multiple(() =>
        {
            Assert.That(load.Ok, Is.True);
            Assert.That(mixed, Is.EqualTo(ModSamples).AsCollection, "the last pack in the load order wins");
        });
    }

    [Test]
    public void Play_OfTheSameSoundIdTwice_GivesTwoVoicesThatBothSound()
    {
        Write("base", Defs(Sound("thunder", "thunder.wav", volume: "0.25")), (ThunderFile, Wave(BaseFrames)));
        using var packs = Open("base");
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
            Defs(Sound("thunder", "thunder.wav", volume: "0.5", pitch: "2", loops: "true")),
            (ThunderFile, Wave(BaseFrames)));
        using var packs = Open("base");
        var mixer = new Mixer(VoiceLimit);
        var sounds = new PackSounds(packs.Lookup, mixer);
        var load = Load(packs, sounds);

        sounds.Play(Thunder);

        var mixed = new float[LoopedAtHalfVolumeAndDoublePitch.Length];
        mixer.Render(mixed);

        Assert.Multiple(() =>
        {
            Assert.That(load.Ok, Is.True);
            Assert.That(mixed, Is.EqualTo(LoopedAtHalfVolumeAndDoublePitch).AsCollection);
        });
    }

    [Test]
    public void Play_ForAnIdNoPackHoldsASoundFor_GivesNoVoiceAndNoSound()
    {
        Write("base", Defs(Sound("thunder", "thunder.wav")), (ThunderFile, Wave(BaseFrames)));
        using var packs = Open("base");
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
    public void Load_WhenNoPackHoldsTheSoundsFile_FaultsNamingTheSoundAndThePathItLookedFor()
    {
        Write("base", Defs(Sound("thunder", "thunder.wav")), ("audio/base/other.wav", Wave(BaseFrames)));
        using var packs = Open("base");

        var fault = OneFault(packs);

        Assert.Multiple(() =>
        {
            Assert.That(fault.Kind, Is.EqualTo(ContentErrorKind.FileNotInPack));
            Assert.That(fault.Where.Path, Is.EqualTo(ThunderFile));
            Assert.That(fault.Message, Does.Contain("base:thunder").And.Contain(ThunderFile));
        });
    }

    [Test]
    public void Load_WhenTheFileIsNotAFormTheEngineReads_FaultsNamingThePackTheFileAndWhatWasWrong()
    {
        Write("base", Defs(Sound("thunder", "thunder.wav")), (ThunderFile, "this is not a sound"u8.ToArray()));
        using var packs = Open("base");

        var fault = OneFault(packs);

        Assert.Multiple(() =>
        {
            Assert.That(fault.Kind, Is.EqualTo(ContentErrorKind.FileUnreadable));
            Assert.That(fault.Where.Pack, Is.EqualTo("base"));
            Assert.That(fault.Where.Path, Is.EqualTo(ThunderFile));
            Assert.That(fault.Message, Does.Contain("base:thunder").And.Contain("RIFF"));
        });
    }

    [TestCase("sub/thunder.wav", "folder")]
    [TestCase("thunder.ogg", ".wav")]
    public void Load_WhenTheFilesNameIsNotOneTheEngineWillLookFor_FaultsNamingTheNameAndWhy(
        string name, string said)
    {
        Write("base", Defs(Sound("thunder", name)), (ThunderFile, Wave(BaseFrames)));
        using var packs = Open("base");

        var fault = OneFault(packs);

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
            Defs(string.Equals(field, "volume", StringComparison.Ordinal)
                ? Sound("thunder", "thunder.wav", volume: value)
                : Sound("thunder", "thunder.wav", pitch: value)),
            (ThunderFile, Wave(BaseFrames)));
        using var packs = Open("base");

        var fault = OneFault(packs);

        Assert.Multiple(() =>
        {
            Assert.That(fault.Kind, Is.EqualTo(ContentErrorKind.FieldOutOfRange));
            Assert.That(fault.Ids, Is.EqualTo(new[] { "engine:sound", "base:thunder", field }).AsCollection);
            Assert.That(fault.Message, Does.Contain("base:thunder").And.Contain(field));
        });
    }

    [Test]
    public void Load_WithOneSoundFaultedAndAnotherSound_ReportsTheOneAndStillPlaysTheOther()
    {
        Write(
            "base",
            Defs(Sound("thunder", "thunder.wav"), Sound("missing", "nowhere.wav")),
            (ThunderFile, Wave(BaseFrames)));
        using var packs = Open("base");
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

    // The def type, the sound and the field a fault about the sound's file names.
    private static readonly string[] TheFileFieldOfThunder = ["engine:sound", "base:thunder", "file"];

    private static byte[] Wave(short[] frames) => WaveFile.Stereo(frames);

    private static string Defs(params string[] defs) => $"[\n{string.Join(",\n", defs)}\n]";

    // A sound def, with every field written out because a def file holds no optional number
    // (work/engine-audio/questions.md, A1).
    private static string Sound(
        string name, string file, string volume = "1", string pitch = "1", string loops = "false") =>
        $$$"""
        {"type":"engine:sound","id":"base:{{{name}}}","add":{"file":"{{{file}}}","volume":{{{volume}}},"pitch":{{{pitch}}},"loops":{{{loops}}}}}
        """.Trim();

    private static ContentLoad Load(PackSet packs, PackSounds sounds) =>
        ContentLoad.Of(packs, ModuleDefTypes.Of(new SoundModule()), new RuleValueCatalogue([]), sounds.Load);

    private static ContentError OneFault(PackSet packs)
    {
        var load = Load(packs, new PackSounds(packs.Lookup, new Mixer(VoiceLimit)));
        Assert.That(load.Errors, Has.Length.EqualTo(1));
        return load.Errors[0];
    }

    private PackSet Open(params string[] packsInLoadOrder) =>
        PackSet.Open([.. packsInLoadOrder.Select(pack => Path.Combine(_folder, pack))]);

    private void Write(string pack, string? defs, params (string Path, byte[] Bytes)[] files)
    {
        var root = Path.Combine(_folder, pack);
        var dependencies = string.Equals(pack, "base", StringComparison.Ordinal) ? string.Empty : ""","dependencies":["base"]""";
        Directory.CreateDirectory(root);
        File.WriteAllText(
            Path.Combine(root, PackManifest.FileName),
            $$"""{"id":"{{pack}}","version":"1.0.0","gameVersions":"(,)"{{dependencies}}}""");
        if (defs is not null)
        {
            Directory.CreateDirectory(Path.Combine(root, "defs"));
            File.WriteAllText(Path.Combine(root, "defs", "sounds.json"), defs);
        }

        foreach (var (path, bytes) in files)
        {
            var file = Path.Combine(root, path);
            Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            File.WriteAllBytes(file, bytes);
        }
    }

    // The sound def type has to be registered by whoever loads it, exactly as a game or a mod would.
    private sealed class SoundModule : IModule
    {
        public NamespacedId Id => new("base:sound-module");

        public ModuleVersion Version => new(1, 0, 0);

        public IReadOnlyList<NamespacedId> DependsOn => [];

        public void Register(ModuleBuilder builder)
        {
        }

        public void RegisterDefTypes(DefTypeRegistry defTypes) =>
            defTypes.Add<SoundDef>(PackSounds.DefType, SoundJson.Default);
    }
}
