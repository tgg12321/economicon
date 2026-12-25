// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using NUnit.Framework;

namespace Economicon.Cli.Tests;

/// <summary>
/// The heaviest world played beside a drawn scene (<see cref="HeaviestSimulation"/>): that it really turns
/// on its own thread, holds a tick open, saves, and says so where a scene measured beside it reports it.
/// </summary>
// Full-size core-load fills a world of hundreds of thousands of entities and the cadence it is judged on is
// a hundred ticks at 40 a second, so a pass here is seconds and eight worker threads.
[Category("Slow")]
[NonParallelizable]
public class HeaviestSimulationTests
{
    // How long a run may take to reach the first held tick and the first save: those come every hundred
    // ticks, which is two and a half seconds at the rate it runs, and a held tick is 50 ms of that. Generous
    // enough for a PC the owner is gaming on and short enough to fail rather than hang.
    private static readonly TimeSpan LongEnoughForItsEvents = TimeSpan.FromSeconds(30);

    /// <summary>
    /// A run of it plays ticks, holds one in a hundred open, saves the tick after each held one, and finds
    /// nothing wrong with itself: a scene measured beside this is measured beside the acceptance's own load
    /// (work/m4-frame-bench/goal.md, <c>Heaviest tick</c>).
    /// </summary>
    [Test]
    public void HeaviestSimulation_WhileItTurns_PlaysTicksHoldsOneOpenSavesAndFindsNothingWrong()
    {
        using var simulation = new HeaviestSimulation(TimeProvider.System);

        var reached = UntilItHasHeldATickAndSaved(simulation);

        Assert.Multiple(() =>
        {
            Assert.That(reached, Is.True, "no held tick and no save within the time allowed.");

            // The cadence counts the world's own ticks, and the fill leaves it on one of them, so the first
            // played tick may already be a held one: what is asked here is that it plays and that both
            // events land, not how many ticks they took.
            Assert.That(simulation.TicksPlayed, Is.Positive);
            Assert.That(simulation.HeavyTicksStarted, Is.Positive);
            Assert.That(simulation.SavesTaken, Is.EqualTo(simulation.SavesRequested));
            Assert.That(simulation.Faults(), Is.Empty);
        });
    }

    // What a scene measured beside it reports of it: the world, the workers turning it, the ticks it played
    // and the heavy ticks and saves inside them, so a reader can tell what load the frames beside it were
    // drawn under (goal.md, *Visibility*).
    [Test]
    public void Json_OfATurningHeaviestWorld_NamesTheWorldItsWorkersAndWhatItPlayed()
    {
        using var simulation = new HeaviestSimulation(TimeProvider.System);
        UntilItHasHeldATickAndSaved(simulation);

        using var report = JsonDocument.Parse(simulation.Json());

        var world = report.RootElement;
        Assert.Multiple(() =>
        {
            Assert.That(world.GetProperty("world").GetString(), Is.EqualTo(EngineSuite.CoreLoadName));
            Assert.That(world.GetProperty("workers").GetInt32(), Is.EqualTo(EngineSuite.CoreLoadThreads));
            Assert.That(
                world.GetProperty("schedulerParticipants").GetInt32(),
                Is.EqualTo(EngineSuite.CoreLoadThreads));
            Assert.That(world.GetProperty("requestedRate").GetInt32(), Is.EqualTo(HeaviestWorldLoad.Rate));
            Assert.That(world.GetProperty("ticksPlayed").GetInt64(), Is.Positive);
            Assert.That(world.GetProperty("entitiesAlive").GetInt32(), Is.Positive);
            Assert.That(world.GetProperty("heavyTicksStarted").GetInt32(), Is.Positive);
            Assert.That(world.GetProperty("savesTaken").GetInt32(), Is.Positive);
        });
    }

    /// <summary>
    /// A scene measured beside the turning world is judged by that world too: mesh-load states no faults of
    /// its own, and its acceptance row still has some to state - the world's. Frames measured beside a world
    /// that stopped turning did not measure the acceptance's load, so the world's trouble has to reach the
    /// row that was measured beside it. Read before the world has reached its first held tick and save,
    /// which is what it is short of then.
    /// </summary>
    [Test]
    public void Faults_OfAnAcceptanceSceneBesideTheTurningWorld_AreTheWorldsOwn()
    {
        using var presentation = new PresentationSuite();
        using var acceptance = new PresentationAcceptance();
        var scene = presentation.Scenarios().Single(
            scenario => string.Equals(scenario.Name, "presentation:mesh-load", StringComparison.Ordinal));
        var row = acceptance.Scenarios().Single(
            scenario => string.Equals(
                scenario.Name, "presentation-acceptance:mesh-load", StringComparison.Ordinal));

        acceptance.TurnTheHeaviestWorldBeside(true);

        Assert.Multiple(() =>
        {
            Assert.That((object?)scene.Faults, Is.Null, "mesh-load states no faults of its own.");
            Assert.That((object?)row.Faults, Is.Not.Null);
            Assert.That(
                string.Join(" ", row.Faults!.Invoke()), Does.Contain("the heaviest world beside the scene"));
        });
    }

    // A world that stopped turning fails whatever was measured beside it: a stopped simulation is the one
    // way the acceptance could report smooth frames under no load at all.
    [Test]
    public void Faults_OfAHeaviestWorldThatWasStopped_SayItPlayedNoTickOfItsOwn()
    {
        var simulation = new HeaviestSimulation(TimeProvider.System);
        simulation.Dispose();

        Assert.That(
            string.Join(" ", simulation.Faults()),
            Does.Contain("played no tick at all").Or.Contain("held none of them open"));
    }

    // Waits for the two events its window must hold, polling the counters it publishes rather than sleeping
    // a fixed time: a PC the owner is using reaches them later than an idle one.
    private static bool UntilItHasHeldATickAndSaved(HeaviestSimulation simulation)
    {
        var until = DateTime.UtcNow + LongEnoughForItsEvents;
        while (DateTime.UtcNow < until)
        {
            if (simulation.HeavyTicksStarted > 0 && simulation.SavesTaken > 0)
            {
                return true;
            }

            Thread.Yield();
        }

        return false;
    }
}
