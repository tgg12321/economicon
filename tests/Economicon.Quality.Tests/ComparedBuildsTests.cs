// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Economicon.Cli;
using Economicon.Core;
using NUnit.Framework;
using TestMod;

namespace Economicon.Quality.Tests;

/// <summary>
/// `econ bench &lt;suite&gt; --against &lt;commit&gt;` end to end: two builds measured alternately in processes
/// of their own, judged on the median of the pairs' ratios, and reported. Driven against two fixture builds
/// and no git (<see cref="FixtureEcon"/>), so every number of both builds is the test's own choice and the
/// comparison is the only thing under test.
/// </summary>
[Category("Slow")]
public class ComparedBuildsTests
{
    // Design section 9: 0 ok, 1 a scenario failed, 2 a usage error, 3 an engine error.
    private const int ScenarioFailed = 1;
    private const int EngineError = 3;

    /// <summary>The sha the comparison is told its base build is of, as a report names it.</summary>
    private const string Sha = "09c406dac6a9b4f9a75d3238385d4f5641f796b2";

    private const int Seed = 4242;

    /// <summary>
    /// The fewest pairs a comparison can be judged from, which is what these tests run: every pair of a
    /// fixture build measures the same numbers, so more pairs would only cost more processes.
    /// </summary>
    private static readonly int Pairs = PairedComparison.LeastPairs;

    /// <summary>A fixture pass takes about 0.1 s; thirty seconds means something is stuck.</summary>
    private static readonly TimeSpan PassTimeout = ChildProcessTimeout.Of(TimeSpan.FromSeconds(30));

    private static readonly Machine TheMachine = new("Fixture CPU", "x64", "windows", 4);

    /// <summary>The stand-in mod's own scenario, declared by the mod (<see cref="WorkshopBenchmark"/>).</summary>
    private const string Workshop = "testmod:workshop";

    /// <summary>
    /// A second scenario in the mod's suite, standing in for one a mod with two would have, as
    /// TestModBenchTests' does: only its name and its budget reach a comparison, because both builds measure
    /// in processes of their own.
    /// </summary>
    private const string OtherOfTheModsSuite = "testmod:other";

    /// <summary>The processors the fixture's runs were allowed to use, as a report prints them.</summary>
    private const string TheProcessors = "0-3 (mask 0xF)";

    /// <summary>
    /// What a comparison says it judges against: the base build, and no stored baseline at all
    /// (work/bench-ab/questions.md, A2). The words are kept here and not read from the report's own
    /// constant, so that editing the sentence the report prints turns this test red - which is the whole
    /// protection, and how <c>BenchCommandTests</c> holds the plain mode's opposite sentence.
    /// </summary>
    private const string NoStoredBaselineIsRead =
        "no stored baseline is read in this mode: the base build is what this one is judged against";

    /// <summary>
    /// What a comparison says it makes of the judged build's own numbers, since the owner's answer to Q3
    /// (work/bench-ab/questions.md): the zero-byte rule fails a comparison and the time budgets are
    /// reported. Kept here as words, as <see cref="NoStoredBaselineIsRead"/> is and for the same reason.
    /// </summary>
    private const string WhatTheJudgedBuildsOwnNumbersAreHeldTo =
        "this build's own runs are still held to the zero-byte rule; their times are reported against each "
        + "scenario's budget and do not fail a comparison";

    /// <summary>
    /// The line a comparison prints above a time budget one of the judged build's runs broke, which says
    /// that it is reported and fails nothing.
    /// </summary>
    private const string ReportedNotFailedOn =
        "over its own budget, which this mode reports and does not fail on:";

    /// <summary>
    /// A budget wide enough that only a test that means to break it does: a fixture build reports tens of
    /// microseconds, and its 99th percentile and maximum are twice and three times its median
    /// (<see cref="FixtureEcon"/>).
    /// </summary>
    private static readonly TickBudget NothingHereReaches = new(
        Median: TimeSpan.FromMilliseconds(1),
        Percentile99: TimeSpan.FromMilliseconds(2),
        Maximum: TimeSpan.FromMilliseconds(10));

    private FixtureEcon _base = null!;
    private FixtureEcon _head = null!;

    [OneTimeSetUp]
    public async Task BuildTheTwoFixtureBuilds()
    {
        var builds = await Task.WhenAll(FixtureEcon.BuildAsync(), FixtureEcon.BuildAsync());
        (_base, _head) = (builds[0], builds[1]);
    }

    [OneTimeTearDown]
    public void RemoveTheTwoFixtureBuilds()
    {
        _base.Dispose();
        _head.Dispose();
    }

    [Test]
    public void TwoBuildsThatMeasureTheSame_AreReportedAtARatioOfOne_AndExitZero()
    {
        var suite = Scripts(["ok engine:diag-load=50000"], ["ok engine:diag-load=50000"]);
        using var output = new StringWriter();
        using var error = new StringWriter();

        var exitCode = Comparison(suite).Run(output, error, json: false);

        Assert.That(error.ToString(), Is.Empty);
        Assert.That(
            output.ToString(),
            Does.Contain($"econ bench {suite} --against {Sha} on Fixture CPU, x64, windows, 4 logical processors")
                .And.Contain($"seed {Seed}")
                .And.Contain(PairedComparison.Test)
                .And.Contain("tolerance 5 %")
                // Both halves of what an --against run says it judges on. The first was true of every
                // pass since T17 but pinned by nothing, so its opposite could be printed and the gate stay
                // green (adversary round 2, finding 2).
                .And.Contain(NoStoredBaselineIsRead)
                .And.Contain(WhatTheJudgedBuildsOwnNumbersAreHeldTo)
                // A scenario that passed carries the judged build's own four numbers too, which here are
                // one run's because every run measured the same (FixtureEcon: twice and three times the
                // median, no hitch, no byte).
                .And.Contain(
                    "ok      engine:diag-load: ratio 1.000, interval 1.000 to 1.000 at 968 per mille, "
                    + $"base median 50000 ns, head median 50000 ns, {Pairs} pairs; this build at worst: "
                    + "99th percentile 100000 ns, maximum 150000 ns, hitches 0, bytes 0")
                .And.Contain($"processors this run may use: {TheProcessors}")
                .And.Contain("base build: built for this run")
                .And.Contain("1 scenario: 1 passed, 0 failed."));
        Assert.That(exitCode, Is.Zero);
    }

    // Outcome 2's deliberate slowdown, as a fixture: a head build a fifth slower than the base must fail.
    [Test]
    public void AHeadBuildAFifthSlowerThanTheBase_FailsTheScenarioSayingWhy_AndExitsOne()
    {
        var suite = Scripts(["ok engine:diag-load=50000"], ["ok engine:diag-load=60000"]);
        using var output = new StringWriter();
        using var error = new StringWriter();

        var exitCode = Comparison(suite).Run(output, error, json: false);

        Assert.That(
            output.ToString(),
            Does.Contain("FAILED  engine:diag-load: ratio 1.200, interval 1.200 to 1.200")
                .And.Contain($"the whole interval is above the 5 % tolerance, so this build is slower here than {Sha}")
                .And.Contain("1 scenario: 0 passed, 1 failed."));
        Assert.That(exitCode, Is.EqualTo(ScenarioFailed));
    }

    // A nightly comparison on a hosted runner says the same slowdown and fails nothing: speed is judged on the
    // owner's PC (the owner, 2026-12-27).
    [Test]
    public void ANightlyComparisonOfAHeadBuildAFifthSlower_NotesTheSlowdown_AndExitsZero()
    {
        var suite = Scripts(["ok engine:diag-load=50000"], ["ok engine:diag-load=60000"]);
        using var output = new StringWriter();
        using var error = new StringWriter();

        var exitCode = (Comparison(suite) with { Nightly = true }).Run(output, error, json: false);

        Assert.That(
            output.ToString(),
            Does.Contain("ok      engine:diag-load: ratio 1.200, interval 1.200 to 1.200")
                .And.Contain("note, fails nothing: the whole interval is above the 5 % tolerance")
                .And.Contain("1 scenario: 1 passed, 0 failed."));
        Assert.That(exitCode, Is.Zero);
    }

    // Each scenario is judged on its own pairs: one slower scenario fails the run and says which.
    [Test]
    public void OneOfTwoScenariosSlower_FailsOnlyThatOne_AndExitsOne()
    {
        var suite = Scripts(
            ["ok engine:diag-load=50000 engine:tick=1000"], ["ok engine:diag-load=50000 engine:tick=1200"]);
        using var output = new StringWriter();
        using var error = new StringWriter();

        var exitCode = Comparison(suite).Run(output, error, json: false);

        Assert.That(
            output.ToString(),
            Does.Contain("ok      engine:diag-load: ratio 1.000")
                .And.Contain("FAILED  engine:tick: ratio 1.200")
                .And.Contain("2 scenarios: 1 passed, 1 failed."));
        Assert.That(exitCode, Is.EqualTo(ScenarioFailed));
    }

    // The rule the verdict turns on, end to end: a run whose median and upper bound are both well over the
    // tolerance still passes, because the interval straddles it. Load that hits the judged build harder in
    // most pairs but not all looks exactly like this, and that is what the interval is for.
    [Test]
    public void AMedianOverTheToleranceWhoseIntervalStraddlesIt_IsReportedAsOk_AndExitsZero()
    {
        // Six pairs put the bounds at the fastest and the slowest and the median by nearest rank at the
        // third: the interval runs from 1.000 to 1.180 and the median is 1.120, so only the lower bound is
        // inside the 5 % tolerance. The script's six lines come round again for a second run of the same
        // comparison (FixtureEcon), so the text report and the json report are of the same six pairs.
        var suite = Scripts(
            ["ok engine:diag-load=50000"],
            [
                "ok engine:diag-load=50000",
                "ok engine:diag-load=51000",
                "ok engine:diag-load=56000",
                "ok engine:diag-load=57000",
                "ok engine:diag-load=58000",
                "ok engine:diag-load=59000",
            ]);
        using var output = new StringWriter();
        using var asJson = new StringWriter();
        using var error = new StringWriter();

        var exitCode = Comparison(suite).Run(output, error, json: false);
        var exitCodeAsJson = Comparison(suite).Run(asJson, error, json: true);

        Assert.That(error.ToString(), Is.Empty);
        Assert.That(
            output.ToString(),
            Does.Contain(
                    "ok      engine:diag-load: ratio 1.120, interval 1.000 to 1.180 at 968 per mille, "
                    + $"base median 50000 ns, head median 56000 ns, {Pairs} pairs")
                .And.Not.Contain("the whole interval is above the")
                .And.Contain("1 scenario: 1 passed, 0 failed."));

        using var report = JsonDocument.Parse(asJson.ToString());
        var scenario = report.RootElement.GetProperty("scenarios")[0];
        Assert.That(scenario.GetProperty("withinTheTolerance").GetBoolean(), Is.True);
        Assert.That(scenario.GetProperty("passes").GetBoolean(), Is.True);
        Assert.That(scenario.GetProperty("medianRatio").GetDouble(), Is.EqualTo(1.12).Within(1e-12));
        Assert.That(scenario.GetProperty("lowerBoundRatio").GetDouble(), Is.EqualTo(1.00).Within(1e-12));
        Assert.That(scenario.GetProperty("upperBoundRatio").GetDouble(), Is.EqualTo(1.18).Within(1e-12));
        Assert.That(report.RootElement.GetProperty("failed").GetInt32(), Is.Zero);
        Assert.That(exitCode, Is.Zero);
        Assert.That(exitCodeAsJson, Is.Zero);
    }

    [Test]
    public void AComparisonAskedForJson_PrintsOneObjectCarryingTheRatioTheIntervalTheTestThePairsAndTheSeed()
    {
        // A head that measures a different number in every pair, so the median ratio and the two ends of
        // the interval are three different numbers and no two of the three fields can stand in for another.
        // Sorted, the six ratios are 1.000 .. 1.050; the median by nearest rank is the third of them.
        var suite = Scripts(
            ["ok engine:diag-load=50000"],
            [
                "ok engine:diag-load=50000",
                "ok engine:diag-load=50500",
                "ok engine:diag-load=51000",
                "ok engine:diag-load=51500",
                "ok engine:diag-load=52000",
                "ok engine:diag-load=52500",
            ]);
        using var output = new StringWriter();
        using var error = new StringWriter();

        var exitCode = Comparison(suite).Run(output, error, json: true);

        Assert.That(error.ToString(), Is.Empty);

        // Parsing the whole of standard output: anything after the object, or a second one, is a JsonException.
        using var report = JsonDocument.Parse(output.ToString());
        var root = report.RootElement;
        Assert.That(root.GetProperty("suite").GetString(), Is.EqualTo(suite));
        Assert.That(root.GetProperty("baseCommit").GetString(), Is.EqualTo(Sha));
        Assert.That(root.GetProperty("baseBuiltNow").GetBoolean(), Is.True);
        Assert.That(root.GetProperty("test").GetString(), Is.EqualTo(PairedComparison.Test));
        Assert.That(root.GetProperty("tolerancePercent").GetInt32(), Is.EqualTo(PairedComparison.TolerancePercent));
        Assert.That(root.GetProperty("seed").GetInt32(), Is.EqualTo(Seed));
        Assert.That(root.GetProperty("passed").GetInt32(), Is.EqualTo(1));
        Assert.That(root.GetProperty("failed").GetInt32(), Is.Zero);
        Assert.That(Machine(root), Is.EqualTo(TheMachine));
        Assert.That(root.GetProperty("allowedProcessors").GetString(), Is.EqualTo(TheProcessors));

        var scenario = root.GetProperty("scenarios")[0];
        Assert.That(scenario.GetProperty("scenario").GetString(), Is.EqualTo("engine:diag-load"));
        Assert.That(scenario.GetProperty("passes").GetBoolean(), Is.True);
        Assert.That(scenario.GetProperty("withinTheTolerance").GetBoolean(), Is.True);
        Assert.That(scenario.GetProperty("withinItsOwnBudget").GetBoolean(), Is.True);
        Assert.That(scenario.GetProperty("brokenBudgets").GetArrayLength(), Is.Zero);
        Assert.That(scenario.GetProperty("allocatedNothing").GetBoolean(), Is.True);
        Assert.That(scenario.GetProperty("allocationFailures").GetArrayLength(), Is.Zero);
        Assert.That(scenario.GetProperty("pairs").GetInt32(), Is.EqualTo(Pairs));
        Assert.That(scenario.GetProperty("coveragePerMille").GetInt32(), Is.EqualTo(968));
        Assert.That(scenario.GetProperty("baseMedianNanoseconds").GetInt64(), Is.EqualTo(50_000));
        Assert.That(scenario.GetProperty("headMedianNanoseconds").GetInt64(), Is.EqualTo(51_000));
        Assert.That(scenario.GetProperty("medianRatio").GetDouble(), Is.EqualTo(1.02).Within(1e-12));
        Assert.That(scenario.GetProperty("lowerBoundRatio").GetDouble(), Is.EqualTo(1.00).Within(1e-12));
        Assert.That(scenario.GetProperty("upperBoundRatio").GetDouble(), Is.EqualTo(1.05).Within(1e-12));
        Assert.That(exitCode, Is.Zero);
    }

    // A child that never measured is an engine error naming the build and the pair it happened in, whatever
    // the other build did (work/bench-ab/questions.md, A3).
    [Test]
    public void ABuildThatMeasuredNothing_SaysSoAndExitsThree()
    {
        var suite = Scripts(["exit 2"], ["ok engine:diag-load=50000"]);
        using var output = new StringWriter();
        using var error = new StringWriter();

        var exitCode = Comparison(suite).Run(output, error, json: false);

        Assert.That(
            error.ToString(),
            Does.Contain($"The base build's pass in pair 1 of {Pairs}")
                .And.Contain("measured nothing")
                .And.Contain("it exited 2"));
        Assert.That(exitCode, Is.EqualTo(EngineError));
    }

    // A median of zero is a report a comparison cannot divide by, and it comes from another program: an
    // engine error about the measurement, not a mistake in this command line.
    [Test]
    public void APassThatReportedAMedianOfZero_SaysItCannotBeJudgedAndExitsThree()
    {
        var suite = Scripts(["ok engine:diag-load=0"], ["ok engine:diag-load=50000"]);
        using var output = new StringWriter();
        using var error = new StringWriter();

        var exitCode = Comparison(suite).Run(output, error, json: false);

        Assert.That(
            error.ToString(),
            Does.Contain("measured for 'engine:diag-load' cannot be judged")
                .And.Contain("Pair 1 measured 0 ns against 50000 ns"));
        Assert.That(exitCode, Is.EqualTo(EngineError));
    }

    // The owner's answer to Q3: in --against mode a run over the scenario's own time budget is reported and
    // does not fail the comparison, which is judged on the tolerance and the zero-byte rule alone. Every one
    // of the pairs' head runs is still read, so a build over its budget in all six of them says so six times.
    [Test]
    public void AHeadRunOverItsOwnMedianBudget_IsReportedWithoutFailingTheScenario_AndExitsZero()
    {
        var suite = Scripts(["ok engine:diag-load=50000"], ["ok engine:diag-load=50000"]);
        using var output = new StringWriter();
        using var error = new StringWriter();

        var exitCode = ComparisonHolding(
                suite,
                ScenarioWithBudget("engine:diag-load", NothingHereReaches with
                {
                    Median = TimeSpan.FromMicroseconds(40),
                }))
            .Run(output, error, json: false);

        Assert.That(error.ToString(), Is.Empty);
        Assert.That(
            output.ToString(),
            Does.Contain("ok      engine:diag-load: ratio 1.000")
                .And.Contain(ReportedNotFailedOn)
                .And.Contain($"head run 1 of {Pairs}: the median of 50000 ns is over its budget of 40000 ns.")
                .And.Contain($"head run {Pairs} of {Pairs}: the median of 50000 ns is over its budget of 40000 ns.")
                .And.Not.Contain("above the 5 % tolerance")
                .And.Contain("1 scenario: 1 passed, 0 failed."));
        Assert.That(exitCode, Is.Zero);
    }

    // The exact zero-byte rule stays exact here: a head build that allocated in some of its runs fails the
    // scenario, and the runs that allocated nothing are not complained about. A script of two lines comes
    // around three times over six pairs, so the head build's even-numbered runs are the ones that allocated
    // (FixtureEcon).
    [Test]
    public void AHeadRunThatAllocated_FailsTheScenarioWhereTheRatioPasses_AndExitsOne()
    {
        var suite = Scripts(
            ["ok engine:diag-load=50000"],
            ["ok engine:diag-load=50000", "allocating engine:diag-load=50000"]);
        using var output = new StringWriter();
        using var error = new StringWriter();

        var exitCode = Comparison(suite).Run(output, error, json: false);

        Assert.That(error.ToString(), Is.Empty);
        Assert.That(
            output.ToString(),
            Does.Contain("FAILED  engine:diag-load: ratio 1.000")
                .And.Contain(
                    $"head run 2 of {Pairs}: the measured ticks allocated 24 bytes on the tick's thread, "
                    + "where the budget is zero.")
                .And.Contain(
                    $"head run {Pairs} of {Pairs}: the measured ticks allocated 24 bytes on the tick's "
                    + "thread, where the budget is zero.")
                .And.Not.Contain("head run 1 of")
                .And.Not.Contain("head run 3 of")
                .And.Not.Contain("above the 5 % tolerance")
                .And.Contain("1 scenario: 0 passed, 1 failed."));
        Assert.That(exitCode, Is.EqualTo(ScenarioFailed));
    }

    // The judgements are never confused: --json carries the tolerance, the zero-byte rule and the time
    // budgets apart, so a reader can tell a slowdown against the base commit from a budget this mode only
    // reports (the owner's answer to Q3).
    [Test]
    public void AComparisonOverItsBudgetAskedForJson_CarriesTheBrokenBudget_AndStillPasses()
    {
        var suite = Scripts(["ok engine:diag-load=50000"], ["ok engine:diag-load=50000"]);
        using var output = new StringWriter();
        using var error = new StringWriter();

        var exitCode = ComparisonHolding(
                suite,
                ScenarioWithBudget("engine:diag-load", NothingHereReaches with
                {
                    Median = TimeSpan.FromMicroseconds(40),
                }))
            .Run(output, error, json: true);

        using var report = JsonDocument.Parse(output.ToString());
        var root = report.RootElement;
        Assert.That(root.GetProperty("passed").GetInt32(), Is.EqualTo(1));
        Assert.That(root.GetProperty("failed").GetInt32(), Is.Zero);

        var scenario = root.GetProperty("scenarios")[0];
        Assert.That(scenario.GetProperty("passes").GetBoolean(), Is.True);
        Assert.That(scenario.GetProperty("withinTheTolerance").GetBoolean(), Is.True);
        Assert.That(scenario.GetProperty("allocatedNothing").GetBoolean(), Is.True);
        Assert.That(scenario.GetProperty("allocationFailures").GetArrayLength(), Is.Zero);
        Assert.That(scenario.GetProperty("withinItsOwnBudget").GetBoolean(), Is.False);
        Assert.That(scenario.GetProperty("brokenBudgets").GetArrayLength(), Is.EqualTo(Pairs));
        Assert.That(
            scenario.GetProperty("brokenBudgets")[0].GetString(),
            Is.EqualTo($"head run 1 of {Pairs}: the median of 50000 ns is over its budget of 40000 ns."));
        Assert.That(exitCode, Is.Zero);
    }

    // The four numbers the plain verb prints beside a median, for the build being judged, at the worst any
    // of its runs reached. One of the four is a verdict here: every run is read against the zero-byte rule
    // and any one that allocated fails the scenario, while the three times are reported against the
    // scenario's budget and fail nothing (the owner's answer to Q3) and hitches are read by no budget at all
    // (work/bench-ab/progress.md, T16 and T20; JudgedRuns.WorstOf). All four are reported because a build
    // whose worst run was slow or stuttered is worth seeing whether or not it failed. The head's three
    // script lines put the hitches in runs 1 and 4 and the bytes and both longest times in runs 2 and 5,
    // and its last line is lowest in all four, so neither a report of the median pair's run nor one of the
    // last run can pass this.
    [Test]
    public void TheJudgedBuildsOwnNumbers_AreReportedAtTheWorstOfItsRuns_InTextAndInJson()
    {
        // Ratios 1.040, 1.080 and 1.000, twice each over six pairs: the median pair is 1.040 and the lower
        // bound 1.000, so the tolerance is clear and only the zero-byte rule fails the scenario. Three lines
        // over six pairs come round whole, so the second run of the comparison measures the same six
        // (FixtureEcon). The `ok` line comes last, and so is run 6: a script's n-th line is its n-th run, so
        // the last run is always the last line, and only an `ok` line is lowest in all four numbers at once -
        // it neither hitches nor allocates, and its median is the smallest of the three.
        var suite = Scripts(
            ["ok engine:diag-load=50000"],
            [
                "hitching engine:diag-load=52000",
                "allocating engine:diag-load=54000",
                "ok engine:diag-load=50000",
            ]);
        using var output = new StringWriter();
        using var asJson = new StringWriter();
        using var error = new StringWriter();

        var exitCode = Comparison(suite).Run(output, error, json: false);
        var exitCodeAsJson = Comparison(suite).Run(asJson, error, json: true);

        Assert.That(error.ToString(), Is.Empty);
        Assert.That(
            output.ToString(),
            Does.Contain(
                "FAILED  engine:diag-load: ratio 1.040, interval 1.000 to 1.080 at 968 per mille, base "
                + $"median 50000 ns, head median 52000 ns, {Pairs} pairs; this build at worst: 99th "
                + "percentile 108000 ns, maximum 162000 ns, hitches 3, bytes 24"));

        using var report = JsonDocument.Parse(asJson.ToString());
        var scenario = report.RootElement.GetProperty("scenarios")[0];
        Assert.Multiple(() =>
        {
            Assert.That(scenario.GetProperty("worstPercentile99Nanoseconds").GetInt64(), Is.EqualTo(108_000));
            Assert.That(scenario.GetProperty("worstMaximumNanoseconds").GetInt64(), Is.EqualTo(162_000));
            Assert.That(scenario.GetProperty("worstHitches").GetInt32(), Is.EqualTo(3));
            Assert.That(scenario.GetProperty("worstAllocatedBytes").GetInt64(), Is.EqualTo(24));
        });
        Assert.That(exitCode, Is.EqualTo(ScenarioFailed));
        Assert.That(exitCodeAsJson, Is.EqualTo(ScenarioFailed));
    }

    // A scenario both builds measured that the suite handed in does not declare: nothing says what its
    // budget is, so the head build's runs have none to report. Reported as an engine error naming the
    // scenario rather than the one scenario of the report with no budget line under it.
    [Test]
    public void AScenarioTheSuiteDoesNotDeclare_SaysItsBudgetIsUnknownAndExitsThree()
    {
        var suite = Scripts(["ok engine:diag-load=50000"], ["ok engine:diag-load=50000"]);
        using var output = new StringWriter();
        using var error = new StringWriter();

        var exitCode = ComparisonHolding(suite, ScenarioWithBudget("engine:tick", NothingHereReaches))
            .Run(output, error, json: false);

        Assert.That(
            error.ToString(),
            Does.Contain("'engine:diag-load'").And.Contain("budget"));
        Assert.That(exitCode, Is.EqualTo(EngineError));
    }

    // goal.md, *Moddability*: a mod's scenario is compared the same way as the engine's. The mod declares
    // testmod:workshop through Core's public API alone, with its own size and its own budget, and nothing of
    // the comparison knows the word "engine" or "diag-load": the ratio, the interval and the test are
    // reported for it, and a second scenario of its suite beside it with a ratio of its own.
    [Test]
    public void TheModsTwoScenarios_AreEachComparedOnItsOwnRatio_AndExitZero()
    {
        using var mod = new WorkshopBenchmark();
        var suite = Scripts(
            [$"ok {Workshop}=50000 {OtherOfTheModsSuite}=20000"],
            [$"ok {Workshop}=50000 {OtherOfTheModsSuite}=20200"]);
        using var output = new StringWriter();
        using var error = new StringWriter();

        var exitCode = ComparisonHolding(
                suite, mod.Scenario(), ScenarioWithBudget(OtherOfTheModsSuite, NothingHereReaches))
            .Run(output, error, json: false);

        Assert.That(error.ToString(), Is.Empty);
        Assert.That(
            output.ToString(),
            Does.Contain($"econ bench {suite} --against {Sha} on Fixture CPU")
                .And.Contain(PairedComparison.Test)
                .And.Contain(
                    $"ok      {Workshop}: ratio 1.000, interval 1.000 to 1.000 at 968 per mille, base "
                    + $"median 50000 ns, head median 50000 ns, {Pairs} pairs")
                // A ratio of its own and not the workshop's, which is what the second scenario is here for.
                .And.Contain(
                    $"ok      {OtherOfTheModsSuite}: ratio 1.010, interval 1.010 to 1.010 at 968 per mille, "
                    + $"base median 20000 ns, head median 20200 ns, {Pairs} pairs")
                .And.Contain("2 scenarios: 2 passed, 0 failed."));
        Assert.That(mod.TicksRun, Is.Zero, "both builds measure in processes of their own");
        Assert.That(exitCode, Is.Zero);
    }

    // The mod's own budget, not the engine's and not one of the verb's: 150,000 ns is over the 100,000 ns
    // median and the 200,000 ns 99th percentile the mod declared, and a comparison reports both without
    // failing on them, as it does for the engine's scenarios (the owner's answer to Q3).
    [Test]
    public void TheModsScenarioOverTheBudgetTheModDeclared_IsReportedWithoutFailing_AndExitsZero()
    {
        using var mod = new WorkshopBenchmark();
        var suite = Scripts([$"ok {Workshop}=150000"], [$"ok {Workshop}=150000"]);
        using var output = new StringWriter();
        using var error = new StringWriter();

        var exitCode = ComparisonHolding(suite, mod.Scenario()).Run(output, error, json: false);

        Assert.That(error.ToString(), Is.Empty);
        Assert.That(
            output.ToString(),
            Does.Contain($"ok      {Workshop}: ratio 1.000")
                .And.Contain(ReportedNotFailedOn)
                .And.Contain(
                    $"head run 1 of {Pairs}: the median of 150000 ns is over its budget of 100000 ns.")
                .And.Contain(
                    $"head run 1 of {Pairs}: the 99th percentile of 300000 ns is over its budget of "
                    + "200000 ns.")
                .And.Contain(
                    $"head run {Pairs} of {Pairs}: the median of 150000 ns is over its budget of 100000 ns.")
                .And.Not.Contain("above the 5 % tolerance")
                .And.Contain("1 scenario: 1 passed, 0 failed."));
        Assert.That(exitCode, Is.Zero);
    }

    // The zero-byte rule is as exact for a mod's scenario as for the engine's.
    [Test]
    public void TheModsScenarioWhoseRunAllocated_FailsOnTheZeroByteRule_AndExitsOne()
    {
        using var mod = new WorkshopBenchmark();
        var suite = Scripts(
            [$"ok {Workshop}=50000"], [$"ok {Workshop}=50000", $"allocating {Workshop}=50000"]);
        using var output = new StringWriter();
        using var error = new StringWriter();

        var exitCode = ComparisonHolding(suite, mod.Scenario()).Run(output, error, json: false);

        Assert.That(error.ToString(), Is.Empty);
        Assert.That(
            output.ToString(),
            Does.Contain($"FAILED  {Workshop}: ratio 1.000")
                .And.Contain(
                    $"head run 2 of {Pairs}: the measured ticks allocated 24 bytes on the tick's thread, "
                    + "where the budget is zero.")
                .And.Not.Contain("head run 1 of")
                .And.Contain("1 scenario: 0 passed, 1 failed."));
        Assert.That(exitCode, Is.EqualTo(ScenarioFailed));
    }

    // A scenario this build has and the base commit does not - one added since it - is in the report as not
    // compared rather than stopping the comparison or vanishing from it, and the scenario both builds have is
    // still judged on its ratio (goal.md, outcome 1). A real `--against main~20` meets this.
    [Test]
    public void AScenarioTheBaseBuildDoesNotHave_IsReportedAsNotCompared_AndTheRestStillAre()
    {
        var suite = Scripts(["ok engine:diag-load=50000"], ["ok engine:diag-load=50000 engine:tick=1000"]);
        using var output = new StringWriter();
        using var error = new StringWriter();

        var exitCode = Comparison(suite).Run(output, error, json: false);

        Assert.That(error.ToString(), Is.Empty);
        Assert.That(
            output.ToString(),
            Does.Contain("ok      engine:diag-load: ratio 1.000")
                .And.Contain($"ok      engine:tick: not compared, {Pairs} runs of this build measured")
                .And.Contain(
                    $"only this build measured it, so there is nothing of {Sha} to compare with; the "
                    + "zero-byte rule still holds, and its own budget is reported.")
                .And.Contain($"2 scenarios: 2 passed, 0 failed, 1 of them not compared."));
        Assert.That(exitCode, Is.Zero);
    }

    // The other way round: a scenario the base commit has and this build does not, renamed or removed since.
    // There is nothing of this build to judge, so it passes, and it is still said.
    [Test]
    public void AScenarioThisBuildNoLongerHas_IsReportedAsNotCompared_WithNothingOfThisBuildToJudge()
    {
        var suite = Scripts(["ok engine:diag-load=50000 engine:tick=1000"], ["ok engine:diag-load=50000"]);
        using var output = new StringWriter();
        using var error = new StringWriter();

        var exitCode = Comparison(suite).Run(output, error, json: false);

        Assert.That(error.ToString(), Is.Empty);
        Assert.That(
            output.ToString(),
            Does.Contain("ok      engine:diag-load: ratio 1.000")
                .And.Contain($"ok      engine:tick: not compared, {Pairs} runs of {Sha} measured")
                .And.Contain(
                    $"only {Sha} measured it, so there is nothing of this build to compare or to judge.")
                .And.Contain($"2 scenarios: 2 passed, 0 failed, 1 of them not compared."));
        Assert.That(exitCode, Is.Zero);
    }

    // A scenario added since the base commit has no ratio to read, so the zero-byte rule is the whole of
    // what judges it, and its own time budget is reported beside it as a compared scenario's is (the owner's
    // answer to Q3). Every run of it is still read, so a budget all six broke says so six times.
    [Test]
    public void AScenarioOnlyThisBuildHasOverItsOwnBudget_IsReportedWithoutFailingTheRun()
    {
        var suite = Scripts(["ok engine:diag-load=50000"], ["ok engine:diag-load=50000 engine:tick=1000"]);
        using var output = new StringWriter();
        using var error = new StringWriter();

        var exitCode = ComparisonHolding(
                suite,
                ScenarioWithBudget("engine:diag-load", NothingHereReaches),
                // 500 ns, against the 1,000 ns the script measures.
                ScenarioWithBudget("engine:tick", NothingHereReaches with { Median = TimeSpan.FromTicks(5) }))
            .Run(output, error, json: false);

        Assert.That(error.ToString(), Is.Empty);
        Assert.That(
            output.ToString(),
            Does.Contain($"ok      engine:tick: not compared, {Pairs} runs of this build measured")
                .And.Contain(ReportedNotFailedOn)
                .And.Contain($"head run 1 of {Pairs}: the median of 1000 ns is over its budget of 500 ns.")
                .And.Contain($"head run {Pairs} of {Pairs}: the median of 1000 ns is over its budget of 500 ns.")
                .And.Contain("ok      engine:diag-load: ratio 1.000")
                .And.Contain($"2 scenarios: 2 passed, 0 failed, 1 of them not compared."));
        Assert.That(exitCode, Is.Zero);
    }

    // The other half of that reading: the zero-byte rule does fail a scenario only this build has, so a new
    // scenario cannot escape the one rule a comparison judges on. A fixture reports every scenario of a
    // script line alike, so the compared scenario allocated with it and failed too; what only this test can
    // show is the uncompared one's own verdict and the run it names.
    [Test]
    public void AScenarioOnlyThisBuildHasWhoseRunsAllocated_FailsOnTheZeroByteRule_AndExitsOne()
    {
        var suite = Scripts(
            ["ok engine:diag-load=50000"], ["allocating engine:diag-load=50000 engine:tick=1000"]);
        using var output = new StringWriter();
        using var error = new StringWriter();

        var exitCode = Comparison(suite).Run(output, error, json: false);

        Assert.That(error.ToString(), Is.Empty);
        Assert.That(
            output.ToString(),
            Does.Contain($"FAILED  engine:tick: not compared, {Pairs} runs of this build measured")
                .And.Contain(
                    $"head run 1 of {Pairs}: the measured ticks allocated 24 bytes on the tick's thread, "
                    + "where the budget is zero.")
                .And.Not.Contain(ReportedNotFailedOn)
                .And.Contain($"2 scenarios: 0 passed, 2 failed, 1 of them not compared."));
        Assert.That(exitCode, Is.EqualTo(ScenarioFailed));
    }

    // --json carries the uncompared scenario too, so an agent reading the object sees it without the text.
    [Test]
    public void AComparisonWithAScenarioOnlyOneBuildHasAskedForJson_CarriesItUnderNotCompared()
    {
        var suite = Scripts(
            ["ok engine:diag-load=50000 engine:clearing=2000"],
            ["ok engine:diag-load=50000 engine:tick=1000"]);
        using var output = new StringWriter();
        using var error = new StringWriter();

        var exitCode = ComparisonHolding(
                suite,
                ScenarioWithBudget("engine:diag-load", NothingHereReaches),
                // 500 ns, against the 1,000 ns the script measures: the uncompared scenario of this build
                // breaks its own budget, so the object carries it as the compared ones do - reported, and
                // not a reason the scenario failed (the owner's answer to Q3).
                ScenarioWithBudget("engine:tick", NothingHereReaches with { Median = TimeSpan.FromTicks(5) }))
            .Run(output, error, json: true);

        using var report = JsonDocument.Parse(output.ToString());
        var root = report.RootElement;
        Assert.That(root.GetProperty("scenarios").GetArrayLength(), Is.EqualTo(1));
        var notCompared = root.GetProperty("notCompared").EnumerateArray().ToArray();
        Assert.Multiple(() =>
        {
            Assert.That(notCompared[0].GetProperty("scenario").GetString(), Is.EqualTo("engine:clearing"));
            Assert.That(notCompared[0].GetProperty("measuredBy").GetString(), Is.EqualTo("Base"));
            Assert.That(notCompared[0].GetProperty("runs").GetInt32(), Is.EqualTo(Pairs));
            Assert.That(notCompared[0].GetProperty("passes").GetBoolean(), Is.True);
            Assert.That(notCompared[0].GetProperty("brokenBudgets").GetArrayLength(), Is.Zero);
            Assert.That(notCompared[1].GetProperty("scenario").GetString(), Is.EqualTo("engine:tick"));
            Assert.That(notCompared[1].GetProperty("measuredBy").GetString(), Is.EqualTo("Head"));
            Assert.That(notCompared[1].GetProperty("passes").GetBoolean(), Is.True);
            Assert.That(notCompared[1].GetProperty("allocationFailures").GetArrayLength(), Is.Zero);
            Assert.That(notCompared[1].GetProperty("brokenBudgets").GetArrayLength(), Is.EqualTo(Pairs));
            Assert.That(
                notCompared[1].GetProperty("brokenBudgets")[0].GetString(),
                Is.EqualTo($"head run 1 of {Pairs}: the median of 1000 ns is over its budget of 500 ns."));
            Assert.That(root.GetProperty("passed").GetInt32(), Is.EqualTo(3));
            Assert.That(root.GetProperty("failed").GetInt32(), Is.Zero);
        });
        Assert.That(exitCode, Is.Zero);
    }

    // Two suites with nothing in common: nothing of this build was judged, so the run may not answer "no
    // slowdown". An engine error naming what each build measured alone.
    [Test]
    public void TwoBuildsWithNoScenarioInCommon_SaysNothingCouldBeCompared_AndExitsThree()
    {
        var suite = Scripts(["ok engine:clearing=2000"], ["ok engine:tick=1000"]);
        using var output = new StringWriter();
        using var error = new StringWriter();

        var exitCode = ComparisonHolding(suite, ScenarioWithBudget("engine:tick", NothingHereReaches))
            .Run(output, error, json: false);

        Assert.That(
            error.ToString(),
            Does.Contain($"No scenario was measured by both builds over {Pairs} pairs")
                .And.Contain("'engine:clearing' (base)")
                .And.Contain("'engine:tick' (head)"));
        Assert.That(output.ToString(), Is.Empty);
        Assert.That(exitCode, Is.EqualTo(EngineError));
    }

    /// <summary>
    /// A comparison of the two fixture builds whose suite holds both scenario names these tests measure,
    /// each with a budget nothing here reaches: a test that is not about the absolute budget then sees the
    /// ratio alone.
    /// </summary>
    private BenchComparison Comparison(string suite) =>
        ComparisonHolding(
            suite,
            ScenarioWithBudget("engine:diag-load", NothingHereReaches),
            ScenarioWithBudget("engine:tick", NothingHereReaches));

    /// <summary>
    /// A comparison that holds the head build's runs to <paramref name="scenarios"/>: the suite the parent
    /// knows, which is where the absolute budgets come from. The scenarios' ticks never run - both builds
    /// measure in processes of their own - so only their names and budgets matter here.
    /// </summary>
    private BenchComparison ComparisonHolding(string suite, params BenchmarkScenario[] scenarios) =>
        new(
            suite,
            TheMachine,
            TheProcessors,
            () => new BaseBuild(Sha, _base.Econ, Built: true),
            _head.Econ,
            scenarios,
            Pairs,
            Seed,
            PassTimeout);

    // A scenario of one tick that is never run, declared only so the comparison knows a name's budget.
    private static BenchmarkScenario ScenarioWithBudget(string name, TickBudget budget) =>
        new(name, warmUpTicks: 0, measuredTicks: 1, budget, static _ => static _ => { });

    /// <summary>
    /// Writes one script of runs to each build and answers the suite name both of them answer to. A
    /// comparison runs one suite in both builds, so the two scripts have to be the same number of scripts
    /// into their own build: every test here writes exactly one. A script's n-th line is what its build's
    /// n-th run measures, so a build with several lines measures a spread (<see cref="FixtureEcon"/>).
    /// </summary>
    private string Scripts(string[] ofTheBase, string[] ofTheHead)
    {
        var baseSuite = _base.Script(ofTheBase);
        var headSuite = _head.Script(ofTheHead);
        Assert.That(headSuite, Is.EqualTo(baseSuite), "both fixture builds must answer the same suite name");
        return baseSuite;
    }

    private static Machine Machine(JsonElement report)
    {
        var machine = report.GetProperty("machine");
        return new Machine(
            machine.GetProperty("cpu").GetString()!,
            machine.GetProperty("architecture").GetString()!,
            machine.GetProperty("os").GetString()!,
            machine.GetProperty("logicalProcessors").GetInt32());
    }
}
