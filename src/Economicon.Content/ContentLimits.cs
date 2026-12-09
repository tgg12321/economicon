// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Content;

/// <summary>
/// What a pack may not exceed. Packs players share are untrusted input (design section 8), so every limit is
/// enforced while reading, by counting what actually arrives rather than by trusting what a pack declares.
/// </summary>
public static class ContentLimits
{
    /// <summary>
    /// The most bytes one file of a pack may hold. Ten times the largest content file measured for this
    /// engine so far (a 6.5 MB file of 20,000 defs) and comfortably past the largest asset a pack carries -
    /// a music track or a 4096 by 4096 texture - while small enough that one file can never exhaust the
    /// memory of the smallest PC the engine targets.
    /// </summary>
    public const int MaxFileBytes = 64 * 1024 * 1024;

    /// <summary>
    /// The most characters a path inside a pack may hold. Windows cannot open a path past 260 characters
    /// without long paths switched on, and the pack's own folder takes the rest of that, so a pack whose
    /// files are reachable on Windows, Linux and macOS alike is one whose paths stay well inside this.
    /// </summary>
    public const int MaxPathLength = 200;
}
