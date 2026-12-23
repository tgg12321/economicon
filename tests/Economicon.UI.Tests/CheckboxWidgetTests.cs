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

    /// <summary>
    /// A style for the checkbox kind setting every colour and both sizes it draws by, each colour of its
    /// own, so a checkbox drawn in the wrong state shows up as the wrong colour. The tick takes the style's
    /// accent and the label its foreground, so a theme can colour the mark apart from the words.
    /// </summary>
    private static readonly string Styled = Themes.Style(
        WidgetTree.Checkbox,
        $$"""
        "surface": "#010101",
        "hoveredSurface": "#020202",
        "disabledSurface": "#030303",
        "accent": "#040404",
        "foreground": "#060606",
        "disabledForeground": "#070707",
        "height": { "pixels": {{BoxSize}} },
        "gap": { "pixels": {{Gap}} }
        """);

    private static readonly Rgba Box = new(1, 1, 1, 255);
    private static readonly Rgba HoveredBox = new(2, 2, 2, 255);
    private static readonly Rgba DisabledBox = new(3, 3, 3, 255);
    private static readonly Rgba Tick = new(4, 4, 4, 255);
    private static readonly Rgba LabelInk = new(6, 6, 6, 255);
    private static readonly Rgba DisabledInk = new(7, 7, 7, 255);

    private WidgetTree _tree = null!;
    private UiDrawList _list = null!;
    private CheckboxWidget _checkbox = null!;
    private int _widget;

    [SetUp]
    public void SetUp()
    {
        _tree = new WidgetTree();
        _tree.Restyle(Themes.Resolved(Styled));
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
            Assert.That(_list.Quads[0].Tint, Is.EqualTo(Box));
            Assert.That(_list.Quads[0].Rectangle.Width, Is.EqualTo(BoxSize));
            Assert.That(_list.Quads[0].Rectangle.Height, Is.EqualTo(BoxSize));
            Assert.That(_list.GlyphRuns.Length, Is.EqualTo(1));
            Assert.That(_list.GlyphRuns[0].Tint, Is.EqualTo(LabelInk));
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
            Assert.That(_list.Quads[1].Tint, Is.EqualTo(Tick));
            Assert.That(_list.Quads[1].Rectangle.Width, Is.LessThan(BoxSize), "inside the box");
        });
    }

    [Test]
    public void WriteDrawList_AHoveredCheckbox_PaintsTheHoveredBox()
    {
        PointAt(new PointerFrame(Over, Over));

        Draw();

        Assert.That(_list.Quads[0].Tint, Is.EqualTo(HoveredBox));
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
            Assert.That(_list.Quads[0].Tint, Is.EqualTo(DisabledBox));
            Assert.That(_list.Quads[1].Tint, Is.EqualTo(DisabledInk), "a disabled tick and label share the one disabled ink");
            Assert.That(_list.GlyphRuns[0].Tint, Is.EqualTo(DisabledInk));
        });
    }

    private void PointAt(PointerFrame frame) => _tree.ReportPointer(frame, WidgetLooks.Neutral);

    private void Click()
    {
        PointAt(new PointerFrame(Over, Over) { WentDown = true, IsDown = true });
        PointAt(new PointerFrame(Over, Over) { WentUp = true });
    }

    private void Draw()
    {
        _list.StartFrame(_tree.RectangleOf(WidgetTree.Root));
        _tree.WriteDrawList(_list, WidgetLooks.Neutral);
    }
}
