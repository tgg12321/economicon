// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Economicon.Testing;
using NUnit.Framework;

namespace Economicon.Cli.Rendering.Tests;

/// <summary>
/// The nested-container scene at a size the fast tier can run: the same widgets, changing text and scale
/// changes as the full-size scene, drawn into a small offscreen target. One fixture with one scene, because
/// only one <c>App</c> may exist in a process at a time.
/// </summary>
[TestFixture]
[NonParallelizable]
public sealed class LayoutLoadTests
{
    // Few frames and few widgets, because the owner games on this PC while agents work and every frame here
    // waits for the GPU; the scene's own 5,000-widget run at 2560x1440 is the benchmark's, not a test's.
    private const int WarmUpFrames = 2;
    private const int MeasuredFrames = 8;
    private const int ScaleEveryFrames = 3;
    private const int Widgets = 200;
    private const int AreaWidth = 320;
    private const int AreaHeight = 192;

    private LayoutLoad _load = null!;
    private string _jsonBeforeTheFirstFrame = null!;

    [OneTimeSetUp]
    public void StartTheScene()
    {
        _load = LayoutLoad.AtSize(Widgets, AreaWidth, AreaHeight, ScaleEveryFrames);
        _jsonBeforeTheFirstFrame = _load.LastFrameJson;
    }

    [OneTimeTearDown]
    public void ReleaseTheScene() => _load?.Dispose();

    [Test]
    public void LastFrameJson_BeforeTheFirstFrame_IsTheJsonNull() =>
        Assert.That(_jsonBeforeTheFirstFrame, Is.EqualTo("null"));

    [Test]
    public void RunTick_FrameAfterFrameOverScaleChanges_AllocatesNothing()
    {
        var allocated = Allocation.MeasureEveryThread(
            WarmUpFrames, MeasuredFrames, RunAFrame, () => _load.BytesTheOtherThreadsAllocated);

        Assert.Multiple(() =>
        {
            Assert.That(allocated.OnTheCallingThread, Is.Zero, "the frame thread");
            Assert.That(allocated.OnOtherThreads, Is.Zero, "the other threads");
            Assert.That(_load.ScaleChangesRun, Is.GreaterThan(0), "scale changes over the measured frames");
        });
    }

    [Test]
    public void LastFrameJson_AfterAFrame_ReportsWhatItLaidOutAndDrew()
    {
        RunAFrame(0);

        using var json = JsonDocument.Parse(_load.LastFrameJson);
        var frame = json.RootElement;

        // The scene's own report, so a detailed test run shows what it laid out and drew.
        TestContext.Out.WriteLine(_load.LastFrameJson);

        Assert.Multiple(() =>
        {
            Assert.That(frame.GetProperty("widgets").GetInt32(), Is.EqualTo(Widgets));
            Assert.That(frame.GetProperty("widgetsLaidOut").GetInt32(), Is.GreaterThan(0));
            Assert.That(
                frame.GetProperty("rowsLaidOut").GetInt32(),
                Is.InRange(1, LayoutLoad.TableVisibleRows + 2));
            Assert.That(frame.GetProperty("glyphRunsRebuilt").GetInt32(), Is.GreaterThan(0));
            Assert.That(frame.GetProperty("uiDrawCalls").GetInt32(), Is.GreaterThan(0));
        });
    }

    [Test]
    public void TheScenesShape_IsTheOneTheBudgetWasMeasuredOn()
    {
        Assert.Multiple(() =>
        {
            Assert.That(LayoutLoad.Widgets, Is.EqualTo(5_000));
            Assert.That(LayoutLoad.SceneWidth, Is.EqualTo(2_560));
            Assert.That(LayoutLoad.SceneHeight, Is.EqualTo(1_440));
        });
    }

    [TestCase(1, TestName = "AtSize_WithTooFewWidgetsToHoldTheTable_IsRefused")]
    [TestCase(0, TestName = "AtSize_WithNoWidgets_IsRefused")]
    public void AtSize_WithFewerWidgetsThanTheSceneNeeds_IsRefused(int widgets) =>
        Assert.That(
            () => LayoutLoad.AtSize(widgets, AreaWidth, AreaHeight, ScaleEveryFrames),
            Throws.TypeOf<ArgumentOutOfRangeException>());

    private void RunAFrame(int number)
    {
        _load.BeforeTick();
        _load.RunTick();
    }
}
