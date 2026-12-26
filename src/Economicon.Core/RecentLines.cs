// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Core;

/// <summary>
/// The last lines a log wrote, kept in memory so that a crash report can hold the run's own log without
/// reading back the file the log's writer thread is still filling. A log appends every line it admits; what
/// no longer fits falls off the front, oldest first, so the ring always holds the most recent whole lines
/// and never grows.
/// </summary>
/// <remarks>
/// <para>
/// Both the bytes and the line slots are taken once, when the ring is made: appending a line copies it and
/// allocates nothing, whichever thread logs. A line longer than the whole ring cannot be kept at all - it is
/// dropped and counted rather than written in part, because half a line is not a line a reader can parse.
/// </para>
/// <para>
/// The ring is read by a crash report, on whichever thread failed, while other threads may still be logging,
/// so it holds the reader off for a line's copy alone and the reader waits no longer than it was told to.
/// </para>
/// </remarks>
public sealed class RecentLines
{
    // Entered through the lock keyword on an object and not a System.Threading.Lock: a thread's first wait on
    // a Lock allocates, and a line must cost nothing on the heap however many threads log (JsonLinesLog).
    private readonly object _gate = new();

    private readonly byte[] _bytes;

    // The length of each line kept, oldest at _firstLine. Lengths rather than offsets: the oldest line's
    // start is all the reader needs, and dropping a line moves that start on by its own length.
    private readonly int[] _lineLengths;

    private int _firstLine;
    private int _lineCount;

    // Where the oldest line kept begins, and how many bytes the kept lines come to. The line being written
    // follows them, so its first byte is always at _firstByte + _byteCount: dropping a line moves the one up
    // and the other down by the same amount, leaving what is half written where it is.
    private int _firstByte;
    private int _byteCount;

    private int _pendingBytes;
    private bool _pendingIsTooLong;
    private long _linesEnded;

    /// <summary>
    /// A ring holding at most <paramref name="byteCapacity"/> bytes of at most
    /// <paramref name="lineCapacity"/> lines, both taken now and never grown.
    /// </summary>
    public RecentLines(int byteCapacity, int lineCapacity)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(byteCapacity);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(lineCapacity);

        _bytes = new byte[byteCapacity];
        _lineLengths = new int[lineCapacity];
    }

    /// <summary>
    /// Writes the lines the ring holds, in the order they were written, and answers which they were; none
    /// when another thread held the ring for longer than <paramref name="wait"/>, so that a report written on
    /// a failing thread is never held up by one that is still logging.
    /// </summary>
    public RecentLinesKept? TryCopyTo(Stream output, TimeSpan wait)
    {
        ArgumentNullException.ThrowIfNull(output);

        if (!Monitor.TryEnter(_gate, wait))
        {
            return null;
        }

        try
        {
            var upToTheEnd = _bytes.Length - _firstByte;
            var first = _byteCount < upToTheEnd ? _byteCount : upToTheEnd;
            output.Write(_bytes, _firstByte, first);
            output.Write(_bytes, 0, _byteCount - first);

            // The ring holds the last _lineCount lines that ended, with nothing missing between them: a line
            // too long for the whole ring empties it, so there is never a gap for a reader to wonder about.
            return _lineCount == 0
                ? new RecentLinesKept(0, 0, _linesEnded)
                : new RecentLinesKept(_linesEnded - _lineCount + 1, _linesEnded, _linesEnded - _lineCount);
        }
        finally
        {
            Monitor.Exit(_gate);
        }
    }

    /// <summary>Adds <paramref name="utf8"/> to the line being written, which <see cref="LineEnded"/> keeps.</summary>
    internal void Append(ReadOnlySpan<byte> utf8)
    {
        lock (_gate)
        {
            if (_pendingIsTooLong)
            {
                return;
            }

            MakeRoomFor(utf8.Length);
            if (_byteCount + _pendingBytes + utf8.Length > _bytes.Length)
            {
                // Nothing was left to drop and it still does not fit: this line is longer than the ring.
                _pendingIsTooLong = true;
                _pendingBytes = 0;
                return;
            }

            CopyIn(utf8);
            _pendingBytes += utf8.Length;
        }
    }

    /// <summary>Keeps the line written since the last one ended, dropping whatever had to make room for it.</summary>
    internal void LineEnded()
    {
        lock (_gate)
        {
            _linesEnded++;
            if (_pendingIsTooLong)
            {
                _pendingIsTooLong = false;
                return;
            }

            if (_lineCount == _lineLengths.Length)
            {
                DropTheOldestLine();
            }

            _lineLengths[(_firstLine + _lineCount) % _lineLengths.Length] = _pendingBytes;
            _lineCount++;
            _byteCount += _pendingBytes;
            _pendingBytes = 0;
        }
    }

    private void MakeRoomFor(int more)
    {
        while (_lineCount > 0 && _byteCount + _pendingBytes + more > _bytes.Length)
        {
            DropTheOldestLine();
        }
    }

    private void DropTheOldestLine()
    {
        var length = _lineLengths[_firstLine];
        _firstLine = (_firstLine + 1) % _lineLengths.Length;
        _lineCount--;
        _firstByte = (_firstByte + length) % _bytes.Length;
        _byteCount -= length;
    }

    private void CopyIn(ReadOnlySpan<byte> utf8)
    {
        var at = (_firstByte + _byteCount + _pendingBytes) % _bytes.Length;
        var upToTheEnd = _bytes.Length - at;
        if (utf8.Length <= upToTheEnd)
        {
            utf8.CopyTo(_bytes.AsSpan(at));
            return;
        }

        utf8[..upToTheEnd].CopyTo(_bytes.AsSpan(at));
        utf8[upToTheEnd..].CopyTo(_bytes.AsSpan(0));
    }
}
