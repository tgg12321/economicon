// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Economicon.Core;
using NUnit.Framework;

namespace Economicon.Cli.Tests;

/// <summary>
/// One scenario measured in a child econ of the same build, read back out of what that child printed. The
/// child is driven from what it left behind rather than started, so every field of a report and every way of
/// failing is this test's own choice; that a child really starts and is really read is
/// <c>ScenarioPassProcessTests</c>.
/// </summary>
public class ScenarioPassTests
{
    private const string Scenario = "engine:core-load";

    private const string Suite = "engine";

    /// <summary>What the last tick of the whole report below reported about itself, as the scenario's own object.</summary>
    private const string LastTickJson = """{"frame":{"drawCalls":3,"shown":true}}""";

    [Test]
    public void ReportIn_AChildThatReportedTheScenario_AnswersEveryFieldTheChildPrinted()
    {
        var whole = AWholeReport();

        // Exit 1 and not 0: a scenario that failed its own check is the child's verdict on the scenario and
        // comes back as the child reported it, rather than being read as a child that measured nothing.
        var read = APassOfIt().ReportIn(new Printed(ExitCode.ScenarioFailed, WhatAChildPrinted(whole), string.Empty));

        Assert.That(AsJson(read), Is.EqualTo(AsJson(whole)));
    }

    /// <summary>
    /// The fields of a report that carry something other than a number, each read back by name: a field the
    /// generated reader drops would come back as none, and the whole-report comparison above would not see a
    /// field that is written nowhere on either side.
    /// </summary>
    [Test]
    public void ReportIn_AChildThatReportedTheScenario_AnswersItsLastTickCountsSystemsBaselineAndWhatItWasJudgedBy()
    {
        var whole = AWholeReport();

        var read = APassOfIt().ReportIn(new Printed(ExitCode.ScenarioFailed, WhatAChildPrinted(whole), string.Empty));

        Assert.Multiple(() =>
        {
            Assert.That(read.LastTick?.GetRawText(), Is.EqualTo(LastTickJson));
            Assert.That(read.Counts, Is.EqualTo(whole.Counts));
            Assert.That(read.Systems, Is.EqualTo(whole.Systems));
            Assert.That(read.Baseline, Is.EqualTo(whole.Baseline));
            Assert.That(read.Judged, Is.EqualTo(whole.Judged));
            Assert.That(read.StoreHashes, Is.EqualTo(whole.StoreHashes));
        });
    }

    [Test]
    [TestCase(ExitCode.UsageError, TestName = "ReportIn_AChildThatExitedWithAUsageError_IsOneFailedScenario")]
    [TestCase(ExitCode.EngineError, TestName = "ReportIn_AChildThatExitedWithAnEngineError_IsOneFailedScenario")]
    public void ReportIn_AChildThatExitedWithNeitherZeroNorOne_IsOneFailedScenarioCarryingWhatItPrinted(
        int exitCode)
    {
        var read = APassOfIt().ReportIn(new Printed(exitCode, string.Empty, "It could not measure that."));

        Assert.That(ItFailedSaying(read), Does.Contain($"it exited {exitCode}").And.Contain("It could not measure that."));
    }

    /// <summary>
    /// A child of a build that says nothing about which process it measured in - an older econ, which
    /// <c>--against</c> starts as the base build - still gives a row that says so: the parent started that
    /// child for one scenario, so it knows (goal.md, <c>Done when</c>, item 2).
    /// </summary>
    [Test]
    public void ReportIn_AChildThatSaidNothingAboutTheProcessItMeasuredIn_IsARowSayingAProcessOfItsOwn()
    {
        var printed = WhatAChildPrinted(AWholeReport() with { MeasuredIn = null });

        var read = APassOfIt().ReportIn(new Printed(ExitCode.Ok, printed, string.Empty));

        Assert.That(read.MeasuredIn, Is.EqualTo(ScenarioReport.AProcessOfItsOwn));
    }

    [Test]
    public void ReportIn_AChildThatPrintedNoReportOnStandardOutput_IsOneFailedScenarioCarryingWhatItPrinted()
    {
        var read = APassOfIt().ReportIn(new Printed(ExitCode.Ok, "   \n", "It measured nothing at all."));

        Assert.That(
            ItFailedSaying(read),
            Does.Contain("it printed no report on standard output").And.Contain("It measured nothing at all."));
    }

    [Test]
    public void ReportIn_AChildThatPrintedSomethingThatIsNotAReport_IsOneFailedScenarioCarryingWhatItPrinted()
    {
        var read = APassOfIt().ReportIn(new Printed(ExitCode.Ok, "Measured something.", "And said this too."));

        Assert.That(
            ItFailedSaying(read),
            Does.Contain("what it printed is not a report").And.Contain("Measured something."));
    }

    // An object of another shape and the JSON null both come back from the generated reader without a
    // complaint and with nothing in them, so a report with no scenarios in it is read for being one.
    [Test]
    [TestCase("null")]
    [TestCase("""{"suite":"engine"}""")]
    public void ReportIn_AChildThatPrintedAnObjectWithNoScenarios_IsOneFailedScenario(string printed)
    {
        var read = APassOfIt().ReportIn(new Printed(ExitCode.Ok, printed, string.Empty));

        Assert.That(ItFailedSaying(read), Does.Contain("no scenarios"));
    }

    [Test]
    public void ReportIn_AChildThatReportedAnotherScenario_IsOneFailedScenarioNamingTheOneItWasAskedFor()
    {
        var read = APassOfIt().ReportIn(
            new Printed(ExitCode.Ok, WhatAChildPrinted(AWholeReport() with { Scenario = "engine:table-load" }), string.Empty));

        Assert.That(read.Scenario, Is.EqualTo(Scenario));
        Assert.That(ItFailedSaying(read), Does.Contain("it reported 'engine:table-load'"));
    }

    [Test]
    public void ReportIn_AChildThatReportedMoreThanTheScenarioItWasAskedFor_IsOneFailedScenario()
    {
        var two = WhatAChildPrinted(AWholeReport(), AWholeReport() with { Scenario = "engine:table-load" });

        var read = APassOfIt().ReportIn(new Printed(ExitCode.Ok, two, string.Empty));

        Assert.That(ItFailedSaying(read), Does.Contain("2 scenarios"));
    }

    /// <summary>
    /// A child that cannot be started at all - no program of that name on this machine - is one failed
    /// scenario like a child that started and measured nothing, and not an exception out of the middle of the
    /// suite: the scenarios after it still have to run (goal.md, <c>Done when</c>, item 3).
    /// </summary>
    [Test]
    public void Report_AChildWhoseProgramIsOnNoMachine_IsOneFailedScenarioSayingSo()
    {
        var pass = new ScenarioPass(
            new EconLaunch("econ-that-is-on-no-machine-9d3f20", []), Suite, Scenario, TimeSpan.FromMinutes(1));

        var read = pass.Report();

        Assert.That(
            ItFailedSaying(read),
            Does.Contain("econ-that-is-on-no-machine-9d3f20' could not be started")
                .And.Contain($"bench {Suite} --json --only {Scenario}"));
    }

    // The one failure a child that measured nothing leaves, which carries the whole of why: the scenario
    // itself is named apart from it, and its verdict is failed.
    private static string ItFailedSaying(ScenarioReport read)
    {
        Assert.That(read.Scenario, Is.EqualTo(Scenario));
        Assert.That(read.Passes, Is.False);
        Assert.That(read.Failures, Has.Count.EqualTo(1));
        return read.Failures[0];
    }

    private static ScenarioPass APassOfIt() =>
        new(new EconLaunch("dotnet", ["econ.dll"]), Suite, Scenario, TimeSpan.FromMinutes(1));

    // The whole of standard output of a child under --json: one report of the scenarios it measured.
    private static string WhatAChildPrinted(params ScenarioReport[] scenarios) =>
        JsonSerializer.Serialize(
            BenchReport.Of(
                Suite, TestBench.Machine, BenchBuild.OfThisProcess(), TestBench.AllowedProcessors,
                "baselines.jsonl", scenarios),
            EconJsonContext.Default.BenchReport);

    // Cloned off the document that parsed it, which is thrown away here: the element outlives it, as the
    // one a pass of this process leaves does (PassLeft).
    private static JsonElement TheLastTick()
    {
        using var parsed = JsonDocument.Parse(LastTickJson);
        return parsed.RootElement.Clone();
    }

    private static string AsJson(ScenarioReport report) =>
        JsonSerializer.Serialize(report, EconJsonContext.Default.ScenarioReport);

    /// <summary>
    /// A report with every field of a scenario filled, so nothing a child can print is left out of the round
    /// trip: no one scenario reports all of these at once, and the reader has to carry whichever it is given.
    /// </summary>
    private static ScenarioReport AWholeReport() =>
        new(
            Scenario,
            Passes: false,
            MedianNanoseconds: 1_200,
            Percentile99Nanoseconds: 2_300,
            MaximumNanoseconds: 4_500,
            Hitches: 2,
            AllocatedBytes: 96,
            BytesAllowed: 48,
            Baseline: new ScenarioBaseline(1_000, 2_000, 4_000),
            Failures: ["median 1200 ns is over the 1000 ns it is allowed"],
            AgainstTheBaseline: ["median 1200 ns, 20% over the stored 1000 ns"],
            Recorded: new RecordedRun(2, 3, new ScenarioBaseline(1_100, 2_100, 4_100)),
            Produced: "a world of 100000 entities",
            Counts: new SortedDictionary<string, long>(StringComparer.Ordinal) { ["entities"] = 100_000 },
            Systems: [new SystemReport("prices", "tick", 10, 20, 30)],
            FinalStateHash: "0123456789abcdef",
            StoreHashes: [new StoreHashReport("prices", "fedcba9876543210")])
        {
            AllocatedOnTheTickThread = 24,

            // What a child of this build prints, and what the parent sets on the row whatever the child
            // printed: a child measures the one scenario it was started for and nothing else.
            MeasuredIn = ScenarioReport.AProcessOfItsOwn,
            Judged = new ScenarioJudged(10, 100, 200, 900, 1_800, 3_600, $"{Scenario} on Fake CPU", true)
            {
                TimeBudgetsJudged = false,
            },
            ParallelWork = new ParallelWork(8, 512, 196),
            MedianLimit = new MedianLimitReading("engine:jobs-load-1-thread", 4_000, 0.3, 0.5),
            AddedCost = new AddedCost("engine:table-load", 100, 200, 300, 400),
            LastTick = TheLastTick(),
            Picture = Path.Combine("pictures", "core-load.png"),
            Saves = [new SaveReport(42, 1, 2, 3, 4, 5)],
            Publications = new PublicationReport(1, 2, 3, 4, 5, 6, 7, 8),
            FrameHitches = new FrameHitchesReport(
                1_000, 2, 1, 1, 4,
                [
                    new FrameHitchReport(
                        7, 6, 1_000, 2_000, 1_500, 900, 5, 4, 3, 2, 1,
                        [new FrameZoneReport("draw", 0, 10, 20)]),
                ]),
            GpuInclusiveFrames = new GpuInclusiveFrames(5, 6, 7),
        };
}
