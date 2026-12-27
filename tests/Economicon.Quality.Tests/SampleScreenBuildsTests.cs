// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using Economicon.Core;
using NUnit.Framework;

namespace Economicon.Quality.Tests;

/// <summary>
/// CI's check that the build games ship as drew and reported the sample screen the regular runtime drew
/// (<c>.github/sample-screen-builds.ps1</c>), run the way the NativeAOT job runs it
/// (work/m5-sample-screen/goal.md, T10). The ways it could go green having compared nothing - a capture one
/// of the builds never wrote, a report that cannot be read, a field that differs in a way the picture does
/// not show - are tested here against pictures the test draws and reports the real sample wrote.
/// </summary>
/// <remarks>
/// Slow, not fast: starting pwsh and a second process costs about a second, which no fast test may spend
/// (.claude/rules/tests.md, and questions.md A2 for the same reason in the capture helper's tests).
/// </remarks>
[Category("Slow")]
public class SampleScreenBuildsTests
{
    private const int Held = 0;
    private const int Refused = 1;

    /// <summary>The case the NativeAOT job draws on both builds.</summary>
    private const string FullHd = "fullhd";

    /// <summary>The word that job marks the published binary's capture with.</summary>
    private const string NativeBuild = "aot";

    // Small, and at a tick none of the sample's defaults would give: these tests are about the helper, not
    // about a 1080p screen.
    private const int ReportTick = 3;
    private const int ReportWidth = 320;
    private const int ReportHeight = 192;

    // Tiny: the pictures here stand for two captures agreeing or not, nothing more.
    private const int PictureWidth = 2;
    private const int PictureHeight = 2;

    /// <summary>Two processes and a pwsh start; two minutes means something is stuck.</summary>
    private static readonly TimeSpan RunTimeout = ChildProcessTimeout.Of(TimeSpan.FromMinutes(2));

    // Both are beside these tests because the project references the CLI and the sample, so they are the
    // ones the solution build produced in this configuration.
    private static readonly string Econ = Path.Combine(AppContext.BaseDirectory, "econ.dll");
    private static readonly string Sample = Path.Combine(AppContext.BaseDirectory, "SampleScreen.Run.dll");

    private static readonly string Script =
        Path.Combine(Worktree.Root, ".github", "sample-screen-builds.ps1");

    /// <summary>The fields the two builds are allowed to differ in, as the script lists them.</summary>
    private static readonly string[] MayDiffer =
    [
        "contentRoot", "capture", "frames", "hostFrame", "submittedFrame", "completedFrame",
        "unfinishedFrames", "widgetsLaidOut", "glyphRunsRebuilt", "rowsLaidOut", "slowestView", "firstPicture",
    ];

    // What the real sample prints for a capture at this size, captured once: the cases below start from it
    // and change one field, so no case can pass over a report shape the sample never writes.
    private string _report = string.Empty;

    [OneTimeSetUp]
    public async Task CaptureWhatTheRealSampleReports()
    {
        using var folder = ScratchFolder.Create();
        var run = await Command.RunAsync(
            Worktree.Root,
            RunTimeout,
            "dotnet",
            [
                Sample,
                "--capture", folder.PathOf("report-source.png"),
                "--tick", Text(ReportTick),
                "--size", $"{ReportWidth}x{ReportHeight}",
                "--display-scale", "1",
                "--player-scale", "100",
            ]);

        Assert.That(run.ExitCode, Is.EqualTo(Held), run.Output);
        _report = run.StandardOutput;
    }

    [Test]
    public async Task SampleScreenBuilds_WhenBothDrewAndReportedTheSame_Holds_AndKeepsItsReportBesideTheCapture()
    {
        using var folder = ScratchFolder.Create();
        var places = Places.In(folder);
        Picture(places.Regular(".png"), shade: 10);
        Picture(places.Native(".png"), shade: 10);
        File.WriteAllText(places.Regular(".json"), _report);
        File.WriteAllText(places.Native(".json"), _report);

        var held = await CompareBuildsAsync(places);

        Assert.That(held.ExitCode, Is.EqualTo(Held), held.Output);
        using var report = JsonDocument.Parse(File.ReadAllText(places.Native(".builds.json")));
        Assert.Multiple(() =>
        {
            // The same rule the references are compared under, so "agrees with the regular runtime" and
            // "agrees with the reference" mean the same thing.
            Assert.That(report.RootElement.GetProperty("metric").GetString(), Is.EqualTo("exact-pixels"));
            Assert.That(report.RootElement.GetProperty("tolerancePerChannel").GetInt32(), Is.Zero);
            Assert.That(report.RootElement.GetProperty("verdict").GetString(), Is.EqualTo("Same"));

            // Nothing to draw: a difference picture beside a capture that agrees reads as a failure.
            Assert.That(File.Exists(places.Native(".builds.difference.png")), Is.False, "a difference was drawn");
        });
    }

    [Test]
    public async Task SampleScreenBuilds_WhenTheTwoPicturesDiffer_ExitsRed_AndDrawsTheDifference()
    {
        using var folder = ScratchFolder.Create();
        var places = Places.In(folder);
        Picture(places.Regular(".png"), shade: 10);
        Picture(places.Native(".png"), shade: 10, oddPixel: 200);
        File.WriteAllText(places.Regular(".json"), _report);
        File.WriteAllText(places.Native(".json"), _report);

        var refused = await CompareBuildsAsync(places);

        Assert.Multiple(() =>
        {
            Assert.That(refused.ExitCode, Is.EqualTo(Refused), refused.Output);
            Assert.That(refused.Output, Does.Contain("1 of 4 pixels differ"));
            Assert.That(new FileInfo(places.Native(".builds.difference.png")).Length, Is.GreaterThan(0));
        });
    }

    // Every field of the report the two builds must agree on, one case each: which screen was drawn and out
    // of which packs, how big and at what scale, the tick it shows, what the frame drew and what its text
    // drawing did. A picture can be the same while one of these is not - the same screen drawn by another
    // backend, or a pass that drew nothing where it used to draw - which is what makes the report worth
    // comparing at all.
    [TestCase("screen", "\"samplescreen:other\"", TestName = "SampleScreenBuilds_WhenAnotherScreenWasOpened_ExitsRed")]
    [TestCase("variant", "\"modded\"", TestName = "SampleScreenBuilds_WhenTheVariantDiffers_ExitsRed")]
    [TestCase("widgets", "99", TestName = "SampleScreenBuilds_WhenAnotherNumberOfWidgetsWasLaidOut_ExitsRed")]
    [TestCase("width", "99", TestName = "SampleScreenBuilds_WhenTheWidthDiffers_ExitsRed")]
    [TestCase("height", "99", TestName = "SampleScreenBuilds_WhenTheHeightDiffers_ExitsRed")]
    [TestCase("scale", "\"5/4\"", TestName = "SampleScreenBuilds_WhenTheScaleDiffers_ExitsRed")]
    [TestCase("requestedTick", "99", TestName = "SampleScreenBuilds_WhenTheRequestedTickDiffers_ExitsRed")]
    [TestCase("publicationTick", "99", TestName = "SampleScreenBuilds_WhenTheShownTickDiffers_ExitsRed")]
    [TestCase("gpuBackend", "\"a backend of its own\"", TestName = "SampleScreenBuilds_WhenTheBackendDiffers_ExitsRed")]
    [TestCase("host.render.drawCalls", "99", TestName = "SampleScreenBuilds_WhenTheFrameMadeOtherDrawCalls_ExitsRed")]
    [TestCase("host.render.spritesDrawn", "99", TestName = "SampleScreenBuilds_WhenTheFrameDrewOtherSprites_ExitsRed")]
    [TestCase("ui.rowsDrawn", "99", TestName = "SampleScreenBuilds_WhenTheFrameDrewOtherRows_ExitsRed")]
    [TestCase("ui.uiDrawCalls", "99", TestName = "SampleScreenBuilds_WhenTheInterfaceMadeOtherDrawCalls_ExitsRed")]
    [TestCase("ui.focusedWidget", "99", TestName = "SampleScreenBuilds_WhenAnotherWidgetHadTheFocus_ExitsRed")]
    [TestCase("text.glyphsDrawn", "99", TestName = "SampleScreenBuilds_WhenOtherGlyphsWereDrawn_ExitsRed")]
    [TestCase("text.glyphsPending", "99", TestName = "SampleScreenBuilds_WhenGlyphsWereStillWaitedFor_ExitsRed")]
    [TestCase("text.atlas.glyphsCached", "99", TestName = "SampleScreenBuilds_WhenTheAtlasHeldOtherGlyphs_ExitsRed")]
    public async Task SampleScreenBuilds_WhenAStableReportFieldDiffers_ExitsRed_AndNamesIt(
        string field, string instead)
    {
        using var folder = ScratchFolder.Create();
        var places = Places.In(folder);
        Picture(places.Regular(".png"), shade: 10);
        Picture(places.Native(".png"), shade: 10);
        File.WriteAllText(places.Regular(".json"), _report);
        File.WriteAllText(places.Native(".json"), WithField(field, instead));

        var refused = await CompareBuildsAsync(places);

        Assert.Multiple(() =>
        {
            Assert.That(refused.ExitCode, Is.EqualTo(Refused), refused.Output);
            Assert.That(refused.Output, Does.Contain(field.Split('.')[^1]));
            Assert.That(refused.Output, Does.Contain(instead.Trim('"')));
        });
    }

    // The packs the run loaded and the order the passes ran in: both are arrays, whose contents and order
    // the comparison has to reach into. A published build that lost a pack, or whose passes ran in another
    // order, can draw a picture close enough to pass and is not the same run.
    [TestCase("\"packs\":[\"economicon.ui\",\"samplescreen\"]", "\"packs\":[\"economicon.ui\",\"someone-elses\"]", TestName = "SampleScreenBuilds_WhenOtherPacksWereLoaded_ExitsRed")]
    [TestCase("\"packs\":[\"economicon.ui\",\"samplescreen\"]", "\"packs\":[\"samplescreen\",\"economicon.ui\"]", TestName = "SampleScreenBuilds_WhenThePacksWereLoadedInAnotherOrder_ExitsRed")]
    [TestCase("\"pass\":\"shadows\"", "\"pass\":\"overlays\"", TestName = "SampleScreenBuilds_WhenThePassOrderDiffers_ExitsRed")]
    public async Task SampleScreenBuilds_WhenAReportedListDiffers_ExitsRed(string reported, string insteadOf)
    {
        using var folder = ScratchFolder.Create();
        var places = Places.In(folder);
        Picture(places.Regular(".png"), shade: 10);
        Picture(places.Native(".png"), shade: 10);
        Assert.That(_report, Does.Contain(reported), "the sample still reports this");
        File.WriteAllText(places.Regular(".json"), _report);
        File.WriteAllText(
            places.Native(".json"),
            _report.Replace(reported, insteadOf, StringComparison.Ordinal));

        var refused = await CompareBuildsAsync(places);

        Assert.That(refused.ExitCode, Is.EqualTo(Refused), refused.Output);
    }

    // What two runs of the same screen are allowed to differ in: how long a frame took, where on the machine
    // the files are, how many frames the run drew before its picture was taken, and what the frame the
    // picture came out of laid out again. Holding the builds to those would make the job red on a slower
    // runner, which says nothing about what was drawn (the measurements are in the script's own comment).
    [TestCase("contentRoot", "\"/published/pack\"", TestName = "SampleScreenBuilds_WhenThePacksCameFromAnotherFolder_Holds")]
    [TestCase("capture", "\"/published/fullhd.png\"", TestName = "SampleScreenBuilds_WhenThePictureWasWrittenElsewhere_Holds")]
    [TestCase("frames", "99", TestName = "SampleScreenBuilds_WhenTheRunDrewAnotherNumberOfFrames_Holds")]
    [TestCase("host.hostFrame", "99", TestName = "SampleScreenBuilds_WhenTheHostCountedItsFramesDifferently_Holds")]
    [TestCase("host.render.submittedFrame", "99", TestName = "SampleScreenBuilds_WhenAnotherFrameWasSubmitted_Holds")]
    [TestCase("host.render.completedFrame", "99", TestName = "SampleScreenBuilds_WhenAnotherFrameCompleted_Holds")]
    [TestCase("host.render.unfinishedFrames", "99", TestName = "SampleScreenBuilds_WhenMoreFramesWereStillInFlight_Holds")]
    [TestCase("host.render.fenceObservation.frames", "99", TestName = "SampleScreenBuilds_WhenMoreCompletionsWereSeen_Holds")]
    [TestCase("host.render.frameTimeMilliseconds", "9.1", TestName = "SampleScreenBuilds_WhenAFrameTookLonger_Holds")]
    [TestCase("host.render.cpuTimeToSubmitMilliseconds", "9.1", TestName = "SampleScreenBuilds_WhenSubmittingTookLonger_Holds")]
    [TestCase("ui.widgetsLaidOut", "99", TestName = "SampleScreenBuilds_WhenTheLastFrameLaidOutOtherWidgets_Holds")]
    [TestCase("ui.glyphRunsRebuilt", "99", TestName = "SampleScreenBuilds_WhenTheLastFrameRebuiltOtherGlyphRuns_Holds")]
    [TestCase("ui.rowsLaidOut", "99", TestName = "SampleScreenBuilds_WhenTheLastFrameLaidOutOtherRows_Holds")]
    [TestCase("host.slowestView.view", "\"sample:other\"", TestName = "SampleScreenBuilds_WhenAnotherViewTookLongest_Holds")]
    [TestCase("host.firstPicture.spritesSkipped", "99", TestName = "SampleScreenBuilds_WhenLessArtHadLoadedForTheFirstPicture_Holds")]
    public async Task SampleScreenBuilds_WhenOnlyATransientFieldDiffers_Holds(string field, string instead)
    {
        using var folder = ScratchFolder.Create();
        var places = Places.In(folder);
        Picture(places.Regular(".png"), shade: 10);
        Picture(places.Native(".png"), shade: 10);
        File.WriteAllText(places.Regular(".json"), _report);
        File.WriteAllText(places.Native(".json"), WithField(field, instead));

        var held = await CompareBuildsAsync(places);

        Assert.That(held.ExitCode, Is.EqualTo(Held), held.Output);
    }

    // The whole list by name, so a field added to what the builds may differ in is seen here and needs a
    // case above.
    [Test]
    public void SampleScreenBuilds_LetsTheBuildsDifferInTheseFieldsAlone()
    {
        var script = File.ReadAllText(Script);
        var from = script.IndexOf("$transient = @(", StringComparison.Ordinal);
        var list = script[from..script.IndexOf("\n)", from, StringComparison.Ordinal)];

        Assert.That(
            list.Split('\n').Skip(1).Select(field => field.Trim().Trim('\'')),
            Is.EquivalentTo(MayDiffer));
    }

    // A publish that drew nothing must be a failure and not a pass over nothing: the step before this one
    // already fails on it, and a helper that shrugged at a missing picture would hide the next such bug.
    [Test]
    public async Task SampleScreenBuilds_WhenTheNativeBuildCapturedNothing_ExitsRed_AndNamesThePictureItLookedFor()
    {
        using var folder = ScratchFolder.Create();
        var places = Places.In(folder);
        Picture(places.Regular(".png"), shade: 10);
        File.WriteAllText(places.Regular(".json"), _report);

        var refused = await CompareBuildsAsync(places);

        Assert.Multiple(() =>
        {
            Assert.That(refused.ExitCode, Is.EqualTo(Refused), refused.Output);
            Assert.That(refused.Output, Does.Contain(Named(NativeBuild)));
        });
    }

    [Test]
    public async Task SampleScreenBuilds_WhenAReportCannotBeRead_ExitsRed_AndNamesIt()
    {
        using var folder = ScratchFolder.Create();
        var places = Places.In(folder);
        Picture(places.Regular(".png"), shade: 10);
        Picture(places.Native(".png"), shade: 10);
        File.WriteAllText(places.Regular(".json"), _report);
        File.WriteAllText(places.Native(".json"), "this is not a report");

        var refused = await CompareBuildsAsync(places);

        Assert.Multiple(() =>
        {
            Assert.That(refused.ExitCode, Is.EqualTo(Refused), refused.Output);
            Assert.That(refused.Output, Does.Contain("could not be read"));
        });
    }

    private static Task<CommandResult> CompareBuildsAsync(Places places) =>
        Command.RunAsync(
            Worktree.Root,
            RunTimeout,
            "pwsh",
            [
                "-NoProfile",
                "-File",
                Script,
                "-Econ", "dotnet",
                "-Assembly", Econ,
                "-Case", FullHd,
                "-Build", NativeBuild,
                "-Captures", places.Captures,
            ]);

    /// <summary>The real sample's report with one field, named by its dotted path, reported as something else.</summary>
    private string WithField(string path, string instead)
    {
        var report = JsonNode.Parse(_report)!;
        var named = path.Split('.');
        var holding = report;
        foreach (var step in named[..^1])
        {
            holding = holding[step] ?? throw new InvalidOperationException($"{path} is not in the report");
        }

        Assert.That(holding[named[^1]], Is.Not.Null, $"{path} is in the report");
        holding[named[^1]] = JsonNode.Parse(instead);
        return report.ToJsonString();
    }

    /// <summary>A picture of one flat shade, with one pixel of another where a difference is wanted.</summary>
    private static void Picture(string path, byte shade, byte? oddPixel = null)
    {
        var pixels = new byte[PictureWidth * PictureHeight * 4];
        Array.Fill(pixels, shade);
        if (oddPixel is { } other)
        {
            Array.Fill(pixels, other, 0, 4);
        }

        using var file = File.Create(path);
        new PngEncoder().WriteRgba(file, PictureWidth, PictureHeight, pixels);
    }

    /// <summary>What this machine's capture of the full-HD case is called, from the given build.</summary>
    private static string Named(string build = "") =>
        build.Length > 0 ? $"screen-{ThisMachine.Trail}-{build}-{FullHd}" : $"screen-{ThisMachine.Trail}-{FullHd}";

    private static string Text(int number) => number.ToString(CultureInfo.InvariantCulture);

    /// <summary>The two builds' captures of one case, as they sit in the folder both wrote to.</summary>
    private sealed record Places(string Captures)
    {
        public static Places In(ScratchFolder folder)
        {
            var places = new Places(folder.PathOf("captures"));
            Directory.CreateDirectory(places.Captures);
            return places;
        }

        public string Regular(string extension) => Path.Combine(Captures, $"{Named()}{extension}");

        public string Native(string extension) => Path.Combine(Captures, $"{Named(NativeBuild)}{extension}");
    }
}
