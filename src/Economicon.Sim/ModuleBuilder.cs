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

    internal ModuleBuilder(
        NamespacedId module,
        List<SystemRegistration> systems,
        JsonLinesLog log,
        MetricSampler metrics,
        Profiler profiler)
    {
        Module = module;
        _systems = systems;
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
}
