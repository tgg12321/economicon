// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Sim.Tests;

/// <summary>
/// A module of things that move and two publications of them: two fixed-point components and a count of
/// crates, spread over two archetypes, with a system that moves every caravan each tick and a publication
/// of the places and one of the loaded wagons. What a test of publishing entities needs, as
/// <see cref="PlacesModule"/> is for publishing a table store.
/// </summary>
internal sealed class CaravansModule : IModule
{
    /// <summary>The columns a publication of caravans copies, in the order a reader's row holds them.</summary>
    internal const int EastColumn = 0;
    internal const int NorthColumn = 1;
    internal const int CratesColumn = 2;

    internal static readonly NamespacedId EastId = new("caravans:east");
    internal static readonly NamespacedId NorthId = new("caravans:north");
    internal static readonly NamespacedId CratesId = new("caravans:crates");

    /// <summary>Where every caravan is: both archetypes, two fixed-point columns, the tick before's too.</summary>
    internal static readonly NamespacedId Places = new("caravans:places");

    /// <summary>The wagons alone, with their crates: the one archetype that has all three components.</summary>
    internal static readonly NamespacedId Loads = new("caravans:loads");

    public NamespacedId Id { get; } = new("caravans:mod");

    public ModuleVersion Version => new(1, 0, 0);

    public IReadOnlyList<NamespacedId> DependsOn => [];

    internal Component<Fixed64> East { get; private set; } = null!;

    internal Component<Fixed64> North { get; private set; } = null!;

    internal Component<long> Crates { get; private set; } = null!;

    /// <summary>Caravans with a place alone.</summary>
    internal Archetype Carts { get; private set; } = null!;

    /// <summary>Caravans with a place and crates, whose table comes first: its components' IDs sort first.</summary>
    internal Archetype Wagons { get; private set; } = null!;

    /// <summary>Every caravan: both archetypes.</summary>
    internal EntityQuery Caravans { get; private set; } = null!;

    /// <summary>Where the module's system leaves <paramref name="entity"/> on <paramref name="tick"/>.</summary>
    internal static Fixed64 EastOn(long tick, EntityId entity) =>
        Fixed64.FromRaw(((tick * 100) + entity.Slot) << 32);

    internal static Fixed64 NorthOn(long tick, EntityId entity) => -EastOn(tick, entity);

    /// <summary>How many crates the module's system leaves on a wagon on <paramref name="tick"/>.</summary>
    internal static long CratesOn(long tick, EntityId entity) => (tick * 1_000) + entity.Slot;

    public void Register(ModuleBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        East = builder.AddComponent<Fixed64>(EastId);
        North = builder.AddComponent<Fixed64>(NorthId);
        Crates = builder.AddComponent<long>(CratesId);
        Carts = builder.AddArchetype(East, North);
        Wagons = builder.AddArchetype(East, North, Crates);
        Caravans = builder.AddQuery(East);
        var loaded = builder.AddQuery(Crates);

        // In the Publish phase, so an entity spawned this tick is moved before the copy: the world applies
        // the tick's structural changes before the phase, and the copy runs after every system of it.
        builder.AddSystem(
            new SystemDeclaration(
                new NamespacedId("caravans:move"), SystemPhase.Publish, new Moving(this, loaded))
            {
                Writes = [EastId, NorthId, CratesId],
            });
        builder.AddPublication(new PublicationDeclaration(Places)
        {
            Components = [EastId, NorthId],
            Reads = [EastId, NorthId],
            PreviousValues = true,
        });
        builder.AddPublication(new PublicationDeclaration(Loads)
        {
            Components = [EastId, NorthId, CratesId],
            Reads = [EastId, NorthId, CratesId],
        });
    }

    private sealed class Moving(CaravansModule caravans, EntityQuery loaded) : ISystem
    {
        public void Run(in SystemContext context)
        {
            foreach (var rows in caravans.Caravans)
            {
                var east = caravans.East.Write(rows);
                var north = caravans.North.Write(rows);
                for (var row = 0; row < rows.Ids.Length; row++)
                {
                    east[row] = EastOn(context.Tick, rows.Ids[row]);
                    north[row] = NorthOn(context.Tick, rows.Ids[row]);
                }
            }

            foreach (var rows in loaded)
            {
                var crates = caravans.Crates.Write(rows);
                for (var row = 0; row < rows.Ids.Length; row++)
                {
                    crates[row] = CratesOn(context.Tick, rows.Ids[row]);
                }
            }
        }
    }
}
