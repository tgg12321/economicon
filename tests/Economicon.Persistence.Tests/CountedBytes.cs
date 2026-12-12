// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Persistence.Tests;

/// <summary>
/// A stream that keeps no bytes and counts them: what a log's writer puts in a file, without a file. A
/// <see cref="MemoryStream"/> would grow with the run, which is the very thing the writer must not do.
/// </summary>
internal sealed class CountedBytes : Stream
{
    /// <summary>How many bytes the writer has put in the stream, and how many times it wrote.</summary>
    internal long ByteCount { get; private set; }

    internal int WriteCount { get; private set; }

    public override bool CanRead => false;

    public override bool CanSeek => false;

    public override bool CanWrite => true;

    public override long Length => ByteCount;

    public override long Position
    {
        get => ByteCount;
        set => throw new NotSupportedException();
    }

    public override void Write(ReadOnlySpan<byte> buffer)
    {
        ByteCount += buffer.Length;
        WriteCount++;
    }

    public override void Write(byte[] buffer, int offset, int count) =>
        Write(buffer.AsSpan(offset, count));

    public override void Flush()
    {
    }

    public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();

    public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

    public override void SetLength(long value) => throw new NotSupportedException();
}
