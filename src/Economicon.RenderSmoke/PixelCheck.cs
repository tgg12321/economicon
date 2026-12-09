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
}
