// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Economicon.Core;
using NUnit.Framework;

namespace Economicon.Cli.Tests;

/// <summary>
/// `econ bench &lt;suite&gt; --record`: a baseline is the median of five runs, each run a new process
/// (work/m1-measurement/progress.md, T1 and T17; questions.md, A8), so a recording run stores its numbers
/// beside the baselines and the fifth writes the baseline. The tests parse the file of runs themselves, so
/// its format is held by a test and not by a golden file, and they measure on the rig of
/// <see cref="TestBench"/>, whose every number is the same on every machine (A4).
/// </summary>
// Apart from the fixtures that run in parallel: the byte count of a measured tick is exact only where no
// other thread runs beside it (work/m1-measurement/progress.md, T2).
[NonParallelizable]
public class BenchRecordTests
{
    // Design section 9: 0 ok, 1 a scenario failed, 2 a usage error, 3 an engine error.
    private const int ScenarioFailed = 1;
    private const int UsageError = 2;
    private const int EngineError = 3;

    private const string FileName = "baselines.jsonl";

    private const string RunsFileName = "baselines.recording.jsonl";

    private static readonly Machine AnotherMachine = new("Fake CPU 2 GHz", "arm64", "macos", 8);

    // The numbers every scenario of TestBench.FiftyMicrosecondTicks measures.
    private static readonly ScenarioBaseline FiftyMicroseconds = new(50_000, 50_000, 50_000);

    // What ThreeNumbersApart measures: a median, a 99th percentile and a maximum no two of which are equal,
    // so a run stored with two of them swapped cannot pass.
    private static readonly ScenarioBaseline NumbersApart = new(10_000, 50_000, 100_000);

    /// <summary>
    /// 98 measured ticks of 10 microseconds, one of 50 and one of 100: the median is 10,000 ns, the 99th
    /// percentile 50,000 ns and the maximum 100,000 ns.
    /// </summary>
    private static BenchmarkScenario ThreeNumbersApart(FakeClock clock, string name) =>
        TestBench.ScenarioOf(clock, name, static tick => tick switch
        {
            TestBench.LastTick => 100,
            TestBench.LastTick - 1 => 50,
            _ => 10,
        });

    [Test]
    public void Record_AScenarioWhoseBaselineIsMissing_StoresItsNumbersAsOneRunOfFive_AndWritesNoBaseline()
    {
        using var folder = BaselinesFolder.Create();
        var path = folder.FilePath(FileName);
        var clock = new FakeClock(default);
        using var output = new StringWriter();
        using var error = new StringWriter();

        var exitCode = Program.Run(
            ["bench", "test", "--record", "--baselines", path],
            output,
            error,
            clock,
            TestBench.Host,
            ThreeNumbersApart(clock, "test:one"));

        // The run is stored with each of its three numbers in its own field, but nothing yet says whether the
        // scenario got slower: its baseline is still missing, so the pass fails as a plain run's does.
        Assert.That(exitCode, Is.EqualTo(ScenarioFailed));
        Assert.That(path, Does.Not.Exist);

        // The run says what became of it, and not the plain run's advice to go and record it.
        Assert.That(output.ToString(), Does.Contain("recorded run 1 of 5")
            .And.Contain("this run was not judged against a baseline")
            .And.Not.Contain("Record it on a quiet machine"));
        Assert.That(RunsIn(folder), Is.EqualTo(new[] { (TestBench.Machine, "test:one", NumbersApart) }));
    }

    [Test]
    public void Record_TheFifthRunOfAScenario_WritesTheMedianOfTheFiveRunsNumbersAsItsBaseline_AndDropsTheRuns()
    {
        using var folder = BaselinesFolder.Create();
        var path = folder.FilePath(FileName);
        var stranger = (AnotherMachine, "test:one", new ScenarioBaseline(1, 2, 3));

        // Four runs of test:one, each of the three numbers in a different order, so a baseline taken from one
        // run or from the three numbers of one run cannot pass: with the measured 50,000 ns run the median of
        // the five medians is 50,000, of the five 99th percentiles 13,000, and of the five maxima 3,000.
        WriteRuns(
            folder,
            measuredUnder: null,
            (TestBench.Machine, "test:one", new ScenarioBaseline(30_000, 11_000, 1_000)),
            (TestBench.Machine, "test:one", new ScenarioBaseline(70_000, 12_000, 2_000)),
            stranger,
            (TestBench.Machine, "test:one", new ScenarioBaseline(10_000, 13_000, 4_000)),
            (TestBench.Machine, "test:one", new ScenarioBaseline(90_000, 14_000, 3_000)));
        var clock = new FakeClock(default);
        using var output = new StringWriter();
        using var error = new StringWriter();

        var exitCode = Program.Run(
            ["bench", "test", "--baselines", path, "--record"],
            output,
            error,
            clock,
            TestBench.Host,
            TestBench.FiftyMicrosecondTicks(clock, "test:one"));

        Assert.That(exitCode, Is.EqualTo(ScenarioFailed));
        Assert.That(output.ToString(), Does.Contain(
            "recorded the baseline of test:one from 5 runs: median 50000 ns, 99th percentile 13000 ns, "
            + "maximum 3000 ns. This run was not judged against it.")
            .And.Not.Contain("the baseline for this machine is missing"));
        Assert.That(
            BaselineFile.ReadFrom(path).Of(TestBench.Machine, "test:one"),
            Is.EqualTo(new ScenarioBaseline(50_000, 13_000, 3_000)));

        // The five runs it combined are gone and the run of another machine is as it was.
        Assert.That(RunsIn(folder), Is.EqualTo(new[] { stranger }));
    }

    [Test]
    public void Record_OnceTheBaselineIsWritten_APlainRunIsComparedWithIt_AndExitsZero()
    {
        using var folder = BaselinesFolder.Create();
        var path = folder.FilePath(FileName);
        WriteRuns(
            folder, measuredUnder: null,
            Enumerable.Repeat((TestBench.Machine, "test:one", FiftyMicroseconds), 4).ToArray());
        var clock = new FakeClock(default);
        using var recording = new StringWriter();
        using var output = new StringWriter();
        using var error = new StringWriter();

        Program.Run(
            ["bench", "test", "--record", "--baselines", path],
            recording,
            error,
            clock,
            TestBench.Host,
            TestBench.FiftyMicrosecondTicks(clock, "test:one"));
        var exitCode = Program.Run(
            ["bench", "test", "--baselines", path],
            output,
            error,
            clock,
            TestBench.Host,
            TestBench.FiftyMicrosecondTicks(clock, "test:one"));

        Assert.That(exitCode, Is.Zero);
        Assert.That(output.ToString(), Does.Contain("ok      test:one: median 50000 ns"));
        Assert.That(output.ToString(), Does.Not.Contain("recorded"));

        // Nothing is being recorded any more, so the file of runs is gone and not left standing empty.
        Assert.That(folder.FilePath(RunsFileName), Does.Not.Exist);
    }

    [Test]
    public void Record_ASuiteWhereOneScenarioHasABaselineAndAnotherDoesNot_RecordsTheMissingOneAlone()
    {
        using var folder = BaselinesFolder.Create();
        var path = folder.FilePath(FileName);
        var baselines = BaselineFile.ReadFrom(path);
        baselines.Record(TestBench.Machine, "test:one", FiftyMicroseconds);
        baselines.Record(AnotherMachine, "test:two", FiftyMicroseconds);
        var asStored = File.ReadAllBytes(path);
        var clock = new FakeClock(default);
        using var output = new StringWriter();
        using var error = new StringWriter();

        var exitCode = Program.Run(
            ["bench", "test", "--record", "--baselines", path],
            output,
            error,
            clock,
            TestBench.Host,
            TestBench.FiftyMicrosecondTicks(clock, "test:one"),
            TestBench.FiftyMicrosecondTicks(clock, "test:two"));

        Assert.That(exitCode, Is.EqualTo(ScenarioFailed));
        Assert.That(RunsIn(folder), Is.EqualTo(new[] { (TestBench.Machine, "test:two", FiftyMicroseconds) }));

        // The entry test:one already had, and the one another machine has for test:two, are untouched.
        Assert.That(File.ReadAllBytes(path), Is.EqualTo(asStored));
    }

    [Test]
    public void Record_ASuiteWhoseEveryScenarioAlreadyHasABaseline_ChangesNoFile_ExitsTwo_NamingTheEntries()
    {
        using var folder = BaselinesFolder.Create();
        var path = folder.FilePath(FileName);
        var baselines = BaselineFile.ReadFrom(path);
        baselines.Record(TestBench.Machine, "test:one", FiftyMicroseconds);
        baselines.Record(TestBench.Machine, "test:two", FiftyMicroseconds);
        var asStored = File.ReadAllBytes(path);
        var clock = new FakeClock(default);
        using var output = new StringWriter();
        using var error = new StringWriter();

        var exitCode = Program.Run(
            ["bench", "test", "--record", "--baselines", path],
            output,
            error,
            clock,
            TestBench.Host,
            TestBench.FiftyMicrosecondTicks(clock, "test:one"),
            TestBench.FiftyMicrosecondTicks(clock, "test:two"));

        Assert.That(exitCode, Is.EqualTo(UsageError));
        Assert.That(error.ToString(), Does.Contain(TestBench.Machine.ToString())
            .And.Contain("test:one").And.Contain("test:two").And.Contain("Nothing was measured"));
        Assert.That(File.ReadAllBytes(path), Is.EqualTo(asStored));
        Assert.That(folder.FilePath(RunsFileName), Does.Not.Exist);
        Assert.That(output.ToString(), Is.Empty);

        // Nothing read the clock, so no tick ran: the fake clock's first reading is still its first.
        Assert.That(clock.GetTimestamp(), Is.Zero);
    }

    [Test]
    public void Record_ASuiteOfTwoScenariosNeitherWithABaseline_StoresARunOfEachUnderItsOwnName()
    {
        using var folder = BaselinesFolder.Create();
        var path = folder.FilePath(FileName);
        var clock = new FakeClock(default);
        using var output = new StringWriter();
        using var error = new StringWriter();

        var exitCode = Program.Run(
            ["bench", "test", "--record", "--baselines", path],
            output,
            error,
            clock,
            TestBench.Host,
            ThreeNumbersApart(clock, "test:one"),
            TestBench.FiftyMicrosecondTicks(clock, "test:two"));

        Assert.That(exitCode, Is.EqualTo(ScenarioFailed));
        Assert.That(RunsIn(folder), Is.EqualTo(new[]
        {
            (TestBench.Machine, "test:one", NumbersApart),
            (TestBench.Machine, "test:two", FiftyMicroseconds),
        }));
        Assert.That(path, Does.Not.Exist);
    }

    // The scenarios of a suite are recorded apart: one reaching its fifth run neither writes the other's
    // baseline nor counts, drops or keeps back the other's runs.
    [Test]
    public void Record_AScenarioAtItsFifthRunBesideAnotherStillBeingRecorded_WritesItsBaselineAlone()
    {
        using var folder = BaselinesFolder.Create();
        var path = folder.FilePath(FileName);
        var twoRunsOfTestTwo = new ScenarioBaseline(20_000, 20_000, 20_000);
        WriteRuns(
            folder,
            measuredUnder: null,
            (TestBench.Machine, "test:one", FiftyMicroseconds),
            (TestBench.Machine, "test:two", twoRunsOfTestTwo),
            (TestBench.Machine, "test:one", FiftyMicroseconds),
            (TestBench.Machine, "test:two", twoRunsOfTestTwo),
            (TestBench.Machine, "test:one", FiftyMicroseconds),
            (TestBench.Machine, "test:one", FiftyMicroseconds));
        var clock = new FakeClock(default);
        using var output = new StringWriter();
        using var error = new StringWriter();

        var exitCode = Program.Run(
            ["bench", "test", "--record", "--baselines", path],
            output,
            error,
            clock,
            TestBench.Host,
            TestBench.FiftyMicrosecondTicks(clock, "test:one"),
            ThreeNumbersApart(clock, "test:two"));

        Assert.That(exitCode, Is.EqualTo(ScenarioFailed));
        Assert.That(output.ToString(), Does.Contain("recorded the baseline of test:one from 5 runs")
            .And.Contain("recorded run 3 of 5 of the baseline of test:two"));

        // Only test:one's baseline is stored, and test:two keeps its own three runs, test:one's five gone.
        var baselines = BaselineFile.ReadFrom(path);
        Assert.That(
            baselines.Of(TestBench.Machine, "test:one"),
            Is.EqualTo(FiftyMicroseconds));
        Assert.That(baselines.Of(TestBench.Machine, "test:two"), Is.Null);
        Assert.That(RunsIn(folder), Is.EqualTo(new[]
        {
            (TestBench.Machine, "test:two", twoRunsOfTestTwo),
            (TestBench.Machine, "test:two", twoRunsOfTestTwo),
            (TestBench.Machine, "test:two", NumbersApart),
        }));
    }

    // The other side of the same identity: a pass that was asked to measure the whole suite in one process is
    // the one pass whose rows are stored and looked up under that shape, so the runs already stored under it
    // are the runs it counts and the baseline it writes is stored under it too (T11).
    [Test]
    public void Record_ASuiteAskedToShareOneProcess_CountsTheRunsStoredBesideTheRestOfItsSuite()
    {
        using var folder = BaselinesFolder.Create();
        var path = folder.FilePath(FileName);
        WriteRuns(
            folder, TestBench.BesideTheRestOfItsSuite,
            Enumerable.Repeat((TestBench.Machine, "test:one", FiftyMicroseconds), 4).ToArray());
        var clock = new FakeClock(default);
        using var output = new StringWriter();
        using var error = new StringWriter();

        var exitCode = BenchCommand.Run(
            ["test", "--record", "--baselines", path],
            output,
            error,
            clock,
            TestBench.Host,
            [
                TestBench.FiftyMicrosecondTicks(clock, "test:one"),
                TestBench.FiftyMicrosecondTicks(clock, "test:two"),
            ],
            childLaunch: null,
            askedForOneProcess: true);

        var baselines = BaselineFile.ReadFrom(path);
        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.EqualTo(ScenarioFailed), error.ToString());
            Assert.That(
                output.ToString(), Does.Contain("recorded the baseline of test:one from 5 runs"));
            Assert.That(
                baselines.Of(TestBench.Machine, "test:one", TestBench.BesideTheRestOfItsSuite),
                Is.EqualTo(FiftyMicroseconds));

            // Nothing of it under the plain identity, which is the one the committed rows are stored under.
            Assert.That(baselines.Of(TestBench.Machine, "test:one"), Is.Null);
        });
    }

    [Test]
    public void Record_AScenarioOverItsOwnBudget_StoresNoRun_AndSaysWhatItMustBeFirst()
    {
        using var folder = BaselinesFolder.Create();
        var path = folder.FilePath(FileName);
        var clock = new FakeClock(default);
        using var output = new StringWriter();
        using var error = new StringWriter();

        var exitCode = Program.Run(
            ["bench", "test", "--record", "--baselines", path],
            output,
            error,
            clock,
            TestBench.Host,
            TestBench.ScenarioOf(clock, "test:slow", static _ => 3_000));

        Assert.That(exitCode, Is.EqualTo(ScenarioFailed));
        Assert.That(output.ToString(), Does.Contain("not recorded: test:slow").And.Not.Contain("recorded run"));
        Assert.That(folder.FilePath(RunsFileName), Does.Not.Exist);
        Assert.That(path, Does.Not.Exist);
    }

    [Test]
    public void Record_AScenarioThatAllocates_StoresNoRun()
    {
        using var folder = BaselinesFolder.Create();
        var path = folder.FilePath(FileName);
        object? kept = null;
        var clock = new FakeClock(default);
        var scenario = new BenchmarkScenario(
            "test:litter", TestBench.WarmUpTicks, TestBench.MeasuredTicks, TestBench.Budget, _ => tick =>
            {
                if (tick == TestBench.LastTick)
                {
                    kept = new object();
                }
            });
        using var output = new StringWriter();
        using var error = new StringWriter();

        var exitCode = Program.Run(
            ["bench", "test", "--record", "--baselines", path], output, error, clock, TestBench.Host, scenario);

        Assert.That(kept, Is.Not.Null);
        Assert.That(exitCode, Is.EqualTo(ScenarioFailed));
        Assert.That(output.ToString(), Does.Contain("not recorded: test:litter"));
        Assert.That(folder.FilePath(RunsFileName), Does.Not.Exist);
    }

    [Test]
    public void Record_AFileOfRunsThatCannotBeRead_ExitsThree_NamingTheFileAndTheLine_AndMeasuresNothing()
    {
        using var folder = BaselinesFolder.Create();
        var path = folder.FilePath(FileName);
        var runsPath = folder.FilePath(RunsFileName);
        const string NotARun = "{\"scenario\":\"test:one\"}\n";
        File.WriteAllText(runsPath, NotARun);
        var clock = new FakeClock(default);
        using var output = new StringWriter();
        using var error = new StringWriter();

        var exitCode = Program.Run(
            ["bench", "test", "--record", "--baselines", path],
            output,
            error,
            clock,
            TestBench.Host,
            TestBench.FiftyMicrosecondTicks(clock, "test:one"));

        Assert.That(exitCode, Is.EqualTo(EngineError));
        Assert.That(error.ToString(), Does.StartWith($"Cannot read '{runsPath}' as baselines: line 1 is not a baseline"));
        Assert.That(output.ToString(), Is.Empty);
        Assert.That(File.ReadAllText(runsPath), Is.EqualTo(NotARun));
        Assert.That(clock.GetTimestamp(), Is.Zero);
    }

    [Test]
    public void RecordJson_ASuiteOfAScenarioBeingRecordedAndOneWithABaseline_PrintsWhatItStoredForEach()
    {
        using var folder = BaselinesFolder.Create();
        var path = folder.FilePath(FileName);
        BaselineFile.ReadFrom(path).Record(TestBench.Machine, "test:two", FiftyMicroseconds);
        WriteRuns(
            folder, measuredUnder: null,
            Enumerable.Repeat((TestBench.Machine, "test:one", FiftyMicroseconds), 4).ToArray());
        var clock = new FakeClock(default);
        using var output = new StringWriter();
        using var error = new StringWriter();

        var exitCode = Program.Run(
            ["bench", "test", "--record", "--json", "--baselines", path],
            output,
            error,
            clock,
            TestBench.Host,
            TestBench.FiftyMicrosecondTicks(clock, "test:one"),
            TestBench.FiftyMicrosecondTicks(clock, "test:two"));

        using var report = JsonDocument.Parse(output.ToString());
        var scenarios = report.RootElement.GetProperty("scenarios");
        var recorded = scenarios[0].GetProperty("recorded");
        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.EqualTo(ScenarioFailed));
            Assert.That(scenarios[0].GetProperty("scenario").GetString(), Is.EqualTo("test:one"));
            Assert.That(recorded.GetProperty("run").GetInt32(), Is.EqualTo(5));
            Assert.That(recorded.GetProperty("ofRuns").GetInt32(), Is.EqualTo(5));
            Assert.That(recorded.GetProperty("baseline").GetProperty("medianNanoseconds").GetInt64(), Is.EqualTo(50_000));
            Assert.That(recorded.GetProperty("baseline").GetProperty("percentile99Nanoseconds").GetInt64(), Is.EqualTo(50_000));
            Assert.That(recorded.GetProperty("baseline").GetProperty("maximumNanoseconds").GetInt64(), Is.EqualTo(50_000));

            // The scenario that already had a baseline was not recorded: it was compared with the stored one.
            Assert.That(scenarios[1].GetProperty("scenario").GetString(), Is.EqualTo("test:two"));
            Assert.That(scenarios[1].GetProperty("recorded").ValueKind, Is.EqualTo(JsonValueKind.Null));
            Assert.That(scenarios[1].GetProperty("passes").GetBoolean(), Is.True);
        });
    }

    // The format of the file of runs, written by the test: the fields of a baseline entry, one JSON object per
    // line, and a line per run, so one machine and scenario may hold several.
    /// <summary>
    /// Writes the runs already stored towards a baseline. <paramref name="measuredUnder"/> is the shape the
    /// pass that will read them is measured under: none for every pass these tests run, whose scenarios are
    /// handed in by code and so keep the plain identity, and
    /// <see cref="TestBench.BesideTheRestOfItsSuite"/> for a pass that was asked to share one process (T11).
    /// </summary>
    private static void WriteRuns(
        BaselinesFolder folder, string? measuredUnder,
        params (Machine Machine, string Scenario, ScenarioBaseline Run)[] runs)
    {
        var lines = runs.Select(run =>
            $"{{\"scenario\":\"{run.Scenario}\",\"cpu\":\"{run.Machine.Cpu}\","
            + $"\"architecture\":\"{run.Machine.Architecture}\",\"os\":\"{run.Machine.Os}\","
            + $"\"logicalProcessors\":{run.Machine.LogicalProcessors},"
            + $"\"medianNanoseconds\":{run.Run.MedianNanoseconds},"
            + $"\"percentile99Nanoseconds\":{run.Run.Percentile99Nanoseconds},"
            + $"\"maximumNanoseconds\":{run.Run.MaximumNanoseconds}"
            + (measuredUnder is null ? "}" : $",\"measuredUnder\":\"{measuredUnder}\"}}"));
        File.WriteAllText(folder.FilePath(RunsFileName), string.Join('\n', lines) + "\n");
    }

    private static (Machine Machine, string Scenario, ScenarioBaseline Run)[] RunsIn(BaselinesFolder folder)
    {
        var path = folder.FilePath(RunsFileName);
        if (!File.Exists(path))
        {
            return [];
        }

        return File.ReadAllLines(path).Select(line =>
        {
            using var run = JsonDocument.Parse(line);
            var fields = run.RootElement;
            return (
                new Machine(
                    fields.GetProperty("cpu").GetString()!,
                    fields.GetProperty("architecture").GetString()!,
                    fields.GetProperty("os").GetString()!,
                    fields.GetProperty("logicalProcessors").GetInt32()),
                fields.GetProperty("scenario").GetString()!,
                new ScenarioBaseline(
                    fields.GetProperty("medianNanoseconds").GetInt64(),
                    fields.GetProperty("percentile99Nanoseconds").GetInt64(),
                    fields.GetProperty("maximumNanoseconds").GetInt64()));
        }).ToArray();
    }
}
