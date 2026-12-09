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
