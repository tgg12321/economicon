// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Text.Json;
using Economicon.Cli.Tests;
using NUnit.Framework;
using SampleBasePack;
using SampleScene.Run;

namespace SampleScene.Control.Tests;

/// <summary>
/// The engine's development tools in the program the owner runs: a capture that presses the key their own
/// pack binds draws their widgets over the scene, and the same capture without it draws the scene alone. The
/// run is a game's own executable, composed as a game composes one, so what holds here is what the owner
/// sees when he runs it with a window (work/m5-devtools-console/goal.md, <i>How the owner will check it</i>).
/// </summary>
/// <remarks>
/// Not parallel: a run owns a real device, and SDL's state is process-wide, so one host may exist at a time
/// in this assembly. Slow: each case loads the packs, makes that device and draws the scene and the tools
/// ready, which is seconds and not the fast tier's one (.claude/rules/tests.md).
/// </remarks>
[TestFixture]
[NonParallelizable]
[Category("Slow")]
public sealed class ToolsOverTheSampleTests
{
    /// <summary>Room for the tools' own panel, which is 900 by 700 logical pixels, and the scene behind it.</summary>
    private const int Width = 1024;
    private const int Height = 768;

    /// <summary>The tick the capture is taken at: enough for the scene to have published its figures.</summary>
    private const long Tick = 5;

    /// <summary>What the tools' own pack calls itself, which a development build's load order holds.</summary>
    private const string TheToolsPack = "economicon.devtools";

    private string _folder = null!;

    [SetUp]
    public void NameACaptureFolder()
    {
        _folder = Path.Combine(Path.GetTempPath(), "sample-tools-" + Path.GetRandomFileName());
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
    public void Capture_WithTheKeyTheToolsPackBindsPressed_DrawsTheirWidgetsOverTheScenesOwn()
    {
        var report = Captured(openTheTools: true);

        Assert.Multiple(() =>
        {
            Assert.That(
                report.GetProperty("toolsQuadsDrawn").GetInt32(),
                Is.GreaterThan(0),
                "the tools' own widgets were drawn");
            Assert.That(
                report.GetProperty("toolsGlyphsDrawn").GetInt32(),
                Is.GreaterThan(0),
                "and what they say was written over the scene");
            Assert.That(
                report.GetProperty("figuresDrawn").GetInt32(),
                Is.EqualTo(SampleSceneReport.Figures),
                "with the scene still drawing underneath them");
        });
    }

    [Test]
    public void Capture_WithTheToolsOpen_ListsTheRunsOwnTunableInTheirPanel()
    {
        var report = Captured(openTheTools: true);

        Assert.That(
            report.GetProperty("tunablesListed").GetString(),
            Is.EqualTo(FormattableString.Invariant(
                $"{SampleSceneModule.EastSpan} whole {SampleSceneModule.NarrowestEastSpan} to {SampleSceneModule.WidestEastSpan} = {SampleSceneModule.DefaultEastSpan}")),
            "the panel lists what the run's own world registered, not a line the program wrote down");
    }

    [Test]
    public void Capture_WithThatKeyLeftAlone_DrawsTheSceneAlone()
    {
        var report = Captured(openTheTools: false);

        Assert.Multiple(() =>
        {
            Assert.That(report.GetProperty("toolsQuadsDrawn").GetInt32(), Is.Zero);
            Assert.That(report.GetProperty("toolsGlyphsDrawn").GetInt32(), Is.Zero);
            Assert.That(
                report.GetProperty("figuresDrawn").GetInt32(), Is.EqualTo(SampleSceneReport.Figures));
        });
    }

    [Test]
    public void Capture_OfADevelopmentBuild_HoldsTheToolsOwnPackInItsLoadOrder()
    {
        var report = Captured(openTheTools: false);

        Assert.Multiple(() =>
        {
            Assert.That(report.GetProperty("developmentTools").GetBoolean(), Is.True);
            Assert.That(
                report.GetProperty("packs").EnumerateArray().Select(pack => pack.GetString()),
                Has.Member(TheToolsPack),
                "a development build reads the tools' screens out of their own pack");
        });
    }

    [Test]
    public void Run_WithAWindowAndTheToolsOpen_DrawsThemOverTheSceneInTheWindowsOwnFrames()
    {
        using var run = ControlledRun.StartWithTheToolsOpen(_folder, Width, Height, Tick);
        using var client = ControlCaller.ConnectTo(_folder);

        _ = client.Call("world:step");
        _ = client.Call("host:stop", id: 2);

        Assert.That(run.FinishesWell(), Is.EqualTo(ExitCode.Ok));
        var report = JsonDocument.Parse(run.Reported).RootElement;
        Assert.Multiple(() =>
        {
            Assert.That(report.GetProperty("toolsQuadsDrawn").GetInt32(), Is.GreaterThan(0));
            Assert.That(report.GetProperty("toolsGlyphsDrawn").GetInt32(), Is.GreaterThan(0));
            Assert.That(
                report.GetProperty("figuresDrawn").GetInt32(),
                Is.EqualTo(SampleSceneReport.Figures),
                "with the scene still drawing underneath them");
        });
    }

    // One capture of the sample, run as the owner runs it and read as an agent reads it: the one line of
    // JSON the program writes about what it drew.
    private JsonElement Captured(bool openTheTools)
    {
        string[] line =
        [
            "--capture", Path.Combine(_folder, "scene.png"),
            "--seed", "1",
            "--tick", Tick.ToString(CultureInfo.InvariantCulture),
            "--size", $"{Width}x{Height}",
        ];
        var printed = new StringWriter();
        var complained = new StringWriter();

        var code = Program.Run(openTheTools ? [.. line, "--open-the-tools"] : line, printed, complained);

        Assert.That(code, Is.EqualTo(ExitCode.Ok), $"{complained}{printed}");
        return JsonDocument.Parse(printed.ToString()).RootElement;
    }
}
