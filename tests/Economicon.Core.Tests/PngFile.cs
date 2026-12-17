// SPDX-License-Identifier: AGPL-3.0-only

using System.Buffers.Binary;
using System.IO.Compression;
using System.Text;

namespace Economicon.Core.Tests;

/// <summary>
/// A PNG read back the way the specification says it is laid out, so the tests can check what the encoder
/// wrote without trusting it: the signature, the chunk order, every chunk's length and CRC, the IHDR fields,
/// and the pixels the IDAT data inflates and unfilters to. Nothing but the tests ever reads a PNG; the engine
/// only writes them. The CRC is computed here bit by bit, from the specification's polynomial, so a fault
/// shared with the encoder's table cannot hide.
/// </summary>
internal sealed class PngFile
{
    private static readonly byte[] Signature = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];

    private PngFile(string chunkOrder, ReadOnlySpan<byte> header, byte[] inflated)
    {
        ChunkOrder = chunkOrder;
        Width = (int)BinaryPrimitives.ReadUInt32BigEndian(header);
        Height = (int)BinaryPrimitives.ReadUInt32BigEndian(header[4..]);
        BitDepth = header[8];
        ColourType = header[9];
        CompressionMethod = header[10];
        FilterMethod = header[11];
        Interlace = header[12];

        Channels = ColourType == 6 ? 4 : 3;
        var rowBytes = Width * Channels;
        var stride = 1 + rowBytes;
        if (inflated.Length != Height * stride)
        {
            throw new InvalidDataException(
                $"The IDAT data inflates to {inflated.Length} bytes; {Height} rows of {stride} need "
                + $"{Height * stride}.");
        }

        RowFilters = new byte[Height];
        Pixels = new byte[Height * rowBytes];
        for (var y = 0; y < Height; y++)
        {
            RowFilters[y] = inflated[y * stride];
            Unfilter(
                inflated.AsSpan((y * stride) + 1, rowBytes),
                Pixels.AsSpan(y * rowBytes, rowBytes),
                RowFilters[y],
                Channels);
        }
    }

    /// <summary>The chunk types in the order they appear, e.g. <c>IHDR,IDAT,IEND</c>.</summary>
    internal string ChunkOrder { get; }

    internal int Width { get; }

    internal int Height { get; }

    internal byte BitDepth { get; }

    internal byte ColourType { get; }

    internal byte CompressionMethod { get; }

    internal byte FilterMethod { get; }

    internal byte Interlace { get; }

    /// <summary>The bytes a pixel, read from the colour type: three without an alpha channel, four with one.</summary>
    internal int Channels { get; }

    /// <summary>The filter type byte each row was written with.</summary>
    internal byte[] RowFilters { get; }

    /// <summary>The pixels, <see cref="Channels"/> bytes each, row by row from the top.</summary>
    internal byte[] Pixels { get; }

    internal static PngFile Read(ReadOnlySpan<byte> file)
    {
        if (!file.StartsWith(Signature))
        {
            throw new InvalidDataException("The file does not start with the eight-byte PNG signature.");
        }

        var types = new List<string>();
        byte[]? header = null;
        using var idat = new MemoryStream();
        var rest = file[Signature.Length..];
        while (!rest.IsEmpty)
        {
            var (type, length) = ReadChunk(rest);
            types.Add(type);
            var data = rest.Slice(8, length);
            if (string.Equals(type, "IHDR", StringComparison.Ordinal))
            {
                header = data.ToArray();
            }
            else if (string.Equals(type, "IDAT", StringComparison.Ordinal))
            {
                idat.Write(data);
            }

            rest = rest[(12 + length)..];
        }

        CheckOrder(types);
        if (header!.Length != 13)
        {
            throw new InvalidDataException($"IHDR holds {header.Length} bytes; the specification says 13.");
        }

        return new PngFile(string.Join(',', types), header, Inflate(idat));
    }

    private static (string Type, int Length) ReadChunk(ReadOnlySpan<byte> rest)
    {
        if (rest.Length < 12)
        {
            throw new InvalidDataException($"A chunk needs 12 bytes at least; {rest.Length} are left.");
        }

        var length = BinaryPrimitives.ReadUInt32BigEndian(rest);
        if (length > int.MaxValue)
        {
            throw new InvalidDataException($"A chunk says it holds {length} bytes, more than a PNG allows.");
        }

        var type = Encoding.ASCII.GetString(rest.Slice(4, 4));
        if (rest.Length < 12 + (int)length)
        {
            throw new InvalidDataException(
                $"Chunk '{type}' says it holds {length} bytes, but only {rest.Length - 12} are left.");
        }

        var crc = BinaryPrimitives.ReadUInt32BigEndian(rest[(8 + (int)length)..]);
        var over = CrcOf(rest.Slice(4, 4 + (int)length));
        if (crc != over)
        {
            throw new InvalidDataException(
                $"Chunk '{type}' carries CRC 0x{crc:X8}, but its type and data give 0x{over:X8}.");
        }

        return (type, (int)length);
    }

    private static void CheckOrder(List<string> types)
    {
        if (!string.Equals(types[0], "IHDR", StringComparison.Ordinal))
        {
            throw new InvalidDataException($"The first chunk is '{types[0]}'; the specification says IHDR.");
        }

        if (!string.Equals(types[^1], "IEND", StringComparison.Ordinal))
        {
            throw new InvalidDataException($"The last chunk is '{types[^1]}'; the specification says IEND.");
        }

        var first = types.IndexOf("IDAT");
        var last = types.LastIndexOf("IDAT");
        if (first < 0)
        {
            throw new InvalidDataException("The file holds no IDAT chunk, so it holds no pixels.");
        }

        if (types.Count(type => string.Equals(type, "IDAT", StringComparison.Ordinal)) != (last - first) + 1)
        {
            throw new InvalidDataException("The IDAT chunks are not consecutive, which the specification requires.");
        }
    }

    private static byte[] Inflate(MemoryStream idat)
    {
        idat.Position = 0;
        using var inflating = new ZLibStream(idat, CompressionMode.Decompress);
        using var raw = new MemoryStream();
        inflating.CopyTo(raw);
        return raw.ToArray();
    }

    private static void Unfilter(ReadOnlySpan<byte> filtered, Span<byte> row, byte filter, int channels)
    {
        switch (filter)
        {
            case 0:
                filtered.CopyTo(row);
                return;
            case 1:
                for (var i = 0; i < row.Length; i++)
                {
                    row[i] = (byte)(filtered[i] + (i >= channels ? row[i - channels] : 0));
                }

                return;
            default:
                throw new InvalidDataException(
                    $"Row filter {filter} is not one this reader reconstructs; the encoder writes 1 (Sub).");
        }
    }

    // CRC-32/ISO-HDLC the long way round, as the PNG specification states it (section 5.5): all ones in, the
    // reflected polynomial 0xEDB88320 shifted a bit at a time, every bit inverted on the way out.
    private static uint CrcOf(ReadOnlySpan<byte> data)
    {
        var crc = 0xFFFFFFFFu;
        foreach (var value in data)
        {
            crc ^= value;
            for (var bit = 0; bit < 8; bit++)
            {
                crc = (crc & 1) != 0 ? 0xEDB88320u ^ (crc >> 1) : crc >> 1;
            }
        }

        return crc ^ 0xFFFFFFFFu;
    }
}
