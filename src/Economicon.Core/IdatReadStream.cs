// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Core;

/// <summary>
/// The consecutive <c>IDAT</c> chunks of one image read as a single byte stream, which is what the zlib
/// datastream holding the pixels actually is (W3C PNG 3, section 10.2). It serves the inflater straight out
/// of the file into the inflater's own buffer, so no copy of the compressed data is held, and it stops at the
/// first chunk that is not an <c>IDAT</c>, leaving that chunk for the decoder's walk to judge.
/// </summary>
/// <param name="chunks">The walk, with its first <c>IDAT</c> chunk already open.</param>
internal sealed class IdatReadStream(PngChunks chunks) : Stream
{
    public override bool CanRead => true;

    public override bool CanSeek => false;

    public override bool CanWrite => false;

    public override long Length => throw new NotSupportedException("An IDAT read stream has no length.");

    public override long Position
    {
        get => throw new NotSupportedException("An IDAT read stream has no position.");
        set => throw new NotSupportedException("An IDAT read stream has no position.");
    }

    public override int Read(Span<byte> buffer)
    {
        // A zero-length IDAT chunk is legal (section 11.2.3), so this walks chunks until one holds a byte.
        while (chunks.Left == 0)
        {
            chunks.Finish();
            if (!chunks.Next())
            {
                return 0;
            }

            if (chunks.Type != PngChunks.Idat)
            {
                chunks.PushBack();
                return 0;
            }
        }

        return chunks.ReadSome(buffer);
    }

    public override int Read(byte[] buffer, int offset, int count) => Read(buffer.AsSpan(offset, count));

    public override void Flush()
    {
        // Nothing is held: every byte read comes straight out of the file.
    }

    public override void Write(byte[] buffer, int offset, int count) =>
        throw new NotSupportedException("An IDAT read stream is read-only.");

    public override long Seek(long offset, SeekOrigin origin) =>
        throw new NotSupportedException("An IDAT read stream cannot seek.");

    public override void SetLength(long value) =>
        throw new NotSupportedException("An IDAT read stream has no length.");
}
