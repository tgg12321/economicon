// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using NUnit.Framework;

namespace Economicon.Cli.Tests;

/// <summary>
/// <c>econ content validate</c> over a pack whose sounds are wrong: every sound fault of one run, each with
/// its pack, its file and its line, carried by <c>--json</c> beside every other content fault and under the
/// exit code a faulted validate already gives (work/engine-audio/progress.md, T4).
/// </summary>
internal sealed class ContentValidateSoundTests
{
    // The engine's own audio pack, which ships beside the binary as the interface keys do: it holds the
    // buses a sound that names none plays under, so a game's load order starts with it.
    private static string TheEnginesAudioPack =>
        Path.Combine(AppContext.BaseDirectory, "packs", "economicon.audio");

    private const string DefsFile = "defs/audio.json";

    private const string MissingFileSound = """
        {"type":"engine:sound","id":"sounds:missing","file":"missing.wav","volume":1,"pitch":1,"loops":false}
        """;

    private const string GarbledFileSound = """
        {"type":"engine:sound","id":"sounds:garbled","file":"garbled.wav","volume":1,"pitch":1,"loops":false}
        """;

    private const string UnknownBusSound = """
        {"type":"engine:sound","id":"sounds:nobus","file":"garbled.wav","volume":1,"pitch":1,"loops":false,"bus":"sounds:nowhere"}
        """;

    private const string TwiceDeclaredSound = """
        {"type":"engine:sound","id":"sounds:twice","file":"garbled.wav","volume":1,"pitch":1,"loops":false}
        """;

    private const string MissingFileTrack = """
        {"type":"engine:music","id":"sounds:gonemusic","file":"gone.ogg","volume":1,"loops":true}
        """;

    private const string GarbledFileTrack = """
        {"type":"engine:music","id":"sounds:garbledmusic","file":"garbled.wav","volume":1,"loops":true}
        """;

    private const string UnknownBusTrack = """
        {"type":"engine:music","id":"sounds:nobusmusic","file":"garbled.wav","volume":1,"loops":true,"bus":"sounds:nowhere"}
        """;

    // A .wav file whose bytes are not a WAVE file at all, which is the format fault the engine reads for.
    private const string NotAWaveFile = "this is not a sound";

    // The three faults one run over a pack holding all of them reports, by the loader's own kind names.
    private static readonly string[] TheThreeSoundFaults =
        ["file-not-in-pack", "file-unreadable", "field-out-of-range"];

    [Test]
    public void ContentValidate_OverAPackWithThreeSoundFaults_ReportsAllThreeWithTheirPackFileAndLine()
    {
        using var packs = PackFolder.Create();
        var pack = SoundsPack(packs, MissingFileSound, GarbledFileSound, UnknownBusSound);

        var (exitCode, report) = Validated(pack);

        var errors = report.GetProperty("errors");
        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.EqualTo(ExitCode.ContentFaults));
            Assert.That(errors.GetProperty("total").GetInt32(), Is.EqualTo(3));
            Assert.That(Kinds(errors), Is.EquivalentTo(TheThreeSoundFaults));
            Assert.That(
                errors.GetProperty("shown").EnumerateArray().Select(fault => fault.GetProperty("pack").GetString()),
                Has.All.EqualTo("sounds"),
                "every fault names the pack whose def is wrong");
        });
    }

    [Test]
    public void ContentValidate_OverAPackWhoseMusicIsWrong_ReportsEveryTrackFaultTooWithItsPackAndFile()
    {
        using var packs = PackFolder.Create();
        var pack = SoundsPack(packs, MissingFileTrack, GarbledFileTrack, UnknownBusTrack);

        var (exitCode, report) = Validated(pack);

        var errors = report.GetProperty("errors");
        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.EqualTo(ExitCode.ContentFaults));
            Assert.That(errors.GetProperty("total").GetInt32(), Is.EqualTo(3), "one run reports every track's fault");
            Assert.That(Kinds(errors), Is.EquivalentTo(TheThreeSoundFaults));
            Assert.That(
                errors.GetProperty("shown").EnumerateArray().Select(fault => fault.GetProperty("pack").GetString()),
                Has.All.EqualTo("sounds"));
        });
    }

    [Test]
    public void ContentValidate_OverASoundWhoseFileNoPackHolds_PointsAtTheLineThatAskedForIt()
    {
        using var packs = PackFolder.Create();
        var pack = SoundsPack(packs, MissingFileSound);

        var fault = OneFault(pack);

        Assert.Multiple(() =>
        {
            Assert.That(fault.GetProperty("kind").GetString(), Is.EqualTo("file-not-in-pack"));
            Assert.That(fault.GetProperty("pack").GetString(), Is.EqualTo("sounds"));
            Assert.That(fault.GetProperty("path").GetString(), Is.EqualTo(DefsFile));
            Assert.That(fault.GetProperty("line").GetInt32(), Is.Positive);
            Assert.That(fault.GetProperty("message").GetString(), Does.Contain("audio/sounds/missing.wav"));
        });
    }

    [Test]
    public void ContentValidate_OverASoundTheEngineCannotRead_NamesThePackAndTheFileItCouldNotRead()
    {
        using var packs = PackFolder.Create();
        var pack = SoundsPack(packs, GarbledFileSound);

        var fault = OneFault(pack);

        Assert.Multiple(() =>
        {
            Assert.That(fault.GetProperty("kind").GetString(), Is.EqualTo("file-unreadable"));
            Assert.That(fault.GetProperty("pack").GetString(), Is.EqualTo("sounds"));
            Assert.That(fault.GetProperty("path").GetString(), Is.EqualTo("audio/sounds/garbled.wav"));
            Assert.That(fault.GetProperty("message").GetString(), Does.Contain("RIFF"));
        });
    }

    [Test]
    public void ContentValidate_OverASoundNamingABusNoPackHolds_PointsAtItsBusField()
    {
        using var packs = PackFolder.Create();
        var pack = SoundsPack(packs, UnknownBusSound);

        var fault = OneFault(pack);

        Assert.Multiple(() =>
        {
            Assert.That(fault.GetProperty("kind").GetString(), Is.EqualTo("field-out-of-range"));
            Assert.That(fault.GetProperty("pack").GetString(), Is.EqualTo("sounds"));
            Assert.That(fault.GetProperty("path").GetString(), Is.EqualTo(DefsFile));
            Assert.That(fault.GetProperty("line").GetInt32(), Is.Positive);
            Assert.That(fault.GetProperty("message").GetString(), Does.Contain("sounds:nowhere"));
            Assert.That(
                fault.GetProperty("ids").EnumerateArray().Select(id => id.GetString()), Does.Contain("bus"));
        });
    }

    /// <summary>
    /// A sound ID a pack declares twice is the loader's own fault, found when the defs are read, and reading
    /// gates every check after it for every def type of the engine: a run over a pack holding it reports it
    /// and runs no check, so the three faults above wait for it to be fixed
    /// (work/engine-audio/questions.md, A4).
    /// </summary>
    [Test]
    public void ContentValidate_OverAPackDeclaringOneSoundIdTwice_ReportsThatAloneWithItsPackFileAndLine()
    {
        using var packs = PackFolder.Create();
        var pack = SoundsPack(
            packs, MissingFileSound, GarbledFileSound, UnknownBusSound, TwiceDeclaredSound, TwiceDeclaredSound);

        var fault = OneFault(pack);

        Assert.Multiple(() =>
        {
            Assert.That(fault.GetProperty("kind").GetString(), Is.EqualTo("def-id-twice-in-pack"));
            Assert.That(fault.GetProperty("pack").GetString(), Is.EqualTo("sounds"));
            Assert.That(fault.GetProperty("path").GetString(), Is.EqualTo(DefsFile));
            Assert.That(fault.GetProperty("line").GetInt32(), Is.Positive);
            Assert.That(fault.GetProperty("message").GetString(), Does.Contain("sounds:twice"));
        });
    }

    [Test]
    public void ContentValidate_OverTheEnginesOwnAudioPackAlone_FindsNoFault()
    {
        var (exitCode, report) = Validated();

        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.EqualTo(ExitCode.Ok));
            Assert.That(report.GetProperty("errors").GetProperty("total").GetInt32(), Is.Zero);
            Assert.That(report.GetProperty("defsChecked").GetBoolean(), Is.True);
        });
    }

    private static IEnumerable<string?> Kinds(JsonElement errors) =>
        errors.GetProperty("shown").EnumerateArray().Select(fault => fault.GetProperty("kind").GetString());

    private static JsonElement OneFault(string pack)
    {
        var errors = Validated(pack).Report.GetProperty("errors");
        Assert.That(errors.GetProperty("total").GetInt32(), Is.EqualTo(1), errors.ToString());
        return errors.GetProperty("shown")[0];
    }

    // The pack a test's sounds live in, beside a .wav file whose bytes are not a sound: the file is there so
    // a sound naming it fails on its format rather than on being missing.
    private static string SoundsPack(PackFolder packs, params string[] sounds) =>
        packs.Pack(
            "sounds",
            PackFolder.Manifest("sounds"),
            (DefsFile, $"[\n{string.Join(",\n", sounds)}\n]"),
            ("audio/sounds/garbled.wav", NotAWaveFile));

    // The verb as the binary runs it: the engine's own catalog, so the sound and bus def types come from the
    // module the engine ships them in, and the engine's own audio pack first in the load order.
    private static (int ExitCode, JsonElement Report) Validated(params string[] packs)
    {
        string[] arguments = ["content", "validate", TheEnginesAudioPack, .. packs, "--json"];
        using var output = new StringWriter();
        using var error = new StringWriter();
        var exitCode = Program.Run(arguments, output, error);
        TestContext.Out.WriteLine($"econ {string.Join(' ', arguments)} -> {exitCode}");
        TestContext.Out.WriteLine(output.ToString());
        return (exitCode, JsonDocument.Parse(output.ToString()).RootElement.Clone());
    }
}
