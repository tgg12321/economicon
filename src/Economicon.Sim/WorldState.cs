// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Sim;

/// <summary>
/// Which store of a running world answers a <see cref="StateQuery"/>, and in plain words why none does. A
/// scenario claim, a state answer and a watch all name state the same way, so they all refuse a query the
/// world cannot answer in the same words, from here.
/// </summary>
public static class WorldState
{
    /// <summary>
    /// The store that answers <paramref name="query"/>, or <see langword="null"/> with the reason none does.
    /// </summary>
    /// <param name="world">The world to look in, between two of its ticks.</param>
    /// <param name="query">What is named. It must name a store, so neither an entity on its own nor a series.</param>
    /// <param name="pageSize">How many store IDs a refusal may list before it says how many more there are.</param>
    /// <param name="whyNot">
    /// Why no store answers the query, as a clause to read after what was asked ("the world has no store
    /// 'a:b'. It has: ..."), or <see langword="null"/> when one does.
    /// </param>
    /// <returns>The store, or <see langword="null"/>.</returns>
    /// <exception cref="ArgumentException">
    /// The query names an entity on its own or a metric series, neither of which is one store of a world.
    /// </exception>
    public static IStateStore? WhatAnswers(World world, StateQuery query, int pageSize, out string? whyNot)
    {
        ArgumentNullException.ThrowIfNull(world);
        if (query.Shape is StateQueryShape.Entity or StateQueryShape.Series
            or StateQueryShape.Def or StateQueryShape.Ids or StateQueryShape.Metrics
            or StateQueryShape.Views or StateQueryShape.View or StateQueryShape.Systems)
        {
            throw new ArgumentException(
                FormattableString.Invariant(
                    $"Query '{query}' names an entity, a metric series, a def, the ID table, an inspector view or the world's systems, which is no one store of a world."),
                nameof(query));
        }

        if (TheStore(world, query.Id) is not { } store)
        {
            whyNot = FormattableString.Invariant(
                $"the world has no store '{query.Id}'. It has: {StoresOf(world, pageSize)}");

            return null;
        }

        whyNot = query.NamesAnEntity ? WhyItHoldsNoEntity(store, query) : WhyItHoldsNoRow(store, query);

        return whyNot is null ? store : null;
    }

    private static IStateStore? TheStore(World world, NamespacedId id)
    {
        for (var order = 0; order < world.StoreCount; order++)
        {
            var store = world.GetStore(order);
            if (store.Id == id)
            {
                return store;
            }
        }

        return null;
    }

    private static string? WhyItHoldsNoEntity(IStateStore store, StateQuery query) => store switch
    {
        Component => null,
        TableStore => $"store '{query.Id}' is a table store: name a row of it, '{StateQuery.Form}', "
            + "and not an entity",
        _ => NeitherKindOfStore(query),
    };

    private static string? WhyItHoldsNoRow(IStateStore store, StateQuery query) => store switch
    {
        TableStore => null,
        Component => $"store '{query.Id}' is an entity component: name an entity of it, "
            + $"'{StateQuery.EntityForm}', and not a row",
        _ => NeitherKindOfStore(query),
    };

    // A world's own store of entity IDs is neither kind: it is in the trail and the snapshot, and nothing
    // that names a row or an entity names anything in it.
    private static string NeitherKindOfStore(StateQuery query) =>
        $"store '{query.Id}' is neither a table store nor an entity component, so it has no row and no "
        + "entity to name";

    // Bounded, as every list the engine prints is (.claude/rules/visibility.md): a world of many stores names
    // a page of them and says how many there are in all.
    /// <summary>
    /// A page of <paramref name="count"/> names for a refusal to say what there is instead, the one at each
    /// index from <paramref name="nameOf"/>, and how many there are in all when the page does not reach them.
    /// </summary>
    internal static string NamesOnAPage(int count, int pageSize, Func<int, string> nameOf)
    {
        var listed = new List<string>(int.Min(pageSize, count));
        for (var index = 0; index < count && index < pageSize; index++)
        {
            listed.Add(nameOf(index));
        }

        var named = string.Join(", ", listed);

        return count <= pageSize
            ? named
            : FormattableString.Invariant($"{named} and {count - pageSize} more of {count}");
    }

    private static string StoresOf(World world, int pageSize) =>
        NamesOnAPage(world.StoreCount, pageSize, order => world.GetStore(order).Id.ToString());
}
