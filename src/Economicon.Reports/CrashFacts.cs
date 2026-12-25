// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;

namespace Economicon.Reports;

/// <summary>
/// What a run tells the guard about itself, so that a crash report can hold it. Everything here is text the
/// run rendered while it was still well: a report is written in a process that may be out of memory, or
/// holding a lock the dying thread will never give back, where walking a live pack list or formatting a
/// version would lose the report the owner needs.
/// </summary>
/// <remarks>
/// A run with nothing loaded - the engine's own tools, or a game before its content - leaves this as it is.
/// A run hands over a new one through <see cref="CrashGuard.Facts"/> whenever what it has loaded changes,
/// which is a single reference written and read: nothing here costs a frame or a tick.
/// </remarks>
public sealed record CrashFacts
{
    /// <summary>The version of the game that was running, or null where the engine is running on its own.</summary>
    public string? Game { get; init; }

    /// <summary>The modules the run had loaded, with their versions.</summary>
    public ImmutableArray<VersionedId> Mods { get; init; } = [];

    /// <summary>The content packs the run had loaded, in the order it loaded them.</summary>
    public ImmutableArray<VersionedId> Packs { get; init; } = [];

    /// <summary>
    /// The one number that says two runs had loaded the same content, or null where no content was loaded.
    /// </summary>
    public string? ContentFingerprint { get; init; }
}
