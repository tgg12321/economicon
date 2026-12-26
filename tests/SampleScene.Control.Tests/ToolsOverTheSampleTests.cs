// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Text.Json;
using Economicon.Cli.Tests;
using Economicon.Platform;
using NUnit.Framework;
using SampleBasePack;
using SampleScene.Run;

namespace SampleScene.Control.Tests;

/// <summary>
/// The engine's development tools in the program the owner runs: started in mod-development mode, a capture
/// that presses the key their own pack binds draws their widgets over the scene, and the same capture without
/// that key draws the scene alone. Started without the mode, the same build has no tools to open at all. The
/// run is a game's own executable, composed as a game composes one, so what holds here is what the owner
/// sees when he runs it with a window (work/m5-devtools-console/goal.md, <i>How the owner will check it</i>;
/// work/m5-mod-dev-mode/goal.md, <i>Done when</i>, "The switch").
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

    /// <summary>And what the sample's data mod over that pack calls itself, which a modded run loads too.</summary>
    private const string TheToolsDataMod = "sample.tools.mod";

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
    public void Capture_WithTheToolsOpenInTheMode_AllocatesNothingOverItsSteadyFrames()
    {
        var report = Captured(openTheTools: true);

        Assert.Multiple(() =>
        {
            Assert.That(report.GetProperty("steadyFrames").GetInt32(), Is.GreaterThan(0), "frames to count");
            Assert.That(
                report.GetProperty("steadyFrameBytes").GetInt64(),
                Is.EqualTo(SampleSceneReport.BytesSteadyFramesAllocate),
                "the step the mode adds to every frame - the watches polled, the read a save starts and the "
                + "screen a finished read puts on view - allocates nothing when nothing was saved");
        });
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
    public void Capture_InModDevelopmentMode_HoldsTheToolsOwnPackInItsLoadOrder()
    {
        var report = Captured(openTheTools: false);

        Assert.Multiple(() =>
        {
            Assert.That(report.GetProperty("developmentTools").GetBoolean(), Is.True);
            Assert.That(
                report.GetProperty("packs").EnumerateArray().Select(pack => pack.GetString()),
                Has.Member(TheToolsPack),
                "a run in the mode reads the tools' screens out of their own pack");
        });
    }

    [Test]
    public void Capture_InModDevelopmentModeOfTheModdedVariant_HoldsTheToolsDataModAfterTheirOwnPack()
    {
        var report = Captured(openTheTools: false, modded: true);

        var packs = report.GetProperty("packs").EnumerateArray().Select(pack => pack.GetString()).ToArray();
        Assert.Multiple(() =>
        {
            Assert.That(
                packs,
                Has.Member(TheToolsDataMod),
                "a modded run in the mode loads the data mod that patches the tools' own widgets");
            Assert.That(
                Array.IndexOf(packs, TheToolsDataMod),
                Is.GreaterThan(Array.IndexOf(packs, TheToolsPack)),
                "and loads it after the pack it patches, or it would patch defs no load has");
        });
    }

    [Test]
    public void Capture_OfTheModdedVariantWithoutTheMode_LoadsNoPackThatPatchesTheTools()
    {
        var report = Captured(openTheTools: false, inModDevelopment: false, modded: true);

        Assert.That(
            report.GetProperty("packs").EnumerateArray().Select(pack => pack.GetString()),
            Has.No.Member(TheToolsDataMod),
            "the tools' own pack is not read either, so there is nothing of theirs for a mod to patch");
    }

    [Test]
    public void Capture_WithoutTheModeAskedForTheTools_DrawsTheSceneAloneAndSaysTheToolsAreOff()
    {
        var report = Captured(openTheTools: true, inModDevelopment: false);

        Assert.Multiple(() =>
        {
            Assert.That(
                report.GetProperty("developmentTools").GetBoolean(),
                Is.False,
                "the same build the cases above drew the tools with composes none without the mode");
            Assert.That(report.GetProperty("toolsQuadsDrawn").GetInt32(), Is.Zero);
            Assert.That(
                report.GetProperty("packs").EnumerateArray().Select(pack => pack.GetString()),
                Has.No.Member(TheToolsPack),
                "and reads no pack of theirs");
            Assert.That(
                report.GetProperty("figuresDrawn").GetInt32(),
                Is.EqualTo(SampleSceneReport.Figures),
                "while the scene draws as ever");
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
    // JSON the program writes about what it drew. In mod-development mode unless the case is about a run
    // that was not started in it, because the tools are what every case here is about.
    private JsonElement Captured(bool openTheTools, bool inModDevelopment = true, bool modded = false)
    {
        string[] line =
        [
            "--capture", Path.Combine(_folder, "scene.png"),
            "--seed", "1",
            "--tick", Tick.ToString(CultureInfo.InvariantCulture),
            "--size", $"{Width}x{Height}",
            .. modded ? new[] { "--variant", "modded" } : [],
            .. inModDevelopment ? new[] { ModDevelopmentMode.LaunchOption } : [],
            .. openTheTools ? new[] { "--open-the-tools" } : [],
        ];
        var printed = new StringWriter();
        var complained = new StringWriter();

        var code = Program.Run(line, printed, complained);

        Assert.That(code, Is.EqualTo(ExitCode.Ok), $"{complained}{printed}");
        return JsonDocument.Parse(printed.ToString()).RootElement;
    }
}
