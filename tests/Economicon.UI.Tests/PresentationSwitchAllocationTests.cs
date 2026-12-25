// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Testing;
using NUnit.Framework;

namespace Economicon.UI.Tests;

/// <summary>
/// What a switch costs the frames it runs over (goal work/m5-themes-text, *Performance*): a warming frame
/// walks the glyphs the new set needs and asks the supply for what is missing, and a frame with no switch
/// under way does nothing at all. Neither may touch the heap. The load and the list it builds run off the
/// frame thread and are not measured here.
/// </summary>
// Allocation.Measure counts the bytes of one thread, so nothing else may run beside this fixture.
[NonParallelizable]
internal sealed class PresentationSwitchAllocationTests
{
    private const int WarmUpFrames = 20;
    private const int MeasuredFrames = 2_000;

    /// <summary>More frames than the measurement takes, so the warming never reaches its bound and swaps.</summary>
    private const int FramesAWarmingMayTake = 1_000_000;

    private const int Screen = 400;

    private static readonly object[] Cells = [new[] { "Grain", "Wool" }, new long[] { 42, 7 }];

    private SwitchScene _scene = null!;

    [SetUp]
    public void SetUp() => _scene = new SwitchScene(
        SwitchDefs.Themes,
        SwitchDefs.Texts,
        SwitchDefs.Fonts(),
        mostFramesAWarmingTakes: FramesAWarmingMayTake);

    [TearDown]
    public void TearDown() => _scene.Dispose();

    [Test]
    public void Advance_FrameAfterFrameOfWarming_AllocatesNothing()
    {
        // Nothing rasterizes in these frames, so every glyph of the set stays missing and every frame warms
        // again: the walk, the face's answer and the ask are what is measured.
        _scene.Switching.Begin(
            _scene.Content.Switching(new NamespacedId(SwitchScene.Plain), "en"), UiScale.One);
        _scene.WaitForTheLoad();

        var allocated = Allocation.Measure(WarmUpFrames, MeasuredFrames, _ => WarmOneFrame());

        Assert.Multiple(() =>
        {
            Assert.That(allocated, Is.Zero);
            Assert.That(_scene.Switching.State, Is.EqualTo(SwitchState.Warming), "it warmed all the way");
            Assert.That(_scene.Switching.GlyphsToWarm, Is.EqualTo(3));
        });
    }

    [Test]
    public void Advance_FrameAfterFrameOfWarmingWhatAScreenShows_AllocatesNothing()
    {
        var (tree, _) = AScreen();
        _scene.Switching.Begin(
            _scene.Content.Switching(new NamespacedId(SwitchScene.Plain), "en"), UiScale.One, tree);
        _scene.WaitForTheLoad();

        var allocated = Allocation.Measure(WarmUpFrames, MeasuredFrames, _ => WarmOneFrame());

        Assert.Multiple(() =>
        {
            Assert.That(allocated, Is.Zero);
            Assert.That(_scene.Switching.State, Is.EqualTo(SwitchState.Warming), "it warmed all the way");
            Assert.That(_scene.Switching.GlyphsToWarm, Is.GreaterThan(3), "more than the wording's three");
        });
    }

    [Test]
    public void LayOut_FrameAfterFrameOfAScreenRestyledInAnotherFace_AllocatesNothing()
    {
        var (tree, chart) = AScreen();
        var list = new UiDrawList(new DrawQuad[64], new DrawGlyphRun[32], new LaidOutGlyph[1024]);
        tree.Restyle(ResolvedTheme.Nothing, new BoxFontFace(narrowestWidthSixths: 4));

        var allocated = Allocation.Measure(WarmUpFrames, MeasuredFrames, frame =>
        {
            chart.Show([10, 20 + (frame % 7)], colour: null);
            tree.LayOut(Screen, Screen);
            list.StartFrame(tree.RectangleOf(WidgetTree.Root));
            tree.WriteDrawList(list);
        });

        Assert.Multiple(() =>
        {
            Assert.That(allocated, Is.Zero);
            Assert.That(list.GlyphRuns.Length, Is.GreaterThan(4), "the table's cells and the chart's labels");
        });
    }

    [Test]
    public void Advance_FrameAfterFrameWithNoSwitchUnderWay_AllocatesNothing()
    {
        var switched = true;

        var allocated = Allocation.Measure(WarmUpFrames, MeasuredFrames, _ => switched = _scene.Switching.Advance());

        Assert.Multiple(() =>
        {
            Assert.That(allocated, Is.Zero);
            Assert.That(switched, Is.False);
        });
    }

    private static (WidgetTree Tree, BarChartWidget Chart) AScreen()
    {
        var face = new BoxFontFace();
        var tree = new WidgetTree();
        var layout = new WidgetLayout { Width = Screen, Height = Screen / 2 };
        tree.Add(
            WidgetTree.Root,
            tree.KindFor(WidgetTree.Table),
            layout,
            new TableWidget(
                new WrittenRows(Cells), [200, 200], 20, face, 11));
        var chart = new BarChartWidget(face, pixelSize: 11);
        chart.Show([10, 20], colour: null);
        tree.Add(WidgetTree.Root, tree.KindFor(WidgetTree.BarChart), layout, chart);
        tree.LayOut(Screen, Screen);
        return (tree, chart);
    }

    private void WarmOneFrame()
    {
        _scene.Glyphs.StartFrame();
        _scene.Switching.Advance();
    }
}
