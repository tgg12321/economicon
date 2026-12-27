// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Economicon.Core;
using NUnit.Framework;

namespace Economicon.Quality.Tests;

/// <summary>
/// CI's check that the build games ship as drew and reported what the regular runtime did
/// (<c>.github/sample-builds.ps1</c>), run the way the NativeAOT job runs it (work/m4-sample-ci/goal.md,
/// "The existing NativeAOT job publishes and runs the sample"). The ways it could go green having compared
/// nothing - a capture one of the builds never wrote, a report that cannot be read, a field that differs in
/// a way the picture does not show - are tested here against pictures and reports made for the purpose.
/// </summary>
/// <remarks>
/// Slow, not fast: starting pwsh and a second process costs about a second, which no fast test may spend
/// (.claude/rules/tests.md, and questions.md A2 for the same reason in the capture helper's tests).
/// </remarks>
[Category("Slow")]
public class SampleBuildsTests
{
    private const int Held = 0;
    private const int Refused = 1;

    private const string BaseVariant = "base";

    // The word the NativeAOT job marks the published binary's captures with (.github/sample-capture.ps1).
    private const string NativeBuild = "aot";

    // Tiny: these tests are about the helper, not about a 1440p scene.
    private const int Width = 2;
    private const int Height = 2;

    /// <summary>Two processes and a pwsh start; a minute means something is stuck.</summary>
    private static readonly TimeSpan RunTimeout = ChildProcessTimeout.Of(TimeSpan.FromMinutes(1));

    // econ.dll is beside these tests because the project references the CLI, so it is the one the solution
    // build produced in this configuration.
    private static readonly string Econ = Path.Combine(AppContext.BaseDirectory, "econ.dll");

    private static readonly string[] MayDiffer =
    [
        "contentRoot", "capture", "hostFrame", "submittedFrame", "completedFrame", "unfinishedFrames",
        "pumpedFrame", "responseFrame", "responseSubmission", "fenceObservation", "hitches",
        "lateFrames", "slowestView", "firstPicture",
    ];

    private static readonly string Script = Path.Combine(Worktree.Root, ".github", "sample-builds.ps1");

    [Test]
    public async Task SampleBuilds_WhenBothDrewAndReportedTheSame_Holds_AndKeepsItsReportBesideTheCapture()
    {
        using var folder = ScratchFolder.Create();
        var places = Places.In(folder);
        Picture(places.Regular(".png"), shade: 10);
        Picture(places.Native(".png"), shade: 10);
        File.WriteAllText(places.Regular(".json"), Report());
        File.WriteAllText(places.Native(".json"), Report());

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
    public async Task SampleBuilds_WhenTheTwoPicturesDiffer_ExitsRed_AndDrawsTheDifference()
    {
        using var folder = ScratchFolder.Create();
        var places = Places.In(folder);
        Picture(places.Regular(".png"), shade: 10);
        Picture(places.Native(".png"), shade: 10, oddPixel: 200);
        File.WriteAllText(places.Regular(".json"), Report());
        File.WriteAllText(places.Native(".json"), Report());

        var refused = await CompareBuildsAsync(places);

        Assert.Multiple(() =>
        {
            Assert.That(refused.ExitCode, Is.EqualTo(Refused), refused.Output);
            Assert.That(refused.Output, Does.Contain("1 of 4 pixels differ"));
            Assert.That(new FileInfo(places.Native(".builds.difference.png")).Length, Is.GreaterThan(0));
        });
    }

    // Every field of the report the two builds must agree on, one case each: the capture specification, what
    // drew it, the tick it shows, what the frame drew and the order the passes ran in. A picture can be the
    // same while one of these is not - the same scene drawn by a different backend, or a pass that drew
    // nothing where it used to draw - which is what makes the report worth comparing at all.
    [TestCase("\"seed\":1", "\"seed\":2", TestName = "SampleBuilds_WhenTheSeedDiffers_ExitsRed")]
    [TestCase("\"width\":2", "\"width\":3", TestName = "SampleBuilds_WhenTheWidthDiffers_ExitsRed")]
    [TestCase("\"height\":2", "\"height\":3", TestName = "SampleBuilds_WhenTheHeightDiffers_ExitsRed")]
    [TestCase("\"variant\":\"base\"", "\"variant\":\"modded\"", TestName = "SampleBuilds_WhenTheVariantDiffers_ExitsRed")]
    [TestCase("\"requestedTick\":120", "\"requestedTick\":121", TestName = "SampleBuilds_WhenTheRequestedTickDiffers_ExitsRed")]
    [TestCase("\"publicationTick\":120", "\"publicationTick\":121", TestName = "SampleBuilds_WhenTheShownTickDiffers_ExitsRed")]
    [TestCase("\"gpuBackend\":\"vulkan\"", "\"gpuBackend\":\"direct3d12\"", TestName = "SampleBuilds_WhenTheBackendDiffers_ExitsRed")]
    [TestCase("\"spritesDrawn\":11", "\"spritesDrawn\":10", TestName = "SampleBuilds_WhenADrawingCountDiffers_ExitsRed")]
    [TestCase("\"pass\":\"scene\"", "\"pass\":\"overlays\"", TestName = "SampleBuilds_WhenThePassOrderDiffers_ExitsRed")]
    [TestCase("\"packs\":[\"sample\"", "\"packs\":[\"other\"", TestName = "SampleBuilds_WhenThePacksLoadedDiffer_ExitsRed")]
    public async Task SampleBuilds_WhenAStableReportFieldDiffers_ExitsRed_AndNamesIt(
        string reported, string insteadOf)
    {
        using var folder = ScratchFolder.Create();
        var places = Places.In(folder);
        Picture(places.Regular(".png"), shade: 10);
        Picture(places.Native(".png"), shade: 10);
        File.WriteAllText(places.Regular(".json"), Report());
        File.WriteAllText(places.Native(".json"), Report().Replace(reported, insteadOf, StringComparison.Ordinal));

        var refused = await CompareBuildsAsync(places);

        Assert.Multiple(() =>
        {
            Assert.That(refused.ExitCode, Is.EqualTo(Refused), refused.Output);
            Assert.That(refused.Output, Does.Contain(insteadOf.Split(':')[^1].Trim('"', '[')));
        });
    }

    // What two runs of the same scene are allowed to differ in: how long a frame took, where on the machine
    // the files are, and which frame of the host's own count the picture came out of. Holding the builds to
    // those would make the job red on a slower runner, which says nothing about what was drawn.
    [TestCase("\"frameTimeMilliseconds\":2.4911", "\"frameTimeMilliseconds\":9.1", TestName = "SampleBuilds_WhenAFrameTookLonger_Holds")]
    [TestCase("\"cpuTimeToSubmitMilliseconds\":2.5", "\"cpuTimeToSubmitMilliseconds\":7.5", TestName = "SampleBuilds_WhenSubmittingTookLonger_Holds")]
    [TestCase("\"contentRoot\":\"/regular/pack\"", "\"contentRoot\":\"/published/pack\"", TestName = "SampleBuilds_WhenThePacksCameFromAnotherFolder_Holds")]
    [TestCase("\"capture\":\"/regular/base.png\"", "\"capture\":\"/published/base.png\"", TestName = "SampleBuilds_WhenThePictureWasWrittenElsewhere_Holds")]
    [TestCase("\"hostFrame\":7", "\"hostFrame\":9", TestName = "SampleBuilds_WhenTheHostCountedItsFramesDifferently_Holds")]
    [TestCase("\"submittedFrame\":7", "\"submittedFrame\":9", TestName = "SampleBuilds_WhenAnotherFrameWasSubmitted_Holds")]
    [TestCase("\"completedFrame\":7", "\"completedFrame\":9", TestName = "SampleBuilds_WhenAnotherFrameCompleted_Holds")]
    [TestCase("\"unfinishedFrames\":1", "\"unfinishedFrames\":2", TestName = "SampleBuilds_WhenMoreFramesWereStillInFlight_Holds")]
    [TestCase("\"fenceObservation\":{\"frames\":9,", "\"fenceObservation\":{\"frames\":13,", TestName = "SampleBuilds_WhenMoreCompletionsWereSeen_Holds")]
    [TestCase("\"responseSubmission\":55", "\"responseSubmission\":38", TestName = "SampleBuilds_WhenAnotherSubmissionCarriedTheResponse_Holds")]
    [TestCase("\"hitches\":{\"total\":0,", "\"hitches\":{\"total\":1,", TestName = "SampleBuilds_WhenAFrameWentOverItsBudget_Holds")]
    [TestCase("\"lateFrames\":{\"total\":0,\"latestCause\":\"not-late\"", "\"lateFrames\":{\"total\":4,\"latestCause\":\"not-explained\"", TestName = "SampleBuilds_WhenOneRunHadLateFrames_Holds")]
    [TestCase("\"slowestView\":{\"view\":\"sample:scene\"", "\"slowestView\":{\"view\":\"sample:other\"", TestName = "SampleBuilds_WhenAnotherViewTookLongest_Holds")]
    [TestCase("\"firstPicture\":{\"frame\":1,\"spritesSkipped\":0", "\"firstPicture\":{\"frame\":1,\"spritesSkipped\":8", TestName = "SampleBuilds_WhenLessArtHadLoadedForTheFirstPicture_Holds")]
    public async Task SampleBuilds_WhenOnlyATransientFieldDiffers_Holds(string reported, string insteadOf)
    {
        using var folder = ScratchFolder.Create();
        var places = Places.In(folder);
        Picture(places.Regular(".png"), shade: 10);
        Picture(places.Native(".png"), shade: 10);
        File.WriteAllText(places.Regular(".json"), Report());
        File.WriteAllText(places.Native(".json"), Report().Replace(reported, insteadOf, StringComparison.Ordinal));

        var held = await CompareBuildsAsync(places);

        Assert.That(held.ExitCode, Is.EqualTo(Held), held.Output);
    }

    // The whole list by name, so a field added to what the builds may differ in is seen here and needs a case above.
    [Test]
    public void SampleBuilds_LetsTheBuildsDifferInTheseFieldsAlone()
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
    public async Task SampleBuilds_WhenTheNativeBuildCapturedNothing_ExitsRed_AndNamesThePictureItLookedFor()
    {
        using var folder = ScratchFolder.Create();
        var places = Places.In(folder);
        Picture(places.Regular(".png"), shade: 10);
        File.WriteAllText(places.Regular(".json"), Report());

        var refused = await CompareBuildsAsync(places);

        Assert.Multiple(() =>
        {
            Assert.That(refused.ExitCode, Is.EqualTo(Refused), refused.Output);
            Assert.That(refused.Output, Does.Contain(ThisMachine.SampleNamed(BaseVariant, NativeBuild)));
        });
    }

    [Test]
    public async Task SampleBuilds_WhenAReportCannotBeRead_ExitsRed_AndNamesIt()
    {
        using var folder = ScratchFolder.Create();
        var places = Places.In(folder);
        Picture(places.Regular(".png"), shade: 10);
        Picture(places.Native(".png"), shade: 10);
        File.WriteAllText(places.Regular(".json"), Report());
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
                "-Variant", BaseVariant,
                "-Build", NativeBuild,
                "-Captures", places.Captures,
            ]);

    /// <summary>A picture of one flat shade, with one pixel of another where a difference is wanted.</summary>
    private static void Picture(string path, byte shade, byte? oddPixel = null)
    {
        var pixels = new byte[Width * Height * 4];
        Array.Fill(pixels, shade);
        if (oddPixel is { } other)
        {
            Array.Fill(pixels, other, 0, 4);
        }

        using var file = File.Create(path);
        new PngEncoder().WriteRgba(file, Width, Height, pixels);
    }

    /// <summary>
    /// A report of the shape the sample writes (samples/SampleScene.Run/SampleSceneReport.cs): the capture
    /// specification, the packs, what the frame drew, and the host's own report nested whole, with the
    /// passes in the order they ran. The cases above change one field of it.
    /// </summary>
    private static string Report() =>
        """
        {"contentRoot":"/regular/pack","packs":["sample","sample.scene"],"variant":"base","seed":1,
        "capture":"/regular/base.png","width":2,"height":2,"frames":4,"requestedTick":120,
        "publicationTick":120,"spritesDrawn":11,"spritesSkipped":0,"figuresDrawn":8,"glyphsDrawn":3,
        "glyphsPending":0,"gpuBackend":"vulkan","host":{"hostFrame":7,"refusedOrders":0,
        "hitches":{"total":0,"captured":[]},
        "lateFrames":{"total":0,"latestCause":"not-late"},"slowestView":{"view":"sample:scene"},
        "firstPicture":{"frame":1,"spritesSkipped":0},
        "publicationTick":120,"responseSubmission":55,"render":{"submittedFrame":7,"completedFrame":7,"unfinishedFrames":1,
        "frameTimeMilliseconds":2.4911,"cpuTimeToSubmitMilliseconds":2.5,"targetWidth":2,"targetHeight":2,
        "drawCalls":3,"spritesDrawn":11,"spritesSkipped":0,
        "fenceObservation":{"frames":9,"delayMilliseconds":0.1},
        "passes":[{"pass":"shadows","drawCalls":0},{"pass":"scene","drawCalls":2},{"pass":"ui","drawCalls":1}]}}}
        """.ReplaceLineEndings(string.Empty);

    /// <summary>The two builds' captures of one variant, as they sit in the folder both wrote to.</summary>
    private sealed record Places(string Captures)
    {
        public static Places In(ScratchFolder folder)
        {
            var places = new Places(folder.PathOf("captures"));
            Directory.CreateDirectory(places.Captures);
            return places;
        }

        public string Regular(string extension) =>
            Path.Combine(Captures, $"{ThisMachine.SampleNamed(BaseVariant)}{extension}");

        public string Native(string extension) =>
            Path.Combine(Captures, $"{ThisMachine.SampleNamed(BaseVariant, NativeBuild)}{extension}");
    }
}
