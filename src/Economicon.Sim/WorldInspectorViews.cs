// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Sim;

/// <summary>
/// The inspector views of one world: what its modules registered, in ordinal ID order, for the one list the
/// tools show and a control client is given (work/m5-inspector-profiler/goal.md, <i>Moddability</i>).
/// </summary>
internal sealed class WorldInspectorViews
{
    private readonly InspectorViewRegistration[] _inIdOrder;

    private WorldInspectorViews(InspectorViewRegistration[] inIdOrder) => _inIdOrder = inIdOrder;

    internal int Count => _inIdOrder.Length;

    /// <summary>
    /// The views the modules registered, in ordinal ID order whatever order they registered them in, so what
    /// a host lists never depends on the order it handed the modules in.
    /// </summary>
    /// <exception cref="WorldLoadException">Two modules registered one view ID.</exception>
    internal static WorldInspectorViews Of(List<InspectorViewRegistration> registered)
    {
        var ids = new string[registered.Count];
        var registrations = new InspectorViewRegistration[registered.Count];
        for (var i = 0; i < ids.Length; i++)
        {
            ids[i] = registered[i].View.Id.ToString();
            registrations[i] = registered[i];
        }

        // Sorted also puts two registrations of one ID next to each other.
        Array.Sort(ids, registrations, StringComparer.Ordinal);
        RefuseAnIdTwoModulesRegistered(ids, registrations);

        return new WorldInspectorViews(registrations);
    }

    /// <summary>The world's <paramref name="index"/>th view, in that order.</summary>
    internal InspectorView ViewAt(int index) => _inIdOrder[index].View;

    /// <summary>Which module registered the world's <paramref name="index"/>th view.</summary>
    internal NamespacedId ModuleAt(int index) => _inIdOrder[index].Module;

    private static void RefuseAnIdTwoModulesRegistered(
        string[] ids, InspectorViewRegistration[] registrations)
    {
        for (var i = 1; i < ids.Length; i++)
        {
            if (!string.Equals(ids[i], ids[i - 1], StringComparison.Ordinal))
            {
                continue;
            }

            // The two modules in ID order: equal view IDs sort in either order, and what a host prints may
            // not depend on which module happened to register first.
            var left = registrations[i - 1].Module;
            var right = registrations[i].Module;
            throw new WorldLoadException(
                $"Two inspector views have the ID '{ids[i]}': one from module "
                + $"'{(left <= right ? left : right)}' and one from module "
                + $"'{(left <= right ? right : left)}'.");
        }
    }
}
