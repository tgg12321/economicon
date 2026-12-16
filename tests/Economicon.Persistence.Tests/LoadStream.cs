// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Persistence.Tests;

/// <summary>
/// Where a background load's bytes come from in a test: the save's bytes, served a few at a time, saying
/// which thread read them and letting a test look at something of its own at each read while a load is in
/// flight.
/// </summary>
internal sealed class LoadStream : Stream
{
    private readonly MemoryStream _bytes;
    private readonly int _mostPerRead;
    private readonly SemaphoreSlim _read = new(initialCount: 0);

    internal LoadStream(byte[] bytes, int mostPerRead = int.MaxValue)
    {
        _bytes = new MemoryStream(bytes, writable: false);
        _mostPerRead = mostPerRead;
    }

    /// <summary>The managed id of the thread that read this stream, or 0 while nothing has.</summary>
    internal int ReadingThreadId { get; private set; }

    /// <summary>The name of that thread, which says whether it was one of the tick pool's workers.</summary>
    internal string? ReadingThreadName { get; private set; }

    /// <summary>Whether more than one thread read this stream, which a load of one save never does.</summary>
    internal bool ReadOnMoreThanOneThread { get; private set; }

    /// <summary>What a test reads at each read, which is where a load is in flight. Nothing by default.</summary>
    internal Action? AtEachRead { get; set; }

    /// <summary>Whether something read this stream within <paramref name="within"/>.</summary>
    internal bool WaitUntilItIsRead(TimeSpan within) => _read.Wait(within);

    public override bool CanRead => true;

    public override bool CanSeek => _bytes.CanSeek;

    public override bool CanWrite => false;

    public override long Length => _bytes.Length;

    public override long Position
    {
        get => _bytes.Position;
        set => _bytes.Position = value;
    }

    public override int Read(byte[] buffer, int offset, int count)
    {
        var thread = Environment.CurrentManagedThreadId;
        if (ReadingThreadId != 0 && ReadingThreadId != thread)
        {
            ReadOnMoreThanOneThread = true;
        }

        ReadingThreadId = thread;
        ReadingThreadName = Thread.CurrentThread.Name;
        var read = _bytes.Read(buffer, offset, int.Min(count, _mostPerRead));
        _read.Release();
        AtEachRead?.Invoke();
        return read;
    }

    public override long Seek(long offset, SeekOrigin origin) => _bytes.Seek(offset, origin);

    public override void Flush() => _bytes.Flush();

    public override void SetLength(long value) => throw new NotSupportedException();

    public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _bytes.Dispose();
            _read.Dispose();
        }

        base.Dispose(disposing);
    }
}
