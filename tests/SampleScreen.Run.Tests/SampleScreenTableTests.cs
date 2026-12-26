// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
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
/// The ten thousand published rows on the sample's screen, as an agent reads and drives them: the table its
/// pack declares, the few rows a frame lays out of it, and the scrolling and sorting a widget ID reaches. The
/// rows are the simulation's own, published every tick from the store its module registers.
/// </summary>
[TestFixture]
internal sealed class SampleScreenTableTests
{
    /// <summary>The size the screen is written at, which every supported size is a whole scale of.</summary>
    private const int Width = 1920;

    private const int Height = 1080;

    private const long At = 1_000;

    private const string Table = "samplescreen:entries";

    /// <summary>
    /// The rows the table's box shows: 896 logical units high, a header strip one row deep, and rows
    /// <see cref="RowHeight"/> high, as the layout file writes them.
    /// </summary>
    private const int VisibleRows = (896 - RowHeight) / RowHeight;

    /// <summary>The column the layout file gives the group, which many rows share a value of.</summary>
    private const int GroupColumn = 1;

    /// <summary>How tall a row of the table is, as the layout file writes it.</summary>
    private const int RowHeight = 56;

    /// <summary>
    /// What one turn of the wheel is worth in logical units: the engine's neutral look, which the sample's
    /// own theme leaves as it is.
    /// </summary>
    private const int WheelStep = 48;

    /// <summary>
    /// Turns of the wheel worth more than a whole row, so the first row on show moves and not only the
    /// offset inside it.
    /// </summary>
    private const int NotchesPastARow = 4;

    private const int ScrolledUnits = NotchesPastARow * WheelStep;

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
        _packs = SampleScreenRun.OpenPacks(modded: false, SampleScreenRun.BesideTheProgram);
        var (screens, themes, _) = SampleScreenRun.TheScreensOf(_packs);
        _fonts = new FontLibrary(
            TrueTypeFonts.Read, SampleScreenRun.LargestFontBytes, _log.CreateLogger("engine:text"));
        var font = SampleScreenRun.TheFontOf(_packs, _fonts);
        _view = new ScreenView(
            screens,
            new NamespacedId(SampleScreenArguments.DefaultScreen),
            SampleScreenRun.TheFaceOf(_fonts, font),
            SampleScreenRun.PixelSize,
            SampleScreenModule.DefaultLines,
            SampleScreenModule.DefaultEntries,
            PublicationHandover<PublishedLine>.MinimumBufferCount,
            themes.Resolve(SampleScreenRun.ScreenTheme),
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
        _view.SubscribeToLines(_world);
        _view.SubscribeToEntries(_world);
        _view.SubscribeToTheRange(_world);
        DrawTheNextTick();
    }

    [TearDown]
    public void CloseTheScreen()
    {
        _jobs.Dispose();
        _metrics.Dispose();
        _packs.Dispose();
        _log.Dispose();
    }

    /// <summary>
    /// What an agent asking for the screen is told about the table: four columns bound to the publication's
    /// ten thousand rows, the page of them the last layout laid out, and where the next page starts.
    /// </summary>
    [Test]
    public void Tree_TheSampleScreensTable_HoldsFourColumnsTenThousandRowsAndTheNextRowToAskFor()
    {
        using var tree = TreeJson.Of(_view.Tree);
        var table = TreeJson.WidgetNamed(tree, Table);
        Assert.Multiple(() =>
        {
            Assert.That(TreeJson.Kind(table), Is.EqualTo("engine:table"));
            Assert.That(TreeJson.RowTotal(table), Is.EqualTo(SampleScreenModule.DefaultEntries));
            Assert.That(TreeJson.State(table, "rowCount"), Is.EqualTo(SampleScreenModule.DefaultEntries));
            Assert.That(TreeJson.RowNumbers(table), Has.Length.EqualTo(VisibleRows), "the rows on show");
            Assert.That(TreeJson.NextRow(table), Is.EqualTo(VisibleRows), "where the next page starts");
            Assert.That(TreeJson.Cells(table, 0), Has.Length.EqualTo(4), "a column per field of a row");
            Assert.That(TreeJson.Cells(table, 0)[0], Is.EqualTo("0"), "the first row's own number");
        });
    }

    /// <summary>
    /// A frame works on the rows the table's box shows and no others, whatever the publication holds: what
    /// the frame report says a frame of ten thousand rows cost (goal.md, <i>a 10,000-row table</i>).
    /// </summary>
    [Test]
    public void RowsLaidOut_AFrameOfTheScreen_CountsOnlyTheRowsTheTableShows()
    {
        Assert.Multiple(() =>
        {
            Assert.That(_view.Tree.RowsLaidOut, Is.EqualTo(VisibleRows + SampleScreenModule.DefaultLines));
            Assert.That(_view.Tree.RowsDrawn, Is.EqualTo(VisibleRows + SampleScreenModule.DefaultLines));
        });
    }

    /// <summary>
    /// Notches towards the player move the rows on show down the publication: the table lays out another page
    /// of the same ten thousand rows and copies none of them, and its row total does not move.
    /// </summary>
    /// <summary>
    /// And the store behind those rows answers a state query, so an agent can read what the simulation holds
    /// without the screen at all (.claude/rules/visibility.md, <i>new state is queryable</i>).
    /// </summary>
    [Test]
    public void StateQuery_TheEntriesStore_ReadsTheNumberOfTheFirstRowAndOfTheLast()
    {
        Assert.Multiple(() =>
        {
            Assert.That(StateRead("samplescreen:entries/0/0"), Is.Zero);
            Assert.That(
                StateRead(
                    FormattableString.Invariant($"samplescreen:entries/{SampleScreenModule.DefaultEntries - 1}/0")),
                Is.EqualTo(SampleScreenModule.DefaultEntries - 1));
        });
    }

    [Test]
    public void ScrollBy_TheTableById_MovesItsFirstVisibleRowInTheNextTree()
    {
        Assert.That(_view.Tree.ScrollBy(Table, -NotchesPastARow, At), Is.EqualTo(InputRefusal.None));
        _view.Draw(Width, Height, TreeJson.ADrawList());

        using var tree = TreeJson.Of(_view.Tree);
        var table = TreeJson.WidgetNamed(tree, Table);
        Assert.Multiple(() =>
        {
            Assert.That(TreeJson.State(table, "scrollOffset"), Is.EqualTo(ScrolledUnits));
            Assert.That(TreeJson.RowNumbers(table)[0], Is.EqualTo(ScrolledUnits / RowHeight));
            Assert.That(TreeJson.RowTotal(table), Is.EqualTo(SampleScreenModule.DefaultEntries));
        });
    }

    /// <summary>
    /// Sorting by the group puts every row of the first group first, in their own numbers' order: a sort with
    /// many rows to a value, which is what the group column is there for.
    /// </summary>
    [Test]
    public void SortBy_TheGroupColumnsHeaderById_ShowsTheFirstGroupsRowsFirstInTheNextTree()
    {
        Assert.That(_view.Tree.SortBy(Table, GroupColumn, At), Is.EqualTo(InputRefusal.None));
        _view.Draw(Width, Height, TreeJson.ADrawList());

        using var tree = TreeJson.Of(_view.Tree);
        var table = TreeJson.WidgetNamed(tree, Table);
        Assert.Multiple(() =>
        {
            Assert.That(TreeJson.State(table, "sortedColumn"), Is.EqualTo(GroupColumn));
            Assert.That(TreeJson.StateText(table, "sortedDirection"), Is.EqualTo("ascending"));
            Assert.That(TreeJson.RowNumbers(table)[0], Is.Zero);
            Assert.That(TreeJson.RowNumbers(table)[1], Is.EqualTo(SampleScreenModule.EntryGroups));
            Assert.That(TreeJson.Cells(table, 1)[GroupColumn], Is.EqualTo("0"), "still the first group");
        });
    }

    [Test]
    public void SortBy_TheSameHeaderASecondTime_TurnsTheOrderRoundInTheNextTree()
    {
        Assert.That(_view.Tree.SortBy(Table, GroupColumn, At), Is.EqualTo(InputRefusal.None));
        _view.Draw(Width, Height, TreeJson.ADrawList());

        Assert.That(_view.Tree.SortBy(Table, GroupColumn, At + 1), Is.EqualTo(InputRefusal.None));
        _view.Draw(Width, Height, TreeJson.ADrawList());

        using var tree = TreeJson.Of(_view.Tree);
        var table = TreeJson.WidgetNamed(tree, Table);
        Assert.Multiple(() =>
        {
            Assert.That(TreeJson.StateText(table, "sortedDirection"), Is.EqualTo("descending"));
            Assert.That(
                TreeJson.Cells(table, 0)[GroupColumn],
                Is.EqualTo((SampleScreenModule.EntryGroups - 1).ToString(CultureInfo.InvariantCulture)),
                "the last group first");
        });
    }

    /// <summary>
    /// The rows are the simulation's: a publication whose readings moved shows moved readings in the table,
    /// and its number and group columns stand still, because nothing in the simulation moves them.
    /// </summary>
    [Test]
    public void Tree_AfterAPublicationWhoseReadingsMoved_HoldsTheMovedReadingsAndTheSameNumbers()
    {
        var before = TheFirstRowsCells();

        DrawTheNextTick();

        var after = TheFirstRowsCells();
        Assert.Multiple(() =>
        {
            Assert.That(after[0], Is.EqualTo(before[0]), "the row's own number stands still");
            Assert.That(after[GroupColumn], Is.EqualTo(before[GroupColumn]), "and so does its group");
            Assert.That(after[2], Is.Not.EqualTo(before[2]), "the reading moved with the tick");
            Assert.That(_view.ShownEntryTick, Is.EqualTo(1), "the tick the second publication was of");
        });
    }

    // One field of the entries store as a state query answers it, read out of the world by the same reader
    // econ inspect and the control API answer with.
    private long StateRead(string field)
    {
        Assert.That(StateQuery.ReasonItIsNotAQuery(field, out var query), Is.Null);
        using var answer = new MemoryStream();
        WorldStateJson.Write(_world, query, StateLimits.Of(8, 64).FirstPage, answer);
        answer.Position = 0;
        using var read = JsonDocument.Parse(answer);
        return read.RootElement.GetProperty("value").GetInt64();
    }

    private string[] TheFirstRowsCells()
    {
        using var tree = TreeJson.Of(_view.Tree);
        return TreeJson.Cells(TreeJson.WidgetNamed(tree, Table), 0);
    }

    private void DrawTheNextTick()
    {
        ScreenFrames.TakeTheNextTickOf(_world, _view);
        _view.Draw(Width, Height, TreeJson.ADrawList());
    }
}
