// SPDX-License-Identifier: AGPL-3.0-only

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

    // Recorded from a run of the pass below; see the comment there.
    private const long SumOfAPassOfFixedMath = 824_874_976_176_532;

    [Test]
    public void Scenarios_TheEnginesSuite_HoldDiagLoadAtItsM0SizeAndBudget()
    {
        using var engine = new EngineSuite();

        var scenarios = engine.Scenarios();

        Assert.That(scenarios.Select(scenario => scenario.Name), Is.EqualTo(new[] { DiagLoad, FixedMath }));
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

    // The verb handed this scenario alone: 106 ticks of a million products each are seconds of a Debug build,
    // and running them beside diag-load's 10,100 again would buy nothing the test above does not already say.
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
        Assert.That(exitCode, Is.Zero);
    }
}
