// SPDX-License-Identifier: AGPL-3.0-only

using System.Buffers.Binary;
using System.IO.Compression;
using System.Text;

namespace Economicon.Core.Tests;

/// <summary>
/// Builds PNG files the tests dictate byte for byte: the colour type, the filter each row is written with,
/// how many bytes of deflated data go in each <c>IDAT</c> chunk, and any extra chunks before or between the
/// <c>IDAT</c>s. <see cref="PngEncoder"/> writes one shape only (truecolour, every row Sub, one chunk size),
/// so nothing in the engine can drive the decoder over the forms an encoder is allowed to choose; this can.
/// </summary>
internal sealed record PngBytes
{
    /// <summary>PNG colour type 2: red, green and blue, no alpha channel.</summary>
    internal const byte Truecolour = 2;

    /// <summary>PNG colour type 6: red, green, blue and alpha.</summary>
    internal const byte TruecolourWithAlpha = 6;

    private static readonly byte[] Signature = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];

    internal int Width { get; init; }

    internal int Height { get; init; }

    /// <summary>2 (three channels) or 6 (four channels); the pixel bytes follow it.</summary>
    internal byte ColourType { get; init; } = TruecolourWithAlpha;

    /// <summary>What the header says each channel takes. Only 8 makes a file the decoder reads.</summary>
    internal byte BitDepth { get; init; } = 8;

    /// <summary>What the header says about interlacing: 0 none, 1 Adam7, anything else no method PNG has.</summary>
    internal byte Interlace { get; init; }

    /// <summary>What the header says compressed the pixels. Only 0, deflate, is a method PNG defines.</summary>
    internal byte Compression { get; init; }

    /// <summary>What the header says filtered the rows. Only 0, the five row filters, is a method PNG defines.</summary>
    internal byte FilterMethod { get; init; }

    /// <summary>
    /// What the header says the image's width is, when that is not the width the pixels were written at. How
    /// a file whose inflated data is shorter or longer than its header implies is built.
    /// </summary>
    internal int? DeclaredWidth { get; init; }

    /// <summary>What the header says the image's height is, when that is not the height written.</summary>
    internal int? DeclaredHeight { get; init; }

    /// <summary>The unfiltered pixels, row by row from the top, three or four bytes each.</summary>
    internal byte[] Pixels { get; init; } = [];

    /// <summary>
    /// The filter to write each row with, one per row (0 None, 1 Sub, 2 Up, 3 Average, 4 Paeth). A shorter
    /// list repeats, so one entry filters every row the same way.
    /// </summary>
    internal byte[] RowFilters { get; init; } = [0];

    /// <summary>How many bytes of deflated data each <c>IDAT</c> chunk carries.</summary>
    internal int IdatChunkBytes { get; init; } = int.MaxValue;

    /// <summary>Chunks written after <c>IHDR</c> and before the first <c>IDAT</c>.</summary>
    internal (string Type, byte[] Data)[] BeforeIdat { get; init; } = [];

    /// <summary>Chunks written between the first <c>IDAT</c> and the rest, which no legal PNG holds.</summary>
    internal (string Type, byte[] Data)[] BetweenIdats { get; init; } = [];

    /// <summary>Chunks written after the last <c>IDAT</c> and before <c>IEND</c>.</summary>
    internal (string Type, byte[] Data)[] AfterIdat { get; init; } = [];

    /// <summary>Chunks written before <c>IHDR</c>, which no legal PNG holds.</summary>
    internal (string Type, byte[] Data)[] BeforeIhdr { get; init; } = [];

    /// <summary>Whether the <c>IHDR</c> chunk is written at all.</summary>
    internal bool WithIhdr { get; init; } = true;

    /// <summary>Whether any <c>IDAT</c> chunk is written at all.</summary>
    internal bool WithIdat { get; init; } = true;

    /// <summary>Whether the file is closed with the <c>IEND</c> chunk every PNG ends with.</summary>
    internal bool WithIend { get; init; } = true;

    /// <summary>
    /// The type of the chunk whose CRC is written wrong, which is what a file damaged in transit looks like.
    /// </summary>
    internal string? WrongCrcOn { get; init; }

    /// <summary>
    /// Whether the first byte of the deflate data is written as an invalid block type, which damages the
    /// compressed stream structurally rather than only failing its check value.
    /// </summary>
    internal bool CorruptDeflate { get; init; }

    /// <summary>Whether the four check-value bytes the zlib stream ends with are written wrong.</summary>
    internal bool WrongCheckValue { get; init; }

    /// <summary>
    /// Whether the zlib stream's two header bytes are written with the preset-dictionary bit set, which is a
    /// stream .NET's inflater will not read because the dictionary is not there to read it with.
    /// </summary>
    internal bool PresetDictionary { get; init; }

    /// <summary>How many bytes a pixel takes at this colour type.</summary>
    internal int Channels => ColourType == Truecolour ? 3 : 4;

    /// <summary>How many bytes the pixel data deflates to, which is where an IDAT may be cut.</summary>
    internal int DeflatedBytes => Deflate(FilteredRows()).Length;

    internal byte[] Build()
    {
        using var file = new MemoryStream();
        file.Write(Signature);
        WriteChunks(file, BeforeIhdr);
        if (WithIhdr)
        {
            WriteChunk(file, "IHDR", Ihdr());
        }

        WriteChunks(file, BeforeIdat);
        if (WithIdat)
        {
            WriteIdats(file, Carried(Deflate(FilteredRows())));
        }

        WriteChunks(file, AfterIdat);
        if (WithIend)
        {
            WriteChunk(file, "IEND", []);
        }

        return file.ToArray();
    }

    /// <summary>The pixels as four bytes each, which is what the decoder gives back whatever the colour type.</summary>
    internal byte[] ExpectedRgba()
    {
        if (ColourType != Truecolour)
        {
            return Pixels;
        }

        var rgba = new byte[Width * Height * 4];
        for (var pixel = 0; pixel < Width * Height; pixel++)
        {
            Pixels.AsSpan(pixel * 3, 3).CopyTo(rgba.AsSpan(pixel * 4));
            rgba[(pixel * 4) + 3] = 255;
        }

        return rgba;
    }

    private byte[] Ihdr()
    {
        var header = new byte[13];
        BinaryPrimitives.WriteUInt32BigEndian(header, (uint)(DeclaredWidth ?? Width));
        BinaryPrimitives.WriteUInt32BigEndian(header.AsSpan(4), (uint)(DeclaredHeight ?? Height));
        header[8] = BitDepth;
        header[9] = ColourType;
        header[10] = Compression;
        header[11] = FilterMethod;
        header[12] = Interlace;
        return header;
    }

    /// <summary>
    /// The rows the way they go into the deflater: each one its filter byte and then the row's bytes with
    /// that filter applied, against the row above and the pixel to the left (W3C PNG 3, section 9.2).
    /// </summary>
    private byte[] FilteredRows()
    {
        var rowBytes = Width * Channels;
        var stride = 1 + rowBytes;
        var rows = new byte[Height * stride];
        for (var y = 0; y < Height; y++)
        {
            var filter = RowFilters[y % RowFilters.Length];
            var row = rows.AsSpan((y * stride) + 1, rowBytes);
            rows[y * stride] = filter;
            var original = Pixels.AsSpan(y * rowBytes, rowBytes);
            var above = y == 0 ? default : Pixels.AsSpan((y - 1) * rowBytes, rowBytes);
            Filter(original, above, row, filter, Channels);
        }

        return rows;
    }

    private static void Filter(
        ReadOnlySpan<byte> original,
        ReadOnlySpan<byte> above,
        Span<byte> filtered,
        byte filter,
        int channels)
    {
        for (var i = 0; i < original.Length; i++)
        {
            var left = i >= channels ? original[i - channels] : 0;
            var up = above.IsEmpty ? 0 : above[i];
            var upLeft = above.IsEmpty || i < channels ? 0 : above[i - channels];
            filtered[i] = (byte)(original[i] - filter switch
            {
                0 => 0,
                1 => left,
                2 => up,
                3 => (left + up) / 2,
                4 => Paeth(left, up, upLeft),

                // A filter byte PNG does not define: the row goes in unfiltered, so what the decoder meets
                // is a legal row behind an illegal filter byte and nothing else.
                _ => 0,
            });
        }
    }

    private static int Paeth(int a, int b, int c)
    {
        var p = a + b - c;
        var pa = Math.Abs(p - a);
        var pb = Math.Abs(p - b);
        var pc = Math.Abs(p - c);
        return pa <= pb && pa <= pc ? a : pb <= pc ? b : c;
    }

    /// <summary>
    /// The zlib stream as the file carries it: whole, or damaged in one of the two ways .NET reports
    /// identically (a corrupt deflate body and a wrong check value, questions.md A3 of work/m4-pack-art).
    /// </summary>
    private byte[] Carried(byte[] zlib)
    {
        if (CorruptDeflate)
        {
            // Past the two-byte zlib header, the first deflate byte's low three bits are the final-block flag
            // and the block type; 0x07 names block type 3, which deflate does not define (RFC 1951, 3.2.3).
            zlib[2] = 0x07;
        }

        if (WrongCheckValue)
        {
            zlib[^1] ^= 0xFF;
        }

        if (PresetDictionary)
        {
            // Bit 5 of the second header byte says a preset dictionary was used, and its low five bits are
            // the check that makes the two header bytes a multiple of 31 (RFC 1950, 2.2). Both are written
            // here, so the header stays legal and the stream stays unreadable: the dictionary is not in it.
            const int presetDictionary = 0x20;
            var check = 31 - (((zlib[0] * 256) + presetDictionary) % 31);
            zlib[1] = (byte)(presetDictionary + (check == 31 ? 0 : check));
        }

        return zlib;
    }

    private void WriteChunks(Stream file, (string Type, byte[] Data)[] chunks)
    {
        foreach (var (type, data) in chunks)
        {
            WriteChunk(file, type, data);
        }
    }

    private static byte[] Deflate(byte[] rows)
    {
        using var deflated = new MemoryStream();
        using (var zlib = new ZLibStream(deflated, CompressionLevel.Optimal, leaveOpen: true))
        {
            zlib.Write(rows);
        }

        return deflated.ToArray();
    }

    private void WriteIdats(Stream file, byte[] deflated)
    {
        var written = 0;
        var chunks = 0;
        while (written < deflated.Length || chunks == 0)
        {
            var room = deflated.Length - written;
            var take = IdatChunkBytes < room ? IdatChunkBytes : room;
            WriteChunk(file, "IDAT", deflated.AsSpan(written, take).ToArray());
            written += take;
            chunks++;
            if (chunks == 1)
            {
                WriteChunks(file, BetweenIdats);
            }
        }
    }

    private void WriteChunk(Stream file, string type, byte[] data)
    {
        Span<byte> length = stackalloc byte[4];
        BinaryPrimitives.WriteUInt32BigEndian(length, (uint)data.Length);
        file.Write(length);

        var header = Encoding.ASCII.GetBytes(type);
        file.Write(header);
        file.Write(data);

        // The CRC covers the type and the data, not the length (W3C PNG 3, section 5.3).
        var running = Crc32.Fold(Crc32.Initial, header);
        var over = Crc32.Finish(Crc32.Fold(running, data));
        Span<byte> crc = stackalloc byte[4];
        BinaryPrimitives.WriteUInt32BigEndian(crc, string.Equals(type, WrongCrcOn, StringComparison.Ordinal) ? ~over : over);
        file.Write(crc);
    }
}
