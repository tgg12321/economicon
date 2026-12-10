// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Content;

/// <summary>
/// What a pack may not exceed. Packs players share are untrusted input (design section 8), so every limit
/// here is enforced while reading, by counting the bytes that actually arrive rather than by trusting the
/// sizes an archive declares. A new set is what a game gets; a host that reads a pack from
/// somewhere it trusts even less may hand a tighter set to <see cref="FolderPack.Open"/> or
/// <see cref="ZipPack.Open"/>.
/// </summary>
public sealed record ContentLimits
{
    /// <summary>
    /// The most characters a path inside a pack may hold. Not one of the limits a caller replaces: a pack
    /// must hold the same files on every machine, and Windows cannot open a path past 260 characters without
    /// long paths switched on, with the pack's own folder taking the rest of that.
    /// </summary>
    public const int MaxPathLength = 200;

    /// <summary>
    /// The most bytes one file of a pack may hold. Ten times the largest content file measured for this
    /// engine so far (a 6.5 MB file of 20,000 defs) and comfortably past the largest asset a pack carries -
    /// a music track or a 4096 by 4096 texture - while small enough that one file can never exhaust the
    /// memory of the smallest PC the engine targets.
    /// </summary>
    public int MaxFileBytes { get; init; } = 64 * 1024 * 1024;

    /// <summary>
    /// The most bytes everything read out of one archive may unpack to, counted once per entry over the
    /// pack's life. Eight times <see cref="MaxFileBytes"/>, so a pack may hold several of the largest files
    /// the engine allows and still be read whole, while an archive that unpacks to gigabytes is stopped
    /// however it spreads those bytes over its entries.
    /// </summary>
    public long MaxUnpackedBytes { get; init; } = 512L * 1024 * 1024;

    /// <summary>
    /// The most entries an archive may hold. The largest content set measured for this engine is 20,000
    /// defs in one file, so a pack of 20,000 separate files is already past anything content needs, and the
    /// limit bounds the memory the file list alone takes before a byte of content is read.
    /// </summary>
    public int MaxEntries { get; init; } = 20_000;

    /// <summary>
    /// The most an entry may unpack to for each byte of it that was read. Deflate reaches 1032:1 on trivial
    /// input such as a megabyte of zeros, which no content file is; 100:1 is the ratio Apache POI refuses
    /// office documents past, and leaves an order of magnitude over the 2:1 to 5:1 that real files reach.
    /// </summary>
    public int MaxCompressionRatio { get; init; } = 100;

    /// <summary>
    /// How much an entry may unpack to before <see cref="MaxCompressionRatio"/> is judged. A small file of
    /// repeated bytes can beat any ratio honestly, and a file this size costs nothing however it was packed,
    /// so the ratio only decides about entries already large enough to matter.
    /// </summary>
    public int RatioCountsPastBytes { get; init; } = 1024 * 1024;
}
