// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;
using Economicon.Core;

namespace Economicon.Sim;

/// <summary>
/// The engine module the desync demo runs on: a table store of four rows and four entities with a stock, one
/// system that raises every one of them every tick, and one command that plants a single difference - in the
/// ledger, in a stock, or nothing at all. The three scenario files built on it differ in nothing but what
/// they plant, so the run that plants nothing and either of the other two hold the same state up to the tick
/// of the plant and differ in exactly the one field from that tick on: what <c>econ diff</c> and
/// <c>econ bisect</c> are demonstrated on. Synthetic, with no game meaning.
/// </summary>
public sealed class DesyncDemoModule : IModule
{
    /// <summary>Plants nothing: what the demo's unplanted run carries, so that it carries a command too.</summary>
    public const int PlantsNothing = 0;

    /// <summary>Plants one more in the ledger's planted row.</summary>
    public const int PlantsInTheLedger = 1;

    /// <summary>Plants one more in the planted entity's stock.</summary>
    public const int PlantsInAStock = 2;

    /// <summary>The rows of the ledger, one per entity of the demo.</summary>
    public const int LedgerRows = 4;

    /// <summary>The entities the demo's first tick spawns, each with a stock of its own.</summary>
    public const int Entities = LedgerRows;

    /// <summary>The ledger's one column, which holds what its rows have been raised to.</summary>
    public const int LedgerColumn = 0;

    /// <summary>
    /// The ledger row a ledger plant moves: one that is neither the first nor the last, so a reader of the
    /// difference cannot mistake it for a run that stopped short or started late.
    /// </summary>
    public const int PlantedRow = 2;

    /// <summary>The entity, in entity order, whose stock a stock plant moves.</summary>
    public const int PlantedEntity = PlantedRow;

    /// <summary>
    /// What a plant adds: one, the smallest difference there is, so the demo shows a diff finding a
    /// difference no reader would see by eye.
    /// </summary>
    public const long PlantedAmount = 1;

    /// <summary>Why the action refuses a plant the module has no place for.</summary>
    public const string NoSuchPlant = $"{Pack}:desync-demo-no-such-plant";

    // The engine's own reserved pack, which every part of the suite's synthetic worlds is named in.
    private const string Pack = PackManifest.ReservedId;

    private DesyncDemo? _demo;

    // Made where they are asked for and never held in a static field: this is a simulation assembly, where
    // all state belongs to a World (the determinism rule, pinned by SimStaticStateTests).
    /// <summary>The ID of the table store holding the ledger.</summary>
    public static NamespacedId LedgerId => new($"{Pack}:desync-ledger");

    /// <summary>The ID of the component holding one entity's stock.</summary>
    public static NamespacedId StockId => new($"{Pack}:desync-stock");

    /// <summary>The ID of the system that raises every ledger row and every stock.</summary>
    public static NamespacedId AdvanceId => new($"{Pack}:desync-advance");

    /// <summary>The ID of the command type a plant arrives as, and of the action it runs.</summary>
    public static NamespacedId PlantId => new($"{Pack}:desync-plant");

    /// <summary>The module's ID: what a scenario or a mod names to run beside it.</summary>
    public NamespacedId Id { get; } = new($"{Pack}:desync-demo");

    public ModuleVersion Version => new(1, 0, 0);

    /// <summary>Nothing: the demo is the engine's own and reads no other module's parts.</summary>
    public IReadOnlyList<NamespacedId> DependsOn => [];

    /// <summary>
    /// What the ledger row at <paramref name="row"/> of the world built last holds; 0 until a world has been
    /// built from the module.
    /// </summary>
    public long LedgerAt(int row) => _demo?.LedgerAt(row) ?? 0;

    /// <summary>
    /// What the stock of the entity at <paramref name="entity"/> in entity order holds in that same world; 0
    /// until its first tick has spawned the entities.
    /// </summary>
    public long StockAt(int entity) => _demo?.StockAt(entity) ?? 0;

    /// <summary>
    /// Makes the demo's state for the world being built - the store, the component and its entities are that
    /// world's - and registers the one system that raises them and the one command type a plant arrives as.
    /// </summary>
    public void Register(ModuleBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        var demo = new DesyncDemo(builder);
        _demo = demo;
        builder.AddSystem(
            new SystemDeclaration(AdvanceId, SystemPhase.Update, new AdvanceSystem(demo))
            {
                Writes = [LedgerId, StockId],
            });
        var plant = builder.AddAction(
            new ActionDeclaration<DesyncPlant>(PlantId, new DesyncPlantAction(demo))
            {
                Writes = [LedgerId, StockId],
            });
        builder.AddCommandType(PlantId, plant, ReadPlant);
    }

    // The payload reader of the module's command type, as a method of the module rather than the struct's
    // generated static one: Roslyn keeps the delegate it makes of a static method in a static field of the
    // assembly the conversion is written in, and a simulation assembly holds no static state a world could
    // reach (the determinism rule, as TurnOrderModule.ReadMark does).
    private DesyncPlant ReadPlant(ref ByteReader reader) => DesyncPlant.Read(ref reader);

    // The one system of the demo's world: it spawns the entities on the first tick and raises every row and
    // every stock on every tick.
    private sealed class AdvanceSystem(DesyncDemo demo) : ISystem
    {
        public void Run(in SystemContext context) => demo.Advance(in context);
    }
}
