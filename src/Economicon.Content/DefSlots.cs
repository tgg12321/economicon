// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Frozen;
using Economicon.Core;

namespace Economicon.Content;

/// <summary>
/// Which dense ID every def of a load gets: one space of slots over all def types (questions.md, A5), worked
/// out once the whole set of def files has been read and before a single def is built, because a reference
/// in a def is bound to the dense ID of its target and that number is not known until every pack has
/// declared what it declares.
/// </summary>
/// <remarks>
/// The slots run from 0 to <see cref="Count"/> less one in pack load order, and inside a pack by the def's
/// own ID compared ordinally, so they are a function of the loaded content alone - not of the order a file
/// system lists a pack's files, not of the thread count, not of the culture (questions.md, A4). Of two defs
/// of one ID only the last in load order is here: a def declared again by ID in a later pack is replaced by
/// that pack's, which is how a data mod changes the base game (design section 7, questions.md, A8).
/// </remarks>
internal sealed class DefSlots
{
    /// <summary>What <see cref="TryGetSlot"/> hands back when no def of the load has the ID it was asked.</summary>
    private const int NoSlot = -1;

    // Slot to the def's place in load order, which is the order the checked defs and then the bound defs are
    // in: the one array the database's own slot array is filled from, and the one the ID table reads.
    private readonly int[] _atInLoadOrder;

    private readonly FrozenDictionary<NamespacedId, int> _slotOf;

    private DefSlots(int[] atInLoadOrder, FrozenDictionary<NamespacedId, int> slotOf)
    {
        _atInLoadOrder = atInLoadOrder;
        _slotOf = slotOf;
    }

    /// <summary>How many defs have a slot: the slots are 0 to this less one.</summary>
    public int Count => _atInLoadOrder.Length;

    /// <summary>
    /// The <c>pack:name</c> index, which the database of the load reads from then on: built here because a
    /// reference is resolved through it while the defs are still being built, and one index serves both.
    /// </summary>
    public FrozenDictionary<NamespacedId, int> ByName => _slotOf;

    /// <summary>Where in load order the def of <paramref name="slot"/> was read.</summary>
    public int AtInLoadOrder(int slot) => _atInLoadOrder[slot];

    /// <summary>
    /// The slot of the def called <paramref name="id"/>, or false and a slot no def has when the load
    /// declares no def of that name.
    /// </summary>
    public bool TryGetSlot(NamespacedId id, out int slot)
    {
        if (_slotOf.TryGetValue(id, out slot))
        {
            return true;
        }

        slot = NoSlot;
        return false;
    }

    /// <summary>
    /// The slots of a load, over the defs that passed their check, in the order they were read.
    /// </summary>
    public static DefSlots Of(IReadOnlyList<CheckedDef> defs)
    {
        ArgumentNullException.ThrowIfNull(defs);

        // The pack a def belongs to is the pack of the file it was declared in, and a pack's place in the
        // load order is where its first def arrived: the defs come pack by pack in load order (DefSet.Defs).
        var packs = new Dictionary<string, int>(StringComparer.Ordinal);
        var latestWithId = new Dictionary<NamespacedId, int>(defs.Count);
        for (var at = 0; at < defs.Count; at++)
        {
            packs.TryAdd(defs[at].Where.Pack, packs.Count);
            latestWithId[defs[at].Id] = at;
        }

        var order = new (int Pack, NamespacedId Id, int At)[latestWithId.Count];
        var found = 0;
        for (var at = 0; at < defs.Count; at++)
        {
            if (latestWithId[defs[at].Id] == at)
            {
                order[found++] = (packs[defs[at].Where.Pack], defs[at].Id, at);
            }
        }

        // By pack, then by ID: no two defs here share an ID, so the order is one and the same whatever the
        // sort does with equal keys.
        Array.Sort(order);
        var atInLoadOrder = new int[order.Length];
        var slotOf = new KeyValuePair<NamespacedId, int>[order.Length];
        for (var slot = 0; slot < order.Length; slot++)
        {
            atInLoadOrder[slot] = order[slot].At;
            slotOf[slot] = new KeyValuePair<NamespacedId, int>(order[slot].Id, slot);
        }

        return new DefSlots(atInLoadOrder, slotOf.ToFrozenDictionary());
    }
}
