// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Economicon.Testing;
using NUnit.Framework;

namespace Economicon.Cli.Rendering.Tests;

/// <summary>
/// The drawn table scenario at a size the fast tier can run: the same rows changing, scrolling and re-sorting
/// as the full-size scenario, drawn with real glyphs into a small offscreen target. One fixture, because only
/// one <c>App</c> may exist in a process at a time.
/// </summary>
[TestFixture]
[NonParallelizable]
public sealed class DrawnTableLoadTests
{
    private const int WarmUpFrames = 2;
    private const int MeasuredFrames = 8;
    private const int SortEveryFrames = 3;
    private const int Rows = 200;
    private const int AreaWidth = 320;
    private const int AreaHeight = 192;

    // What the table's area shows, which is what a frame may lay out, give or take its edges.
    private const int VisibleRows = AreaHeight / DrawnTableLoad.RowHeight;

    private DrawnTableLoad _load = null!;
    private string _jsonBeforeTheFirstFrame = null!;

    [OneTimeSetUp]
    public void StartTheScene()
    {
        _load = DrawnTableLoad.AtSize(
            Rows, AreaWidth, AreaHeight, WarmUpFrames, MeasuredFrames, SortEveryFrames);
        _jsonBeforeTheFirstFrame = _load.LastFrameJson;
    }

    [OneTimeTearDown]
    public void ReleaseTheScene() => _load?.Dispose();

    [Test]
    public void LastFrameJson_BeforeTheFirstFrame_IsTheJsonNull() =>
        Assert.That(_jsonBeforeTheFirstFrame, Is.EqualTo("null"));

    [Test]
    public void RunTick_FrameAfterFrameOverSortsAndScrolls_AllocatesNothing()
    {
        var allocated = Allocation.MeasureEveryThread(
            WarmUpFrames, MeasuredFrames, RunAFrame, () => _load.BytesTheOtherThreadsAllocated);

        Assert.Multiple(() =>
        {
            Assert.That(allocated.OnTheCallingThread, Is.Zero, "the frame thread");
            Assert.That(allocated.OnOtherThreads, Is.Zero, "the other threads");
            Assert.That(_load.SortsRun, Is.GreaterThan(0), "sorts over the measured frames");
        });
    }

    [Test]
    public void LastFrameJson_AfterAFrame_ReportsWhatItLaidOutAndDrew()
    {
        RunAFrame(0);
        RunAFrame(1);

        using var json = JsonDocument.Parse(_load.LastFrameJson);
        var frame = json.RootElement;

        // The scene's own report, so a detailed test run shows what it laid out and drew.
        TestContext.Out.WriteLine(_load.LastFrameJson);

        Assert.Multiple(() =>
        {
            // A table lays out the rows its area shows and up to two beyond it, and draws what it laid out.
            Assert.That(
                frame.GetProperty("rowsLaidOut").GetInt32(),
                Is.InRange(VisibleRows, VisibleRows + 2));
            Assert.That(frame.GetProperty("widgetsLaidOut").GetInt32(), Is.EqualTo(1));
            Assert.That(frame.GetProperty("glyphRunsRebuilt").GetInt32(), Is.GreaterThan(0));
            Assert.That(frame.GetProperty("uiDrawCalls").GetInt32(), Is.GreaterThan(0));
        });
    }

    private void RunAFrame(int number)
    {
        _load.BeforeTick();
        _load.RunTick();
    }
}
