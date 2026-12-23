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

    /// <summary>How many of two pictures' RGBA pixels are not exactly the same colour.</summary>
    public static int CountDifferingFrom(ReadOnlySpan<byte> pixels, ReadOnlySpan<byte> others)
    {
        var differing = 0;
        for (var offset = 0; offset < pixels.Length; offset += BytesPerPixel)
        {
            if (!pixels.Slice(offset, BytesPerPixel).SequenceEqual(others.Slice(offset, BytesPerPixel)))
            {
                differing++;
            }
        }

        return differing;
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

    /// <inheritdoc cref="CountOtherThan(ReadOnlySpan{byte}, int, PixelBlock, byte, byte, byte, byte)"/>
    public static int CountOtherThan(
        ReadOnlySpan<byte> pixels, int pictureWidth, PixelBlock block, Rgba colour) =>
        CountOtherThan(pixels, pictureWidth, block, colour.Red, colour.Green, colour.Blue, colour.Alpha);

    /// <summary>
    /// How far the furthest channel of the block's pixels is from <paramref name="expected"/>, so a test of
    /// colours the GPU computes can state the tolerance it allows per channel.
    /// </summary>
    public static int FurthestChannelFrom(
        ReadOnlySpan<byte> pixels, int pictureWidth, PixelBlock block, Rgba expected)
    {
        ReadOnlySpan<byte> colour = [expected.Red, expected.Green, expected.Blue, expected.Alpha];
        var furthest = 0;
        for (var row = block.Top; row < block.Top + block.Height; row++)
        {
            var rowOfTheBlock = pixels.Slice(((row * pictureWidth) + block.Left) * BytesPerPixel, block.Width * BytesPerPixel);
            for (var channel = 0; channel < rowOfTheBlock.Length; channel++)
            {
                furthest = Math.Max(furthest, Math.Abs(rowOfTheBlock[channel] - colour[channel % BytesPerPixel]));
            }
        }

        return furthest;
    }

    /// <summary>How many pixels of the block are exactly neither of two colours.</summary>
    public static int CountNeitherOf(
        ReadOnlySpan<byte> pixels, int pictureWidth, PixelBlock block, Rgba first, Rgba second)
    {
        ReadOnlySpan<byte> one = [first.Red, first.Green, first.Blue, first.Alpha];
        ReadOnlySpan<byte> other = [second.Red, second.Green, second.Blue, second.Alpha];
        var neither = 0;
        for (var row = block.Top; row < block.Top + block.Height; row++)
        {
            var rowOfTheBlock = pixels.Slice(((row * pictureWidth) + block.Left) * BytesPerPixel, block.Width * BytesPerPixel);
            for (var offset = 0; offset < rowOfTheBlock.Length; offset += BytesPerPixel)
            {
                var pixel = rowOfTheBlock.Slice(offset, BytesPerPixel);
                if (!pixel.SequenceEqual(one) && !pixel.SequenceEqual(other))
                {
                    neither++;
                }
            }
        }

        return neither;
    }
}
