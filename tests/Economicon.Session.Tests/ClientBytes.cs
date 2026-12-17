// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Session.Tests;

/// <summary>
/// A control client, as the bytes it sent and the bytes the host wrote back, counting how much of what it
/// sent the host actually read: a request the host refuses on its headers must leave its content unread.
/// </summary>
internal sealed class ClientBytes(byte[] sent) : Stream
{
    private readonly MemoryStream _sent = new(sent);
    private readonly MemoryStream _received = new();

    /// <summary>How many of the client's bytes the host has read.</summary>
    internal int ReadCount { get; private set; }

    /// <summary>What the host wrote back, framed as it goes on the wire.</summary>
    internal byte[] Received => _received.ToArray();

    public override bool CanRead => true;

    public override bool CanSeek => false;

    public override bool CanWrite => true;

    public override long Length => _received.Length;

    public override long Position
    {
        get => _received.Position;
        set => throw new NotSupportedException();
    }

    public override int Read(byte[] buffer, int offset, int count)
    {
        var read = _sent.Read(buffer, offset, count);
        ReadCount += read;
        return read;
    }

    public override void Write(byte[] buffer, int offset, int count) => _received.Write(buffer, offset, count);

    public override void Flush() => _received.Flush();

    public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

    public override void SetLength(long value) => throw new NotSupportedException();

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _sent.Dispose();
            _received.Dispose();
        }

        base.Dispose(disposing);
    }
}
