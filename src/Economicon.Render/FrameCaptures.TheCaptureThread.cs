// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Render;

/// <content>
/// What the capture thread does with a slot the frame thread handed over: wait the GPU copy, read the
/// downloaded pixels, encode them and write the file, then count what it allocated and let the slot go. None
/// of it runs on the thread running frames, which is the whole point of the thread
/// (<see cref="FrameCaptures"/>).
/// </content>
public sealed partial class FrameCaptures
{
    // The capture thread: one capture at a time, in the order they were begun, until it is disposed and the
    // queue is empty.
    private void FinishCaptures()
    {
        lock (_gate)
        {
            CountWhatThisThreadAllocated();
            _started = true;
            Monitor.PulseAll(_gate);
        }

        while (true)
        {
            lock (_gate)
            {
                while (!_stopping && _queueCount == 0)
                {
                    Monitor.Wait(_gate);
                }

                if (_queueCount == 0)
                {
                    return;
                }

                _reading = _slots[_queue[_queueHead]];
                _queueHead = (_queueHead + 1) % _queue.Length;
                _queueCount--;
            }

            var slot = _reading!;
            var failure = FinishOneCapture(slot);
            lock (_gate)
            {
                _reading = null;
                slot.Captured = null;
                slot.Busy = false;
                _outstanding--;
                if (failure is null)
                {
                    _written++;
                    Volatile.Write(ref _threadThatWrote, Environment.CurrentManagedThreadId);
                }
                else
                {
                    _failure ??= failure;
                    _failedPath ??= slot.Path;
                }

                CountWhatThisThreadAllocated();
                Monitor.PulseAll(_gate);
            }
        }
    }

    // The capture thread cannot throw: an exception on it would take the process down, so what SDL or the
    // file system said is left for the next wait to throw on the thread that asked for the capture. A failure
    // stops this capture only; the thread goes on to the next, and the slots can still be freed.
    private Exception? FinishOneCapture(CaptureSlot slot)
    {
        // The seam a test holds to keep the download unfinished while frames go on.
        _wait(_waitForTheCopy);
        var failure = _writer.Write(slot);
        try
        {
            slot.Captured?.Invoke(new CapturedFrame(slot.Path, slot.Width, slot.Height, failure));
        }
        catch (IOException couldNotTell)
        {
            failure ??= couldNotTell;
        }
        catch (UnauthorizedAccessException couldNotTell)
        {
            failure ??= couldNotTell;
        }

        return failure;
    }

    // The capture thread's wait for the copy of the capture it is reading, bound once at construction so
    // holding it costs no closure per capture.
    private void WaitForTheCopy() => _reading!.WaitForTheCopy(_app);

    // Read where no capture is being finished on this thread, so an allocation test's two readings differ by
    // what the captures between them allocated and by nothing else.
    private void CountWhatThisThreadAllocated() =>
        Volatile.Write(ref _allocated, GC.GetAllocatedBytesForCurrentThread());

    // The first failure since the last wait, and then no more: a capture that failed stopped at itself, and
    // the captures after it were written.
    private void ThrowAnyFailure()
    {
        if (_failure is not { } failed)
        {
            return;
        }

        var path = _failedPath;
        _failure = null;
        _failedPath = null;
        throw new IOException($"Could not capture {path}: {failed.Message}", failed);
    }
}
