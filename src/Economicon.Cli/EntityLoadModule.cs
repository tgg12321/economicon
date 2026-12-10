// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Sim;

namespace Economicon.Cli;

/// <summary>
/// The engine module that runs the <c>entity-load</c> scenario: one system that updates a component of every
/// entity and one that removes and spawns entities through the world's command buffer, over three components
/// in four archetypes. A host builds a world from it - the benchmark suite and a test do - and a mod that
/// wants to run beside it names this module's ID as a dependency and its systems' IDs in a constraint.
/// </summary>
public sealed class EntityLoadModule : IModule
{
    /// <summary>The entities the scenario's world holds (goal.md, <c>Performance</c>).</summary>
    public const int ScenarioEntities = 100_000;

    /// <summary>How many of them one of its ticks removes, and how many it spawns in their place.</summary>
    public const int ScenarioChurnPerTick = 1_000;

    /// <summary>
    /// The archetypes the load spreads its entities over: the four sets of its three components that have
    /// the counter, which is the shape the layout spike measured (progress.md, T1).
    /// </summary>
    public const int Archetypes = 4;

    /// <summary>The pack the scenario, this module, its systems and its components are all named in.</summary>
    private const string Pack = EngineSuite.Name;

    // Removals come half from the lowest tenth of a table (EntityLoad), so that tenth needs a row for each.
    private const int LowestBandInTenths = 10;

    /// <summary>The scenario's own size.</summary>
    public EntityLoadModule()
        : this(ScenarioEntities, ScenarioChurnPerTick)
    {
    }

    /// <summary>
    /// A load of <paramref name="entities"/> entities that removes and spawns <paramref name="churnPerTick"/>
    /// of them a tick, for a caller that wants the scenario's shape without its size: a tick spawns, removes,
    /// updates and hashes the same way at any size.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">Too few entities or too little churn to spread.</exception>
    /// <exception cref="ArgumentException">
    /// The entities do not spread evenly over the archetypes, the churn does not spread evenly over the
    /// tables and their two bands, the entities are not a whole number of fill ticks, or a table's lowest
    /// tenth is smaller than the rows a tick removes from it.
    /// </exception>
    public EntityLoadModule(int entities, int churnPerTick)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(entities, Archetypes);
        ArgumentOutOfRangeException.ThrowIfLessThan(churnPerTick, Archetypes * 2);
        CheckTheSizeSpreads(entities, churnPerTick);

        Entities = entities;
        ChurnPerTick = churnPerTick;
    }

    /// <summary>The ID of the counter every tick adds to: the one component every archetype has.</summary>
    public static NamespacedId CounterId { get; } = new($"{Pack}:entity-load-counter");

    /// <summary>The ID of the sixteen-byte component two of the archetypes have.</summary>
    public static NamespacedId ExtentId { get; } = new($"{Pack}:entity-load-extent");

    /// <summary>The ID of the second eight-byte component two of the archetypes have.</summary>
    public static NamespacedId WeightId { get; } = new($"{Pack}:entity-load-weight");

    /// <summary>The ID of the system that updates every entity's counter.</summary>
    public static NamespacedId UpdateId { get; } = new($"{Pack}:entity-load-update");

    /// <summary>The ID of the system that records the tick's removals and spawns.</summary>
    public static NamespacedId ChurnId { get; } = new($"{Pack}:entity-load-churn");

    /// <summary>The module's ID: what a mod names to depend on it.</summary>
    public NamespacedId Id { get; } = new($"{Pack}:entity-load");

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
    /// Makes the load for the world being built - its components and tables are that world's - and adds its
    /// two systems: the update in <see cref="SystemPhase.Update"/> and the churn in
    /// <see cref="SystemPhase.PostUpdate"/>, both before the world applies the tick's structural changes.
    /// </summary>
    public void Register(ModuleBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        var load = new EntityLoad(builder, ChurnPerTick / Archetypes, FillTicks);
        builder.AddSystem(
            new SystemDeclaration(UpdateId, SystemPhase.Update, new UpdateSystem(load))
            {
                Writes = [CounterId],
            });

        // A spawn and a removal write every component of their entity's archetype (progress.md, T7), and the
        // churn reaches all four archetypes, so it declares all three components.
        builder.AddSystem(
            new SystemDeclaration(ChurnId, SystemPhase.PostUpdate, new ChurnSystem(load))
            {
                Writes = [CounterId, ExtentId, WeightId],
            });
    }

    private static void CheckTheSizeSpreads(int entities, int churnPerTick)
    {
        if (entities % Archetypes != 0 || churnPerTick % (Archetypes * 2) != 0 || entities % churnPerTick != 0)
        {
            throw new ArgumentException(
                $"A load of {entities} entities churning {churnPerTick} of them a tick does not spread: the "
                + $"entities must be a multiple of {Archetypes} archetypes and a whole number of ticks of the "
                + $"churn, and the churn a multiple of {Archetypes * 2} (two bands of each table).",
                nameof(entities));
        }

        var removedFromTheLowestBand = churnPerTick / Archetypes / 2;
        var lowestBand = entities / Archetypes / LowestBandInTenths;
        if (lowestBand < removedFromTheLowestBand)
        {
            throw new ArgumentException(
                $"A load of {entities} entities cannot remove {removedFromTheLowestBand} rows a tick from the "
                + $"lowest tenth of each of its tables: that tenth holds {lowestBand} rows.",
                nameof(churnPerTick));
        }
    }

    // The system that updates every entity's counter.
    private sealed class UpdateSystem(EntityLoad load) : ISystem
    {
        public void Run(in SystemContext context) => load.Update(in context);
    }

    // The system that records the tick's removals and spawns.
    private sealed class ChurnSystem(EntityLoad load) : ISystem
    {
        public void Run(in SystemContext context) => load.Churn(in context);
    }
}
