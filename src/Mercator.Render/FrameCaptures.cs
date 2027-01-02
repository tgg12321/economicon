// SPDX-License-Identifier: AGPL-3.0-only

using Mercator.Platform;

namespace Mercator.Render;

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
public sealed partial class FrameCaptures : IDisposable
{
    private readonly App _app;
    private readonly CaptureWriter _writer;
    private readonly DownloadWait _wait;
    private readonly Action _waitForTheCopy;
    private readonly CaptureSlot[] _slots;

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

    // The download buffers made since this was created, whether by a capture or ahead of one: a whole
    // picture's worth of pixels each, so a frame that raises this did work that happens once for a size.
    private int _buffersMade;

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
    private CaptureSlot? _reading;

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
        _writer = new CaptureWriter(app, destination ?? CaptureWriter.OpenTheFileAt);
        _wait = wait ?? (copy => copy());
        _waitForTheCopy = WaitForTheCopy;
        _slots = new CaptureSlot[capacity];
        for (var i = 0; i < capacity; i++)
        {
            _slots[i] = new CaptureSlot();
        }

        _queue = new int[capacity];
        _thread = new Thread(FinishCaptures)
        {
            IsBackground = true,
            Name = "mercator:frame-captures",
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

    /// <summary>
    /// How many download buffers have been made since this was created, one being a whole picture's worth of
    /// pixels. A frame that raises it made one, which is the one-time work
    /// <see cref="PrepareToCapture"/> exists to take out of the frame a capture is asked for.
    /// </summary>
    public int DownloadBuffersMade => _buffersMade;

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
    /// (<c>Mercator.Testing.Allocation.MeasureEveryThread</c>). It only ever rises, so a reading taken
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

        return TryTake(target, scaledFrom: null, path, captured, arrived: null, number: 0);
    }

    private bool TryTake(
        OffscreenTarget target, OffscreenTarget? scaledFrom, string path, FrameCaptured? captured,
        FramePixelsArrived? arrived, long number)
    {
        var bytes = checked(target.Width * target.Height * OffscreenTarget.BytesPerPixel);
        var index = ReserveASlot();
        if (index < 0)
        {
            return false;
        }

        // Outside the lock: creating a buffer and recording a copy pass are the frame thread's own work, and
        // the capture thread needs the gate meanwhile to finish the captures before this one.
        var slot = _slots[index];
        try
        {
            if (slot.Download(target, (uint)bytes, scaledFrom))
            {
                _buffersMade++;
            }
        }
        catch
        {
            GiveUpTheSlot(slot);
            throw;
        }

        slot.Arrived = arrived;
        slot.Number = number;
        HandOver(index, slot, target, path, captured);
        return true;
    }

    /// <summary>
    /// Begins capturing the frame <paramref name="window"/> last showed, as
    /// <see cref="TryCapture(OffscreenTarget, string, FrameCaptured)"/> does for a picture drawn offscreen.
    /// The capture holds that frame's own pixel size even if the window is resized while it finishes, and no
    /// frame of its own is drawn: what the window is showing is what the file gets.
    /// </summary>
    /// <exception cref="ArgumentException"><paramref name="path"/> is empty or not a path.</exception>
    /// <exception cref="PlatformException">SDL could not begin the download.</exception>
    public bool TryCaptureTheFrameShown(WindowTarget window, string path, FrameCaptured? captured = null)
    {
        ArgumentNullException.ThrowIfNull(window);
        return TryCapture(window.PictureJustPresented, path, captured);
    }

    /// <summary>
    /// Makes one slot's download buffer large enough for a capture of <paramref name="target"/>, before one
    /// is asked for, answering whether it had to make one. A caller spreading this over frames calls it until
    /// it answers false, after which a capture of that size makes nothing.
    /// </summary>
    /// <remarks>
    /// A slot a capture holds is left alone: its buffer was made when that capture was recorded, so it is
    /// already as large as that capture needed.
    /// </remarks>
    /// <exception cref="PlatformException">SDL could not create the buffer.</exception>
    public bool PrepareToCapture(OffscreenTarget target)
    {
        ArgumentNullException.ThrowIfNull(target);
        ObjectDisposedException.ThrowIf(_disposed, this);

        var bytes = (uint)checked(target.Width * target.Height * OffscreenTarget.BytesPerPixel);
        if (TheNextSlotWithoutRoomFor(bytes) is not { } slot)
        {
            return false;
        }

        slot.MakeRoomFor(target, bytes);
        _buffersMade++;
        return true;
    }

    /// <summary>
    /// The same for a capture of the frame <paramref name="window"/> last showed, as
    /// <see cref="TryCaptureTheFrameShown"/> is to <see cref="TryCapture(OffscreenTarget, string, FrameCaptured)"/>.
    /// </summary>
    /// <exception cref="PlatformException">SDL could not create the buffer.</exception>
    public bool PrepareToCaptureTheFrameShown(WindowTarget window)
    {
        ArgumentNullException.ThrowIfNull(window);
        return PrepareToCapture(window.PictureJustPresented);
    }

    // The first slot no capture holds whose buffer is too small, which is the one a preparation makes next,
    // or null when there is nothing left to make. Under the gate, because the capture thread lets a slot go
    // as it finishes with it; a slot found free here stays free, since only the frame thread reserves one.
    private CaptureSlot? TheNextSlotWithoutRoomFor(uint bytes)
    {
        lock (_gate)
        {
            foreach (var slot in _slots)
            {
                if (!slot.Busy && !slot.HasRoomFor(bytes))
                {
                    return slot;
                }
            }

            return null;
        }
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

    private void GiveUpTheSlot(CaptureSlot slot)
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
        int index, CaptureSlot slot, OffscreenTarget target, string path, FrameCaptured? captured)
    {
        lock (_gate)
        {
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
            slot.Release(_app);
        }
    }
}
