// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Audio;

/// <summary>Pack fields of a music track the game can play by ID.</summary>
/// <remarks>
/// A track is its own kind of def rather than a long sound, because the engine plays it a different way: the
/// file is held open and read as it plays rather than decoded whole, and nothing pitches a track
/// (work/engine-audio/questions.md, A7). Every number is required for the same reason a sound's is
/// (<see cref="SoundDef"/>).
/// </remarks>
public sealed record MusicDef
{
    /// <summary>
    /// The track's file, with its extension, inside its own pack's audio folder
    /// (<c>audio/&lt;pack&gt;/&lt;file&gt;</c>). A file name, not a path: no folders.
    /// </summary>
    public required string File { get; init; }

    /// <summary>How loud the track plays, from zero to one.</summary>
    public required Fixed64 Volume { get; init; }

    /// <summary>
    /// Whether the track starts again at its first frame when it reaches its last, which it does with no gap
    /// and no click between the two.
    /// </summary>
    public required bool Loops { get; init; }

    /// <summary>
    /// The volume bus the track plays under, or nothing at all to play it on the bus a track that names none
    /// plays on (<see cref="Buses.MusicBus"/>).
    /// </summary>
    public string? Bus { get; init; }
}
