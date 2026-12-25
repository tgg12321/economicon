// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using System.Globalization;
using System.Runtime.InteropServices;

namespace Economicon.Core;

/// <summary>
/// One query over a world's state, read from the text that names it: a store's <c>pack:name</c> followed by
/// as much of a row and a field as the asker wants, an entity on its own, or a metric series after the word
/// <c>metric</c>. The separator is a slash, which no ID may hold, so the parts alone tell every shape apart.
/// Scenario files, state inspection and watches read this one form, and the text a parsed query prints is
/// the text it was written in.
/// </summary>
[StructLayout(LayoutKind.Auto)]
public readonly record struct StateQuery
{
    /// <summary>The shape that names one field of a row, the only shape that names a single value.</summary>
    public const string Form = "pack:name/row/field";

    /// <summary>The same shape for a component, whose row is named by the entity that holds it.</summary>
    public const string EntityForm = "pack:name/" + EntityId.Form + "/field";

    /// <summary>The shape that names a metric series.</summary>
    public const string SeriesForm = SeriesKind + "/pack:name";

    /// <summary>The shape that names one def of the content the world was built from.</summary>
    public const string DefForm = DefKind + "/pack:name";

    /// <summary>The shape that names the whole ID table, which is the word on its own.</summary>
    public const string IdsForm = IdsKind;

    /// <summary>The shape that names every metric series the world holds, which is the word on its own.</summary>
    public const string MetricsForm = MetricsKind;

    /// <summary>The shape that names every inspector view the world holds, which is the word on its own.</summary>
    public const string ViewsForm = ViewsKind;

    /// <summary>The shape that names one inspector view's rows.</summary>
    public const string ViewForm = ViewKind + "/pack:name";

    // The words that make a first part a kind and not a store. No pack ID can be mistaken for one, since an
    // ID holds a colon and these do not: a pack really called "metric" still names its own stores.
    private const string SeriesKind = "metric";

    private const string MetricsKind = "metrics";

    private const string DefKind = "def";

    private const string IdsKind = "ids";

    private const string ViewsKind = "views";

    private const string ViewKind = "view";

    private const char Separator = '/';

    // Every printed entity ID holds this, and no row index or ID does, so the mark alone says which it is.
    private const char ReuseMark = '#';

    // Three is the most any shape has: a store, a row or entity, and a field.
    private const int MostPartsAQueryHas = 3;

    private StateQuery(StateQueryShape shape, NamespacedId id, int row, EntityId? entity, int field)
    {
        Shape = shape;
        Id = id;
        Row = row;
        Entity = entity;
        Field = field;
    }

    /// <summary>Every shape of the form, as a reader types it: help and the format document list these.</summary>
    /// <remarks>An <see cref="ImmutableArray{T}"/> because a static array's elements can be changed
    /// through it, and nothing a query is read against may change while a world runs.</remarks>
    public static ImmutableArray<string> Forms { get; } =
    [
        "pack:name",
        "pack:name/row",
        Form,
        EntityId.Form,
        "pack:name/" + EntityId.Form,
        EntityForm,
        SeriesForm,
        DefForm,
        IdsForm,
        MetricsForm,
        ViewsForm,
        ViewForm,
    ];

    /// <summary>What the query names, and so what answering it reads.</summary>
    public StateQueryShape Shape { get; }

    /// <summary>
    /// The store the query is about, or the metric series when <see cref="Shape"/> is
    /// <see cref="StateQueryShape.Series"/>. An entity on its own is about no store, so this is the default.
    /// </summary>
    public NamespacedId Id { get; }

    /// <summary>Which row of a table store, when the query names a row by its index.</summary>
    public int Row { get; }

    /// <summary>Which entity, when the query names one in place of a row index.</summary>
    public EntityId? Entity { get; }

    /// <summary>Which field of the row, when the query names one.</summary>
    public int Field { get; }

    /// <summary>Whether the query names an entity and not a row index.</summary>
    public bool NamesAnEntity => Entity.HasValue;

    /// <summary>
    /// The query that names one field of one row of a table store, which is the one shape that names a
    /// single value. A watch names each value it compares this way, so a change it logs reads as the text
    /// someone would have typed to ask for that value.
    /// </summary>
    /// <param name="store">The table store the row is in.</param>
    /// <param name="row">Which row of it, from 0.</param>
    /// <param name="field">Which column of that row, from 0.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="row"/> or <paramref name="field"/> is negative.</exception>
    public static StateQuery OfAField(NamespacedId store, int row, int field)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(row);
        ArgumentOutOfRangeException.ThrowIfNegative(field);

        return new StateQuery(StateQueryShape.Field, store, row, null, field);
    }

    /// <summary>The same for one field of the component row an entity holds.</summary>
    /// <param name="store">The component the entity holds a row of.</param>
    /// <param name="entity">The entity whose row it is.</param>
    /// <param name="field">Which field of that row, from 0.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="field"/> is negative.</exception>
    public static StateQuery OfAField(NamespacedId store, EntityId entity, int field)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(field);

        return new StateQuery(StateQueryShape.Field, store, 0, entity, field);
    }

    /// <summary>
    /// Reads the query <paramref name="text"/> names, or says in plain words why it is none. Everything the
    /// text alone can be wrong about is refused here; whether a world holds what the query names is for
    /// whoever answers it.
    /// </summary>
    /// <param name="text">The text to read.</param>
    /// <param name="query">The query the text names, or the default value when it names none.</param>
    /// <returns>
    /// <see langword="null"/> when <paramref name="text"/> is a query, else the reason it is not, naming the
    /// part that is wrong and the form that was expected.
    /// </returns>
    public static string? ReasonItIsNotAQuery(string? text, out StateQuery query)
    {
        query = default;
        if (string.IsNullOrWhiteSpace(text))
        {
            return "it is empty, and a query names a store, a row, a field, an entity, a metric series, "
                + "a def or the ID table";
        }

        var parts = text.Split(Separator);
        for (var part = 0; part < parts.Length; part++)
        {
            if (parts[part].Length == 0)
            {
                return FormattableString.Invariant(
                    $"its part {part + 1} is empty, and every part of a query names something");
            }
        }

        return parts[0] switch
        {
            SeriesKind => ASeries(parts, out query),
            DefKind => ADef(parts, out query),
            IdsKind => TheIdTable(parts, out query),
            MetricsKind => EveryMetricSeries(parts, out query),
            ViewsKind => EveryInspectorView(parts, out query),
            ViewKind => AnInspectorView(parts, out query),
            _ => parts[0].Contains(ReuseMark, StringComparison.Ordinal)
                ? AnEntityOnItsOwn(parts, out query)
                : OfAStore(parts, out query),
        };
    }

    /// <summary>The query as the text it was read from, which is the text it is written back as.</summary>
    public override string ToString() => Shape switch
    {
        StateQueryShape.Store => Id.ToString(),
        StateQueryShape.Row => Entity.HasValue
            ? FormattableString.Invariant($"{Id}{Separator}{Entity.Value}")
            : FormattableString.Invariant($"{Id}{Separator}{Row}"),
        StateQueryShape.Entity => Entity.HasValue ? Entity.Value.ToString() : "",
        StateQueryShape.Series => FormattableString.Invariant($"{SeriesKind}{Separator}{Id}"),
        StateQueryShape.Def => FormattableString.Invariant($"{DefKind}{Separator}{Id}"),
        StateQueryShape.Ids => IdsKind,
        StateQueryShape.Metrics => MetricsKind,
        StateQueryShape.Views => ViewsKind,
        StateQueryShape.View => FormattableString.Invariant($"{ViewKind}{Separator}{Id}"),
        _ => Entity.HasValue
            ? FormattableString.Invariant($"{Id}{Separator}{Entity.Value}{Separator}{Field}")
            : FormattableString.Invariant($"{Id}{Separator}{Row}{Separator}{Field}"),
    };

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
