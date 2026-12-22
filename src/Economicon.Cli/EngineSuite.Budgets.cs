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

    // decimal-math-double's and decimal-math-float's definition: 10,000 calls each of the eleven double
    // functions and of the seven float ones a tick (work/m2-decimal-math/goal.md, *Performance*). The tick
    // counts are dmath's and for its reasons: a tick is milliseconds, an odd count of measured ticks puts the
    // median on the middle tick, 101 is the first odd count whose 99th percentile is not the slowest tick,
    // and five warm-up ticks fill caches where there is no compilation tier to climb out of.
    private const int FMathWarmUpTicks = 5;
    private const int FMathMeasuredTicks = 101;

    // The goal's provisional budgets, set without a measurement from a little under dmath's cost a call: a
    // median of 6.9 ms - the whole frame at 144 fps - for the 110,000 double calls, and 4.4 ms for the 70,000
    // float ones (goal.md, *Performance*).
    //
    // Six Release runs of the engine suite on the owner's PC measured this scenario's median at 4.801 to
    // 4.816 ms, its 99th percentile to 4.883 ms and its slowest tick to 5.023 ms on the four runs where the
    // rest of the suite also held its budgets; the two runs where it did not, and where this median reached
    // 6.665 ms, were the busy PC and not the work (work/m2-decimal-math/progress.md, T9). Tightening as
    // rng-draws and entity-ids are, to 1.9x the slowest median measured and 2.5x the worst 99th percentile,
    // would give 9.1 ms and 12.2 ms: looser than the owner's provisional, so the median stays where he set
    // it, at the frame, as dmath's does at 1.56x under. The 99th percentile is held to the same frame and the
    // slowest tick to two of them, the most any frame may cost during play (docs/design, section 9). A
    // provisional budget may be tightened and never loosened (goal.md, *Performance*).
    private static readonly TickBudget FMathDoubleBudget = new(
        Median: TimeSpan.FromMilliseconds(6.9),
        Percentile99: TimeSpan.FromMilliseconds(6.9),
        Maximum: TimeSpan.FromMilliseconds(13.8));

    // The same six runs measured the float scenario's median at 2.918 to 2.928 ms, its 99th percentile to
    // 2.953 ms and its slowest tick to 2.965 ms on the four quiet ones (progress.md, T9). 1.9x and 2.5x of
    // those are 5.6 ms and 7.4 ms, again looser than the provisional 4.4 ms, which therefore stands; the
    // slowest tick keeps two of it, as the double scenario's does.
    private static readonly TickBudget FMathFloatBudget = new(
        Median: TimeSpan.FromMilliseconds(4.4),
        Percentile99: TimeSpan.FromMilliseconds(4.4),
        Maximum: TimeSpan.FromMilliseconds(8.8));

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

    // entity-load's definition: 100,000 entities in four archetypes, one system updating a component of each
    // and one removing and spawning a thousand a tick, every store hashed every tick (goal.md,
    // *Performance*). A tick is hundreds of microseconds, so the warm-up is the 300 ticks the layout spike
    // used - three turnovers of the thousand a tick churns, where the free list and the tables reach the
    // shape a long run holds them in (progress.md, T1) - and the measured ticks are the spike's thousand. An
    // odd count puts the median on the middle tick rather than the lower of two.
    private const int EntityLoadWarmUpTicks = 300;
    private const int EntityLoadMeasuredTicks = 1_001;

    // The owner's provisional budget was a median of 1 ms and a slowest tick of 6.9 ms, the whole frame at
    // 144 fps (goal.md, *Performance*). Six Release runs of the scenario on the owner's PC measured medians
    // of 229.8 to 240.0 us, 99th percentiles to 286.8 us and a slowest tick of 399 us (progress.md, T9).
    //
    // The median stays where the owner set it. The layout spike measured this same shape - four tables,
    // removals before spawns - at medians of 364 to 515 us and 99th percentiles of 503 to 522 us while five
    // lanes and the owner's own programs ran beside it (progress.md, T1), and a check that only holds on an
    // idle PC is wrong (docs/agents/workflow.md): 1.9x the slowest median measured of the shape is the
    // owner's own 1 ms. The 99th percentile, which the provisional did not name, is 2.5x the worst the shape
    // measured under that load, the multiplier the other scenarios' budgets use. The slowest tick keeps the
    // frame: the churn of a thousand entities may not cost a whole frame, however loaded the machine, and
    // the maximum is also what counts a hitch (ScenarioMeasurement), so a maximum drawn from a quiet pass's
    // 399 us would report hitches that are nothing of the sort while the owner games beside the run - the
    // spike saw maxima of 15 to 31 ms on this PC for this work under load. A provisional budget may be
    // tightened and never loosened (goal.md, *Performance*).
    private static readonly TickBudget EntityLoadBudget = new(
        Median: TimeSpan.FromMilliseconds(1),
        Percentile99: TimeSpan.FromMilliseconds(1.3),
        Maximum: TimeSpan.FromMilliseconds(6.9));

    // field-image's definition: one 2,048 x 2,048 picture of a grid of whole numbers a tick
    // (work/m2-field-images/goal.md, *Performance*). Its tick is tens of milliseconds, so the tick counts
    // are the millisecond scenarios' and for their reasons: an odd count of measured ticks puts the median
    // on the middle tick, 101 is the first odd count whose 99th percentile is not the slowest tick, and five
    // warm-up ticks fill caches where there is no compilation tier to climb out of. The warm-up also buys
    // the buffers: the first picture makes the rasterizer's pixels and the encoder's rows (12 MiB at this
    // size), so the measured ticks draw into buffers that already exist.
    private const int FieldImageWarmUpTicks = 5;
    private const int FieldImageMeasuredTicks = 101;

    // The goal's provisional budget was a second for the median, the 99th percentile and the slowest tick,
    // set without a measurement. The spike measured the whole render-and-encode at a median of 57.5 ms, a
    // 99th percentile of 60.4 ms and a slowest run of 66.7 ms over 100 runs on the owner's PC, with a worst
    // run of 105.5 ms seen under load (work/m2-field-images/progress.md, T1), so the budget is tightened to
    // half the provisional figure: about 8.7x the measured median and 4.7x the worst run seen on a busy
    // machine. It is not tightened further because the owner games on this PC while agents work, and a
    // budget that only holds on an idle PC is wrong. All three are the same number: a picture is a tool path
    // between ticks of a world and never part of one, so its slowest run is not a hitch in a frame and has
    // no reason to be held to a looser figure than its median. A provisional budget may be tightened and
    // never loosened (goal.md, *Performance*).
    private static readonly TickBudget FieldImageBudget = new(
        Median: TimeSpan.FromMilliseconds(500),
        Percentile99: TimeSpan.FromMilliseconds(500),
        Maximum: TimeSpan.FromMilliseconds(500));

    // The bytes a measured tick of field-image may allocate, the one relaxation of the bench's zero-byte
    // rule in the suite. .NET 10 has no deflater that can be reused for a second image and no streamless
    // encoder, so every picture allocates the compressor's object graph: measured at 280 B an image, which
    // does not move with the compression level, the settings or the size of the picture. 512 B a picture was
    // chosen by the session under the owner's overnight delegation and waits on his review (Q1,
    // work/m2-field-images/questions.md). It leaves room above the
    // measured figure without leaving room for a regression: anything that allocated per pixel, per row or
    // on the large object heap is thousands of times past it and still fails the scenario.
    private const int FieldImageBytesAllowedPerTick = 512;

    // What the diagnostics may add to a tick of the eight worlds, the owner's answer to Q1 on 2026-12-10: a
    // fifth of the median the same worlds measure without them. 3.7 ms at this shape, which is 4.6x the
    // median the engine's diagnostics cost it today and above the worst of the 14 quiet Release passes
    // measured on the owner's PC (10.0 %; progress.md, T10), so the allowance holds while he games beside
    // the run and only a real change to what a zone, a metric or a log line costs breaks it. It is also the
    // multiplier the suite's other budgets use (1.9x the slowest median measured). The median alone is
    // judged: the 99th percentile of the difference swung from -1.2 to +7.4 ms over those same quiet passes,
    // so an allowance on it would fail runs that are only the machine.
    private static readonly AddedCostLimit AFifthOfTheNoDiagnosticsMedian =
        new(CoreLoadWorldsWithNoDiagnostics, PercentOfItsMedian: 20);

    // The budget of a scenario that has none: the owner set no tick budget for the diagnostics variants, and
    // what he set from their numbers instead is the allowance above (goal.md, *Performance*, the diagnostics
    // row, 2026-12-06; questions.md, Q1). A time nothing can be over, so the three variants report their
    // numbers and no time of theirs is judged - and no hitch is counted, which is a tick over the maximum
    // and would otherwise be every tick of a scenario with no maximum (ScenarioMeasurement).
    private static readonly TickBudget NoTickBudget = new(
        Median: TimeSpan.MaxValue,
        Percentile99: TimeSpan.MaxValue,
        Maximum: TimeSpan.MaxValue);

    // serialize-load's definition: a thousand command-sized records written and read back a tick
    // (work/m2-binary-format/goal.md, *Performance*). Its tick is microseconds, as entity-ids' is, so it has
    // that scenario's tick counts and for its reasons.
    private const int SerializeLoadWarmUpTicks = 100;
    private const int SerializeLoadMeasuredTicks = 10_001;

    // The goal's provisional budget was a median of 100 us (work/m2-binary-format/goal.md, *Performance*).
    // Five Release runs on the owner's PC measured a median of 14.5 us, 99th percentiles to 16.7 us and
    // worst ticks to 67.5 us; five more with every core the run may use kept busy measured medians to
    // 30.7 us and 99th percentiles to 55.6 us (progress.md, T8). 1.9x the quiet median, the multiplier the
    // scenarios above were tightened by, is a budget the busy machine breaks, and the owner games on this
    // PC, so the median is half the provisional instead: 1.6x the slowest median of any run. The 99th
    // percentile is what the goal allowed the median: no tick in a hundred may cost more than that. The
    // maximum, which the provisional did not name, is entity-ids' and for its reason: at this size the worst
    // tick is the operating system taking the core away and not the work, so the two microsecond scenarios
    // count a hitch at the same line. 2.5x the worst tick of the quiet runs would be 170 us, and a run beside
    // other work on the PC, otherwise inside the budget, had a worst tick of 166.8 us. A provisional budget
    // may be tightened and never loosened.
    private static readonly TickBudget SerializeLoadBudget = new(
        Median: TimeSpan.FromMicroseconds(50),
        Percentile99: TimeSpan.FromMicroseconds(100),
        Maximum: TimeSpan.FromMicroseconds(300));

    // sprites-load's definition: 100,000 sprites of 32 pixels over 8 textures of 256 by 256, every one moving
    // every frame, into a 2,560 by 1,440 offscreen target (work/m4-render-core/goal.md, *Performance*; the
    // scene's shape and the pixels it covers in progress.md, T1). An odd count of measured frames puts the
    // median on the middle frame, and 1,001 is the fewest odd count at or above the thousand frames the goal
    // asks for. Sixty warm-up frames: the GPU may have two frames in flight and the renderer's buffers,
    // pipeline and samplers are made in the scenario's own setup, so what the warm-up buys is the GPU's own
    // clocks climbing to their working speed, which took tens of frames in every measurement of T1 and T7.
    private const int SpritesLoadWarmUpFrames = 60;
    private const int SpritesLoadMeasuredFrames = 1_001;

    // The scene's budget: a median of 4 ms, a 99th percentile of 6.9 ms - design section 9's frame at 144 fps
    // - and a maximum of 13.9 ms, twice that frame. A frame is measured where the GPU reports it finished
    // (progress.md, T5), so these are the epic's frame time and not CPU time. The 6.9 and 13.9 ms figures are
    // design section 9's own and were never provisional; the median was goal.md's provisional 3 ms, which the
    // scene measured at 3.65 to 3.94 ms on the owner's PC after T8 took 0.9 ms of CPU out of the frame. Only
    // the owner may loosen a provisional budget, and he set it to 4 ms from those measurements
    // (work/m4-render-core/questions.md, Q2). No agent may loosen it further.
    private static readonly TickBudget SpritesLoadBudget = new(
        Median: TimeSpan.FromMilliseconds(4),
        Percentile99: TimeSpan.FromMilliseconds(6.9),
        Maximum: TimeSpan.FromMilliseconds(13.9));

    // art-load's definition: the sprites-load scene drawn while 100 textures of 1,024 by 1,024 load and are
    // carried to the GPU (work/m4-pack-art/goal.md, *Performance*; the shape in progress.md, T7). The loads
    // are asked for at setup, one decoding at a time; 400 MiB of pixels at the renderer's 2 MiB a frame take
    // about 200 frames to reach the GPU, so 1,301 measured frames run more than a thousand beyond the whole
    // load, as the goal asks. An odd count puts the median on the middle frame. The warm-up is sprites-load's
    // 60 frames, for the same reason, and the load runs through it and on into the measured frames.
    private const int ArtLoadWarmUpFrames = 60;
    private const int ArtLoadMeasuredFrames = 1_301;

    // The scene's budget: no frame over 13.9 ms, twice design section 9's frame at 144 fps, which is the only
    // figure goal.md's table gives it. No median or 99th percentile: a frame of this scene also copies a
    // texture's rows and finishes an upload, and goal.md asks for the hitch and the frame thread's waits, not
    // for a typical frame. The maximum is design's own figure and was never provisional.
    private static readonly TickBudget ArtLoadBudget = new(
        Median: TimeSpan.MaxValue,
        Percentile99: TimeSpan.MaxValue,
        Maximum: TimeSpan.FromMilliseconds(13.9));

    // table-load's definition: one table of 10,000 rows by 8 columns of text, whole numbers and fixed-point
    // values in a 2,560 by 1,440 area (work/m5-table-spike/goal.md, *Performance*; the shape in TableLoad).
    // The 10,000 measured frames the goal asks for, after two sorts' worth of warm-up, so the first measured
    // frame finds a table that has been laid out, sorted and drawn before. A sort lands in 69 measured
    // frames, which is enough of them to have a median of their own.
    private const int TableLoadWarmUpFrames = 2 * TableLoad.SortEveryFrames;
    private const int TableLoadMeasuredFrames = 10_000;

    // The table's budget. goal.md's provisional median is 1 ms; seven Release passes on the owner's PC, four
    // of them four at a time, measured medians of 6.6 to 6.7 us, 99th percentiles of 71.9 to 124.9 us and
    // slowest frames of 0.770 to 1.503 ms, every one of them a frame that sorted
    // (work/m5-table-spike/progress.md, T7). The median is tightened to 50 us, which is 7.5x the slowest
    // median measured: the median held to a tenth of a microsecond across every pass, but a frame of
    // microseconds shares its cores with the owner's game, and the baseline comparison is what catches a
    // regression finer than that. The 99th percentile is 2.4x the worst measured and the maximum 2x the
    // slowest frame, both of which vary by half a pass to a pass. The maximum stays well under design
    // section 9's 6.9 ms frame, so a sort that would eat a frame fails the pass instead of passing it. A
    // provisional budget may be tightened and never loosened (goal.md, *Performance*).
    private static readonly TickBudget TableLoadBudget = new(
        Median: TimeSpan.FromMicroseconds(50),
        Percentile99: TimeSpan.FromMicroseconds(300),
        Maximum: TimeSpan.FromMilliseconds(3));
}
