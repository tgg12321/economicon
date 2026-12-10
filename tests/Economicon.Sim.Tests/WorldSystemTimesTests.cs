// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using NUnit.Framework;

namespace Economicon.Sim.Tests;

/// <summary>
/// What a benchmark scenario hands its report when it ran a world: every system in run order, with its ID,
/// its phase and the times of every tick the world still holds. <c>econ bench</c> takes the three numbers it
/// prints from these, by the same rule it takes a tick's by, so nothing but the raw times crosses over.
/// </summary>
public class WorldSystemTimesTests
{
    private const int TimedTicks = 2;

    // The engine's command step is the first system of every world.
    private static readonly string[] EveryId = [ScheduleFixture.CommandStep, "a:one", "a:two"];

    private static readonly string[] EveryPhase =
        [nameof(SystemPhase.ApplyCommands), nameof(SystemPhase.Update), nameof(SystemPhase.Publish)];

    private static readonly int[] NoTimes = [0, 0, 0];

    [Test]
    public void Of_AWorldThatHasRun_GivesEverySystemInRunOrderWithItsIdAndPhase()
    {
        using var host = new WorldHost(timedTicks: TimedTicks);
        var world = host.Build([new TwoSystemModule()]);

        world.Advance();

        var systems = WorldSystemTimes.Of(world);

        Assert.That(systems.Select(system => system.Id), Is.EqualTo(EveryId));
        Assert.That(systems.Select(system => system.Phase), Is.EqualTo(EveryPhase));
    }

    [Test]
    public void Of_AWorldThatRanTwoTicks_GivesEachSystemTheTimesOfBothTicks()
    {
        using var host = new WorldHost(timedTicks: TimedTicks);
        var world = host.Build([new TwoSystemModule()]);

        world.Advance();
        world.Advance();

        var systems = WorldSystemTimes.Of(world);

        // The times the world itself holds, oldest tick first: nothing is recomputed on the way over.
        Assert.That(
            systems.Select(system => system.Timestamps.ToArray()),
            Is.EqualTo(new[]
            {
                new[] { world.GetSystemTime(0, 0), world.GetSystemTime(0, 1) },
                new[] { world.GetSystemTime(1, 0), world.GetSystemTime(1, 1) },
                new[] { world.GetSystemTime(2, 0), world.GetSystemTime(2, 1) },
            }));
    }

    [Test]
    public void Of_AWorldThatHasNotRun_GivesEverySystemWithNoTimes()
    {
        using var host = new WorldHost(timedTicks: TimedTicks);
        var world = host.Build([new TwoSystemModule()]);

        var systems = WorldSystemTimes.Of(world);

        Assert.That(systems, Has.Length.EqualTo(EveryId.Length));
        Assert.That(systems.Select(system => system.Timestamps.Length), Is.EqualTo(NoTimes));
    }

    // What a scenario whose tick advances several worlds reports: one tick of it is every world advanced, so
    // what a system cost that tick is what it cost in all of them (work/m1-jobs/goal.md, the diagnostics cost
    // of the whole process's tick and never of one world). The two worlds run on clocks of different steps,
    // so a sum is the one number neither world holds.
    [Test]
    public void Over_SeveralWorldsOfOneSchedule_AddsWhatEachSystemTookInEveryWorld()
    {
        using var host = new WorldHost(timedTicks: TimedTicks, clockStep: 1);
        using var otherHost = new WorldHost(timedTicks: TimedTicks, clockStep: 3);
        var world = host.Build([new TwoSystemModule()]);
        var other = otherHost.Build([new TwoSystemModule()]);
        AdvanceBoth(world, other, TimedTicks);

        var systems = WorldSystemTimes.Over([world, other]);

        Assert.That(systems.Select(system => system.Id), Is.EqualTo(EveryId));
        Assert.That(systems.Select(system => system.Phase), Is.EqualTo(EveryPhase));
        Assert.That(
            systems.Select(system => system.Timestamps.ToArray()),
            Is.EqualTo(new[]
            {
                new[]
                {
                    world.GetSystemTime(0, 0) + other.GetSystemTime(0, 0),
                    world.GetSystemTime(0, 1) + other.GetSystemTime(0, 1),
                },
                new[]
                {
                    world.GetSystemTime(1, 0) + other.GetSystemTime(1, 0),
                    world.GetSystemTime(1, 1) + other.GetSystemTime(1, 1),
                },
                new[]
                {
                    world.GetSystemTime(2, 0) + other.GetSystemTime(2, 0),
                    world.GetSystemTime(2, 1) + other.GetSystemTime(2, 1),
                },
            }));
    }

    // A sum over worlds only means anything where the same system ran in each of them, so a caller that
    // hands over worlds of different shapes is told rather than given a number of two different systems.
    [Test]
    public void Over_WorldsThatRunDifferentSystems_FailsNamingThePlaceTheSchedulesDiffer()
    {
        using var host = new WorldHost(timedTicks: TimedTicks);
        using var otherHost = new WorldHost(timedTicks: TimedTicks);
        var world = host.Build([new TwoSystemModule()]);
        var other = otherHost.Build([new OtherSystemsModule()]);

        var failure = Assert.Throws<ArgumentException>(() => WorldSystemTimes.Over([world, other]));

        Assert.That(failure.Message, Does.Contain("a:one").And.Contains("a:only"));
    }

    [Test]
    public void Over_NoWorldAtAll_FailsSayingSo()
    {
        var failure = Assert.Throws<ArgumentException>(() => WorldSystemTimes.Over([]));

        Assert.That(failure.Message, Does.Contain("no world"));
    }

    private static void AdvanceBoth(World world, World other, int ticks)
    {
        for (var tick = 0; tick < ticks; tick++)
        {
            world.Advance();
            other.Advance();
        }
    }

    // Two systems in the same two phases as the module below, but the first of them is another system: as
    // many systems as that one has and not the same schedule.
    private sealed class OtherSystemsModule : IModule
    {
        public NamespacedId Id { get; } = new("a:other-systems");

        public ModuleVersion Version => new(1, 0, 0);

        public IReadOnlyList<NamespacedId> DependsOn => [];

        public void Register(ModuleBuilder builder)
        {
            builder.AddSystem(new SystemDeclaration(new NamespacedId("a:only"), SystemPhase.Update, new NothingSystem()));
            builder.AddSystem(new SystemDeclaration(new NamespacedId("a:two"), SystemPhase.Publish, new NothingSystem()));
        }
    }

    // Two systems in two phases, so the run order the times come back in is the phases' and not the order
    // they were registered in.
    private sealed class TwoSystemModule : IModule
    {
        public NamespacedId Id { get; } = new("a:two-systems");

        public ModuleVersion Version => new(1, 0, 0);

        public IReadOnlyList<NamespacedId> DependsOn => [];

        public void Register(ModuleBuilder builder)
        {
            builder.AddSystem(new SystemDeclaration(new NamespacedId("a:two"), SystemPhase.Publish, new NothingSystem()));
            builder.AddSystem(new SystemDeclaration(new NamespacedId("a:one"), SystemPhase.Update, new NothingSystem()));
        }
    }
}
