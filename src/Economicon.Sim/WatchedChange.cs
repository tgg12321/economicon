// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;
using Economicon.Core;

namespace Economicon.Sim;

/// <summary>
/// One change a watch saw: which tick it happened on, which system made it, and what the value was before
/// and after. It prints through the query's own printer and the stored value's, so a change reads as the text
/// someone would have typed to ask for the value that moved (visibility rule).
/// </summary>
[StructLayout(LayoutKind.Auto)]
public readonly record struct WatchedChange
{
    internal WatchedChange(
        long tick,
        StateQuery watched,
        StateQuery changed,
        NamespacedId system,
        NamespacedId module,
        StoredValue was,
        StoredValue now,
        bool gone)
    {
        Tick = tick;
        Watched = watched;
        Changed = changed;
        System = system;
        Module = module;
        Was = was;
        Now = now;
        Gone = gone;
    }

    /// <summary>The tick the system that made the change ran on.</summary>
    public long Tick { get; }

    /// <summary>What was asked to be watched, which is what a host set the watch with.</summary>
    public StateQuery Watched { get; }

    /// <summary>
    /// The single value that moved, which is <see cref="Watched"/> itself for a watch on one field and one
    /// field of it for a watch on a row or an entity.
    /// </summary>
    public StateQuery Changed { get; }

    /// <summary>The ID of the system that made the change.</summary>
    public NamespacedId System { get; }

    /// <summary>The module that system belongs to.</summary>
    public NamespacedId Module { get; }

    /// <summary>What the value was when the watch last looked; nothing when the entity is <see cref="Gone"/>.</summary>
    public StoredValue Was { get; }

    /// <summary>What the value is now; nothing when the entity is <see cref="Gone"/>.</summary>
    public StoredValue Now { get; }

    /// <summary>
    /// Whether this change is the removal of the watched entity rather than a value moving. It is the last
    /// change that watch logs: an entity that is gone has no values left to compare.
    /// </summary>
    public bool Gone { get; }

    /// <summary>The change as one line, the way <c>econ</c> and the run log print it.</summary>
    public override string ToString() => Gone
        ? FormattableString.Invariant($"tick {Tick} {System} ({Module}): {Changed} gone")
        : FormattableString.Invariant($"tick {Tick} {System} ({Module}): {Changed} {Was} -> {Now}");
}
