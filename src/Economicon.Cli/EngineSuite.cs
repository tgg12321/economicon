// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Microsoft.Extensions.Logging;

namespace Economicon.Cli;

/// <summary>
/// The benchmark scenarios the engine itself brings: the suite <c>engine</c>. A game's and a mod's scenarios
/// are declared the same way and handed to <c>econ bench</c> beside these. The suite keeps what the latest
/// pass of a scenario made, so what really ran can be read after the pass and nothing a pass made outlives it.
/// Public so the tests can run the suite, as <see cref="DiagLoad"/> is.
/// </summary>
public sealed class EngineSuite : IDisposable
{
    /// <summary>The suite's name: the pack part of every scenario name below.</summary>
    public const string Name = "engine";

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

    // Rings that wrap many times over in a pass, as the old benchmark program's do, so every tick costs what
    // a tick of a long run costs (benchmarks/Economicon.Benchmarks/DiagLoadBenchmark.cs).
    private const int RingCapacity = 4_096;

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
    // does not move with the compression level, the settings or the size of the picture. The owner allowed
    // 512 B a picture (his answer to Q1, work/m2-field-images/questions.md), which leaves room above the
    // measured figure without leaving room for a regression: anything that allocated per pixel, per row or
    // on the large object heap is thousands of times past it and still fails the scenario.
    private const int FieldImageBytesAllowedPerTick = 512;

    private const long World = 1;

    private Profiler? _diagLoadProfiler;
    private MetricSampler? _diagLoadMetrics;
    private FixedMathLoad? _fixedMath;
    private DMathLoad? _dmath;
    private RngDrawsLoad? _rngDraws;
    private EntityIdsLoad? _entityIds;
    private FieldImageLoad? _fieldImage;

    /// <summary>
    /// The ticks the latest pass of <c>diag-load</c> ran, warm-up and measured, counted by the thousand
    /// profiler zones each tick opens; none until it has run.
    /// </summary>
    public long DiagLoadTicksRun => (_diagLoadProfiler?.ZonesClosed ?? 0) / DiagLoad.ZonesPerTick;

    /// <summary>
    /// The sum of every product the latest pass of <c>fixed-math</c> accumulated; zero until it has run. A
    /// tick's million products are the pass's whole work, so the sum says which ticks really ran: nothing in
    /// the loop can be dropped while its sum is read here.
    /// </summary>
    public Fixed64 FixedMathAccumulated => _fixedMath?.Accumulated ?? Fixed64.Zero;

    /// <summary>
    /// The raw bits of every result the latest pass of <c>dmath</c> summed; zero until it has run. A tick's
    /// hundred thousand calls are the pass's whole work, so the sum says which ticks really ran: nothing in
    /// the loop can be dropped while its sum is read here.
    /// </summary>
    public long DMathAccumulated => _dmath?.Accumulated ?? 0;

    /// <summary>
    /// The sum of every draw the latest pass of <c>rng-draws</c> folded; zero until it has run. A tick's
    /// million draws are the pass's whole work, so the sum says which ticks really ran: nothing in the loop
    /// can be dropped while its sum is read here.
    /// </summary>
    public ulong RngDrawsAccumulated => _rngDraws?.Accumulated ?? 0;

    /// <summary>
    /// The sum of every ID the latest pass of <c>entity-ids</c> allocated; zero until it has run. A reuse
    /// counter climbs with every churn of its slot, so the sum says which ticks really ran: nothing in the
    /// loop can be dropped while its sum is read here.
    /// </summary>
    public ulong EntityIdsAccumulated => _entityIds?.Accumulated ?? 0;

    /// <summary>
    /// How many entity IDs the latest pass of <c>entity-ids</c> leaves alive; none until it has run. It is
    /// the size the scenario churns at after every tick of the pass, so a pass that ended elsewhere says a
    /// tick cost something another tick did not.
    /// </summary>
    public int EntityIdsLiveCount => _entityIds?.LiveCount ?? 0;

    /// <summary>
    /// The bytes every tick of the latest pass of <c>field-image</c> wrote, one picture a tick; zero until it
    /// has run. A tick's whole work ends in those bytes, so the count says which ticks really ran: a pass
    /// that skipped a tick or ran one twice reaches another number.
    /// </summary>
    public long FieldImageBytesWritten => _fieldImage?.BytesWritten ?? 0;

    /// <summary>The suite's scenarios, in the order one pass of the suite runs them (questions.md, A8).</summary>
    public BenchmarkScenario[] Scenarios() =>
    [
        new($"{Name}:diag-load", DiagLoadWarmUpTicks, DiagLoadMeasuredTicks, DiagLoadBudget, StartDiagLoad),
        new($"{Name}:fixed-math", FixedMathWarmUpTicks, FixedMathMeasuredTicks, FixedMathBudget, StartFixedMath)
        {
            // The sum of the pass's products, as the decimal text a Fixed64 prints in: the report then says
            // which ticks really ran, and carries a Fixed64 in the form econ's JSON uses everywhere
            // (work/m1-fixed-math/goal.md, *Done when*, "Visible").
            Produced = () => FixedMathAccumulated.ToString(),
        },
        new($"{Name}:dmath", DMathWarmUpTicks, DMathMeasuredTicks, DMathBudget, StartDMath),
        new($"{Name}:rng-draws", RngDrawsWarmUpTicks, RngDrawsMeasuredTicks, RngDrawsBudget, StartRngDraws)
        {
            // The sum of the pass's draws, as the 16 hex digits this goal writes a fold of random bits in:
            // the report then says which ticks really ran, and carries the one number a reader can compare
            // between two machines without running a test (goal.md, *Agents decide*, on whether a scenario
            // reports extra numbers).
            Produced = () => FormattableString.Invariant($"0x{RngDrawsAccumulated:X16}"),
        },
        new($"{Name}:entity-ids", EntityIdsWarmUpTicks, EntityIdsMeasuredTicks, EntityIdsBudget, StartEntityIds)
        {
            // The sum of the IDs the pass allocated, in the same 16 hex digits: the report then says which
            // ticks really ran (goal.md, *Agents decide*, on whether a scenario reports extra numbers).
            Produced = () => FormattableString.Invariant($"0x{EntityIdsAccumulated:X16}"),
        },
        new($"{Name}:field-image", FieldImageWarmUpTicks, FieldImageMeasuredTicks, FieldImageBudget,
            StartFieldImage)
        {
            BytesAllowedPerTick = FieldImageBytesAllowedPerTick,

            // The bytes the pass wrote, which is one picture a tick: the report then says which ticks really
            // ran, and a reader sees how large the picture this scenario makes is (goal.md, *Agents decide*,
            // on whether a scenario reports extra numbers).
            Produced = () => FormattableString.Invariant($"{FieldImageBytesWritten} bytes"),
        },
    ];

    public void Dispose()
    {
        _diagLoadMetrics?.Dispose();
        _fieldImage?.Dispose();
    }

    private Action<long> StartDiagLoad(TimeProvider time)
    {
        // The log's lines go to Stream.Null, as the old benchmark program's do: a tick pays for writing each
        // line and for handing a full buffer to the stream, and not for a disk (DiagLoadBenchmark).
        var profiler = new Profiler(time, RingCapacity);
        var metrics = new MetricSampler(RingCapacity);
        var load = new DiagLoad(profiler, metrics, new JsonLinesLog(Stream.Null, World, LogLevel.Information));

        // A pass of its own for every start. Nothing starts a suite twice today — the verb makes a new one
        // for each run — but the runtime holds a sampler's meters until it is disposed, so a second start
        // disposes the pass before it and the last pass goes on dispose.
        _diagLoadMetrics?.Dispose();
        _diagLoadProfiler = profiler;
        _diagLoadMetrics = metrics;
        return load.RunTick;
    }

    // A pass of its own for every start, as diag-load has: the sum read after a pass is that pass's alone.
    // The loop reads no clock, so the host's is not passed on.
    private Action<long> StartFixedMath(TimeProvider time)
    {
        var load = new FixedMathLoad();
        _fixedMath = load;

        return load.RunTick;
    }

    // A pass of its own for every start, as the two above have, and no clock read in the loop either.
    private Action<long> StartDMath(TimeProvider time)
    {
        var load = new DMathLoad();
        _dmath = load;

        return load.RunTick;
    }

    // A pass of its own for every start, as the three above have. The start is where the pass's million
    // entity IDs are made, so a tick draws and does nothing else.
    private Action<long> StartRngDraws(TimeProvider time)
    {
        var load = new RngDrawsLoad();
        _rngDraws = load;

        return load.RunTick;
    }

    // A pass of its own for every start, as the four above have: the world a pass churns is filled in its
    // own start, so the first tick of a pass costs what the last one did. The tick takes no tick number -
    // the allocator's state is what moves a tick on - so the start wraps it once here rather than a tick
    // paying for anything.
    private Action<long> StartEntityIds(TimeProvider time)
    {
        var load = new EntityIdsLoad();
        _entityIds = load;

        return _ => load.RunTick();
    }

    // A pass of its own for every start, as the five above have: the grid, the buffers and the file are made
    // here, so a tick draws and writes and nothing else. The pass before it is disposed, because each holds
    // a file open; the last pass goes on dispose. The tick takes no tick number - every tick draws the same
    // grid, which is the scenario's work - so the start wraps it once here rather than a tick paying for
    // anything.
    private Action<long> StartFieldImage(TimeProvider time)
    {
        var load = new FieldImageLoad();
        _fieldImage?.Dispose();
        _fieldImage = load;

        return _ => load.RunTick();
    }
}
