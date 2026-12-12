// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;
using Economicon.Core;

namespace Economicon.Sim;

/// <summary>
/// The engine module that runs the <c>publish-load</c> world: 100,000 entities in four archetypes, each
/// carrying a place of two fixed-point values that a tick moves, 1,000 spawns and 1,000 removals a tick, and
/// a publication of those places with the values of the tick before beside them
/// (work/m4-publication/goal.md, <c>Performance</c>). A host builds a world from it at the scenario's size
/// or at any other; the publication is registered through the same <see cref="ModuleBuilder"/> call a mod's
/// would be.
/// </summary>
public sealed class PublishLoadModule : IModule
{
    /// <summary>The entities the scenario's world holds, which is <c>core-load</c>'s own count.</summary>
    public const int ScenarioEntities = CoreLoadModule.ScenarioEntities;

    /// <summary>How many of them one of its ticks removes, and how many it spawns in their place.</summary>
    public const int ScenarioChurnPerTick = CoreLoadModule.ScenarioChurnPerTick;

    /// <summary>The archetypes the load spreads its entities over, as <c>core-load</c> does.</summary>
    public const int Archetypes = CoreLoadModule.Archetypes;

    /// <summary>The place's two values, in the order a reader's row holds them.</summary>
    public const int EastColumn = 0;
    public const int NorthColumn = 1;

    // The pack the scenario, this module, its systems, components and the publication are all named in: the
    // engine's own reserved pack, which is what econ bench names its scenarios in too.
    private const string Pack = PackManifest.ReservedId;

    /// <summary>The scenario's own size.</summary>
    public PublishLoadModule()
        : this(ScenarioEntities, ScenarioChurnPerTick)
    {
    }

    /// <summary>
    /// A load of <paramref name="entities"/> entities that removes and spawns <paramref name="churnPerTick"/>
    /// of them a tick, for a caller that wants the scenario's shape without its size: a tick moves, spawns,
    /// removes and publishes the same way at any size.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">
    /// Too few entities or too little churn to spread over the archetypes.
    /// </exception>
    /// <exception cref="ArgumentException">
    /// The entities do not spread evenly over the archetypes, the churn does not spread evenly over them, or
    /// the entities are not a whole number of fill ticks.
    /// </exception>
    public PublishLoadModule(int entities, int churnPerTick)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(entities, Archetypes);
        ArgumentOutOfRangeException.ThrowIfLessThan(churnPerTick, Archetypes);
        CheckTheSizeSpreads(entities, churnPerTick);

        Entities = entities;
        ChurnPerTick = churnPerTick;
    }

    // Made where they are asked for and never held in a static field: this is a simulation assembly, where
    // all state belongs to a World (the determinism rule, pinned by SimStaticStateTests).
    /// <summary>The ID of the first fixed-point value of the place every archetype carries.</summary>
    public static NamespacedId EastId => new($"{Pack}:publish-load-east");

    /// <summary>The ID of the second fixed-point value of that place.</summary>
    public static NamespacedId NorthId => new($"{Pack}:publish-load-north");

    /// <summary>The ID of the count two of the archetypes carry, which spreads the entities over tables.</summary>
    public static NamespacedId WeightId => new($"{Pack}:publish-load-weight");

    /// <summary>The ID of the second such count, which two other archetypes carry.</summary>
    public static NamespacedId AgeId => new($"{Pack}:publish-load-age");

    /// <summary>
    /// The ID a view subscribes to: the publication of every entity's place, with the values of the tick
    /// before beside them, so a frame between two ticks can blend between them.
    /// </summary>
    public static NamespacedId PlacesId => new($"{Pack}:publish-load-places");

    /// <summary>The ID of the system that moves every entity's place.</summary>
    public static NamespacedId MoveId => new($"{Pack}:publish-load-move");

    /// <summary>The ID of the system that records the tick's removals and spawns.</summary>
    public static NamespacedId ChurnId => new($"{Pack}:publish-load-churn");

    /// <summary>The module's ID: what a mod names to depend on it.</summary>
    public NamespacedId Id { get; } = new($"{Pack}:publish-load");

    public ModuleVersion Version => new(1, 0, 0);

    /// <summary>Nothing: the load is the engine's own and reads no other module's parts.</summary>
    public IReadOnlyList<NamespacedId> DependsOn => [];

    /// <summary>The entities the load's world holds once it is filled.</summary>
    public int Entities { get; }

    /// <summary>How many of them one tick removes, and how many it spawns in their place.</summary>
    public int ChurnPerTick { get; }

    /// <summary>
    /// The entities of each archetype, which is the rows of each of the world's tables: a world built with
    /// this many starting rows never grows a table.
    /// </summary>
    public int EntitiesPerArchetype => Entities / Archetypes;

    /// <summary>
    /// The ticks a new world takes to reach <see cref="Entities"/>, each spawning <see cref="ChurnPerTick"/>
    /// entities and removing none. They are a world's setup and not a tick a pass measures.
    /// </summary>
    public int FillTicks => Entities / ChurnPerTick;

    /// <summary>
    /// Makes the load for the world being built - its components and tables are that world's - adds the
    /// move and the churn, and registers the publication of every entity's place.
    /// </summary>
    public void Register(ModuleBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        var load = new PublishLoad(builder, ChurnPerTick / Archetypes, FillTicks);
        builder.AddSystem(
            new SystemDeclaration(MoveId, SystemPhase.Update, new MoveSystem(load))
            {
                Writes = [EastId, NorthId],
            });

        // A spawn and a removal write every component of their entity's archetype, and the churn reaches all
        // four archetypes, so it declares all four components.
        builder.AddSystem(
            new SystemDeclaration(ChurnId, SystemPhase.PostUpdate, new ChurnSystem(load))
            {
                Writes = [EastId, NorthId, WeightId, AgeId],
            });

        // Beside the components it copies, by the module that owns them: the module that owns the state is
        // the one that says what may be watched (work/m4-publication/progress.md, T6).
        builder.AddPublication(new PublicationDeclaration(PlacesId)
        {
            Components = [EastId, NorthId],
            Reads = [EastId, NorthId],
            PreviousValues = true,
        });
    }

    private static void CheckTheSizeSpreads(int entities, int churnPerTick)
    {
        if (entities % Archetypes == 0 && churnPerTick % Archetypes == 0 && entities % churnPerTick == 0)
        {
            return;
        }

        throw new ArgumentException(
            FormattableString.Invariant(
                $"A load of {entities} entities churning {churnPerTick} of them a tick does not spread: the entities and the churn must both be a multiple of {Archetypes} archetypes, and the entities a whole number of ticks of the churn."),
            nameof(entities));
    }

    // The system that moves every entity's place.
    private sealed class MoveSystem(PublishLoad load) : ISystem
    {
        public void Run(in SystemContext context) => load.Move();
    }

    // The system that records the tick's removals and spawns.
    private sealed class ChurnSystem(PublishLoad load) : ISystem
    {
        public void Run(in SystemContext context) => load.Churn(in context);
    }
}
