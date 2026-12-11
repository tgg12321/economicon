// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Testing;
using NUnit.Framework;

namespace Economicon.Core.Tests;

/// <summary>
/// What a file over the limits costs before it is refused. A picture in a pack a player shared declares its
/// own size, and a reader that believed the declaration could be made to take a gigabyte of memory by a file
/// of a few hundred bytes (design section 8). Both files here are tiny and both are refused having allocated
/// a fixed scrap: the limits are judged against the declaration before a buffer is taken for it, and the
/// pixel data is held to the bytes the inflater actually produces.
/// </summary>
// Allocation.Measure counts the bytes of one thread, so nothing else may run beside this fixture.
[NonParallelizable]
public class PngDecoderAllocationTests
{
    private const int WarmUpRuns = 2;
    private const int MeasuredRuns = 4;

    // Both refusals measured 67,688 and 67,832 bytes a run here, nearly all of it the chunk walk's 64 KiB
    // buffer for the bytes of a chunk it reads past. This leaves room for a Debug build and a .NET that
    // sizes the inflater differently, and is still 10,000 times under what the first file declares and 170
    // times under what the second inflates to: a reader that believed either number could not pass it.
    private const int BytesAllowedPerRefusal = 96 * 1024;

    private const int DeclaredSide = 16_000;

    // Rows of 1,024 by 4,096 RGBA pixels, which is 16,781,312 bytes of zeros behind a header saying the
    // picture is 4 by 3: a deflate stream whose data is 329,045 times the size its own header implies.
    private static readonly PngBytes Bomb = new()
    {
        Width = 4096,
        Height = 1024,
        Pixels = new byte[4096 * 1024 * 4],
        DeclaredWidth = 4,
        DeclaredHeight = 3,
    };

    private static readonly byte[] BombBytes = Bomb.Build();

    // A header claiming 16,000 by 16,000 pixels, which is 1,024,000,000 bytes of pixels, in a file of a few
    // hundred bytes. Within the dimension limit and far past the pixel limit, so it is the pixel count that
    // refuses it.
    private static readonly byte[] OverTheLimitBytes = new PngBytes
    {
        Width = 2,
        Height = 2,
        Pixels = new byte[2 * 2 * 4],
        DeclaredWidth = DeclaredSide,
        DeclaredHeight = DeclaredSide,
    }.Build();

    [Test]
    public void Read_AFileDeclaringFarMorePixelsThanTheLimit_IsRefusedWithoutAllocatingThem()
    {
        var decoder = new PngDecoder();
        var refusal = Assert.Throws<PngFormatException>(() => decoder.Read(OverTheLimitBytes, "declares.png"));
        Assert.That(refusal!.Message, Does.Contain("256000000 pixels"));

        var allocated = Allocation.Measure(WarmUpRuns, MeasuredRuns, _ => Refused(decoder, OverTheLimitBytes));

        TestContext.Out.WriteLine($"{allocated} bytes over {MeasuredRuns} refusals of a 1,024,000,000-byte claim");
        Assert.That(allocated / MeasuredRuns, Is.LessThan(BytesAllowedPerRefusal));
    }

    [Test]
    public void Read_AFileWhoseDataInflatesFarPastItsHeader_IsStoppedWithoutAllocatingWhatItInflatesTo()
    {
        var decoder = new PngDecoder();
        var refusal = Assert.Throws<PngFormatException>(() => decoder.Read(BombBytes, "bomb.png"));
        Assert.That(refusal!.Message, Does.Contain("longer than its header implies"));

        var allocated = Allocation.Measure(WarmUpRuns, MeasuredRuns, _ => Refused(decoder, BombBytes));

        TestContext.Out.WriteLine(
            $"{allocated} bytes over {MeasuredRuns} refusals of a file holding {Bomb.Pixels.Length} inflated bytes");
        Assert.That(allocated / MeasuredRuns, Is.LessThan(BytesAllowedPerRefusal));
    }

    // The refusal itself, with nothing of the test's own on the count: Assert.Throws allocates, and the
    // bytes being measured are the reader's.
    private static void Refused(PngDecoder decoder, byte[] file)
    {
        try
        {
            _ = decoder.Read(file, "measured.png");
        }
        catch (PngFormatException)
        {
            // The refusal is what is being measured; that it happens at all is asserted outside the measurement.
        }
    }
}
