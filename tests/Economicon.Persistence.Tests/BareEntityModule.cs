// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Sim;

namespace Economicon.Persistence.Tests;

/// <summary>
/// The world of the adversary's bare-entity probe, written exactly as a mod could write it
/// (work/m2-snapshots/progress.md, T12): one table store, an archetype of no components at all, a query of
/// no components, and a system that spawns one entity of that archetype in each of the world's first three
/// ticks and writes how many rows its query visits. A world of it is refused where the archetype is
/// registered, so no tick of it runs and its entities never reach a snapshot.
/// </summary>
internal sealed class BareEntityModule : IModule
{
    /// <summary>The ID of the module's one store, the only place a world of it could hold a row.</summary>
    internal static readonly NamespacedId CountedId = new("b:counted");

    /// <summary>The ID of the system that spawns the bare entities and counts the rows it can see.</summary>
    internal static readonly NamespacedId CountingId = new("b:counting");

    /// <summary>How many bare entities the module spawns: one in each of the world's first ticks.</summary>
    private const int BareEntities = 3;

    public NamespacedId Id { get; } = new("b:bare");

    public ModuleVersion Version => new(1, 0, 0);

    public IReadOnlyList<NamespacedId> DependsOn => [];

    public void Register(ModuleBuilder builder)
    {
        var counted = builder.AddTableStore(CountedId, rowCount: 1, typeof(long));
        var everything = builder.AddQuery();
        var bare = builder.AddArchetype();
        builder.AddSystem(new SystemDeclaration(
            CountingId,
            SystemPhase.Update,
            new ContextSystem((in SystemContext context) =>
            {
                // The tick and the rows the world holds, so the state hash of a tick differs between a world
                // that has the bare entities' rows and one that does not.
                var rows = 0;
                foreach (var table in everything)
                {
                    rows += table.Ids.Length;
                }

                counted.Write<long>(0)[0] = (context.Tick * 10) + rows;
                if (context.Tick < BareEntities)
                {
                    context.Spawn(bare);
                }
            }))
        {
            Writes = [CountedId],
        });
    }
}
