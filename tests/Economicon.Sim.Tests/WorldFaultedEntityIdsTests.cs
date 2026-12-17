// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using Economicon.Core;
using NUnit.Framework;

namespace Economicon.Sim.Tests;

/// <summary>
/// What a faulted world's entity IDs refuse: the three calls of <see cref="World.Entities"/> that write the
/// allocator, found by the review of every public member in work/m2-faulted-world/progress.md. A host holding
/// a broken world must not be able to hand out or free an ID the restore that is its only way on then undoes.
/// </summary>
public class WorldFaultedEntityIdsTests
{
    // The tick the system throws on, with one tick finished before it so the fault is of a world that ran.
    private const long FailingTick = 1;

    private const string Breaks = "a:breaks";
    private const string Thrown = "This system cannot do its work.";

    /// <summary>
    /// The bug this catches: a faulted world handing out an ID, which the restore a host has to do next
    /// frees again, so the host holds an ID the world says is dead and nothing ever said so.
    /// </summary>
    [Test]
    public void Allocate_OfAFaultedWorld_IsRefusedWithTheFaultAndChangesNothing()
    {
        using var host = new WorldHost();
        var world = Faulted(host, out _);

        AssertRefused(world, "Entities.Allocate", () => world.Entities.Allocate());
    }

    /// <summary>
    /// The bug this catches: a faulted world freeing an ID, which bumps the reuse counter the state hash of
    /// every peer is taken over, so the restore puts the world back on a tick its IDs no longer match.
    /// </summary>
    [Test]
    public void Remove_OfAFaultedWorld_IsRefusedWithTheFaultAndChangesNothing()
    {
        using var host = new WorldHost();
        var world = Faulted(host, out var allocated);

        AssertRefused(world, "Entities.Remove", () => world.Entities.Remove(allocated));
    }

    /// <summary>
    /// The bug this catches: a host putting saved IDs into a faulted world on their own, which leaves the
    /// IDs of one tick beside the stores of another, and only the world's own restore keeps those together.
    /// </summary>
    [Test]
    public void Restore_OfAFaultedWorld_IsRefusedWithTheFaultAndChangesNothing()
    {
        using var host = new WorldHost();
        var world = Faulted(host, out _);
        var reuseCounters = world.Entities.ReuseCounters.ToArray();
        var freeSlots = new int[WorldHost.MaximumLiveEntityIds];
        var freed = world.Entities.CopyFreeSlots(freeSlots);

        AssertRefused(
            world,
            "Entities.Restore",
            () => world.Entities.Restore(reuseCounters, freeSlots.AsSpan(0, freed)));
    }

    /// <summary>
    /// The bug this catches: a restore clearing the fault but leaving the allocator refusing, so a host that
    /// has done the one thing that gets a world back still cannot spawn anything in it.
    /// </summary>
    [Test]
    public void Allocate_AfterARestoreOfAFaultedWorld_IsTaken()
    {
        using var host = new WorldHost();
        var world = host.Build([OneSystem()]);
        var saved = SavedWorldState.SnapshotOf(world);
        world.Advance();
        Assert.Throws<InvalidOperationException>(world.Advance);

        world.Restore(saved);
        world.Entities.Allocate();

        Assert.That(world.Entities.LiveCount, Is.EqualTo(1));
    }

    private static void AssertRefused(World world, string refusedCall, Action write)
    {
        var fault = world.Fault;
        var before = TheIdsOf(world);

        var refused = Assert.Throws<WorldFaultedException>(() => write());

        Assert.Multiple(() =>
        {
            Assert.That(refused!.RefusedCall, Is.EqualTo(refusedCall));
            Assert.That(refused.Fault, Is.SameAs(fault));
            Assert.That(refused.Message, Does.Contain($"'{Breaks}'").And.Contain(Thrown));

            // The first fault stays the world's: a refusal of its own does not become how it broke.
            Assert.That(world.Fault, Is.SameAs(fault));
            Assert.That(TheIdsOf(world), Is.EqualTo(before));
        });
    }

    // A world whose tick failed, holding one ID allocated before it broke so a removal has something to free.
    private static World Faulted(WorldHost host, out EntityId allocated)
    {
        var world = host.Build([OneSystem()]);
        world.Advance();
        allocated = world.Entities.Allocate();
        Assert.Throws<InvalidOperationException>(world.Advance);
        return world;
    }

    private static SystemsModule OneSystem() =>
        new("a:mod", [new SystemDeclaration(
            new NamespacedId(Breaks),
            SystemPhase.Update,
            new ThrowingSystem(FailingTick))]);

    // Everything the refusal must leave as it was: the allocator as it stands and as the hashes hold it.
    private static string TheIdsOf(World world) => string.Create(
        CultureInfo.InvariantCulture,
        $"live {world.Entities.LiveCount} reuses [{string.Join(" ", world.Entities.ReuseCounters.ToArray())}] "
        + $"stores {world.StateHashNow():X16} final {world.FinalStateHash():X16}");
}
