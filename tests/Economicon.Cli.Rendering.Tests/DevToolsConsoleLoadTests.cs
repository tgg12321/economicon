// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Economicon.Testing;
using NUnit.Framework;

namespace Economicon.Cli.Rendering.Tests;

/// <summary>
/// The development tools open over the drawn table with one console line run on every frame, at a size the
/// fast tier can run: the same table, the same tools out of the same data pack and the same line run every
/// frame as the full-size scene, drawn into a small hidden window. The closed row is
/// <see cref="DevToolsConsoleClosedLoadTests"/>; the two are fixtures of their own because only one
/// <c>App</c> may exist in a process at a time.
/// </summary>
[TestFixture]
[NonParallelizable]
public sealed class DevToolsConsoleLoadTests
{
    // Few frames and a small table, because the owner games on this PC while agents work and every frame here
    // waits for the GPU; the 10,000 frames of a 10,000-row table at 2560x1440 are the benchmark's.
    private const int WarmUpFrames = 2;
    private const int MeasuredFrames = 8;
    private const int SortEveryFrames = 3;
    private const int Rows = 200;
    // The window is the scene's own 2560 by 1440: the tools lay themselves out over the whole of it, and a
    // window narrow enough for a fast test leaves their console's Run button covered by the widget beside it,
    // where no real pointer could reach it either (ToolsOverTheControlApi lays them out at this width too).
    // What keeps this test in the fast tier is the frames and the rows, not the pixels.
    private const int AreaWidth = DevToolsConsoleLoad.SceneWidth;
    private const int AreaHeight = DevToolsConsoleLoad.SceneHeight;

    private DevToolsConsoleLoad _load = null!;
    private string _jsonBeforeTheFirstFrame = null!;

    [OneTimeSetUp]
    public void StartTheScene()
    {
        _load = DevToolsConsoleLoad.AtSize(
            toolsOpen: true, Rows, AreaWidth, AreaHeight, WarmUpFrames, MeasuredFrames, SortEveryFrames);
        _jsonBeforeTheFirstFrame = _load.LastFrameJson;
    }

    [OneTimeTearDown]
    public void ReleaseTheScene() => _load?.Dispose();

    [Test]
    public void LastFrameJson_BeforeTheFirstFrame_IsTheJsonNull() =>
        Assert.That(_jsonBeforeTheFirstFrame, Is.EqualTo("null"));

    /// <summary>
    /// The whole run: a frame that lays the table out, lays the tools out, runs a console line and draws both
    /// touches the heap not at all, on the frame thread and on every thread it hands work to. A frame that
    /// allocated per console line would hitch the game every time a developer held the key down.
    /// </summary>
    [Test]
    public void RunTick_FrameAfterFrameWithTheToolsOpenAndALineRunEachFrame_AllocatesNothing()
    {
        var linesRun = _load.ConsoleLinesRun;

        var allocated = Allocation.MeasureEveryThread(
            WarmUpFrames, MeasuredFrames, RunAFrame, () => _load.BytesTheOtherThreadsAllocated);

        Assert.Multiple(() =>
        {
            Assert.That(allocated.OnTheCallingThread, Is.Zero, "the frame thread");
            Assert.That(allocated.OnOtherThreads, Is.Zero, "the glyph, upload and loading threads");
            Assert.That(
                _load.ConsoleLinesRun - linesRun,
                Is.EqualTo(WarmUpFrames + MeasuredFrames),
                "one console line on every one of those frames");
        });
    }

    /// <summary>
    /// What makes this scene the one the goal asks for: the tools really open over the table, one line of the
    /// console run on every frame, and the table the drawn table's own. A row whose tools never opened would
    /// measure the bare table and report it as the tools' cost.
    /// </summary>
    [Test]
    public void RunTick_OverARun_KeepsTheToolsOpenAndRunsOneLineAFrame()
    {
        RunFrames(WarmUpFrames + MeasuredFrames);

        Assert.Multiple(() =>
        {
            Assert.That(_load.ToolsAreOpen, Is.True, "the tools over the table");
            Assert.That(_load.FramesRun, Is.GreaterThan(0), "the frames the pass ran");
            Assert.That(
                _load.ConsoleLinesRun,
                Is.EqualTo(_load.FramesRun),
                "one console line a frame over the whole pass");
            Assert.That(_load.LinesRefused, Is.Zero, "console lines the tools would not run");
            Assert.That(_load.TableRows, Is.EqualTo(Rows), "the rows the table's source holds");
            Assert.That(_load.ToolsGlyphsDrawn, Is.GreaterThan(0), "the characters of the tools a frame drew");
        });
    }

    [Test]
    public void Faults_AfterARunInsideItsLimits_FindsNothingWrong()
    {
        RunFrames(WarmUpFrames + MeasuredFrames);

        Assert.That(_load.Faults(), Is.Empty);
    }

    [Test]
    public void LastFrameJson_AfterARun_ReportsTheTableTheToolsAndTheLinesRun()
    {
        RunFrames(WarmUpFrames + MeasuredFrames);

        using var json = JsonDocument.Parse(_load.LastFrameJson);
        var frame = json.RootElement;

        // The scene's own report, so a detailed test run shows what it laid out, ran and drew.
        TestContext.Out.WriteLine(_load.LastFrameJson);

        Assert.Multiple(() =>
        {
            Assert.That(frame.GetProperty("toolsAreOpen").GetBoolean(), Is.True);
            Assert.That(frame.GetProperty("consoleLinesRun").GetInt64(), Is.GreaterThan(0));
            Assert.That(frame.GetProperty("linesRefused").GetInt64(), Is.Zero);
            Assert.That(frame.GetProperty("tableRows").GetInt32(), Is.EqualTo(Rows));
            Assert.That(frame.GetProperty("rowsLaidOut").GetInt32(), Is.GreaterThan(0));
            Assert.That(frame.GetProperty("toolsQuads").GetInt32(), Is.GreaterThan(0));
            Assert.That(frame.GetProperty("toolsGlyphs").GetInt32(), Is.GreaterThan(0));
            Assert.That(frame.GetProperty("uiDrawCalls").GetInt32(), Is.GreaterThan(0));
        });
    }

    [Test]
    public void TheScenesShape_IsTheOneTheBudgetWasMeasuredOn()
    {
        Assert.Multiple(() =>
        {
            Assert.That(DevToolsConsoleLoad.SceneWidth, Is.EqualTo(2_560));
            Assert.That(DevToolsConsoleLoad.SceneHeight, Is.EqualTo(1_440));
            Assert.That(DevToolsConsoleLoad.LinesAFrame, Is.EqualTo(1), "one console line run at every frame");
        });
    }

    private void RunFrames(int frames)
    {
        for (var frame = 0; frame < frames; frame++)
        {
            RunAFrame(frame);
        }
    }

    private void RunAFrame(int number)
    {
        _ = number;
        _load.BeforeTick();
        _load.RunTick();
    }
}
