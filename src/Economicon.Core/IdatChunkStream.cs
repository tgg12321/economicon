// SPDX-License-Identifier: AGPL-3.0-only

using System.Buffers.Binary;
using System.IO.Compression;

namespace Economicon.Core;

/// <summary>
/// Where the deflated pixel data goes on its way to the file: it cuts that data into PNG <c>IDAT</c> chunks of
/// a fixed size, each with its length and CRC. A fixed staging buffer is what lets the encoder write to a
/// stream it cannot seek, since a chunk's length has to be written before its bytes are.
/// </summary>
/// <param name="staging">The caller's buffer, <see cref="ChunkSize"/> bytes, reused for every image.</param>
/// <param name="file">The stream the chunks are written to. It is neither flushed nor closed here.</param>
internal sealed class IdatChunkStream(byte[] staging, Stream file) : Stream
{
    /// <summary>
    /// How large a chunk the staging buffer holds. Under the 85,000-byte large object heap threshold, so the
    /// buffer stays off that heap; the spike measured 8 KiB to 256 KiB as the same time and the same file size
    /// (T1 decision record).
    /// </summary>
    internal const int ChunkSize = 64 * 1024;

    // One millisecond slower than Fastest on a 2,048 x 2,048 grid for a file six times smaller (T1).
    private const CompressionLevel Level = CompressionLevel.Optimal;

    private int _held;

    public override bool CanRead => false;

    public override bool CanSeek => false;

    public override bool CanWrite => true;

    public override long Length => throw new NotSupportedException("An IDAT chunk stream has no length.");

    public override long Position
    {
        get => throw new NotSupportedException("An IDAT chunk stream has no position.");
        set => throw new NotSupportedException("An IDAT chunk stream has no position.");
    }

    /// <summary>Deflates <paramref name="rows"/> into the <c>IDAT</c> chunks of one image.</summary>
    internal static void WriteChunks(Stream file, byte[] staging, ReadOnlySpan<byte> rows)
    {
        using var chunks = new IdatChunkStream(staging, file);
        using (var deflated = new ZLibStream(chunks, Level, leaveOpen: true))
        {
            deflated.Write(rows);
        }

        chunks.Emit();
    }

    public override void Write(ReadOnlySpan<byte> buffer)
    {
        while (!buffer.IsEmpty)
        {
            var room = staging.Length - _held;
            var take = room < buffer.Length ? room : buffer.Length;
            buffer[..take].CopyTo(staging.AsSpan(_held));
            _held += take;
            buffer = buffer[take..];
            if (_held == staging.Length)
            {
                Emit();
            }
        }
    }

    public override void Write(byte[] buffer, int offset, int count) => Write(buffer.AsSpan(offset, count));

    public override void Flush()
    {
        // A chunk's length is written before its bytes, so a part-full chunk cannot go out early. The last
        // one goes out when the deflater has finished and WriteChunks calls Emit.
    }

    public override int Read(byte[] buffer, int offset, int count) =>
        throw new NotSupportedException("An IDAT chunk stream is write-only.");

    public override long Seek(long offset, SeekOrigin origin) =>
        throw new NotSupportedException("An IDAT chunk stream cannot seek.");

    public override void SetLength(long value) =>
        throw new NotSupportedException("An IDAT chunk stream has no length.");

    private void Emit()
    {
        if (_held == 0)
        {
            return;
        }

        Span<byte> header = stackalloc byte[8];
        BinaryPrimitives.WriteUInt32BigEndian(header, (uint)_held);
        "IDAT"u8.CopyTo(header[4..]);
        file.Write(header);
        file.Write(staging, 0, _held);

        // The CRC covers the chunk's type and data but not its length (W3C PNG 3, section 5.3), and both have
        // already gone out, so it is folded from the two pieces rather than from one buffer.
        var running = Crc32.Fold(Crc32.Initial, header[4..]);
        Span<byte> crc = stackalloc byte[4];
        BinaryPrimitives.WriteUInt32BigEndian(crc, Crc32.Finish(Crc32.Fold(running, staging.AsSpan(0, _held))));
        file.Write(crc);

        _held = 0;
    }
}
