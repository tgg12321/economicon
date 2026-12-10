// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using NUnit.Framework;

namespace Economicon.Sim.Tests;

/// <summary>
/// A command names the entity it acts on in its payload, and that payload comes from a player, a peer, an old
/// command log or a save: an entity that is not alive is the engine's own rejection, before any action sees
/// the input, so a command can never reach the values of whatever took a freed slot (design section 4.3).
/// </summary>
public class WorldEntityCommandTests
{
    private const long FirstLoad = 5;
    private const long SecondLoad = 11;
    private const long Added = 7;

    /// <summary>An ID of a slot no world of a test has handed out, the one that was never spawned.</summary>
    private static readonly EntityId NeverSpawned = EntityId.Parse("40#1");

    private static ulong NoSuchEntity => new NamespacedId(CommandRejections.NoSuchEntity).Key;

    /// <summary>
    /// The cart a command names reaches its action as the cart it named: an entity ID in a payload is read
    /// back as the same ID, and the action's apply step finds that entity's own values by it.
    /// </summary>
    [Test]
    public void Advance_WithACommandNamingALiveEntity_LoadsThatEntityAndNoOther()
    {
        using var host = new WorldHost();
        var carts = new CartsModule();
        var world = host.Build([carts]);
        var ids = SpawnCarts(world, carts, FirstLoad, SecondLoad);
        Load(world, tick: 0, sequence: 0, cart: ids[1], tons: Added);

        world.Advance();

        Assert.That(LoadsOf(carts), Is.EqualTo(new[] { FirstLoad, SecondLoad + Added }));
    }

    [Test]
    public void Advance_WithACommandNamingAnEntityNeverSpawned_RejectsItAndChangesNoStore()
    {
        var seen = new List<(long Tick, CommandRejected Rejection)>();
        using var host = new WorldHost();
        using var twinHost = new WorldHost();
        var carts = new CartsModule();
        var world = Yard(host, carts, seen, out _);
        var twin = Yard(twinHost, new CartsModule(), [], out _);
        Load(world, tick: 0, sequence: 0, cart: NeverSpawned, tons: Added);

        Trail.AdvanceInTurn(world, twin, ticks: 2);

        AssertItWasRejectedAndNothingChanged(seen, world, twin);
    }

    /// <summary>
    /// An entity that was alive and is gone: the ID is of a slot the world really has, so an action that
    /// took it as given would read the row the slot's next entity will take.
    /// </summary>
    [Test]
    public void Advance_WithACommandNamingARemovedEntity_RejectsItAndChangesNoStore()
    {
        var seen = new List<(long Tick, CommandRejected Rejection)>();
        using var host = new WorldHost();
        using var twinHost = new WorldHost();
        var carts = new CartsModule();
        var world = Yard(host, carts, seen, out var ids);
        var twin = Yard(twinHost, new CartsModule(), [], out var twinIds);
        StructuralChanges.Apply(world, [ids[0]]);
        StructuralChanges.Apply(twin, [twinIds[0]]);
        Load(world, tick: 0, sequence: 0, cart: ids[0], tons: Added);

        Trail.AdvanceInTurn(world, twin, ticks: 2);

        AssertItWasRejectedAndNothingChanged(seen, world, twin);
    }

    /// <summary>
    /// The case an ID's reuse counter is for: the slot of a removed entity has been handed out again, so a
    /// command of the old ID would otherwise load the cart that took its place.
    /// </summary>
    [Test]
    public void Advance_WithACommandNamingAStaleIdWhoseSlotWasReused_RejectsItAndChangesNoStore()
    {
        var seen = new List<(long Tick, CommandRejected Rejection)>();
        using var host = new WorldHost();
        using var twinHost = new WorldHost();
        var carts = new CartsModule();
        var twinCarts = new CartsModule();
        var world = Yard(host, carts, seen, out var ids);
        var twin = Yard(twinHost, twinCarts, [], out var twinIds);
        var reused = Reuse(world, carts, ids[0]);
        Reuse(twin, twinCarts, twinIds[0]);
        Load(world, tick: 0, sequence: 0, cart: ids[0], tons: Added);

        Trail.AdvanceInTurn(world, twin, ticks: 2);

        Assert.That(reused.Slot, Is.EqualTo(ids[0].Slot), "the new cart did not take the freed slot");
        AssertItWasRejectedAndNothingChanged(seen, world, twin);
    }

    // The rejection an agent and a pack read, and the proof that the world the command reached is the world
    // that never received it: every store's hash at every hash tick.
    private static void AssertItWasRejectedAndNothingChanged(
        List<(long Tick, CommandRejected Rejection)> seen, World world, World twin) =>
        Assert.Multiple(() =>
        {
            Assert.That(ReasonKeysOf(seen), Is.EqualTo(new[] { NoSuchEntity }));
            Assert.That(Trail.EntriesOf(world), Is.Not.Empty);
            Assert.That(Trail.EntriesOf(world), Is.EqualTo(Trail.EntriesOf(twin)));
        });

    /// <summary>A world of two loaded carts whose system reads the rejections of every tick.</summary>
    private static World Yard(
        WorldHost host, CartsModule carts, List<(long Tick, CommandRejected Rejection)> seen, out EntityId[] ids)
    {
        var world = host.Build([carts, new RejectionsModule(seen)]);
        ids = SpawnCarts(world, carts, FirstLoad, SecondLoad);
        return world;
    }

    /// <summary>Removes <paramref name="cart"/> and spawns another, which takes the slot it freed.</summary>
    private static EntityId Reuse(World world, CartsModule carts, EntityId cart)
    {
        StructuralChanges.Apply(world, [cart]);
        return SpawnCarts(world, carts, SecondLoad)[0];
    }

    /// <summary>Spawns a cart of each of <paramref name="loads"/> before the world's first tick.</summary>
    private static EntityId[] SpawnCarts(World world, CartsModule carts, params long[] loads)
    {
        var staged = new StagedSpawn[loads.Length];
        for (var i = 0; i < staged.Length; i++)
        {
            staged[i] = world.EntityTables.Stage(carts.Cart);
            carts.Tons.Stage(staged[i], loads[i]);
        }

        return StructuralChanges.Apply(world, [], staged);
    }

    /// <summary>The load of every cart, in the order a query visits them: ascending entity ID.</summary>
    private static long[] LoadsOf(CartsModule carts)
    {
        var loads = new List<long>();
        foreach (var rows in carts.Carts)
        {
            loads.AddRange(carts.Tons.Read(rows));
        }

        return [.. loads];
    }

    private static void Load(World world, long tick, long sequence, EntityId cart, long tons) =>
        world.Submit(
            new NamespacedId(CartsModule.Load), playerSlot: 0, tick, sequence, new Carting(cart, tons), Carting.Write);

    private static ulong[] ReasonKeysOf(List<(long Tick, CommandRejected Rejection)> seen)
    {
        var keys = new ulong[seen.Count];
        for (var i = 0; i < keys.Length; i++)
        {
            keys[i] = seen[i].Rejection.ReasonKey;
        }

        return keys;
    }
}
