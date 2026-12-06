// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using NUnit.Framework;

namespace Economicon.Cli.Tests;

/// <summary>
/// `econ bench &lt;suite&gt;`: every scenario of the suite run, reported and judged. The verb is handed a fake
/// clock, a machine of its own and a baseline file in a temporary folder, so every number is exact on every
/// machine and no committed baseline is read (work/m1-measurement/questions.md, A4).
/// </summary>
// Apart from the fixtures that run in parallel: the byte count of a measured tick is exact only where no
// other thread runs beside it (work/m1-measurement/progress.md, T2).
[NonParallelizable]
public class BenchCommandTests
{
    // Design section 9: 0 ok, 1 a scenario failed, 2 a usage error, 3 an engine error.
    private const int ScenarioFailed = 1;
    private const int UsageError = 2;
    private const int EngineError = 3;

    private const string UsageLine = "Usage: econ bench <suite> [--baselines <file>]. Got: econ bench ";

    private const string FileName = "baselines.jsonl";

    // Every scenario of these tests is this size, so a tick's index runs 0 .. WarmUpTicks + MeasuredTicks - 1.
    private const int WarmUpTicks = 10;
    private const int MeasuredTicks = 100;
    private const long LastTick = WarmUpTicks + MeasuredTicks - 1;

    // Wide enough that only the test that means to break it does.
    private static readonly TickBudget Budget = new(
        Median: TimeSpan.FromMicroseconds(200),
        Percentile99: TimeSpan.FromMicroseconds(400),
        Maximum: TimeSpan.FromMicroseconds(2_000));

    private static readonly Machine ThisTestsMachine = new("Fake CPU 1 GHz", "x64", "linux", 4);
    private static readonly Machine AnotherMachine = new("Fake CPU 2 GHz", "arm64", "macos", 8);

    // An optimised host on this test's machine: the verb is handed a way to read its host, as the real program
    // hands it BenchmarkHost.OfThisProcess (work/m1-measurement/questions.md, A4).
    private static readonly Func<BenchmarkHost> ThisTestsHost =
        static () => new BenchmarkHost(ThisTestsMachine, UnoptimisedAssembly: null);

    // The real reading, on the one machine no CPU model can be read from: an ARM64 machine that is not a Mac
    // answers neither CPUID nor sysctl, and Machine.Of refuses it (questions.md, A12).
    private static readonly Func<BenchmarkHost> AHostWhoseMachineCannotBeRead =
        static () => new BenchmarkHost(
            Machine.Of("arm64", "linux", 4, cpuIdLeaf: null, macOsCpuBrandString: null), UnoptimisedAssembly: null);

    private const string CannotReadTheCpuModel =
        "Cannot read the CPU model on linux arm64: an x86 processor answers CPUID and macOS answers sysctl, "
        + "and this machine is neither.";

    [Test]
    public void Bench_ASuiteOfTwoScenariosWithinTheirBudgetsAndBaselines_PrintsEachOnesNumbers_AndExitsZero()
    {
        using var folder = BaselinesFolder.Create();
        var path = folder.FilePath(FileName);
        var baselines = BaselineFile.ReadFrom(path);
        baselines.Record(ThisTestsMachine, "test:one", new ScenarioBaseline(50_000, 50_000, 50_000));
        baselines.Record(ThisTestsMachine, "test:two", new ScenarioBaseline(10_000, 10_000, 100_000));
        var clock = new FakeClock(default);
        using var output = new StringWriter();
        using var error = new StringWriter();

        // Handed in the other way round: a suite runs its scenarios in the order they were handed in (A8).
        var exitCode = Program.Run(
            ["bench", "test", "--baselines", path],
            output,
            error,
            clock,
            ThisTestsHost,
            TenMicrosecondTicksAndOneLongOne(clock, "test:two"),
            FiftyMicrosecondTicks(clock, "test:one"));

        string[] report =
        [
            "econ bench test on Fake CPU 1 GHz, x64, linux, 4 logical processors",
            $"baselines: {path}",
            "",
            "ok      test:two: median 10000 ns, 99th percentile 10000 ns, maximum 100000 ns, hitches 0, bytes 0",
            "ok      test:one: median 50000 ns, 99th percentile 50000 ns, maximum 50000 ns, hitches 0, bytes 0",
            "",
            "2 scenarios: 2 passed, 0 failed.",
            "",
        ];
        Assert.That(error.ToString(), Is.Empty);
        Assert.That(output.ToString(), Is.EqualTo(string.Join(output.NewLine, report)));
        Assert.That(exitCode, Is.Zero);
    }

    [Test]
    public void Bench_AScenarioWithNoBaselineForThisMachine_PrintsItsNumbers_SaysTheBaselineIsMissing_AndExitsOne()
    {
        using var folder = BaselinesFolder.Create();
        var path = folder.FilePath(FileName);
        BaselineFile.ReadFrom(path).Record(AnotherMachine, "test:one", new ScenarioBaseline(50_000, 50_000, 50_000));
        var clock = new FakeClock(default);
        using var output = new StringWriter();
        using var error = new StringWriter();

        var exitCode = Program.Run(
            ["bench", "test", "--baselines", path],
            output,
            error,
            clock,
            ThisTestsHost,
            FiftyMicrosecondTicks(clock, "test:one"));

        Assert.That(exitCode, Is.EqualTo(ScenarioFailed));
        Assert.That(output.ToString(), Does.Contain(
            "FAILED  test:one: median 50000 ns, 99th percentile 50000 ns, maximum 50000 ns, hitches 0, bytes 0"));
        Assert.That(output.ToString(), Does.Contain("test:one: the baseline for this machine is missing"));
        Assert.That(output.ToString(), Does.Contain("1 scenario: 0 passed, 1 failed."));
    }

    [Test]
    public void Bench_ABaselineWhoseStoredMedianIsHalfTheMeasuredOne_ExitsOne_NamingTheScenarioAndItsMedian()
    {
        using var folder = BaselinesFolder.Create();
        var path = folder.FilePath(FileName);
        var baselines = BaselineFile.ReadFrom(path);
        baselines.Record(ThisTestsMachine, "test:one", new ScenarioBaseline(25_000, 50_000, 50_000));
        baselines.Record(ThisTestsMachine, "test:two", new ScenarioBaseline(10_000, 10_000, 100_000));
        var clock = new FakeClock(default);
        using var output = new StringWriter();
        using var error = new StringWriter();

        // The second scenario keeps its own baseline: a failed scenario does not stop the pass over the suite.
        var exitCode = Program.Run(
            ["bench", "test", "--baselines", path],
            output,
            error,
            clock,
            ThisTestsHost,
            FiftyMicrosecondTicks(clock, "test:one"),
            TenMicrosecondTicksAndOneLongOne(clock, "test:two"));

        Assert.That(exitCode, Is.EqualTo(ScenarioFailed));
        Assert.That(output.ToString(), Does.Contain(
            "test:one: the median of 50000 ns is more than 10 % over its baseline of 25000 ns."));
        Assert.That(output.ToString(), Does.Contain("ok      test:two:"));
        Assert.That(output.ToString(), Does.Contain("2 scenarios: 1 passed, 1 failed."));
    }

    [Test]
    public void Bench_AScenarioOverItsOwnBudget_ExitsOne_NamingIt_AndCountsItsLongTicksAsHitches()
    {
        using var folder = BaselinesFolder.Create();
        var path = folder.FilePath(FileName);

        // The baseline holds the measured numbers, so only the scenario's own budget is broken.
        BaselineFile.ReadFrom(path)
            .Record(ThisTestsMachine, "test:slow", new ScenarioBaseline(3_000_000, 3_000_000, 3_000_000));
        var clock = new FakeClock(default);
        using var output = new StringWriter();
        using var error = new StringWriter();

        var exitCode = Program.Run(
            ["bench", "test", "--baselines", path],
            output,
            error,
            clock,
            ThisTestsHost,
            ScenarioOf(clock, "test:slow", static _ => 3_000));

        Assert.That(exitCode, Is.EqualTo(ScenarioFailed));
        Assert.That(output.ToString(), Does.Contain("FAILED  test:slow: ").And.Contain("hitches 100"));
        Assert.That(output.ToString(), Does.Contain("test:slow: the median of 3000000 ns is over its budget"));
    }

    [Test]
    public void Bench_AScenarioThatAllocates_ExitsOne_NamingItAndTheBytes()
    {
        using var folder = BaselinesFolder.Create();
        var path = folder.FilePath(FileName);
        BaselineFile.ReadFrom(path).Record(ThisTestsMachine, "test:litter", new ScenarioBaseline(1_000, 1_000, 1_000));
        object? kept = null;
        var clock = new FakeClock(default);
        var scenario = new BenchmarkScenario(
            "test:litter", warmUpTicks: 10, measuredTicks: 100, Budget, _ => tick =>
            {
                if (tick == 50)
                {
                    kept = new object();
                }
            });
        using var output = new StringWriter();
        using var error = new StringWriter();

        var exitCode = Program.Run(
            ["bench", "test", "--baselines", path], output, error, clock, ThisTestsHost, scenario);

        Assert.That(kept, Is.Not.Null);
        Assert.That(exitCode, Is.EqualTo(ScenarioFailed));
        Assert.That(output.ToString(), Does.Contain("FAILED  test:litter: ").And.Not.Contain("bytes 0"));
        Assert.That(output.ToString(), Does.Contain(
            "test:litter: the measured ticks allocated").And.Contain("bytes on the tick's thread"));
    }

    [Test]
    public void Bench_ASuite_RunsTheScenariosOfThatPackAlone()
    {
        using var folder = BaselinesFolder.Create();
        var path = folder.FilePath(FileName);
        BaselineFile.ReadFrom(path).Record(ThisTestsMachine, "test:one", new ScenarioBaseline(50_000, 50_000, 50_000));
        var clock = new FakeClock(default);
        using var output = new StringWriter();
        using var error = new StringWriter();

        var exitCode = Program.Run(
            ["bench", "test", "--baselines", path],
            output,
            error,
            clock,
            ThisTestsHost,
            FiftyMicrosecondTicks(clock, "test:one"),
            FiftyMicrosecondTicks(clock, "othermod:one"));

        Assert.That(exitCode, Is.Zero);
        Assert.That(output.ToString(), Does.Contain("test:one").And.Not.Contain("othermod:one"));
        Assert.That(output.ToString(), Does.Contain("1 scenario: 1 passed, 0 failed."));
    }

    [Test]
    public void Bench_ASuiteNoScenarioBelongsTo_ExitsTwo_NamesIt_AndMeasuresNothing()
    {
        var clock = new FakeClock(default);
        using var output = new StringWriter();
        using var error = new StringWriter();

        var exitCode = Program.Run(
            ["bench", "testmod"], output, error, clock, ThisTestsHost, FiftyMicrosecondTicks(clock, "test:one"));

        Assert.That(exitCode, Is.EqualTo(UsageError));
        Assert.That(error.ToString(), Does.StartWith("Unknown suite 'testmod'. Suites: test"));
        Assert.That(output.ToString(), Is.Empty);
    }

    [TestCase("test", "--baselnies", "x.jsonl")]
    [TestCase("test", "--baselines")]
    [TestCase("test", "extra")]
    public void Bench_WithAnArgumentItDoesNotKnow_ExitsTwo_NamesIt_AndMeasuresNothing(params string[] options)
    {
        var clock = new FakeClock(default);
        using var output = new StringWriter();
        using var error = new StringWriter();

        var exitCode = Program.Run(
            ["bench", .. options], output, error, clock, ThisTestsHost, FiftyMicrosecondTicks(clock, "test:one"));

        Assert.That(exitCode, Is.EqualTo(UsageError));
        Assert.That(
            error.ToString(),
            Does.StartWith(UsageLine).And.Contain(options[^1]));
        Assert.That(output.ToString(), Is.Empty);
    }

    [Test]
    public void Bench_WithNoSuite_ExitsTwo_WithTheUsageLine_AndMeasuresNothing()
    {
        var clock = new FakeClock(default);
        using var output = new StringWriter();
        using var error = new StringWriter();

        var exitCode = Program.Run(
            ["bench"], output, error, clock, ThisTestsHost, FiftyMicrosecondTicks(clock, "test:one"));

        Assert.That(exitCode, Is.EqualTo(UsageError));
        Assert.That(error.ToString(), Is.EqualTo(UsageLine + error.NewLine));
        Assert.That(output.ToString(), Is.Empty);
    }

    [Test]
    public void Bench_AUsageErrorNamingABaselineFile_WritesNoFile()
    {
        using var folder = BaselinesFolder.Create();
        var path = folder.FilePath(FileName);
        var clock = new FakeClock(default);
        using var output = new StringWriter();
        using var error = new StringWriter();

        var exitCode = Program.Run(
            ["bench", "test", "--baselines", path, "extra"],
            output,
            error,
            clock,
            ThisTestsHost,
            FiftyMicrosecondTicks(clock, "test:one"));

        Assert.That(exitCode, Is.EqualTo(UsageError));
        Assert.That(path, Does.Not.Exist);
        Assert.That(output.ToString(), Is.Empty);
    }

    [Test]
    public void Bench_ABuildThatIsNotOptimised_ExitsTwo_NamingTheAssembly_AndMeasuresNothing()
    {
        using var folder = BaselinesFolder.Create();
        var path = folder.FilePath(FileName);
        var clock = new FakeClock(default);
        using var output = new StringWriter();
        using var error = new StringWriter();

        var exitCode = Program.Run(
            ["bench", "test", "--baselines", path],
            output,
            error,
            clock,
            static () => new BenchmarkHost(ThisTestsMachine, "Economicon.Core"),
            FiftyMicrosecondTicks(clock, "test:one"));

        Assert.That(exitCode, Is.EqualTo(UsageError));
        Assert.That(
            error.ToString(),
            Does.StartWith("Economicon.Core was built without optimization").And.Contain("-c Release"));
        Assert.That(output.ToString(), Is.Empty);
        Assert.That(path, Does.Not.Exist);
    }

    [Test]
    public void Bench_ABaselineFileThatCannotBeRead_ExitsThree_NamingTheFileAndTheLine_AndMeasuresNothing()
    {
        using var folder = BaselinesFolder.Create();
        var path = folder.FilePath(FileName);
        const string NotABaseline = "{\"scenario\":\"test:one\"}\n";
        File.WriteAllText(path, NotABaseline);
        var clock = new FakeClock(default);
        using var output = new StringWriter();
        using var error = new StringWriter();

        var exitCode = Program.Run(
            ["bench", "test", "--baselines", path],
            output,
            error,
            clock,
            ThisTestsHost,
            FiftyMicrosecondTicks(clock, "test:one"));

        Assert.That(exitCode, Is.EqualTo(EngineError));
        Assert.That(error.ToString(), Does.StartWith($"Cannot read '{path}' as baselines: line 1 is not a baseline"));
        Assert.That(output.ToString(), Is.Empty);

        // A file the verb could not read is a file it leaves alone.
        Assert.That(File.ReadAllText(path), Is.EqualTo(NotABaseline));
    }

    [Test]
    public void Bench_AMachineFactThatCannotBeRead_ExitsThree_NamingTheFact_AndMeasuresNothing()
    {
        using var folder = BaselinesFolder.Create();
        var path = folder.FilePath(FileName);
        var clock = new FakeClock(default);
        using var output = new StringWriter();
        using var error = new StringWriter();

        var exitCode = Program.Run(
            ["bench", "test", "--baselines", path],
            output,
            error,
            clock,
            AHostWhoseMachineCannotBeRead,
            FiftyMicrosecondTicks(clock, "test:one"));

        Assert.That(exitCode, Is.EqualTo(EngineError));
        Assert.That(error.ToString(), Is.EqualTo(CannotReadTheCpuModel + error.NewLine));
        Assert.That(output.ToString(), Is.Empty);
        Assert.That(path, Does.Not.Exist);
    }

    // The command line and the suite are judged before the host is read, so a typo is a usage error on a
    // machine the verb could not have measured on anyway.
    [Test]
    public void Bench_AnUnknownSuiteOnAMachineThatCannotBeRead_ExitsTwo_NamingTheSuite()
    {
        var clock = new FakeClock(default);
        using var output = new StringWriter();
        using var error = new StringWriter();

        var exitCode = Program.Run(
            ["bench", "nosuchsuite"],
            output,
            error,
            clock,
            AHostWhoseMachineCannotBeRead,
            FiftyMicrosecondTicks(clock, "test:one"));

        Assert.That(exitCode, Is.EqualTo(UsageError));
        Assert.That(error.ToString(), Does.StartWith("Unknown suite 'nosuchsuite'. Suites: test"));
        Assert.That(output.ToString(), Is.Empty);
    }

    // 100 measured ticks of 50 microseconds: every number of this scenario is 50,000 ns.
    private static BenchmarkScenario FiftyMicrosecondTicks(FakeClock clock, string name) =>
        ScenarioOf(clock, name, static _ => 50);

    // 99 measured ticks of 10 microseconds and a last one of 100: the median and the 99th percentile are
    // 10,000 ns and the maximum is 100,000 ns, so the three numbers are told apart in the report.
    private static BenchmarkScenario TenMicrosecondTicksAndOneLongOne(FakeClock clock, string name) =>
        ScenarioOf(clock, name, static tick => tick == LastTick ? 100 : 10);

    // The clock is a microsecond later at each reading, so a tick that moves it on by one less than its
    // length takes that length between the reading before it and the reading after it
    // (ScenarioMeasurementTests).
    private static BenchmarkScenario ScenarioOf(FakeClock clock, string name, Func<long, long> microsecondsOfTick) =>
        new(name, WarmUpTicks, MeasuredTicks, Budget, _ => tick => clock.Advance(microsecondsOfTick(tick) - 1));
}
