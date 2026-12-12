// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Sim.Tests;

/// <summary>
/// A module with a table store of places and a publication of it: two fixed-point columns and a count, each
/// written by the module's own system every tick, and a publication naming all three. What a test of
/// registering a publication, subscribing to it and copying it needs.
/// </summary>
internal sealed class PlacesModule(int rowCount = PlacesModule.Rows) : IModule
{
    /// <summary>The rows the store has unless a test asks for more.</summary>
    internal const int Rows = 3;

    /// <summary>The store's columns, in the order a reader's row holds them.</summary>
    internal const int EastColumn = 0;
    internal const int NorthColumn = 1;
    internal const int PeopleColumn = 2;

    /// <summary>The people a correction of the Publish phase adds to every row, after the settle.</summary>
    internal const long Correction = 1;

    internal static readonly NamespacedId Towns = new("places:towns");
    internal static readonly NamespacedId View = new("places:view");

    public NamespacedId Id { get; } = new("places:mod");

    public ModuleVersion Version => new(1, 0, 0);

    public IReadOnlyList<NamespacedId> DependsOn => [];

    /// <summary>
    /// The store of the world this module last registered itself with, for a test that has to reach it from
    /// outside a system - which nothing a publication is handed can (see <see cref="StoreWritingPlaceWriter"/>).
    /// </summary>
    internal TableStore Table { get; private set; } = null!;

    /// <summary>What the module's system leaves in row <paramref name="row"/> on <paramref name="tick"/>.</summary>
    internal static Fixed64 EastOn(long tick, int row) => Fixed64.FromRaw((tick + 1) * (row + 1) << 32);

    internal static Fixed64 NorthOn(long tick, int row) => -EastOn(tick, row);

    /// <summary>
    /// What the module's two systems leave between them: the settle in Update and the correction the
    /// Publish phase makes, which is what a view must be handed (the copy runs after both).
    /// </summary>
    internal static long PeopleOn(long tick, int row) => SettledPeopleOn(tick, row) + Correction;

    public void Register(ModuleBuilder builder)
    {
        var towns = builder.AddTableStore(Towns, rowCount, typeof(Fixed64), typeof(Fixed64), typeof(long));
        Table = towns;
        builder.AddSystem(
            new SystemDeclaration(new NamespacedId("places:settle"), SystemPhase.Update, new Settling(towns))
            {
                Writes = [Towns],
            });
        builder.AddSystem(
            new SystemDeclaration(
                new NamespacedId("places:correct"), SystemPhase.Publish, new Correcting(towns))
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

    private static long SettledPeopleOn(long tick, int row) => ((tick + 1) * 100) + row;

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
                people[row] = SettledPeopleOn(context.Tick, row);
            }
        }
    }

    private sealed class Correcting(TableStore towns) : ISystem
    {
        public void Run(in SystemContext context)
        {
            var people = towns.Write<long>(PeopleColumn);
            for (var row = 0; row < people.Length; row++)
            {
                people[row] += Correction;
            }
        }
    }
}
