// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Platform;
using SDL;
using static SDL.SDL3;

namespace Economicon.Render;

/// <summary>
/// Captures offscreen targets as PNG files without a frame ever waiting for one. The thread running frames
/// records the GPU copy and submits it with a fence, which is all SDL_gpu lets another thread do; a thread of
/// its own waits that fence, reads the downloaded pixels, encodes them and writes the file.
/// </summary>
/// <remarks>
/// A fixed number of capture slots, each owning the download buffer its captures read through, bounds both
/// the captures in flight and the memory they hold; a capture asked for when every slot is busy is refused
/// and the frame goes on. Slots are released only after the capture thread has stopped, so no buffer is ever
/// freed while that thread holds its mapped pixels.
/// </remarks>
public sealed unsafe class FrameCaptures : IDisposable
{
    private readonly App _app;
    private readonly PngEncoder _encoder = new();
    private readonly PictureDestination _destination;
    private readonly DownloadWait _wait;
    private readonly Action _waitForTheCopy;
    private readonly Slot[] _slots;

    // The ring of slots the capture thread has still to read, oldest first, so captures finish in the order
    // they were begun.
    private readonly int[] _queue;

    // What the two threads share: the queue, each slot's state and the thread's own numbers. Held for the
    // handover alone, never while a file is written.
    private readonly object _gate = new();
    private readonly Thread _thread;

    private int _queueHead;
    private int _queueCount;
    private int _outstanding;

    // The capture thread's own numbers: whether it has counted what starting it cost, the bytes it has
    // allocated as of its start or the last capture it finished, which thread finished that capture, how many
    // it has written, and the first failure since the last wait, which that wait throws.
    private bool _started;
    private bool _stopping;
    private long _allocated;
    private int _threadThatWrote;
    private int _written;
    private string? _failedPath;
    private Exception? _failure;

    // The slot the capture thread is reading now. Only that thread touches it, between taking the slot off
    // the queue and finishing with it, so the wait seam can reach the fence without allocating a closure.
    private Slot? _reading;

    private bool _disposed;

    /// <summary>
    /// Creates <paramref name="capacity"/> capture slots and starts the thread that finishes their captures,
    /// writing to the files at the paths it is given, or to <paramref name="destination"/> where one is
    /// handed in. Dispose it before its <paramref name="app"/>.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="capacity"/> is not positive.</exception>
    public FrameCaptures(App app, int capacity, PictureDestination? destination = null)
        : this(app, capacity, destination, wait: null)
    {
    }

    internal FrameCaptures(App app, int capacity, PictureDestination? destination, DownloadWait? wait)
    {
        ArgumentNullException.ThrowIfNull(app);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(capacity);

        _app = app;
        _destination = destination ?? OpenTheFileAt;
        _wait = wait ?? (copy => copy());
        _waitForTheCopy = WaitForTheCopy;
        _slots = new Slot[capacity];
        for (var i = 0; i < capacity; i++)
        {
            _slots[i] = new Slot();
        }

        _queue = new int[capacity];
        _thread = new Thread(FinishCaptures)
        {
            IsBackground = true,
            Name = "economicon:frame-captures",
        };
        _thread.Start();

        // Starting a thread allocates on it, once. Until the thread has counted that, its count reads 0, and
        // an allocation test whose frames began before the thread got round to it would charge the start to
        // the frames it measured (PictureWrites, after adversary round 2 of m4-pack-art).
        lock (_gate)
        {
            while (!_started)
            {
                Monitor.Wait(_gate);
            }
        }
    }

    /// <summary>How many captures can be in flight at once.</summary>
    public int Capacity => _slots.Length;

    /// <summary>How many captures have been begun but not yet finished.</summary>
    public int CapturesInFlight
    {
        get
        {
            lock (_gate)
            {
                return _outstanding;
            }
        }
    }

    /// <summary>How many captures have been written since this was created.</summary>
    public int CapturesWritten => Volatile.Read(ref _written);

    /// <summary>
    /// The bytes the capture thread had allocated when it started, or later when it last finished a capture,
    /// so an allocation test counts its bytes beside the frame thread's
    /// (<c>Economicon.Testing.Allocation.MeasureEveryThread</c>). It only ever rises, so a reading taken
    /// between two frames can never be too high.
    /// </summary>
    public long BytesTheCaptureThreadAllocated => Volatile.Read(ref _allocated);

    /// <summary>The managed id of the thread that finished the last capture, which a test compares with its own.</summary>
    public int ThreadThatWroteTheLastCapture => Volatile.Read(ref _threadThatWrote);

    /// <summary>
    /// Begins capturing <paramref name="target"/>'s pixels as a PNG file at <paramref name="path"/>, which is
    /// created or overwritten, telling <paramref name="captured"/> on the capture thread once it is readable.
    /// Returns false, without touching the target, when every slot is busy. Returns as soon as the GPU copy is
    /// submitted; <see cref="WaitForEveryCapture"/> says when the files are there.
    /// </summary>
    /// <exception cref="ArgumentException"><paramref name="path"/> is empty or not a path.</exception>
    /// <exception cref="PlatformException">SDL could not begin the download.</exception>
    public bool TryCapture(OffscreenTarget target, string path, FrameCaptured? captured = null)
    {
        ArgumentNullException.ThrowIfNull(target);
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        ObjectDisposedException.ThrowIf(_disposed, this);

        // A path no file system could take throws here, on the thread that asked, rather than on the capture
        // thread, where an exception would take the process down. The path is kept as it was given, so what
        // the caller reads back in an error is what it passed in.
        _ = Path.GetFullPath(path);

        var bytes = checked(target.Width * target.Height * OffscreenTarget.BytesPerPixel);
        var index = ReserveASlot();
        if (index < 0)
        {
            return false;
        }

        // Outside the lock: creating a buffer and recording a copy pass are the frame thread's own work, and
        // the capture thread needs the gate meanwhile to finish the captures before this one.
        var slot = _slots[index];
        SDL_GPUFence* fence;
        try
        {
            GrowTheBuffer(slot, (uint)bytes);
            fence = Download(target, slot);
        }
        catch
        {
            GiveUpTheSlot(slot);
            throw;
        }

        HandOver(index, slot, fence, target, path, captured);
        return true;
    }

    // Takes a slot for a capture about to be recorded, or -1 when every slot is busy.
    private int ReserveASlot()
    {
        lock (_gate)
        {
            for (var i = 0; i < _slots.Length; i++)
            {
                if (_slots[i].Busy)
                {
                    continue;
                }

                _slots[i].Busy = true;
                _outstanding++;
                return i;
            }

            return -1;
        }
    }

    private void GiveUpTheSlot(Slot slot)
    {
        lock (_gate)
        {
            slot.Busy = false;
            _outstanding--;
            Monitor.PulseAll(_gate);
        }
    }

    // Puts the recorded capture on the queue for the capture thread. The size and the path are fixed here,
    // with the pixels the copy was recorded from: a window target resized after this point replaces the
    // target this capture read, and must not be able to give it new dimensions for old pixels.
    private void HandOver(
        int index, Slot slot, SDL_GPUFence* fence, OffscreenTarget target, string path, FrameCaptured? captured)
    {
        lock (_gate)
        {
            slot.Fence = fence;
            slot.Path = path;
            slot.Width = target.Width;
            slot.Height = target.Height;
            slot.Captured = captured;
            _queue[(_queueHead + _queueCount) % _queue.Length] = index;
            _queueCount++;
            Monitor.PulseAll(_gate);
        }
    }

    /// <summary>Waits until every capture begun is on disk and its caller has been told.</summary>
    /// <exception cref="IOException">A capture could not be written, or its caller could not be told.</exception>
    public void WaitForEveryCapture()
    {
        lock (_gate)
        {
            while (_outstanding > 0)
            {
                Monitor.Wait(_gate);
            }

            ThrowAnyFailure();
        }
    }

    /// <summary>
    /// Finishes the captures in flight, so no file is left half written, stops the thread and frees the
    /// slots' download buffers.
    /// </summary>
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        lock (_gate)
        {
            while (_outstanding > 0)
            {
                Monitor.Wait(_gate);
            }

            _stopping = true;
            Monitor.PulseAll(_gate);
        }

        // Only once the capture thread has stopped: until then it may hold a slot's pixels mapped, and SDL
        // frees a transfer buffer as soon as it is safe to, not once the mapping is given back.
        _thread.Join();
        foreach (var slot in _slots)
        {
            if (slot.Buffer is not null)
            {
                SDL_ReleaseGPUTransferBuffer(_app.Device, slot.Buffer);
                slot.Buffer = null;
            }
        }
    }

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
    private Exception? FinishOneCapture(Slot slot)
    {
        var failure = WriteOneCapture(slot);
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

    private Exception? WriteOneCapture(Slot slot)
    {
        try
        {
            // The seam a test holds to keep the download unfinished while frames go on.
            _wait(_waitForTheCopy);

            // Never cycling: with cycle set every backend rotates the buffer's own ring, which belongs to the
            // thread that records copies, not to this one (SDL_gpu_d3d12.c:5873 and the other two backends).
            var downloaded = SDL_MapGPUTransferBuffer(_app.Device, slot.Buffer, cycle: false);
            if (downloaded == 0)
            {
                return GpuCommands.Failure("map a capture's download buffer");
            }

            try
            {
                var bytes = slot.Width * slot.Height * OffscreenTarget.BytesPerPixel;
                using var picture = _destination(slot.Path);
                _encoder.WriteRgba(
                    picture, slot.Width, slot.Height, new ReadOnlySpan<byte>((void*)downloaded, bytes));
            }
            finally
            {
                SDL_UnmapGPUTransferBuffer(_app.Device, slot.Buffer);
            }

            return null;
        }
        catch (IOException failed)
        {
            return failed;
        }
        catch (UnauthorizedAccessException failed)
        {
            return failed;
        }
        catch (PlatformException failed)
        {
            return failed;
        }
    }

    // Waits for the GPU to finish the copy of the capture being read. The fence is let go of first: the wait
    // releases it however it ends, so nothing must be able to release it twice.
    private void WaitForTheCopy()
    {
        var slot = _reading!;
        var fence = slot.Fence;
        slot.Fence = null;
        GpuCommands.WaitForAndRelease(_app, fence, "a capture's download");
    }

    // Records the copy from the target into the slot's buffer and hands it to the GPU with the fence the
    // capture thread waits. Both calls must be on the thread that acquired the command buffer (SDL_gpu.h:541).
    private static SDL_GPUFence* Download(OffscreenTarget target, Slot slot)
    {
        var commands = GpuCommands.Acquire(target.Device);
        var copy = SDL_BeginGPUCopyPass(commands);
        var source = new SDL_GPUTextureRegion
        {
            texture = target.Texture,
            w = (uint)target.Width,
            h = (uint)target.Height,
            d = 1,
        };
        var destination = new SDL_GPUTextureTransferInfo { transfer_buffer = slot.Buffer };
        SDL_DownloadFromGPUTexture(copy, &source, &destination);
        SDL_EndGPUCopyPass(copy);
        return GpuCommands.SubmitWithFence(commands, "a capture's download");
    }

    // A slot keeps the buffer its last capture used, so capturing the same size again creates nothing. The
    // slot is not busy here, so nothing is reading the buffer being replaced.
    private void GrowTheBuffer(Slot slot, uint bytes)
    {
        if (slot.Bytes >= bytes)
        {
            return;
        }

        if (slot.Buffer is not null)
        {
            SDL_ReleaseGPUTransferBuffer(_app.Device, slot.Buffer);
            slot.Buffer = null;
            slot.Bytes = 0;
        }

        var download = new SDL_GPUTransferBufferCreateInfo
        {
            usage = SDL_GPUTransferBufferUsage.SDL_GPU_TRANSFERBUFFERUSAGE_DOWNLOAD,
            size = bytes,
        };
        slot.Buffer = SDL_CreateGPUTransferBuffer(_app.Device, &download);
        if (slot.Buffer is null)
        {
            throw GpuCommands.Failure($"create a download buffer of {bytes} bytes");
        }

        slot.Bytes = bytes;
    }

    // The default destination: the file at the path the capture was given, created or overwritten.
    private static FileStream OpenTheFileAt(string path) =>
        new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.None);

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

    // One capture's place: the download buffer it reads through, kept between captures, and what its capture
    // in flight is.
    private sealed class Slot
    {
        internal SDL_GPUTransferBuffer* Buffer;
        internal uint Bytes;
        internal SDL_GPUFence* Fence;
        internal string Path = string.Empty;
        internal int Width;
        internal int Height;
        internal FrameCaptured? Captured;
        internal bool Busy;
    }
}
