// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Testing;
using NUnit.Framework;

namespace Economicon.UI.Tests;

/// <summary>
/// What a frame of a screen of panels costs: 64 columns that each paint a backdrop, laid out and drawn over
/// and over. The backdrop is written on the frame path, so it may not touch the heap however many panels a
/// screen holds; and a screen whose panels paint none may not be charged for the feature either.
/// </summary>
// Allocation.Measure counts the bytes of one thread, so nothing else may run beside this fixture.
[NonParallelizable]
internal sealed class ContainerBackdropAllocationTests
{
    private const int Screen = 1440;
    private const int PixelSize = 2;
    private const int Panels = 64;
    private const int PanelHeight = 20;
    private const string Panel = "panel";
    private const int WarmUpFrames = 20;
    private const int MeasuredFrames = 2_000;

    private static readonly ResolvedTheme Panelled = Themes.Resolved(
        Themes.Style(WidgetTree.Column, """
            "backdrop": "#1e2030",
            "padding": { "left": 6, "top": 4, "right": 6, "bottom": 4 }
            """, Panel));

    private static readonly ResolvedTheme Bare = Themes.Resolved(
        Themes.Style(WidgetTree.Column, """
            "background": "#14141e",
            "padding": { "left": 6, "top": 4, "right": 6, "bottom": 4 }
            """, Panel));

    private WidgetTree _tree = null!;
    private UiDrawList _list = null!;

    [Test]
    public void WriteDrawList_AScreenOfPanelsPaintingTheirBackdrops_AllocatesNothing()
    {
        BuildTheScreen(Panelled);

        var allocated = Allocation.Measure(WarmUpFrames, MeasuredFrames, _ => RunFrame());

        Assert.Multiple(() =>
        {
            Assert.That(allocated, Is.Zero);
            Assert.That(
                _list.Quads.Length,
                Is.EqualTo(2 * Panels),
                "every panel did paint a backdrop, under its button's face");
        });
    }

    /// <summary>
    /// The same screen under a theme that names no backdrop: it costs nothing when nothing asks for it, so
    /// the feature is not charged to a game that does not use it.
    /// </summary>
    [Test]
    public void WriteDrawList_AScreenOfPanelsPaintingNoBackdrop_AllocatesNothing()
    {
        BuildTheScreen(Bare);

        var allocated = Allocation.Measure(WarmUpFrames, MeasuredFrames, _ => RunFrame());

        Assert.Multiple(() =>
        {
            Assert.That(allocated, Is.Zero);
            Assert.That(_list.Quads.Length, Is.EqualTo(Panels), "the buttons' faces and nothing else");
        });
    }

    private void BuildTheScreen(ResolvedTheme theme)
    {
        _tree = new WidgetTree();
        _tree.Restyle(theme);
        var column = _tree.KindFor(WidgetTree.Column);
        var button = _tree.KindFor(WidgetTree.Button);
        var face = new FixedAdvanceFontFace();
        var panels = new int[Panels];
        for (var panel = 0; panel < Panels; panel++)
        {
            panels[panel] = _tree.Add(
                WidgetTree.Root, column, new WidgetLayout { Height = PanelHeight }, styleClass: Panel);
        }

        // The panels' own children come after all of them: a widget's children are one span of the tree.
        foreach (var panel in panels)
        {
            _tree.Add(panel, button, new WidgetLayout { Grow = 1 }, new ButtonWidget("buy", face, PixelSize));
        }

        _list = new UiDrawList(new DrawQuad[4 * Panels], new DrawGlyphRun[256], new LaidOutGlyph[4096]);
        _tree.LayOut(Screen, Screen);
    }

    private void RunFrame()
    {
        _tree.LayOut(Screen, Screen);
        _list.StartFrame(_tree.RectangleOf(WidgetTree.Root));
        _tree.WriteDrawList(_list);
    }
}
