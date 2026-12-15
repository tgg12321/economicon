// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Testing;
using NUnit.Framework;

namespace Economicon.Sim.Tests;

/// <summary>Direct allocator writes must be visible to world hashes, including writes from a system.</summary>
[NonParallelizable]
public class WorldEntityIdHashTests
{
    [Test]
    public void Restore_ThroughRetainedEntities_ChangesWorldHashesAndEntityTrail()
    {
        using var host = new WorldHost();
        using var otherHost = new WorldHost();
        var world = host.Build([]);
        var other = otherHost.Build([]);
        var entities = world.Entities;
        world.Advance();
        other.Advance();

        entities.Restore([1u], []);

        AssertDifferentAfterAdvance(world, other);
    }

    [Test]
    public void DirectMutation_WithHashingAfterWarmUp_AllocatesNothing()
    {
        using var host = new WorldHost();
        var world = host.Build([]);
        var entities = world.Entities;

        var bytes = Allocation.Measure(warmUpRuns: 8, measuredRuns: 64, _ =>
        {
            var id = entities.Allocate();
            world.StateHashNow();
            entities.Remove(id);
            world.Advance();
        });

        Assert.That(bytes, Is.Zero);
    }

    [Test]
    public void Allocate_BetweenTicks_ChangesWorldHashesAndEntityTrail()
    {
        using var host = new WorldHost();
        using var otherHost = new WorldHost();
        var world = host.Build([]);
        var other = otherHost.Build([]);
        world.Advance();
        other.Advance();

        world.Entities.Allocate();

        AssertDifferentAfterAdvance(world, other);
    }

    [Test]
    public void Remove_BetweenTicks_ChangesWorldHashesAndEntityTrail()
    {
        using var host = new WorldHost();
        using var otherHost = new WorldHost();
        var world = host.Build([]);
        var other = otherHost.Build([]);
        var id = world.Entities.Allocate();
        other.Entities.Allocate();
        world.Advance();
        other.Advance();

        world.Entities.Remove(id);

        AssertDifferentAfterAdvance(world, other);
    }

    [TestCase(false)]
    [TestCase(true)]
    public void DirectMutation_DuringSystemRun_ChangesWorldHashesAndEntityTrail(bool remove)
    {
        using var host = new WorldHost();
        using var otherHost = new WorldHost();
        World? target = null;
        EntityId id = default;
        var enabled = false;
        var module = new SystemsModule("test:ids",
        [
            StoresModule.System("test:mutate", _ =>
            {
                if (enabled)
                {
                    if (remove)
                    {
                        target!.Entities.Remove(id);
                    }
                    else
                    {
                        target!.Entities.Allocate();
                    }
                }
            }),
        ]);
        var world = host.Build([module]);
        var other = otherHost.Build([module]);
        id = world.Entities.Allocate();
        other.Entities.Allocate();
        world.Advance();
        other.Advance();
        target = world;
        enabled = true;

        world.Advance();
        enabled = false;
        other.Advance();

        AssertDifferent(world, other);
    }

    private static void AssertDifferentAfterAdvance(World world, World other)
    {
        Assert.That(world.StateHashNow(), Is.Not.EqualTo(other.StateHashNow()));
        world.Advance();
        other.Advance();
        AssertDifferent(world, other);
    }

    private static void AssertDifferent(World world, World other)
    {
        using var assertions = Assert.EnterMultipleScope();
        Assert.That(world.StateHashNow(), Is.Not.EqualTo(other.StateHashNow()));
        Assert.That(world.FinalStateHash(), Is.Not.EqualTo(other.FinalStateHash()));
        var entry = world.HashTrail[world.HashTrail.Count - 1];
        var otherEntry = other.HashTrail[other.HashTrail.Count - 1];
        Assert.That(entry.Store, Is.EqualTo(new NamespacedId("engine:entity-ids")));
        Assert.That(entry.Hash, Is.Not.EqualTo(otherEntry.Hash));
    }
}
