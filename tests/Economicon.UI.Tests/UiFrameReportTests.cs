// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Economicon.Render;
using NUnit.Framework;

namespace Economicon.UI.Tests;

/// <summary>
/// What one frame of interface did, as four numbers an agent can read without a window: the widgets it laid
/// out again, the glyph runs it built again, the draw calls its pass issued and the hit tests the pointer
/// cost it (goal.md of work/m5-widgets, <c>Performance</c>), beside the widget the keyboard belongs to.
/// </summary>
public class UiFrameReportTests
{
    private const int Screen = 64;
    private const int PixelSize = 4;
    private const int ButtonHeight = 20;

    private readonly FixedAdvanceFontFace _face = new();

    private WidgetTree _tree = null!;
    private int _button;
    private int _text;

    [SetUp]
    public void BuildAScreenOfAButtonAndSomeText()
    {
        _tree = new WidgetTree();
        _button = _tree.Add(
            WidgetTree.Root,
            _tree.KindFor(WidgetTree.Button),
            new WidgetLayout { Width = Screen, Height = ButtonHeight },
            new ButtonWidget("buy", _face, PixelSize));
        _text = _tree.Add(
            WidgetTree.Root,
            _tree.KindFor(WidgetTree.Text),
            new WidgetLayout { Width = Screen, Height = ButtonHeight },
            new TextWidget("sell", _face, PixelSize));
        _tree.LayOut(Screen, Screen);
    }

    [Test]
    public void GlyphRunsRebuilt_AScreenLaidOutForTheFirstTime_CountsOneRunForEachWidgetWithText()
    {
        Assert.That(_tree.GlyphRunsRebuilt, Is.EqualTo(2));
    }

    [Test]
    public void GlyphRunsRebuilt_AScreenLaidOutAgainWithNothingChanged_CountsNone()
    {
        _tree.LayOut(Screen, Screen);

        Assert.That(_tree.GlyphRunsRebuilt, Is.Zero);
    }

    [Test]
    public void GlyphRunsRebuilt_AScreenWhereOneLabelChanged_CountsThatRunAlone()
    {
        _tree.StateOf<TextWidget>(_text).Text = "hold";
        _tree.ReportChanged(_text);

        _tree.LayOut(Screen, Screen);

        Assert.That(_tree.GlyphRunsRebuilt, Is.EqualTo(1));
    }

    /// <summary>
    /// The pointer moving is what a hover costs: one hit test for the widget under it, and no layout at all,
    /// so a frame in which the pointer alone moved rebuilds no text either.
    /// </summary>
    [Test]
    public void HitTests_AFrameInWhichThePointerOnlyMoved_CountsTheOneTestItMade()
    {
        _tree.ReportPointer(new PointerFrame(1, 1));

        Assert.Multiple(() =>
        {
            Assert.That(_tree.HitTests, Is.EqualTo(1));
            Assert.That(_tree.IsHovered(_button), Is.True, "the pointer landed on the button");
        });
    }

    /// <summary>
    /// A wheel notch is tested for twice: once for the widget the pointer is over, which is where a press and
    /// a hover land, and once for the topmost widget of any kind, which is where the notches start their walk
    /// out through the containers above it.
    /// </summary>
    [Test]
    public void HitTests_AFrameTurningTheWheel_CountsTheWheelsOwnTestToo()
    {
        _tree.ReportPointer(new PointerFrame(1, 1) { WheelNotches = 1 });

        Assert.That(_tree.HitTests, Is.EqualTo(2));
    }

    [Test]
    public void HitTests_ASecondPointerFrame_CountsThatFrameAlone()
    {
        _tree.ReportPointer(new PointerFrame(1, 1) { WheelNotches = 1 });

        _tree.ReportPointer(new PointerFrame(2, 2));

        Assert.That(_tree.HitTests, Is.EqualTo(1));
    }

    [Test]
    public void HitTests_AWidgetAskedForByHand_CountsThatTestWithTheFramesOwn()
    {
        _tree.ReportPointer(new PointerFrame(1, 1));

        _tree.WidgetUnder(1, 1);

        Assert.That(_tree.HitTests, Is.EqualTo(2));
    }

    [Test]
    public void Of_ATreeAndTheInterfacePass_ReadsWhatTheFrameCostAndNothingFocused()
    {
        _tree.ReportPointer(new PointerFrame(1, 1));

        var report = UiFrameReport.Of(_tree, new PassReport(RenderPass.Ui, DrawCalls: 3, Batches: 2, SpritesDrawn: 7));

        Assert.That(
            report,
            Is.EqualTo(new UiFrameReport(
                WidgetsLaidOut: 3,
                GlyphRunsRebuilt: 2,
                RowsLaidOut: 0,
                RowsDrawn: 0,
                UiDrawCalls: 3,
                HitTests: 1,
                FocusedWidget: WidgetTree.NoWidget)));
    }

    [Test]
    public void Of_ATreeWhoseButtonHasTheKeyboard_ReadsThatWidgetAsTheFocusedOne()
    {
        _tree.Focus(_button);

        var report = UiFrameReport.Of(_tree, new PassReport(RenderPass.Ui, DrawCalls: 1, Batches: 1, SpritesDrawn: 1));

        Assert.That(report.FocusedWidget, Is.EqualTo(_button));
    }

    [Test]
    public void Of_APassThatIsNotTheInterfaces_ThrowsNamingThePassItWasGiven()
    {
        Assert.That(
            Assert.Throws<ArgumentException>(
                () => UiFrameReport.Of(_tree, new PassReport(RenderPass.Scene, 1, 1, 1)))!.Message,
            Does.Contain("Scene"));
    }

    [Test]
    public void Write_AFrameOfInterface_WritesEachNumberAndTheFocusedWidgetBack()
    {
        var report = new UiFrameReport(
            WidgetsLaidOut: 3,
            GlyphRunsRebuilt: 2,
            RowsLaidOut: 5,
            RowsDrawn: 6,
            UiDrawCalls: 4,
            HitTests: 1,
            FocusedWidget: 2);

        using var json = new MemoryStream();
        UiFrameReportJson.Write(report, json);

        using var document = JsonDocument.Parse(json.ToArray());
        var root = document.RootElement;
        Assert.Multiple(() =>
        {
            Assert.That(root.GetProperty("widgetsLaidOut").GetInt32(), Is.EqualTo(3));
            Assert.That(root.GetProperty("glyphRunsRebuilt").GetInt32(), Is.EqualTo(2));
            Assert.That(root.GetProperty("rowsLaidOut").GetInt32(), Is.EqualTo(5));
            Assert.That(root.GetProperty("rowsDrawn").GetInt32(), Is.EqualTo(6));
            Assert.That(root.GetProperty("uiDrawCalls").GetInt32(), Is.EqualTo(4));
            Assert.That(root.GetProperty("hitTests").GetInt32(), Is.EqualTo(1));
            Assert.That(root.GetProperty("focusedWidget").GetInt32(), Is.EqualTo(2));
        });
    }
}
