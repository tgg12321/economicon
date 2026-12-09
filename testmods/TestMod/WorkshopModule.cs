// SPDX-License-Identifier: AGPL-3.0-only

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

    /// <summary>
    /// Makes the workshop for the world being built - its zone, its metrics and its log are that world's -
    /// and adds it as a system of <c>Update</c>, between the two engine systems it named.
    /// </summary>
    public void Register(ModuleBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        var workshop = new Workshop(builder.Profiler, builder.Metrics, builder.Log);
        builder.AddSystem(new SystemDeclaration(System, SystemPhase.Update, new WorkshopSystem(workshop))
        {
            After = [RunsAfter],
            Before = [RunsBefore],
        });
    }

    // The workshop as a system: the world hands it the tick it is running.
    private sealed class WorkshopSystem(Workshop workshop) : ISystem
    {
        public void Run(in SystemContext context) => workshop.RunTick(context.Tick);
    }
}
