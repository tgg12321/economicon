// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Frozen;
using System.Collections.Immutable;
using System.Text.Json;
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

    // The pack:name of the def at each slot, in slot order: what the ID table maps a dense ID back to. The
    // index above is the other direction and cannot be read in order - a frozen dictionary is enumerated in
    // no order the content decides (.claude/rules/determinism.md) - so the names are kept here as well.
    private readonly NamespacedId[] _idBySlot;

    // What each def record's fields are, from the def types the load was handed: built once here, because
    // building it costs a pass over every registered def type and reading a def's fields must not. Null for
    // a database of no defs, which has no slot to read fields of.
    private readonly JsonSerializerOptions? _reading;

    // Where each def's values were written, in slot order: the def's own place and the positions its load
    // bound, which together say which pack any one field's value came from. Two references a slot and no
    // copy of the positions, because the load that bound them holds the same objects (BoundDef). A reader of
    // a running world has to be able to say which pack set a value (work/m5-inspector-profiler, A3), and a
    // file and a line are still a load's to tell.
    private readonly ContentLocation[] _whereBySlot;
    private readonly FieldPositions[] _positionsBySlot;

    private DefDatabase(
        object[] bySlot,
        FrozenDictionary<NamespacedId, int> slotOf,
        NamespacedId[] idBySlot,
        ContentLocation[] whereBySlot,
        FieldPositions[] positionsBySlot,
        JsonSerializerOptions? reading)
    {
        _bySlot = bySlot;
        _slotOf = slotOf;
        _idBySlot = idBySlot;
        _whereBySlot = whereBySlot;
        _positionsBySlot = positionsBySlot;
        _reading = reading;
    }

    /// <summary>
    /// A database of no defs: what a world runs on when its host loaded no content. A read of any slot is
    /// refused the way a read past a loaded database's last slot is, so a world with no content fails where
    /// it reads rather than where it was built. A new one each call, because a simulation assembly holds no
    /// static a world could reach (.claude/rules/determinism.md); it costs nothing a world is not built with.
    /// </summary>
    public static DefDatabase None() =>
        new([], FrozenDictionary<NamespacedId, int>.Empty, [], [], [], null);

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
    /// The def <paramref name="reference"/> points at, as the record type its def type was registered with.
    /// A reference carries the target's dense ID, which is its slot, so this costs what a lookup by slot
    /// costs and allocates nothing.
    /// </summary>
    /// <typeparam name="TDef">The record type of the def's own def type.</typeparam>
    /// <param name="reference">A reference field of a def, resolved when the content loaded.</param>
    /// <exception cref="ArgumentOutOfRangeException">The reference points at no content.</exception>
    /// <exception cref="InvalidOperationException">The def it points at is of another def type.</exception>
    public TDef Get<TDef>(ContentRef reference)
        where TDef : class => Get<TDef>(reference.DenseId);

    /// <summary>
    /// The one def of type <typeparamref name="TDef"/> the loaded packs hold, or nothing where no pack holds
    /// one. For a def type a world may run on only one of - the engine's own settings are one - so that a
    /// pack naming a second is a fault the author is told about rather than one of the two quietly winning.
    /// Reads every slot, so it is asked once while a world is built and never on a read path.
    /// </summary>
    /// <typeparam name="TDef">The record type of the def type to look for.</typeparam>
    /// <exception cref="InvalidOperationException">
    /// Two or more defs of that type are loaded; the message names the first two by their <c>pack:name</c>.
    /// </exception>
    public TDef? TheOnly<TDef>()
        where TDef : class
    {
        TDef? only = null;
        for (var slot = 0; slot < _bySlot.Length; slot++)
        {
            if (_bySlot[slot] is not TDef def)
            {
                continue;
            }

            if (only is not null)
            {
                throw TwoOfThatType<TDef>(slot);
            }

            only = def;
        }

        return only;
    }

    /// <summary>
    /// Every def of type <typeparamref name="TDef"/> the loaded packs hold, each with its own
    /// <c>pack:name</c>, in slot order - so the same content gives the same order whatever machine read it.
    /// For a def type a world acts on each def of and has to name the one at fault in a message; the engine's
    /// tunable defaults are one (work/m3-world-content/goal.md, T5). Reads every slot and allocates, so it is
    /// asked once while a world is built and never on a read path.
    /// </summary>
    /// <typeparam name="TDef">The record type of the def type to look for.</typeparam>
    public ImmutableArray<(NamespacedId Id, TDef Def)> AllOf<TDef>()
        where TDef : class
    {
        var found = ImmutableArray.CreateBuilder<(NamespacedId, TDef)>();
        for (var slot = 0; slot < _bySlot.Length; slot++)
        {
            if (_bySlot[slot] is TDef def)
            {
                found.Add((_idBySlot[slot], def));
            }
        }

        return found.DrainToImmutable();
    }

    /// <summary>
    /// The <c>pack:name</c> of the def at <paramref name="slot"/>, which is what a dense ID stands for
    /// outside the run that assigned it (.claude/rules/moddability.md). Read one slot at a time, so that a
    /// query over the ID table pages through the content section without building a table of its own.
    /// </summary>
    /// <param name="slot">The def's slot, which is its dense ID.</param>
    /// <exception cref="ArgumentOutOfRangeException">No def has that slot.</exception>
    internal NamespacedId IdAt(int slot)
    {
        if ((uint)slot >= (uint)_idBySlot.Length)
        {
            throw NoDefHasThatSlot(slot);
        }

        return _idBySlot[slot];
    }

    /// <summary>
    /// Every field of the def at <paramref name="slot"/>, in the order its def type declares them, each
    /// with its value as text, a reference named by the <c>pack:name</c> of the def it points at, and the
    /// pack the value was written in. What a state query over a running world answers from. Which file and
    /// line inside that pack a value was written at is a load's to tell (<see cref="DefPrinter"/>); the pack
    /// is here, because whether a mod set a value is read off the running world.
    /// </summary>
    /// <param name="slot">The def's slot, as a lookup by ID gave it.</param>
    /// <exception cref="ArgumentOutOfRangeException">No def has that slot.</exception>
    internal ImmutableArray<DefField> FieldsOf(int slot)
    {
        if ((uint)slot >= (uint)_bySlot.Length)
        {
            throw NoDefHasThatSlot(slot);
        }

        var def = _bySlot[slot];
        return DefWalk.FieldsOf(def.GetType(), def, _reading!, (_, target) => NameOfTarget(target));
    }

    /// <summary>
    /// The pack the value of one field of the def at <paramref name="slot"/> was written in, which is what
    /// says whether a mod set it. A field the def itself never wrote took its value from a parent def, and
    /// the def's own pack is what a reader is told then, as a printed def tells it
    /// (<see cref="DefPrinter"/>).
    /// </summary>
    /// <param name="slot">The def's slot, as a lookup by ID gave it.</param>
    /// <param name="path">The field's path, as <see cref="FieldsOf"/> reads it out.</param>
    /// <exception cref="ArgumentOutOfRangeException">No def has that slot.</exception>
    internal string PackOfField(int slot, string path)
    {
        if ((uint)slot >= (uint)_bySlot.Length)
        {
            throw NoDefHasThatSlot(slot);
        }

        var where = _whereBySlot[slot];
        return (_positionsBySlot[slot].WhereOf(where, path) ?? where).Pack;
    }

    /// <summary>
    /// Adds every def of this database to <paramref name="ids"/> under
    /// <see cref="IdTable.ContentSection"/>: its slot, which is the dense ID state refers to it by, under
    /// its own <c>pack:name</c>. Entries arrive in slot order and nothing outside that section is touched,
    /// so a caller building one table for a snapshot adds its own sections before or after this
    /// (design section 6). The table the caller builds cannot be changed afterwards, by this or by anything
    /// else.
    /// </summary>
    /// <param name="ids">The table being collected, which the caller builds.</param>
    /// <exception cref="ArgumentException">
    /// <paramref name="ids"/> already holds a content entry, which no other filler of the content section
    /// may; the message names the entry that clashed.
    /// </exception>
    public void FillContentSection(IdTableBuilder ids)
    {
        ArgumentNullException.ThrowIfNull(ids);
        for (var slot = 0; slot < _idBySlot.Length; slot++)
        {
            ids.Add(IdTable.ContentSection, slot, _idBySlot[slot]);
        }
    }

    /// <summary>
    /// The database of a load whose every stage found nothing, built from the defs of all of its packs.
    /// </summary>
    /// <param name="defs">Every def the load bound, in load order.</param>
    /// <param name="slots">
    /// The slots that load gave them, which the references in those defs were already bound to: the index of
    /// names is the one the load resolved its references through, built once and kept here.
    /// </param>
    /// <param name="defTypes">
    /// The def types the load was handed, which say what each def's fields are: kept so that a def's fields
    /// can be read out of a running world, which holds this database and no bound def.
    /// </param>
    internal static DefDatabase Of(ImmutableArray<BoundDef> defs, DefSlots slots, DefTypeRegistry defTypes)
    {
        var bySlot = new object[slots.Count];
        var idBySlot = new NamespacedId[slots.Count];
        var whereBySlot = new ContentLocation[slots.Count];
        var positionsBySlot = new FieldPositions[slots.Count];
        for (var slot = 0; slot < bySlot.Length; slot++)
        {
            var def = defs[slots.AtInLoadOrder(slot)];
            bySlot[slot] = def.Value;
            idBySlot[slot] = def.Id;
            whereBySlot[slot] = def.Where;
            positionsBySlot[slot] = def.Positions;
        }

        return new DefDatabase(
            bySlot, slots.ByName, idBySlot, whereBySlot, positionsBySlot, defTypes.Reading());
    }

    // A reference points at a def of this database by its slot, so the name it stands for is the one this
    // database already holds. A reference the load left pointing at nothing names nothing.
    private string NameOfTarget(ContentRef target) =>
        target.HasContent ? _idBySlot[target.DenseId].ToString() : string.Empty;

    // Both messages are built in methods of their own, never in Get itself: a read is a bounds check, an
    // array load and a type check, and it is only that fast where the compiler puts the whole of Get into its
    // caller. With the two messages written inside it, Get was too long for that and every read paid for a
    // call and a generic lookup instead - 3.4 ns a read against 1.1 ns measured over the bench's own defs
    // (work/m3-defs-database/progress.md, T4).
    private ArgumentOutOfRangeException NoDefHasThatSlot(int slot) =>
        new(
            nameof(slot),
            slot,
            FormattableString.Invariant($"No def has slot {slot}; this database holds {_bySlot.Length}."));

    private InvalidOperationException TwoOfThatType<TDef>(int second)
    {
        var first = _idBySlot[Array.FindIndex(_bySlot, def => def is TDef)];
        return new InvalidOperationException(
            FormattableString.Invariant(
                $"The loaded content holds more than one {typeof(TDef).Name}: '{first}' and '{_idBySlot[second]}'.")
            + " Patch the one the base pack declares instead of adding another.");
    }

    private InvalidOperationException NotOfThatType<TDef>(int slot) =>
        new(FormattableString.Invariant(
            $"The def at slot {slot} is a {_bySlot[slot].GetType().Name}, not a {typeof(TDef).Name}."));
}
