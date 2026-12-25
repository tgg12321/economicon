// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;

namespace Economicon.Core;

/// <summary>
/// Reading each shape of a state query out of the parts its text was split into: what every shape may hold
/// after its first part, and the reason in plain words where it holds something else. In a file of its own
/// because the forms outgrew one (<see cref="StateQuery.ReasonItIsNotAQuery"/> dispatches to these).
/// </summary>
public readonly partial record struct StateQuery
{
    // metric/pack:name and nothing else: the word on its own names no series, and a series has no row or
    // field to follow it.
    private static string? ASeries(string[] parts, out StateQuery query)
    {
        query = default;
        if (parts.Length != 2)
        {
            return $"'{SeriesKind}' names a metric series, '{SeriesForm}', and nothing more";
        }

        if (NamespacedId.ReasonItIsNotAnId(parts[1]) is { } reason)
        {
            return $"its metric series '{parts[1]}' must be a 'pack:name' ID: {reason}";
        }

        query = new StateQuery(StateQueryShape.Series, new NamespacedId(parts[1]), 0, null, 0);
        return null;
    }

    // def/pack:name and nothing else: a def is read whole, so it has no row or field to follow it.
    private static string? ADef(string[] parts, out StateQuery query)
    {
        query = default;
        if (parts.Length != 2)
        {
            return $"'{DefKind}' names one def, '{DefForm}', and nothing more";
        }

        if (NamespacedId.ReasonItIsNotAnId(parts[1]) is { } reason)
        {
            return $"its def '{parts[1]}' must be a 'pack:name' ID: {reason}";
        }

        query = new StateQuery(StateQueryShape.Def, new NamespacedId(parts[1]), 0, null, 0);
        return null;
    }

    // The views of the world it is asked of, so the word names them on its own: which views a world has is
    // what a reader asks before it asks for the rows of one.
    // metrics and nothing else: the listing is of every series the world holds, so there is nothing of one
    // series to name after it.
    private static string? EveryMetricSeries(string[] parts, out StateQuery query)
    {
        query = default;
        if (parts.Length != 1)
        {
            return $"'{MetricsKind}' names every metric series, '{MetricsForm}', and nothing more";
        }

        query = new StateQuery(StateQueryShape.Metrics, default, 0, null, 0);
        return null;
    }

    // systems and nothing else: the listing is of every system the world runs, so there is nothing of one
    // system to name after it.
    private static string? EverySystem(string[] parts, out StateQuery query)
    {
        query = default;
        if (parts.Length != 1)
        {
            return $"'{SystemsKind}' names every system of the world, '{SystemsForm}', and nothing more";
        }

        query = new StateQuery(StateQueryShape.Systems, default, 0, null, 0);
        return null;
    }

    private static string? EveryInspectorView(string[] parts, out StateQuery query)
    {
        query = default;
        if (parts.Length != 1)
        {
            return $"'{ViewsKind}' names every inspector view, '{ViewsForm}', and nothing more";
        }

        query = new StateQuery(StateQueryShape.Views, default, 0, null, 0);
        return null;
    }

    // view/pack:name and nothing else: a view's rows are what its module writes, so there is no row or field
    // of it to name.
    private static string? AnInspectorView(string[] parts, out StateQuery query)
    {
        query = default;
        if (parts.Length != 2)
        {
            return $"'{ViewKind}' names one inspector view, '{ViewForm}', and nothing more";
        }

        if (NamespacedId.ReasonItIsNotAnId(parts[1]) is { } reason)
        {
            return $"its inspector view '{parts[1]}' must be a 'pack:name' ID: {reason}";
        }

        query = new StateQuery(StateQueryShape.View, new NamespacedId(parts[1]), 0, null, 0);
        return null;
    }

    // The ID table is the whole table of the world it is asked of, so the word names it on its own.
    private static string? TheIdTable(string[] parts, out StateQuery query)
    {
        query = default;
        if (parts.Length != 1)
        {
            return $"'{IdsKind}' names the whole ID table, '{IdsForm}', and nothing more";
        }

        query = new StateQuery(StateQueryShape.Ids, default, 0, null, 0);
        return null;
    }

    // An entity with no store before it, which is every component it is in. A field after it would be a
    // field of no store, so the refusal points at the two forms that do name one.
    private static string? AnEntityOnItsOwn(string[] parts, out StateQuery query)
    {
        query = default;
        if (parts.Length != 1)
        {
            return $"its first part '{parts[0]}' is an entity, and an entity is named on its own, "
                + $"'{EntityId.Form}', or after the store of its component, '{EntityForm}'";
        }

        if (ReasonItIsNotAnEntity(parts[0], out var entity) is { } reason)
        {
            return reason;
        }

        query = new StateQuery(StateQueryShape.Entity, default, 0, entity, 0);
        return null;
    }

    private static string? OfAStore(string[] parts, out StateQuery query)
    {
        query = default;
        if (parts.Length > MostPartsAQueryHas)
        {
            return FormattableString.Invariant(
                $"it is in {parts.Length} parts and a query is in at most {MostPartsAQueryHas}, '{Form}'");
        }

        if (NamespacedId.ReasonItIsNotAnId(parts[0]) is { } notAnId)
        {
            return $"its store '{parts[0]}' must be a 'pack:name' ID: {notAnId}";
        }

        var store = new NamespacedId(parts[0]);
        if (parts.Length == 1)
        {
            query = new StateQuery(StateQueryShape.Store, store, 0, null, 0);
            return null;
        }

        if (ARowOrAnEntity(parts[1], out var row, out var entity) is { } notARow)
        {
            return notARow;
        }

        if (parts.Length == 2)
        {
            query = new StateQuery(StateQueryShape.Row, store, row, entity, 0);
            return null;
        }

        if (!AWholeNumberFromZero(parts[2], out var field))
        {
            return $"its field '{parts[2]}' must be a whole number from 0";
        }

        query = new StateQuery(StateQueryShape.Field, store, row, entity, field);
        return null;
    }

    // The middle part is a row of a table store or the entity of a component.
    private static string? ARowOrAnEntity(string part, out int row, out EntityId? entity)
    {
        entity = null;
        if (AWholeNumberFromZero(part, out row))
        {
            return null;
        }

        if (!part.Contains(ReuseMark, StringComparison.Ordinal))
        {
            return $"its row or entity '{part}' must be a whole number from 0, as a row of a table store is, "
                + $"or an entity's '{EntityId.Form}', as a component's entity is";
        }

        if (ReasonItIsNotAnEntity(part, out var named) is { } reason)
        {
            return reason;
        }

        entity = named;
        return null;
    }

    // What the text alone says an entity cannot be. A live entity's reuse counter is odd, so an even one
    // names state no world can ever hold, which is a mistake in the text and not an answer of "not there".
    private static string? ReasonItIsNotAnEntity(string part, out EntityId entity)
    {
        if (!EntityId.TryParse(part, out entity))
        {
            return $"its entity '{part}' must be an entity's '{EntityId.Form}', both whole numbers from 0";
        }

        if (entity.Reuse % 2 != 0)
        {
            return null;
        }

        var reuse = entity.Reuse.ToString(CultureInfo.InvariantCulture);
        return $"its entity '{part}' can never be alive in any world: a live entity's reuse counter is odd, "
            + $"and {reuse} is even";
    }

    // Digits and nothing else: no sign, no space, no thousands separator, so one text reads one way in
    // every language.
    private static bool AWholeNumberFromZero(string text, out int value) =>
        int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out value);
}
