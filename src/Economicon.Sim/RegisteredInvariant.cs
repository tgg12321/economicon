// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;
using Economicon.Core;

namespace Economicon.Sim;

/// <summary>
/// One invariant of a built world, as anything reading the world sees it: which rule it is and which module
/// brought it, so what a world checks can be read off the world itself and a failure names a pack to go to.
/// </summary>
[StructLayout(LayoutKind.Auto)]
public readonly struct RegisteredInvariant
{
    internal RegisteredInvariant(NamespacedId id, NamespacedId module)
    {
        Id = id;
        Module = module;
    }

    /// <summary>The invariant's stable identity, <c>pack:name</c>.</summary>
    public NamespacedId Id { get; }

    /// <summary>The ID of the module that registered the invariant.</summary>
    public NamespacedId Module { get; }
}
