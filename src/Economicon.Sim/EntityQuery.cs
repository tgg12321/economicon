// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Sim;

/// <summary>
/// The entities of a world that have a given set of components, whatever else they have: what a module
/// gets back when it registers the set, and what its systems visit those entities through. A
/// <c>foreach</c> over it gives one <see cref="EntityRows"/> per archetype table that has the components
/// and holds an entity, the tables in the one order of their components' IDs and the rows of each in
/// ascending entity ID order (design section 4.3).
/// </summary>
public sealed class EntityQuery
{
    private readonly EntityTables _owner;

    // The tables whose archetypes have every component asked for, in the order tables are visited in.
    // Known once every module has registered: a later module may add an archetype the query matches.
    private ArchetypeTable[] _matched = [];

    internal EntityQuery(EntityTables owner, Component[] components)
    {
        _owner = owner;
        Components = components;
    }

    /// <summary>The components an entity has to have to be visited.</summary>
    internal Component[] Components { get; }

    /// <summary>
    /// How many archetype tables the query matches, empty ones included: what a caller that keeps something
    /// per table of a query needs before it visits any of them.
    /// </summary>
    internal int TableCount => _matched.Length;

    internal void Bind(ArchetypeTable[] matched) => _matched = matched;

    public Enumerator GetEnumerator() => new(this);

    /// <summary>Steps through the tables of a query that hold an entity.</summary>
    public ref struct Enumerator
    {
        private readonly EntityQuery _query;
        private int _at;

        internal Enumerator(EntityQuery query)
        {
            _query = query;
            _at = -1;
        }

        public readonly EntityRows Current
        {
            get
            {
                var table = _query._matched[_at];
                return new EntityRows(_query._owner, table.Number, table.Ids);
            }
        }

        public bool MoveNext()
        {
            var matched = _query._matched;
            while (++_at < matched.Length)
            {
                if (matched[_at].Ids.Length > 0)
                {
                    return true;
                }
            }

            return false;
        }
    }
}
