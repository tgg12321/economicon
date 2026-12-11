// SPDX-License-Identifier: AGPL-3.0-only

using System.IO.Compression;

namespace Economicon.Core;

public sealed partial class PngDecoder
{
    private const byte None = 0;
    private const byte Sub = 1;
    private const byte Up = 2;
    private const byte Average = 3;
    private const byte Paeth = 4;

    /// <summary>
    /// Inflates the pixel data a row at a time and unfilters each row against the one above it, writing RGBA
    /// into the pixels the caller is given. The filter byte travels at the head of its own row, so a row is
    /// one read through the inflater, and the only buffers held are the two rows.
    /// </summary>
    private byte[] ReadPixels(PngChunks chunks, int width, int height, int channels)
    {
        var stride = Stride(width, channels);

        // The tighter of this file's own size and the caller's ceiling, judged before a buffer is taken for
        // it; the row loop below then holds the inflater to it by the bytes it actually produces.
        var implied = (long)height * stride;
        if (implied > _limits.MaxInflatedBytes)
        {
            throw chunks.Fault(FormattableString.Invariant(
                $"its header implies {implied} bytes of inflated pixel data, {height} rows of {stride}, and ")
                + FormattableString.Invariant($"this engine reads at most {_limits.MaxInflatedBytes}"));
        }

        _row = Kept(_row, stride);
        _rowAbove = Kept(_rowAbove, stride);

        // The bytes above the first row are treated as zero (section 9.2).
        _rowAbove.AsSpan(0, stride).Clear();

        var pixels = new byte[width * height * 4];
        using var idat = new IdatReadStream(chunks);
        using var inflating = new ZLibStream(idat, CompressionMode.Decompress);
        try
        {
            ReadRows(chunks, inflating, pixels, width, height, channels);
        }
        catch (InvalidDataException damaged)
        {
            throw Damaged(chunks, damaged);
        }
        catch (IOException damaged)
        {
            throw Damaged(chunks, damaged);
        }

        return pixels;
    }

    /// <summary>A row as the file holds it: its filter byte, then one byte a channel for every pixel.</summary>
    private static int Stride(int width, int channels) => 1 + (width * channels);

    private void ReadRows(PngChunks chunks, Stream inflating, byte[] pixels, int width, int height, int channels)
    {
        var stride = Stride(width, channels);
        for (var y = 0; y < height; y++)
        {
            var row = _row.AsSpan(0, stride);
            if (inflating.ReadAtLeast(row, stride, throwOnEndOfStream: false) != stride)
            {
                throw chunks.Fault(FormattableString.Invariant(
                    $"its inflated pixel data is shorter than its header implies: {height} rows of ")
                    + FormattableString.Invariant($"{stride} bytes, {(long)height * stride} in all"));
            }

            Unfilter(chunks, row, _rowAbove.AsSpan(1, stride - 1), channels);
            ToRgba(row[1..], pixels.AsSpan(y * width * 4, width * 4), channels);
            (_row, _rowAbove) = (_rowAbove, _row);
        }

        // One byte past the rows: it catches data longer than the header implies, and it is also what makes
        // ZLibStream check the stream's own check value, which it only does at the end (T1 record).
        if (inflating.ReadByte() >= 0)
        {
            throw chunks.Fault(FormattableString.Invariant(
                $"its inflated pixel data is longer than its header implies: {height} rows of {stride} ")
                + FormattableString.Invariant($"bytes, {(long)height * stride} in all"));
        }
    }

    /// <summary>
    /// The one fault for compressed pixel data that cannot be inflated. .NET says the same thing for a
    /// corrupt deflate body, a bad zlib header and a wrong check value alike, so the message names the fault
    /// rather than guessing the cause, and carries what .NET said as the inner exception (T1 record, A3).
    /// </summary>
    /// <remarks>
    /// An IOException is caught alongside it because .NET reports a legal zlib header that asks for a preset
    /// dictionary as a ZLibException, which is an IOException and is internal to .NET, so it cannot be caught
    /// by its own type (T3 decision record).
    /// </remarks>
    private static PngFormatException Damaged(PngChunks chunks, Exception said) =>
        new(
            FormattableString.Invariant(
                $"{chunks.Name} is not a PNG this engine reads: its compressed pixel data is damaged, ")
                + "or carries a check value that does not match it.",
            said);

    private static byte[] Kept(byte[] buffer, int length) => buffer.Length >= length ? buffer : new byte[length];

    /// <summary>
    /// Turns the filtered row in <paramref name="row"/> back into its pixels, in place. Each byte is the one
    /// the file holds plus a prediction from the byte to its left (a), the byte above (b) and the byte above
    /// to its left (c), modulo 256, with anything off the image treated as zero (sections 9.2 to 9.4).
    /// </summary>
    private static void Unfilter(PngChunks chunks, Span<byte> row, ReadOnlySpan<byte> above, int channels)
    {
        var filter = row[0];
        var pixels = row[1..];
        switch (filter)
        {
            case None:
                break;

            case Sub:
                for (var i = channels; i < pixels.Length; i++)
                {
                    pixels[i] += pixels[i - channels];
                }

                break;

            case Up:
                for (var i = 0; i < pixels.Length; i++)
                {
                    pixels[i] += above[i];
                }

                break;

            case Average:
                for (var i = 0; i < pixels.Length; i++)
                {
                    // The sum is taken without overflow, in at least nine bits (section 9.3).
                    var left = i >= channels ? pixels[i - channels] : 0;
                    pixels[i] += (byte)((left + above[i]) / 2);
                }

                break;

            case Paeth:
                for (var i = 0; i < pixels.Length; i++)
                {
                    var left = i >= channels ? pixels[i - channels] : 0;
                    var upLeft = i >= channels ? above[i - channels] : 0;
                    pixels[i] += PaethPredictor(left, above[i], upLeft);
                }

                break;

            default:
                throw chunks.Fault(FormattableString.Invariant(
                    $"a row is filtered {filter}; PNG has five row filters, 0 to 4"));
        }
    }

    /// <summary>
    /// Whichever of the byte to the left, the byte above and the byte above to the left is closest to their
    /// linear prediction. The order of the comparisons is the specification's and cannot be altered
    /// (section 9.4); the differences are compared as integers, so no absolute value from System.Math is
    /// needed in a simulation assembly.
    /// </summary>
    private static byte PaethPredictor(int left, int above, int upLeft)
    {
        var predicted = left + above - upLeft;
        var toLeft = predicted - left;
        var toAbove = predicted - above;
        var toUpLeft = predicted - upLeft;
        if (toLeft < 0)
        {
            toLeft = -toLeft;
        }

        if (toAbove < 0)
        {
            toAbove = -toAbove;
        }

        if (toUpLeft < 0)
        {
            toUpLeft = -toUpLeft;
        }

        if (toLeft <= toAbove && toLeft <= toUpLeft)
        {
            return (byte)left;
        }

        return toAbove <= toUpLeft ? (byte)above : (byte)upLeft;
    }

    /// <summary>
    /// Writes a row's pixels out as four bytes each. An image with no alpha channel reads with every pixel
    /// opaque, so a file <see cref="PngEncoder"/> wrote reads back to exactly the pixels it was given.
    /// </summary>
    private static void ToRgba(ReadOnlySpan<byte> row, Span<byte> rgba, int channels)
    {
        if (channels == 4)
        {
            row.CopyTo(rgba);
            return;
        }

        for (var pixel = 0; pixel * 3 < row.Length; pixel++)
        {
            row.Slice(pixel * 3, 3).CopyTo(rgba[(pixel * 4)..]);
            rgba[(pixel * 4) + 3] = 255;
        }
    }
}
