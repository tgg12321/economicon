// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Economicon.Content;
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

        // Which store answers a query, and in plain words why none does, is the engine's answer, not the
        // CLI's: a claim is refused in the same words a state query and a watch are (WorldState).
        var query = claim.Select!.Value;
        var store = WorldState.WhatAnswers(world, query, scenario.Settings.PageSize, out var whyNot)
            ?? throw Refused(scenario, query, whyNot!);

        return store is Component component
            ? OfAComponent(scenario, claim, query, component)
            : OfATable(scenario, claim, query, (TableStore)store);
    }

    private static JudgedAssertion OfATable(
        ScenarioFile scenario, ScenarioAssertion claim, StateQuery query, TableStore table)
    {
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

        var kind = KindClaimable(scenario, query, "store", table.ColumnTypeAt(query.Field));
        return JudgedAssertion.OfATableField(
            query, claim.Tick, kind, Expected(scenario, query, kind, claim.Expected), table);
    }

    // Which entities a world has is what its ticks spawned, so an entity is not looked for here: what the
    // file alone says can be wrong is checked, and the claim reads the value when its tick closes
    // (questions.md, T8).
    private static JudgedAssertion OfAComponent(
        ScenarioFile scenario, ScenarioAssertion claim, StateQuery query, Component component)
    {
        if (query.Field >= component.FieldCount)
        {
            throw Refused(
                scenario, query,
                FormattableString.Invariant(
                    $"component '{query.Id}' has fields 0 to {component.FieldCount - 1}, so it has no field {query.Field}"));
        }

        var kind = KindClaimable(scenario, query, "component", component.FieldTypeAt(query.Field));
        return JudgedAssertion.OfAComponentField(
            query, claim.Tick, kind, Expected(scenario, query, kind, claim.Expected), component);
    }

    // A claim's expected value is a number written in a file that is committed and run again months later, so
    // the field it names must hold a number that means the same in every run: a count or an exact fraction.
    // An entity ID is not a number at all, a content reference is one the run itself handed out, and a
    // decimal number means what it means on one machine, so a claim naming any of them is refused rather
    // than read as a number that means something else.
    private static AssertedKind KindClaimable(
        ScenarioFile scenario, StateQuery query, string holder, Type held)
    {
        if (held == typeof(long))
        {
            return AssertedKind.WholeNumber;
        }

        if (held == typeof(Fixed64))
        {
            return AssertedKind.ExactFraction;
        }

        // Named by what it holds, so a decimal column or a narrower width reads as itself: calling every
        // other type a content reference told a scenario writer about a column the store has not.
        var what = held == typeof(EntityId)
            ? "an entity ID"
            : held == typeof(ContentRef) ? "a content reference" : held.ToString();

        throw Refused(
            scenario, query,
            FormattableString.Invariant(
                $"{holder} '{query.Id}' holds {what} in field {query.Field}, and a claim's expected value is a number that means the same in every run"));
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

    private static InvalidOperationException Refused(
        ScenarioFile scenario, StateQuery query, string reason) =>
        new($"Cannot run '{scenario.Path}': it claims '{query}', and {reason}.");
}
