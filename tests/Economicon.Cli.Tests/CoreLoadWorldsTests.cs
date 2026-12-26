// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Economicon.Core;
using Economicon.Sim;
using NUnit.Framework;

namespace Economicon.Cli.Tests;

/// <summary>
/// The suite's three diagnostics variants: eight full-size <c>core-load</c> worlds on one shared pool of
/// eight threads, with no zone, metric or log call made, with them made and the zone capture off, and with it
/// on (work/m1-jobs/goal.md, *Done when*, "Diagnostics budget measured and proposed"). What the three cost is
/// measured on the owner's PC and recorded in progress.md; what the tests hold is that each variant really
/// makes the calls it is named for and that none of them changes what its worlds compute.
/// </summary>
// Apart from the fixtures that run in parallel: the byte count of a measured tick is exact only where no
// other thread runs beside it (work/m1-measurement/progress.md, T2).
[NonParallelizable]
public class CoreLoadWorldsTests
{
    private const string WithNoDiagnostics = EngineSuite.CoreLoadWorldsWithNoDiagnostics;
    private const string WithCaptureOff = EngineSuite.CoreLoadWorldsWithCaptureOff;
    private const string WithCaptureOn = EngineSuite.CoreLoadWorldsWithCaptureOn;

    // The report's names for what a variant's worlds' diagnostics really did.
    private const string ZonesClosed = "zonesClosed";
    private const string LogLinesWritten = "logLinesWritten";
    private const string LogLinesDropped = "logLinesDropped";
    private const string MetricSeries = "metricSeries";

    // A tick of the load cuts each world's ten visit passes over its 100,000 entities and its one pass over
    // its 65,536-row field store into chunks of 1,024, eight worlds over: 10 x 98 + 64 chunks a world.
    private const int ChunksATick = 8 * ((10 * 98) + (2 * 64));

    // The ticks one pass of a variant runs: its worlds' fill ticks, then its warm-up and measured ticks.
    private const int FillTicks = 100;
    private const int WarmUpTicks = 5;
    private const int MeasuredTicks = 21;
    private const int TicksOfAPass = FillTicks + WarmUpTicks + MeasuredTicks;

    // The zones a tick of one world with the diagnostics on records when the capture is on: the diagnostics
    // load's thousand, plus the one the world opens around each of its systems - ten of the load's, twelve
    // of core-load's (ten visits, the fold and the churn) and the engine's command step, which every world has.
    private const int CoreLoadSystems = 12;
    private const int DiagnosticsSystems = 10;
    private const int CommandStep = 1;
    private const int ZonesATickOfAWorld = 1_000 + DiagnosticsSystems + CoreLoadSystems + CommandStep;

    // The twelve systems of a core-load world in the order the schedule runs them: the fold, the ten visits
    // and the churn, after the engine's command step every world runs first, as the one-world scenario
    // reports them (EngineSuiteTests).
    private static readonly string[] CoreLoadsTwelveSystems =
    [
        DiagWorld.CommandStep,
        CoreLoadModule.FoldSystemId.ToString(),
        CoreLoadModule.VisitId(0).ToString(), CoreLoadModule.VisitId(1).ToString(),
        CoreLoadModule.VisitId(2).ToString(), CoreLoadModule.VisitId(3).ToString(),
        CoreLoadModule.VisitId(4).ToString(), CoreLoadModule.VisitId(5).ToString(),
        CoreLoadModule.VisitId(6).ToString(), CoreLoadModule.VisitId(7).ToString(),
        CoreLoadModule.VisitId(8).ToString(), CoreLoadModule.VisitId(9).ToString(),
        CoreLoadModule.ChurnId.ToString(),
    ];

    private const int WorldsOfTheLoad = 8;
    private const int LogLinesATickOfAWorld = 100;
    // The three series the engine registers in every world for its commands applied and rejected and its
    // sim events published, whether the world's diagnostics are on or off.
    private const int EngineMetricSeriesOfAWorld = 3;

    // The diagnostics load's hundred, and the engine's three, in a world of a variant with diagnostics on.
    private const int MetricSeriesOfAWorld = 100 + EngineMetricSeriesOfAWorld;

    [Test]
    public void Scenarios_TheEnginesSuite_HoldTheThreeDiagnosticsVariantsOnEightWorldsWithNoTickBudget()
    {
        using var engine = new EngineSuite();

        var scenarios = engine.Scenarios();
        var noDiagnostics = Named(scenarios, WithNoDiagnostics);
        var captureOff = Named(scenarios, WithCaptureOff);
        var captureOn = Named(scenarios, WithCaptureOn);

        Assert.Multiple(() =>
        {
            Assert.That(
                (noDiagnostics.WarmUpTicks, noDiagnostics.MeasuredTicks), Is.EqualTo((WarmUpTicks, MeasuredTicks)));
            Assert.That(
                (captureOn.WarmUpTicks, captureOn.MeasuredTicks), Is.EqualTo((WarmUpTicks, MeasuredTicks)));

            // Eight worlds on one pool of eight threads, every chunk of every world the size the scenario
            // hands in (goal.md, *Done when*).
            var work = new ParallelWork(
                ThreadCount: 8, ChunkSize: CoreLoadModule.ScenarioChunkSize, ChunkCount: ChunksATick);
            Assert.That(noDiagnostics.ParallelWork, Is.EqualTo(work));
            Assert.That(captureOff.ParallelWork, Is.EqualTo(work));
            Assert.That(captureOn.ParallelWork, Is.EqualTo(work));

            // No tick budget: the owner set none for this row, and what he did set from these numbers is an
            // allowance on what the diagnostics add (questions.md, Q1). A budget nothing can be over, so no
            // time of theirs is judged and no tick of theirs is counted a hitch.
            var noBudget = new TickBudget(TimeSpan.MaxValue, TimeSpan.MaxValue, TimeSpan.MaxValue);
            Assert.That(noDiagnostics.Budget, Is.EqualTo(noBudget));
            Assert.That(captureOff.Budget, Is.EqualTo(noBudget));
            Assert.That(captureOn.Budget, Is.EqualTo(noBudget));

            // The two diagnostics variants say what they cost over the one that makes no call, and each is
            // allowed a fifth of its median (the owner's answer to Q1, questions.md). It says nothing over
            // anything, being what they are read against.
            var aFifthOfItsMedian = new AddedCostLimit(WithNoDiagnostics, PercentOfItsMedian: 20);
            Assert.That(noDiagnostics.AddedCostLimit, Is.Null);
            Assert.That(captureOff.AddedCostLimit, Is.EqualTo(aFifthOfItsMedian));
            Assert.That(captureOn.AddedCostLimit, Is.EqualTo(aFifthOfItsMedian));
        });
    }

    // Before a pass there are no worlds, so there is nothing a variant's worlds did, no system that has run
    // and no state to fold. The fold refuses rather than answering a number of no world, as the suite's
    // one-world scenarios do.
    [Test]
    public void Scenarios_TheDiagnosticsVariantsBeforeAPass_CountNothingAndHaveNoSystemsOrState()
    {
        using var engine = new EngineSuite();

        var captureOn = Named(engine.Scenarios(), WithCaptureOn);

        Assert.Multiple(() =>
        {
            Assert.That(captureOn.Systems?.Invoke(), Is.Empty);
            Assert.That(
                Assert.Throws<InvalidOperationException>(() => captureOn.StateHashes?.Invoke())?.Message,
                Does.Contain("has not run"));
            Assert.That(
                captureOn.Counts?.Invoke(),
                Is.EqualTo(new Dictionary<string, long>(StringComparer.Ordinal)
                {
                    [ZonesClosed] = 0,
                    [LogLinesWritten] = 0,
                    [LogLinesDropped] = 0,
                    [MetricSeries] = 0,
                }));
        });
    }

    // The three variants handed to the verb in the suite's order, and asked for JSON: the report an agent
    // reads carries each variant's three times and what the two with diagnostics cost over the one without
    // (goal.md, *Done when*, "Visible, 8 worlds"). Each variant really makes the calls it is named for, and
    // all three leave their eight worlds at the same state: a zone, a metric or a log line changes no
    // simulation.
    [Test]
    [Category("Slow")]
    public void BenchJson_TheThreeDiagnosticsVariants_ReportTheirCostAndLeaveTheSameState()
    {
        using var folder = BaselinesFolder.Create();
        var path = folder.FilePath("baselines.jsonl");
        var baselines = BaselineFile.ReadFrom(path);
        baselines.Record(
            TestBench.Machine, WithNoDiagnostics, new ScenarioBaseline(0, 0, 0),
            BenchCommand.BesideTheRestOfItsSuite);
        baselines.Record(
            TestBench.Machine, WithCaptureOff, new ScenarioBaseline(0, 0, 0),
            BenchCommand.BesideTheRestOfItsSuite);
        baselines.Record(
            TestBench.Machine, WithCaptureOn, new ScenarioBaseline(0, 0, 0),
            BenchCommand.BesideTheRestOfItsSuite);
        using var engine = new EngineSuite();
        using var output = new StringWriter();
        using var error = new StringWriter();
        var scenarios = engine.Scenarios();

        var exitCode = Program.Run(
            ["bench", "engine", "--json", "--baselines", path],
            output,
            error,
            new StandingClock(),
            TestBench.Host,
            [
                Named(scenarios, WithNoDiagnostics), Named(scenarios, WithCaptureOff),
                Named(scenarios, WithCaptureOn),
            ]);

        Assert.That(error.ToString(), Is.Empty);
        using var report = JsonDocument.Parse(output.ToString());
        var reported = report.RootElement.GetProperty("scenarios");
        var noDiagnostics = reported[0];
        var captureOff = reported[1];
        var captureOn = reported[2];
        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.Zero);
            Assert.That(noDiagnostics.GetProperty("scenario").GetString(), Is.EqualTo(WithNoDiagnostics));
            Assert.That(captureOff.GetProperty("scenario").GetString(), Is.EqualTo(WithCaptureOff));
            Assert.That(captureOn.GetProperty("scenario").GetString(), Is.EqualTo(WithCaptureOn));

            // The clock stands still, so every time is 0 ns and every difference from another is 0 ns: the
            // fields the owner's numbers come in are there all the same, and on a standing clock the one
            // variant that says nothing about another says none.
            foreach (var variant in new[] { noDiagnostics, captureOff, captureOn })
            {
                Assert.That(variant.GetProperty("medianNanoseconds").GetInt64(), Is.Zero);
                Assert.That(variant.GetProperty("percentile99Nanoseconds").GetInt64(), Is.Zero);
                Assert.That(variant.GetProperty("maximumNanoseconds").GetInt64(), Is.Zero);
                Assert.That(variant.GetProperty("passes").GetBoolean(), Is.True);
            }

            Assert.That(noDiagnostics.GetProperty("addedCost").ValueKind, Is.EqualTo(JsonValueKind.Null));
            foreach (var variant in new[] { captureOff, captureOn })
            {
                var cost = variant.GetProperty("addedCost");
                Assert.That(cost.GetProperty("overScenario").GetString(), Is.EqualTo(WithNoDiagnostics));
                Assert.That(cost.GetProperty("medianNanoseconds").GetInt64(), Is.Zero);
                Assert.That(cost.GetProperty("percentile99Nanoseconds").GetInt64(), Is.Zero);
                Assert.That(cost.GetProperty("maximumNanoseconds").GetInt64(), Is.Zero);

                // A fifth of a median of 0 ns is 0 ns, and a difference of 0 ns is within it.
                Assert.That(cost.GetProperty("allowedMedianNanoseconds").GetInt64(), Is.Zero);
            }

            // What each variant's worlds really did: no call at all without the diagnostics, every call with
            // them, and no recorded zone until the capture is on. None of the lines was dropped, so every
            // pass wrote the lines its logs' limit allows.
            AssertCounted(
                noDiagnostics, zones: 0, lines: 0, series: WorldsOfTheLoad * EngineMetricSeriesOfAWorld);
            AssertCounted(captureOff, zones: 0, lines: LinesOfAPass, series: SeriesOfAPass);
            AssertCounted(captureOn, zones: ZonesOfAPass, lines: LinesOfAPass, series: SeriesOfAPass);

            // The same state from all three, in the field every world scenario of the suite reports its
            // state in: the eight worlds' final state hashes, each under the seed of the world it came from
            // and in the order the fold combines them. A variant that skipped a tick, or whose diagnostics
            // reached its simulation, is another number.
            var folded = noDiagnostics.GetProperty("finalStateHash").GetString();
            Assert.That(folded, Is.Not.EqualTo("0x0000000000000000"));
            Assert.That(captureOff.GetProperty("finalStateHash").GetString(), Is.EqualTo(folded));
            Assert.That(captureOn.GetProperty("finalStateHash").GetString(), Is.EqualTo(folded));
            foreach (var variant in new[] { noDiagnostics, captureOff, captureOn })
            {
                Assert.That(
                    variant.GetProperty("storeHashes").EnumerateArray()
                        .Select(world => world.GetProperty("store").GetString()),
                    Is.EqualTo(TheEightWorlds));
            }

            // And the systems of its worlds in the order they ran, each with what it cost the whole
            // process's tick: core-load's twelve, and the diagnostics load's ten beside them where the
            // diagnostics are on.
            Assert.That(SystemsOf(noDiagnostics), Is.EqualTo(CoreLoadsTwelveSystems));
            Assert.That(SystemsOf(captureOff), Is.SupersetOf(CoreLoadsTwelveSystems));
            Assert.That(SystemsOf(captureOff).Count(), Is.EqualTo(CommandStep + CoreLoadSystems + DiagnosticsSystems));
            Assert.That(SystemsOf(captureOn).Count(), Is.EqualTo(CommandStep + CoreLoadSystems + DiagnosticsSystems));
            AssertEverySystemHasItsThreeTimes(noDiagnostics);
            AssertEverySystemHasItsThreeTimes(captureOn);
        });
    }

    // The worlds of a variant as the report names them: seeds 1 to 8, the order its tick advances them in
    // and the order their final state hashes are folded in.
    private static readonly string[] TheEightWorlds =
    [
        "world seed 1", "world seed 2", "world seed 3", "world seed 4",
        "world seed 5", "world seed 6", "world seed 7", "world seed 8",
    ];

    private static IEnumerable<string?> SystemsOf(JsonElement variant) =>
        variant.GetProperty("systems").EnumerateArray().Select(system => system.GetProperty("system").GetString());

    // The three numbers the report gives every system. On a standing clock each of them is 0 ns: that they
    // are there for every system of the eight worlds is what this holds, and what a system's numbers mean is
    // held by WorldSystemTimesTests.
    private static void AssertEverySystemHasItsThreeTimes(JsonElement variant)
    {
        foreach (var system in variant.GetProperty("systems").EnumerateArray())
        {
            Assert.That(system.GetProperty("medianNanoseconds").GetInt64(), Is.Zero);
            Assert.That(system.GetProperty("percentile99Nanoseconds").GetInt64(), Is.Zero);
            Assert.That(system.GetProperty("maximumNanoseconds").GetInt64(), Is.Zero);
        }
    }

    private const long ZonesOfAPass = (long)TicksOfAPass * WorldsOfTheLoad * ZonesATickOfAWorld;
    private const long LinesOfAPass = (long)TicksOfAPass * WorldsOfTheLoad * LogLinesATickOfAWorld;
    private const long SeriesOfAPass = WorldsOfTheLoad * MetricSeriesOfAWorld;

    private static void AssertCounted(JsonElement variant, long zones, long lines, long series)
    {
        var counts = variant.GetProperty("counts");
        Assert.That(counts.GetProperty(ZonesClosed).GetInt64(), Is.EqualTo(zones));
        Assert.That(counts.GetProperty(LogLinesWritten).GetInt64(), Is.EqualTo(lines));
        Assert.That(counts.GetProperty(LogLinesDropped).GetInt64(), Is.Zero);
        Assert.That(counts.GetProperty(MetricSeries).GetInt64(), Is.EqualTo(series));
    }

    private static BenchmarkScenario Named(BenchmarkScenario[] scenarios, string name) =>
        scenarios.Single(scenario => string.Equals(scenario.Name, name, StringComparison.Ordinal));
}
