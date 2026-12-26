// SPDX-License-Identifier: AGPL-3.0-only

using System.Numerics;
using Economicon.Content.Tests;
using Economicon.Core;
using NUnit.Framework;

namespace Economicon.UI.Tests;

/// <summary>
/// A switch to a look of another font that settles between the two steps a screen is opened in: the screen is
/// built off the frame thread in the old look's face, restyled in the new one's, and only then bound. A kind
/// whose state reads the view model is made in that last step, with the face the screen was built with, and is
/// still drawn in the new look's face, exactly as where the binding came first.
/// </summary>
public class ScreenBuildFaceTests
{
    private const int PixelSize = 13;
    private const int AreaWidth = 400;
    private const int AreaHeight = 200;

    private static readonly NamespacedId Screen = new("testpack.screens:main");

    private TestFolder _folder = null!;
    private ScreenLibrary _screens = null!;
    private WarmthView _view = null!;

    [SetUp]
    public void FillTheViewModel()
    {
        _folder = TestFolder.Create();
        _screens = new ScreenLibrary(new WidgetTypes(), ScreenPacks.Views());
        _view = new WarmthView { Place = "Rimehold" };
        _view.Readings.Take(
            [new Reading { Entity = 7, Degrees = Fixed64.One * 30 }, new Reading { Entity = 8, Degrees = Fixed64.One * 12 }]);
        _view.Stations.Take([new Station { Entity = 7 }, new Station { Entity = 1_024 }]);
    }

    [TearDown]
    public void PutAway() => _folder.Dispose();

    [TestCase("engine:text", """ "binding": "Place" """)]
    [TestCase("engine:text", """ "text": "Weather" """)]
    [TestCase("engine:button", """ "text": "Warm", "command": "warm" """)]
    [TestCase("engine:checkbox", """ "text": "Freezing", "binding": "Freezing" """)]
    [TestCase("engine:list", """ "binding": "Stations", "rowHeight": { "pixels": 20 } """)]
    [TestCase(
        "engine:table",
        """
        "binding": "Readings", "rowHeight": { "pixels": 20 },
        "columns": [ { "header": "Station", "width": 90 }, { "header": "Degrees", "width": 90 } ]
        """)]
    [TestCase("engine:bar-chart", """ "binding": "Readings", "column": { "index": 1 } """)]
    [TestCase(
        "engine:line-chart",
        """ "pointsHeld": { "points": 16 }, "series": [ { "binding": "Warmth" } ] """)]
    public void Restyle_InAnotherFaceBetweenTheBuildAndTheBind_DrawsTheWidgetInThatFace(string kind, string written)
    {
        Load(kind, written);
        var (before, after) = (PackFaces.OfTheBasePack(), PackFaces.OfTheMod());

        var restyledFirst = Shown(before, tree => tree.Restyle(ResolvedTheme.Nothing, after), static _ => { });
        var boundFirst = Shown(before, static _ => { }, tree => tree.Restyle(ResolvedTheme.Nothing, after));
        var builtInIt = Shown(after, static _ => { }, static _ => { });
        var old = Shown(before, static _ => { }, static _ => { });

        Assert.Multiple(() =>
        {
            Assert.That(builtInIt.Glyphs, Is.Not.EqualTo(old.Glyphs), "the two fonts lay this text out differently");
            Assert.That(restyledFirst.Glyphs, Is.EqualTo(builtInIt.Glyphs), "every glyph and where it stands");
            Assert.That(restyledFirst.Runs, Is.EqualTo(builtInIt.Runs), "every run of text and where it starts");
            Assert.That(restyledFirst.Quads, Is.EqualTo(builtInIt.Quads), "every box measured from the text");
            Assert.That(restyledFirst.Glyphs, Is.EqualTo(boundFirst.Glyphs), "as where the binding came first");
            Assert.That(restyledFirst.Runs, Is.EqualTo(boundFirst.Runs));
            Assert.That(restyledFirst.Quads, Is.EqualTo(boundFirst.Quads));
        });
    }

    private void Load(string kind, string written)
    {
        var load = ScreenPacks.Written(_screens, _folder, $$"""
            [
              { "type": "engine:screen", "id": "testpack.screens:main", "view": "testpack.screens:warmth" },
              { "type": "engine:widget", "id": "testpack.screens:widget", "screen": "testpack.screens:main",
                "kind": "{{kind}}", "width": { "pixels": 300 }, "height": { "pixels": 120 }, {{written}} }
            ]
            """);
        Assert.That(load.Errors, Is.Empty, string.Join("; ", load.Errors.Select(fault => fault.Message)));
    }

    // The first frame of the screen, built on another thread in that face and bound on this one.
    private Frame Shown(IFontFace face, Action<WidgetTree> beforeTheBind, Action<WidgetTree> afterTheBind)
    {
        _view.Warmth = 0;
        var tree = new WidgetTree();
        BuiltScreen? built = null;
        new ThreadOfItsOwn(() => built = _screens.Build(tree, Screen, face, PixelSize)).Join();

        beforeTheBind(tree);
        var bound = new BoundValues<WarmthView>(_view);
        built!.Bind(ScreenBindings.Of(
            ViewModelType.Of<WarmthView>(new NamespacedId(ScreenPacks.View)),
            bound,
            text: _view.Text,
            truth: _view.Truth,
            rows: _view.Rows,
            gives: _view.Give,
            whole: _view.Whole));
        afterTheBind(tree);

        // Two points for the chart that records a value as it moves; nothing else here shows it.
        _view.Warmth = 21;
        bound.Refresh(tick: 4);
        _view.Warmth = 40;
        bound.Refresh(tick: 5);
        return Drawn(tree);
    }

    private static Frame Drawn(WidgetTree tree)
    {
        var list = new UiDrawList(
            new DrawQuad[64],
            new DrawGlyphRun[32],
            new LaidOutGlyph[1024],
            new DrawPolyline[4],
            new Vector2[2 * AreaWidth]);
        tree.LayOut(AreaWidth, AreaHeight);
        list.StartFrame(tree.RectangleOf(WidgetTree.Root));
        tree.WriteDrawList(list);
        return new Frame(list.Glyphs.ToArray(), list.GlyphRuns.ToArray(), list.Quads.ToArray());
    }

    private sealed record Frame(LaidOutGlyph[] Glyphs, DrawGlyphRun[] Runs, DrawQuad[] Quads);
}
