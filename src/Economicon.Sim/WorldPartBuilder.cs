// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Sim;

/// <summary>
/// What a part builds the world's share of itself through. It carries the systems every module registered, so
/// a part can check what its module declared to it, and it takes the engine steps the part needs at fixed
/// points of the tick.
/// </summary>
public sealed class WorldPartBuilder
{
    private readonly RegisteredSystem[] _systems;
    private readonly List<SystemRegistration> _registered;
    private readonly NamespacedId _module;

    internal WorldPartBuilder(
        RegisteredSystem[] systems, List<SystemRegistration> registered, NamespacedId module)
    {
        _systems = systems;
        _registered = registered;
        _module = module;
    }

    /// <summary>
    /// The systems the world has so far: every system its modules registered in the order they registered
    /// them, and the steps of the parts built before this one. Each carries its ID, its phase and the module
    /// to blame for it.
    /// </summary>
    public ReadOnlySpan<RegisteredSystem> Systems => _systems;

    /// <summary>
    /// Adds a step of the part's own at a fixed point of the tick. A step is a system to the schedule - the
    /// same ID, phase, before/after constraints, sort, timing and zone - except that a step may take
    /// <see cref="SystemPhase.ApplyStructuralChanges"/>, the engine's own phase, which a module's system may
    /// not. The module that added the part answers for the step: it is the module the world's load errors
    /// about it name.
    /// </summary>
    public void AddStep(SystemDeclaration step)
    {
        ArgumentNullException.ThrowIfNull(step);
        _registered.Add(new SystemRegistration(step, _module, isEngineStep: true));
    }
}
