// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Economicon.Core;
using Economicon.Sim;
using NUnit.Framework;

namespace Economicon.Cli.Tests;

/// <summary>
/// The suite's multi-peer load: four full-size <c>core-load</c> worlds played as four peers of one game at a
/// turn delay of two, beside the same four worlds advanced alone on the same pool of eight threads
/// (work/m2-multi-peer-checks/goal.md, *Performance*, the <c>peers-load</c> row). What the peered run costs
/// over the four alone is measured on the owner's PC and recorded in progress.md; what the tests hold is that
/// the pair is in the suite with the budget the goal names, that the peered half really compares its peers'
/// state at every checkpoint, and that playing the four as peers leaves them at the state advancing them
/// alone does.
/// </summary>
// Apart from the fixtures that run in parallel: the byte count of a measured tick is exact only where no
// other thread runs beside it (work/m1-measurement/progress.md, T2).
[NonParallelizable]
public class PeersLoadScenarioTests
{
    private const string FourWorldsAlone = EngineSuite.CoreLoadFourWorldsName;
    private const string FourPeers = EngineSuite.PeersLoadName;

    // The report's names for what the peered half's run really did.
    private const string CheckpointsCompared = "checkpointsCompared";
    private const string PeerMismatches = "peerMismatches";
    private const string LiveEntityCount = "liveEntityCount";

    // A tick of the load cuts each world's ten visit passes over its 100,000 entities and its two passes over
    // its 65,536-row field store into chunks of 1,024, four worlds over.
    private const int ChunksATick = 4 * ((10 * 98) + (2 * 64));

    // The ticks one pass of either half measures, after the fill its worlds are built to size by.
    private const int WarmUpTicks = 5;
    private const int MeasuredTicks = 100;

    private const int WorldsOfTheLoad = 4;
    private const long EntitiesOfAWorld = CoreLoadModule.ScenarioEntities;

    // The worlds of either half as the report names them: four peers of one game, so one seed over all four,
    // in the order their final state hashes are folded in.
    private static readonly string[] TheFourPeers =
    [
        "world seed 1", "world seed 1", "world seed 1", "world seed 1",
    ];

    // The twelve systems of a core-load world in the order the schedule runs them: the fold, the ten visits
    // and the churn, after the engine's command step every world runs first (EngineSuiteTests).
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

    [Test]
    public void Scenarios_TheEnginesSuite_HoldFourWorldsAloneAndTheSameFourAsPeers()
    {
        using var engine = new EngineSuite();

        var scenarios = engine.Scenarios();
        var alone = Named(scenarios, FourWorldsAlone);
        var peered = Named(scenarios, FourPeers);

        Assert.Multiple(() =>
        {
            // The hundred measured ticks the goal's row names, after warm-up ticks that fill caches where
            // there is no compilation tier to climb out of (EngineSuite.CoreLoadWorlds.cs).
            Assert.That((alone.WarmUpTicks, alone.MeasuredTicks), Is.EqualTo((WarmUpTicks, MeasuredTicks)));
            Assert.That((peered.WarmUpTicks, peered.MeasuredTicks), Is.EqualTo((WarmUpTicks, MeasuredTicks)));

            // Four worlds on one pool of eight threads, both halves over: a peer's world splits its work the
            // way a world alone splits it, so the two halves put the same chunks on the same pool.
            var work = new ParallelWork(
                ThreadCount: 8, ChunkSize: CoreLoadModule.ScenarioChunkSize, ChunkCount: ChunksATick);
            Assert.That(alone.ParallelWork, Is.EqualTo(work));
            Assert.That(peered.ParallelWork, Is.EqualTo(work));

            // No tick budget of its own: what the goal set for this row is an allowance on what the peers add
            // over the four worlds alone, so no time of either half is judged on its own and no tick of
            // either is counted a hitch (goal.md, *Performance*).
            var noBudget = new TickBudget(TimeSpan.MaxValue, TimeSpan.MaxValue, TimeSpan.MaxValue);
            Assert.That(alone.Budget, Is.EqualTo(noBudget));
            Assert.That(peered.Budget, Is.EqualTo(noBudget));

            // A tenth over the four worlds alone, which is the total time of at most 1.1 times four solo
            // worlds the goal's row names. The four alone say nothing over anything, being what the peers are
            // read against.
            Assert.That(alone.AddedCostLimit, Is.Null);
            Assert.That(
                peered.AddedCostLimit,
                Is.EqualTo(new AddedCostLimit(FourWorldsAlone, PercentOfItsMedian: 10)));
        });
    }

    // The four worlds alone are measured before the peers, so the limit on what the peers add reads a median
    // the same pass measured and not one of an earlier run (EngineSuite.SweepLoad.cs, the same order).
    [Test]
    public void Scenarios_TheEnginesSuite_MeasureTheFourWorldsAloneBeforeTheSameFourAsPeers()
    {
        using var engine = new EngineSuite();

        var names = engine.Scenarios().Select(scenario => scenario.Name).ToList();

        Assert.That(names.IndexOf(FourWorldsAlone), Is.LessThan(names.IndexOf(FourPeers)));
    }

    // Before a pass there are no worlds, so there is nothing either half's run did, no system that has run
    // and no state to fold. The fold refuses rather than answering a number of no world, as the suite's other
    // world scenarios do.
    [Test]
    public void Scenarios_ThePeeredHalfBeforeAPass_CountsNothingAndHasNoSystemsOrState()
    {
        using var engine = new EngineSuite();

        var peered = Named(engine.Scenarios(), FourPeers);

        Assert.Multiple(() =>
        {
            Assert.That(peered.Systems?.Invoke(), Is.Empty);
            Assert.That(
                Assert.Throws<InvalidOperationException>(() => peered.StateHashes?.Invoke())?.Message,
                Does.Contain("has not run"));
            Assert.That(
                peered.Counts?.Invoke(),
                Is.EqualTo(new Dictionary<string, long>(StringComparer.Ordinal)
                {
                    [LiveEntityCount] = 0,
                    [CheckpointsCompared] = 0,
                    [PeerMismatches] = 0,
                }));
        });
    }

    // The pair handed to the verb in the suite's order, and asked for JSON: the report an agent reads carries
    // each half's three times and what the peers cost over the four worlds alone (goal.md, *Done when*). The
    // peers compare their state at every checkpoint of the pass and find no mismatch, and the four worlds
    // reach the same state played as peers as they do advanced alone: a turn that carries no command changes
    // no simulation.
    [Test]
    [Category("Slow")]
    public void BenchJson_TheFourWorldsAndTheSameFourAsPeers_ReportTheAddedCostAndTheSameState()
    {
        using var folder = BaselinesFolder.Create();
        var path = folder.FilePath("baselines.jsonl");
        var baselines = BaselineFile.ReadFrom(path);
        baselines.Record(
            TestBench.Machine, FourWorldsAlone, new ScenarioBaseline(0, 0, 0),
            TestBench.BesideTheRestOfItsSuite);
        baselines.Record(
            TestBench.Machine, FourPeers, new ScenarioBaseline(0, 0, 0), TestBench.BesideTheRestOfItsSuite);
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
            [Named(scenarios, FourWorldsAlone), Named(scenarios, FourPeers)]);

        Assert.That(error.ToString(), Is.Empty);
        using var report = JsonDocument.Parse(output.ToString());
        var reported = report.RootElement.GetProperty("scenarios");
        var alone = reported[0];
        var peered = reported[1];
        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.Zero);
            Assert.That(alone.GetProperty("scenario").GetString(), Is.EqualTo(FourWorldsAlone));
            Assert.That(peered.GetProperty("scenario").GetString(), Is.EqualTo(FourPeers));

            // The clock stands still, so every time is 0 ns and every difference from another is 0 ns: the
            // fields the owner's numbers come in are there all the same.
            foreach (var half in new[] { alone, peered })
            {
                Assert.That(half.GetProperty("medianNanoseconds").GetInt64(), Is.Zero);
                Assert.That(half.GetProperty("percentile99Nanoseconds").GetInt64(), Is.Zero);
                Assert.That(half.GetProperty("maximumNanoseconds").GetInt64(), Is.Zero);
                Assert.That(half.GetProperty("passes").GetBoolean(), Is.True);
            }

            Assert.That(alone.GetProperty("addedCost").ValueKind, Is.EqualTo(JsonValueKind.Null));
            var cost = peered.GetProperty("addedCost");
            Assert.That(cost.GetProperty("overScenario").GetString(), Is.EqualTo(FourWorldsAlone));
            Assert.That(cost.GetProperty("medianNanoseconds").GetInt64(), Is.Zero);

            // A tenth of a median of 0 ns is 0 ns, and a difference of 0 ns is within it.
            Assert.That(cost.GetProperty("allowedMedianNanoseconds").GetInt64(), Is.Zero);

            // What each half's run really did: four worlds' entities either way, and the peered half's
            // checkpoint at every tick of its pass, compared across all four peers with no mismatch found.
            Assert.That(
                alone.GetProperty("counts").GetProperty(LiveEntityCount).GetInt64(),
                Is.EqualTo(WorldsOfTheLoad * EntitiesOfAWorld));
            var counts = peered.GetProperty("counts");
            Assert.That(counts.GetProperty(LiveEntityCount).GetInt64(), Is.EqualTo(WorldsOfTheLoad * EntitiesOfAWorld));
            Assert.That(counts.GetProperty(CheckpointsCompared).GetInt64(), Is.EqualTo(WarmUpTicks + MeasuredTicks));
            Assert.That(counts.GetProperty(PeerMismatches).GetInt64(), Is.Zero);

            // The same state from both halves, in the field every world scenario of the suite reports its
            // state in: the four worlds' final state hashes folded into one number. The peers of one game are
            // copies of one world, so all four stand under the same seed.
            var folded = alone.GetProperty("finalStateHash").GetString();
            Assert.That(folded, Is.Not.EqualTo("0x0000000000000000"));
            Assert.That(peered.GetProperty("finalStateHash").GetString(), Is.EqualTo(folded));
            foreach (var half in new[] { alone, peered })
            {
                Assert.That(
                    half.GetProperty("storeHashes").EnumerateArray()
                        .Select(world => world.GetProperty("store").GetString()),
                    Is.EqualTo(TheFourPeers));
            }

            // And the systems of its worlds in the order they ran, each with what it cost the whole process's
            // tick: core-load's twelve, on both halves of the pair.
            Assert.That(SystemsOf(alone), Is.EqualTo(CoreLoadsTwelveSystems));
            Assert.That(SystemsOf(peered), Is.EqualTo(CoreLoadsTwelveSystems));
        });
    }

    private static IEnumerable<string?> SystemsOf(JsonElement half) =>
        half.GetProperty("systems").EnumerateArray().Select(system => system.GetProperty("system").GetString());

    private static BenchmarkScenario Named(BenchmarkScenario[] scenarios, string name) =>
        scenarios.Single(scenario => string.Equals(scenario.Name, name, StringComparison.Ordinal));
}
