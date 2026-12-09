// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Sim;

/// <summary>
/// The invariants of a world in the one order it checks them: ordinal by ID, so what a check reports does
/// not depend on which module registered first or on the order a module added its own.
/// </summary>
internal sealed class Invariants
{
    private readonly NamespacedId[] _ids;
    private readonly NamespacedId[] _modules;

    private Invariants(NamespacedId[] ids, NamespacedId[] modules)
    {
        _ids = ids;
        _modules = modules;
    }

    internal int Count => _ids.Length;

    internal NamespacedId IdAt(int order) => _ids[order];

    internal NamespacedId ModuleAt(int order) => _modules[order];

    /// <summary>The registered invariants in check order.</summary>
    /// <exception cref="WorldLoadException">Two invariants share an ID.</exception>
    internal static Invariants Of(IReadOnlyList<InvariantRegistration> registered)
    {
        var ids = new NamespacedId[registered.Count];
        var modules = new NamespacedId[registered.Count];
        for (var i = 0; i < registered.Count; i++)
        {
            ids[i] = registered[i].Declaration.Id;
            modules[i] = registered[i].Module;
        }

        // Sorted by ID, which is check order, and which also lands two invariants sharing an ID next to
        // each other.
        Array.Sort(ids, modules);
        NoTwoShareAnId(ids, modules);
        return new Invariants(ids, modules);
    }

    private static void NoTwoShareAnId(NamespacedId[] ids, NamespacedId[] modules)
    {
        for (var i = 1; i < ids.Length; i++)
        {
            if (ids[i] != ids[i - 1])
            {
                continue;
            }

            // Equal IDs land next to each other in either order, so the message names the two modules in ID
            // order: what a host prints may not depend on which module happened to register first.
            var left = modules[i - 1];
            var right = modules[i];
            throw new WorldLoadException(
                $"Two invariants have the invariant ID '{ids[i]}': one from module " +
                $"'{(left <= right ? left : right)}' and one from module " +
                $"'{(left <= right ? right : left)}'.");
        }
    }
}
