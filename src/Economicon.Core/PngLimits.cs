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
}
