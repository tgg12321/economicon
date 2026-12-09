// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Sim;

/// <summary>
/// What a module adds its parts through while a world is built. One is handed to each
/// <see cref="IModule.Register"/> call, and it knows which module is registering, so every part it takes
/// carries that module's ID into the world's load errors.
/// </summary>
public sealed class ModuleBuilder
{
    private readonly List<SystemRegistration> _systems;

    internal ModuleBuilder(NamespacedId module, List<SystemRegistration> systems)
    {
        Module = module;
        _systems = systems;
    }

    /// <summary>The ID of the module whose <see cref="IModule.Register"/> is running.</summary>
    public NamespacedId Module { get; }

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
