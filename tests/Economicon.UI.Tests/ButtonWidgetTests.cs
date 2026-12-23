// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Render;
using NUnit.Framework;

namespace Economicon.UI.Tests;

/// <summary>
/// The <c>engine:button</c> kind, read by its own state and by what it writes to a draw list, with no window
/// anywhere: the face it paints for each of idle, hovered, pressed and disabled, and the label it lays out
/// inside the padding the looks hold. Every colour here comes from the looks the frame is given, so a button
/// drawn in the wrong state shows up as the wrong colour rather than as a missing pixel.
/// </summary>
[TestFixture]
internal sealed class ButtonWidgetTests
{
    private const int PixelSize = 2;
    private const string Label = "buy";
    private const int ScreenWidth = 100;
    private const int ScreenHeight = 40;

    /// <summary>A point well inside the button, which grows to fill the screen.</summary>
    private const int Over = 20;

    private static readonly Padding Pad = new(6, 3, 6, 3);
    private static readonly WidgetLooks Looks = WidgetLooks.Neutral with
    {
        ButtonFace = new Rgba(1, 1, 1, 255),
        HoveredButtonFace = new Rgba(2, 2, 2, 255),
        PressedButtonFace = new Rgba(3, 3, 3, 255),
        DisabledButtonFace = new Rgba(4, 4, 4, 255),
        ButtonLabel = new Rgba(5, 5, 5, 255),
        DisabledButtonLabel = new Rgba(6, 6, 6, 255),
        ButtonPadding = Pad,
    };

    private WidgetTree _tree = null!;
    private UiDrawList _list = null!;
    private ButtonWidget _button = null!;
    private int _widget;

    [SetUp]
    public void SetUp()
    {
        _tree = new WidgetTree();
        _button = new ButtonWidget(Label, new FixedAdvanceFontFace(), PixelSize);
        _widget = _tree.Add(
            WidgetTree.Root, _tree.KindFor(WidgetTree.Button), new WidgetLayout { Grow = 1 }, _button);
        _list = new UiDrawList(new DrawQuad[8], new DrawGlyphRun[8], new LaidOutGlyph[64]);
    }

    [Test]
    public void WriteDrawList_AButtonNothingTouches_PaintsItsFaceAndItsLabelInsideThePadding()
    {
        Draw();

        var box = _tree.ContentBoxOf(_widget);
        Assert.Multiple(() =>
        {
            Assert.That(_list.Quads.Length, Is.EqualTo(1));
            Assert.That(_list.Quads[0].Rectangle, Is.EqualTo(_tree.RectangleOf(_widget)));
            Assert.That(_list.Quads[0].Tint, Is.EqualTo(Looks.ButtonFace));
            Assert.That(_list.GlyphRuns.Length, Is.EqualTo(1));
            Assert.That(_list.GlyphRuns[0].Tint, Is.EqualTo(Looks.ButtonLabel));
            Assert.That(_list.GlyphRuns[0].X, Is.EqualTo(box.X + Pad.Left));
            Assert.That(_list.GlyphRuns[0].Y, Is.EqualTo(box.Y + Pad.Top));
            Assert.That(_list.GlyphRuns[0].GlyphCount, Is.EqualTo(Label.Length));
        });
    }

    [Test]
    public void WriteDrawList_AHoveredButton_PaintsTheHoveredFace()
    {
        PointAt(new PointerFrame(Over, Over));

        Draw();

        Assert.That(_list.Quads[0].Tint, Is.EqualTo(Looks.HoveredButtonFace));
    }

    [Test]
    public void WriteDrawList_APressedButton_PaintsThePressedFace()
    {
        PointAt(new PointerFrame(Over, Over) { WentDown = true, IsDown = true });

        Draw();

        Assert.That(_list.Quads[0].Tint, Is.EqualTo(Looks.PressedButtonFace));
    }

    [Test]
    public void WriteDrawList_ADisabledButtonThePointerPressesOn_PaintsNeitherHoverNorPress()
    {
        _button.Enabled = false;
        PointAt(new PointerFrame(Over, Over) { WentDown = true, IsDown = true });

        Draw();

        Assert.Multiple(() =>
        {
            Assert.That(_list.Quads[0].Tint, Is.EqualTo(Looks.DisabledButtonFace));
            Assert.That(_list.GlyphRuns[0].Tint, Is.EqualTo(Looks.DisabledButtonLabel));
        });
    }

    [Test]
    public void TakesPointer_ADisabledButton_IsFalseSoThePointerPassesIt()
    {
        _button.Enabled = false;

        Assert.That(_tree.TakesPointer(_widget), Is.False);
    }

    [Test]
    public void TakesPointer_AButtonThatCanBePressed_IsTrue()
    {
        Assert.That(_tree.TakesPointer(_widget), Is.True);
    }

    [Test]
    public void LayOut_AfterTheLabelChanged_LaysTheLabelOutAgain()
    {
        _tree.LayOut(ScreenWidth, ScreenHeight);

        _button.Label.Text = "sell it";
        _tree.LayOut(ScreenWidth, ScreenHeight);

        Assert.That(_button.Label.LaidOut.GlyphCount, Is.EqualTo(6), "the space has no glyph to draw");
    }

    // The pointer is only reported to a screen that has pixels, so pointing lays the screen out first. The
    // draw that follows lays it out again, which the pointer's own state is meant to survive.
    private void PointAt(PointerFrame frame)
    {
        _tree.LayOut(ScreenWidth, ScreenHeight);
        _tree.ReportPointer(frame, Looks);
    }

    private void Draw()
    {
        _tree.LayOut(ScreenWidth, ScreenHeight);
        _list.StartFrame(_tree.RectangleOf(WidgetTree.Root));
        _tree.WriteDrawList(_list, Looks);
    }
}
