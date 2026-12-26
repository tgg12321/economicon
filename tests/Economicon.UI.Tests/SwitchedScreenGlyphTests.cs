// SPDX-License-Identifier: AGPL-3.0-only

using System.Numerics;
using Economicon.Core;
using NUnit.Framework;

namespace Economicon.UI.Tests;

/// <summary>
/// The first frame of a new look over a screen whose widgets show more than the wordings say: a table's
/// cells and header, a chart's axis labels, a list and a wording drawn at its widget's own size. Every glyph
/// that frame draws, in a real font it has never drawn in before, is in the atlas already.
/// </summary>
public class SwitchedScreenGlyphTests
{
    private const int Screen = 400;

    /// <summary>The size of the widgets the dark theme gives none, which is not the size it gives a table.</summary>
    private const int OwnSize = 11;

    private const int RowHeight = 24;
    private const int MostFrames = 60;

    private readonly string[] _names = ["Grain", "Wool"];
    private readonly long[] _held = [42, 42];

    private WrittenRows _rows = null!;
    private TextWidget _line = null!;
    private WidgetTree _tree = null!;
    private SwitchScene _scene = null!;

    [SetUp]
    public void SetUp()
    {
        _scene = new SwitchScene(
            SwitchDefs.Themes,
            SwitchDefs.Texts,
            [(SwitchScene.Body, PackFaces.OfTheBasePack()), (SwitchScene.Display, PackFaces.OfTheMod())],
            pageSize: 512);
        BuildTheScreen(FaceOf(SwitchDefs.BodyFont));
        _tree.LayOut(Screen, Screen);
    }

    [TearDown]
    public void TearDown() => _scene.Dispose();

    [Test]
    public void Begin_OverAScreen_LeavesTheFirstFrameOfTheNewLookNoGlyphMissing()
    {
        SwitchToTheDarkTheme(static () => { });

        Assert.That(GlyphsMissingFromTheFirstFrame(), Is.Zero);
    }

    [Test]
    public void Begin_OverATableWhoseNumbersMoveWhileItWarms_LeavesNoGlyphOfTheNewNumbersMissing()
    {
        SwitchToTheDarkTheme(() =>
        {
            _held.AsSpan().Fill(-1_035_679);
            _rows.Changed(0, _held.Length);
        });

        Assert.That(GlyphsMissingFromTheFirstFrame(), Is.Zero);
    }

    [Test]
    public void Begin_OverATableRestyledSinceItsLastLayout_LeavesNoGlyphOfItMissing()
    {
        _tree.Restyle(_scene.Themes.Resolve(new NamespacedId(SwitchScene.Plain)), FaceOf(SwitchDefs.BodyFont));

        SwitchToTheDarkTheme(static () => { });

        Assert.That(GlyphsMissingFromTheFirstFrame(), Is.Zero);
    }

    [Test]
    public void Begin_ASecondSwitchOverATableInATabThePlayerLeft_LeavesNoGlyphOfItMissing()
    {
        var tabs = LeaveTheTabOf(
            WidgetTree.Table, new TableWidget(_rows, [200, 200], RowHeight, FaceOf(SwitchDefs.BodyFont), OwnSize));
        SwitchTo(SwitchScene.Plain, static () => { });
        _tree.Restyle(_scene.Switching.InUse!.Theme, FaceOf(SwitchDefs.BodyFont));
        _tree.LayOut(Screen, Screen);

        SwitchToTheDarkTheme(static () => { });
        tabs.Chosen = 0;

        Assert.That(GlyphsMissingFromTheFirstFrame(), Is.Zero);
    }

    [Test]
    public void Begin_OverAListInATabThePlayerLeftRestyledWithNoFace_LeavesNoGlyphOfItMissing()
    {
        var tabs = LeaveTheTabOf(
            WidgetTree.List,
            new ListWidget(new WrittenRows([_names]), RowHeight, FaceOf(SwitchDefs.BodyFont), OwnSize));
        _tree.Restyle(_scene.Themes.Resolve(new NamespacedId(SwitchScene.Plain)));
        _tree.LayOut(Screen, Screen);

        SwitchToTheDarkTheme(static () => { });
        tabs.Chosen = 0;

        Assert.That(GlyphsMissingFromTheFirstFrame(), Is.Zero);
    }

    // A screen of two tabs in place of the fixture's own: the widget in the first, which has been laid out
    // and drawn, and nothing in the second, which the player has gone to since.
    private TabsWidget LeaveTheTabOf(NamespacedId kind, object state)
    {
        _tree = new WidgetTree();
        var tabs = new TabsWidget(["Stock", "Trade"], RowHeight, 2, FaceOf(SwitchDefs.BodyFont), OwnSize);
        var strip = _tree.Add(
            WidgetTree.Root, _tree.KindFor(WidgetTree.Tabs), new WidgetLayout { Width = Screen, Grow = 1 }, tabs);
        _tree.Add(strip, _tree.KindFor(kind), new WidgetLayout { Grow = 1 }, state);
        _tree.Add(strip, _tree.KindFor(WidgetTree.Column), new WidgetLayout { Grow = 1 });
        _tree.LayOut(Screen, Screen);
        tabs.Chosen = 1;
        _tree.LayOut(Screen, Screen);
        return tabs;
    }

    private void SwitchToTheDarkTheme(Action whileItWarms) => SwitchTo(SwitchScene.Dark, whileItWarms);

    private void SwitchTo(string theme, Action whileItWarms)
    {
        _scene.Switching.Begin(
            _scene.Content.Switching(new NamespacedId(theme), "xx"), UiScale.One, _tree);
        _scene.WaitForTheLoad();
        whileItWarms();
        Assert.That(_scene.FramesUntilItSwitches(MostFrames), Is.GreaterThan(0), "the switch finished");
    }

    // The frame a host draws once the switch has settled: the screen in the new theme, face and wording,
    // written out and asked of the supply glyph by glyph, as a text drawer does.
    private int GlyphsMissingFromTheFirstFrame()
    {
        var set = _scene.Switching.InUse!;
        _tree.Restyle(set.Theme, FaceOf(SwitchDefs.DisplayFont));
        _line.Text = "xyz";
        _tree.LayOut(Screen, Screen);
        var list = new UiDrawList(
            new DrawQuad[64],
            new DrawGlyphRun[32],
            new LaidOutGlyph[1024],
            new DrawPolyline[4],
            new Vector2[2 * Screen]);
        list.StartFrame(_tree.RectangleOf(WidgetTree.Root));
        _tree.WriteDrawList(list);

        var missing = 0;
        _scene.Frame(() => missing = MissingOf(list));
        return missing;
    }

    private int MissingOf(UiDrawList list)
    {
        var missing = 0;
        foreach (var run in list.GlyphRuns)
        {
            foreach (var glyph in list.Glyphs.Slice(run.FirstGlyph, run.GlyphCount))
            {
                missing += _scene.Glyphs.TryGet(SwitchDefs.DisplayFont, run.PixelSize, glyph.Glyph, out _) ? 0 : 1;
            }
        }

        return missing;
    }

    private void BuildTheScreen(IFontFace face)
    {
        _tree = new WidgetTree();
        _rows = new WrittenRows([_names, _held]);
        _line = new TextWidget("abc", face, OwnSize);
        var chart = new BarChartWidget(face, OwnSize);
        chart.Show([10, 40, 25], colour: null);
        Add(WidgetTree.Text, _line);
        Add(WidgetTree.Table, new TableWidget(_rows, [200, 200], RowHeight, face, OwnSize, ["Good", "Held"]));
        Add(WidgetTree.List, new ListWidget(new WrittenRows([_names]), RowHeight, face, OwnSize));
        Add(WidgetTree.BarChart, chart);
    }

    private void Add(NamespacedId kind, object state) => _tree.Add(
        WidgetTree.Root, _tree.KindFor(kind), new WidgetLayout { Width = Screen, Height = 90 }, state);

    private IFontFace FaceOf(int font) =>
        _scene.Fonts.TryFace(font, out var face)
            ? face
            : throw new InvalidOperationException("The scene's font was not read.");
}
