// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Core;

/// <summary>
/// What a PNG the engine reads may not exceed. Pictures in packs players share are untrusted input (design
/// section 8), so every limit here is judged against the file's own declared size before a byte of pixel data
/// is read, and the decoder holds no buffer that grows with what a file declares. A new set is what a game
/// gets; a host reading pictures from somewhere it trusts even less may hand a tighter set to
/// <see cref="PngDecoder"/>.
/// </summary>
public sealed record PngLimits
{
    /// <summary>
    /// The most pixels an image may be wide or tall. The largest 2D texture dimension D3D12 and Vulkan
    /// guarantee at the feature levels this engine targets: past it no GPU could hold the texture the file
    /// decodes to.
    /// </summary>
    public int MaxDimension { get; init; } = 16_384;

    /// <summary>
    /// The most pixels an image may hold, which is <see cref="PngEncoder.MaxPixels"/>: the decoder reads back
    /// everything the engine's own encoder can write, and 4096 by 4096 is exactly this count.
    /// </summary>
    public int MaxPixels { get; init; } = PngEncoder.MaxPixels;

    /// <summary>
    /// The most bytes one chunk may declare, which is <c>ContentLimits.MaxFileBytes</c>' default of 64 MiB: a
    /// chunk cannot be larger than the file holding it, and PNG's own ceiling of 2^31-1 is what this refuses.
    /// </summary>
    public int MaxChunkBytes { get; init; } = 64 * 1024 * 1024;

    /// <summary>
    /// The most bytes an image's pixel data may inflate to: the filtered rows of the largest image allowed,
    /// <see cref="MaxPixels"/> four-byte pixels and one filter byte a row at <see cref="MaxDimension"/> rows,
    /// which is exactly a 4096 by 4096 RGBA image. Each file is held to the tighter of this and what its own
    /// header implies, counted as the bytes the inflater actually produces.
    /// </summary>
    public long MaxInflatedBytes { get; init; } = ((long)PngEncoder.MaxPixels * 4) + 16_384;
}
