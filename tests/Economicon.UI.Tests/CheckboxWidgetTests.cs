// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Render;
using NUnit.Framework;

namespace Economicon.UI.Tests;

/// <summary>
/// The <c>engine:checkbox</c> kind, read by its own state and by what it writes to a draw list, with no
/// window anywhere: the box it paints for each of unchecked, checked, hovered and disabled, the label beside
/// it, and what a click does to it. Every colour here comes from the looks the frame is given.
/// </summary>
[TestFixture]
internal sealed class CheckboxWidgetTests
{
    private const int Screen = 100;
    private const int PixelSize = 2;
    private const int BoxSize = 12;
    private const int Gap = 4;
    private const string Label = "pause";

    /// <summary>A point well inside the checkbox, which grows to fill the screen.</summary>
    private const int Over = 20;

    private static readonly CheckboxLooks Boxes = new()
    {
        Box = new Rgba(1, 1, 1, 255),
        HoveredBox = new Rgba(2, 2, 2, 255),
        DisabledBox = new Rgba(3, 3, 3, 255),
        Tick = new Rgba(4, 4, 4, 255),
        DisabledTick = new Rgba(5, 5, 5, 255),
        Label = new Rgba(6, 6, 6, 255),
        DisabledLabel = new Rgba(7, 7, 7, 255),
        BoxSize = BoxSize,
        Gap = Gap,
    };

    private static readonly WidgetLooks Looks = WidgetLooks.Neutral with { Checkbox = Boxes };

    private WidgetTree _tree = null!;
    private UiDrawList _list = null!;
    private CheckboxWidget _checkbox = null!;
    private int _widget;

    [SetUp]
    public void SetUp()
    {
        _tree = new WidgetTree();
        _checkbox = new CheckboxWidget(Label, new FixedAdvanceFontFace(), PixelSize);
        _widget = _tree.Add(
            WidgetTree.Root, _tree.KindFor(WidgetTree.Checkbox), new WidgetLayout { Grow = 1 }, _checkbox);
        _list = new UiDrawList(new DrawQuad[8], new DrawGlyphRun[8], new LaidOutGlyph[64]);
        _tree.LayOut(Screen, Screen);
    }

    [Test]
    public void WriteDrawList_AnUncheckedCheckbox_PaintsItsBoxAndItsLabelBesideIt()
    {
        Draw();

        var box = _tree.ContentBoxOf(_widget);
        Assert.Multiple(() =>
        {
            Assert.That(_list.Quads.Length, Is.EqualTo(1), "no tick");
            Assert.That(_list.Quads[0].Tint, Is.EqualTo(Boxes.Box));
            Assert.That(_list.Quads[0].Rectangle.Width, Is.EqualTo(BoxSize));
            Assert.That(_list.Quads[0].Rectangle.Height, Is.EqualTo(BoxSize));
            Assert.That(_list.GlyphRuns.Length, Is.EqualTo(1));
            Assert.That(_list.GlyphRuns[0].Tint, Is.EqualTo(Boxes.Label));
            Assert.That(_list.GlyphRuns[0].X, Is.EqualTo(box.X + BoxSize + Gap));
        });
    }

    [Test]
    public void WriteDrawList_ACheckedCheckbox_PaintsATickInsideItsBox()
    {
        _checkbox.Checked = true;

        Draw();

        Assert.Multiple(() =>
        {
            Assert.That(_list.Quads.Length, Is.EqualTo(2));
            Assert.That(_list.Quads[1].Tint, Is.EqualTo(Boxes.Tick));
            Assert.That(_list.Quads[1].Rectangle.Width, Is.LessThan(BoxSize), "inside the box");
        });
    }

    [Test]
    public void WriteDrawList_AHoveredCheckbox_PaintsTheHoveredBox()
    {
        PointAt(new PointerFrame(Over, Over));

        Draw();

        Assert.That(_list.Quads[0].Tint, Is.EqualTo(Boxes.HoveredBox));
    }

    [Test]
    public void ReportPointer_AClickOnACheckbox_TurnsItOn()
    {
        Click();

        Assert.That(_checkbox.Checked, Is.True);
    }

    [Test]
    public void ReportPointer_ASecondClickOnACheckbox_TurnsItOffAgain()
    {
        Click();

        Click();

        Assert.That(_checkbox.Checked, Is.False);
    }

    [Test]
    public void ReportPointer_AClickOnADisabledCheckbox_LeavesItAsItWas()
    {
        _checkbox.Enabled = false;

        Click();

        Assert.That(_checkbox.Checked, Is.False);
    }

    [Test]
    public void WriteDrawList_ADisabledCheckboxThePointerIsOver_PaintsNeitherHoverNorALiveTick()
    {
        _checkbox.Enabled = false;
        _checkbox.Checked = true;
        PointAt(new PointerFrame(Over, Over));

        Draw();

        Assert.Multiple(() =>
        {
            Assert.That(_tree.IsHovered(_widget), Is.False, "a disabled checkbox takes no pointer");
            Assert.That(_list.Quads[0].Tint, Is.EqualTo(Boxes.DisabledBox));
            Assert.That(_list.Quads[1].Tint, Is.EqualTo(Boxes.DisabledTick));
            Assert.That(_list.GlyphRuns[0].Tint, Is.EqualTo(Boxes.DisabledLabel));
        });
    }

    private void PointAt(PointerFrame frame) => _tree.ReportPointer(frame, Looks);

    private void Click()
    {
        PointAt(new PointerFrame(Over, Over) { WentDown = true, IsDown = true });
        PointAt(new PointerFrame(Over, Over) { WentUp = true });
    }

    private void Draw()
    {
        _list.StartFrame(_tree.RectangleOf(WidgetTree.Root));
        _tree.WriteDrawList(_list, Looks);
    }
}
