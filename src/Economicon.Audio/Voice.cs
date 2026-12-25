// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Audio;

/// <summary>
/// A sound the mixer started playing. The number is never given out twice in a mixer's life, so a handle to
/// a voice that has ended, been stopped or given way names nothing and every call with it is refused rather
/// than landing on whatever took its place. <see langword="default"/> is no voice at all.
/// </summary>
public readonly record struct Voice(long Number)
{
    /// <summary>Whether this handle names a voice the mixer ever started.</summary>
    public bool Exists => Number > 0;
}
