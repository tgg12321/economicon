// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Runtime.Intrinsics;

namespace Mercator.Host;

/// <summary>
/// Turns red, green, blue and alpha bytes into the NV12 layout encoders take: a plane of brightness, then one of
/// colour at half the size both ways, by BT.709 with brightness from 16 to 235.
/// </summary>
internal static class Nv12Picture
{
    private const int Shift = 16;
    private const int OfFour = Shift + 2;
    private const int PixelsAtOnce = 8;

    private const int YRed = 11966;
    private const int YGreen = 40254;
    private const int YBlue = 4064;
    private const int YOffset = (16 << Shift) + (1 << (Shift - 1));

    private const int URed = -6596;
    private const int UGreen = -22189;
    private const int UBlue = 28785;
    private const int VRed = 28785;
    private const int VGreen = -26145;
    private const int VBlue = -2640;
    private const int ColourOffset = (128 << OfFour) + (1 << (OfFour - 1));

    internal static int BytesOf(int width, int height) => width * height * 3 / 2;

    internal static void Convert(ReadOnlySpan<byte> rgba, int width, int height, Span<byte> nv12)
    {
        var pixels = MemoryMarshal.Cast<byte, uint>(rgba)[..(width * height)];
        var brightness = nv12[..(width * height)];
        var colour = MemoryMarshal.Cast<byte, ushort>(nv12[(width * height)..BytesOf(width, height)]);
        for (var row = 0; row < height; row += 2)
        {
            var upper = pixels.Slice(row * width, width);
            var lower = pixels.Slice((row + 1) * width, width);
            Brightness(upper, brightness.Slice(row * width, width));
            Brightness(lower, brightness.Slice((row + 1) * width, width));
            Colour(upper, lower, colour.Slice(row / 2 * (width / 2), width / 2));
        }
    }

    private static void Brightness(ReadOnlySpan<uint> pixels, Span<byte> brightness)
    {
        var at = 0;
        if (Vector256.IsHardwareAccelerated)
        {
            var low = Vector256.Create(0xFFu);
            for (; at <= pixels.Length - PixelsAtOnce; at += PixelsAtOnce)
            {
                var eight = Vector256.LoadUnsafe(ref MemoryMarshal.GetReference(pixels), (nuint)at);
                var sum = ((eight & low) * YRed) + (((eight >>> 8) & low) * YGreen)
                    + (((eight >>> 16) & low) * YBlue) + Vector256.Create((uint)YOffset);
                var words = Vector256.Narrow(sum >>> Shift, Vector256<uint>.Zero);
                var bytes = Vector256.Narrow(words, Vector256<ushort>.Zero).AsUInt64().ToScalar();
                Unsafe.WriteUnaligned(ref brightness[at], bytes);
            }
        }

        for (; at < pixels.Length; at++)
        {
            var pixel = pixels[at];
            brightness[at] = (byte)(((Red(pixel) * YRed) + (Green(pixel) * YGreen) + (Blue(pixel) * YBlue) + YOffset)
                >> Shift);
        }
    }

    private static void Colour(ReadOnlySpan<uint> upper, ReadOnlySpan<uint> lower, Span<ushort> colour)
    {
        var at = 0;
        if (Vector256.IsHardwareAccelerated)
        {
            for (; at <= upper.Length - PixelsAtOnce; at += PixelsAtOnce)
            {
                FourColours(
                    Vector256.LoadUnsafe(ref MemoryMarshal.GetReference(upper), (nuint)at),
                    Vector256.LoadUnsafe(ref MemoryMarshal.GetReference(lower), (nuint)at),
                    ref colour[at / 2]);
            }
        }

        for (; at < upper.Length; at += 2)
        {
            var (a, b, c, d) = (upper[at], upper[at + 1], lower[at], lower[at + 1]);
            var red = Red(a) + Red(b) + Red(c) + Red(d);
            var green = Green(a) + Green(b) + Green(c) + Green(d);
            var blue = Blue(a) + Blue(b) + Blue(c) + Blue(d);
            var u = ((red * URed) + (green * UGreen) + (blue * UBlue) + ColourOffset) >> OfFour;
            var v = ((red * VRed) + (green * VGreen) + (blue * VBlue) + ColourOffset) >> OfFour;
            colour[at / 2] = (ushort)(u | (v << 8));
        }
    }

    /// <summary>Each lane of 64 bits holds two pixels side by side, whose sums end up in its lower half.</summary>
    private static void FourColours(Vector256<uint> upper, Vector256<uint> lower, ref ushort colour)
    {
        var apart = Vector256.Create(0x00FF00FFu);
        var redAndBlue = ((upper & apart) + (lower & apart)).AsUInt64();
        var greens = (((upper >>> 8) & apart) + ((lower >>> 8) & apart)).AsUInt64();
        redAndBlue += redAndBlue >>> 32;
        greens += greens >>> 32;

        var word = Vector256.Create(0xFFFFul);
        var red = (redAndBlue & word).AsInt32();
        var green = (greens & word).AsInt32();
        var blue = ((redAndBlue >>> 16) & word).AsInt32();
        var offset = Vector256.Create((ulong)ColourOffset).AsInt32();
        var u = ((red * URed) + (green * UGreen) + (blue * UBlue) + offset) >> OfFour;
        var v = ((red * VRed) + (green * VGreen) + (blue * VBlue) + offset) >> OfFour;
        var pairs = (u | (v << 8)).AsUInt64();
        var narrow = Vector256.Narrow(pairs, Vector256<ulong>.Zero);
        var four = Vector256.Narrow(narrow, Vector256<uint>.Zero).AsUInt64().ToScalar();
        Unsafe.WriteUnaligned(ref Unsafe.As<ushort, byte>(ref colour), four);
    }

    private static int Red(uint pixel) => (int)(pixel & 0xFF);

    private static int Green(uint pixel) => (int)((pixel >> 8) & 0xFF);

    private static int Blue(uint pixel) => (int)((pixel >> 16) & 0xFF);
}
