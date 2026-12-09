// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Core;

/// <summary>
/// A picture of a grid and the description of how it was drawn. The pixels belong to the rasterizer that drew
/// them and are overwritten by its next image, so write or copy them before rendering again.
/// </summary>
public readonly ref struct FieldImage
{
    internal FieldImage(ReadOnlySpan<byte> pixels, FieldImageDescription description)
    {
        Pixels = pixels;
        Description = description;
    }

    /// <summary>
    /// The pixels row by row from the top, three bytes each (red, green then blue), ready for
    /// <see cref="PngEncoder.Write"/>.
    /// </summary>
    public ReadOnlySpan<byte> Pixels { get; }

    /// <summary>The image's size, the range its colours stand for, and the ramp they came from.</summary>
    public FieldImageDescription Description { get; }
}
