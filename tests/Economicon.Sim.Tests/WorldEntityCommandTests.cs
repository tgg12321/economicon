// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using NUnit.Framework;

namespace Economicon.Sim.Tests;

/// <summary>
/// A command names the entity it acts on in its payload, and the payload comes from a player, a peer, an old
/// command log or a save: an entity that is not alive is the engine's own rejection, so a command can never
/// reach the values of whatever took a freed slot (design section 4.3).
/// </summary>
public class WorldEntityCommandTests
{
    private const long FirstLoad = 5;

    [Test]
    public void Advance_WithACommandNamingAnEntityNeverSpawned_RejectsItForTheEnginesReason()
    {
        var seen = new List<(long Tick, CommandRejected Rejection)>();
        using var host = new WorldHost();
        var carts = new CartsModule();
        var world = host.Build([carts, new RejectionsModule(seen)]);
        Load(world, tick: 0, sequence: 0, cart: NeverSpawned, tons: FirstLoad);

        world.Advance();

        Assert.That(ReasonKeysOf(seen), Is.EqualTo(new[] { new NamespacedId(CommandRejections.NoSuchEntity).Key }));
    }

    /// <summary>An ID of a slot no allocation has ever handed out, which no world of a test reaches.</summary>
    private static EntityId NeverSpawned => EntityId.Parse("40#1");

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
