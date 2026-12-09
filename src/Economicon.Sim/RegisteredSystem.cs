// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;
using Economicon.Core;

namespace Economicon.Sim;

/// <summary>
/// One system of the world being built, as a part sees it: enough for a part to check that what a module
/// declared to it names a system that really registered, and to say which pack to blame when it does not.
/// </summary>
[StructLayout(LayoutKind.Auto)]
public readonly struct RegisteredSystem
{
    internal RegisteredSystem(NamespacedId id, SystemPhase phase, NamespacedId module)
    {
        Id = id;
        Phase = phase;
        Module = module;
    }

    /// <summary>The system's stable identity, <c>pack:name</c>.</summary>
    public NamespacedId Id { get; }

    /// <summary>The part of the tick the system runs in.</summary>
    public SystemPhase Phase { get; }

    /// <summary>The ID of the module that registered the system, or that added the part whose step it is.</summary>
    public NamespacedId Module { get; }
}
