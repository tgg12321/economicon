// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Testing;
using NUnit.Framework;

namespace Economicon.Cli.Rendering.Tests;

/// <summary>
/// The same scene with the tools closed, which is the row the open one's added cost is read against: the
/// tools are composed over the table and every frame asks them whether their key was pressed, and nothing of
/// theirs is laid out, run or drawn. A fixture of its own because only one <c>App</c> may exist in a process
/// at a time.
/// </summary>
[TestFixture]
[NonParallelizable]
public sealed class DevToolsConsoleClosedLoadTests
{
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

    [OneTimeSetUp]
    public void StartTheScene() =>
        _load = DevToolsConsoleLoad.AtSize(
            toolsOpen: false, Rows, AreaWidth, AreaHeight, WarmUpFrames, MeasuredFrames, SortEveryFrames);

    [OneTimeTearDown]
    public void ReleaseTheScene() => _load?.Dispose();

    [Test]
    public void RunTick_FrameAfterFrameWithTheToolsClosed_AllocatesNothing()
    {
        var allocated = Allocation.MeasureEveryThread(
            WarmUpFrames, MeasuredFrames, RunAFrame, () => _load.BytesTheOtherThreadsAllocated);

        Assert.Multiple(() =>
        {
            Assert.That(allocated.OnTheCallingThread, Is.Zero, "the frame thread");
            Assert.That(allocated.OnOtherThreads, Is.Zero, "the glyph, upload and loading threads");
        });
    }

    /// <summary>
    /// The closed row really is the same table with the tools shut: nothing of theirs is run or drawn, so the
    /// difference between the two rows' medians is what opening them costs and nothing else.
    /// </summary>
    [Test]
    public void RunTick_OverARun_KeepsTheToolsClosedAndRunsNoLine()
    {
        RunFrames(WarmUpFrames + MeasuredFrames);

        Assert.Multiple(() =>
        {
            Assert.That(_load.ToolsAreOpen, Is.False, "the tools over the table");
            Assert.That(_load.ConsoleLinesRun, Is.Zero, "console lines run with the tools shut");
            Assert.That(_load.ToolsGlyphsDrawn, Is.Zero, "characters of the tools drawn with them shut");
            Assert.That(_load.TableRows, Is.EqualTo(Rows), "the rows the table's source holds");
            // At least this test's own frames: the fixture's tests share one scene, so whichever ran before
            // this one has frames of its own in the count.
            Assert.That(
                _load.FramesRun,
                Is.GreaterThanOrEqualTo(WarmUpFrames + MeasuredFrames),
                "the frames the pass ran");
        });
    }

    [Test]
    public void Faults_AfterARunInsideItsLimits_FindsNothingWrong()
    {
        RunFrames(WarmUpFrames + MeasuredFrames);

        Assert.That(_load.Faults(), Is.Empty);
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
