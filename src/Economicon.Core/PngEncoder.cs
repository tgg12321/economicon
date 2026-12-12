// SPDX-License-Identifier: AGPL-3.0-only

using System.Buffers.Binary;

namespace Economicon.Core;

/// <summary>
/// Writes an image as a PNG to a stream the caller owns: 8-bit truecolour, either three bytes a pixel (red,
/// green then blue) or four with an alpha channel, every row filtered Sub, the pixel data deflated by .NET's
/// zlib.
/// </summary>
/// <remarks>
/// One encoder writes any number of images, one at a time, and keeps the buffers of the largest it has been
/// given, so writing that size again allocates no buffer of its own. What it cannot avoid is the compressor:
/// .NET 10 has no deflater that can be reused for a second image, so each image allocates that object graph
/// (measured at 280 bytes an image, T2 of work/m2-field-images/progress.md).
/// </remarks>
public sealed class PngEncoder
{
    /// <summary>
    /// The most pixels an image may have: 2^24, four times the 2,048 x 2,048 the engine's own benchmark
    /// draws. It bounds the encoder's row buffer at 48 MiB, and a larger picture is far more likely a mistake
    /// in the caller's width or height than a picture anyone wants.
    /// </summary>
    public const int MaxPixels = 16_777_216;

    private const int RgbBytesPerPixel = 3;
    private const int RgbaBytesPerPixel = 4;
    private const byte Truecolour = 2;
    private const byte TruecolourWithAlpha = 6;
    private const int IhdrLength = 13;

    // Of the five row filters, Sub reads only the three bytes to its left: no copy of the row above, no
    // absolute value (System.Math is banned in a simulation assembly), and the spike measured it the smallest
    // and steadiest of the five on grid data (T1 decision record).
    private const byte SubFilter = 1;

    private readonly byte[] _staging = new byte[IdatChunkStream.ChunkSize];
    private readonly byte[] _chunk = new byte[4 + 4 + IhdrLength + 4];
    private readonly byte[] _ihdr = new byte[IhdrLength];
    private byte[] _rows = [];

    // What every PNG starts with (W3C PNG 3, section 5.2). A ReadOnlySpan of constant bytes is read straight
    // from the assembly's data, so it allocates nothing.
    private static ReadOnlySpan<byte> Signature => [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];

    /// <summary>
    /// Writes <paramref name="pixels"/> as a PNG image <paramref name="width"/> by <paramref name="height"/>
    /// to <paramref name="destination"/>, which it neither opens nor closes and leaves positioned after the
    /// last byte written.
    /// </summary>
    /// <param name="destination">The stream the file is written to, from wherever it is positioned.</param>
    /// <param name="width">The image's width in pixels, at least 1.</param>
    /// <param name="height">The image's height in pixels, at least 1.</param>
    /// <param name="pixels">
    /// The pixels row by row from the top, three bytes each (red, green, blue): exactly
    /// <paramref name="width"/> x <paramref name="height"/> x 3 bytes.
    /// </param>
    /// <exception cref="ArgumentOutOfRangeException">
    /// A dimension is below 1, or the image holds more than <see cref="MaxPixels"/> pixels.
    /// </exception>
    /// <exception cref="ArgumentException"><paramref name="pixels"/> is not the length the size calls for.</exception>
    public void Write(Stream destination, int width, int height, ReadOnlySpan<byte> pixels) =>
        WriteImage(destination, width, height, pixels, RgbBytesPerPixel, Truecolour, "three");

    /// <summary>
    /// Writes <paramref name="pixels"/> as a PNG image with an alpha channel, otherwise exactly as
    /// <see cref="Write"/> does. A readback of a render target keeps its transparency this way.
    /// </summary>
    /// <param name="destination">The stream the file is written to, from wherever it is positioned.</param>
    /// <param name="width">The image's width in pixels, at least 1.</param>
    /// <param name="height">The image's height in pixels, at least 1.</param>
    /// <param name="pixels">
    /// The pixels row by row from the top, four bytes each (red, green, blue, alpha): exactly
    /// <paramref name="width"/> x <paramref name="height"/> x 4 bytes.
    /// </param>
    /// <exception cref="ArgumentOutOfRangeException">
    /// A dimension is below 1, or the image holds more than <see cref="MaxPixels"/> pixels.
    /// </exception>
    /// <exception cref="ArgumentException"><paramref name="pixels"/> is not the length the size calls for.</exception>
    public void WriteRgba(Stream destination, int width, int height, ReadOnlySpan<byte> pixels) =>
        WriteImage(destination, width, height, pixels, RgbaBytesPerPixel, TruecolourWithAlpha, "four");

    private void WriteImage(
        Stream destination,
        int width,
        int height,
        ReadOnlySpan<byte> pixels,
        int bytesPerPixel,
        byte colourType,
        string bytesAPixel)
    {
        ArgumentNullException.ThrowIfNull(destination);
        CheckSize(width, height);
        var needed = (long)width * height * bytesPerPixel;
        if (pixels.Length != needed)
        {
            throw new ArgumentException(
                FormattableString.Invariant(
                    $"An image of {width} by {height} pixels needs {needed} bytes, {bytesAPixel} for each pixel; ")
                + FormattableString.Invariant($"{pixels.Length} were given."),
                nameof(pixels));
        }

        var stride = 1 + (width * bytesPerPixel);
        var rows = Rows(height * stride);
        FilterRows(pixels, rows, height, stride, bytesPerPixel);

        destination.Write(Signature);
        WriteIhdr(destination, width, height, colourType);
        IdatChunkStream.WriteChunks(destination, _staging, rows);
        WriteChunk(destination, "IEND"u8, default);
    }

    private static void CheckSize(int width, int height)
    {
        if (width < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(width), width, "A PNG image is at least one pixel wide.");
        }

        if (height < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(height), height, "A PNG image is at least one pixel tall.");
        }

        var count = (long)width * height;
        if (count > MaxPixels)
        {
            throw new ArgumentOutOfRangeException(
                nameof(width),
                count,
                FormattableString.Invariant(
                    $"An image of {width} by {height} pixels holds {count} pixels; this encoder writes at most ")
                + FormattableString.Invariant($"{MaxPixels}."));
        }
    }

    private static void FilterRows(
        ReadOnlySpan<byte> pixels, Span<byte> rows, int height, int stride, int bytesPerPixel)
    {
        var rowBytes = stride - 1;
        for (var y = 0; y < height; y++)
        {
            var source = pixels.Slice(y * rowBytes, rowBytes);
            var row = rows.Slice(y * stride, stride);
            row[0] = SubFilter;
            var filtered = row[1..];

            // Sub is each byte less the byte of the same channel in the pixel to its left, modulo 256, with
            // nothing to the left of the first pixel (W3C PNG 3, sections 7.3 and 9.2).
            source[..bytesPerPixel].CopyTo(filtered);
            for (var i = bytesPerPixel; i < rowBytes; i++)
            {
                filtered[i] = (byte)(source[i] - source[i - bytesPerPixel]);
            }
        }
    }

    private Span<byte> Rows(int length)
    {
        if (_rows.Length < length)
        {
            _rows = new byte[length];
        }

        return _rows.AsSpan(0, length);
    }

    private void WriteIhdr(Stream destination, int width, int height, byte colourType)
    {
        BinaryPrimitives.WriteUInt32BigEndian(_ihdr, (uint)width);
        BinaryPrimitives.WriteUInt32BigEndian(_ihdr.AsSpan(4), (uint)height);
        _ihdr[8] = 8;   // bit depth: eight bits a channel
        _ihdr[9] = colourType;  // 2: truecolour, no palette and no alpha channel; 6: the same with alpha
        _ihdr[10] = 0;  // the only compression method PNG defines: deflate
        _ihdr[11] = 0;  // the only filter method PNG defines: the five row filters
        _ihdr[12] = 0;  // not interlaced
        WriteChunk(destination, "IHDR"u8, _ihdr);
    }

    private void WriteChunk(Stream destination, ReadOnlySpan<byte> type, ReadOnlySpan<byte> data)
    {
        BinaryPrimitives.WriteUInt32BigEndian(_chunk, (uint)data.Length);
        type.CopyTo(_chunk.AsSpan(4));
        data.CopyTo(_chunk.AsSpan(8));

        // The CRC covers the type and the data, not the length (W3C PNG 3, section 5.3).
        var crc = Crc32.Of(_chunk.AsSpan(4, 4 + data.Length));
        BinaryPrimitives.WriteUInt32BigEndian(_chunk.AsSpan(8 + data.Length), crc);
        destination.Write(_chunk, 0, 12 + data.Length);
    }
}
