// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Persistence;

/// <summary>
/// What goes into a save: the world as it stood at a tick boundary, and what a build has to have to load it
/// again (design section 6). The host gathers these at the tick boundary and hands them to
/// <see cref="SaveWriter"/>, which may run on a thread of the host's own.
/// </summary>
public sealed record SaveContents
{
    /// <summary>
    /// The world at the tick the save is of, taken by <see cref="WorldSnapshot.Of"/> on the world's own
    /// thread. Its bytes go into the save as they stand, so the save never re-frames what the snapshot
    /// produced; it carries the ID table and the commands received for ticks not yet run.
    /// </summary>
    public required WorldSnapshot Snapshot { get; init; }

    /// <summary>The world's modules with their versions, in registration order.</summary>
    public required IReadOnlyList<SavedModule> Modules { get; init; }

    /// <summary>
    /// The world's stores with the versions their modules declare them at, in the world's own store order.
    /// </summary>
    public required IReadOnlyList<SavedStoreVersion> Stores { get; init; }

    /// <summary>
    /// The state of the session that was playing the world; null for a world nobody was playing.
    /// </summary>
    public SaveSession? Session { get; init; }
}
