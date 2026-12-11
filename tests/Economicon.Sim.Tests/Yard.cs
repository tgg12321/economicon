// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using Economicon.Core;

namespace Economicon.Sim.Tests;

/// <summary>
/// What the tests of the carts module share: spawning carts before a world's first tick, submitting a
/// command that names one, and reading the carts back as a query visits them.
/// </summary>
internal static class Yard
{
    /// <summary>An ID of a slot no world of a test has handed out: the cart that was never spawned.</summary>
    internal static readonly EntityId NeverSpawned = EntityId.Parse("40#1");

    // Read once, as a host reads the ID of every command type it submits: building one costs 72 bytes, which
    // a submit on the tick path cannot pay (measured, work/m2-commands-events/progress.md, T9).
    internal static readonly NamespacedId LoadType = new(CartsModule.Load);

    internal static readonly NamespacedId ReplaceType = new(CartsModule.Replace);

    /// <summary>Spawns a cart of each of <paramref name="loads"/> before the world's next tick.</summary>
    internal static EntityId[] Spawn(World world, CartsModule carts, params ReadOnlySpan<long> loads)
    {
        var staged = new StagedSpawn[loads.Length];
        for (var i = 0; i < staged.Length; i++)
        {
            staged[i] = world.EntityTables.Stage(carts.Cart);
            carts.Tons.Stage(staged[i], loads[i]);
        }

        return StructuralChanges.Apply(world, [], staged);
    }

    /// <summary>Submits a command of one of the carts module's types, naming <paramref name="cart"/>.</summary>
    internal static void Submit(
        World world, NamespacedId type, long tick, int slot, long sequence, EntityId cart, long tons) =>
        world.Submit(type, slot, tick, sequence, new Carting(cart, tons), Carting.Write);

    /// <summary>The cart of the lowest ID the world holds, which a command of the next tick can name.</summary>
    /// <exception cref="InvalidOperationException">The world holds no cart.</exception>
    internal static EntityId FirstCart(CartsModule carts)
    {
        foreach (var rows in carts.Carts)
        {
            if (rows.Ids.Length > 0)
            {
                return rows.Ids[0];
            }
        }

        throw new InvalidOperationException("The world holds no cart.");
    }

    /// <summary>The load of every cart, in the order a query visits them: ascending entity ID.</summary>
    internal static long[] LoadsOf(CartsModule carts)
    {
        var loads = new List<long>();
        foreach (var rows in carts.Carts)
        {
            loads.AddRange(carts.Tons.Read(rows));
        }

        return [.. loads];
    }

    /// <summary>Every cart and its load, in the same order: what two runs of one world's commands leave.</summary>
    internal static string[] CartLines(CartsModule carts)
    {
        var lines = new List<string>();
        foreach (var rows in carts.Carts)
        {
            var loads = carts.Tons.Read(rows);
            for (var row = 0; row < rows.Ids.Length; row++)
            {
                lines.Add(string.Create(CultureInfo.InvariantCulture, $"{rows.Ids[row]} holds {loads[row]}"));
            }
        }

        return [.. lines];
    }
}
