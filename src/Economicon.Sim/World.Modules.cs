// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Sim;

/// <summary>
/// What a world holds, read off the world itself: the modules it was built from. A save names them so that a
/// load can tell whether the world it is restored into is the world that was saved (design section 6).
/// </summary>
public sealed partial class World
{
    /// <summary>
    /// How many modules the world was built from: every module its host handed in, the engine's own among
    /// them. Whatever lists them walks them by <see cref="ModuleIdAt"/>.
    /// </summary>
    public int ModuleCount => _modules.Length;

    /// <summary>
    /// The ID of the module at <paramref name="order"/>, which is registration order: the order the modules
    /// were resolved into from what they depend on, the same order on every machine.
    /// <see cref="GetModule"/> answers another question, which module registered the system at a run order.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="order"/> is negative or is not under <see cref="ModuleCount"/>.
    /// </exception>
    public NamespacedId ModuleIdAt(int order)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(order);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(order, ModuleCount);
        return _modules[order].Id;
    }

    /// <summary>
    /// The version the module at <paramref name="order"/> reported when it registered. A save records it
    /// beside the module's ID, and a load refuses a save made with another version of it.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="order"/> is negative or is not under <see cref="ModuleCount"/>.
    /// </exception>
    public ModuleVersion ModuleVersionAt(int order)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(order);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(order, ModuleCount);
        return _modules[order].Version;
    }
}
