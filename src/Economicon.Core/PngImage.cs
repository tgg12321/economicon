// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Core;

/// <summary>
/// A decoded PNG image: its size and its pixels as eight-bit RGBA, four bytes a pixel, row by row from the
/// top. The pixels are the decoder's last word on the image and belong to whoever asked for them, so a
/// loader may hand them straight to an uploader without copying, or change them where they lie (premultiplying
/// their alpha, say) rather than paying for a buffer of its own.
/// </summary>
/// <param name="Width">The image's width in pixels.</param>
/// <param name="Height">The image's height in pixels.</param>
/// <param name="Pixels">
/// The pixels row by row from the top, four bytes each (red, green, blue then alpha): exactly
/// <paramref name="Width"/> x <paramref name="Height"/> x 4 bytes. An image with no alpha channel reads with
/// every pixel's alpha 255.
/// </param>
public readonly record struct PngImage(int Width, int Height, Memory<byte> Pixels);
