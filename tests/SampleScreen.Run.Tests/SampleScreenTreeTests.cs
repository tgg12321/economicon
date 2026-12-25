// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;
using Economicon.Core;
using Economicon.Core.Jobs;
using Economicon.Sim;
using Economicon.UI;
using Microsoft.Extensions.Logging;
using NUnit.Framework;
using SampleScreen.Presentation;
using SampleScreenPack;

namespace SampleScreen.Run.Tests;

/// <summary>
/// The sample's screen as an agent reads and drives it: the widget tree the program's own pack declares,
/// copied and written as the JSON the control API answers with, and a header pressed by widget ID. The screen
/// is opened out of the packs beside this program and filled from a world running the sample's own module, so
/// what these tests read is the screen a run shows. No window and no GPU anywhere: a screen is data.
/// </summary>
[TestFixture]
internal sealed class SampleScreenTreeTests
{
    /// <summary>The size the screen is written at, which every supported size is a whole scale of.</summary>
    private const int Width = 1920;

    private const int Height = 1080;

    private const long At = 1_000;

    private const int Tabs = 2;

    private PackSet _packs = null!;
    private FontLibrary _fonts = null!;
    private JsonLinesLog _log = null!;
    private MetricSampler _metrics = null!;
    private JobScheduler _jobs = null!;
    private World _world = null!;
    private ScreenView _view = null!;

    [SetUp]
    public void OpenTheScreen()
    {
        _log = new JsonLinesLog(Stream.Null, 0, LogLevel.Information);
        _metrics = new MetricSampler(8);
        _jobs = new JobScheduler(1);
        _packs = SampleScreenRun.OpenPacks(SampleScreenRun.BesideTheProgram);
        var screens = SampleScreenRun.TheScreensOf(_packs);
        _fonts = new FontLibrary(
            TrueTypeFonts.Read, SampleScreenRun.LargestFontBytes, _log.CreateLogger("engine:text"));
        var font = SampleScreenRun.TheFontOf(_packs, _fonts);
        _view = new ScreenView(
            screens,
            new NamespacedId(SampleScreenArguments.DefaultScreen),
            SampleScreenRun.TheFaceOf(_fonts, font),
            SampleScreenRun.PixelSize,
            SampleScreenModule.DefaultLines,
            PublicationHandover<PublishedLine>.MinimumBufferCount,
            // Nothing here clicks the step button, so no order is ever given: a step ordered from a test that
            // wired none would fail here rather than quietly do nothing (SampleScreenCommandTests orders one).
            () => Assert.Fail("The screen ordered a step from a test that wired none."));
        _world = new WorldBuilder([new SampleScreenModule()])
        {
            Seed = new WorldSeed(1),
            Time = TimeProvider.System,
            Log = _log,
            Metrics = _metrics,
            Profiler = new Profiler(TimeProvider.System, 8),
            Jobs = _jobs,
            ChunkSize = 16,
            MaximumLiveEntityIds = SampleScreenModule.DefaultLines,
            TimedTickCapacity = 1,
        }.Build();
        _view.Subscribe(_world);
    }

    [TearDown]
    public void CloseTheScreen()
    {
        _jobs.Dispose();
        _metrics.Dispose();
        _packs.Dispose();
        _log.Dispose();
    }

    [Test]
    public void Tree_TheSampleScreen_HoldsTheTabsTheHeadingAndTheList()
    {
        DrawTheNextTick();

        using var tree = TreeJson.Of(_view.Tree);
        Assert.Multiple(() =>
        {
            Assert.That(
                TreeJson.Text(TreeJson.WidgetNamed(tree, "samplescreen:heading")),
                Is.EqualTo("Sample lines"));
            var sheets = TreeJson.WidgetNamed(tree, "samplescreen:sheets");
            Assert.That(TreeJson.Kind(sheets), Is.EqualTo("engine:tabs"));
            Assert.That(TreeJson.State(sheets, "chosen"), Is.Zero, "the first tab, as a strip starts");
            Assert.That(TreeJson.State(sheets, "tabCount"), Is.EqualTo(Tabs));
            var lines = TreeJson.WidgetNamed(tree, "samplescreen:lines");
            Assert.That(TreeJson.Kind(lines), Is.EqualTo("engine:list"));
            Assert.That(TreeJson.State(lines, "rowCount"), Is.EqualTo(SampleScreenModule.DefaultLines));
            Assert.That(TreeJson.State(lines, "selectedRow"), Is.EqualTo(ListWidget.NoRow));
            Assert.That(TreeJson.Rows(lines), Has.Length.EqualTo(SampleScreenModule.DefaultLines));
        });
    }

    /// <summary>
    /// The rows are the simulation's: nothing on this side of the publication makes one up, so a screen that
    /// has been handed no publication shows no row at all (goal.md, <i>the screen sees only published view
    /// models</i>).
    /// </summary>
    [Test]
    public void Tree_BeforeAnyPublicationHasArrived_HoldsNoRowOfItsOwn()
    {
        _view.Draw(Width, Height, TreeJson.ADrawList());

        using var tree = TreeJson.Of(_view.Tree);
        var lines = TreeJson.WidgetNamed(tree, "samplescreen:lines");
        Assert.Multiple(() =>
        {
            Assert.That(TreeJson.State(lines, "rowCount"), Is.Zero);
            Assert.That(TreeJson.Rows(lines), Is.Empty);
            Assert.That(_view.ShownTick, Is.Null);
        });
    }

    [Test]
    public void Tree_AfterAPublicationWhoseValuesMoved_HoldsTheMovedValues()
    {
        DrawTheNextTick();
        string[] before;
        using (var first = TreeJson.Of(_view.Tree))
        {
            before = TreeJson.Rows(TreeJson.WidgetNamed(first, "samplescreen:lines"));
        }

        DrawTheNextTick();

        using var tree = TreeJson.Of(_view.Tree);
        var lines = TreeJson.WidgetNamed(tree, "samplescreen:lines");
        Assert.Multiple(() =>
        {
            Assert.That(_view.ShownTick, Is.EqualTo(1), "the tick the second publication was of");
            Assert.That(TreeJson.Rows(lines), Is.Not.EqualTo(before), "every reading moves with the tick");
            Assert.That(TreeJson.Rows(lines), Has.Length.EqualTo(SampleScreenModule.DefaultLines));
        });
    }

    [Test]
    public void PressHeader_TheSecondTabById_ShowsItChosenAndTheFirstTabsWidgetsGone()
    {
        DrawTheNextTick();

        Assert.That(_view.Tree.SortBy("samplescreen:sheets", 1, At), Is.EqualTo(InputRefusal.None));
        _view.Draw(Width, Height, TreeJson.ADrawList());

        using var tree = TreeJson.Of(_view.Tree);
        Assert.Multiple(() =>
        {
            Assert.That(
                TreeJson.State(TreeJson.WidgetNamed(tree, "samplescreen:sheets"), "chosen"), Is.EqualTo(1));
            Assert.That(
                TreeJson.Shown(TreeJson.WidgetNamed(tree, "samplescreen:notes")),
                Is.True,
                "the second tab's own text");
            Assert.That(
                TreeJson.Shown(TreeJson.WidgetNamed(tree, "samplescreen:lines")),
                Is.False,
                "the first tab's list");
            Assert.That(
                TreeJson.Shown(TreeJson.WidgetNamed(tree, "samplescreen:lines-tab")),
                Is.False,
                "and what held it");
        });
    }

    // One tick of the sample's world and the one frame that draws what it published: the rows reach the
    // screen the way a run's do, through the hand-over the module publishes into.
    private void DrawTheNextTick()
    {
        _world.Advance();
        Assert.That(_view.Handover.TryTake(out var published), Is.True, "the tick published nothing");
        try
        {
            _view.Show(published.Tick, published.Rows);
        }
        finally
        {
            _view.Handover.Release();
        }

        _view.Draw(Width, Height, TreeJson.ADrawList());
    }
}
