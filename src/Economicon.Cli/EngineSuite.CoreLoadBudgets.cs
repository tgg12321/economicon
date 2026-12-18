// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Sim;

namespace Economicon.Cli;

// The sizes and budgets of the core-load family: the one world, the same world under the whole econ run
// recording path, the sweep of 32 of them and the world with a tick's commands and events in it. Apart from
// EngineSuite.Budgets.cs, which holds the rest of the suite's, so neither file outgrows the length the guard
// scan allows.
public sealed partial class EngineSuite
{
    // core-load's definition: the epic's whole-system shape at full size - 100,000 entities in four
    // archetypes, ten visit systems over every one of them, a field store of 65,536 rows, 1,000 removals and
    // 1,000 spawns a tick, every store hashed every tick - on eight worker threads (goal.md, *Performance*).
    // Its churn is a thousand of a hundred thousand a tick, entity-load's ratio, so the warm-up is that
    // scenario's 300 ticks: three turnovers of the churn, where the free list and the tables reach the shape
    // a long run holds them in (work/m1-entities/progress.md, T1). The goal asks for at least a thousand
    // measured ticks, and an odd count puts the median on the middle tick rather than the lower of two.
    private const int CoreLoadWarmUpTicks = 300;
    private const int CoreLoadMeasuredTicks = 1_001;

    // How often the scenario's world hashes its stores: every tick, which is the goal's shape. Named rather
    // than written as a bare 1, since it is the number the goal's *Done when* item names (goal.md).
    private const int CoreLoadHashesEveryTick = 1;

    // The epic's provisional budget for the scenario, the owner's (2026-12-06): a median of 4 ms, a 99th
    // percentile of 6.9 ms - the whole frame at 144 fps - and a slowest tick of 13.9 ms, two frames and the
    // most any frame may cost during play (docs/design, section 9). Sixteen Release runs on the owner's PC
    // measured medians of 1.999 to 2.229 ms and 99th percentiles of 2.229 to 2.673 ms, with three runs whose
    // worst tick reached 14.0 to 19.6 ms while the owner's games ran beside them (progress.md, T2).
    //
    // All three numbers are left where the owner set them. 1.9x the slowest median measured, the multiplier
    // the suite's other budgets were tightened by, is 4.2 ms - above his own 4 ms - so the median cannot be
    // tightened by that rule at all; and 2.5x the worst quiet 99th percentile is 6.7 ms, a tightening of
    // 3 % that would turn those loaded runs from one failure into two. The maximum is the design's own
    // ceiling for a frame and the line that counts a hitch (ScenarioMeasurement), and a quieter re-measure
    // of each miss came back inside it, which is how a miss measured beside other lanes is judged (goal.md,
    // *Decisions already made*). A provisional budget may be tightened and never loosened (goal.md,
    // *Performance*).
    private static readonly TickBudget CoreLoadBudget = new(
        Median: TimeSpan.FromMilliseconds(4),
        Percentile99: TimeSpan.FromMilliseconds(6.9),
        Maximum: TimeSpan.FromMilliseconds(13.9));

    // The ticks a new core-load world takes to reach its size, each spawning a thousand entities and
    // removing none. They are a world's setup and not a tick a pass measures, as they are for plain
    // core-load, where the world's own builder spends them (StartCoreLoad).
    private static readonly int CoreLoadFillTicks = new CoreLoadModule().FillTicks;

    // The report's names for what a run of the core-load scenario file did beside its times.
    private const string TicksRecordedCountName = "ticksRecorded";
    private const string BytesBufferedCountName = "bytesBuffered";

    // What the recording may cost core-load's tick: econ bench's own regression tolerances, the lines a
    // stored baseline's median and 99th percentile are read against (ScenarioJudgement), because the goal
    // states this budget as those tolerances against plain core-load in the same bench run (goal.md,
    // *Performance*). The two passes are the same world over the same ticks and differ in the recording
    // alone, so the 99th percentile is judged here where the diagnostics pair leaves it reported: the pair
    // compares eight worlds against eight others, where a swing of the machine lands on one pass and not the
    // other (work/m1-jobs/questions.md, Q1). Both numbers are read in one pass on one machine, so the
    // allowance holds or fails whatever the machine's speed. A budget may be tightened and never loosened.
    private static readonly AddedCostLimit WithinTheRegressionTolerancesOfCoreLoad =
        new(CoreLoadName, PercentOfItsMedian: 10) { PercentOfItsPercentile99 = 25 };

    // sweep-load's definition: 32 core-load worlds, seeds 1 to 32, 100 ticks each, on one pool of eight
    // worker threads (goal.md, *Performance*). A measured tick of either scenario of the pair is one world's
    // whole life, so the pass measures 32 of them and warms up with none: the first world carries the
    // process's warm-up in both scenarios alike, and the median of 32 is what the pair is read on.
    private const int NoWarmUpWorld = 0;
    private const int SweptWorldCount = 32;
    private const int SweptWorldTicks = 100;
    private const ulong FirstSweptSeed = 1;
    private const ulong LastSweptSeed = FirstSweptSeed + SweptWorldCount - 1;

    // The goal's provisional budget for the sweep, the owner's deferral of 2026-12-06 made a number: a
    // sweep's total is at most 1.1 times the sum of its worlds run alone on the same pool. Two sets of 32
    // worlds in one pass on one machine, so it holds or fails whatever the machine's speed; T9 measured
    // every world after the first within 6 % of its solo median (progress.md, T9). A provisional budget may
    // be tightened and never loosened (goal.md, *Performance*).
    private static readonly MedianLimit ATenthOverAWorldRunAlone = new(SweepLoadSoloName, Percent: 110);

    // Neither scenario of the pair has a time budget of its own: what the goal set over them is the limit
    // above, and a world's whole life - built, filled, ticked, reported - is not a tick anybody promised a
    // frame of. A time nothing can be over, as the diagnostics variants have, so no world of either counts
    // as a hitch either (ScenarioMeasurement).
    private static readonly TickBudget SweptWorldBudget = new(
        Median: TimeSpan.MaxValue,
        Percentile99: TimeSpan.MaxValue,
        Maximum: TimeSpan.MaxValue);

    // command-load's definition: core-load's world and ticks with a thousand commands a tick, a tenth of
    // them refused, and ten thousand sim events published and read in the same tick (goal.md,
    // *Performance*). Its warm-up and measured ticks are core-load's, because the budget is the difference
    // between the two medians of one pass: a pair measured over different ticks would differ by the ticks as
    // well as by the commands.

    // What this child's commands and events may add to core-load's median, from the epic's *Performance*
    // table: one millisecond, in the same run. A time and not a share of that median, because the number is
    // a promise about the frame and not about core-load. Provisional, set by Claude under the owner's
    // delegation of 2026-12-09; it may be tightened and never loosened (goal.md, *Performance*).
    private static readonly TimeSpan CommandLoadMayAdd = TimeSpan.FromMilliseconds(1);

    private static readonly AddedCostLimit AtMostAMillisecondOverCoreLoad =
        new(CoreLoadName, CommandLoadMayAdd);

    // What checking the goal's ten rules every tick may add to the median of the same world checking no
    // rule: three tenths of that median, in the same run. A share and not a time, because the promise is
    // about what checking costs a tick and not about the frame - the tick it is measured on is a debug run's
    // and never a player's.
    //
    // The *Performance* row's tenth was provisional, set by Claude under the owner's delegation of
    // 2026-12-09 and never measured: scanning ten columns of 100,000 rows costs more on its own than a tenth
    // of this world's tick, so no engine change can bring the scenario inside it. The owner re-set the share
    // from the measured cost in his answer to Q3 (work/m2-tooling-acceptance/questions.md); his goal.md row
    // still states the tenth, which only he changes.
    private const int CheckingInvariantsMayAddPercent = 30;

    private static readonly AddedCostLimit AtMostThreeTenthsOverTheDebugRun =
        new(CoreLoadDebugRunName, CheckingInvariantsMayAddPercent);

    // What the ten rules may add to plain core-load's median while nothing checks them: a tenth, the median
    // half of the tolerance a stored baseline is read against (ScenarioJudgement), which is how the goal
    // asks for the off path to be judged - "checks off add one flag check per tick" (goal.md,
    // *Performance*, "Checks off"). The 99th percentile half of that tolerance is reported and judged by
    // nothing, as every allowance over another scenario's times is (AddedCostLimit). A constant of its own
    // since Q3 re-set what checking the rules may add: the off path measures 2.6 % of core-load's median,
    // so it keeps the tenth it has always been within.
    private const int RegisteredInvariantsMayAddPercent = 10;

    private static readonly AddedCostLimit AtMostATenthOverCoreLoad =
        new(CoreLoadName, RegisteredInvariantsMayAddPercent);

    // The scenario's own three times: core-load's budget plus the millisecond above, since the epic gives
    // command-load no budget of its own beyond what it may add. The median and the 99th percentile are then
    // what core-load's tick may cost with a tick's commands and events in it, and the slowest tick two
    // frames and the millisecond - the most any frame may cost during play, plus what this child adds
    // (docs/design, section 9). A budget may be tightened and never loosened.
    private static readonly TickBudget CommandLoadBudget = new(
        Median: CoreLoadBudget.Median + CommandLoadMayAdd,
        Percentile99: CoreLoadBudget.Percentile99 + CommandLoadMayAdd,
        Maximum: CoreLoadBudget.Maximum + CommandLoadMayAdd);

    // The chunks one tick of the one world cuts its work into, and the pool it cuts them for: its ten visit
    // systems split its 100,000 entities and its fold splits its 65,536-row field store, all at the chunk
    // size the scenario hands in (CoreLoadModule.ScenarioChunkSize).
    private static readonly ParallelWork CoreLoadWork = new(
        CoreLoadThreads,
        CoreLoadModule.ScenarioChunkSize,
        new CoreLoadModule().ChunksPerTick(CoreLoadModule.ScenarioChunkSize));

    // The metric samples each of the eight worlds holds: the ticks of one pass, so a pass's samples are all
    // there to be read and a long fill rolls through them as diag-load's ring does.
    private const int SampleCapacity = CoreLoadWorldsWarmUpTicks + CoreLoadWorldsMeasuredTicks;

    // What one tick of the eight worlds built from one loaded database may cost: the epic's per-world budget
    // eight times over (goal.md, *Performance*, "core-load reading its settings from content stays in its M1
    // budget: median <= 4 ms, 99th percentile <= 6.9 ms, maximum <= 13.9 ms per tick"). A tick of this
    // scenario advances all eight on the same pool of eight threads, so eight per-world budgets is the line
    // the goal's own numbers draw.
    //
    // Measured on the owner's PC the eight worlds built on the host's own numbers hold a median of 18.94 ms,
    // 2.37 ms a world, and a 99th percentile of 23.15 ms (benchmarks/baselines.jsonl, T1 of work/m1-jobs).
    // The suite's tightening rule - 1.9x the slowest median measured, 2.5x the worst quiet 99th percentile -
    // would put the median at about 36 ms and the 99th percentile at about 58 ms, both looser than the
    // owner's own numbers eight times over, so neither can be tightened by that rule, exactly as plain
    // core-load's could not (CoreLoadBudget). The maximum is the design's ceiling for a frame, eight worlds
    // over. A budget may be tightened and never loosened (goal.md, *Performance*).
    private static readonly TickBudget CoreLoadWorldsFromContentBudget = new(
        Median: CoreLoadBudget.Median * CoreLoadWorlds.Worlds,
        Percentile99: CoreLoadBudget.Percentile99 * CoreLoadWorlds.Worlds,
        Maximum: CoreLoadBudget.Maximum * CoreLoadWorlds.Worlds);

    // The chunks one tick of the eight worlds cuts its work into, and the pool it cuts them for: each world's
    // ten visit systems split its 100,000 entities, and its fold splits its 65,536-row field store, all at
    // the chunk size the scenario hands in (CoreLoadModule.ScenarioChunkSize).
    private static readonly ParallelWork CoreLoadWorldsWork = CoreLoadWorlds.WorkOn(CoreLoadThreads);
}
