// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.RenderSmoke;

/// <summary>One comparison of pixels read back from the GPU with the bytes they must be.</summary>
public sealed record PixelCheck(string Name, int Pixels, int WrongPixels)
{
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

        return new(name, pixels.Length / colour.Length, wrong);
    }
}
