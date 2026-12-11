// SPDX-License-Identifier: AGPL-3.0-only

using System.Buffers.Binary;

namespace Economicon.Core;

/// <summary>
/// Walks a PNG's chunks over a stream the decoder is reading once: it opens a chunk, hands out its data in
/// pieces, folds every byte into that chunk's CRC and checks it when the chunk closes (W3C PNG 3,
/// section 5.3). Nothing here holds a chunk, so a chunk's declared length bounds the bytes read, never a
/// buffer, whatever the file claims.
/// </summary>
internal sealed class PngChunks(Stream file, string name, PngLimits limits)
{
    // The chunk types this engine knows by name, as the four-byte literals the specification says to compare
    // (section 5.5): a type is never case-converted, so these are exact values, not strings.
    internal const uint Ihdr = 0x49484452;
    internal const uint Plte = 0x504C5445;
    internal const uint Idat = 0x49444154;
    internal const uint Iend = 0x49454E44;

    // Chunk type bytes are ASCII letters, and bit 5 of each is the one that carries meaning: set (lowercase)
    // in the first byte means ancillary, clear (uppercase) means critical (section 5.4).
    private const uint AncillaryBit = 0x20000000;

    // Where a chunk's data goes when it is skipped rather than read, so its CRC can still be folded over it.
    // One buffer the size the encoder writes its IDATs at, so the largest thing the chunk layer holds is
    // 64 KiB however large a chunk says it is - under the large object heap's threshold (T1 record).
    private readonly byte[] _skipped = new byte[IdatChunkStream.ChunkSize];

    private readonly byte[] _header = new byte[8];
    private uint _crc;
    private bool _pushedBack;

    /// <summary>The name of the source the decoder was given, for every message about this file.</summary>
    internal string Name => name;

    /// <summary>The open chunk's four type bytes as one big-endian value.</summary>
    internal uint Type { get; private set; }

    /// <summary>How many bytes the open chunk declared.</summary>
    internal int Length { get; private set; }

    /// <summary>How many of the open chunk's data bytes have not been read yet.</summary>
    internal int Left { get; private set; }

    /// <summary>Whether the open chunk was put back, so the next <see cref="Next"/> opens it again.</summary>
    internal bool PushedBack => _pushedBack;

    /// <summary>Whether the open chunk is one a decoder may ignore because it does not know it.</summary>
    internal bool Ancillary => (Type & AncillaryBit) != 0;

    /// <summary>The open chunk's type as its four letters, for a message about it.</summary>
    internal string TypeName =>
        new([(char)(Type >> 24), (char)((Type >> 16) & 0xFF), (char)((Type >> 8) & 0xFF), (char)(Type & 0xFF)]);

    /// <summary>Opens the next chunk, or reports that the file ended where a chunk header would start.</summary>
    internal bool Next()
    {
        if (_pushedBack)
        {
            _pushedBack = false;
            return true;
        }

        var read = file.ReadAtLeast(_header, _header.Length, throwOnEndOfStream: false);
        if (read == 0)
        {
            return false;
        }

        if (read < _header.Length)
        {
            throw Fault(FormattableString.Invariant(
                $"a chunk's header needs eight bytes, and the file ends after {read} of them"));
        }

        var length = BinaryPrimitives.ReadUInt32BigEndian(_header);
        Type = BinaryPrimitives.ReadUInt32BigEndian(_header.AsSpan(4));

        // Judged against what the chunk declares before a byte of it is read, which is the only thing a
        // chunk's length can be trusted for: nothing here is sized by it (design section 8). A chunk may
        // declare up to 2^32-1 and the limit is an int, so the comparison is made in long: every chunk PNG
        // allows is either under the limit or refused, and never read as a negative length.
        if (length > limits.MaxChunkBytes)
        {
            throw Fault(FormattableString.Invariant(
                $"chunk {TypeName} says it holds {length} bytes, and this engine reads chunks of at most ")
                + FormattableString.Invariant($"{limits.MaxChunkBytes} bytes"));
        }

        Length = (int)length;
        Left = Length;

        // The CRC covers the type and the data, not the length (section 5.3).
        _crc = Crc32.Fold(Crc32.Initial, _header.AsSpan(4, 4));
        return true;
    }

    /// <summary>
    /// Puts the open chunk back untouched, so the next <see cref="Next"/> opens it again. How the IDAT
    /// stream stops at the first chunk that is not an IDAT without the walk losing it.
    /// </summary>
    internal void PushBack() => _pushedBack = true;

    /// <summary>Reads exactly <paramref name="into"/>'s length from the open chunk's data.</summary>
    internal void Read(Span<byte> into)
    {
        if (ReadSome(into) != into.Length)
        {
            throw Truncated();
        }
    }

    /// <summary>Reads what is left of the open chunk's data, or as much of it as fits.</summary>
    internal int ReadSome(Span<byte> into)
    {
        var take = into.Length < Left ? into.Length : Left;
        if (take == 0)
        {
            return 0;
        }

        var piece = into[..take];
        if (file.ReadAtLeast(piece, take, throwOnEndOfStream: false) != take)
        {
            throw Truncated();
        }

        _crc = Crc32.Fold(_crc, piece);
        Left -= take;
        return take;
    }

    /// <summary>Reads past whatever is left of the open chunk and checks the CRC it carries.</summary>
    internal void Finish()
    {
        while (Left > 0)
        {
            ReadSome(_skipped);
        }

        // The four CRC bytes follow the data and are not part of it, so they are read without folding.
        var carried = _header.AsSpan(0, 4);
        if (file.ReadAtLeast(carried, 4, throwOnEndOfStream: false) != 4)
        {
            throw Fault(FormattableString.Invariant(
                $"chunk {TypeName} ends without the four CRC bytes every chunk carries"));
        }

        var over = Crc32.Finish(_crc);
        if (BinaryPrimitives.ReadUInt32BigEndian(carried) != over)
        {
            throw Fault(FormattableString.Invariant(
                $"chunk {TypeName} carries CRC 0x{BinaryPrimitives.ReadUInt32BigEndian(carried):X8}, ")
                + FormattableString.Invariant($"but its type and data give 0x{over:X8}"));
        }
    }

    /// <summary>One thing wrong with this file, said with the name of the source it came from.</summary>
    internal PngFormatException Fault(string what) =>
        new(FormattableString.Invariant($"{name} is not a PNG this engine reads: {what}."));

    private PngFormatException Truncated() =>
        Fault(FormattableString.Invariant(
            $"chunk {TypeName} says it holds {Length} bytes, and the file ends inside them"));
}
