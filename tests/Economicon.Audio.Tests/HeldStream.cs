// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Audio.Tests;

/// <summary>
/// A file a test can stop being read, or break: the first shows what the mixer does while a decoder is held
/// up (the frame thread must never wait on one, goal.md, *Performance*), the second what it does when the
/// file a track is playing goes away under it.
/// </summary>
/// <remarks>
/// A held read gives up after <see cref="Patience"/> whether the test released it or not, so a test that
/// fails an assertion before releasing fails rather than hanging the run. It is longer than any test waits for the
/// decoder, so a held file never lets go in the middle of a wait.
/// </remarks>
internal sealed class HeldStream(Stream file) : Stream
{
    private static readonly TimeSpan Patience = TimeSpan.FromMinutes(2);

    private readonly ManualResetEventSlim _gate = new(initialState: true);

    private volatile bool _broken;

    private int _parked;

    public override bool CanRead => file.CanRead;

    public override bool CanSeek => file.CanSeek;

    public override bool CanWrite => false;

    public override long Length => file.Length;

    public override long Position
    {
        get => file.Position;
        set => file.Position = value;
    }

    /// <summary>
    /// Whether a read of this file is stopped at the gate. Once a held file has a read parked there, a
    /// decoding thread reading it can give no more frames, which is what lets a test say when a track has
    /// truly run dry rather than being between two of its decoder's blocks.
    /// </summary>
    public bool Parked => Volatile.Read(ref _parked) > 0;

    /// <summary>Stops the next read of this file until <see cref="Release"/>.</summary>
    public void Hold() => _gate.Reset();

    /// <summary>Lets a held read go on.</summary>
    public void Release() => _gate.Set();

    /// <summary>Makes every read from here on fail as a file on a drive that has gone does.</summary>
    public void Break() => _broken = true;

    public override int Read(byte[] buffer, int offset, int count)
    {
        Waited();
        return file.Read(buffer, offset, count);
    }

    public override int Read(Span<byte> buffer)
    {
        Waited();
        return file.Read(buffer);
    }

    public override long Seek(long offset, SeekOrigin origin) => file.Seek(offset, origin);

    public override void Flush() => file.Flush();

    public override void SetLength(long value) => throw new NotSupportedException();

    public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

    private void Waited()
    {
        Interlocked.Increment(ref _parked);
        if (!_gate.Wait(Patience))
        {
            // Nobody is going to release it: a test failed while it held this file. Every read after this one
            // would wait as long again while the track is being closed, which hung a whole run (2026-12-26).
            _gate.Set();
        }

        Interlocked.Decrement(ref _parked);
        if (_broken)
        {
            throw new IOException("the drive this file lies on has gone");
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _gate.Set();
            _gate.Dispose();
            file.Dispose();
        }

        base.Dispose(disposing);
    }
}
