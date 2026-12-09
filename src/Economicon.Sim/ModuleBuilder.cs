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
    internal ModuleBuilder(NamespacedId module) => Module = module;

    /// <summary>The ID of the module whose <see cref="IModule.Register"/> is running.</summary>
    public NamespacedId Module { get; }
}
