// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Sim;

/// <summary>
/// What a module adds its parts through while a world is built. One is handed to each
/// <see cref="IModule.Register"/> call: it knows which module is registering, so every part it takes carries
/// that module's ID into the world's load errors, and it carries the log, metric sampler and profiler of the
/// world being built, so a module makes its systems and their instruments for that one world.
/// </summary>
public sealed class ModuleBuilder
{
    private readonly List<SystemRegistration> _systems;
    private readonly List<PartRegistration> _parts;
    private readonly List<InvariantRegistration> _invariants;

    internal ModuleBuilder(
        NamespacedId module,
        List<SystemRegistration> systems,
        List<PartRegistration> parts,
        List<InvariantRegistration> invariants,
        JsonLinesLog log,
        MetricSampler metrics,
        Profiler profiler)
    {
        Module = module;
        _systems = systems;
        _parts = parts;
        _invariants = invariants;
        Log = log;
        Metrics = metrics;
        Profiler = profiler;
    }

    /// <summary>The ID of the module whose <see cref="IModule.Register"/> is running.</summary>
    public NamespacedId Module { get; }

    /// <summary>
    /// The log of the world being built, so a module gives its systems loggers of that world and nothing is
    /// shared between two worlds built from the same modules.
    /// </summary>
    public JsonLinesLog Log { get; }

    /// <summary>The metric sampler of the world being built, for the instruments a module's systems record on.</summary>
    public MetricSampler Metrics { get; }

    /// <summary>The profiler of the world being built, for the zones a module's systems open.</summary>
    public Profiler Profiler { get; }

    /// <summary>
    /// Adds one of the module's systems to the world being built. Where it comes in the tick is worked out
    /// once every module has registered, from its phase and its before/after constraints.
    /// </summary>
    public void AddSystem(SystemDeclaration system)
    {
        ArgumentNullException.ThrowIfNull(system);
        _systems.Add(new SystemRegistration(system, Module));
    }

    /// <summary>
    /// Adds a part of the module's own: a kind of part of the world that is not a system. Every part is built
    /// once every module has registered, in the order the parts were added, and before the schedule is worked
    /// out.
    /// </summary>
    public void AddPart(IWorldPart part)
    {
        ArgumentNullException.ThrowIfNull(part);
        _parts.Add(new PartRegistration(part, Module));
    }

    /// <summary>
    /// Adds one of the module's invariants to the world being built: a rule the world must always keep,
    /// which the world checks every N ticks once it is given a check interval. Where it comes in check order
    /// is worked out once every module has registered, from its ID.
    /// </summary>
    public void AddInvariant(InvariantDeclaration invariant)
    {
        ArgumentNullException.ThrowIfNull(invariant);
        _invariants.Add(new InvariantRegistration(invariant, Module));
    }
}
