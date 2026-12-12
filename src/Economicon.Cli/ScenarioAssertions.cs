// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Economicon.Core;
using Economicon.Sim;

namespace Economicon.Cli;

/// <summary>
/// Every claim one scenario makes, resolved against the world that answers them. A claim about state the
/// world does not have - a store, a row or a field that is not there, or an expected value of another type
/// than the field's - is refused here, before a single tick runs, naming the query and the part that is
/// wrong: a claim nothing can answer would otherwise pass for one that held. The claims a tick answers are
/// found by walking them in tick order, so a tick that answers none costs one comparison and no allocation.
/// </summary>
internal sealed class ScenarioAssertions
{
    private readonly JudgedAssertion[] _claims;

    // The claims in the order their ticks come, so each tick answers the claims at the front of what is left.
    private readonly int[] _inTickOrder;

    private int _answered;

    private ScenarioAssertions(JudgedAssertion[] claims, int[] inTickOrder)
    {
        _claims = claims;
        _inTickOrder = inTickOrder;
    }

    /// <summary>How many claims the scenario makes.</summary>
    public int Count => _claims.Length;

    /// <summary>Whether every claim held: each was reached and the value there was the one expected.</summary>
    public bool Held
    {
        get
        {
            foreach (var claim in _claims)
            {
                if (!claim.Held)
                {
                    return false;
                }
            }

            return true;
        }
    }

    /// <summary>The claims, in the order the scenario file made them.</summary>
    public ReadOnlySpan<JudgedAssertion> All => _claims;

    /// <summary>
    /// The scenario's claims against <paramref name="world"/>, ready to be judged as its ticks close.
    /// </summary>
    /// <exception cref="InvalidOperationException">
    /// A claim names a store, a row or a field the world does not have, a store that is not a table, or an
    /// expected value the field cannot hold. The message names the file, the query and the part that is
    /// wrong.
    /// </exception>
    public static ScenarioAssertions Over(ScenarioFile scenario, World world)
    {
        ArgumentNullException.ThrowIfNull(scenario);
        ArgumentNullException.ThrowIfNull(world);

        var claims = new JudgedAssertion[scenario.Assertions.Count];
        for (var i = 0; i < claims.Length; i++)
        {
            claims[i] = Resolved(scenario, scenario.Assertions[i], world);
        }

        var inTickOrder = new int[claims.Length];
        for (var i = 0; i < claims.Length; i++)
        {
            inTickOrder[i] = i;
        }

        // The tick first and then the order the file made them, so two claims about one tick are answered in
        // the order they were written and not in whatever order the sort happened to leave them.
        Array.Sort(inTickOrder, (left, right) => claims[left].Tick != claims[right].Tick
            ? claims[left].Tick.CompareTo(claims[right].Tick)
            : left.CompareTo(right));
        return new ScenarioAssertions(claims, inTickOrder);
    }

    /// <summary>
    /// Answers every claim about <paramref name="tick"/> from the world as that tick left it. Ticks come in
    /// order, so a claim is answered once and the ones still to come stay where they are.
    /// </summary>
    public void Judge(long tick, World world)
    {
        while (_answered < _inTickOrder.Length && _claims[_inTickOrder[_answered]].Tick == tick)
        {
            _claims[_inTickOrder[_answered]].Judge(world);
            _answered++;
        }
    }

    private static JudgedAssertion Resolved(ScenarioFile scenario, ScenarioAssertion claim, World world)
    {
        if (claim.Hash is { } hash)
        {
            return JudgedAssertion.OfTheWorldHash(claim.Tick, hash);
        }

        var query = claim.Select!.Value;
        var store = TheStore(scenario, query, world);
        return query.NamesAnEntity
            ? OfAComponent(scenario, claim, query, store)
            : OfATable(scenario, claim, query, store);
    }

    private static JudgedAssertion OfATable(
        ScenarioFile scenario, ScenarioAssertion claim, StateQuery query, IStateStore store)
    {
        if (store is not TableStore table)
        {
            throw Refused(
                scenario, query,
                store is Component
                    ? $"store '{query.Id}' is an entity component: name an entity of it, "
                        + $"'{StateQuery.EntityForm}', and not a row"
                    : NeitherKindOfStore(query));
        }

        if (query.Row >= table.RowCount)
        {
            throw Refused(
                scenario, query,
                FormattableString.Invariant(
                    $"store '{query.Id}' has rows 0 to {table.RowCount - 1}, so it has no row {query.Row}"));
        }

        if (query.Field >= table.ColumnCount)
        {
            throw Refused(
                scenario, query,
                FormattableString.Invariant(
                    $"store '{query.Id}' has fields 0 to {table.ColumnCount - 1}, so it has no field {query.Field}"));
        }

        var kind = table.ColumnTypeAt(query.Field) == typeof(long)
            ? AssertedKind.WholeNumber
            : AssertedKind.ExactFraction;
        return JudgedAssertion.OfATableField(
            query, claim.Tick, kind, Expected(scenario, query, kind, claim.Expected), table);
    }

    // Which entities a world has is what its ticks spawned, so an entity is not looked for here: what the
    // file alone says can be wrong is checked, and the claim reads the value when its tick closes
    // (questions.md, T8).
    private static JudgedAssertion OfAComponent(
        ScenarioFile scenario, ScenarioAssertion claim, StateQuery query, IStateStore store)
    {
        if (store is not Component component)
        {
            throw Refused(
                scenario, query,
                store is TableStore
                    ? $"store '{query.Id}' is a table store: name a row of it, '{StateQuery.Form}', "
                        + "and not an entity"
                    : NeitherKindOfStore(query));
        }

        if (query.Field >= component.FieldCount)
        {
            throw Refused(
                scenario, query,
                FormattableString.Invariant(
                    $"component '{query.Id}' has fields 0 to {component.FieldCount - 1}, so it has no field {query.Field}"));
        }

        // A component's fields are whole numbers, exact fractions or entity IDs (ComponentLayout). The first
        // two are what a claim's expected value is written as; an entity ID is not a number, so a claim
        // cannot name one until something says how to write one.
        var held = component.FieldTypeAt(query.Field);
        if (held == typeof(EntityId))
        {
            throw Refused(
                scenario, query,
                FormattableString.Invariant(
                    $"component '{query.Id}' holds an entity ID in field {query.Field}, and a claim's expected value is a number"));
        }

        var kind = held == typeof(Fixed64) ? AssertedKind.ExactFraction : AssertedKind.WholeNumber;
        return JudgedAssertion.OfAComponentField(
            query, claim.Tick, kind, Expected(scenario, query, kind, claim.Expected), component);
    }

    private static IStateStore TheStore(ScenarioFile scenario, StateQuery query, World world)
    {
        for (var order = 0; order < world.StoreCount; order++)
        {
            var store = world.GetStore(order);
            if (store.Id == query.Id)
            {
                return store;
            }
        }

        throw Refused(
            scenario, query,
            $"the world has no store '{query.Id}'. It has: {StoresOf(world, scenario.Settings.PageSize)}");
    }

    // Bounded, as every list a verb prints is (.claude/rules/visibility.md): a world of many stores names a
    // page of them and says how many there are in all.
    private static string StoresOf(World world, int pageSize)
    {
        var listed = new List<string>(int.Min(pageSize, world.StoreCount));
        for (var order = 0; order < world.StoreCount && listed.Count < pageSize; order++)
        {
            listed.Add(world.GetStore(order).Id.ToString());
        }

        var named = string.Join(", ", listed);
        return world.StoreCount <= pageSize
            ? named
            : FormattableString.Invariant($"{named} and {world.StoreCount - pageSize} more of {world.StoreCount}");
    }

    // The expected value is read as the field's own type, since that is what it is compared with: a whole
    // number for a field of counts, a decimal for a field of exact fractions, and nothing else. Both are read
    // over whole numbers (NumberText), so 0.1 is the same step on every machine.
    private static long Expected(
        ScenarioFile scenario, StateQuery query, AssertedKind kind, JsonElement expected)
    {
        if (expected.ValueKind != JsonValueKind.Number)
        {
            throw Refused(
                scenario, query,
                $"its expected value is {expected.ValueKind.ToString().ToLowerInvariant()}, and a field holds a number");
        }

        var text = expected.GetRawText();
        if (kind == AssertedKind.WholeNumber)
        {
            return NumberText.TryParseWhole(text, out var whole, out var whyNot)
                ? whole
                : throw Refused(
                    scenario, query,
                    $"its expected value '{text}' is not a whole number this field holds: {NumberText.SaidPlainly(whyNot)}");
        }

        return NumberText.TryParseFixed64(text, out var fraction, out var reason)
            ? fraction.Raw
            : throw Refused(
                scenario, query,
                $"its expected value '{text}' is not a number this field holds: {NumberText.SaidPlainly(reason)}");
    }

    // A world's own store of entity IDs is neither kind: it is in the trail and the snapshot, and nothing a
    // claim can name a row or an entity of.
    private static string NeitherKindOfStore(StateQuery query) =>
        $"store '{query.Id}' is neither a table store nor an entity component, so it has no row and no "
        + "entity a claim can name";

    private static InvalidOperationException Refused(
        ScenarioFile scenario, StateQuery query, string reason) =>
        new($"Cannot run '{scenario.Path}': it claims '{query}', and {reason}.");
}
