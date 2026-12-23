// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Testing;
using NUnit.Framework;

namespace Economicon.UI.Tests;

/// <summary>
/// What a frame of a screen holding tabs and a tooltip costs: the pointer moving between the headers and the
/// button the tooltip belongs to, a click that chooses another tab, a tooltip opening and closing, then a
/// layout and a draw. Nothing on that path may allocate, because a collection in the middle of a frame is a
/// hitch.
/// </summary>
// Allocation.Measure counts the bytes of one thread, so nothing else may run beside this fixture.
[NonParallelizable]
internal sealed class TabsAndTooltipAllocationTests
{
    private const int Screen = 200;
    private const int PixelSize = 2;
    private const int HeaderHeight = 20;
    private const int HeaderPadding = 4;
    private const int Delay = 100;
    private const int WarmUpFrames = 20;
    private const int MeasuredFrames = 2_000;

    /// <summary>How long a frame is taken to be, so the tooltip opens a few frames into a rest.</summary>
    private const int MillisecondsAFrame = 7;

    /// <summary>
    /// A theme that styles every kind on this screen, so the frame is measured with style lookups in place:
    /// a lookup that read a dictionary or built a value per frame would show up as bytes here.
    /// </summary>
    private static readonly ResolvedTheme Theme = Themes.Resolved(
        Themes.Style(WidgetTree.Tabs, """
            "background": "#101010",
            "surface": "#202020",
            "accent": "#303030",
            "foreground": "#404040"
            """),
        Themes.Style(WidgetTree.Tooltip, $$"""
            "background": "#050505",
            "foreground": "#060606",
            "delay": { "milliseconds": {{Delay}} }
            """),
        Themes.Style(WidgetTree.Button, """
            "surface": "#212121",
            "hoveredSurface": "#313131",
            "foreground": "#414141",
            "padding": { "left": 5, "top": 2, "right": 5, "bottom": 2 }
            """),
        Themes.Style(WidgetTree.Text, """
            "foreground": "#515151"
            """));

    private WidgetTree _tree = null!;
    private UiDrawList _drawList = null!;
    private TabsWidget _tabs = null!;
    private TooltipWidget _tooltip = null!;
    private int _button;
    private int _frames;

    [SetUp]
    public void SetUp()
    {
        _tree = new WidgetTree();
        _tree.Restyle(Theme);
        _tabs = new TabsWidget(
            ["trade", "army"], HeaderHeight, HeaderPadding, new FixedAdvanceFontFace(), PixelSize);
        var tabs = _tree.Add(
            WidgetTree.Root, _tree.KindFor(WidgetTree.Tabs), new WidgetLayout { Grow = 1 }, _tabs);

        // The root's own children come before the tabs' children: a widget's children are one span.
        _tooltip = new TooltipWidget(
            "what this buys", new FixedAdvanceFontFace(), PixelSize, 80, new Padding(4, 2, 4, 2));
        _tree.Add(WidgetTree.Root, _tree.KindFor(WidgetTree.Tooltip), default, _tooltip);
        _button = _tree.Add(
            tabs,
            _tree.KindFor(WidgetTree.Button),
            new WidgetLayout { Grow = 1 },
            new ButtonWidget("buy", new FixedAdvanceFontFace(), PixelSize));
        _tree.Add(
            tabs,
            _tree.KindFor(WidgetTree.Text),
            new WidgetLayout { Grow = 1 },
            new TextWidget("the other tab", new FixedAdvanceFontFace(), PixelSize));
        _tooltip.Owner = _tree.HandleOf(_button);
        _drawList = new UiDrawList(new DrawQuad[256], new DrawGlyphRun[256], new LaidOutGlyph[4096]);
        _tree.LayOut(Screen, Screen);
    }

    [Test]
    public void RunFrame_HoveringTabsAndOpeningATooltipOverAndOver_AllocatesNothing()
    {
        var allocated = Allocation.Measure(WarmUpFrames, MeasuredFrames, _ => RunFrame());

        Assert.Multiple(() =>
        {
            Assert.That(allocated, Is.Zero);
            Assert.That(_tree.MillisecondsHovered, Is.Not.Zero, "the pointer rested somewhere");
            Assert.That(_tooltip.Box.Width, Is.Not.Zero, "and the tooltip was laid out");
        });
    }

    /// <summary>
    /// A frame whose pointer rests on the button for a while and then moves up to a header and clicks it, so
    /// that a tooltip opens and closes and a tab is chosen over and over.
    /// </summary>
    private void RunFrame()
    {
        var step = _frames++ % 40;
        var at = (long)_frames * MillisecondsAFrame;
        if (step < 30)
        {
            _tree.ReportPointer(new PointerFrame(Screen / 2, Screen / 2) { AtMilliseconds = at });
        }
        else
        {
            var header = _tabs.HeaderOf(step % 2).X + 1;
            _tree.ReportPointer(
                new PointerFrame(header, HeaderHeight / 2)
                {
                    WentDown = true,
                    WentUp = true,
                    AtMilliseconds = at,
                });
        }

        _tree.LayOut(Screen, Screen);
        _drawList.StartFrame(_tree.RectangleOf(WidgetTree.Root));
        _tree.WriteDrawList(_drawList);
    }
}
