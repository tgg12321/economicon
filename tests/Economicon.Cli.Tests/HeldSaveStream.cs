// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Cli.Tests;

/// <summary>
/// Where a save's bytes go when a test wants the writing thread to fall behind: every write waits on one gate
/// the test holds, so a run's saves pile up exactly as they do on a machine whose writer cannot keep up with
/// the save interval. Several streams of a run share the gate, so holding it holds the run's whole pipeline.
/// </summary>
internal sealed class HeldSaveStream(ManualResetEventSlim gate) : Stream
{
    private long _written;

    public override bool CanRead => false;

    public override bool CanSeek => false;

    public override bool CanWrite => true;

    public override long Length => Volatile.Read(ref _written);

    public override long Position
    {
        get => Length;
        set => throw new NotSupportedException();
    }

    public override void Write(byte[] buffer, int offset, int count)
    {
        ArgumentNullException.ThrowIfNull(buffer);

        Write(buffer.AsSpan(offset, count));
    }

    public override void Write(ReadOnlySpan<byte> buffer)
    {
        gate.Wait();
        Interlocked.Add(ref _written, buffer.Length);
    }

    public override void Flush()
    {
    }

    public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();

    public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

    public override void SetLength(long value) => throw new NotSupportedException();
}
