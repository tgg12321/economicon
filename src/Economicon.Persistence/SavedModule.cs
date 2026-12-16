// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Sim;

namespace Economicon.Persistence;

/// <summary>
/// One module the saved world was built from, with the version of it that built the world: a save loads only
/// into a world the same modules build, at the versions it names (design section 6).
/// </summary>
public readonly record struct SavedModule(NamespacedId Id, ModuleVersion Version)
{
    /// <summary>
    /// Every module of <paramref name="world"/> at the version that built it, in the world's own module
    /// order: a save records them in that order, so a load matches each version to its module by position.
    /// </summary>
    /// <exception cref="ArgumentNullException"><paramref name="world"/> is null.</exception>
    public static SavedModule[] AllOf(World world)
    {
        ArgumentNullException.ThrowIfNull(world);

        var modules = new SavedModule[world.ModuleCount];
        for (var at = 0; at < modules.Length; at++)
        {
            modules[at] = new SavedModule(world.ModuleIdAt(at), world.ModuleVersionAt(at));
        }

        return modules;
    }
}
