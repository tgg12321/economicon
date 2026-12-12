// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Cli;

/// <summary>
/// Where a measured save's bytes go: it counts them and keeps none. A benchmark pass measures what the engine
/// costs to compress and write a snapshot, not what this PC's disk costs, the way every world scenario's log
/// writes its lines to <see cref="Stream.Null"/> (<c>EngineSuite.StartDiagLoad</c>); and ten saves of a large
/// world kept in memory would be hundreds of megabytes of a pass.
/// </summary>
public sealed class SaveToNowhereStream : Stream
{
    private long _written;

    /// <summary>The bytes written to it so far, which is the compressed size of what went through it.</summary>
    public long BytesWritten => Volatile.Read(ref _written);

    public override bool CanRead => false;

    public override bool CanSeek => false;

    public override bool CanWrite => true;

    public override long Length => BytesWritten;

    public override long Position
    {
        get => BytesWritten;
        set => throw new NotSupportedException("A save keeps no bytes to seek in.");
    }

    public override void Write(byte[] buffer, int offset, int count)
    {
        ArgumentNullException.ThrowIfNull(buffer);

        Write(buffer.AsSpan(offset, count));
    }

    // Written by the saving thread and read by whoever reports the save, so the count crosses threads.
    public override void Write(ReadOnlySpan<byte> buffer) =>
        Volatile.Write(ref _written, _written + buffer.Length);

    public override void Flush()
    {
    }

    public override int Read(byte[] buffer, int offset, int count) =>
        throw new NotSupportedException("A save keeps no bytes to read back.");

    public override long Seek(long offset, SeekOrigin origin) =>
        throw new NotSupportedException("A save keeps no bytes to seek in.");

    public override void SetLength(long value) =>
        throw new NotSupportedException("A save keeps no bytes to cut short.");
}
