// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.ExceptionServices;

namespace Economicon.Core;

/// <summary>
/// Writes a log's full buffers to the host's stream on a thread of its own, in the order they were handed
/// over, so a thread that logs pays for copying a line and never for the stream.
/// </summary>
/// <remarks>
/// Whole buffers change hands: the thread that filled one swaps it for an empty one. When every buffer is
/// full, the writer has fallen behind by all the log can hold, and the thread that logs waits for it: no
/// line is dropped, so what a log holds never depends on how busy the machine was
/// (work/m1-jobs/progress.md, T6).
/// </remarks>
internal sealed class LogStreamWriter : IDisposable
{
    // M0 measured this size: a write to the stream per line or per tick costs more than the lines themselves.
    internal const int BufferBytes = 64 * 1024;

    // One being filled and fifteen waiting for the stream or being written to it: 1 MiB a log. On free cores
    // four are enough for a tick at diag-load's pace never to wait for a file. The rest are for the moments
    // the machine gives this thread no core: with other work on every processor, 800,000 ticks waited for the
    // writer 351 times with four buffers, 37 times with sixteen and once with sixty-four, which would be
    // 4 MiB for every world (progress.md, T6).
    private const int Buffers = 16;

    private readonly Stream _output;
    private readonly Thread _thread;

    // Guards every field below; the writer waits on it for a buffer, and the threads that log for an empty
    // one or for their lines to be written. A monitor: a wait on one allocates nothing (progress.md, T5).
    private readonly object _gate = new();

    // The handed-over buffers the stream has not had yet, oldest first from _oldestWaiting, and the empty ones.
    private readonly byte[][] _waiting = new byte[Buffers - 1][];
    private readonly int[] _waitingLengths = new int[Buffers - 1];
    private readonly byte[][] _empty = new byte[Buffers - 1][];
    private int _oldestWaiting;
    private int _waitingCount;
    private int _emptyCount;

    private long _handedOver;
    private long _written;
    private bool _stopping;
    private Exception? _failure;

    public LogStreamWriter(Stream output)
    {
        _output = output;
        while (_emptyCount < _empty.Length)
        {
            _empty[_emptyCount++] = new byte[BufferBytes];
        }

        _thread = new Thread(WriteUntilStopped)
        {
            // A host that forgets to dispose the log must still be able to exit.
            IsBackground = true,
            Name = "Economicon log writer",
        };
        _thread.Start();
    }

    /// <summary>
    /// Hands over the first <paramref name="length"/> bytes of <paramref name="full"/> for the stream and
    /// returns an empty buffer in its place, waiting for the writer when there is none.
    /// </summary>
    public byte[] Exchange(byte[] full, int length)
    {
        lock (_gate)
        {
            while (_emptyCount == 0 && _failure is null)
            {
                Monitor.Wait(_gate);
            }

            ThrowIfTheStreamFailed();
            var last = (_oldestWaiting + _waitingCount) % _waiting.Length;
            _waiting[last] = full;
            _waitingLengths[last] = length;
            _waitingCount++;
            _handedOver++;
            Monitor.PulseAll(_gate);
            return _empty[--_emptyCount];
        }
    }

    /// <summary>Returns once every buffer handed over before the call is in the stream.</summary>
    public void WaitUntilWritten()
    {
        lock (_gate)
        {
            var handedOver = _handedOver;
            while (_written < handedOver && _failure is null)
            {
                Monitor.Wait(_gate);
            }

            ThrowIfTheStreamFailed();
        }
    }

    /// <summary>Ends the writer's thread once it has written what was handed over.</summary>
    public void Dispose()
    {
        lock (_gate)
        {
            _stopping = true;
            Monitor.PulseAll(_gate);
        }

        _thread.Join();
    }

    private void WriteUntilStopped()
    {
        while (TryTakeTheOldest(out var bytes, out var length))
        {
            try
            {
                _output.Write(bytes, 0, length);
            }
            catch (Exception failure)
            {
                // Not swallowed: carried to the threads that log, which throw it from their next hand-over
                // or flush. Left alone it would end the process from this thread.
                Fail(failure);
                return;
            }

            GiveBack(bytes);
        }
    }

    private bool TryTakeTheOldest(out byte[] bytes, out int length)
    {
        lock (_gate)
        {
            while (_waitingCount == 0)
            {
                if (_stopping)
                {
                    bytes = [];
                    length = 0;
                    return false;
                }

                Monitor.Wait(_gate);
            }

            bytes = _waiting[_oldestWaiting];
            length = _waitingLengths[_oldestWaiting];
            _oldestWaiting = (_oldestWaiting + 1) % _waiting.Length;
            _waitingCount--;
            return true;
        }
    }

    private void GiveBack(byte[] written)
    {
        lock (_gate)
        {
            _empty[_emptyCount++] = written;
            _written++;
            Monitor.PulseAll(_gate);
        }
    }

    private void Fail(Exception failure)
    {
        lock (_gate)
        {
            _failure = failure;
            Monitor.PulseAll(_gate);
        }
    }

    private void ThrowIfTheStreamFailed()
    {
        if (_failure is not null)
        {
            // As the stream threw it, with the stream's own stack trace.
            ExceptionDispatchInfo.Throw(_failure);
        }
    }
}
