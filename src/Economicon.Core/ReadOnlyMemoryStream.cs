// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Core;

/// <summary>
/// Bytes already in memory read as a stream, without copying them. <see cref="MemoryStream"/> can wrap an
/// array but not a <see cref="ReadOnlyMemory{T}"/>, which is the shape a pack hands a file's bytes on in, and
/// a decoder that reads a file once needs nothing more than this.
/// </summary>
internal sealed class ReadOnlyMemoryStream(ReadOnlyMemory<byte> bytes) : Stream
{
    private int _read;

    public override bool CanRead => true;

    public override bool CanSeek => false;

    public override bool CanWrite => false;

    public override long Length => bytes.Length;

    public override long Position
    {
        get => _read;
        set => throw new NotSupportedException("A read-only memory stream cannot be positioned.");
    }

    public override int Read(Span<byte> buffer)
    {
        var left = bytes.Length - _read;
        var take = buffer.Length < left ? buffer.Length : left;
        bytes.Span.Slice(_read, take).CopyTo(buffer);
        _read += take;
        return take;
    }

    public override int Read(byte[] buffer, int offset, int count) => Read(buffer.AsSpan(offset, count));

    public override void Flush()
    {
        // Nothing is buffered: every read copies out of the caller's own bytes.
    }

    public override void Write(byte[] buffer, int offset, int count) =>
        throw new NotSupportedException("A read-only memory stream is read-only.");

    public override long Seek(long offset, SeekOrigin origin) =>
        throw new NotSupportedException("A read-only memory stream cannot seek.");

    public override void SetLength(long value) =>
        throw new NotSupportedException("A read-only memory stream cannot be resized.");
}
