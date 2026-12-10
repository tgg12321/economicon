// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;
using Economicon.Core;

namespace Economicon.Sim;

/// <summary>
/// The engine module that runs the <c>core-load</c> world: 100,000 entities in four archetypes, ten systems
/// that each visit every entity once in parallel chunks with fixed-point arithmetic and one random draw, one
/// table store of 65,536 rows written in parallel and folded in chunk order, and 1,000 spawns and 1,000
/// removals a tick, with every store hashed every tick (the epic's <c>Performance</c> shape). A host builds a
/// world from it at the scenario's size or at any other; a mod that wants to run beside it names this
/// module's ID as a dependency and its systems' IDs in a constraint.
/// </summary>
public sealed class CoreLoadModule : IModule
{
    /// <summary>The entities the scenario's world holds (work/m1-jobs/goal.md, <c>Performance</c>).</summary>
    public const int ScenarioEntities = 100_000;

    /// <summary>How many of them one of its ticks removes, and how many it spawns in their place.</summary>
    public const int ScenarioChurnPerTick = 1_000;

    /// <summary>The rows of the table store the scenario's field pass writes and folds.</summary>
    public const int ScenarioFieldRows = 65_536;

    /// <summary>
    /// The elements a chunk of the scenario's parallel work holds: the number measured fastest for this world
    /// (work/m1-jobs/progress.md, T9). A world is handed its chunk size by whoever builds it; this is only the
    /// number the scenario and its tests pass.
    /// </summary>
    public const int ScenarioChunkSize = 1_024;

    /// <summary>The archetypes the load spreads its entities over: four sets of its three components.</summary>
    public const int Archetypes = 4;

    /// <summary>The systems that each visit every entity once in parallel chunks.</summary>
    public const int VisitSystems = 10;

    /// <summary>
    /// The invariants over the field store that the goal's speed scenario registers: ten rules, each reading
    /// every row of the store's one column (work/m2-invariants-bundles/goal.md, <c>Performance</c>).
    /// </summary>
    public const int ScenarioFieldBoundInvariants = 10;

    // The fold cuts the field store twice in a tick: once to advance every row and once to reduce the rows
    // into the total. Both passes are chunked, so both count towards a tick's chunks.
    private const int FieldPasses = 2;

    /// <summary>
    /// The pack the scenario, this module, its systems, components and stores are all named in: the engine's
    /// own reserved pack, which is what <c>econ bench</c> names its scenarios in too
    /// (<see cref="PackManifest.ReservedId"/>).
    /// </summary>
    private const string Pack = PackManifest.ReservedId;

    private readonly int _fieldBoundInvariants;

    /// <summary>The scenario's own size.</summary>
    public CoreLoadModule()
        : this(ScenarioEntities, ScenarioChurnPerTick, ScenarioFieldRows)
    {
    }

    /// <summary>
    /// A load of <paramref name="entities"/> entities that removes and spawns <paramref name="churnPerTick"/>
    /// of them a tick and folds a table store of <paramref name="fieldRows"/> rows, for a caller that wants
    /// the scenario's shape without its size: a tick visits, spawns, removes, folds and hashes the same way at
    /// any size.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">
    /// Too few entities or too little churn to spread over the archetypes, or a field store of no rows.
    /// </exception>
    /// <exception cref="ArgumentException">
    /// The entities do not spread evenly over the archetypes, the churn does not spread evenly over them, or
    /// the entities are not a whole number of fill ticks.
    /// </exception>
    public CoreLoadModule(int entities, int churnPerTick, int fieldRows)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(entities, Archetypes);
        ArgumentOutOfRangeException.ThrowIfLessThan(churnPerTick, Archetypes);
        ArgumentOutOfRangeException.ThrowIfLessThan(fieldRows, 1);
        CheckTheSizeSpreads(entities, churnPerTick);

        Entities = entities;
        ChurnPerTick = churnPerTick;
        FieldRows = fieldRows;
    }

    // Made where they are asked for and never held in a static field: this is a simulation assembly, where
    // all state belongs to a World (the determinism rule, pinned by SimStaticStateTests). An ID is made at
    // world build and in tests, never in a tick.
    /// <summary>The ID of the fixed-point level every visit pass reads and writes: the one component every archetype has.</summary>
    public static NamespacedId LevelId => new($"{Pack}:core-load-level");

    /// <summary>The ID of the sixteen-byte component two of the archetypes have.</summary>
    public static NamespacedId ExtentId => new($"{Pack}:core-load-extent");

    /// <summary>The ID of the second eight-byte component two of the archetypes have.</summary>
    public static NamespacedId WeightId => new($"{Pack}:core-load-weight");

    /// <summary>The ID of the table store the field pass writes in parallel chunks.</summary>
    public static NamespacedId FieldId => new($"{Pack}:core-load-field");

    /// <summary>The ID of the one-row store the field pass's ordered reduction folds the field into.</summary>
    public static NamespacedId TotalId => new($"{Pack}:core-load-total");

    /// <summary>The ID of the system that writes the field store and folds it in chunk order.</summary>
    public static NamespacedId FoldSystemId => new($"{Pack}:core-load-fold");

    /// <summary>The ID of the system that records the tick's removals and spawns.</summary>
    public static NamespacedId ChurnId => new($"{Pack}:core-load-churn");

    /// <summary>The module's ID: what a mod names to depend on it.</summary>
    public NamespacedId Id { get; } = new($"{Pack}:core-load");

    public ModuleVersion Version => new(1, 0, 0);

    /// <summary>Nothing: the load is the engine's own and reads no other module's parts.</summary>
    public IReadOnlyList<NamespacedId> DependsOn => [];

    /// <summary>The entities the load's world holds once it is filled.</summary>
    public int Entities { get; }

    /// <summary>How many of them one tick removes, and how many it spawns in their place.</summary>
    public int ChurnPerTick { get; }

    /// <summary>The rows of the table store the field pass writes and folds.</summary>
    public int FieldRows { get; }

    /// <summary>
    /// How many invariants the module registers over the field store, each reading every row of its one
    /// column and checking the bound every row keeps. None unless whoever builds the world asks for them:
    /// plain <c>core-load</c> states no rule, and the scenario that measures what a check costs asks for
    /// <see cref="ScenarioFieldBoundInvariants"/> of them.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">Fewer invariants than none.</exception>
    public int FieldBoundInvariants
    {
        get => _fieldBoundInvariants;
        init
        {
            ArgumentOutOfRangeException.ThrowIfNegative(value);

            _fieldBoundInvariants = value;
        }
    }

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
    /// The chunks one tick of a world of this load cuts its parallel work into at a chunk size of
    /// <paramref name="chunkSize"/>: each visit system splits the load's entities, and the fold splits its
    /// field store twice - once to advance the rows and once to reduce them - with the last chunk of each
    /// holding the remainder.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">A chunk of no elements.</exception>
    public int ChunksPerTick(int chunkSize)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(chunkSize, 1);

        return (VisitSystems * ChunksOf(Entities, chunkSize)) + (FieldPasses * ChunksOf(FieldRows, chunkSize));
    }

    /// <summary>
    /// The ID of the <paramref name="bound"/>th invariant over the field store, from 0: the IDs a world
    /// built with <see cref="FieldBoundInvariants"/> checks its rows under.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">There is no such invariant.</exception>
    public static NamespacedId FieldBoundId(int bound)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(bound);
        return new NamespacedId(FormattableString.Invariant($"{Pack}:core-load-field-bound-{bound}"));
    }

    /// <summary>The ID of the <paramref name="visit"/>th system that visits every entity, from 0.</summary>
    /// <exception cref="ArgumentOutOfRangeException">There is no such visit system.</exception>
    public static NamespacedId VisitId(int visit)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(visit);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(visit, VisitSystems);
        return new NamespacedId(FormattableString.Invariant($"{Pack}:core-load-visit-{visit}"));
    }

    /// <summary>
    /// Makes the load for the world being built - its components, tables and stores are that world's - and
    /// adds its systems: the field pass and the ten visits in <see cref="SystemPhase.Update"/> and the churn
    /// in <see cref="SystemPhase.PostUpdate"/>, all before the world applies the tick's structural changes.
    /// </summary>
    public void Register(ModuleBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        var load = new CoreLoad(builder, ChurnPerTick / Archetypes, FillTicks);
        var fold = new CoreLoadFold(builder, FieldRows);
        builder.AddSystem(
            new SystemDeclaration(FoldSystemId, SystemPhase.Update, fold)
            {
                Writes = [FieldId, TotalId],
            });
        for (var visit = 0; visit < VisitSystems; visit++)
        {
            builder.AddSystem(
                new SystemDeclaration(VisitId(visit), SystemPhase.Update, new CoreLoadVisit(load))
                {
                    Writes = [LevelId],
                });
        }

        // A spawn and a removal write every component of their entity's archetype, and the churn reaches all
        // four archetypes, so it declares all three components.
        builder.AddSystem(
            new SystemDeclaration(ChurnId, SystemPhase.PostUpdate, new ChurnSystem(load))
            {
                Writes = [LevelId, ExtentId, WeightId],
            });
        AddFieldBounds(builder, fold);
    }

    // The invariants over the field store, as many as the module was built with. All of them read the same
    // rule over the same rows, so they share one check: an invariant holds no state, and what a failure is
    // reported under is the ID in the context and not the object that checked.
    private void AddFieldBounds(ModuleBuilder builder, CoreLoadFold fold)
    {
        if (FieldBoundInvariants == 0)
        {
            return;
        }

        var bounds = new CoreLoadFieldBound(fold.Field);
        for (var bound = 0; bound < FieldBoundInvariants; bound++)
        {
            builder.AddInvariant(new InvariantDeclaration(FieldBoundId(bound), bounds) { Reads = [FieldId] });
        }
    }

    private static int ChunksOf(int elements, int chunkSize) => ((elements - 1) / chunkSize) + 1;

    private static void CheckTheSizeSpreads(int entities, int churnPerTick)
    {
        if (entities % Archetypes != 0 || churnPerTick % Archetypes != 0 || entities % churnPerTick != 0)
        {
            throw new ArgumentException(
                FormattableString.Invariant(
                    $"A load of {entities} entities churning {churnPerTick} of them a tick does not spread: the entities and the churn must both be a multiple of {Archetypes} archetypes, and the entities a whole number of ticks of the churn."),
                nameof(entities));
        }
    }

    // The system that records the tick's removals and spawns.
    private sealed class ChurnSystem(CoreLoad load) : ISystem
    {
        public void Run(in SystemContext context) => load.Churn(in context);
    }
}
