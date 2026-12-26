// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Economicon.Core;
using Economicon.Sim;
using NUnit.Framework;

namespace Economicon.Cli.Tests;

/// <summary>
/// The suite's many-worlds content variant: the same eight full-size <c>core-load</c> worlds the diagnostics
/// variants run, built from one loaded defs database and reading their world settings out of it
/// (work/m3-world-content/goal.md, *Performance*). What the tests hold is that the eight worlds hold the
/// defs once for the whole process rather than a copy each, that they are judged against the epic's
/// per-world budget eight times over, and that reading the settings from content leaves them computing what
/// the host's own numbers leave them computing.
/// </summary>
// Apart from the fixtures that run in parallel, as the diagnostics variants' tests are: a measured tick is
// only itself where no other thread runs beside it (work/m1-measurement/progress.md, T2).
[NonParallelizable]
public class CoreLoadWorldsFromContentTests
{
    private const string FromContent = EngineSuite.CoreLoadWorldsFromContent;
    private const string WithNoDiagnostics = EngineSuite.CoreLoadWorldsWithNoDiagnostics;

    // The report's names for what the variant's one database holds and what its worlds hold of it.
    private const string DefsLoaded = "defsLoaded";
    private const string DefsHeldByTheWorlds = "defsHeldByTheWorlds";

    // A tick of the load cuts each world's ten visit passes over its 100,000 entities and its two passes over
    // its 65,536-row field store into chunks of 1,024, eight worlds over, as the diagnostics variants do.
    private const int ChunksATick = 8 * ((10 * 98) + (2 * 64));

    private const int WarmUpTicks = 5;
    private const int MeasuredTicks = 21;

    // The worlds of the variant as the report names them, the order its tick advances them in.
    private static readonly string[] TheEightWorlds =
    [
        "world seed 1", "world seed 2", "world seed 3", "world seed 4",
        "world seed 5", "world seed 6", "world seed 7", "world seed 8",
    ];

    [Test]
    public void Scenarios_TheEnginesSuite_HoldTheContentVariantOnEightWorldsAtEightTimesCoreLoadsBudget()
    {
        using var engine = new EngineSuite();

        var fromContent = Named(engine.Scenarios(), FromContent);

        Assert.Multiple(() =>
        {
            // The diagnostics variants' tick counts: the same eight worlds, so the same pass.
            Assert.That(
                (fromContent.WarmUpTicks, fromContent.MeasuredTicks), Is.EqualTo((WarmUpTicks, MeasuredTicks)));
            Assert.That(
                fromContent.ParallelWork,
                Is.EqualTo(new ParallelWork(
                    ThreadCount: 8, ChunkSize: CoreLoadModule.ScenarioChunkSize, ChunkCount: ChunksATick)));

            // One tick of this scenario is the eight worlds advanced, so what it may cost is the epic's
            // per-world budget eight times over (goal.md, *Performance*).
            Assert.That(
                fromContent.Budget,
                Is.EqualTo(new TickBudget(
                    Median: TimeSpan.FromMilliseconds(32),
                    Percentile99: TimeSpan.FromMilliseconds(55.2),
                    Maximum: TimeSpan.FromMilliseconds(111.2))));

            // Nothing it says a cost over: it is a world of the same work as the no-diagnostics variant, read
            // against its own budget and not against another scenario's median.
            Assert.That(fromContent.AddedCostLimit, Is.Null);
        });
    }

    // Before a pass there is no database and there are no worlds, so there is nothing loaded and nothing
    // held, no system that has run and no state to fold, as the diagnostics variants have none.
    [Test]
    public void Scenarios_TheContentVariantBeforeAPass_HoldNoDefsAndHaveNoSystemsOrState()
    {
        using var engine = new EngineSuite();

        var fromContent = Named(engine.Scenarios(), FromContent);

        Assert.Multiple(() =>
        {
            Assert.That(fromContent.Systems?.Invoke(), Is.Empty);
            Assert.That(
                Assert.Throws<InvalidOperationException>(() => fromContent.StateHashes?.Invoke())?.Message,
                Does.Contain("has not run"));
            Assert.That(
                fromContent.Counts?.Invoke(),
                Is.EqualTo(new Dictionary<string, long>(StringComparer.Ordinal)
                {
                    [DefsLoaded] = 0,
                    [DefsHeldByTheWorlds] = 0,
                }));
        });
    }

    // The variant and the one it shares its work with, handed to the verb and asked for JSON: the report an
    // agent reads carries the variant's three times and the two counts that say the defs are held once for
    // the whole process and not once per world (goal.md, *Performance*). The eight worlds reading their
    // settings out of the content reach the state the eight reading the host's own numbers reach: the
    // settings the pack carries are those numbers, so the two are the same work measured the same way.
    [Test]
    [Category("Slow")]
    public void BenchJson_TheContentVariant_HoldsTheDefsOnceAndLeavesTheHostSettingsState()
    {
        using var folder = BaselinesFolder.Create();
        var path = folder.FilePath("baselines.jsonl");
        var baselines = BaselineFile.ReadFrom(path);
        baselines.Record(
            TestBench.Machine, WithNoDiagnostics, new ScenarioBaseline(0, 0, 0),
            BenchCommand.BesideTheRestOfItsSuite);
        baselines.Record(
            TestBench.Machine, FromContent, new ScenarioBaseline(0, 0, 0),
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
            [Named(scenarios, WithNoDiagnostics), Named(scenarios, FromContent)]);

        Assert.That(error.ToString(), Is.Empty);
        using var report = JsonDocument.Parse(output.ToString());
        var reported = report.RootElement.GetProperty("scenarios");
        var hostSettings = reported[0];
        var fromContent = reported[1];
        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.Zero);
            Assert.That(fromContent.GetProperty("scenario").GetString(), Is.EqualTo(FromContent));
            Assert.That(fromContent.GetProperty("passes").GetBoolean(), Is.True);

            // One database for the eight worlds: the bench pack's 20,000 defs and the one settings def of
            // the variant's own pack, and every one of them held once for the whole process. A world that
            // copied what it was handed would hold eight times as many.
            var counts = fromContent.GetProperty("counts");
            var loaded = counts.GetProperty(DefsLoaded).GetInt64();
            Assert.That(loaded, Is.EqualTo(ContentReadLoad.Defs + 1));
            Assert.That(counts.GetProperty(DefsHeldByTheWorlds).GetInt64(), Is.EqualTo(loaded));

            // The same eight worlds, at the same state as the ones built on the host's own numbers.
            Assert.That(
                fromContent.GetProperty("storeHashes").EnumerateArray()
                    .Select(world => world.GetProperty("store").GetString()),
                Is.EqualTo(TheEightWorlds));
            var folded = hostSettings.GetProperty("finalStateHash").GetString();
            Assert.That(folded, Is.Not.EqualTo("0x0000000000000000"));
            Assert.That(fromContent.GetProperty("finalStateHash").GetString(), Is.EqualTo(folded));

            // And its worlds' systems, which are core-load's twelve and the engine's command step, each with
            // what it cost the whole process's tick.
            Assert.That(
                fromContent.GetProperty("systems").GetArrayLength(),
                Is.EqualTo(hostSettings.GetProperty("systems").GetArrayLength()));
        });
    }

    private static BenchmarkScenario Named(BenchmarkScenario[] scenarios, string name) =>
        scenarios.Single(scenario => string.Equals(scenario.Name, name, StringComparison.Ordinal));
}
