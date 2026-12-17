// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;
using Economicon.Core;

namespace Economicon.Sim;

/// <summary>
/// One way two world states differ: the store it is in, the row or the entity it is at, the field, and what
/// each state holds there. A difference the two states cannot be compared at - a store only one of them has,
/// an entity only one of them holds - carries no values and names the side that has it instead.
/// </summary>
[StructLayout(LayoutKind.Auto)]
public readonly record struct StateDifference
{
    private StateDifference(
        NamespacedId store,
        int row,
        EntityId? entity,
        int field,
        StoredValue? first,
        StoredValue? second,
        StateDifferenceSide side)
    {
        Store = store;
        Row = row;
        Entity = entity;
        Field = field;
        First = first;
        Second = second;
        Side = side;
    }

    /// <summary>The store the difference is in.</summary>
    public NamespacedId Store { get; }

    /// <summary>The row of a table store the difference is at, or -1 when it is not at one row.</summary>
    public int Row { get; }

    /// <summary>The entity the difference is at, or null when it is not at one entity.</summary>
    public EntityId? Entity { get; }

    /// <summary>
    /// The field the difference is at - a table store's column or a component's field - or -1 when it is not
    /// at one field.
    /// </summary>
    public int Field { get; }

    /// <summary>What the first state holds there, or null when only one state has the thing at all.</summary>
    public StoredValue? First { get; }

    /// <summary>What the second state holds there, or null when only one state has the thing at all.</summary>
    public StoredValue? Second { get; }

    /// <summary>Which state holds the thing: both of them when the difference is in what they hold.</summary>
    public StateDifferenceSide Side { get; }

    /// <summary>A store only one of the two states has.</summary>
    public static StateDifference OfAStoreOnlyIn(NamespacedId store, StateDifferenceSide side) =>
        new(store, row: -1, entity: null, field: -1, first: null, second: null, side);

    /// <summary>
    /// A store both states have whose byte form differs in something no field of it does: how many rows or
    /// columns it has, or bookkeeping the fields do not carry.
    /// </summary>
    public static StateDifference OfAStoreWhoseFormDiffers(NamespacedId store) =>
        new(store, row: -1, entity: null, field: -1, first: null, second: null, StateDifferenceSide.Both);

    /// <summary>An entity only one of the two states holds a component for.</summary>
    public static StateDifference OfAnEntityOnlyIn(
        NamespacedId store,
        EntityId entity,
        StateDifferenceSide side) =>
        new(store, row: -1, entity, field: -1, first: null, second: null, side);

    /// <summary>One column of one row of a table store the two states hold differently.</summary>
    public static StateDifference OfARow(
        NamespacedId store,
        int row,
        int column,
        StoredValue first,
        StoredValue second) =>
        new(store, row, entity: null, column, first, second, StateDifferenceSide.Both);

    /// <summary>One field of one entity's component the two states hold differently.</summary>
    public static StateDifference OfAField(
        NamespacedId store,
        EntityId entity,
        int field,
        StoredValue first,
        StoredValue second) =>
        new(store, row: -1, entity, field, first, second, StateDifferenceSide.Both);

    /// <summary>
    /// How a difference with no two values to compare reads out: which state holds the thing, or that both
    /// hold it in forms a comparison cannot line up. A report that writes differences in its own form says
    /// it in these words, so every way a diff is read out agrees.
    /// </summary>
    public static string TextOf(StateDifferenceSide side) => side switch
    {
        StateDifferenceSide.TheFirst => "only in the first",
        StateDifferenceSide.TheSecond => "only in the second",
        _ => "held in another form",
    };

    /// <summary>The difference as one line, the way a report of a diff reads it out.</summary>
    public override string ToString()
    {
        var where = Where();
        return First is { } first && Second is { } second
            ? FormattableString.Invariant($"{where}: {first} and {second}")
            : FormattableString.Invariant($"{where}: {OnlyWhat()}");
    }

    private string Where()
    {
        var at = Entity is { } entity
            ? FormattableString.Invariant($" entity {entity}")
            : Row >= 0 ? FormattableString.Invariant($" row {Row}") : string.Empty;
        var field = Field >= 0 ? FormattableString.Invariant($" field {Field}") : string.Empty;
        return FormattableString.Invariant($"{Store}{at}{field}");
    }

    private string OnlyWhat() => TextOf(Side);
}
