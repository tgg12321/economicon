// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Persistence.Tests;

/// <summary>
/// Where a background save's bytes go in a test: it keeps them, says which thread wrote them, can be made to
/// hold the writer after so many bytes, and lets a test look at something of its own at each write while a
/// save is in flight.
/// </summary>
internal sealed class SaveStream : Stream
{
    private readonly MemoryStream _bytes = new();
    private readonly ManualResetEventSlim _writing = new(initialState: false);
    private readonly ManualResetEventSlim _mayGoOn = new(initialState: true);
    private readonly ManualResetEventSlim _held = new(initialState: false);
    private long _holdAfterBytes = long.MaxValue;

    /// <summary>The managed id of the thread that wrote to this stream, or 0 while nothing has.</summary>
    internal int WritingThreadId { get; private set; }

    /// <summary>The name of that thread, which says whether it was one of the tick pool's workers.</summary>
    internal string? WritingThreadName { get; private set; }

    /// <summary>What a test reads at each write, which is where a save is in flight. Nothing by default.</summary>
    internal Action? AtEachWrite { get; set; }

    public override bool CanRead => false;

    public override bool CanSeek => false;

    public override bool CanWrite => true;

    public override long Length => _bytes.Length;

    public override long Position
    {
        get => _bytes.Position;
        set => throw new NotSupportedException();
    }

    /// <summary>The bytes written so far.</summary>
    internal byte[] Bytes => _bytes.ToArray();

    /// <summary>Holds the thread that writes this stream once <paramref name="bytes"/> of it are written.</summary>
    internal void HoldTheWriterAfter(long bytes) => _holdAfterBytes = bytes;

    /// <summary>Lets a held writer go on, and holds no writer after.</summary>
    internal void LetTheWriterGo()
    {
        _holdAfterBytes = long.MaxValue;
        _mayGoOn.Set();
    }

    /// <summary>Whether a thread started writing this stream within <paramref name="within"/>.</summary>
    internal bool WaitUntilItIsWritten(TimeSpan within) => _writing.Wait(within);

    /// <summary>Whether the thread writing this stream was held within <paramref name="within"/>.</summary>
    internal bool WaitUntilItIsHeld(TimeSpan within) => _held.Wait(within);

    public override void Write(byte[] buffer, int offset, int count) =>
        Write(buffer.AsSpan(offset, count));

    public override void Write(ReadOnlySpan<byte> buffer)
    {
        WritingThreadId = Environment.CurrentManagedThreadId;
        WritingThreadName = Thread.CurrentThread.Name;
        AtEachWrite?.Invoke();
        _writing.Set();
        if (_bytes.Length >= _holdAfterBytes)
        {
            _mayGoOn.Reset();
            _held.Set();
            _mayGoOn.Wait();
        }

        _bytes.Write(buffer);
    }

    public override void Flush() => _bytes.Flush();

    public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();

    public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

    public override void SetLength(long value) => throw new NotSupportedException();

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _writing.Dispose();
            _held.Dispose();
            _mayGoOn.Dispose();
            _bytes.Dispose();
        }

        base.Dispose(disposing);
    }
}
