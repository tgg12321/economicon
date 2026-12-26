// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using NUnit.Framework;

namespace SampleScene.Run.WithoutTheTools.Tests;

/// <summary>
/// What a release build of the sample has of the development tools: nothing. A development build is one whose
/// own program composes them (work/m5-devtools-console/progress.md, T6, the decision record), and this
/// assembly is the same program compiled with them left out, so these tests are run against a release build
/// of it rather than against a description of one.
/// </summary>
/// <remarks>
/// Not parallel, and slow: a run owns a real device and draws the scene ready before it reports, which is
/// seconds and not the fast tier's one. What every gate gets from this project without running a test is
/// that the release build compiles at all (.claude/rules/tests.md).
/// </remarks>
[TestFixture]
[NonParallelizable]
[Category("Slow")]
public sealed class ReleaseBuildOfTheSampleTests
{
    /// <summary>Room for the tools' panel, had this build any, and the scene behind it.</summary>
    private const int Width = 1024;
    private const int Height = 768;

    /// <summary>The tick the capture is taken at: enough for the scene to have published its figures.</summary>
    private const long Tick = 5;

    /// <summary>How many frames a run draws before it reports, as the program's own entry point asks for.</summary>
    private const int Frames = 4;

    /// <summary>
    /// The assembly the tools live in, named rather than referenced: naming the type would load it, and this
    /// whole project is the release build that must not hold it.
    /// </summary>
    private const string TheToolsAssembly = "Economicon.DevTools";

    /// <summary>What the tools' own pack calls itself, which this build's load order must not name.</summary>
    private const string TheToolsPack = "economicon.devtools";

    /// <summary>How long a run waits for its pictures to reach the GPU before it gives up.</summary>
    private static readonly TimeSpan LongestUploadWait = TimeSpan.FromSeconds(30);

    private string _folder = null!;

    [SetUp]
    public void NameACaptureFolder()
    {
        _folder = Path.Combine(Path.GetTempPath(), "sample-release-" + Path.GetRandomFileName());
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

    [Test]
    public void Draw_OfThisBuild_SaysItComposedNoDevelopmentToolsAndLoadedNoPackOfTheirs()
    {
        var report = Captured(openTheTools: false);

        Assert.Multiple(() =>
        {
            Assert.That(report.DevelopmentTools, Is.False, "this build composes none");
            Assert.That(report.Packs, Has.No.Member(TheToolsPack), "so its load order has no pack of theirs");
            Assert.That(report.TunablesListed, Is.Null, "and no panel of theirs lists its world's tunables");
        });
    }

    [Test]
    public void Draw_OfThisBuildAskedToOpenTheTools_DrawsTheSceneAloneRatherThanOpeningAnything()
    {
        var report = Captured(openTheTools: true);

        Assert.Multiple(() =>
        {
            Assert.That(report.ToolsDrawn, Is.EqualTo(default(ToolsDrawn)));
            Assert.That(report.FiguresDrawn, Is.EqualTo(SampleSceneReport.Figures), "the scene drew as ever");
            Assert.That(report.Complete, Is.True);
        });
    }

    [Test]
    public void Draw_OfThisBuild_AllocatesNothingOverItsSteadyFrames()
    {
        var report = Captured(openTheTools: false);

        Assert.Multiple(() =>
        {
            Assert.That(report.SteadyFrames, Is.GreaterThan(0), "there were frames to count");
            Assert.That(
                report.SteadyFrameBytes,
                Is.EqualTo(SampleSceneReport.BytesSteadyFramesAllocate),
                "which is the number a build that ships the tools is held to with the mode off");
        });
    }

    [Test]
    public void Draw_OfThisBuild_LoadsNoToolsAssembly()
    {
        _ = Captured(openTheTools: true);

        Assert.That(
            AppDomain.CurrentDomain.GetAssemblies().Select(each => each.GetName().Name),
            Has.None.EqualTo(TheToolsAssembly),
            "nothing this build compiles reaches the tools, so a run of it never loads them");
    }

    // One capture of this build of the sample, run the way the program's own entry point runs one.
    private SampleSceneReport Captured(bool openTheTools)
    {
        var arguments = SampleSceneArguments.Parse(
            [
                "--capture", Path.Combine(_folder, "scene.png"),
                "--seed", "1",
                "--tick", Tick.ToString(CultureInfo.InvariantCulture),
                "--size", $"{Width}x{Height}",
                .. openTheTools ? new[] { "--open-the-tools" } : [],
            ],
            out var refusal);
        Assert.That(arguments, Is.Not.Null, refusal);
        var complained = new StringWriter();

        var report = SampleSceneRun.Draw(
            arguments, Frames, LongestUploadWait, complained, SampleSceneRun.BesideTheProgram);

        Assert.That(report.Complete, Is.True, complained.ToString());
        return report;
    }
}
