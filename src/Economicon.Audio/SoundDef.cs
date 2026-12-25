// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Audio;

/// <summary>Pack fields of a sound the game can play by ID.</summary>
/// <remarks>
/// Every number is required because a def file holds no optional number: the binder takes a field that is
/// required or of a nullable reference type, and a nullable <see cref="Fixed64"/> is neither
/// (work/engine-audio/questions.md, A1). A pack that wants defaults gives one def the plain values and
/// parents the rest on it, which is what <c>parent</c> is for.
/// </remarks>
public sealed record SoundDef
{
    /// <summary>
    /// The sound's file, with its extension, inside its own pack's audio folder
    /// (<c>audio/&lt;pack&gt;/&lt;file&gt;</c>). A file name, not a path: no folders.
    /// </summary>
    public required string File { get; init; }

    /// <summary>How loud the sound plays, from zero to one.</summary>
    public required Fixed64 Volume { get; init; }

    /// <summary>How fast the sound plays against its own recording, from a quarter to four.</summary>
    public required Fixed64 Pitch { get; init; }

    /// <summary>Whether the sound repeats until it is stopped.</summary>
    public required bool Loops { get; init; }

    /// <summary>
    /// The volume bus the sound plays under, or nothing at all to play it on the bus a sound that names none
    /// plays on (<see cref="Buses.DefaultBus"/>).
    /// </summary>
    public string? Bus { get; init; }
}
