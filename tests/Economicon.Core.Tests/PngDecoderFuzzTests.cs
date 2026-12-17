// SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics;
using System.Text;
using CsCheck;
using NUnit.Framework;

namespace Economicon.Core.Tests;

/// <summary>
/// Pictures in packs players share are the least trustworthy input the engine reads (design section 8), so
/// the decoder must answer every possible byte sequence with a picture inside its limits or with one
/// <see cref="PngFormatException"/> naming the file - never another exception, never a case that does not
/// finish, and never a picture past a limit. Any other exception escapes this target and CsCheck prints the
/// seed that reproduces it.
/// </summary>
public class PngDecoderFuzzTests
{
    private const int Cases = 10_000;
    private const string Name = "packs/fuzz/art/case.png";

    // Limits far under the defaults, so a case that would read or inflate without bound is stopped in
    // microseconds and the target can say that no picture came back past one. Every one of them is reachable
    // by a drawn or mutated file: the largest picture drawn below is 8 by 8 four-byte pixels, 264 bytes of
    // rows, and a mutated header asking for more than 512 of them is refused by the inflated-byte limit
    // rather than by the pixel count. The values themselves are what the unit tests cover.
    private static readonly PngLimits Limits = new()
    {
        MaxDimension = 64,
        MaxPixels = 256,
        MaxChunkBytes = 1024,
        MaxInflatedBytes = 512,
    };

    // The bytes a PNG is really made of: the signature, the chunk types the decoder knows and some it does
    // not, and the zlib header bytes, so a random draw reaches half-plausible structure far more often than
    // noise does.
    private static readonly byte[] PngAlphabet = Encoding.ASCII.GetBytes("IHDRIDATIENDPLTEsRGBgAMApHYstEXtPNG")
        .Concat<byte>([0x89, 0x0D, 0x0A, 0x1A, 0x0A, 0x78, 0x9C, 0x01, 0x00, 0x02, 0x06, 0x08, 0xFF])
        .ToArray();

    // A picture with something of every path in it: three row filters, four-byte pixels, two ancillary
    // chunks and its deflated data cut into 11-byte IDATs. Every edit, cut and insertion below is made to
    // this file, so one changed byte lands somewhere the decoder has to judge.
    private static readonly byte[] Valid = new PngBytes
    {
        Width = 5,
        Height = 4,
        Pixels = Enumerable.Range(0, 5 * 4 * 4).Select(i => (byte)(i * 31)).ToArray(),
        RowFilters = [0, 1, 3, 4],
        IdatChunkBytes = 11,
        BeforeIdat = [("sRGB", [0]), ("gAMA", [0, 1, 0x86, 0xA0])],
    }.Build();

    private static readonly byte[] ColourTypes = [6, 2, 0, 3, 4];
    private static readonly byte[] BitDepths = [8, 8, 1, 16];
    private static readonly byte[] Interlaces = [0, 0, 1, 2];
    private static readonly byte[][] FilterRuns = [[0], [1], [2], [3], [4], [0, 1, 2, 3, 4], [5]];
    private static readonly int[] ChunkCuts = [int.MaxValue, 1, 3, 11];

    // A case reads bytes already in memory and measured 14.6 microseconds here over 10,000 of them, but the
    // wall clock over one such case is the machine's as much as the decoder's: a collection, the jitter or
    // one descheduling lands on whichever case is running, and the slowest case of a run measured 3 ms to
    // 42 ms with the PC quiet and 145 ms with 24 spinners on its 16 processors - the same cases either way
    // (progress.md, T10). A second is therefore both some seventy thousand times the work a case does and
    // seven times the worst any case was ever seen to take, and a case over it is decoded once more: a
    // machine that stalled on the first decode is not stalled on the second, where a decoder doing too much
    // work on those bytes is slow every time.
    private static readonly TimeSpan PerCase = TimeSpan.FromSeconds(1);

    // The whole sample takes about 150 ms on the owner's PC and measured 200 to 251 ms under that load,
    // because a stall falls on one case out of 10,000 and not on the sample. A minute is the watchdog that
    // turns a decoder stuck inside one case into a failed test rather than a run that never ends.
    private static readonly TimeSpan WholeRun = TimeSpan.FromMinutes(1);

    private static int _casesRun;
    private static int _picturesDecoded;
    private static TimeSpan _slowestCase;

    private static readonly Gen<byte[]> Inputs = Gen.OneOf(
        Gen.Byte.Array[0, 64],
        Gen.Byte.Array[1, 200].Select(DrawnFromThePngAlphabet),
        Gen.Int[0, Valid.Length].Select(length => Valid[..length]),
        Gen.Byte.Array[2, 12].Select(ValidWith),
        Gen.UInt.Select(ValidCutOrStretched),
        Gen.UInt.Select(AssembledFromParts));

    [Test]
    [Category("Slow")]
    public void Read_AnyBytesAtAll_GivesAPictureWithinTheLimitsOrOneRefusal()
    {
        _casesRun = 0;
        _picturesDecoded = 0;
        _slowestCase = TimeSpan.Zero;

        var run = Task.Run(() => Check.Sample(Inputs, Decode, iter: Cases, threads: 1));

        if (!run.Wait(WholeRun))
        {
            Assert.Fail($"the fuzz run did not finish in {WholeRun}; one case is not making progress");
        }

        run.GetAwaiter().GetResult();
        Assert.That(_casesRun, Is.AtLeast(Cases), "the fuzz target must drive the decoder with every case asked for");
        TestContext.Out.WriteLine(
            FormattableString.Invariant(
                $"cases run {_casesRun}, pictures decoded {_picturesDecoded}, slowest case {_slowestCase}"));

        // A generator that stopped reaching a readable picture would leave every check on what the decoder
        // gave back untested while still passing.
        Assert.That(_picturesDecoded, Is.AtLeast(100), "the fuzz target must reach pictures the decoder reads");
    }

    private static void Decode(byte[] source)
    {
        _casesRun++;
        var decoder = new PngDecoder(Limits);
        var started = Stopwatch.GetTimestamp();
        PngImage picture;
        try
        {
            picture = decoder.Read(source, Name);
        }
        catch (PngFormatException refused)
        {
            if (!refused.Message.StartsWith(Name + " is not a PNG this engine reads:", StringComparison.Ordinal))
            {
                throw Failure($"a refusal that does not name the file: {refused.Message}", source);
            }

            CheckTheTime(started, source);
            return;
        }

        _picturesDecoded++;
        CheckTheTime(started, source);
        CheckThePicture(picture, source);
    }

    private static void CheckThePicture(PngImage picture, byte[] source)
    {
        if (picture.Width is < 1 || picture.Width > Limits.MaxDimension
            || picture.Height is < 1 || picture.Height > Limits.MaxDimension)
        {
            throw Failure(
                FormattableString.Invariant($"a picture {picture.Width} by {picture.Height}, past the limit of ")
                    + FormattableString.Invariant($"{Limits.MaxDimension} a side"),
                source);
        }

        var pixels = picture.Width * picture.Height;
        if (pixels > Limits.MaxPixels)
        {
            throw Failure(
                FormattableString.Invariant($"a picture of {pixels} pixels, past the limit of {Limits.MaxPixels}"),
                source);
        }

        if (picture.Pixels.Length != pixels * 4)
        {
            throw Failure(
                FormattableString.Invariant($"{picture.Pixels.Length} bytes of pixels for {pixels} of them"),
                source);
        }
    }

    private static void CheckTheTime(long started, byte[] source)
    {
        var took = Stopwatch.GetElapsedTime(started);
        if (took > _slowestCase)
        {
            _slowestCase = took;
        }

        if (took < PerCase)
        {
            return;
        }

        var again = ReadAgainForTheTime(source);
        if (again >= PerCase)
        {
            throw Failure(FormattableString.Invariant($"no answer in {took} and then in {again}"), source);
        }
    }

    // The same bytes once more, timed and otherwise thrown away: what the first decode of a slow case is read
    // against. Whatever the decoder answers here the first decode has already judged, so only the clock is
    // read, and this decode does none of the checks the first one's answer went through - which can make a
    // slow case pass, never fail.
    private static TimeSpan ReadAgainForTheTime(byte[] source)
    {
        var decoder = new PngDecoder(Limits);
        var started = Stopwatch.GetTimestamp();
        try
        {
            _ = decoder.Read(source, Name);
        }
        catch (PngFormatException)
        {
            // A refusal is an answer, and it is the time it took that is being read.
        }

        return Stopwatch.GetElapsedTime(started);
    }

    // What a case fails with, rather than an NUnit assertion: CsCheck shrinks the input and reports the seed
    // that reproduces it only for an exception NUnit did not record itself (progress.md, T4).
    private static InvalidOperationException Failure(string what, byte[] source) =>
        new($"the decoder gave {what} on {Shown(source)}");

    // One draw picks the whole shape of a file: its size, the form its header declares, how its rows are
    // filtered, how its deflated data is cut into chunks and which of nine damages it carries. A case is
    // therefore often a file the decoder reads all the way through, which noise never is.
    private static byte[] AssembledFromParts(uint draw)
    {
        var width = (int)(draw % 8) + 1;
        draw /= 8;
        var height = (int)(draw % 8) + 1;
        draw /= 8;
        var colourType = ColourTypes[draw % (uint)ColourTypes.Length];
        draw /= (uint)ColourTypes.Length;
        var bitDepth = BitDepths[draw % (uint)BitDepths.Length];
        draw /= (uint)BitDepths.Length;
        var interlace = Interlaces[draw % (uint)Interlaces.Length];
        draw /= (uint)Interlaces.Length;
        var filters = FilterRuns[draw % (uint)FilterRuns.Length];
        draw /= (uint)FilterRuns.Length;
        var chunkCut = ChunkCuts[draw % (uint)ChunkCuts.Length];
        draw /= (uint)ChunkCuts.Length;
        var damage = draw % 9;
        draw /= 9;
        var ancillary = draw % 2 == 0;

        // The bytes written are three or four a pixel, as the test-side writer counts them; a header
        // declaring greyscale or a palette over them is a file the decoder refuses at its header anyway.
        var channels = colourType == 2 ? 3 : 4;
        var picture = new PngBytes
        {
            Width = width,
            Height = height,
            ColourType = colourType,
            BitDepth = bitDepth,
            Interlace = interlace,
            Pixels = Enumerable.Range(0, width * height * channels).Select(i => (byte)(i * 37)).ToArray(),
            RowFilters = filters,
            IdatChunkBytes = chunkCut,
            BeforeIdat = ancillary ? [("tEXt", [0x61, 0x00, 0x62])] : [],
        };

        return Damaged(picture, damage).Build();
    }

    private static PngBytes Damaged(PngBytes picture, uint damage) => damage switch
    {
        1 => picture with { WrongCrcOn = "IHDR" },
        2 => picture with { WrongCrcOn = "IDAT" },
        3 => picture with { CorruptDeflate = true },
        4 => picture with { WrongCheckValue = true },
        5 => picture with { PresetDictionary = true },
        6 => picture with { WithIhdr = false },
        7 => picture with { WithIdat = false },
        8 => picture with { WithIend = false },
        _ => picture,
    };

    private static byte[] DrawnFromThePngAlphabet(byte[] draws)
    {
        var picked = new byte[draws.Length];
        for (var i = 0; i < draws.Length; i++)
        {
            picked[i] = PngAlphabet[draws[i] % PngAlphabet.Length];
        }

        return picked;
    }

    // Each pair of drawn bytes is one edit: where in the valid file, and what to put there.
    private static byte[] ValidWith(byte[] edits)
    {
        var mutated = Valid[..];
        for (var i = 0; i + 1 < edits.Length; i += 2)
        {
            mutated[edits[i] % mutated.Length] = edits[i + 1];
        }

        return mutated;
    }

    // One byte of the valid file taken out, or one put in: the damage that moves every chunk header after
    // it, which a substitution never does.
    private static byte[] ValidCutOrStretched(uint draw)
    {
        var at = (int)(draw % (uint)Valid.Length);
        var inserted = (byte)(draw >> 16);
        return draw % 2 == 0
            ? [.. Valid[..at], .. Valid[(at + 1)..]]
            : [.. Valid[..at], inserted, .. Valid[at..]];
    }

    private static string Shown(byte[] source)
    {
        var text = Convert.ToHexString(source);
        return text.Length <= 160 ? $"0x{text}" : $"0x{text[..160]}... ({source.Length} bytes)";
    }
}
