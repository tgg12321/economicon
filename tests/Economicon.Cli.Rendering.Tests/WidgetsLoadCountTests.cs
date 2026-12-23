// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using NUnit.Framework;

namespace Economicon.Cli.Rendering.Tests;

/// <summary>
/// What a frame of the widget screen lays out again: the screen's first layout costs every widget, and after
/// it the pointer moving from widget to widget and a tooltip opening cost no layout at all, because nothing
/// a hover changes changes a widget's own size (goal.md, <c>Performance</c>). One test in its own fixture,
/// because the counts follow one another over a cycle and the scene holds a GPU device no other fixture may
/// hold at the same time.
/// </summary>
[TestFixture]
[NonParallelizable]
public sealed class WidgetsLoadCountTests
{
    // The shortest cycle the scene allows: two frames of the pointer moving, one that puts it on a button
    // and one that rests it there, which is the frame a tooltip opens in.
    private const int TooltipEveryFrames = 4;
    private const int Widgets = 100;
    private const int AreaWidth = 640;
    private const int AreaHeight = 240;

    private WidgetsLoad _load = null!;

    [OneTimeSetUp]
    public void StartTheScene() =>
        _load = WidgetsLoad.AtSize(Widgets, AreaWidth, AreaHeight, TooltipEveryFrames);

    [OneTimeTearDown]
    public void ReleaseTheScene() => _load?.Dispose();

    [Test]
    public void RunTick_OverTheFramesOfACycle_LaysOutNothingWhileTheHoverMovesAndATooltipOpens()
    {
        // The cycle's first frames move the pointer from one widget to the next.
        RunAFrame();
        var afterTheHoverMoved = WidgetsLaidOut();
        var quadsWithNoTooltip = Quads();

        // The frame before last puts the pointer on a button a tooltip belongs to, and the last rests it
        // there past the delay, which is the frame the tooltip opens in.
        RunAFrame();
        RunAFrame();
        RunAFrame();
        var afterTheTooltipOpened = WidgetsLaidOut();

        Assert.Multiple(() =>
        {
            // Every widget whose box the screen itself decides. A note's box comes from the box of the
            // widget it belongs to, which no layout knows yet, so the notes are laid out on the next one.
            Assert.That(
                FirstLayout(),
                Is.EqualTo(_load.WidgetCount - _load.Panels),
                "the screen's first layout");
            Assert.That(afterTheHoverMoved, Is.Zero, "the hover moved to another widget");
            Assert.That(afterTheTooltipOpened, Is.Zero, "a tooltip opened");
            Assert.That(TooltipIsOpen(), Is.True, "the tooltip the rested pointer opened");
            Assert.That(
                Quads(),
                Is.GreaterThan(quadsWithNoTooltip),
                "the quads of the frame the tooltip opened in");
        });
    }

    private void RunAFrame()
    {
        _load.BeforeTick();
        _load.RunTick();
    }

    private int WidgetsLaidOut() => Number("widgetsLaidOut");

    private int FirstLayout() => Number("widgetsLaidOutOnTheFirstLayout");

    private int Quads() => Number("quads");

    private bool TooltipIsOpen()
    {
        using var json = JsonDocument.Parse(_load.LastFrameJson);
        return json.RootElement.GetProperty("tooltipIsOpen").GetBoolean();
    }

    private int Number(string name)
    {
        using var json = JsonDocument.Parse(_load.LastFrameJson);
        return json.RootElement.GetProperty(name).GetInt32();
    }
}
