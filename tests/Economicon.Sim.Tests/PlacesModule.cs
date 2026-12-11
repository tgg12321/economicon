// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Sim.Tests;

/// <summary>
/// A module with a table store of places and a publication of it: two fixed-point columns and a count, each
/// written by the module's own system every tick, and a publication naming all three. What a test of
/// registering a publication, subscribing to it and copying it needs.
/// </summary>
internal sealed class PlacesModule : IModule
{
    internal const int Rows = 3;

    /// <summary>The store's columns, in the order a reader's row holds them.</summary>
    internal const int EastColumn = 0;
    internal const int NorthColumn = 1;
    internal const int PeopleColumn = 2;

    internal static readonly NamespacedId Towns = new("places:towns");
    internal static readonly NamespacedId View = new("places:view");

    public NamespacedId Id { get; } = new("places:mod");

    public ModuleVersion Version => new(1, 0, 0);

    public IReadOnlyList<NamespacedId> DependsOn => [];

    /// <summary>What the module's system leaves in row <paramref name="row"/> on <paramref name="tick"/>.</summary>
    internal static Fixed64 EastOn(long tick, int row) => Fixed64.FromRaw((tick + 1) * (row + 1) << 32);

    internal static Fixed64 NorthOn(long tick, int row) => -EastOn(tick, row);

    internal static long PeopleOn(long tick, int row) => ((tick + 1) * 100) + row;

    public void Register(ModuleBuilder builder)
    {
        var towns = builder.AddTableStore(Towns, Rows, typeof(Fixed64), typeof(Fixed64), typeof(long));
        builder.AddSystem(
            new SystemDeclaration(new NamespacedId("places:settle"), SystemPhase.Update, new Settling(towns))
            {
                Writes = [Towns],
            });
        builder.AddPublication(new PublicationDeclaration(
            View,
            new PublishedColumn(Towns, EastColumn),
            new PublishedColumn(Towns, NorthColumn),
            new PublishedColumn(Towns, PeopleColumn))
        {
            Reads = [Towns],
        });
    }

    private sealed class Settling(TableStore towns) : ISystem
    {
        public void Run(in SystemContext context)
        {
            var east = towns.Write<Fixed64>(EastColumn);
            var north = towns.Write<Fixed64>(NorthColumn);
            var people = towns.Write<long>(PeopleColumn);
            for (var row = 0; row < towns.RowCount; row++)
            {
                east[row] = EastOn(context.Tick, row);
                north[row] = NorthOn(context.Tick, row);
                people[row] = PeopleOn(context.Tick, row);
            }
        }
    }
}
