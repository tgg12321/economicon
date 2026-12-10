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
    private const long ThirdLoad = 23;
    private const long Added = 7;

    // The same commands for two ticks whatever order a host submits them in: two player slots in one tick,
    // both command types, and a tick that replaces the cart an earlier tick loaded. Each names one of the
    // three carts the world starts with, so a command of a later tick names an entity that is still alive.
    private static readonly CartOrder[] Orders =
    [
        new(Yard.ReplaceType, Tick: 0, Slot: 1, Sequence: 0, Cart: 0, Tons: 31),
        new(Yard.ReplaceType, Tick: 0, Slot: 0, Sequence: 0, Cart: 1, Tons: 32),
        new(Yard.LoadType, Tick: 0, Slot: 0, Sequence: 1, Cart: 2, Tons: Added),
        new(Yard.ReplaceType, Tick: 1, Slot: 0, Sequence: 0, Cart: 2, Tons: 33),
    ];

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
        var ids = Yard.Spawn(world, carts, FirstLoad, SecondLoad);
        Load(world, tick: 0, sequence: 0, cart: ids[1], tons: Added);

        world.Advance();

        Assert.That(Yard.LoadsOf(carts), Is.EqualTo(new[] { FirstLoad, SecondLoad + Added }));
    }

    [Test]
    public void Advance_WithACommandNamingAnEntityNeverSpawned_RejectsItAndChangesNoStore()
    {
        var seen = new List<(long Tick, CommandRejected Rejection)>();
        using var host = new WorldHost();
        using var twinHost = new WorldHost();
        var carts = new CartsModule();
        var world = YardOfTwoCarts(host, carts, seen, out _);
        var twin = YardOfTwoCarts(twinHost, new CartsModule(), [], out _);
        Load(world, tick: 0, sequence: 0, cart: Yard.NeverSpawned, tons: Added);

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
        var world = YardOfTwoCarts(host, carts, seen, out var ids);
        var twin = YardOfTwoCarts(twinHost, new CartsModule(), [], out var twinIds);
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
        var world = YardOfTwoCarts(host, carts, seen, out var ids);
        var twin = YardOfTwoCarts(twinHost, twinCarts, [], out var twinIds);
        var reused = Reuse(world, carts, ids[0]);
        Reuse(twin, twinCarts, twinIds[0]);
        Load(world, tick: 0, sequence: 0, cart: ids[0], tons: Added);

        Trail.AdvanceInTurn(world, twin, ticks: 2);

        Assert.That(reused.Slot, Is.EqualTo(ids[0].Slot), "the new cart did not take the freed slot");
        AssertItWasRejectedAndNothingChanged(seen, world, twin);
    }

    /// <summary>
    /// A sim event names one of the world's entities, so a pack that reacts to what another pack's command
    /// did knows which thing it was done to: the event of the loaded cart reaches a system of another module
    /// in the tick the command applied.
    /// </summary>
    [Test]
    public void Advance_WithACommandThatLoadsACart_PublishesAnEventNamingThatCart()
    {
        var seen = new List<CartLoaded>();
        using var host = new WorldHost();
        var carts = new CartsModule();
        var world = host.Build([carts, new SystemsModule("b:tally", [WatchingEvents(carts, seen)])]);
        var ids = Yard.Spawn(world, carts, FirstLoad, SecondLoad);
        Load(world, tick: 0, sequence: 0, cart: ids[1], tons: Added);

        world.Advance();

        Assert.That(seen, Is.EqualTo(new[] { new CartLoaded(ids[1], Added) }));
    }

    /// <summary>
    /// An action spawns and removes through the world's command buffer, so what a command did lands where
    /// every other spawn and removal of the tick does: the systems that run before the tick applies its
    /// structural changes see the carts as the tick found them, and the ones after see the replacement
    /// (design section 4.4).
    /// </summary>
    [Test]
    public void Advance_WithACommandWhoseActionReplacesACart_ChangesTheCartsWhereTheTickAppliesTheChanges()
    {
        var before = new List<long[]>();
        var after = new List<long[]>();
        using var host = new WorldHost();
        var carts = new CartsModule();
        var world = host.Build([carts, Watchers(carts, before, after)]);
        var ids = Yard.Spawn(world, carts, FirstLoad, SecondLoad);
        Replace(world, tick: 0, sequence: 0, cart: ids[0], tons: Added);

        world.Advance();

        Assert.Multiple(() =>
        {
            Assert.That(before, Is.EqualTo(new[] { new[] { FirstLoad, SecondLoad } }));
            Assert.That(after, Is.EqualTo(new[] { new[] { Added, SecondLoad } }));
        });
    }

    /// <summary>
    /// The same action, run by a system of the world instead of by a command: one action spawns and removes
    /// the same way whoever called it, which is what one mutation path means (principle 5).
    /// </summary>
    [Test]
    public void Advance_WithASystemThatRunsTheReplacingActionItself_ChangesTheCartsTheSameWay()
    {
        var before = new List<long[]>();
        var after = new List<long[]>();
        var replaced = new List<bool>();
        using var host = new WorldHost();
        var carts = new CartsModule(module => [Replacer(module, replaced)]);
        var world = host.Build([carts, Watchers(carts, before, after)]);
        Yard.Spawn(world, carts, FirstLoad, SecondLoad);

        world.Advance();

        Assert.Multiple(() =>
        {
            Assert.That(replaced, Has.Count.EqualTo(1).And.All.True);
            Assert.That(before, Is.EqualTo(new[] { new[] { FirstLoad, SecondLoad } }));
            Assert.That(after, Is.EqualTo(new[] { new[] { Added, SecondLoad } }));
        });
    }

    /// <summary>
    /// The IDs a tick's spawns hand out are part of every machine's state, so they must not follow the order
    /// a host happened to submit its commands in: the same commands submitted forward, backwards and
    /// interleaved leave the same carts holding the same loads and the same hash trail. The first case is
    /// the same order twice, which is two runs of one world's commands.
    /// </summary>
    [TestCase(0, 1, 2, 3)]
    [TestCase(3, 2, 1, 0)]
    [TestCase(2, 0, 3, 1)]
    public void Advance_WithTheSameCommandsHoweverTheyWereSubmitted_SpawnsTheSameIdsAndLeavesTheSameTrail(
        params int[] submitted)
    {
        using var host = new WorldHost();
        using var twinHost = new WorldHost();
        var carts = new CartsModule();
        var twinCarts = new CartsModule();
        var world = host.Build([carts]);
        var twin = twinHost.Build([twinCarts]);
        SubmitAll(world, Yard.Spawn(world, carts, FirstLoad, SecondLoad, ThirdLoad), 0, 1, 2, 3);
        SubmitAll(twin, Yard.Spawn(twin, twinCarts, FirstLoad, SecondLoad, ThirdLoad), submitted);

        Trail.AdvanceInTurn(world, twin, ticks: 3);

        Assert.Multiple(() =>
        {
            Assert.That(Yard.CartLines(carts), Has.Length.EqualTo(3), "the world did not keep its three carts");
            Assert.That(Yard.CartLines(twinCarts), Is.EqualTo(Yard.CartLines(carts)));
            Assert.That(Trail.EntriesOf(twin), Is.EqualTo(Trail.EntriesOf(world)));
        });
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

    /// <summary>A module whose systems note the carts before and after the tick applies its changes.</summary>
    private static SystemsModule Watchers(CartsModule carts, List<long[]> before, List<long[]> after) =>
        new("b:watchers", [
            WatchingLoads("b:watch-before", SystemPhase.PostUpdate, carts, before),
            WatchingLoads("b:watch-after", SystemPhase.Publish, carts, after),
        ]);

    private static SystemDeclaration WatchingLoads(
        string id, SystemPhase phase, CartsModule carts, List<long[]> seen) =>
        new(new NamespacedId(id), phase, new ContextSystem((in SystemContext _) => seen.Add(Yard.LoadsOf(carts))))
        {
            Reads = [new NamespacedId(CartsModule.TonsId)],
        };

    private static SystemDeclaration WatchingEvents(CartsModule carts, List<CartLoaded> seen) =>
        new(
            new NamespacedId("b:watch-events"),
            SystemPhase.Update,
            new ContextSystem((in SystemContext _) => seen.AddRange(carts.LoadedCarts.PublishedThisTick)));

    /// <summary>A system that runs the replacing action itself on the first cart it can see.</summary>
    private static SystemDeclaration Replacer(CartsModule carts, List<bool> replaced) =>
        new(
            new NamespacedId("a:replacer"),
            SystemPhase.Update,
            new ContextSystem((in SystemContext context) =>
            {
                foreach (var rows in carts.Carts)
                {
                    var verdict = carts.Replacing.Run(in context, new Carting(rows.Ids[0], Added));
                    replaced.Add(verdict.IsAccepted);
                    return;
                }
            }))
        {
            Writes = [new NamespacedId(CartsModule.TonsId)],
        };

    /// <summary>A world of two loaded carts whose system reads the rejections of every tick.</summary>
    private static World YardOfTwoCarts(
        WorldHost host, CartsModule carts, List<(long Tick, CommandRejected Rejection)> seen, out EntityId[] ids)
    {
        var world = host.Build([carts, new RejectionsModule(seen)]);
        ids = Yard.Spawn(world, carts, FirstLoad, SecondLoad);
        return world;
    }

    /// <summary>Removes <paramref name="cart"/> and spawns another, which takes the slot it freed.</summary>
    private static EntityId Reuse(World world, CartsModule carts, EntityId cart)
    {
        StructuralChanges.Apply(world, [cart]);
        return Yard.Spawn(world, carts, SecondLoad)[0];
    }

    /// <summary>Submits the commands of <see cref="Orders"/> at the indices given, in that order.</summary>
    private static void SubmitAll(World world, EntityId[] ids, params int[] submitted)
    {
        foreach (var at in submitted)
        {
            var order = Orders[at];
            Yard.Submit(world, order.Type, order.Tick, order.Slot, order.Sequence, ids[order.Cart], order.Tons);
        }
    }

    private static void Replace(World world, long tick, long sequence, EntityId cart, long tons) =>
        Yard.Submit(world, Yard.ReplaceType, tick, slot: 0, sequence, cart, tons);

    private static void Load(World world, long tick, long sequence, EntityId cart, long tons) =>
        Yard.Submit(world, Yard.LoadType, tick, slot: 0, sequence, cart, tons);

    private static ulong[] ReasonKeysOf(List<(long Tick, CommandRejected Rejection)> seen)
    {
        var keys = new ulong[seen.Count];
        for (var i = 0; i < keys.Length; i++)
        {
            keys[i] = seen[i].Rejection.ReasonKey;
        }

        return keys;
    }

    /// <summary>One command of the fixture: its type, when it applies, who sent it and which cart it names.</summary>
    private readonly record struct CartOrder(NamespacedId Type, long Tick, int Slot, long Sequence, int Cart, long Tons);
}
