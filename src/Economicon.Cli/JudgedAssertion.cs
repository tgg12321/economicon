// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Sim;

namespace Economicon.Cli;

/// <summary>
/// One claim of a scenario, resolved against the world that will answer it: what it is about, the tick it is
/// about, the value it expects, and - once that tick has closed - the value the world held. Resolved once
/// before the first tick, so judging it reads one field or one hash and allocates nothing
/// (progress.md, T3).
/// </summary>
internal sealed class JudgedAssertion
{
    // What the claim reads: one field of one row of a table store, one field of one entity's component, or
    // neither, which is a claim about the world hash.
    private readonly TableStore? _table;
    private readonly Component? _component;
    private readonly EntityId _entity;
    private readonly int _row;
    private readonly int _field;

    private JudgedAssertion(
        string selector,
        long tick,
        AssertedKind kind,
        long expected,
        TableStore? table,
        Component? component,
        EntityId entity,
        int row,
        int field)
    {
        Selector = selector;
        Tick = tick;
        Kind = kind;
        Expected = expected;
        _table = table;
        _component = component;
        _entity = entity;
        _row = row;
        _field = field;
    }

    /// <summary>What the claim is about: a selector's own text, or <c>hash</c> for the world hash.</summary>
    public string Selector { get; }

    /// <summary>The tick the claim is about, which is when it is judged.</summary>
    public long Tick { get; }

    /// <summary>Which kind of value it is, and so how both values are written.</summary>
    public AssertedKind Kind { get; }

    /// <summary>The value the scenario expects, as its raw 64 bits.</summary>
    public long Expected { get; }

    /// <summary>The value the world held at <see cref="Tick"/>, as its raw 64 bits; 0 until it was judged.</summary>
    public long Actual { get; private set; }

    /// <summary>Whether a value was read for the claim, which is what makes it one that held or did not.</summary>
    public bool Judged { get; private set; }

    /// <summary>
    /// Whether the run reached <see cref="Tick"/> at all. A claim about an entity's component may be reached
    /// and still have no value, because the entity it names was not in the world then.
    /// </summary>
    public bool Reached { get; private set; }

    /// <summary>Whether the claim held: a value was read at its tick, and it was the one expected.</summary>
    public bool Held => Judged && Actual == Expected;

    /// <summary>A claim about the world hash at <paramref name="tick"/>.</summary>
    public static JudgedAssertion OfTheWorldHash(long tick, ulong expected) => new(
        ScenarioAssertion.HashSelector, tick, AssertedKind.Hash, unchecked((long)expected), table: null,
        component: null, entity: default, row: 0, field: 0);

    /// <summary>A claim about one field of one row of <paramref name="table"/> at <paramref name="tick"/>.</summary>
    public static JudgedAssertion OfATableField(
        StateSelector selector, long tick, AssertedKind kind, long expected, TableStore table) => new(
        selector.ToString(), tick, kind, expected, table, component: null, entity: default, selector.Row,
        selector.Field);

    /// <summary>
    /// A claim about one field of one entity's <paramref name="component"/> at <paramref name="tick"/>.
    /// </summary>
    public static JudgedAssertion OfAComponentField(
        StateSelector selector, long tick, AssertedKind kind, long expected, Component component) => new(
        selector.ToString(), tick, kind, expected, table: null, component, selector.Entity!.Value, row: 0,
        selector.Field);

    /// <summary>
    /// Answers the claim from the world as it stands, which is how the tick it names left it. The hash is
    /// taken from the stores as they are, which records nothing and leaves the trail as it was. An entity's
    /// component answers nothing when that entity is not in the world: the claim is reached and holds no
    /// value, which is what the report says of it.
    /// </summary>
    public void Judge(World world)
    {
        ArgumentNullException.ThrowIfNull(world);

        Reached = true;
        if (_component is not null)
        {
            Judged = _component.TryReadField(_entity, _field, out var read);
            Actual = read;
            return;
        }

        Actual = _table is null
            ? unchecked((long)world.StateHashNow())
            : Kind == AssertedKind.WholeNumber
                ? _table.Read<long>(_field)[_row]
                : _table.Read<Fixed64>(_field)[_row].Raw;
        Judged = true;
    }
}
