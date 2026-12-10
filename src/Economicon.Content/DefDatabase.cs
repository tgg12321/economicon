// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Frozen;
using System.Collections.Immutable;
using Economicon.Core;

namespace Economicon.Content;

/// <summary>
/// Every def a load bound, under a slot: the dense integer state refers to content by, and the one the ID
/// table maps back to <c>pack:name</c> (design section 4.3). Built once when every stage of a load has found
/// nothing, read from then on and changed by nobody, so any number of worlds hold the same one
/// (design section 4.1).
/// </summary>
/// <remarks>
/// The slots run from 0 to <see cref="Count"/> less one in pack load order, and inside a pack by the def's
/// own ID, so they are a function of the loaded content alone - not of the order a file system lists a pack's
/// files, not of the thread count, not of the culture (work/m3-defs-database/questions.md, A4). A def whose
/// ID a later pack declares again is replaced by that pack's and has no slot (A8).
/// </remarks>
public sealed class DefDatabase
{
    /// <summary>What <see cref="TryGetSlot"/> hands back when no def of the load has the ID it was asked.</summary>
    private const int NoSlot = -1;

    // One array over every def of every def type, indexed by slot: a read is a bounds check, one load and a
    // type check. Measured against one array per def type, which reads 0.25 ns faster but only with the
    // slots of a def type contiguous - a slot order whose cost to a save the order decision rejects
    // (progress.md, T1, the layout and the order).
    private readonly object[] _bySlot;

    // pack:name to slot: asked once per reference while content loads and never on a read path, where a
    // slot is all a reader has. Frozen, and so confirming the whole ID at every match by construction -
    // the ID's key is a 64-bit hash of its text, which two IDs can share (progress.md, T1, the index).
    // Never enumerated: every ordered view of the database comes from the slot array instead.
    private readonly FrozenDictionary<NamespacedId, int> _slotOf;

    private DefDatabase(object[] bySlot, FrozenDictionary<NamespacedId, int> slotOf)
    {
        _bySlot = bySlot;
        _slotOf = slotOf;
    }

    /// <summary>How many defs the load left: the slots are 0 to this less one.</summary>
    public int Count => _bySlot.Length;

    /// <summary>
    /// The def at <paramref name="slot"/>, as the record type its def type was registered with.
    /// </summary>
    /// <typeparam name="TDef">The record type of the def's own def type.</typeparam>
    /// <param name="slot">The def's slot, as a reference resolved to or a lookup by ID gave it.</param>
    /// <exception cref="ArgumentOutOfRangeException">No def has that slot.</exception>
    /// <exception cref="InvalidOperationException">
    /// The def at that slot is of another def type. A reference whose target is of the wrong kind of content
    /// is told so here rather than handed another def's data.
    /// </exception>
    public TDef Get<TDef>(int slot)
        where TDef : class
    {
        if ((uint)slot >= (uint)_bySlot.Length)
        {
            throw NoDefHasThatSlot(slot);
        }

        return _bySlot[slot] as TDef ?? throw NotOfThatType<TDef>(slot);
    }

    /// <summary>
    /// The slot of the def called <paramref name="id"/>, or false and <see cref="NoSlot"/> when the load has
    /// no def of that name. Resolving a name happens while content loads and never on a read path, so this
    /// is the one place a def's text name is looked at.
    /// </summary>
    /// <param name="id">The def's own ID, <c>pack:name</c>.</param>
    /// <param name="slot">The def's slot, or a slot no def has.</param>
    public bool TryGetSlot(NamespacedId id, out int slot)
    {
        if (_slotOf.TryGetValue(id, out slot))
        {
            return true;
        }

        // Not 0, which is a def of the load: a caller that reads the slot without reading the answer gets a
        // slot Get refuses rather than the first def's data.
        slot = NoSlot;
        return false;
    }

    /// <summary>
    /// The database of a load whose every stage found nothing, built from the defs of all of its packs.
    /// </summary>
    /// <param name="defs">Every def the load bound, in load order.</param>
    internal static DefDatabase Of(ImmutableArray<BoundDef> defs)
    {
        var inSlotOrder = InSlotOrder(defs);
        var bySlot = new object[inSlotOrder.Length];
        var slotOf = new KeyValuePair<NamespacedId, int>[inSlotOrder.Length];
        for (var slot = 0; slot < inSlotOrder.Length; slot++)
        {
            var def = defs[inSlotOrder[slot].At];
            bySlot[slot] = def.Value;
            slotOf[slot] = new KeyValuePair<NamespacedId, int>(def.Id, slot);
        }

        return new DefDatabase(bySlot, slotOf.ToFrozenDictionary());
    }

    /// <summary>
    /// Which def takes which slot: the packs in the order they loaded, then the defs of one pack by their
    /// own IDs, compared ordinally. Of two defs of one ID only the last in load order is here - a def
    /// declared again by ID in a later pack is replaced by that pack's, which is how a data mod changes the
    /// base game (design section 7).
    /// </summary>
    private static (int Pack, NamespacedId Id, int At)[] InSlotOrder(ImmutableArray<BoundDef> defs)
    {
        // The pack a def belongs to is the pack of the file it was declared in, and a pack's place in the
        // load order is where its first def arrived: the defs come pack by pack in load order (DefSet.Defs).
        var packs = new Dictionary<string, int>(StringComparer.Ordinal);
        var latestWithId = new Dictionary<NamespacedId, int>(defs.Length);
        for (var at = 0; at < defs.Length; at++)
        {
            packs.TryAdd(defs[at].Where.Pack, packs.Count);
            latestWithId[defs[at].Id] = at;
        }

        var order = new (int Pack, NamespacedId Id, int At)[latestWithId.Count];
        var found = 0;
        for (var at = 0; at < defs.Length; at++)
        {
            if (latestWithId[defs[at].Id] == at)
            {
                order[found++] = (packs[defs[at].Where.Pack], defs[at].Id, at);
            }
        }

        // By pack, then by ID: no two defs here share an ID, so the order is one and the same whatever the
        // sort does with equal keys.
        Array.Sort(order);
        return order;
    }

    // Both messages are built in methods of their own, never in Get itself: a read is a bounds check, an
    // array load and a type check, and it is only that fast where the compiler puts the whole of Get into its
    // caller. With the two messages written inside it, Get was too long for that and every read paid for a
    // call and a generic lookup instead - 3.4 ns a read against 0.4 ns measured over the bench's own defs
    // (work/m3-defs-database/progress.md, T4).
    private ArgumentOutOfRangeException NoDefHasThatSlot(int slot) =>
        new(
            nameof(slot),
            slot,
            FormattableString.Invariant($"No def has slot {slot}; this database holds {_bySlot.Length}."));

    private InvalidOperationException NotOfThatType<TDef>(int slot) =>
        new(FormattableString.Invariant(
            $"The def at slot {slot} is a {_bySlot[slot].GetType().Name}, not a {typeof(TDef).Name}."));
}
