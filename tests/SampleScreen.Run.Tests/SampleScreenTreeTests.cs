// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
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

    private const long Frame = 1;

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
            PublicationHandover<PublishedLine>.MinimumBufferCount);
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

        using var tree = TheTree();
        Assert.Multiple(() =>
        {
            Assert.That(Text(WidgetNamed(tree, "samplescreen:heading")), Is.EqualTo("Sample lines"));
            var sheets = WidgetNamed(tree, "samplescreen:sheets");
            Assert.That(Kind(sheets), Is.EqualTo("engine:tabs"));
            Assert.That(State(sheets, "chosen"), Is.Zero, "the first tab, as a strip starts");
            Assert.That(State(sheets, "tabCount"), Is.EqualTo(Tabs));
            var lines = WidgetNamed(tree, "samplescreen:lines");
            Assert.That(Kind(lines), Is.EqualTo("engine:list"));
            Assert.That(State(lines, "rowCount"), Is.EqualTo(SampleScreenModule.DefaultLines));
            Assert.That(State(lines, "selectedRow"), Is.EqualTo(ListWidget.NoRow));
            Assert.That(Rows(lines), Has.Length.EqualTo(SampleScreenModule.DefaultLines));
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
        _view.Draw(Width, Height, TheDrawList());

        using var tree = TheTree();
        var lines = WidgetNamed(tree, "samplescreen:lines");
        Assert.Multiple(() =>
        {
            Assert.That(State(lines, "rowCount"), Is.Zero);
            Assert.That(Rows(lines), Is.Empty);
            Assert.That(_view.ShownTick, Is.Null);
        });
    }

    [Test]
    public void Tree_AfterAPublicationWhoseValuesMoved_HoldsTheMovedValues()
    {
        DrawTheNextTick();
        string[] before;
        using (var first = TheTree())
        {
            before = Rows(WidgetNamed(first, "samplescreen:lines"));
        }

        DrawTheNextTick();

        using var tree = TheTree();
        var lines = WidgetNamed(tree, "samplescreen:lines");
        Assert.Multiple(() =>
        {
            Assert.That(_view.ShownTick, Is.EqualTo(1), "the tick the second publication was of");
            Assert.That(Rows(lines), Is.Not.EqualTo(before), "every reading moves with the tick");
            Assert.That(Rows(lines), Has.Length.EqualTo(SampleScreenModule.DefaultLines));
        });
    }

    [Test]
    public void PressHeader_TheSecondTabById_ShowsItChosenAndTheFirstTabsWidgetsGone()
    {
        DrawTheNextTick();

        Assert.That(_view.Tree.SortBy("samplescreen:sheets", 1, At), Is.EqualTo(InputRefusal.None));
        _view.Draw(Width, Height, TheDrawList());

        using var tree = TheTree();
        Assert.Multiple(() =>
        {
            Assert.That(State(WidgetNamed(tree, "samplescreen:sheets"), "chosen"), Is.EqualTo(1));
            Assert.That(Shown(WidgetNamed(tree, "samplescreen:notes")), Is.True, "the second tab's own text");
            Assert.That(Shown(WidgetNamed(tree, "samplescreen:lines")), Is.False, "the first tab's list");
            Assert.That(Shown(WidgetNamed(tree, "samplescreen:lines-tab")), Is.False, "and what held it");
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

        _view.Draw(Width, Height, TheDrawList());
    }

    // Room for everything one frame of this screen writes, sized as generously as a test needs.
    private static UiDrawList TheDrawList() =>
        new(new DrawQuad[256], new DrawGlyphRun[256], new LaidOutGlyph[256 * TableWidget.CharactersPerCell]);

    // The screen as the control API answers it: one copy of the tree, written as JSON and read back, so these
    // tests read exactly the fields an agent driving the screen reads.
    private JsonDocument TheTree()
    {
        var copy = new ScreenCopy();
        copy.Take(_view.Tree, Frame);
        using var written = new MemoryStream();
        ScreenCopyJson.Write(copy, written);
        written.Position = 0;
        return JsonDocument.Parse(written);
    }

    private static JsonElement WidgetNamed(JsonDocument tree, string id)
    {
        foreach (var widget in tree.RootElement.GetProperty("widgets").EnumerateArray())
        {
            if (string.Equals(widget.GetProperty("id").GetString(), id, StringComparison.Ordinal))
            {
                return widget;
            }
        }

        Assert.Fail($"The tree holds no widget of ID '{id}'.");
        return default;
    }

    private static string? Text(JsonElement widget) => widget.GetProperty("text").GetString();

    private static string? Kind(JsonElement widget) => widget.GetProperty("kind").GetString();

    private static bool Shown(JsonElement widget) => widget.GetProperty("shown").GetBoolean();

    private static int State(JsonElement widget, string field) =>
        widget.GetProperty("state").GetProperty(field).GetInt32();

    private static string[] Rows(JsonElement widget) =>
        [.. widget.GetProperty("rows").GetProperty("rows").EnumerateArray()
            .Select(row => row.GetProperty("cells")[0].GetString()!)];
}
