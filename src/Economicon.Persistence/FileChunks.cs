// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Persistence;

/// <summary>
/// A stream that frames what is written to it as chunks of one kind: every write becomes one chunk of the
/// file, and the same bytes unframed in the copy where the caller asked for one, so the writer's own buffer
/// is the only one in the way and its bytes reach both files unchanged.
/// </summary>
/// <remarks>
/// A replay (<see cref="ReplayFormat"/>) and a failure bundle (<see cref="FailureBundleFormat"/>) are framed
/// alike: a chunk says how long it is before it says anything else, so a reader of either steps over a kind
/// it does not know.
/// </remarks>
internal sealed class FileChunks(Stream output, byte kind, Stream? copy) : Stream
{
    /// <summary>How many bytes a chunk takes before its own: its kind and its length.</summary>
    internal const int HeaderBytes = sizeof(byte) + sizeof(uint);

    private readonly ByteWriter _header = new(HeaderBytes, HeaderBytes);

    public override bool CanRead => false;

    public override bool CanSeek => false;

    public override bool CanWrite => true;

    public override long Length => throw new NotSupportedException();

    public override long Position
    {
        get => throw new NotSupportedException();
        set => throw new NotSupportedException();
    }

    public override void Write(ReadOnlySpan<byte> buffer)
    {
        if (buffer.IsEmpty)
        {
            return;
        }

        _header.Clear();
        _header.WriteByte(kind);
        _header.WriteUInt32((uint)buffer.Length);
        output.Write(_header.Written);
        output.Write(buffer);
        copy?.Write(buffer);
    }

    public override void Write(byte[] buffer, int offset, int count) =>
        Write(buffer.AsSpan(offset, count));

    public override void Flush()
    {
        output.Flush();
        copy?.Flush();
    }

    public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();

    public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

    public override void SetLength(long value) => throw new NotSupportedException();
}
