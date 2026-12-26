// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Text.Json;
using Economicon.Content;
using Economicon.Core;
using Economicon.Core.Jobs;
using Economicon.Core.Tests;
using Economicon.Persistence;
using Economicon.Reports;
using Economicon.Sim;
using Microsoft.Extensions.Logging;
using NUnit.Framework;
using SampleBasePack;
using SampleScene.Presentation;
using SampleScene.Run;

namespace SampleScene.Control.Tests;

/// <summary>
/// The whole moment report flow in the program the owner runs: the key the report's own pack binds pressed,
/// a note typed into the box, the submit control clicked, and a bundle on disk with the picture of the
/// moment, the state of the sample's own world and the lines its log kept. The run is a game's own
/// executable, composed as a game composes one, so what holds here is what the owner sees when he runs it
/// with a window (work/report-hotkey/goal.md, <i>How the owner will check it</i>).
/// </summary>
/// <remarks>
/// Not parallel: a run owns a real device, and SDL's state is process-wide, so one host may exist at a time
/// in this assembly. Slow: each case loads the packs, makes that device, draws the scene ready and waits for
/// a report to be written, which is seconds and not the fast tier's one (.claude/rules/tests.md).
/// </remarks>
[TestFixture]
[NonParallelizable]
[Category("Slow")]
public sealed class SampleSceneMomentTests
{
    /// <summary>Room for the note box, which is 520 by 160 logical pixels, and the scene behind it.</summary>
    private const int Width = 640;
    private const int Height = 360;

    /// <summary>The tick the capture is held at: enough for the scene to have published its figures.</summary>
    private const long Tick = 5;

    /// <summary>The note the run types into the box, which the bundle has to carry back word for word.</summary>
    private const string Note = "the figures stood in a row and the ground went dark";

    private string _folder = null!;
    private string _reports = null!;

    [SetUp]
    public void NameACaptureFolder()
    {
        _folder = Path.Combine(Path.GetTempPath(), "sample-moment-" + Path.GetRandomFileName());
        _reports = Path.Combine(_folder, "reports");
        Directory.CreateDirectory(_folder);
    }

    [TearDown]
    public void RemoveTheCaptureFolder()
    {
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, recursive: true);
        }
    }

    /// <summary>
    /// The bundle the sample's own run left, for each of the two ways it starts. Its manifest says the
    /// report was published, carries the note the run typed word for word, and names the sample's own packs
    /// in the order that run loaded them, so a reader can tell a modded run's report from a base one's.
    /// </summary>
    [TestCase(SampleSceneArguments.BaseVariant, SamplePacks.BasePackId)]
    [TestCase(SampleSceneArguments.ModdedVariant, SamplePacks.DataModId)]
    public void Capture_AskedToReportAMoment_LeavesABundleWithTheNoteAndTheRunsOwnPacks(
        string variant, string pack)
    {
        var folder = TheBundleOf(Captured(variant));

        using var manifest = JsonDocument.Parse(File.ReadAllText(Path.Combine(folder, MomentReport.FileName)));
        var report = manifest.RootElement;
        Assert.Multiple(() =>
        {
            Assert.That(report.GetProperty("note").GetString(), Is.EqualTo(Note));
            Assert.That(
                report.GetProperty("packs").EnumerateArray().Select(named => named.GetProperty("id").GetString()),
                Has.Member(pack),
                "the manifest names the packs that run loaded");
            Assert.That(
                report.GetProperty("picture").GetProperty("file").GetString(),
                Is.EqualTo(MomentReport.PictureFileName));
            Assert.That(
                report.GetProperty("save").GetProperty("file").GetString(),
                Is.EqualTo(MomentReport.SaveFileName));
        });
    }

    /// <summary>
    /// The picture in the bundle is the sample's own scene and not a window the note box has taken over: the
    /// request selects the frame before the box is drawn, so the owner opens the picture and sees the moment
    /// he pressed the key on.
    /// </summary>
    [Test]
    public void ThePicture_OfTheMomentTheSampleReported_IsTheWindowBeforeTheBoxWasDrawn()
    {
        var folder = TheBundleOf(Captured(SampleSceneArguments.BaseVariant));

        var picture = PngFile.Read(File.ReadAllBytes(Path.Combine(folder, MomentReport.PictureFileName)));

        Assert.Multiple(() =>
        {
            Assert.That(picture.Width, Is.EqualTo(Width));
            Assert.That(picture.Height, Is.EqualTo(Height));
            Assert.That(
                TheColoursIn(picture),
                Is.GreaterThan(1),
                "the scene's own figures are in the picture, not one flat background");
        });
    }

    /// <summary>
    /// The save in the bundle restores into a world of the sample's own modules and stands at the tick the
    /// manifest says the copy was taken at, which is the run's own tick and not the publication the picture
    /// showed: the two identities are recorded apart, so nothing reads the save as the state that was drawn.
    /// A save that carried nothing of the run would restore into a world at tick zero.
    /// </summary>
    [Test]
    public void TheSave_OfTheMomentTheSampleReported_RestoresTheSamplesOwnWorldAtTheTickItNames()
    {
        var folder = TheBundleOf(Captured(SampleSceneArguments.BaseVariant));
        using var manifest = JsonDocument.Parse(File.ReadAllText(Path.Combine(folder, MomentReport.FileName)));
        var copied = manifest.RootElement.GetProperty("save");
        var tick = copied.GetProperty("tick").GetInt64();
        var shown = manifest.RootElement.GetProperty("picture").GetProperty("shownTick").GetInt64();

        using var log = new JsonLinesLog(Stream.Null, 0, LogLevel.Information);
        using var metrics = new MetricSampler(8);
        using var jobs = new JobScheduler(1);
        using var packs = SampleSceneRun.OpenPacks(
            modded: false, SampleSceneRun.BesideTheProgram, inModDevelopment: false);
        var modules = SampleSceneRun.TheModulesItsPacksAreReadWith;
        var content = ContentLoad.Of(packs, ModuleDefTypes.Of(modules), ModuleRuleValues.Of(modules));
        Assert.That(content.Errors.Select(error => error.Message), Is.Empty);
        var restored = new WorldBuilder([new SampleModule(), new SampleSceneModule()])
        {
            Defs = content.Database!,
            Rules = content.Rules,
            Seed = new WorldSeed(1),
            Time = TimeProvider.System,
            Log = log,
            Metrics = metrics,
            Jobs = jobs,
            Profiler = new Profiler(TimeProvider.System, 8),
            ChunkSize = 16,
            MaximumLiveEntityIds = SampleSceneModule.DefaultFigures,
            TimedTickCapacity = 1,
        }.Build();
        using var save = File.OpenRead(Path.Combine(folder, MomentReport.SaveFileName));
        var load = new SaveLoad(save, restored, new SaveReadLimits());
        Assert.That(load.ReadTheSave(), Is.Null, "nothing the save needs is missing");
        var loaded = load.RestoreTheWorld();

        Assert.Multiple(() =>
        {
            Assert.That(shown, Is.EqualTo(Tick), "the picture shows the publication the capture was held at");
            Assert.That(
                copied.GetProperty("ticksAfterThePicture").GetInt64(),
                Is.EqualTo(tick - shown),
                "and the manifest says how far past it the copy of the world was taken");
            Assert.That(tick, Is.GreaterThanOrEqualTo(shown), "a copy is never older than the picture");
            Assert.That(restored.Tick, Is.EqualTo(tick), "the restored world stands at the copy's own tick");
            Assert.That(
                restored.Entities.LiveCount,
                Is.EqualTo(SampleSceneModule.DefaultFigures),
                "and holds the scene's own figures, so what came back is the run's world and not an empty "
                    + "one wound forward to its tick");
            Assert.That(
                loaded.Metadata.Content?.Packs.Select(pack => pack.Id + " " + pack.Version),
                Is.EqualTo(manifest.RootElement.GetProperty("packs").EnumerateArray().Select(pack =>
                    pack.GetProperty("id").GetString() + " " + pack.GetProperty("version").GetString())),
                "the save's own head names the packs the moment was made of, in the manifest's own order, "
                    + "so a reader who brings the wrong ones is refused by the save and not only by the "
                    + "manifest beside it");
        });
    }

    /// <summary>
    /// The recent log in the bundle holds the sample's own lines, so a reader has what the run said about
    /// itself before the moment and not only the picture of it.
    /// </summary>
    [Test]
    public void TheRecentLog_OfTheMomentTheSampleReported_HoldsTheLinesTheRunWrote()
    {
        var folder = TheBundleOf(Captured(SampleSceneArguments.BaseVariant));

        var lines = File.ReadAllLines(Path.Combine(folder, MomentReport.LogFileName));

        Assert.That(
            lines.Where(line => line.Contains(SampleSceneRun.ItsPacksAreOpen, StringComparison.Ordinal)),
            Is.Not.Empty,
            "the line the run wrote when it opened its packs travels with the report");
    }

    // The folder the run says its report went to, which is under the reports folder the line named and holds
    // the four files of a bundle and nothing else.
    private string TheBundleOf(JsonElement report)
    {
        var folder = report.GetProperty("momentReport").GetString();
        Assert.That(folder, Is.Not.Null, "the run says where the report went");
        Assert.That(Directory.Exists(folder), Is.True, folder);
        Assert.That(
            Directory.GetDirectories(_reports).Length,
            Is.EqualTo(1),
            "one press leaves one report and no other folder");
        return folder!;
    }

    // One capture of the sample, asked to report a moment of its own, read as an agent reads it: the one
    // line of JSON the program writes about what it drew.
    private JsonElement Captured(string variant)
    {
        string[] line =
        [
            "--capture", Path.Combine(_folder, "scene.png"),
            "--seed", "1",
            "--tick", Tick.ToString(CultureInfo.InvariantCulture),
            "--size", $"{Width}x{Height}",
            "--variant", variant,
            "--reports", _reports,
            "--report-a-moment", Note,
        ];
        var printed = new StringWriter();
        var complained = new StringWriter();

        var code = Program.Run(line, printed, complained);

        Assert.That(code, Is.EqualTo(ExitCode.Ok), $"{complained}{printed}");
        return JsonDocument.Parse(printed.ToString()).RootElement;
    }

    // How many different colours the picture holds, which says the scene was drawn into it: a window that
    // drew nothing is one colour and a window the box took over is the box's.
    private static int TheColoursIn(PngFile picture)
    {
        var colours = new HashSet<uint>();
        var pixels = picture.Pixels;
        for (var at = 0; at + 3 < pixels.Length; at += 4)
        {
            colours.Add(BitConverter.ToUInt32(pixels, at));
        }

        return colours.Count;
    }
}
