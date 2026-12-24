// SPDX-License-Identifier: AGPL-3.0-only

using System.Security.Cryptography;

namespace Economicon.RenderSmoke;

/// <summary>
/// One comparison of pixels read back from the GPU with the bytes they must be. <see cref="Sha256"/> is the
/// checksum of every byte read back, in lowercase hex: two runs whose checksums agree drew the same pixels,
/// which is how the NativeAOT binary is compared with the regular build.
/// </summary>
public sealed record PixelCheck(string Name, int Pixels, int WrongPixels, string Sha256)
{
    private const int Outside = -1;
    private const int OnAnEdge = -2;

    public bool Passed => WrongPixels == 0;

    /// <summary>Checks that every RGBA pixel is exactly one colour.</summary>
    public static PixelCheck OfOneColour(string name, ReadOnlySpan<byte> pixels, byte red, byte green, byte blue, byte alpha)
    {
        ReadOnlySpan<byte> colour = [red, green, blue, alpha];
        var wrong = 0;
        for (var offset = 0; offset < pixels.Length; offset += colour.Length)
        {
            if (!pixels.Slice(offset, colour.Length).SequenceEqual(colour))
            {
                wrong++;
            }
        }

        Span<byte> checksum = stackalloc byte[SHA256.HashSizeInBytes];
        SHA256.HashData(pixels, checksum);
        return new(name, pixels.Length / colour.Length, wrong, Convert.ToHexStringLower(checksum));
    }

    /// <summary>
    /// Checks the picture of a quad that fills the middle of its target, a quarter in from each edge, textured
    /// with <paramref name="texture"/> sampled nearest, over <paramref name="clearColour"/>: the pixels under
    /// the quad, each against its texel, and the pixels around it. A pixel whose centre lies on an edge of the
    /// quad or between two texels is in neither check: a GPU may give it either colour.
    /// </summary>
    public static (PixelCheck Under, PixelCheck Around) OfAQuad(
        ReadOnlySpan<byte> pixels, int width, ReadOnlySpan<byte> texture, int textureWidth, ReadOnlySpan<byte> clearColour)
    {
        var bytesPerPixel = clearColour.Length;
        var height = pixels.Length / (width * bytesPerPixel);
        var textureHeight = texture.Length / (textureWidth * bytesPerPixel);
        var (under, wrongUnder, around, wrongAround) = (0, 0, 0, 0);
        for (var y = 0; y < height; y++)
        {
            var texelY = TexelUnder(y, height, textureHeight);
            for (var x = 0; x < width; x++)
            {
                var texelX = TexelUnder(x, width, textureWidth);
                var pixel = pixels.Slice(((y * width) + x) * bytesPerPixel, bytesPerPixel);
                if (texelX == Outside || texelY == Outside)
                {
                    around++;
                    wrongAround += pixel.SequenceEqual(clearColour) ? 0 : 1;
                }
                else if (texelX != OnAnEdge && texelY != OnAnEdge)
                {
                    var texel = texture.Slice(((texelY * textureWidth) + texelX) * bytesPerPixel, bytesPerPixel);
                    under++;
                    wrongUnder += pixel.SequenceEqual(texel) ? 0 : 1;
                }
            }
        }

        Span<byte> checksum = stackalloc byte[SHA256.HashSizeInBytes];
        SHA256.HashData(pixels, checksum);
        var sha256 = Convert.ToHexStringLower(checksum);
        return (
            new("under the quad, each pixel the colour of its texel", under, wrongUnder, sha256),
            new($"around the quad, each pixel the clear colour {string.Join(", ", clearColour.ToArray())}", around, wrongAround, sha256));
    }

    /// <summary>
    /// Checks the picture of one flat line across the whole target at <paramref name="middle"/>, of
    /// <paramref name="reach"/> half-width: every pixel of a row the stroke covers against the line's colour,
    /// every pixel of a row outside it against <paramref name="clearColour"/>. A row whose pixel centres lie
    /// exactly on an edge of the stroke is in neither check: a GPU may give those pixels either colour.
    /// </summary>
    public static PixelCheck OfALine(
        ReadOnlySpan<byte> pixels, int width, float middle, float reach,
        ReadOnlySpan<byte> ink, ReadOnlySpan<byte> clearColour)
    {
        var bytesPerPixel = clearColour.Length;
        var height = pixels.Length / (width * bytesPerPixel);
        var (checkedPixels, wrong) = (0, 0);
        for (var y = 0; y < height; y++)
        {
            var distance = Math.Abs(y + 0.5f - middle);
            if (distance == reach)
            {
                continue;
            }

            var expected = distance < reach ? ink : clearColour;
            var row = pixels.Slice(y * width * bytesPerPixel, width * bytesPerPixel);
            for (var offset = 0; offset < row.Length; offset += bytesPerPixel)
            {
                checkedPixels++;
                wrong += row.Slice(offset, bytesPerPixel).SequenceEqual(expected) ? 0 : 1;
            }
        }

        Span<byte> checksum = stackalloc byte[SHA256.HashSizeInBytes];
        SHA256.HashData(pixels, checksum);
        return new(
            $"a flat line of {reach * 2} pixels across the target, each row inside it its colour and each row outside it the clear colour",
            checkedPixels, wrong, Convert.ToHexStringLower(checksum));
    }

    // Along one axis of the target: the texel a pixel's centre is under, or that it is outside the quad or on
    // an edge. The quad runs from a quarter of the length to three quarters, so the centre of the pixel is
    // numerator / denominator texels past the quad's first edge, in whole numbers.
    private static int TexelUnder(int pixel, int length, int texels)
    {
        var numerator = ((4 * pixel) + 2 - length) * texels;
        var denominator = 2 * length;
        if (numerator < 0 || numerator > texels * denominator)
        {
            return Outside;
        }

        return numerator % denominator == 0 ? OnAnEdge : numerator / denominator;
    }
}
