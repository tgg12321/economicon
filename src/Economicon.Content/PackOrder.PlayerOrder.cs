// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;

namespace Economicon.Content;

/// <summary>
/// The player's own order over a pack set: what counts as one, the one fault it can cause, and the load
/// order it gives. Kept apart from the ordering itself because it is not a rule the packs declare but a
/// choice made over them, and it replaces the ID tie-break rather than adding to it (design section 7).
/// </summary>
public sealed partial class PackOrder
{
    /// <summary>
    /// Refuses a player order that is not one: an order the player chose can only be a rearrangement of the
    /// packs being loaded, so anything else is a mistake in the code that asked for it and is thrown, not
    /// reported as a fault of a pack.
    /// </summary>
    private static void Refuse(
        ImmutableArray<PackManifest> packs,
        Dictionary<string, int> placeOf,
        ImmutableArray<string> chosen)
    {
        var named = new bool[packs.Length];
        foreach (var id in chosen)
        {
            if (id is null || !placeOf.TryGetValue(id, out var place))
            {
                throw new ArgumentException(
                    $"the player order names '{id ?? "nothing"}', which is not one of the packs being loaded",
                    nameof(chosen));
            }

            if (named[place])
            {
                throw new ArgumentException(
                    $"the player order names '{id}' more than once; it must name every pack exactly once",
                    nameof(chosen));
            }

            named[place] = true;
        }

        for (var place = 0; place < packs.Length; place++)
        {
            if (!named[place])
            {
                throw new ArgumentException(
                    $"the player order leaves out '{packs[place].Id}'; it must name every pack exactly once",
                    nameof(chosen));
            }
        }
    }

    /// <summary>
    /// One fault for each dependency the player's order puts the wrong way round, naming the pack and the
    /// pack it depends on. A dependency inside a circle is passed over: no order can satisfy it, and the
    /// circle is already its own fault.
    /// </summary>
    private static void PlayerOrderFaults(
        ImmutableArray<PackManifest> packs,
        Dictionary<string, int> placeOf,
        ImmutableArray<ImmutableArray<int>> circles,
        ImmutableArray<string> chosen,
        ImmutableArray<ContentError>.Builder faults)
    {
        var chosenPlace = new int[packs.Length];
        for (var at = 0; at < chosen.Length; at++)
        {
            chosenPlace[placeOf[chosen[at]]] = at;
        }

        for (var place = 0; place < packs.Length; place++)
        {
            foreach (var dependency in packs[place].Dependencies)
            {
                if (!placeOf.TryGetValue(dependency.Id, out var on) ||
                    chosenPlace[on] < chosenPlace[place] ||
                    InOneCircle(circles, place, on))
                {
                    continue;
                }

                faults.Add(new ContentError(
                    ContentErrorKind.PlayerOrderBreaksDependency,
                    ContentStage.Ordering,
                    dependency.Where,
                    $"your order loads pack '{packs[place].Id}' before pack '{dependency.Id}', which it " +
                    "depends on")
                {
                    Ids = [packs[place].Id, dependency.Id],
                });
            }
        }
    }

    private static bool InOneCircle(ImmutableArray<ImmutableArray<int>> circles, int place, int other)
    {
        foreach (var circle in circles)
        {
            if (circle.Contains(place) && circle.Contains(other))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// The packs in the order the player chose, which by now is known to break no dependency. Every pack's
    /// reason is the player's order: that, and not anything the packs declare, is what put it there.
    /// </summary>
    private static ImmutableArray<OrderedPack> AsChosen(
        ImmutableArray<PackManifest> packs,
        Dictionary<string, int> placeOf,
        ImmutableArray<string> chosen)
    {
        var order = ImmutableArray.CreateBuilder<OrderedPack>(packs.Length);
        foreach (var id in chosen)
        {
            order.Add(new OrderedPack(packs[placeOf[id]], PackOrderReason.PlayerOrder, string.Empty));
        }

        return order.DrainToImmutable();
    }
}
