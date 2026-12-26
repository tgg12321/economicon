// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using NUnit.Framework;

namespace Economicon.Cli.Tests;

/// <summary>
/// `econ bench` on a scenario that throws: a mod writes the scenario, so its first version may throw from its
/// start or from a tick, and either is an engine error naming the scenario and carrying what it said, not a
/// stack trace out of the program (work/m1-measurement/progress.md, T25). Measured on
/// <see cref="TestBench"/>, so every number is the same on every machine (questions.md, A4).
/// </summary>
// Apart from the fixtures that run in parallel: the byte count of a measured tick is exact only where no
// other thread runs beside it (work/m1-measurement/progress.md, T2).
[NonParallelizable]
public class BenchScenarioFailureTests
{
    // Design section 9: 3 an engine error.
    private const int EngineError = 3;

    private const string FileName = "baselines.jsonl";

    private const string WhatItSaid = "the workshop has no bench";

    // The whole of standard error, so a stack trace reaching it would fail this too.
    private const string TheEngineError =
        "Scenario 'test:boom' threw InvalidOperationException: 'the workshop has no bench'. Nothing was "
        + "measured for it.";

    [Test]
    public void Bench_AScenarioWhoseTickThrows_ExitsThree_NamingTheScenario_AndWhatItSaid()
    {
        var run = TestBench.Run(
            ["bench", "test"],
            static _ =>
            [
                new BenchmarkScenario(
                    "test:boom", TestBench.WarmUpTicks, TestBench.MeasuredTicks, TestBench.Budget,
                    _ => _ => throw new InvalidOperationException(WhatItSaid)),
            ]);

        Assert.That(run.ExitCode, Is.EqualTo(EngineError));
        Assert.That(run.Error.Trim(), Is.EqualTo(TheEngineError));
    }

    [Test]
    public void Bench_AScenarioWhoseStartThrows_ExitsThree_NamingTheScenario_AndWhatItSaid()
    {
        var run = TestBench.Run(
            ["bench", "test"],
            static _ =>
            [
                new BenchmarkScenario(
                    "test:boom", TestBench.WarmUpTicks, TestBench.MeasuredTicks, TestBench.Budget,
                    _ => throw new InvalidOperationException(WhatItSaid)),
            ]);

        Assert.That(run.ExitCode, Is.EqualTo(EngineError));
        Assert.That(run.Error.Trim(), Is.EqualTo(TheEngineError));
    }

    // A pass over a suite costs what it costs: the scenarios that got through before the one that threw keep
    // their numbers on standard output, as the write that fails after a pass already does.
    [Test]
    public void Bench_AScenarioThatThrowsAfterOneThatDidNot_KeepsTheNumbersAlreadyReported()
    {
        using var folder = BaselinesFolder.Create();
        var path = folder.FilePath(FileName);
        var baselines = BaselineFile.ReadFrom(path);
        baselines.Record(
            TestBench.Machine, "test:one", new ScenarioBaseline(50_000, 50_000, 50_000),
            TestBench.BesideTheRestOfItsSuite);
        var clock = new FakeClock(default);
        using var output = new StringWriter();
        using var error = new StringWriter();

        var exitCode = Program.Run(
            ["bench", "test", "--baselines", path],
            output,
            error,
            clock,
            TestBench.Host,
            TestBench.FiftyMicrosecondTicks(clock, "test:one"),
            new BenchmarkScenario(
                "test:boom", TestBench.WarmUpTicks, TestBench.MeasuredTicks, TestBench.Budget,
                _ => _ => throw new InvalidOperationException(WhatItSaid)));

        Assert.That(exitCode, Is.EqualTo(EngineError));
        Assert.That(output.ToString(), Does.Contain(
            "ok      test:one: median 50000 ns, 99th percentile 50000 ns, maximum 50000 ns, hitches 0, bytes 0"));
        Assert.That(error.ToString().Trim(), Is.EqualTo(TheEngineError));
    }
}
