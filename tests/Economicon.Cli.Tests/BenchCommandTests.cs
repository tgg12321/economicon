// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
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

    private const string UsageLine =
        "Usage: econ bench <suite> [--json] [--record] [--baselines <file>] [--against <commit>] "
        + "[--pictures <folder>] [--only <scenario>] (repeatable) [--hitch-over <microseconds>] "
        + "[--nightly] [--for-a-suite-run] "
        + "[--measured-earlier <scenario>=<median>,<99th>,<maximum>] (repeatable). "
        + "Got: econ bench ";

    /// <summary>
    /// The line under the usage line that says what <c>--against</c> does, which is the only option of the
    /// verb whose meaning a reader cannot guess from its name (goal.md, outcome 1).
    /// </summary>
    private const string AgainstLine =
        "--against <commit> builds that commit and judges this build against it over pairs of runs; this "
        + "build's own runs are still held to the zero-byte rule, and their times are reported against each "
        + "scenario's budget without failing the run.";

    /// <summary>
    /// The line that says what the stored baseline is worth without <c>--against</c>: information, and not a
    /// verdict (goal.md, *Done when*, item 4). The report prints the same sentence.
    /// </summary>
    private const string TheBaselineIsInformation =
        "the stored baseline is information: a difference from it does not fail the run, and "
        + "--against <commit> is how a slowdown is judged.";

    private const string FileName = "baselines.jsonl";

    private static readonly Machine AnotherMachine = new("Fake CPU 2 GHz", "arm64", "macos", 8);

    // The real reading, on the one machine no CPU model can be read from: Windows on ARM64 has no
    // CPUID, sysctl or published ID register, and Machine.Of refuses it (questions.md, A12).
    private static readonly Func<BenchmarkHost> AHostWhoseMachineCannotBeRead =
        static () => new BenchmarkHost(
            Machine.Of("arm64", "windows", 4, cpuIdLeaf: null, macOsCpuBrandString: null, linuxArmIdRegister: null),
            TestBench.AllowedProcessors,
            UnoptimisedAssembly: null);

    private const string CannotReadTheCpuModel =
        "Cannot read the CPU model on windows arm64: an x86 processor answers CPUID, macOS answers sysctl "
        + "and Linux on ARM64 publishes an ID register, and this machine is none of them.";

    [TestCase(false, false, 0)]
    [TestCase(true, false, 0)]
    [TestCase(false, true, ScenarioFailed)]
    [TestCase(true, true, ScenarioFailed)]
    public void Bench_ASuiteWithAScenarioFault_ExitsWithTheWorstOutcome(
        bool json, bool hasFault, int expectedExitCode)
    {
        using var folder = BaselinesFolder.Create();
        var path = folder.FilePath(FileName);
        var baselines = BaselineFile.ReadFrom(path);
        baselines.Record(
            TestBench.Machine, "test:one", new ScenarioBaseline(50_000, 50_000, 50_000),
            TestBench.BesideTheRestOfItsSuite);
        baselines.Record(
            TestBench.Machine, "test:two", new ScenarioBaseline(50_000, 50_000, 50_000),
            TestBench.BesideTheRestOfItsSuite);
        string[] faults = hasFault ? ["the scenario's claim did not hold"] : [];
        string[] options = json ? ["--json"] : [];

        var (exitCode, output, error) = TestBench.Run(
            ["bench", "test", "--baselines", path, .. options],
            clock =>
            [
                new BenchmarkScenario(
                    "test:one", TestBench.WarmUpTicks, TestBench.MeasuredTicks, TestBench.Budget,
                    _ => _ => clock.Advance(49)) { Faults = () => faults },
                TestBench.FiftyMicrosecondTicks(clock, "test:two"),
            ]);

        Assert.That(exitCode, Is.EqualTo(expectedExitCode));
        Assert.That(error, Is.Empty);
        Assert.That(output, Does.Contain("test:one").And.Contain("test:two"));
    }

    [TestCase(false)]
    [TestCase(true)]
    public void Bench_AScenarioThrowsAfterAFailedScenario_ExitsThree(bool json)
    {
        using var folder = BaselinesFolder.Create();
        var path = folder.FilePath(FileName);
        string[] options = json ? ["--json"] : [];

        var (exitCode, _, error) = TestBench.Run(
            ["bench", "test", "--baselines", path, .. options],
            clock =>
            [
                TestBench.ScenarioOf(clock, "test:slow", static _ => 3_000),
                new BenchmarkScenario(
                    "test:throws", TestBench.WarmUpTicks, TestBench.MeasuredTicks, TestBench.Budget,
                    static _ => throw new InvalidOperationException("cannot run the scenario")),
            ]);

        Assert.That(exitCode, Is.EqualTo(EngineError));
        Assert.That(error, Does.Contain("test:throws").And.Contain("cannot run the scenario"));
    }

    [Test]
    public void Bench_ASuiteOfTwoScenariosWithinTheirBudgetsAndBaselines_PrintsEachOnesNumbers_AndExitsZero()
    {
        using var folder = BaselinesFolder.Create();
        var path = folder.FilePath(FileName);
        var baselines = BaselineFile.ReadFrom(path);
        baselines.Record(
            TestBench.Machine, "test:one", new ScenarioBaseline(50_000, 50_000, 50_000),
            TestBench.BesideTheRestOfItsSuite);
        baselines.Record(
            TestBench.Machine, "test:two", new ScenarioBaseline(10_000, 10_000, 100_000),
            TestBench.BesideTheRestOfItsSuite);
        var clock = new FakeClock(default);
        using var output = new StringWriter();
        using var error = new StringWriter();

        // Handed in the other way round: a suite runs its scenarios in the order they were handed in (A8).
        var exitCode = Program.Run(
            ["bench", "test", "--baselines", path],
            output,
            error,
            clock,
            TestBench.Host,
            TestBench.TenMicrosecondTicksAndOneLongOne(clock, "test:two"),
            TestBench.FiftyMicrosecondTicks(clock, "test:one"));

        string[] report =
        [
            "econ bench test on Fake CPU 1 GHz, x64, linux, 4 logical processors",
            $"processors this run may use: {TestBench.AllowedProcessors}",
            $"baselines: {path}",
            TheBaselineIsInformation,
            "",
            "ok      test:two: median 10000 ns, 99th percentile 10000 ns, maximum 100000 ns, hitches 0, bytes 0",
            "        test:two: the median of 10000 ns is +0.0 % against its baseline of 10000 ns.",
            "        test:two: the 99th percentile of 10000 ns is +0.0 % against its baseline of 10000 ns.",
            $"        measured in {ScenarioReport.WithTheRestOfItsSuite}",
            "ok      test:one: median 50000 ns, 99th percentile 50000 ns, maximum 50000 ns, hitches 0, bytes 0",
            "        test:one: the median of 50000 ns is +0.0 % against its baseline of 50000 ns.",
            "        test:one: the 99th percentile of 50000 ns is +0.0 % against its baseline of 50000 ns.",
            $"        measured in {ScenarioReport.WithTheRestOfItsSuite}",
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
            TestBench.Host,
            TestBench.FiftyMicrosecondTicks(clock, "test:one"));

        Assert.That(exitCode, Is.EqualTo(ScenarioFailed));
        Assert.That(output.ToString(), Does.Contain(
            "FAILED  test:one: median 50000 ns, 99th percentile 50000 ns, maximum 50000 ns, hitches 0, bytes 0"));
        Assert.That(output.ToString(), Does.Contain("test:one: the baseline for this machine is missing"));
        Assert.That(output.ToString(), Does.Contain("1 scenario: 0 passed, 1 failed."));
    }

    // Changed by this goal's fourth *Done when* item: a difference from the stored baseline used to fail the
    // run, and is information now. --against <commit> is what judges a slowdown.
    [Test]
    public void Bench_ABaselineWhoseStoredMedianIsHalfTheMeasuredOne_ExitsZero_SayingTheDifferenceAndItsTolerance()
    {
        using var folder = BaselinesFolder.Create();
        var path = folder.FilePath(FileName);
        var baselines = BaselineFile.ReadFrom(path);
        baselines.Record(
            TestBench.Machine, "test:one", new ScenarioBaseline(25_000, 50_000, 50_000),
            TestBench.BesideTheRestOfItsSuite);
        baselines.Record(
            TestBench.Machine, "test:two", new ScenarioBaseline(10_000, 10_000, 100_000),
            TestBench.BesideTheRestOfItsSuite);
        var clock = new FakeClock(default);
        using var output = new StringWriter();
        using var error = new StringWriter();

        // The second scenario keeps its own baseline: a failed scenario does not stop the pass over the suite.
        var exitCode = Program.Run(
            ["bench", "test", "--baselines", path],
            output,
            error,
            clock,
            TestBench.Host,
            TestBench.FiftyMicrosecondTicks(clock, "test:one"),
            TestBench.TenMicrosecondTicksAndOneLongOne(clock, "test:two"));

        Assert.That(exitCode, Is.Zero);
        Assert.That(output.ToString(), Does.Contain(
            "        test:one: the median of 50000 ns is +100.0 % against its baseline of 25000 ns, more than "
            + "the 10 % tolerance."));
        Assert.That(output.ToString(), Does.Contain("ok      test:one:").And.Contain("ok      test:two:"));
        Assert.That(output.ToString(), Does.Contain("2 scenarios: 2 passed, 0 failed."));
    }

    [Test]
    public void Bench_AScenarioOverItsOwnBudget_ExitsOne_NamingIt_AndCountsItsLongTicksAsHitches()
    {
        using var folder = BaselinesFolder.Create();
        var path = folder.FilePath(FileName);

        // The baseline holds the measured numbers, so only the scenario's own budget is broken.
        BaselineFile.ReadFrom(path)
            .Record(TestBench.Machine, "test:slow", new ScenarioBaseline(3_000_000, 3_000_000, 3_000_000));
        var clock = new FakeClock(default);
        using var output = new StringWriter();
        using var error = new StringWriter();

        var exitCode = Program.Run(
            ["bench", "test", "--baselines", path],
            output,
            error,
            clock,
            TestBench.Host,
            TestBench.ScenarioOf(clock, "test:slow", static _ => 3_000));

        Assert.That(exitCode, Is.EqualTo(ScenarioFailed));
        Assert.That(output.ToString(), Does.Contain("FAILED  test:slow: ").And.Contain("hitches 100"));
        Assert.That(output.ToString(), Does.Contain("test:slow: the median of 3000000 ns is over its budget"));
    }

    [Test]
    public void Bench_AScenarioThatAllocates_ExitsOne_NamingItAndTheBytes()
    {
        using var folder = BaselinesFolder.Create();
        var path = folder.FilePath(FileName);
        BaselineFile.ReadFrom(path).Record(TestBench.Machine, "test:litter", new ScenarioBaseline(1_000, 1_000, 1_000));
        object? kept = null;
        var clock = new FakeClock(default);
        var scenario = new BenchmarkScenario(
            "test:litter", warmUpTicks: 10, measuredTicks: 100, TestBench.Budget, _ => tick =>
            {
                if (tick == 50)
                {
                    kept = new object();
                }
            });
        using var output = new StringWriter();
        using var error = new StringWriter();

        var exitCode = Program.Run(
            ["bench", "test", "--baselines", path], output, error, clock, TestBench.Host, scenario);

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
        BaselineFile.ReadFrom(path).Record(TestBench.Machine, "test:one", new ScenarioBaseline(50_000, 50_000, 50_000));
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
            TestBench.FiftyMicrosecondTicks(clock, "othermod:one"));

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
            ["bench", "testmod"], output, error, clock, TestBench.Host, TestBench.FiftyMicrosecondTicks(clock, "test:one"));

        Assert.That(exitCode, Is.EqualTo(UsageError));
        Assert.That(error.ToString(), Does.StartWith("Unknown suite 'testmod'. Suites: test"));
        Assert.That(output.ToString(), Is.Empty);
    }

    [TestCase("test", "--baselnies", "x.jsonl")]
    [TestCase("test", "--baselines")]
    [TestCase("test", "extra")]
    [TestCase("test", "--against")]
    [TestCase("test", "--against", "--json")]
    [TestCase("test", "--only")]
    [TestCase("test", "--only", "--json")]
    [TestCase("test", "--pictures")]
    [TestCase("test", "--pictures", "--json")]
    public void Bench_WithAnArgumentItDoesNotKnow_ExitsTwo_NamesIt_AndMeasuresNothing(params string[] options)
    {
        var clock = new FakeClock(default);
        using var output = new StringWriter();
        using var error = new StringWriter();

        var exitCode = Program.Run(
            ["bench", .. options], output, error, clock, TestBench.Host, TestBench.FiftyMicrosecondTicks(clock, "test:one"));

        Assert.That(exitCode, Is.EqualTo(UsageError));
        Assert.That(
            error.ToString(),
            Does.StartWith(UsageLine).And.Contain(options[^1]));
        Assert.That(output.ToString(), Is.Empty);
    }

    // --against judges this build against another build of the code in builds of its own and reads no stored
    // baseline at all (work/bench-ab/questions.md, A2), so an option about a stored baseline, or about what
    // a pass in this process leaves behind, is a mistake here rather than something quietly ignored.
    [TestCase("--record", "--record")]
    [TestCase("--baselines", "x.jsonl")]
    [TestCase("--pictures", "shots")]
    public void Bench_AgainstACommitTogetherWithAnOptionThatSaysNothingInThatMode_ExitsTwo_AndMeasuresNothing(
        string option, string andItsValue)
    {
        var clock = new FakeClock(default);
        using var output = new StringWriter();
        using var error = new StringWriter();

        var exitCode = Program.Run(
            ["bench", "test", "--against", "HEAD~1", option, andItsValue],
            output,
            error,
            clock,
            TestBench.Host,
            TestBench.FiftyMicrosecondTicks(clock, "test:one"));

        Assert.That(exitCode, Is.EqualTo(UsageError));
        Assert.That(
            error.ToString(),
            Does.Contain("econ bench --against HEAD~1")
                .And.Contain($"'{option}' says nothing in this mode")
                .And.Contain("Nothing was measured."));
        Assert.That(output.ToString(), Is.Empty);
    }

    // The pictures of a pass are written under where --pictures says, once, after the pass and before the
    // scenario's own report is read, so the paths the writing left behind are in that report (goal.md,
    // *Visibility*). Each scenario gets a folder of its own, named as its ID is: two scenes of one suite
    // name their pages alike, and in one folder the second pass would write over the first, leaving the
    // first scenario's report naming pictures of the second's. The scenarios here write no picture and only
    // say what they were handed and when; what a rendering scenario writes there is proved over a real atlas
    // (Economicon.Cli.Rendering.Tests).
    [Test]
    public void Bench_AskedForPictures_HandsEachScenarioAFolderOfItsOwn_BeforeItsReportIsRead()
    {
        using var folder = BaselinesFolder.Create();
        var path = folder.FilePath(FileName);
        var baselines = BaselineFile.ReadFrom(path);
        baselines.Record(
            TestBench.Machine, "test:one", new ScenarioBaseline(50_000, 50_000, 50_000),
            TestBench.BesideTheRestOfItsSuite);
        baselines.Record(
            TestBench.Machine, "test:two", new ScenarioBaseline(50_000, 50_000, 50_000),
            TestBench.BesideTheRestOfItsSuite);
        var askedFor = new List<string>();

        var (exitCode, output, error) = TestBench.Run(
            ["bench", "test", "--json", "--baselines", path, "--pictures", folder.Path],
            clock =>
            [
                TestBench.FiftyMicrosecondTicks(
                    clock,
                    "test:one",
                    lastTickJson: () => FormattableString.Invariant($$"""{"picturesWritten":{{askedFor.Count}}}"""),
                    writePictures: askedFor.Add),
                TestBench.FiftyMicrosecondTicks(clock, "test:two", writePictures: askedFor.Add),
            ]);

        Assert.That(error, Is.Empty);
        using var report = JsonDocument.Parse(output);
        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.Zero);
            Assert.That(
                askedFor,
                Is.EqualTo(new[]
                {
                    Path.Combine(folder.Path, "test", "one"),
                    Path.Combine(folder.Path, "test", "two"),
                }));
            Assert.That(askedFor, Is.All.Matches<string>(Directory.Exists), "the folders are there to write in");
            Assert.That(
                report.RootElement.GetProperty("scenarios")[0]
                    .GetProperty("lastTick").GetProperty("picturesWritten").GetInt32(),
                Is.EqualTo(1));
        });
    }

    // Main creates the requested folder before measurement; atlas exporters receive their own folder in it.
    [Test]
    public void Bench_AskedForPicturesInAFolderThatIsNotThere_CreatesItBeforeWritingTheAtlas()
    {
        using var folder = BaselinesFolder.Create();
        var path = folder.FilePath(FileName);
        BaselineFile.ReadFrom(path)
            .Record(TestBench.Machine, "test:one", new ScenarioBaseline(50_000, 50_000, 50_000));
        var missing = Path.Combine(folder.Path, "pictures");
        var askedFor = new List<string>();

        var (exitCode, _, error) = TestBench.Run(
            ["bench", "test", "--baselines", path, "--pictures", missing],
            clock => [TestBench.FiftyMicrosecondTicks(clock, "test:one", writePictures: askedFor.Add)]);

        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.Zero, error);
            Assert.That(askedFor, Is.EqualTo(new[] { Path.Combine(missing, "test", "one") }));
            Assert.That(askedFor, Is.All.Matches<string>(Directory.Exists));
        });
    }

    // Against another build, each build measures the suite in a process of its own (BenchComparison), so two
    // passes would write their pictures over each other in the one folder with nothing to tell them apart.
    [Test]
    public void Bench_AgainstACommitTogetherWithPictures_ExitsTwo_AndMeasuresNothing()
    {
        using var folder = BaselinesFolder.Create();

        var (exitCode, output, error) = TestBench.Run(
            ["bench", "test", "--against", "HEAD~1", "--pictures", folder.Path],
            clock => [TestBench.FiftyMicrosecondTicks(clock, "test:one")]);

        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.EqualTo(UsageError));
            Assert.That(
                error,
                Does.Contain("econ bench --against HEAD~1")
                    .And.Contain("'--pictures'")
                    .And.Contain("Nothing was measured."));
            Assert.That(output, Is.Empty);
        });
    }

    // The one line --against adds to the verb itself: with it, nothing is measured in this process at all,
    // and what the run answers is the comparison's (BenchComparisonTests). What proves the branch is taken
    // is that the suite's own report, which the same command line without --against prints, is not there.
    // Slow because resolving the commit-ish runs git, which the fast tier starts no process for.
    [Test]
    [Category("Slow")]
    public void Bench_AgainstACommitTheRepositoryDoesNotKnow_MeasuresNothingInThisProcess_AndExitsTwo()
    {
        var clock = new FakeClock(default);
        using var output = new StringWriter();
        using var error = new StringWriter();

        var exitCode = Program.Run(
            ["bench", "test", "--against", "nosuchcommit-zzz"],
            output,
            error,
            clock,
            TestBench.Host,
            TestBench.FiftyMicrosecondTicks(clock, "test:one"));

        Assert.That(output.ToString(), Is.Empty);
        Assert.That(error.ToString(), Does.Contain("'nosuchcommit-zzz' is not a commit"));
        Assert.That(exitCode, Is.EqualTo(UsageError));
    }

    [Test]
    public void Bench_WithNoSuite_ExitsTwo_WithTheUsageLine_AndMeasuresNothing()
    {
        var clock = new FakeClock(default);
        using var output = new StringWriter();
        using var error = new StringWriter();

        var exitCode = Program.Run(
            ["bench"], output, error, clock, TestBench.Host, TestBench.FiftyMicrosecondTicks(clock, "test:one"));

        Assert.That(exitCode, Is.EqualTo(UsageError));
        Assert.That(
            error.ToString(),
            Is.EqualTo(
                UsageLine + error.NewLine + AgainstLine + error.NewLine + TheBaselineIsInformation
                + error.NewLine));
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
            TestBench.Host,
            TestBench.FiftyMicrosecondTicks(clock, "test:one"));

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
            static () => new BenchmarkHost(TestBench.Machine, TestBench.AllowedProcessors, "Economicon.Core"),
            TestBench.FiftyMicrosecondTicks(clock, "test:one"));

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
            TestBench.Host,
            TestBench.FiftyMicrosecondTicks(clock, "test:one"));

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
            TestBench.FiftyMicrosecondTicks(clock, "test:one"));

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
            TestBench.FiftyMicrosecondTicks(clock, "test:one"));

        Assert.That(exitCode, Is.EqualTo(UsageError));
        Assert.That(error.ToString(), Does.StartWith("Unknown suite 'nosuchsuite'. Suites: test"));
        Assert.That(output.ToString(), Is.Empty);
    }
}
