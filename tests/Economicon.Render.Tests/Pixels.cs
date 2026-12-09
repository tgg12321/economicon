// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Render.Tests;

internal static class Pixels
{
    private const int BytesPerPixel = OffscreenTarget.BytesPerPixel;

    /// <summary>How many of the RGBA pixels are not exactly the given colour.</summary>
    public static int CountOtherThan(ReadOnlySpan<byte> pixels, byte red, byte green, byte blue, byte alpha)
    {
        ReadOnlySpan<byte> colour = [red, green, blue, alpha];
        var others = 0;
        for (var offset = 0; offset < pixels.Length; offset += BytesPerPixel)
        {
            if (!pixels.Slice(offset, BytesPerPixel).SequenceEqual(colour))
            {
                others++;
            }
        }

        return others;
    }

    /// <summary>How many pixels of one block of a picture, whose rows are <paramref name="pictureWidth"/> pixels, are not exactly the given colour.</summary>
    public static int CountOtherThan(
        ReadOnlySpan<byte> pixels, int pictureWidth, PixelBlock block, byte red, byte green, byte blue, byte alpha)
    {
        var others = 0;
        for (var row = block.Top; row < block.Top + block.Height; row++)
        {
            var rowOfTheBlock = pixels.Slice(((row * pictureWidth) + block.Left) * BytesPerPixel, block.Width * BytesPerPixel);
            others += CountOtherThan(rowOfTheBlock, red, green, blue, alpha);
        }

        return others;
    }
}
