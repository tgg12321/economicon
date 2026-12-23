// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Testing;
using NUnit.Framework;

namespace Economicon.UI.Tests;

/// <summary>
/// What a frame of a screen holding a list and a checkbox costs: the pointer moving over both, a click on
/// each, a wheel notch over the list, then a layout and a draw. Nothing on that path may allocate, because a
/// collection in the middle of a frame is a hitch.
/// </summary>
// Allocation.Measure counts the bytes of one thread, so nothing else may run beside this fixture.
[NonParallelizable]
internal sealed class ListAndCheckboxAllocationTests
{
    private const int Screen = 200;
    private const int RowHeight = 20;
    private const int ListHeight = 100;
    private const int Rows = 500;
    private const int PixelSize = 2;
    private const int WarmUpFrames = 20;
    private const int MeasuredFrames = 2_000;

    /// <summary>A point inside the list, which sits at the top of the screen.</summary>
    private const int DownTheList = 50;

    /// <summary>A point inside the checkbox, which sits under the list.</summary>
    private const int DownTheCheckbox = 120;

    /// <summary>
    /// A theme styling both kinds, so the frame is measured with style lookups in place: a lookup that read
    /// a dictionary or built a value per frame would show up as bytes here.
    /// </summary>
    private static readonly ResolvedTheme Theme = Themes.Resolved(
        Themes.Style(WidgetTree.List, """
            "background": "#101010",
            "surface": "#202020",
            "accent": "#303030",
            "foreground": "#404040",
            "wheelStep": { "pixels": 40 }
            """),
        Themes.Style(WidgetTree.Checkbox, """
            "surface": "#212121",
            "hoveredSurface": "#313131",
            "accent": "#414141",
            "foreground": "#515151",
            "height": { "pixels": 12 },
            "gap": { "pixels": 5 }
            """));

    private WidgetTree _tree = null!;
    private UiDrawList _drawList = null!;
    private ListWidget _list = null!;
    private CheckboxWidget _checkbox = null!;
    private int _frames;

    [SetUp]
    public void SetUp()
    {
        _tree = new WidgetTree();
        _tree.Restyle(Theme);
        _list = new ListWidget(new WrittenRows([Named(Rows)]), RowHeight, new FixedAdvanceFontFace(), PixelSize);
        _checkbox = new CheckboxWidget("pause", new FixedAdvanceFontFace(), PixelSize);
        _tree.Add(
            WidgetTree.Root, _tree.KindFor(WidgetTree.List), new WidgetLayout { Height = ListHeight }, _list);
        _tree.Add(
            WidgetTree.Root,
            _tree.KindFor(WidgetTree.Checkbox),
            new WidgetLayout { Height = 40 },
            _checkbox);
        _drawList = new UiDrawList(new DrawQuad[256], new DrawGlyphRun[256], new LaidOutGlyph[4096]);
        _tree.LayOut(Screen, Screen);
    }

    [Test]
    public void RunFrame_HoveringScrollingAndClickingAListAndACheckbox_AllocatesNothing()
    {
        var allocated = Allocation.Measure(WarmUpFrames, MeasuredFrames, _ => RunFrame());

        Assert.Multiple(() =>
        {
            Assert.That(allocated, Is.Zero);
            Assert.That(_list.SelectedRow, Is.Not.EqualTo(ListWidget.NoRow), "the clicks reached the list");
            Assert.That(_list.ScrollOffset, Is.Not.Zero, "and the notches reached it too");
        });
    }

    private static string[] Named(int rows)
    {
        var names = new string[rows];
        for (var row = 0; row < rows; row++)
        {
            names[row] = $"row {row}";
        }

        return names;
    }

    private void RunFrame()
    {
        var down = _frames++ % 2 == 0 ? DownTheList : DownTheCheckbox;
        _tree.ReportPointer(new PointerFrame(Screen / 2, down) { WheelNotches = -1 });
        _tree.ReportPointer(
            new PointerFrame(Screen / 2, down) { WentDown = true, IsDown = true });
        _tree.ReportPointer(new PointerFrame(Screen / 2, down) { WentUp = true });
        _tree.LayOut(Screen, Screen);
        _drawList.StartFrame(_tree.RectangleOf(WidgetTree.Root));
        _tree.WriteDrawList(_drawList);
    }
}
