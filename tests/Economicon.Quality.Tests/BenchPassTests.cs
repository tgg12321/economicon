// SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics;
using Economicon.Cli;
using NUnit.Framework;

namespace Economicon.Quality.Tests;

/// <summary>
/// One pass of another build, run as its own process and read back from the report it printed. Driven against
/// a fixture econ this fixture builds, so every number and every way of failing is the test's own choice
/// (<see cref="FixtureEcon"/>).
/// </summary>
[Category("Slow")]
public class BenchPassTests
{
    /// <summary>
    /// A fixture run takes about 0.1 s on the owner's PC, and only a pass that ends by itself is given this
    /// timeout, so it costs nothing to be generous - and two seconds was not: a cold start of the runtime on
    /// CI's shared Windows runner outstayed it and failed
    /// <c>Measure_ABuildThatMeasuredNothing_...</c> with "did not finish its pass" instead of the reason the
    /// case was about (work/bench-ab/progress.md, T14). Thirty seconds is what the two fixtures that measure
    /// a real econ allow.
    /// </summary>
    private static readonly TimeSpan PassTimeout = ChildProcessTimeout.Of(TimeSpan.FromSeconds(30));

    /// <summary>
    /// What a run that never ends is given before it is stopped: long enough that it has written its process
    /// id and started the next one, which is what the test then looks at. That is two cold starts of the
    /// runtime, and one of them alone outstayed two seconds on CI's Windows runner, so the four seconds this
    /// began as left no margin. The two tests that use it wait it out, so it is the slow tier's cost.
    /// </summary>
    private static readonly TimeSpan BeforeAStuckPassIsStopped = ChildProcessTimeout.Of(TimeSpan.FromSeconds(10));

    private FixtureEcon _econ = null!;

    [OneTimeSetUp]
    public async Task BuildTheFixtureEcon() => _econ = await FixtureEcon.BuildAsync();

    [OneTimeTearDown]
    public void RemoveTheFixtureEcon() => _econ.Dispose();

    // No stored baseline of this machine takes any part in a comparison (questions.md, A2), and a pass is
    // the only thing in the mode that ever read one: it is given a baseline file nothing is at, so a machine
    // that has recorded none can still judge a slowdown and a baselines file that cannot be read cannot end
    // a comparison at exit 3, which is what a whole A/B run died of once (work/bench-ab/progress.md, T17).
    // The pass then fails its own missing-baseline check and exits 1, which Measure reads and does not obey
    // (A3): this run measured what it was asked for all the same.
    [Test]
    public void Measure_APass_IsGivenABaselineFileNothingIsAt_AndMeasuresAllTheSame()
    {
        var suite = _econ.Script("ok engine:diag-load=57600");

        var measured = new BenchPass(_econ.Econ, suite, PassTimeout).Measure();

        var asked = _econ.ArgumentsOf(suite);
        Assert.Multiple(() =>
        {
            Assert.That(measured.Keys, Does.Contain("engine:diag-load"));
            Assert.That(asked, Has.Length.EqualTo(5));
            Assert.That(asked[..4], Is.EqualTo(new[] { "bench", suite, "--json", "--baselines" }));

            // Rooted, so what the pass reads as baselines does not depend on the folder econ was run in,
            // which is the folder a pass inherits.
            Assert.That(Path.IsPathFullyQualified(asked[4]), Is.True, asked[4]);
            Assert.That(File.Exists(asked[4]), Is.False, $"a pass would read '{asked[4]}' as baselines");
            Assert.That(Directory.Exists(asked[4]), Is.False, $"a pass would end at exit 3 on '{asked[4]}'");
        });
    }

    /// <summary>
    /// Every pass is asked to measure the whole suite in the process it is started in. A comparison is a
    /// ratio between two builds, and the base build may be of a commit from before a suite's scenarios were
    /// measured in children of their own: a pass of this build per scenario against a pass of that one in
    /// one process would carry the difference between the two ways into every ratio. It is asked for in the
    /// environment and not on the command line, so a build that never reads it is asked nothing it would
    /// refuse (questions.md, A2).
    /// </summary>
    [Test]
    public void Measure_APass_IsAskedToMeasureTheWholeSuiteInOneProcess()
    {
        var suite = _econ.Script("ok engine:diag-load=57600");

        new BenchPass(_econ.Econ, suite, PassTimeout).Measure();

        Assert.Multiple(() =>
        {
            // The name the fixture reads, pinned to the one the engine sets: the fixture is another program
            // and cannot share the constant.
            Assert.That(BenchInOneProcess.Variable, Is.EqualTo("ECONOMICON_BENCH_IN_ONE_PROCESS"));
            Assert.That(_econ.InOneProcessAskedOf(suite), Is.EqualTo("1"));
            Assert.That(_econ.ArgumentsOf(suite), Has.No.Member("--for-a-suite-run"));
        });
    }

    // Every number of the report is answered with, not the median alone: the median is what a pair is made
    // of, and the rest is what the zero-byte rule and the scenario's own time budgets are read against
    // (ScenarioComparison). The fixture's 99th percentile and maximum are twice and three times its median
    // (FixtureEcon).
    [Test]
    public void Measure_AReportOfTwoScenarios_AnswersWhatItMeasuredForEachUnderItsName()
    {
        var suite = _econ.Script("ok engine:diag-load=57600 engine:tick=1200");

        var measured = new BenchPass(_econ.Econ, suite, PassTimeout).Measure();

        Assert.That(
            measured,
            Is.EquivalentTo(new Dictionary<string, ScenarioMeasurement>(StringComparer.Ordinal)
            {
                ["engine:diag-load"] = new(57_600, 115_200, 172_800, Hitches: 0, AllocatedBytes: 0),
                ["engine:tick"] = new(1_200, 2_400, 3_600, Hitches: 0, AllocatedBytes: 0),
            }));
    }

    // The bytes a build reported its ticks allocated come back with the times, because the exact zero-byte
    // rule still holds the build being judged in --against mode (goal.md, *Done when*, item 3).
    [Test]
    public void Measure_ABuildWhoseTicksAllocated_AnswersTheBytesItReported()
    {
        var suite = _econ.Script("allocating engine:diag-load=57600");

        var measured = new BenchPass(_econ.Econ, suite, PassTimeout).Measure();

        Assert.That(measured["engine:diag-load"].AllocatedBytes, Is.EqualTo(24));
    }

    // The pass is one process per run, so the n-th run reads the n-th line of the script: a comparison that
    // ran the same numbers every time would judge a spread that is not there.
    [Test]
    public void Measure_ThreeTimes_AnswersEachRunsOwnNumbers()
    {
        var suite = _econ.Script(
            "ok engine:diag-load=57600", "ok engine:diag-load=60100", "ok engine:diag-load=57500");
        var pass = new BenchPass(_econ.Econ, suite, PassTimeout);

        var runs = new[] { pass.Measure(), pass.Measure(), pass.Measure() };

        Assert.That(
            runs.Select(static run => run["engine:diag-load"].MedianNanoseconds),
            Is.EqualTo(new long[] { 57_600, 60_100, 57_500 }));
    }

    // The base build is older code held to its own budget, and every pass fails on the baseline no pass is
    // given, so a pass's own failure is never the comparison's verdict (work/bench-ab/questions.md, A3).
    [Test]
    public void Measure_ABuildWhoseOwnScenariosFailed_AnswersTheMediansItPrintedAllTheSame()
    {
        var suite = _econ.Script("failed engine:diag-load=72000");

        var measured = new BenchPass(_econ.Econ, suite, PassTimeout).Measure();

        Assert.That(
            measured,
            Is.EquivalentTo(new Dictionary<string, ScenarioMeasurement>(StringComparer.Ordinal)
            {
                ["engine:diag-load"] = new(72_000, 144_000, 216_000, Hitches: 0, AllocatedBytes: 0),
            }));
    }

    [TestCase("nothing", "printed no report on standard output")]
    [TestCase("not-json", "is not a report")]
    [TestCase("truncated engine:diag-load=57600", "is not a report")]
    [TestCase("exit 2", "it exited 2")]
    [TestCase("exit 3", "it exited 3")]
    [TestCase("ok engine:diag-load=57600 engine:diag-load=60100", "reported 'engine:diag-load' more than once")]
    [TestCase("print null", "no scenarios")]
    [TestCase("print {}", "no scenarios")]
    [TestCase("print {\"suite\":\"engine\",\"scenarios\":null}", "no scenarios")]
    [TestCase("print {\"scenarios\":[{\"medianNanoseconds\":57600}]}", "a scenario with no name")]
    [TestCase("print {\"scenarios\":[null]}", "a scenario with no name")]
    public void Measure_ABuildThatMeasuredNothing_ThrowsNamingTheBuildTheCommandLineAndTheReason(
        string run, string reason)
    {
        var suite = _econ.Script(run);

        Assert.That(
            () => new BenchPass(_econ.Econ, suite, PassTimeout).Measure(),
            Throws.InvalidOperationException
                .With.Message.Contains(_econ.Econ)
                .And.Message.Contains($"bench {suite} --json")
                .And.Message.Contains(reason));
    }

    [Test]
    public void Measure_ABuildThatMeasuredNothing_ThrowsCarryingWhatItPrintedOnBothStreams()
    {
        var suite = _econ.Script("not-json");

        Assert.That(
            () => new BenchPass(_econ.Econ, suite, PassTimeout).Measure(),
            Throws.InvalidOperationException
                .With.Message.Contains("standard output 'Fixture measured something, but this is not a report.")
                .And.Message.Contains("standard error 'Fixture also had something to say on standard error."));
    }

    [Test]
    public void Measure_ABuildThatNeverEnds_StopsItAndThrowsNamingTheBuildAndTheCommandLine()
    {
        var suite = _econ.Script("spin");

        Assert.That(
            () => new BenchPass(_econ.Econ, suite, BeforeAStuckPassIsStopped).Measure(),
            Throws.InvalidOperationException
                .With.Message.Contains(_econ.Econ)
                .And.Message.Contains($"bench {suite} --json")
                .And.Message.Contains("did not finish its pass"));

        Assert.That(() => _econ.IsRunning(suite), Is.False.After(5).Seconds.PollEvery(100).MilliSeconds);
    }

    // The contract of BenchPass.Stop, both halves of it: on Windows a stuck pass takes what it started with
    // it, and on Unix it does not, because the runtime's tree kill signals the process group econ's own shell
    // is in (work/bench-ab/questions.md, A7). Making Unix stop it too is a change worth noticing, so this
    // test is where it would be noticed; whatever is left running is stopped by FixtureEcon.Dispose.
    [Test]
    public void Measure_ABuildThatNeverEndsAfterStartingAnother_StopsTheOneItStartedOnWindows()
    {
        var started = _econ.Script("spin");
        var suite = _econ.Script($"spin {started}");

        Assert.That(
            () => new BenchPass(_econ.Econ, suite, BeforeAStuckPassIsStopped).Measure(),
            Throws.InvalidOperationException);

        Assert.That(
            _econ.ProcessIdFile(started),
            Does.Exist,
            "The stuck pass did not start the next one before it was stopped.");
        Assert.That(
            () => _econ.IsRunning(started),
            Is.EqualTo(!OperatingSystem.IsWindows()).After(5).Seconds.PollEvery(100).MilliSeconds);
    }

    // A pass is started by econ's own ChildProcess and not by a test's RunningCommand, so on Unix nothing ends
    // it when the test host is killed under it: one spun for 2.7 hours. The run watches its host itself, and
    // another run stands in for the host here, because the one this test runs in cannot be killed.
    [Test]
    public void ARunThatNeverEnds_WhoseTestHostIsKilled_EndsItself()
    {
        var host = _econ.Script("spin");
        var suite = _econ.Script("spin");
        var hostRun = Spinning(host);
        File.Copy(_econ.ProcessIdFile(host), _econ.HostFile(suite), overwrite: true);
        using var run = Spinning(suite);
        Assert.That(_econ.IsRunning(suite), Is.True);

        hostRun.Dispose();

        Assert.That(() => _econ.IsRunning(suite), Is.False.After(20).Seconds.PollEvery(100).MilliSeconds);
    }

    private RunningCommand Spinning(string suite)
    {
        var run = RunningCommand.Start(
            AppContext.BaseDirectory, "dotnet", [_econ.Econ, "bench", suite, "--json", "--baselines", "none"]);
        Assert.That(
            () => File.Exists(_econ.ProcessIdFile(suite)),
            Is.True.After((int)PassTimeout.TotalMilliseconds).MilliSeconds.PollEvery(50).MilliSeconds);
        return run;
    }

    // What stands between FixtureEcon.Dispose and the owner's own processes: an id a stopped run left behind
    // can have been given to something else by then, and during a gate run most of what starts is dotnet too.
    // This test host is a running dotnet with an id and a start time of its own, so naming it with any other
    // start time is exactly that case.
    [Test]
    public void IsRunning_AProcessIdFileNamingARunningProcessThatStartedAtAnotherTime_IsFalse()
    {
        var suite = _econ.Script("nothing");
        File.WriteAllText(_econ.ProcessIdFile(suite), FormattableString.Invariant($"{Environment.ProcessId} 1"));

        Assert.That(_econ.IsRunning(suite), Is.False);
    }

    // How far the match reaches, which the test above cannot say: a start time of year 1 is false for any
    // tolerance short of two thousand years, so it catches the check being deleted and not its being widened.
    // Seconds either way is another process that was given the id, and this host is the case that matters -
    // FixtureEcon.Dispose would kill it. The other direction, that a reading a fraction of a millisecond out
    // is still the run, cannot be pinned by naming this host: a tolerance that admits it admits this process,
    // and the teardown then stops the test run. It is held on Linux instead, where the disagreement is real,
    // by Measure_ABuildThatNeverEndsAfterStartingAnother_... above
    // (FixtureEcon.StartTimesAgreeWithin, work/bench-ab/progress.md, T14).
    [TestCase(3)]
    [TestCase(-3)]
    public void IsRunning_AProcessIdFileNamingARunningProcessThatStartedThatManySecondsOff_IsFalse(int secondsOff)
    {
        var suite = _econ.Script("nothing");
        using var host = Process.GetCurrentProcess();
        File.WriteAllText(
            _econ.ProcessIdFile(suite),
            FormattableString.Invariant($"{Environment.ProcessId} {host.StartTime.AddSeconds(secondsOff).Ticks}"));

        Assert.That(_econ.IsRunning(suite), Is.False);
    }
}
