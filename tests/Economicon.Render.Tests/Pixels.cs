// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Render.Tests;

internal static class Pixels
{
    /// <summary>How many of the RGBA pixels are not exactly the given colour.</summary>
    public static int CountOtherThan(ReadOnlySpan<byte> pixels, byte red, byte green, byte blue, byte alpha)
    {
        ReadOnlySpan<byte> colour = [red, green, blue, alpha];
        var others = 0;
        for (var offset = 0; offset < pixels.Length; offset += colour.Length)
        {
            if (!pixels.Slice(offset, colour.Length).SequenceEqual(colour))
            {
                others++;
            }
        }

        return others;
    }
}
