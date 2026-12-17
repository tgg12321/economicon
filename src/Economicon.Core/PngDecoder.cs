// SPDX-License-Identifier: AGPL-3.0-only

using System.Buffers.Binary;

namespace Economicon.Core;

/// <summary>
/// Reads a PNG into eight-bit RGBA pixels: eight bits a channel, not interlaced, red, green and blue with or
/// without an alpha channel (PNG colour types 2 and 6), which is every form the engine's own
/// <see cref="PngEncoder"/> writes and every form Windows' codec writes from a truecolour source (T1 decision
/// record of work/m4-pack-art). Any other form, a damaged file or a file past <see cref="PngLimits"/> is a
/// <see cref="PngFormatException"/> naming the source it came from.
/// </summary>
/// <remarks>
/// One decoder reads any number of images, one at a time, and streams each of them: it holds two rows and a
/// 64 KiB chunk buffer whatever the file declares, so no file can make it hold memory in proportion to the
/// size it claims, and nothing it keeps lands on the large object heap. Decoding is background work and
/// allocates the pixels it hands back; it is never run on a frame thread.
/// </remarks>
public sealed partial class PngDecoder
{
    private const int IhdrLength = 13;
    private const int BytesAPixel = 4;
    private const byte EightBits = 8;
    private const byte Truecolour = 2;
    private const byte TruecolourWithAlpha = 6;

    private const string SupportedForms =
        "this engine reads eight-bit images that are not interlaced, whose pixels are red, green and blue "
        + "with or without an alpha channel (PNG bit depth 8, colour type 2 or 6)";

    private readonly PngLimits _limits;
    private readonly byte[] _ihdr = new byte[IhdrLength];
    private byte[] _row = [];
    private byte[] _rowAbove = [];

    /// <summary>A decoder bound by <paramref name="limits"/>, or by a default set when none is given.</summary>
    /// <exception cref="ArgumentOutOfRangeException">
    /// The limits allow an image whose pixels or whose rows would not fit an array, which the decoder could
    /// not honour: it would overflow a length rather than refuse the file.
    /// </exception>
    public PngDecoder(PngLimits? limits = null)
    {
        _limits = limits ?? new PngLimits();
        CheckTheLimits(_limits);
    }

    // What every PNG starts with (W3C PNG 3, section 5.2). A ReadOnlySpan of constant bytes is read straight
    // from the assembly's data, so it allocates nothing.
    private static ReadOnlySpan<byte> Signature => [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];

    /// <summary>Reads the PNG <paramref name="file"/> holds.</summary>
    /// <param name="file">The whole file's bytes, which are read but never kept or changed.</param>
    /// <param name="name">
    /// What to call this file in a message about it: the pack and path a picture came from, or whatever the
    /// caller knows the bytes by.
    /// </param>
    /// <exception cref="PngFormatException">The bytes are not a PNG this engine reads.</exception>
    public PngImage Read(ReadOnlyMemory<byte> file, string name) => Read(new ReadOnlyMemoryStream(file), name);

    /// <summary>Reads the PNG <paramref name="source"/> holds, from wherever it is positioned.</summary>
    /// <param name="source">
    /// The stream the file is read from. It is neither opened nor closed here, is read once and forwards
    /// only, and is left positioned after the image's last chunk.
    /// </param>
    /// <param name="name">
    /// What to call this file in a message about it: the pack and path a picture came from, or whatever the
    /// caller knows the stream by.
    /// </param>
    /// <exception cref="PngFormatException">The bytes are not a PNG this engine reads.</exception>
    public PngImage Read(Stream source, string name)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentException.ThrowIfNullOrEmpty(name);

        var chunks = new PngChunks(source, name, _limits);
        ReadSignature(chunks, source);

        // IEND is the last chunk of an image (section 5.6), so the walk stops there rather than at the end of
        // the stream: a caller reading a picture out of something larger gets its stream back where the
        // picture ends.
        var walk = default(Walk);
        while (!walk.Ended && chunks.Next())
        {
            ReadChunk(chunks, ref walk);
        }

        if (walk.Pixels is null)
        {
            throw chunks.Fault(walk.Width == 0
                ? "it holds no chunks at all, so it holds no header and no pixels"
                : "it holds no IDAT chunk, so it holds no pixels");
        }

        if (!walk.Ended)
        {
            throw chunks.Fault("it ends without the IEND chunk every PNG closes with");
        }

        return new PngImage(walk.Width, walk.Height, walk.Pixels);
    }

    private void ReadChunk(PngChunks chunks, ref Walk walk)
    {
        CheckPlace(chunks, walk);
        switch (chunks.Type)
        {
            case PngChunks.Ihdr:
                if (walk.Width != 0)
                {
                    throw chunks.Fault("it holds a second IHDR chunk, and an image has one header");
                }

                (walk.Width, walk.Height, walk.Channels) = ReadHeader(chunks);
                chunks.Finish();
                return;

            case PngChunks.Idat:
                if (walk.Pixels is not null)
                {
                    throw chunks.Fault("its IDAT chunks are not consecutive, which the specification requires");
                }

                walk.Pixels = ReadPixels(chunks, walk.Width, walk.Height, walk.Channels);
                DrainIdats(chunks);
                return;

            case PngChunks.Iend:
                walk.Ended = true;
                chunks.Finish();
                return;

            // A suggested palette is allowed in a truecolour image and is nothing to act on, since the
            // engine samples the image's own pixels (sections 4.4.2 and 11.2.2; T1 decision record).
            case PngChunks.Plte:
                chunks.Finish();
                return;

            default:
                SkipUnknown(chunks);
                return;
        }
    }

    /// <summary>
    /// Refuses limits the decoder could not hold a file to. Four bytes a pixel have to fit in one array, and
    /// so does a row of a filter byte and four bytes a pixel, so a caller who raised either limit past that
    /// would overflow a length rather than be told the file is too large.
    /// </summary>
    private static void CheckTheLimits(PngLimits limits)
    {
        const int mostPixels = int.MaxValue / BytesAPixel;
        if (limits.MaxPixels > mostPixels)
        {
            throw new ArgumentOutOfRangeException(
                nameof(limits),
                limits.MaxPixels,
                FormattableString.Invariant($"MaxPixels is at most {mostPixels}, {BytesAPixel} bytes a pixel in one array."));
        }

        const int widestRow = (int.MaxValue - 1) / BytesAPixel;
        if (limits.MaxDimension > widestRow)
        {
            throw new ArgumentOutOfRangeException(
                nameof(limits),
                limits.MaxDimension,
                FormattableString.Invariant($"MaxDimension is at most {widestRow}, one row of that width in one array."));
        }
    }

    /// <summary>
    /// Refuses a chunk that cannot be where it is: the specification says IHDR is the first chunk
    /// (section 5.6, table 7).
    /// </summary>
    private static void CheckPlace(PngChunks chunks, Walk walk)
    {
        if (walk.Width == 0 && chunks.Type != PngChunks.Ihdr)
        {
            throw chunks.Fault(FormattableString.Invariant(
                $"its first chunk is {chunks.TypeName}; the specification says IHDR is first"));
        }
    }

    private static void SkipUnknown(PngChunks chunks)
    {
        if (!chunks.Ancillary)
        {
            throw chunks.Fault(
                FormattableString.Invariant($"chunk {chunks.TypeName} is critical and not one this engine ")
                + "knows, so the image cannot be read as its writer meant it");
        }

        // An unknown ancillary chunk is never an error (section 13.1), and no ancillary chunk changes the
        // RGBA of a truecolour image, so every one of them is read past (T1 record).
        chunks.Finish();
    }

    private static void ReadSignature(PngChunks chunks, Stream source)
    {
        Span<byte> start = stackalloc byte[8];
        var read = source.ReadAtLeast(start, start.Length, throwOnEndOfStream: false);
        if (read < start.Length || !start.SequenceEqual(Signature))
        {
            throw chunks.Fault("it does not start with the eight bytes every PNG starts with");
        }
    }

    /// <summary>
    /// Reads whatever IDAT chunks the inflater did not need (trailing bytes in the last one are ignored, as
    /// section 11.2.3 says) so that each one's CRC is still checked, and stops at the first chunk that is not
    /// an IDAT, leaving it for the walk.
    /// </summary>
    private static void DrainIdats(PngChunks chunks)
    {
        while (!chunks.PushedBack)
        {
            chunks.Finish();
            if (!chunks.Next())
            {
                return;
            }

            if (chunks.Type != PngChunks.Idat)
            {
                chunks.PushBack();
                return;
            }
        }
    }

    private (int Width, int Height, int Channels) ReadHeader(PngChunks chunks)
    {
        if (chunks.Length != IhdrLength)
        {
            throw chunks.Fault(FormattableString.Invariant(
                $"its IHDR chunk holds {chunks.Length} bytes; the specification says {IhdrLength}"));
        }

        chunks.Read(_ihdr);
        var width = BinaryPrimitives.ReadUInt32BigEndian(_ihdr);
        var height = BinaryPrimitives.ReadUInt32BigEndian(_ihdr.AsSpan(4));
        CheckSize(chunks, width, height);
        return ((int)width, (int)height, CheckForm(chunks));
    }

    // Judged before a byte of pixel data is read, so a file declaring a huge image is refused having
    // allocated nothing (design section 8: a declared size is never trusted).
    private void CheckSize(PngChunks chunks, uint width, uint height)
    {
        if (width == 0 || height == 0)
        {
            throw chunks.Fault(FormattableString.Invariant(
                $"its header says the image is {width} by {height} pixels, and an image is at least one by one"));
        }

        if (width > _limits.MaxDimension || height > _limits.MaxDimension)
        {
            throw chunks.Fault(FormattableString.Invariant(
                $"its header says the image is {width} by {height} pixels, and this engine reads images at ")
                + FormattableString.Invariant($"most {_limits.MaxDimension} pixels wide and tall"));
        }

        var count = (long)width * height;
        if (count > _limits.MaxPixels)
        {
            throw chunks.Fault(FormattableString.Invariant(
                $"its header says the image is {width} by {height} pixels, which is {count} pixels, and ")
                + FormattableString.Invariant($"this engine reads at most {_limits.MaxPixels}"));
        }
    }

    private int CheckForm(PngChunks chunks)
    {
        var depth = _ihdr[8];
        var colourType = _ihdr[9];
        if (depth != EightBits || colourType is not (Truecolour or TruecolourWithAlpha))
        {
            throw chunks.Fault(FormattableString.Invariant(
                $"its pixels are bit depth {depth}, colour type {colourType} ({ColourTypeName(colourType)}); ")
                + SupportedForms);
        }

        if (_ihdr[10] != 0)
        {
            throw chunks.Fault(FormattableString.Invariant(
                $"its header names compression method {_ihdr[10]}; PNG defines only 0, which is deflate"));
        }

        if (_ihdr[11] != 0)
        {
            throw chunks.Fault(FormattableString.Invariant(
                $"its header names filter method {_ihdr[11]}; PNG defines only 0, which is the five row filters"));
        }

        if (_ihdr[12] == 1)
        {
            throw chunks.Fault("its pixels are interlaced; " + SupportedForms);
        }

        if (_ihdr[12] != 0)
        {
            throw chunks.Fault(FormattableString.Invariant(
                $"its header names interlace method {_ihdr[12]}; PNG defines only 0 (none) and 1 (Adam7)"));
        }

        return colourType == Truecolour ? 3 : 4;
    }

    /// <summary>How far the walk has got through one file: what the header said, and what has been read.</summary>
    private struct Walk
    {
        internal int Width;
        internal int Height;
        internal int Channels;
        internal byte[]? Pixels;
        internal bool Ended;
    }

    private static string ColourTypeName(byte colourType) => colourType switch
    {
        0 => "greyscale",
        2 => "red, green and blue",
        3 => "a palette",
        4 => "greyscale with an alpha channel",
        6 => "red, green and blue with an alpha channel",
        _ => "no colour type PNG defines",
    };
}
