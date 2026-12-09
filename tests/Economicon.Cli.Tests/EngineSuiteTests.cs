// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Economicon.Core;
using NUnit.Framework;

namespace Economicon.Cli.Tests;

/// <summary>
/// The engine's own benchmark suite: what `econ bench engine` holds and what one pass of it really runs.
/// </summary>
// Apart from the fixtures that run in parallel: the byte count of a measured tick is exact only where no
// other thread runs beside it (work/m1-measurement/progress.md, T2).
[NonParallelizable]
public class EngineSuiteTests
{
    private const string DiagLoad = "engine:diag-load";
    private const string FixedMath = "engine:fixed-math";
    private const string DMath = "engine:dmath";
    private const string RngDraws = "engine:rng-draws";
    private const string EntityIds = "engine:entity-ids";
    private const string JobsLoadOnOneThread = "engine:jobs-load-1-thread";
    private const string JobsLoadOnEightThreads = "engine:jobs-load-8-threads";

    // Design section 9: 2 a usage error.
    private const int UsageError = 2;

    // diag-load's M0 definition and the owner's budget for it (work/m0-diagnostics/goal.md; goal.md,
    // *Performance*).
    private const int WarmUpTicks = 100;
    private const int MeasuredTicks = 10_000;

    // fixed-math's definition and the budget T6 measured (work/m1-fixed-math/goal.md, *Performance*;
    // progress.md, T6).
    private const int FixedMathWarmUpTicks = 5;
    private const int FixedMathMeasuredTicks = 101;

    // dmath's definition and the budget T15 settled (goal.md, *Performance*; progress.md, T15).
    private const int DMathWarmUpTicks = 5;
    private const int DMathMeasuredTicks = 101;

    // rng-draws' definition. The tick counts are fixed-math's and for its reasons: an odd count of measured
    // ticks puts the median on the middle tick, 101 is the first odd count whose 99th percentile is not the
    // slowest tick, and five warm-up ticks fill caches where there is no compilation tier to climb out of.
    private const int RngDrawsWarmUpTicks = 5;
    private const int RngDrawsMeasuredTicks = 101;

    // entity-ids' definition. Its tick is microseconds rather than milliseconds, so the tick counts are
    // diag-load's order of magnitude and not fixed-math's: thousands of samples steady a median the clock
    // can barely resolve one tick of. An odd measured count puts the median on the middle tick.
    private const int EntityIdsWarmUpTicks = 100;
    private const int EntityIdsMeasuredTicks = 10_001;

    // Recorded from a run of the passes below; see the comments there.
    private const long SumOfAPassOfFixedMath = 824_874_976_176_532;

    // That sum as a person reads it, the decimal text Fixed64.ToString() gives: what the report carries for
    // the scenario (goal.md, *Done when*, "Visible").
    private const string SumOfAPassOfFixedMathAsText = "192056.1716371523";
    private const long SumOfAPassOfDMath = 4_733_891_927_061_620_362;
    private const ulong SumOfAPassOfRngDraws = 15_125_691_344_883_854_961;

    // That sum as the report carries it: the 16 hex digits this goal writes a fold of random bits in.
    private const string SumOfAPassOfRngDrawsAsText = "0xD1E940238A00AE71";

    // The sum of the IDs a pass of entity-ids allocates, computed by the reference written from T10's layout
    // and reuse order rather than read off the loop (tmp/t15/reference.py; progress.md, T15).
    private const ulong SumOfAPassOfEntityIds = 4_468_935_451_369_270_500;
    private const string SumOfAPassOfEntityIdsAsText = "0x3E04D91D9703ECE4";

    // jobs-load's definition: one ordered reduction over a million elements a tick, in chunks of 1,024, on
    // 1 thread and on 8 (work/m1-jobs/goal.md, *Performance*; questions.md, A9). The tick counts are the
    // same for both, since the two medians are read against each other.
    private const int JobsLoadWarmUpTicks = 10;
    private const int JobsLoadMeasuredTicks = 101;
    private const int JobsLoadChunkSize = 1_024;
    private const int JobsLoadChunkCount = 977;

    // What a pass of jobs-load folds, whichever thread count it ran on: computed by a fold one thread makes
    // by hand with no scheduler, over the pass's 111 ticks, rather than read off the load (tmp/t4/fold,
    // work/m1-jobs/progress.md, T4).
    private const string SumOfAPassOfJobsLoadAsText = "0x030B47FBA13AE3FB";

    [Test]
    public void Scenarios_TheEnginesSuite_HoldDiagLoadAtItsM0SizeAndBudget()
    {
        using var engine = new EngineSuite();

        var scenarios = engine.Scenarios();

        Assert.That(
            scenarios.Select(scenario => scenario.Name),
            Is.EqualTo(new[]
            {
                DiagLoad, FixedMath, DMath, RngDraws, EntityIds, JobsLoadOnOneThread, JobsLoadOnEightThreads,
            }));
        Assert.That(scenarios[0].WarmUpTicks, Is.EqualTo(WarmUpTicks));
        Assert.That(scenarios[0].MeasuredTicks, Is.EqualTo(MeasuredTicks));

        // The budget travels with the scenario, so the verb holds none of its own: goal.md, *Moddability*
        // ("Budgets are handed in by whoever adds the scenario, not fixed inside the verb").
        Assert.That(scenarios[0].Budget, Is.EqualTo(new TickBudget(
            Median: TimeSpan.FromMicroseconds(200),
            Percentile99: TimeSpan.FromMicroseconds(400),
            Maximum: TimeSpan.FromMilliseconds(2))));
    }

    [Test]
    public void Scenarios_TheEnginesSuite_HoldFixedMathAtAMillionProductsATickAndItsMeasuredBudget()
    {
        using var engine = new EngineSuite();

        var scenarios = engine.Scenarios();

        Assert.That(scenarios[1].Name, Is.EqualTo(FixedMath));
        Assert.That(scenarios[1].WarmUpTicks, Is.EqualTo(FixedMathWarmUpTicks));
        Assert.That(scenarios[1].MeasuredTicks, Is.EqualTo(FixedMathMeasuredTicks));
        Assert.That(FixedMathLoad.ProductsPerTick, Is.EqualTo(1_000_000));

        // Tightened from the goal's provisional median of 6.9 ms to what the owner's PC measured; the slowest
        // tick keeps the whole frame. A budget may be tightened and never loosened (goal.md, *Performance*).
        Assert.That(scenarios[1].Budget, Is.EqualTo(new TickBudget(
            Median: TimeSpan.FromMilliseconds(2.5),
            Percentile99: TimeSpan.FromMilliseconds(3.5),
            Maximum: TimeSpan.FromMilliseconds(6.9))));
    }

    [Test]
    public void Scenarios_TheEnginesSuite_HoldDMathAtTwentyFiveThousandCallsOfEachAndTheFramesBudget()
    {
        using var engine = new EngineSuite();

        var scenarios = engine.Scenarios();

        Assert.That(scenarios[2].Name, Is.EqualTo(DMath));
        Assert.That(scenarios[2].WarmUpTicks, Is.EqualTo(DMathWarmUpTicks));
        Assert.That(scenarios[2].MeasuredTicks, Is.EqualTo(DMathMeasuredTicks));
        Assert.That(DMathLoad.CallsPerFunctionPerTick, Is.EqualTo(25_000));

        // The median stays at the goal's provisional frame, which the owner's PC came in 1.56x under: too
        // little room to tighten it on the machine he games on. The slowest tick may cost two frames, the
        // most any frame may during play. A budget may be tightened and never loosened (goal.md,
        // *Performance*; progress.md, T15).
        Assert.That(scenarios[2].Budget, Is.EqualTo(new TickBudget(
            Median: TimeSpan.FromMilliseconds(6.9),
            Percentile99: TimeSpan.FromMilliseconds(6.9),
            Maximum: TimeSpan.FromMilliseconds(13.8))));
    }

    [Test]
    public void Scenarios_TheEnginesSuite_HoldRngDrawsAtAMillionDrawsATickAndItsMeasuredBudget()
    {
        using var engine = new EngineSuite();

        var scenarios = engine.Scenarios();

        Assert.That(scenarios[3].Name, Is.EqualTo(RngDraws));
        Assert.That(scenarios[3].WarmUpTicks, Is.EqualTo(RngDrawsWarmUpTicks));
        Assert.That(scenarios[3].MeasuredTicks, Is.EqualTo(RngDrawsMeasuredTicks));
        Assert.That(RngDrawsLoad.EntitiesPerTick, Is.EqualTo(1_000_000));

        // Tightened from the goal's provisional median of 6.9 ms to 1.9x the slowest median of five Release
        // runs on the owner's PC, and the 99th percentile to 2.5x the worst, as fixed-math's budget is; the
        // slowest tick keeps the whole frame. A budget may be tightened and never loosened (goal.md,
        // *Performance*; progress.md, T14).
        Assert.That(scenarios[3].Budget, Is.EqualTo(new TickBudget(
            Median: TimeSpan.FromMilliseconds(4.6),
            Percentile99: TimeSpan.FromMilliseconds(6.3),
            Maximum: TimeSpan.FromMilliseconds(6.9))));
    }

    [Test]
    public void Bench_ASuiteNothingBelongsTo_NamesTheEnginesSuiteAsTheOneTheVerbRuns()
    {
        using var output = new StringWriter();
        using var error = new StringWriter();

        // The overload the program itself calls: no scenario is handed in, so the suites it knows are the
        // engine's own. It measures nothing, so the clock standing still says nothing about the test.
        var exitCode = Program.Run(["bench", "nosuchsuite"], output, error, new StandingClock());

        Assert.That(exitCode, Is.EqualTo(UsageError));
        Assert.That(
            error.ToString(), Does.StartWith($"Unknown suite 'nosuchsuite'. Suites: {EngineSuite.Name}"));
        Assert.That(output.ToString(), Is.Empty);
    }

    // 10,100 ticks of the load are a second and more of a Debug build, well past the fast tier (plan, T14).
    [Test]
    [Category("Slow")]
    public void Bench_TheEnginesSuite_RunsEveryTickOfDiagLoad_AndReportsItWithNoByteAllocated()
    {
        using var folder = BaselinesFolder.Create();
        var path = folder.FilePath("baselines.jsonl");

        // A standing clock: every tick reads as no time at all, so nothing here is judged on the speed of the
        // machine the tests run on, and the scenario is held to its baseline of the same nothing.
        var baselines = BaselineFile.ReadFrom(path);
        baselines.Record(TestBench.Machine, DiagLoad, new ScenarioBaseline(0, 0, 0));
        baselines.Record(TestBench.Machine, FixedMath, new ScenarioBaseline(0, 0, 0));
        baselines.Record(TestBench.Machine, DMath, new ScenarioBaseline(0, 0, 0));
        baselines.Record(TestBench.Machine, RngDraws, new ScenarioBaseline(0, 0, 0));
        baselines.Record(TestBench.Machine, EntityIds, new ScenarioBaseline(0, 0, 0));
        baselines.Record(TestBench.Machine, JobsLoadOnOneThread, new ScenarioBaseline(0, 0, 0));
        baselines.Record(TestBench.Machine, JobsLoadOnEightThreads, new ScenarioBaseline(0, 0, 0));
        using var engine = new EngineSuite();
        using var output = new StringWriter();
        using var error = new StringWriter();

        var exitCode = Program.Run(
            ["bench", "engine", "--baselines", path],
            output,
            error,
            new StandingClock(),
            TestBench.Host,
            engine.Scenarios());

        Assert.That(error.ToString(), Is.Empty);
        Assert.That(
            output.ToString(),
            Does.Contain($"ok      {DiagLoad}: median 0 ns, 99th percentile 0 ns, maximum 0 ns, hitches 0, bytes 0"));

        // The thousand zones of every tick, warm-up and measured: the pass ran the load and nothing else.
        Assert.That(engine.DiagLoadTicksRun, Is.EqualTo(WarmUpTicks + MeasuredTicks));

        // And the hundred lines of every tick: the load runs with its zones captured and below its log's
        // limit, so it does the work it did when its baseline was stored (work/m1-jobs/goal.md).
        Assert.That(engine.DiagLoadLinesWritten, Is.EqualTo((WarmUpTicks + MeasuredTicks) * 100));
        Assert.That(engine.DiagLoadLinesDropped, Is.Zero);
        Assert.That(exitCode, Is.Zero);
    }

    // The verb handed this scenario alone, so the sum checked below is of its own 106 ticks and says nothing
    // about whichever scenarios ran beside it; the whole suite's pass is the test above.
    [Test]
    [Category("Slow")]
    public void Bench_TheEnginesSuite_RunsEveryTickOfFixedMath_AndReportsItWithNoByteAllocated()
    {
        using var folder = BaselinesFolder.Create();
        var path = folder.FilePath("baselines.jsonl");

        BaselineFile.ReadFrom(path).Record(TestBench.Machine, FixedMath, new ScenarioBaseline(0, 0, 0));
        using var engine = new EngineSuite();
        using var output = new StringWriter();
        using var error = new StringWriter();

        var exitCode = Program.Run(
            ["bench", "engine", "--baselines", path],
            output,
            error,
            new StandingClock(),
            TestBench.Host,
            [engine.Scenarios()[1]]);

        Assert.That(error.ToString(), Is.Empty);
        Assert.That(
            output.ToString(),
            Does.Contain($"ok      {FixedMath}: median 0 ns, 99th percentile 0 ns, maximum 0 ns, hitches 0, bytes 0"));

        // The sum of the 106 ticks the pass runs, recorded from a run and the same on every machine (Fixed64
        // is integer arithmetic throughout). A pass that skipped a tick, ran one twice or had part of a tick's
        // loop elided reaches another number.
        Assert.That(engine.FixedMathAccumulated.Raw, Is.EqualTo(SumOfAPassOfFixedMath));

        // And the report says so, in the decimal text the engine prints a Fixed64 in: a reader of the report
        // sees which pass ran without reading the suite.
        Assert.That(output.ToString(), Does.Contain($"produced {SumOfAPassOfFixedMathAsText}"));
        Assert.That(exitCode, Is.Zero);
    }

    // The scenario's own line, without running a pass: the suite reports the sum as text, and before any
    // tick that sum is zero. The pass above is what proves the number itself.
    [Test]
    public void Scenarios_FixedMathBeforeAPass_ProducesTheSumSoFarAsDecimalText()
    {
        using var engine = new EngineSuite();

        var produced = engine.Scenarios()[1].Produced?.Invoke();

        Assert.That(produced, Is.EqualTo("0.0000000000"));
    }

    // Nothing but fixed-math says what its pass produced: diag-load counts its ticks through its profiler and
    // dmath's sum is raw bits rather than a value anyone reads (progress.md, T16).
    [Test]
    public void Scenarios_TheOtherTwo_ProduceNothing()
    {
        using var engine = new EngineSuite();

        var scenarios = engine.Scenarios();

        Assert.That(scenarios[0].Produced?.Invoke(), Is.Null);
        Assert.That(scenarios[2].Produced?.Invoke(), Is.Null);
    }

    // The verb handed this scenario alone, as the tests above are: the sum checked below is of its own 106
    // ticks.
    [Test]
    [Category("Slow")]
    public void Bench_TheEnginesSuite_RunsEveryTickOfRngDraws_AndReportsItWithNoByteAllocated()
    {
        using var folder = BaselinesFolder.Create();
        var path = folder.FilePath("baselines.jsonl");

        BaselineFile.ReadFrom(path).Record(TestBench.Machine, RngDraws, new ScenarioBaseline(0, 0, 0));
        using var engine = new EngineSuite();
        using var output = new StringWriter();
        using var error = new StringWriter();

        var exitCode = Program.Run(
            ["bench", "engine", "--baselines", path],
            output,
            error,
            new StandingClock(),
            TestBench.Host,
            [engine.Scenarios()[3]]);

        Assert.That(error.ToString(), Is.Empty);
        Assert.That(
            output.ToString(),
            Does.Contain($"ok      {RngDraws}: median 0 ns, 99th percentile 0 ns, maximum 0 ns, hitches 0, bytes 0"));

        // The sum of the 106 ticks the pass runs, recorded from a run and the same on every machine: a draw
        // is 64-bit integer arithmetic throughout, and the two tick sums the load's own tests pin come from a
        // reference written from the sources. A pass that skipped a tick, ran one twice or had part of a
        // tick's loop elided reaches another number.
        Assert.That(engine.RngDrawsAccumulated, Is.EqualTo(SumOfAPassOfRngDraws));

        // And the report says so: a reader of the report sees which pass ran without reading the suite.
        Assert.That(output.ToString(), Does.Contain($"produced {SumOfAPassOfRngDrawsAsText}"));
        Assert.That(exitCode, Is.Zero);
    }

    // The verb handed this scenario alone, as the test above is: the sum checked below is of its own 106
    // ticks.
    [Test]
    [Category("Slow")]
    public void Bench_TheEnginesSuite_RunsEveryTickOfDMath_AndReportsItWithNoByteAllocated()
    {
        using var folder = BaselinesFolder.Create();
        var path = folder.FilePath("baselines.jsonl");

        BaselineFile.ReadFrom(path).Record(TestBench.Machine, DMath, new ScenarioBaseline(0, 0, 0));
        using var engine = new EngineSuite();
        using var output = new StringWriter();
        using var error = new StringWriter();

        var exitCode = Program.Run(
            ["bench", "engine", "--baselines", path],
            output,
            error,
            new StandingClock(),
            TestBench.Host,
            [engine.Scenarios()[2]]);

        Assert.That(error.ToString(), Is.Empty);
        Assert.That(
            output.ToString(),
            Does.Contain($"ok      {DMath}: median 0 ns, 99th percentile 0 ns, maximum 0 ns, hitches 0, bytes 0"));

        // The sum of the 106 ticks the pass runs, recorded from a run and the same on every machine: Sqrt,
        // Exp, Log and Pow are integer arithmetic throughout. A pass that skipped a tick, ran one twice or
        // had part of a tick's loop elided reaches another number.
        Assert.That(engine.DMathAccumulated, Is.EqualTo(SumOfAPassOfDMath));
        Assert.That(exitCode, Is.Zero);
    }

    [Test]
    public void Scenarios_TheEnginesSuite_HoldEntityIdsAtAThousandOfEachATickAndItsMeasuredBudget()
    {
        using var engine = new EngineSuite();

        var scenarios = engine.Scenarios();

        Assert.That(scenarios[4].Name, Is.EqualTo(EntityIds));
        Assert.That(scenarios[4].WarmUpTicks, Is.EqualTo(EntityIdsWarmUpTicks));
        Assert.That(scenarios[4].MeasuredTicks, Is.EqualTo(EntityIdsMeasuredTicks));
        Assert.That(EntityIdsLoad.LiveIds, Is.EqualTo(100_000));
        Assert.That(EntityIdsLoad.ChurnPerTick, Is.EqualTo(1_000));

        // Tightened from the goal's provisional median of 100 us to 1.9x the slowest median of five Release
        // runs on the owner's PC, and the 99th percentile to 2.5x the worst, as rng-draws' budget is. The
        // maximum, which the provisional did not name, is 2.5x the worst tick measured: at 7.5 us a tick the
        // worst tick is the operating system and not the work, and the maximum is also what counts a hitch.
        // A budget may be tightened and never loosened (goal.md, *Performance*; progress.md, T15).
        Assert.That(scenarios[4].Budget, Is.EqualTo(new TickBudget(
            Median: TimeSpan.FromMicroseconds(14),
            Percentile99: TimeSpan.FromMicroseconds(32),
            Maximum: TimeSpan.FromMicroseconds(300))));
    }

    [Test]
    public void Scenarios_TheEnginesSuite_HoldJobsLoadOnOneThreadAndOnEightLimitedToHalfTheOneThreadMedian()
    {
        using var engine = new EngineSuite();

        var scenarios = engine.Scenarios();
        var onOneThread = scenarios[5];
        var onEightThreads = scenarios[6];

        Assert.Multiple(() =>
        {
            Assert.That(onOneThread.Name, Is.EqualTo(JobsLoadOnOneThread));
            Assert.That(onEightThreads.Name, Is.EqualTo(JobsLoadOnEightThreads));
            Assert.That(JobsLoad.ElementsPerTick, Is.EqualTo(1_000_000));
            Assert.That(
                (onOneThread.WarmUpTicks, onOneThread.MeasuredTicks),
                Is.EqualTo((JobsLoadWarmUpTicks, JobsLoadMeasuredTicks)));
            Assert.That(
                (onEightThreads.WarmUpTicks, onEightThreads.MeasuredTicks),
                Is.EqualTo((JobsLoadWarmUpTicks, JobsLoadMeasuredTicks)));
            Assert.That(
                onOneThread.ParallelWork, Is.EqualTo(new ParallelWork(1, JobsLoadChunkSize, JobsLoadChunkCount)));
            Assert.That(
                onEightThreads.ParallelWork, Is.EqualTo(new ParallelWork(8, JobsLoadChunkSize, JobsLoadChunkCount)));

            // The goal's budget: the median with 8 threads is at most half the median with 1 thread
            // (work/m1-jobs/goal.md, *Performance*). The one-thread run is what it is read against and has
            // no such limit of its own.
            Assert.That(onEightThreads.MedianLimit, Is.EqualTo(new MedianLimit(JobsLoadOnOneThread, Percent: 50)));
            Assert.That(onOneThread.MedianLimit, Is.Null);

            // Both count the bytes of the scheduler's other threads, so the report's bytes cover every
            // thread that ran the work; before a pass there are none.
            Assert.That(onOneThread.AllocatedOnOtherThreads?.Invoke(), Is.Zero);
            Assert.That(onEightThreads.AllocatedOnOtherThreads?.Invoke(), Is.Zero);
        });
    }

    // The verb handed the two jobs-load scenarios alone, in the suite's order: the report's fields for a
    // parallel scenario are read from the JSON (goal.md, *Done when*, "Visible"), and the two passes, on 1
    // thread and on 8, fold the same sum.
    [Test]
    [Category("Slow")]
    public void BenchJson_TheEnginesSuite_RunsJobsLoadOnOneThreadAndOnEight_AndBothFoldTheSameSum()
    {
        using var folder = BaselinesFolder.Create();
        var path = folder.FilePath("baselines.jsonl");

        var baselines = BaselineFile.ReadFrom(path);
        baselines.Record(TestBench.Machine, JobsLoadOnOneThread, new ScenarioBaseline(0, 0, 0));
        baselines.Record(TestBench.Machine, JobsLoadOnEightThreads, new ScenarioBaseline(0, 0, 0));
        using var engine = new EngineSuite();
        using var output = new StringWriter();
        using var error = new StringWriter();

        var exitCode = Program.Run(
            ["bench", "engine", "--json", "--baselines", path],
            output,
            error,
            new StandingClock(),
            TestBench.Host,
            engine.Scenarios().AsSpan(5));

        Assert.That(error.ToString(), Is.Empty);
        using var report = JsonDocument.Parse(output.ToString());
        var onOneThread = report.RootElement.GetProperty("scenarios")[0];
        var onEightThreads = report.RootElement.GetProperty("scenarios")[1];
        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.Zero);
            Assert.That(onOneThread.GetProperty("scenario").GetString(), Is.EqualTo(JobsLoadOnOneThread));
            Assert.That(onEightThreads.GetProperty("scenario").GetString(), Is.EqualTo(JobsLoadOnEightThreads));
            Assert.That(onOneThread.GetProperty("parallelWork").GetProperty("threadCount").GetInt32(), Is.EqualTo(1));

            var work = onEightThreads.GetProperty("parallelWork");
            Assert.That(work.GetProperty("threadCount").GetInt32(), Is.EqualTo(8));
            Assert.That(work.GetProperty("chunkSize").GetInt32(), Is.EqualTo(JobsLoadChunkSize));
            Assert.That(work.GetProperty("chunkCount").GetInt32(), Is.EqualTo(JobsLoadChunkCount));

            // The clock stands still, so every time is 0 ns and the ratio of two of them is no number: the
            // limit and what it is read against are there all the same.
            Assert.That(onEightThreads.GetProperty("medianNanoseconds").GetInt64(), Is.Zero);
            Assert.That(onEightThreads.GetProperty("percentile99Nanoseconds").GetInt64(), Is.Zero);
            Assert.That(onEightThreads.GetProperty("maximumNanoseconds").GetInt64(), Is.Zero);
            var limit = onEightThreads.GetProperty("medianLimit");
            Assert.That(limit.GetProperty("ofScenario").GetString(), Is.EqualTo(JobsLoadOnOneThread));
            Assert.That(limit.GetProperty("limit").GetDouble(), Is.EqualTo(0.5));
            Assert.That(limit.GetProperty("ratio").ValueKind, Is.EqualTo(JsonValueKind.Null));

            // No byte on the calling thread or on any of the seven workers, over the 101 measured ticks.
            Assert.That(onOneThread.GetProperty("allocatedBytes").GetInt64(), Is.Zero);
            Assert.That(onEightThreads.GetProperty("allocatedBytes").GetInt64(), Is.Zero);

            // The sum of the 111 ticks each pass runs, the same on 1 thread and on 8 and on every machine:
            // a pass that skipped a tick, or folded one chunk out of its place, reaches another number.
            Assert.That(onOneThread.GetProperty("produced").GetString(), Is.EqualTo(SumOfAPassOfJobsLoadAsText));
            Assert.That(onEightThreads.GetProperty("produced").GetString(), Is.EqualTo(SumOfAPassOfJobsLoadAsText));
        });
    }

    // The verb handed this scenario alone, as the tests above are: the sum checked below is of its own
    // 10,101 ticks.
    [Test]
    [Category("Slow")]
    public void Bench_TheEnginesSuite_RunsEveryTickOfEntityIds_AndReportsItWithNoByteAllocated()
    {
        using var folder = BaselinesFolder.Create();
        var path = folder.FilePath("baselines.jsonl");

        BaselineFile.ReadFrom(path).Record(TestBench.Machine, EntityIds, new ScenarioBaseline(0, 0, 0));
        using var engine = new EngineSuite();
        using var output = new StringWriter();
        using var error = new StringWriter();

        var exitCode = Program.Run(
            ["bench", "engine", "--baselines", path],
            output,
            error,
            new StandingClock(),
            TestBench.Host,
            [engine.Scenarios()[4]]);

        Assert.That(error.ToString(), Is.Empty);
        Assert.That(
            output.ToString(),
            Does.Contain($"ok      {EntityIds}: median 0 ns, 99th percentile 0 ns, maximum 0 ns, hitches 0, bytes 0"));

        // The sum of the IDs the pass's 10,101 ticks allocated, and the same on every machine: an ID is two
        // integers and the fold is 64-bit addition. A reuse counter climbs with every churn of its slot, so a
        // pass that skipped a tick, ran one twice or had part of a tick's loop elided reaches another number.
        Assert.That(engine.EntityIdsAccumulated, Is.EqualTo(SumOfAPassOfEntityIds));

        // And the world is back to the size it churns at, so every tick of the pass cost what the next did.
        Assert.That(engine.EntityIdsLiveCount, Is.EqualTo(EntityIdsLoad.LiveIds));

        // And the report says so: a reader of the report sees which pass ran without reading the suite.
        Assert.That(output.ToString(), Does.Contain($"produced {SumOfAPassOfEntityIdsAsText}"));
        Assert.That(exitCode, Is.Zero);
    }
}
