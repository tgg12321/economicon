// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Economicon.Core;
using NUnit.Framework;

namespace Economicon.Cli.Tests;

/// <summary>
/// What `econ bench` makes of a scenario whose tick runs on a job scheduler: the shape of the parallel work
/// it says it does, the bytes it counted on the scheduler's other threads, and a limit on its median as a
/// share of another scenario's of the same pass, which is how "8 threads take at most half the time of 1" is
/// said (work/m1-jobs/goal.md, *Done when*, "Benchmark: jobs-load"). Measured on <see cref="TestBench"/>, so
/// every number is the same on every machine.
/// </summary>
// Apart from the fixtures that run in parallel: the byte count of a measured tick is exact only where no
// other thread runs beside it (work/m1-measurement/progress.md, T2).
[NonParallelizable]
public class BenchParallelScenarioTests
{
    // Design section 9: 1 a scenario failed.
    private const int ScenarioFailed = 1;

    private const string FileName = "baselines.jsonl";

    private const string OneThread = "test:one-thread";
    private const string EightThreads = "test:eight-threads";

    // The one-thread scenario's every tick, and the limit the eight-thread one declares against it: half.
    private const long OneThreadMicroseconds = 50;
    private const int HalfOfIt = 50;

    private static readonly ParallelWork EightThreadsOfWork = new(ThreadCount: 8, ChunkSize: 1_024, ChunkCount: 977);

    [Test]
    public void BenchJson_AScenarioThatSaysItsParallelWork_CarriesItsThreadsChunkSizeAndChunkCount()
    {
        using var folder = BaselinesFolder.Create();
        var path = BaselinesOfBoth(folder);

        var run = TestBench.Run(["bench", "test", "--json", "--baselines", path], clock => Pair(clock, 20));

        using var report = JsonDocument.Parse(run.Output);
        var scenarios = report.RootElement.GetProperty("scenarios");
        var work = scenarios[1].GetProperty("parallelWork");
        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.Zero);
            Assert.That(work.GetProperty("threadCount").GetInt32(), Is.EqualTo(8));
            Assert.That(work.GetProperty("chunkSize").GetInt32(), Is.EqualTo(1_024));
            Assert.That(work.GetProperty("chunkCount").GetInt32(), Is.EqualTo(977));

            // A scenario that says nothing about parallel work carries none, as one with no baseline carries
            // none: the field is there and empty.
            Assert.That(scenarios[0].GetProperty("parallelWork").ValueKind, Is.EqualTo(JsonValueKind.Null));
            Assert.That(scenarios[0].GetProperty("medianLimit").ValueKind, Is.EqualTo(JsonValueKind.Null));
        });
    }

    // 20 of 50 microseconds is 0.4 and 25 is exactly the half the limit allows.
    [TestCase(20, 0.4)]
    [TestCase(25, 0.5)]
    public void Bench_AMedianWithinItsLimitOfAnotherScenarios_ReportsTheRatioAndItsLimit_AndExitsZero(
        long microseconds, double ratio)
    {
        using var folder = BaselinesFolder.Create();
        var path = BaselinesOfBoth(folder);

        var asJson = TestBench.Run(["bench", "test", "--json", "--baselines", path], clock => Pair(clock, microseconds));
        var asText = TestBench.Run(["bench", "test", "--baselines", path], clock => Pair(clock, microseconds));

        using var report = JsonDocument.Parse(asJson.Output);
        var limit = report.RootElement.GetProperty("scenarios")[1].GetProperty("medianLimit");
        Assert.Multiple(() =>
        {
            Assert.That(asJson.ExitCode, Is.Zero);
            Assert.That(limit.GetProperty("ofScenario").GetString(), Is.EqualTo(OneThread));
            Assert.That(limit.GetProperty("ofMedianNanoseconds").GetInt64(), Is.EqualTo(50_000));
            Assert.That(limit.GetProperty("ratio").GetDouble(), Is.EqualTo(ratio));
            Assert.That(limit.GetProperty("limit").GetDouble(), Is.EqualTo(0.5));
            Assert.That(asText.ExitCode, Is.Zero);
            Assert.That(
                asText.Output,
                Does.Contain(
                    $"        {EightThreads}: the median of {microseconds * 1_000} ns is "
                    + $"{ratio:0.000} of {OneThread}'s median of 50000 ns; its limit is 0.5."));
        });
    }

    // The exit the goal asks for, with stub measurements: 26 of 50 microseconds is over half.
    [Test]
    public void Bench_AMedianOverItsLimitOfAnotherScenarios_FailsTheScenario_AndExitsOne()
    {
        using var folder = BaselinesFolder.Create();
        var path = BaselinesOfBoth(folder);

        var asJson = TestBench.Run(["bench", "test", "--json", "--baselines", path], clock => Pair(clock, 26));
        var asText = TestBench.Run(["bench", "test", "--baselines", path], clock => Pair(clock, 26));

        const string Failure =
            EightThreads + ": the median of 26000 ns is over its limit of 50 % of " + OneThread
            + "'s median of 50000 ns.";
        using var report = JsonDocument.Parse(asJson.Output);
        var scenarios = report.RootElement.GetProperty("scenarios");
        Assert.Multiple(() =>
        {
            Assert.That(asJson.ExitCode, Is.EqualTo(ScenarioFailed));
            Assert.That(report.RootElement.GetProperty("failed").GetInt32(), Is.EqualTo(1));

            // The scenario the limit is read against is not the one that failed.
            Assert.That(scenarios[0].GetProperty("passes").GetBoolean(), Is.True);
            Assert.That(scenarios[1].GetProperty("passes").GetBoolean(), Is.False);
            Assert.That(scenarios[1].GetProperty("failures")[0].GetString(), Is.EqualTo(Failure));
            Assert.That(scenarios[1].GetProperty("medianLimit").GetProperty("ratio").GetDouble(), Is.EqualTo(0.52));
            Assert.That(asText.ExitCode, Is.EqualTo(ScenarioFailed));
            Assert.That(asText.Output, Does.Contain("FAILED  " + EightThreads).And.Contain("        " + Failure));
        });
    }

    // A limit is read against a median of the same pass, so the scenario it names has to have run by then:
    // one that is not in the suite, or comes after, leaves nothing to read it against, and that is a failure
    // rather than a limit quietly not checked.
    [Test]
    public void Bench_AMedianLimitedByAScenarioThatDidNotRunBeforeIt_FailsTheScenarioSayingSo_AndExitsOne()
    {
        using var folder = BaselinesFolder.Create();
        var path = BaselinesOfBoth(folder);

        var run = TestBench.Run(
            ["bench", "test", "--baselines", path],
            clock => [Limited(clock, 20), TestBench.FiftyMicrosecondTicks(clock, OneThread)]);

        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.EqualTo(ScenarioFailed));
            Assert.That(
                run.Output,
                Does.Contain(
                    $"        {EightThreads}: its median is limited to 50 % of {OneThread}'s, which did not "
                    + "run before it in this pass, so nothing says whether it is within the limit."));
        });
    }

    // A tick thread cannot read another thread's byte count, so a scenario that hands work to other threads
    // counts their bytes itself and the verb holds the sum to the zero-byte rule.
    [Test]
    public void Bench_AScenarioThatCountedBytesOnOtherThreadsInItsMeasuredTicks_FailsOnThem_AndExitsOne()
    {
        using var folder = BaselinesFolder.Create();
        var path = BaselinesOfBoth(folder);

        // 64 bytes on another thread in every tick, warm-up ticks too: only the measured hundred count.
        BenchmarkScenario[] CountingOnOtherThreads(FakeClock clock)
        {
            var onOtherThreads = 0L;
            return
            [
                new BenchmarkScenario(
                    OneThread, TestBench.WarmUpTicks, TestBench.MeasuredTicks, TestBench.Budget,
                    _ =>
                    {
                        onOtherThreads = 0;
                        return _ =>
                        {
                            onOtherThreads += 64;
                            clock.Advance(OneThreadMicroseconds - 1);
                        };
                    })
                {
                    AllocatedOnOtherThreads = () => onOtherThreads,
                },
            ];
        }

        var run = TestBench.Run(["bench", "test", "--baselines", path], CountingOnOtherThreads);

        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.EqualTo(ScenarioFailed));
            Assert.That(run.Output, Does.Contain("hitches 0, bytes 6400"));
            Assert.That(
                run.Output,
                Does.Contain(
                    $"        {OneThread}: the measured ticks allocated 6400 bytes on the tick's thread and "
                    + "the threads the scenario counts itself, where the budget is zero."));
        });
    }

    private static string BaselinesOfBoth(BaselinesFolder folder)
    {
        var path = folder.FilePath(FileName);
        var baselines = BaselineFile.ReadFrom(path);
        baselines.Record(TestBench.Machine, OneThread, new ScenarioBaseline(50_000, 50_000, 50_000));
        baselines.Record(TestBench.Machine, EightThreads, new ScenarioBaseline(20_000, 20_000, 20_000));
        return path;
    }

    // The one-thread scenario first, as a limit needs: the eight-thread one is read against its median.
    private static BenchmarkScenario[] Pair(FakeClock clock, long microsecondsOnEightThreads) =>
        [TestBench.FiftyMicrosecondTicks(clock, OneThread), Limited(clock, microsecondsOnEightThreads)];

    private static BenchmarkScenario Limited(FakeClock clock, long microseconds) =>
        new(
            EightThreads, TestBench.WarmUpTicks, TestBench.MeasuredTicks, TestBench.Budget,
            _ => _ => clock.Advance(microseconds - 1))
        {
            ParallelWork = EightThreadsOfWork,
            MedianLimit = new MedianLimit(OneThread, HalfOfIt),
        };
}
