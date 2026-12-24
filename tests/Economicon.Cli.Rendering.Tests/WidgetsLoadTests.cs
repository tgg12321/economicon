// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Economicon.Testing;
using NUnit.Framework;

namespace Economicon.Cli.Rendering.Tests;

/// <summary>
/// The screen of every widget kind at a size the fast tier can run: the same panels, the same pointer walking
/// from widget to widget and the same tooltip openings as the full-size scene, drawn into a small offscreen
/// target. One fixture with one scene, because only one <c>App</c> may exist in a process at a time.
/// </summary>
[TestFixture]
[NonParallelizable]
public sealed class WidgetsLoadTests
{
    // Few frames and few widgets, because the owner games on this PC while agents work and every frame here
    // waits for the GPU; the scene's own 2,000-widget run at 2560x1440 is the benchmark's, not a test's.
    private const int WarmUpFrames = 4;
    private const int MeasuredFrames = 8;

    // A short cycle, so the measured frames hold tooltip openings of their own rather than one every thirty.
    private const int TooltipEveryFrames = 4;
    private const int Widgets = 100;
    private const int AreaWidth = 640;
    private const int AreaHeight = 240;

    private WidgetsLoad _load = null!;
    private string _jsonBeforeTheFirstFrame = null!;

    [OneTimeSetUp]
    public void StartTheScene()
    {
        _load = WidgetsLoad.AtSize(Widgets, AreaWidth, AreaHeight, TooltipEveryFrames);
        _jsonBeforeTheFirstFrame = _load.LastFrameJson;
    }

    [OneTimeTearDown]
    public void ReleaseTheScene() => _load?.Dispose();

    [Test]
    public void LastFrameJson_BeforeTheFirstFrame_IsTheJsonNull() =>
        Assert.That(_jsonBeforeTheFirstFrame, Is.EqualTo("null"));

    [Test]
    public void RunTick_FrameAfterFrameOverTooltipOpenings_AllocatesNothing()
    {
        var opened = _load.TooltipsOpened;

        var allocated = Allocation.MeasureEveryThread(
            WarmUpFrames, MeasuredFrames, RunAFrame, () => _load.BytesTheOtherThreadsAllocated);

        Assert.Multiple(() =>
        {
            Assert.That(allocated.OnTheCallingThread, Is.Zero, "the frame thread");
            Assert.That(allocated.OnOtherThreads, Is.Zero, "the other threads");
            Assert.That(
                _load.TooltipsOpened - opened,
                Is.GreaterThan(0),
                "tooltips opened over the warmed and measured frames");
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
            Assert.That(frame.GetProperty("panels").GetInt32(), Is.EqualTo(_load.Panels));
            // Every panel's list and its table lay out the rows they show. The last panel's table is the one
            // exception: the labels that make the widget count exact leave its tabs less room.
            Assert.That(
                frame.GetProperty("rowsLaidOut").GetInt32(),
                Is.InRange(
                    (((2 * _load.Panels) - 1) * WidgetPanels.RowsShown) + 1,
                    2 * _load.Panels * WidgetPanels.RowsShown),
                "the rows the lists and the tables laid out");
            Assert.That(
                frame.GetProperty("tabsLaidOut").GetInt32(),
                Is.EqualTo(_load.Panels * WidgetPanels.TabsPerPanel),
                "the tab headers the screen laid out");
            // The whole screen is two draw calls, its quads and then the glyphs over them, and a pointer that
            // only moved costs the one hit test that found what it is over.
            Assert.That(frame.GetProperty("uiDrawCalls").GetInt32(), Is.EqualTo(2), "the draw calls");
            Assert.That(frame.GetProperty("hitTests").GetInt32(), Is.EqualTo(1), "the hit tests");
        });
    }

    [Test]
    public void TheScenesShape_IsTheOneTheBudgetWasMeasuredOn()
    {
        Assert.Multiple(() =>
        {
            Assert.That(WidgetsLoad.Widgets, Is.EqualTo(2_000));
            Assert.That(WidgetsLoad.SceneWidth, Is.EqualTo(2_560));
            Assert.That(WidgetsLoad.SceneHeight, Is.EqualTo(1_440));
            Assert.That(WidgetsLoad.TooltipEveryFrames, Is.EqualTo(30));
        });
    }

    [TestCase(11, TestName = "AtSize_WithTooFewWidgetsToHoldOnePanel_IsRefused")]
    [TestCase(0, TestName = "AtSize_WithNoWidgets_IsRefused")]
    public void AtSize_WithFewerWidgetsThanTheSceneNeeds_IsRefused(int widgets) =>
        Assert.That(
            () => WidgetsLoad.AtSize(widgets, AreaWidth, AreaHeight, TooltipEveryFrames),
            Throws.TypeOf<ArgumentOutOfRangeException>());

    [Test]
    public void AtSize_WithACycleTooShortToRestThePointer_IsRefused() =>
        Assert.That(
            () => WidgetsLoad.AtSize(Widgets, AreaWidth, AreaHeight, tooltipEveryFrames: 2),
            Throws.TypeOf<ArgumentOutOfRangeException>());

    private void RunAFrame(int number)
    {
        _load.BeforeTick();
        _load.RunTick();
    }
}
