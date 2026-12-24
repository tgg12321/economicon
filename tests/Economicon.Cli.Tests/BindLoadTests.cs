// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.CompilerServices;
using Economicon.Core;
using Economicon.DrivenHost;
using Economicon.Core.Jobs;
using Economicon.Sim;
using Economicon.Testing;
using Economicon.UI;
using Microsoft.Extensions.Logging;
using NUnit.Framework;

namespace Economicon.Cli.Tests;

/// <summary>
/// The <c>bind-load</c> scenario's binding at a size a fast test can run: a view model filled from the
/// publication of every entity's values, and a table laid out over the list it binds. What a tick changes,
/// what a take compares and what a layout re-reads is the same shape at any size, so 64 rows prove it; the
/// scenario's own 10,000 are the module's constants.
/// </summary>
// Apart from the fixtures that run in parallel: this one measures allocation (Allocation.Measure).
[NonParallelizable]
public class BindLoadTests
{
    private const int Rows = 64;
    private const int ChangedPerTick = 16;
    private const int VisibleRows = 8;
    private const int RowHeight = 24;
    private const int PixelSize = 8;
    private const int Columns = BindLoadModule.ValuesPerEntity + 1;
    private const int AreaWidth = Columns * 64;
    private const int AreaHeight = VisibleRows * RowHeight;

    // Enough ticks and frames that a byte allocated once in either shows, and few enough to stay well inside
    // the second a fast test has.
    private const int WarmUpTicks = 2;
    private const int MeasuredTicks = 4;

    private static readonly int[] ColumnWidths = [64, 64, 64, 64, 64, 64, 64, 64];

    [Test]
    public void Take_ThePublicationOfAFilledWorld_HoldsARowAnEntityOfEightWholeNumbers()
    {
        using var metrics = new MetricSampler(capacity: 4);
        var view = new BindLoadView(bufferCount: 3, rowCapacity: Rows);
        var world = TheFilledWorld(new BindLoadModule(Rows, ChangedPerTick), metrics, view);
        var table = TheTableOver(view);
        var tree = TheTreeOver(table);

        TakeTheNewest(view);
        tree.LayOut(AreaWidth, AreaHeight);

        Assert.That(view.Values.RowCount, Is.EqualTo(Rows));
        Assert.That(view.Values.ColumnCount, Is.EqualTo(Columns));
        Assert.That(table.RowsLaidOut, Is.EqualTo(VisibleRows));
        // Every column of the first visible row carries a number the simulation published: the entity's own
        // and its seven values.
        Assert.That(table.TextOf(table.Cells[0]).ToString(), Is.Not.Empty);
        Assert.That(table.TextOf(table.Cells[Columns - 1]).ToString(), Is.Not.Empty);
    }

    [Test]
    public void Take_ASecondPublication_ComparesEveryRowAndAppliesTheRowsTheTickChanged()
    {
        using var metrics = new MetricSampler(capacity: 4);
        var view = new BindLoadView(bufferCount: 3, rowCapacity: Rows);
        var world = TheFilledWorld(new BindLoadModule(Rows, ChangedPerTick), metrics, view);
        TakeTheNewest(view);

        world.Advance();
        TakeTheNewest(view);

        Assert.That(view.Values.RowsCompared, Is.EqualTo(Rows));
        Assert.That(view.Values.ChangesApplied, Is.EqualTo(ChangedPerTick));
    }

    // The view at the top of the rows, in the middle of them and at the end: wherever it sits, a frame lays
    // out again the rows of its own window that the tick changed, and no others (goal.md, *Performance*). The
    // tick spreads its changes evenly over the rows, so every window of the same height holds as many.
    [TestCase(0)]
    [TestCase(Rows / 2)]
    [TestCase(Rows - VisibleRows)]
    public void LayOut_AFrameAfterATickThatChangedRows_ReLaysOutTheChangedRowsOfItsWindow(int firstRowShown)
    {
        using var metrics = new MetricSampler(capacity: 4);
        var module = new BindLoadModule(Rows, ChangedPerTick);
        var view = new BindLoadView(bufferCount: 3, rowCapacity: Rows);
        var world = TheFilledWorld(module, metrics, view);
        var table = TheTableOver(view);
        var tree = TheTreeOver(table);
        TakeTheNewest(view);
        table.ScrollOffset = firstRowShown * RowHeight;
        tree.LayOut(AreaWidth, AreaHeight);

        world.Advance();
        TakeTheNewest(view);
        tree.LayOut(AreaWidth, AreaHeight);

        Assert.That(table.RowsRebuilt, Is.EqualTo(VisibleRows / module.ChangedRowStride));
    }

    [Test]
    public void Advance_AfterWarmUp_AllocatesNothing()
    {
        using var metrics = new MetricSampler(capacity: 4);
        var view = new BindLoadView(bufferCount: 3, rowCapacity: Rows);
        var world = TheFilledWorld(new BindLoadModule(Rows, ChangedPerTick), metrics, view, MeasuredTicks);

        // The tick runs on this thread alone, so this thread's count is every byte it allocated.
        var allocated = Allocation.Measure(WarmUpTicks, MeasuredTicks, _ => world.Advance());

        Assert.That(allocated, Is.Zero);
    }

    [Test]
    public void TakeAndLayOut_AFrameATickAfterWarmUp_AllocatesNothing()
    {
        using var metrics = new MetricSampler(capacity: 4);
        var view = new BindLoadView(bufferCount: 3, rowCapacity: Rows);
        var world = TheFilledWorld(new BindLoadModule(Rows, ChangedPerTick), metrics, view, MeasuredTicks);
        var table = TheTableOver(view);
        var tree = TheTreeOver(table);

        var allocated = Allocation.Measure(WarmUpTicks, MeasuredTicks, _ =>
        {
            world.Advance();
            TakeTheNewest(view);
            tree.LayOut(AreaWidth, AreaHeight);
        });

        Assert.That(allocated, Is.Zero);
        Assert.That(table.RowsLaidOut, Is.EqualTo(VisibleRows));
    }

    [Test]
    public void BindLoadRow_HoldsTheEntityAndItsValuesAsEightWholeNumbersAndNothingElse()
    {
        // The writer fills a column by striding over the row's fields, so a row is exactly its eight numbers
        // in order, with no padding between them.
        Assert.That(Unsafe.SizeOf<BindLoadRow>(), Is.EqualTo(Columns * sizeof(long)));
    }

    [Test]
    public void BindLoadModule_WithRowsThatDoNotSpreadOverItsChanges_FailsNamingTheNumbers()
    {
        var failure = Assert.Throws<ArgumentException>(() => new BindLoadModule(Rows, 10));

        Assert.That(failure.Message, Does.Contain("64 rows").And.Contains("10 of them"));
    }

    // The newest publication into the view model's bound list, with its buffer handed straight back, as a
    // frame of the scene does. Its tick says which rows the simulation changed for it.
    private static long TakeTheNewest(BindLoadView view)
    {
        if (!view.Handover.TryTake(out var published))
        {
            throw new InvalidOperationException("The simulation published no rows for this frame.");
        }

        view.Values.Take(published.Rows);
        view.Handover.Release();
        return published.Tick;
    }

    private static TableWidget TheTableOver(BindLoadView view) =>
        new TableWidget(
            new BoundValues<BindLoadView>(view).Rows(nameof(BindLoadView.Values), view.Rows),
            ColumnWidths,
            RowHeight,
            new FixedAdvanceFace(),
            PixelSize);

    // A tree is what lays a widget out: a table is laid out through the same public path a game's screen
    // uses. The tree is made once and laid out every frame, as a game's screen is.
    private static WidgetTree TheTreeOver(TableWidget table)
    {
        var tree = new WidgetTree();
        tree.Add(WidgetTree.Root, tree.KindFor(WidgetTree.Table), new WidgetLayout { Grow = 1 }, table);
        return tree;
    }

    // A world of the load alone, subscribed to by the view model, after the tick that fills it and the first
    // tick that changes rows: the steady state a measured frame reads.
    private static World TheFilledWorld(
        BindLoadModule module, MetricSampler metrics, BindLoadView view, int timedTicks = 1)
    {
        var world = new WorldBuilder([module])
        {
            Seed = new WorldSeed(1),
            Time = TimeProvider.System,
            Log = new JsonLinesLog(Stream.Null, world: 1, LogLevel.Information),
            Metrics = metrics,
            Profiler = new Profiler(TimeProvider.System, capacity: 4),
            // No system of this world splits its work: a scheduler of the calling thread alone makes no
            // thread, so nothing is left to dispose.
            Jobs = new JobScheduler(threadCount: 1),
            ChunkSize = 1,
            MaximumLiveEntityIds = module.Rows,
            StartingEntityRows = module.Rows,
            StartingEntityCommands = module.Rows,
            TimedTickCapacity = timedTicks,
        }.Build();
        view.Subscribe(world);
        world.Advance();
        world.Advance();
        return world;
    }
}
