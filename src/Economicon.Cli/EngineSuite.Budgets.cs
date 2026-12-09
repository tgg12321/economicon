// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Cli;

// Each scenario's size and budget, and the measurements the budget was set from, in the order a pass runs
// the scenarios. Apart from EngineSuite.cs, which makes and runs them, so neither file outgrows the
// length the guard scan allows.
public sealed partial class EngineSuite
{
    // diag-load's M0 definition: 10,000 measured ticks after 100 warm-up ticks, each one a thousand profiler
    // zones, a thousand metric values across a hundred series and a hundred log lines
    // (work/m0-diagnostics/goal.md; work/m1-measurement/questions.md, A9 on why the warm-up stays at 100).
    private const int DiagLoadWarmUpTicks = 100;
    private const int DiagLoadMeasuredTicks = 10_000;

    // The owner's approved M0 budget for diag-load (work/m1-measurement/goal.md, *Performance*).
    private static readonly TickBudget DiagLoadBudget = new(
        Median: TimeSpan.FromMicroseconds(200),
        Percentile99: TimeSpan.FromMicroseconds(400),
        Maximum: TimeSpan.FromMilliseconds(2));

    // What diag-load's log may write in a tick: twice what the load writes, so it runs below the limit and
    // writes every line it wrote when its baseline was stored (work/m1-jobs/goal.md, *Done when*). The limit
    // is checked on every line all the same, which is the part of its cost a tick below it pays.
    private const int DiagLoadLogLinesPerTick = 2 * DiagModule.LinesPerTick;

    // fixed-math's definition: a million overflow-checked Fixed64 multiply-and-adds a tick
    // (work/m1-fixed-math/goal.md, *Performance*). An odd count of measured ticks puts the median on the
    // middle tick rather than the lower of two, and 101 is the first odd count whose 99th percentile is not
    // the slowest tick, by the nearest rank the measurement takes percentiles at
    // (ScenarioMeasurement.AtPercent). A tick is milliseconds rather than microseconds, so a longer run would
    // buy a steadier median with seconds of every pass. Five warm-up ticks: the engine compiles a method once
    // and for all on its first call (TieredCompilation is off), so there is no tier to climb out of, only
    // caches to fill.
    private const int FixedMathWarmUpTicks = 5;
    private const int FixedMathMeasuredTicks = 101;

    // The goal's provisional budget was a median of 6.9 ms, the whole frame at 144 fps. Four Release runs on
    // the owner's PC measured medians of 1.322 to 1.341 ms and 99th percentiles to 1.385 ms, and a loaded
    // machine took a 99th percentile to 2.607 ms (work/m1-fixed-math/progress.md, T6), so the median is
    // tightened to 1.9x the slowest median measured and the 99th percentile to 2.5x the worst, which leaves
    // room for the owner's own game beside the run. The slowest tick keeps the frame: a million products may
    // not cost a whole frame, however loaded the machine. A provisional budget may be tightened and never
    // loosened (goal.md, *Performance*).
    private static readonly TickBudget FixedMathBudget = new(
        Median: TimeSpan.FromMilliseconds(2.5),
        Percentile99: TimeSpan.FromMilliseconds(3.5),
        Maximum: TimeSpan.FromMilliseconds(6.9));

    // dmath's definition: 25,000 calls each of Sqrt, Exp, Log and Pow a tick (work/m1-fixed-math/goal.md,
    // *Performance*). The tick counts are fixed-math's and for its reasons: an odd count of measured ticks
    // puts the median on the middle tick, 101 is the first odd count whose 99th percentile is not the slowest
    // tick, and five warm-up ticks fill caches where there is no compilation tier to climb out of.
    private const int DMathWarmUpTicks = 5;
    private const int DMathMeasuredTicks = 101;

    // The goal's provisional budget, set without a measurement, is a median of 6.9 ms - the whole frame at
    // 144 fps - for the 100,000 calls. Eight Release runs on the owner's PC, four of them four at a time,
    // measured medians of 4.252 to 4.435 ms, 99th percentiles to 5.034 ms and a slowest tick of 5.489 ms
    // (work/m1-fixed-math/progress.md, T15). That is 1.56x under the provisional median, where fixed-math's
    // measurement was 5x under its own, so the median stays where the owner set it: the frame. The 99th
    // percentile is held to the same frame, and the slowest tick to two of them, which is the most any frame
    // may cost during play (docs/design, section 9). A provisional budget may be tightened and never
    // loosened (goal.md, *Performance*).
    private static readonly TickBudget DMathBudget = new(
        Median: TimeSpan.FromMilliseconds(6.9),
        Percentile99: TimeSpan.FromMilliseconds(6.9),
        Maximum: TimeSpan.FromMilliseconds(13.8));

    // rng-draws' definition: a million entities, one draw from each one's own stream a tick
    // (work/m1-rng-ids/goal.md, *Performance*). The tick counts are fixed-math's and for its reasons: a tick
    // is milliseconds rather than microseconds, an odd count of measured ticks puts the median on the middle
    // tick, and 101 is the first odd count whose 99th percentile is not the slowest tick.
    private const int RngDrawsWarmUpTicks = 5;
    private const int RngDrawsMeasuredTicks = 101;

    // The goal's provisional budget was a median of 6.9 ms, the whole frame at 144 fps
    // (work/m1-rng-ids/goal.md, *Performance*). Five Release runs of the scenario on the owner's PC measured
    // medians of 2.398 to 2.446 ms, 99th percentiles to 2.524 ms and a slowest tick of 2.593 ms
    // (work/m1-rng-ids/progress.md, T14), so the median is tightened to 1.9x the slowest median measured and
    // the 99th percentile to 2.5x the worst, as fixed-math's budget is, which leaves room for the owner's own
    // game beside the run. The slowest tick keeps the frame: a million draws may not cost a whole frame,
    // however loaded the machine. A provisional budget may be tightened and never loosened (goal.md,
    // *Performance*).
    private static readonly TickBudget RngDrawsBudget = new(
        Median: TimeSpan.FromMilliseconds(4.6),
        Percentile99: TimeSpan.FromMilliseconds(6.3),
        Maximum: TimeSpan.FromMilliseconds(6.9));

    // entity-ids' definition: a thousand allocations and a thousand removals a tick in an allocator holding
    // 100,000 live IDs (work/m1-rng-ids/goal.md, *Performance*). Its tick is microseconds rather than
    // milliseconds, so the tick counts are diag-load's order of magnitude and not fixed-math's: thousands of
    // samples steady a median the clock can barely resolve one tick of, and 10,101 ticks of a few
    // microseconds are a tenth of a second of a pass. An odd measured count puts the median on the middle
    // tick rather than the lower of two.
    private const int EntityIdsWarmUpTicks = 100;
    private const int EntityIdsMeasuredTicks = 10_001;

    // The goal's provisional budget was a median of 100 us, a tenth of the epic's entity-load median, set
    // without a measurement (work/m1-rng-ids/goal.md, *Performance*). Five Release runs of the scenario on
    // the owner's PC measured medians of 7.4 to 7.5 us, 99th percentiles to 12.7 us and worst ticks to
    // 119.3 us (progress.md, T15), so the median is tightened to 1.9x the slowest median measured and the
    // 99th percentile to 2.5x the worst, as fixed-math's and rng-draws' budgets are.
    //
    // The maximum is the one the provisional did not name, and it is not the frame the two millisecond
    // scenarios use: at 7.5 us a tick this scenario's worst tick is the operating system taking the core
    // away and not the work, and the maximum is also what counts a hitch (ScenarioMeasurement), so a
    // maximum the owner's own game trips would report hitches that are nothing of the sort. It is set at
    // 2.5x the worst tick measured, the same multiplier the 99th percentile gets. A provisional budget may
    // be tightened and never loosened (goal.md, *Performance*); the median here is 7x under it.
    private static readonly TickBudget EntityIdsBudget = new(
        Median: TimeSpan.FromMicroseconds(14),
        Percentile99: TimeSpan.FromMicroseconds(32),
        Maximum: TimeSpan.FromMicroseconds(300));

    // schedule-load's definition: the two hundred systems that do nothing of ScheduleLoadModule (goal.md,
    // *Performance*). A tick is tens of microseconds rather than milliseconds, so the tick counts are
    // diag-load's and entity-ids' order of magnitude and not fixed-math's: thousands of samples steady a
    // median the clock can barely resolve one tick of. An odd measured count puts the median on the middle
    // tick rather than the lower of two.
    private const int ScheduleLoadWarmUpTicks = 100;
    private const int ScheduleLoadMeasuredTicks = 10_001;

    // The epic's provisional budget was a median of 50 us, a 99th percentile of 100 us and a slowest tick of
    // 1 ms, set without a measurement (goal.md, *Performance*). Six Release runs on the owner's PC, with
    // other lanes building beside them, measured medians of 11.4 to 11.7 us and 99th percentiles of 13.5 to
    // 13.9 us (work/m1-world-schedule/progress.md, T8), so the median is tightened to 1.9x the slowest
    // median measured and the 99th percentile to 2.5x the worst, the multipliers the other scenarios' budgets
    // use.
    //
    // The slowest tick stays where the epic set it. Those runs' worst ticks were 17.5 to 87.8 us, a spread of
    // five: at 11.5 us a tick the worst of ten thousand is the operating system taking the core away and not
    // the work, and the maximum is also what counts a hitch (ScenarioMeasurement), so a maximum drawn from
    // those numbers would report hitches that are nothing of the sort while the owner's own game runs beside
    // the pass. A provisional budget may be tightened and never loosened (goal.md, *Performance*).
    private static readonly TickBudget ScheduleLoadBudget = new(
        Median: TimeSpan.FromMicroseconds(22),
        Percentile99: TimeSpan.FromMicroseconds(35),
        Maximum: TimeSpan.FromMilliseconds(1));

    // hash-load's definition: every row of a table store of 1,000,000 rows of 4 columns of 8 bytes written
    // and hashed a tick, beside a second one no tick writes (work/m1-table-stores-hashing/goal.md,
    // *Performance*). The tick counts are fixed-math's and for its
    // reasons: a tick is milliseconds rather than microseconds, an odd count of measured ticks puts the
    // median on the middle tick, and 101 is the first odd count whose 99th percentile is not the slowest tick.
    private const int HashLoadWarmUpTicks = 5;
    private const int HashLoadMeasuredTicks = 101;

    // The goal's provisional budget was a median of 6.9 ms, the whole frame at 144 fps
    // (work/m1-table-stores-hashing/goal.md, *Performance*). Five Release runs of the scenario on the owner's
    // PC, other work running beside them, measured medians of 1.583 to 1.738 ms, 99th percentiles to 1.900 ms
    // and a slowest tick of 1.968 ms (progress.md, T4), so the median is tightened to 1.9x the slowest median
    // measured and the 99th percentile to 2.5x the worst, as fixed-math's and rng-draws' budgets are. That
    // median is also under what the same bytes cost when they are copied before they are hashed (3.9 to
    // 4.4 ms; progress.md, T1), so a copy that crept into the hash fails here. The slowest tick keeps the
    // frame: 32 MB written and hashed may not cost a whole frame, however loaded the machine. A provisional
    // budget may be tightened and never loosened.
    private static readonly TickBudget HashLoadBudget = new(
        Median: TimeSpan.FromMilliseconds(3.3),
        Percentile99: TimeSpan.FromMilliseconds(4.8),
        Maximum: TimeSpan.FromMilliseconds(6.9));

    // jobs-load's definition: one ordered reduction over a million elements a tick, measured on 1 thread
    // and on 8 (work/m1-jobs/goal.md, *Performance*). Both runs have the same tick counts, since the two
    // medians are read against each other: 101 measured ticks for fixed-math's reasons (an odd count, and
    // the first whose 99th percentile is not the slowest tick), and ten warm-up ticks, in which the
    // scheduler's workers have each run chunks and the reduction's partials have grown to their size.
    private const int JobsLoadWarmUpTicks = 10;
    private const int JobsLoadMeasuredTicks = 101;
    private const int JobsLoadThreads = 8;
    private const string JobsLoadOnOneThread = $"{Name}:jobs-load-1-thread";
    private const string JobsLoadOnEightThreads = $"{Name}:jobs-load-8-threads";

    // The goal's budget for jobs-load, provisional and the owner's (2026-12-06): the median with 8 threads
    // is at most half the median with 1 thread. Two medians of one pass, so it holds or fails whatever the
    // machine's speed. A provisional budget may be tightened and never loosened (goal.md, *Performance*).
    private const int HalfTheOneThreadMedian = 50;

    // The goal gives jobs-load no time budget of its own, only the ratio above, so each run's budget is the
    // frame: at 144 fps a million-element reduction may not cost a whole frame at the median or the 99th
    // percentile, and its slowest tick may cost two, the most any frame may during play (docs/design,
    // section 9), as dmath's may.
    private static readonly TickBudget JobsLoadBudget = new(
        Median: TimeSpan.FromMilliseconds(6.9),
        Percentile99: TimeSpan.FromMilliseconds(6.9),
        Maximum: TimeSpan.FromMilliseconds(13.8));
}
