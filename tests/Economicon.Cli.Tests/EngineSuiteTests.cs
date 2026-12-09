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
    private const string ScheduleLoad = "engine:schedule-load";
    private const string SerializeLoad = "engine:serialize-load";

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

    // schedule-load's definition (goal.md, *Performance*). Its tick is tens of microseconds, so the tick
    // counts are diag-load's and entity-ids' order of magnitude; an odd measured count puts the median on the
    // middle tick.
    private const int ScheduleLoadWarmUpTicks = 100;
    private const int ScheduleLoadMeasuredTicks = 10_001;

    // serialize-load's definition. Its tick is microseconds, as entity-ids' is, so it has that scenario's
    // tick counts and for its reasons.
    private const int SerializeLoadWarmUpTicks = 100;
    private const int SerializeLoadMeasuredTicks = 10_001;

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

    [Test]
    public void Scenarios_TheEnginesSuite_HoldDiagLoadAtItsM0SizeAndBudget()
    {
        using var engine = new EngineSuite();

        var scenarios = engine.Scenarios();

        Assert.That(
            scenarios.Select(scenario => scenario.Name),
            Is.EqualTo(new[]
            {
                DiagLoad, FixedMath, DMath, RngDraws, EntityIds, ScheduleLoad, SerializeLoad,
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
    public void Scenarios_TheEnginesSuite_HoldScheduleLoadAtTwoHundredSystemsAndTheEpicsBudget()
    {
        using var engine = new EngineSuite();

        var scenarios = engine.Scenarios();

        Assert.That(scenarios[5].Name, Is.EqualTo(ScheduleLoad));
        Assert.That(scenarios[5].WarmUpTicks, Is.EqualTo(ScheduleLoadWarmUpTicks));
        Assert.That(scenarios[5].MeasuredTicks, Is.EqualTo(ScheduleLoadMeasuredTicks));
        Assert.That(ScheduleLoadModule.Systems, Is.EqualTo(200));

        // Tightened from the epic's provisional median of 50 us to 1.9x the slowest median of six Release
        // runs on the owner's PC, and the 99th percentile to 2.5x the worst, as the other scenarios' budgets
        // are. The slowest tick stays at the epic's 1 ms: at 11.5 us a tick the worst of ten thousand is the
        // operating system and not the work, and the maximum is also what counts a hitch. A budget may be
        // tightened and never loosened (goal.md, *Performance*; progress.md, T8).
        Assert.That(scenarios[5].Budget, Is.EqualTo(new TickBudget(
            Median: TimeSpan.FromMicroseconds(22),
            Percentile99: TimeSpan.FromMicroseconds(35),
            Maximum: TimeSpan.FromMilliseconds(1))));
    }

    // The verb handed this scenario alone, as the tests above are: the ticks counted below are its own
    // 10,101. Slow: 10,101 ticks of two hundred systems are well past the fast tier in a Debug build.
    [Test]
    [Category("Slow")]
    public void Bench_TheEnginesSuite_RunsEveryTickOfScheduleLoad_AndReportsEverySystemWithNoByteAllocated()
    {
        using var folder = BaselinesFolder.Create();
        var path = folder.FilePath("baselines.jsonl");

        BaselineFile.ReadFrom(path).Record(TestBench.Machine, ScheduleLoad, new ScenarioBaseline(0, 0, 0));
        using var engine = new EngineSuite();
        using var output = new StringWriter();
        using var error = new StringWriter();

        var exitCode = Program.Run(
            ["bench", "engine", "--baselines", path],
            output,
            error,
            new StandingClock(),
            TestBench.Host,
            [engine.Scenarios()[5]]);

        Assert.That(error.ToString(), Is.Empty);
        Assert.That(
            output.ToString(),
            Does.Contain(
                $"ok      {ScheduleLoad}: median 0 ns, 99th percentile 0 ns, maximum 0 ns, hitches 0, bytes 0"));

        // The world's zone around each of its systems, on every tick of the pass: the ticks really ran.
        Assert.That(engine.ScheduleLoadTicksRun, Is.EqualTo(ScheduleLoadWarmUpTicks + ScheduleLoadMeasuredTicks));

        // And the text report names its systems in one bounded line, however many of them there are: two
        // hundred systems, three of them named, and the line ends there. On this clock every system took no
        // time at all, so the three it names are the three lowest IDs.
        Assert.That(
            output.ToString(),
            Does.Contain(
                "        systems 200, slowest by median: engine:system000 (ApplyCommands) 0 ns, "
                + "engine:system001 (PreUpdate) 0 ns, engine:system002 (Update) 0 ns" + Environment.NewLine));
        Assert.That(exitCode, Is.Zero);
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
        baselines.Record(TestBench.Machine, ScheduleLoad, new ScenarioBaseline(0, 0, 0));
        baselines.Record(TestBench.Machine, SerializeLoad, new ScenarioBaseline(0, 0, 0));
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

    [Test]
    public void Scenarios_SerializeLoadBeforeAPass_HasEntityIdsTickCountsAndNoRecordReadBack()
    {
        using var engine = new EngineSuite();

        var scenario = engine.Scenarios()[6];

        Assert.That(scenario.Name, Is.EqualTo(SerializeLoad));
        Assert.That(scenario.WarmUpTicks, Is.EqualTo(SerializeLoadWarmUpTicks));
        Assert.That(scenario.MeasuredTicks, Is.EqualTo(SerializeLoadMeasuredTicks));
        Assert.That(scenario.Produced?.Invoke(), Is.EqualTo("0"));
    }

    [Test]
    public void Scenarios_TheEnginesSuite_HoldSerializeLoadAtAThousandRecordsATickAndItsMeasuredBudget()
    {
        using var engine = new EngineSuite();

        var scenario = engine.Scenarios()[6];

        Assert.That(Cli.SerializeLoad.RecordsPerTick, Is.EqualTo(1_000));

        // Tightened from the goal's provisional median of 100 us to half of it: ten Release runs on the
        // owner's PC measured medians of 14.5 us on a quiet machine and up to 30.7 us with every core the run
        // may use kept busy. The 99th percentile is held to what the goal allowed the median, and the
        // maximum, which the provisional did not name, is entity-ids': the worst tick of a scenario this
        // small is the operating system and not the work. A budget may be tightened and never loosened
        // (work/m2-binary-format/goal.md, *Performance*; progress.md, T8).
        Assert.That(scenario.Budget, Is.EqualTo(new TickBudget(
            Median: TimeSpan.FromMicroseconds(50),
            Percentile99: TimeSpan.FromMicroseconds(100),
            Maximum: TimeSpan.FromMicroseconds(300))));
    }

    // The verb handed this scenario alone, as the tests above are, and asked for JSON: the report an agent
    // reads carries the scenario with its numbers and the baseline it was held beside
    // (work/m2-binary-format/goal.md, *Visibility*).
    [Test]
    [Category("Slow")]
    public void BenchJson_TheEnginesSuite_RunsEveryTickOfSerializeLoad_AndReportsItsNumbersAndItsBaseline()
    {
        using var folder = BaselinesFolder.Create();
        var path = folder.FilePath("baselines.jsonl");

        // A baseline of three different numbers, none of them the nothing a standing clock measures: the
        // baseline in the report is then this one and not the measurement printed twice.
        BaselineFile.ReadFrom(path)
            .Record(TestBench.Machine, SerializeLoad, new ScenarioBaseline(20_000, 30_000, 90_000));
        using var engine = new EngineSuite();
        using var output = new StringWriter();
        using var error = new StringWriter();

        var exitCode = Program.Run(
            ["bench", "engine", "--json", "--baselines", path],
            output,
            error,
            new StandingClock(),
            TestBench.Host,
            [engine.Scenarios()[6]]);

        Assert.That(error.ToString(), Is.Empty);
        using var report = JsonDocument.Parse(output.ToString());
        var scenario = report.RootElement.GetProperty("scenarios")[0];
        Assert.That(scenario.GetProperty("scenario").GetString(), Is.EqualTo(SerializeLoad));
        Assert.That(scenario.GetProperty("passes").GetBoolean(), Is.True);
        Assert.That(scenario.GetProperty("medianNanoseconds").GetInt64(), Is.Zero);
        Assert.That(scenario.GetProperty("percentile99Nanoseconds").GetInt64(), Is.Zero);
        Assert.That(scenario.GetProperty("maximumNanoseconds").GetInt64(), Is.Zero);
        Assert.That(scenario.GetProperty("hitches").GetInt32(), Is.Zero);

        // Exactly 0 bytes over the 10,001 measured ticks, so 0 bytes a record.
        Assert.That(scenario.GetProperty("allocatedBytes").GetInt64(), Is.Zero);
        var baseline = scenario.GetProperty("baseline");
        Assert.That(baseline.GetProperty("medianNanoseconds").GetInt64(), Is.EqualTo(20_000));
        Assert.That(baseline.GetProperty("percentile99Nanoseconds").GetInt64(), Is.EqualTo(30_000));
        Assert.That(baseline.GetProperty("maximumNanoseconds").GetInt64(), Is.EqualTo(90_000));

        // Every record of the pass's 10,101 ticks was read back as it was written: a tick throws on the
        // first one that is not. The report says how many, so a reader sees the whole pass ran.
        Assert.That(engine.SerializeLoadRecordsReadBack, Is.EqualTo(10_101_000));
        Assert.That(scenario.GetProperty("produced").GetString(), Is.EqualTo("10101000"));
        Assert.That(exitCode, Is.Zero);
    }
}
