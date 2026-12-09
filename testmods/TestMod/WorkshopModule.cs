// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using Economicon.Core;
using Economicon.Sim;

namespace TestMod;

/// <summary>
/// How the stand-in mod joins a world: a module of its own pack that depends on the engine module running the
/// <c>diag-load</c> scenario and adds the workshop as one system of the tick, placed after one of that
/// module's systems and before another by ID. It names the engine's module and systems by their IDs alone,
/// through the public API of Economicon.Core and Economicon.Sim, which is all a mod has.
/// </summary>
public sealed class WorkshopModule : IModule
{
    // The pack every name the mod brings is in: its module and its system.
    private const string Pack = "testmod";

    // The engine module whose load the mod runs beside, and the two of its systems the workshop goes between.
    // A mod knows them by ID and not by code: nothing of the engine's is referenced here.
    private static readonly NamespacedId EngineLoad = new("diag:load");

    // The last two of the load's ten systems: the schedule's tie-break by ID would otherwise put a pack
    // whose ID starts with "testmod" after every one of them, so running before the last is a placement only
    // the constraint gives.
    private static readonly NamespacedId RunsAfter = new("diag:system8");
    private static readonly NamespacedId RunsBefore = new("diag:system9");

    /// <summary>The mod's module ID: the pack a load error names when the engine's module is not there.</summary>
    public NamespacedId Id { get; } = new($"{Pack}:mod");

    /// <summary>The mod's own version, which is not the engine's: a pack versions itself.</summary>
    public ModuleVersion Version => new(2, 1, 0);

    /// <summary>The engine module the mod runs beside: without it the world fails to load.</summary>
    public IReadOnlyList<NamespacedId> DependsOn { get; } = [EngineLoad];

    /// <summary>
    /// The ID of the system the workshop runs as, which is also what the world puts on the lines it writes.
    /// </summary>
    public static NamespacedId System { get; } = new($"{Pack}:workshop");

    /// <summary>The ID of the mod's own rule: the workshop never builds more than it has room for.</summary>
    public static NamespacedId Rule { get; } = new($"{Pack}:within-capacity");

    /// <summary>
    /// The most widgets the workshop has room to build in one tick, which its rule holds it to. A number a
    /// mod tunes, handed in from outside rather than written into the workshop, and by default more than any
    /// run reaches.
    /// </summary>
    public long Capacity { get; init; } = long.MaxValue;

    /// <summary>
    /// The widgets the workshop already holds when the world starts, for a world that carries a workshop's
    /// work over; none by default.
    /// </summary>
    public long WidgetsAlreadyBuilt { get; init; }

    /// <summary>
    /// Makes the workshop for the world being built - its zone, its metrics and its log are that world's -
    /// adds it as a system of <c>Update</c>, between the two engine systems it named, and states the rule the
    /// world must keep about it.
    /// </summary>
    public void Register(ModuleBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        var workshop = new Workshop(builder.Profiler, builder.Metrics, builder.Log, WidgetsAlreadyBuilt);
        builder.AddSystem(new SystemDeclaration(System, SystemPhase.Update, new WorkshopSystem(workshop))
        {
            After = [RunsAfter],
            Before = [RunsBefore],
        });

        builder.AddInvariant(new InvariantDeclaration(Rule, new WithinCapacity(workshop, Capacity)));
    }

    // The workshop as a system: the world hands it the tick it is running.
    private sealed class WorkshopSystem(Workshop workshop) : ISystem
    {
        public void Run(in SystemContext context) => workshop.RunTick(context.Tick);
    }

    // The mod's rule over its own state: a batch past the room the workshop has is reported, in the mod's own
    // words, and nothing is composed while the rule holds.
    private sealed class WithinCapacity(Workshop workshop, long capacity) : IInvariant
    {
        public void Check(in InvariantContext context)
        {
            var batch = workshop.Batch;
            if (batch > capacity)
            {
                var tick = context.Tick;
                context.Fail(string.Create(
                    CultureInfo.InvariantCulture,
                    $"the workshop built {batch} widgets on tick {tick}, more than the {capacity} it has room for"));
            }
        }
    }
}
