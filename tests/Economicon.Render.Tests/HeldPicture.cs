// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Render.Tests;

/// <summary>
/// A picture destination a test holds open: the writer stops at the picture's first write until the test
/// releases it, so whatever the test measures in between runs while that write is certainly still going.
/// </summary>
/// <remarks>
/// The hold is bounded, so a test that fails before releasing ends rather than leaving the writer parked and
/// its disposal waiting (TextureLoadTests bounds its held art read the same way).
/// </remarks>
internal sealed class HeldPicture(TimeSpan longestHeld) : IDisposable
{
    // The nested write reads this, and a nested type cannot reach the primary constructor's parameter.
    private readonly TimeSpan _longestHeld = longestHeld;
    private readonly MemoryStream _written = new();
    private readonly ManualResetEventSlim _started = new(initialState: false);
    private readonly ManualResetEventSlim _released = new(initialState: false);

    /// <summary>The bytes the writer has written, read once the picture it was given is finished.</summary>
    public byte[] Written => _written.ToArray();

    /// <summary>The stream a picture is written to; give <see cref="PictureWrites"/> one of these.</summary>
    public Stream Open() => new HeldWrite(this);

    /// <summary>Returns once the writer has reached the held picture's first write.</summary>
    public void WaitUntilTheWriteHasStarted() => _started.Wait(_longestHeld);

    /// <summary>Lets the held write run to the end.</summary>
    public void Release() => _released.Set();

    public void Dispose()
    {
        // A test that failed before releasing has already freed the writer by the bound above; setting it
        // here as well means nothing waits on this once the fixture moves on.
        _released.Set();
        _released.Dispose();
        _started.Dispose();
        _written.Dispose();
    }

    // Writes through to the picture's buffer, stopping at the first write until the test releases it.
    private sealed class HeldWrite(HeldPicture picture) : Stream
    {
        private bool _held;

        public override bool CanRead => false;

        public override bool CanSeek => false;

        public override bool CanWrite => true;

        public override long Length => throw new NotSupportedException();

        public override long Position
        {
            get => throw new NotSupportedException();
            set => throw new NotSupportedException();
        }

        public override void Write(byte[] buffer, int offset, int count) => Write(buffer.AsSpan(offset, count));

        public override void Write(ReadOnlySpan<byte> buffer)
        {
            if (!_held)
            {
                _held = true;
                picture._started.Set();
                picture._released.Wait(picture._longestHeld);
            }

            picture._written.Write(buffer);
        }

        public override void Flush()
        {
        }

        public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();

        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

        public override void SetLength(long value) => throw new NotSupportedException();
    }
}
