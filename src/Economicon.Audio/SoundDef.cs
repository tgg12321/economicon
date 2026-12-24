// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Audio;

/// <summary>Pack fields of a sound the game can play by ID.</summary>
public sealed record SoundDef
{
    /// <summary>
    /// The sound's file, with its extension, inside its own pack's audio folder
    /// (<c>audio/&lt;pack&gt;/&lt;file&gt;</c>). A file name, not a path: no folders.
    /// </summary>
    public required string File { get; init; }

    /// <summary>How loud the sound plays, from zero to one; one when the def leaves it out.</summary>
    public Fixed64? Volume { get; init; }

    /// <summary>
    /// How fast the sound plays against its own recording, from a quarter to four; one when the def leaves
    /// it out.
    /// </summary>
    public Fixed64? Pitch { get; init; }

    /// <summary>Whether the sound repeats until it is stopped; false when the def leaves it out.</summary>
    public bool? Loops { get; init; }
}
