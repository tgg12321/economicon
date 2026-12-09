// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;
using Economicon.Core;

namespace Economicon.Sim;

/// <summary>
/// One rule a world broke: which invariant it was, which module brought it, the tick it broke on and what the
/// invariant said about it. Everything a run report or a failure bundle has to carry about a broken rule is
/// here, so neither has to go back to the world to find out where to look.
/// </summary>
[StructLayout(LayoutKind.Auto)]
public readonly struct InvariantFailure
{
    internal InvariantFailure(NamespacedId invariant, NamespacedId module, long tick, string message)
    {
        Invariant = invariant;
        Module = module;
        Tick = tick;
        Message = message;
    }

    /// <summary>The ID of the invariant whose rule was broken.</summary>
    public NamespacedId Invariant { get; }

    /// <summary>The ID of the module that registered the invariant.</summary>
    public NamespacedId Module { get; }

    /// <summary>The tick whose state broke the rule.</summary>
    public long Tick { get; }

    /// <summary>What the invariant said was wrong, in its own words.</summary>
    public string Message { get; }
}
