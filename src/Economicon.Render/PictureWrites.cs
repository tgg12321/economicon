// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Render;

/// <summary>
/// Saves offscreen targets as PNG files without the frame paying for the encoding: the calling thread reads
/// the target's pixels back and hands them over, and a thread of its own deflates them and writes the file.
/// </summary>
/// <remarks>
/// One picture is in flight at a time, and the pixels live in one buffer grown to the largest target saved so
/// far, so a save of that size again allocates nothing on the calling thread. A save waits for the picture
/// before it and for nothing else; <see cref="WaitForEveryPicture"/> waits for the one in flight.
/// </remarks>
public sealed class PictureWrites : IDisposable
{
    private readonly PngEncoder _encoder = new();
    private readonly PictureDestination _destination;

    // What the two threads share: the picture waiting to be written and the thread's own numbers. Held for
    // the handover alone, never while a file is written, so a save never waits for the encoding of the
    // picture before it to finish inside the lock.
    private readonly object _gate = new();
    private readonly Thread _thread;

    private byte[] _pixels = [];
    private string? _path;
    private int _width;
    private int _height;

    // The write thread's own numbers: whether it has counted what starting it cost, the bytes it has
    // allocated as of its start or the last picture it finished, which thread wrote that picture, how many it
    // has written, and what stopped it, which the next save or wait throws.
    private bool _started;
    private bool _stopping;
    private long _allocated;
    private int _threadThatWrote;
    private int _written;
    private IOException? _failure;

    /// <summary>
    /// Starts the thread that writes the pictures, to the files at the paths it is given, or to
    /// <paramref name="destination"/> where one is handed in.
    /// </summary>
    public PictureWrites(PictureDestination? destination = null)
    {
        _destination = destination ?? OpenTheFileAt;
        _thread = new Thread(WritePictures)
        {
            IsBackground = true,
            Name = "economicon:picture-writes",
        };
        _thread.Start();

        // Starting a thread allocates on it, once (200 bytes on Windows). Until the thread has counted that,
        // its count reads 0, and an allocation test whose frames began before the thread got round to it
        // would charge the start to the frames it measured (TextureUploads, after adversary round 2).
        lock (_gate)
        {
            while (!_started)
            {
                Monitor.Wait(_gate);
            }
        }
    }

    /// <summary>
    /// The bytes the write thread had allocated when it started, or later when it last finished a picture, so
    /// an allocation test counts its bytes beside the frame thread's
    /// (<c>Economicon.Testing.Allocation.MeasureEveryThread</c>). It only ever rises, so a reading taken
    /// between two frames can never be too high.
    /// </summary>
    public long BytesTheWriteThreadAllocated => Volatile.Read(ref _allocated);

    /// <summary>The managed id of the thread that wrote the last picture, which a test compares with its own.</summary>
    public int ThreadThatWroteTheLastPicture => Volatile.Read(ref _threadThatWrote);

    /// <summary>How many pictures have been written since this was created.</summary>
    public int PicturesWritten => Volatile.Read(ref _written);

    /// <summary>
    /// Reads <paramref name="target"/>'s pixels back and hands them to the write thread as a PNG file at
    /// <paramref name="path"/>, which is created or overwritten. Returns once the pixels are read, before the
    /// file is written; <see cref="WaitForEveryPicture"/> says when it is there.
    /// </summary>
    /// <exception cref="ArgumentException"><paramref name="path"/> is empty or not a path.</exception>
    /// <exception cref="IOException">A picture before this one could not be written.</exception>
    /// <exception cref="Platform.PlatformException">SDL could not download the target's pixels.</exception>
    public void Save(OffscreenTarget target, string path)
    {
        ArgumentNullException.ThrowIfNull(target);
        ArgumentException.ThrowIfNullOrWhiteSpace(path);

        // A path no file system could take throws here, on the thread that asked, rather than on the write
        // thread, where an exception would take the process down. The path is kept as it was given, so what
        // the caller reads back in an error is what it passed in.
        _ = Path.GetFullPath(path);

        var bytes = target.Width * target.Height * OffscreenTarget.BytesPerPixel;
        lock (_gate)
        {
            while (_path is not null && _failure is null)
            {
                Monitor.Wait(_gate);
            }

            ThrowAnyFailure();
            if (_pixels.Length < bytes)
            {
                _pixels = new byte[bytes];
            }
        }

        // Outside the lock: the download waits for the GPU, and the write thread holds no picture now.
        target.ReadPixels(_pixels.AsSpan(0, bytes));

        lock (_gate)
        {
            _width = target.Width;
            _height = target.Height;
            _path = path;
            Monitor.Pulse(_gate);
        }
    }

    /// <summary>Waits until the picture in flight is on disk.</summary>
    /// <exception cref="IOException">A picture could not be written.</exception>
    public void WaitForEveryPicture()
    {
        lock (_gate)
        {
            while (_path is not null && _failure is null)
            {
                Monitor.Wait(_gate);
            }

            ThrowAnyFailure();
        }
    }

    /// <summary>Finishes the picture in flight, so no file is left half written, and stops the thread.</summary>
    public void Dispose()
    {
        lock (_gate)
        {
            // A failure has already given up its slot, so this waits for a picture that is still coming only.
            while (_path is not null && _failure is null)
            {
                Monitor.Wait(_gate);
            }

            _stopping = true;
            Monitor.PulseAll(_gate);
        }

        _thread.Join();
    }

    // The write thread: one picture at a time, until it is disposed or a file cannot be written.
    private void WritePictures()
    {
        lock (_gate)
        {
            CountWhatThisThreadAllocated();
            _started = true;
            Monitor.PulseAll(_gate);
        }

        while (true)
        {
            string path;
            int width;
            int height;
            lock (_gate)
            {
                while (!_stopping && _path is null)
                {
                    Monitor.Wait(_gate);
                }

                if (_stopping)
                {
                    return;
                }

                path = _path!;
                width = _width;
                height = _height;
            }

            var failure = WriteOnePicture(path, width, height);
            lock (_gate)
            {
                _path = null;
                _failure = failure;
                if (failure is null)
                {
                    _written++;
                    Volatile.Write(ref _threadThatWrote, Environment.CurrentManagedThreadId);
                }

                CountWhatThisThreadAllocated();
                Monitor.PulseAll(_gate);
                if (failure is not null)
                {
                    return;
                }
            }
        }
    }

    // The write thread cannot throw: an exception on it would take the process down, so what the file system
    // said is left for the next save or wait to throw on the thread that asked for the picture.
    private IOException? WriteOnePicture(string path, int width, int height)
    {
        try
        {
            using var picture = _destination(path);
            _encoder.WriteRgba(
                picture, width, height, _pixels.AsSpan(0, width * height * OffscreenTarget.BytesPerPixel));
            return null;
        }
        catch (IOException failed)
        {
            return Failure(path, failed);
        }
        catch (UnauthorizedAccessException failed)
        {
            return Failure(path, failed);
        }
    }

    // The default destination: the file at the path the save was given, created or overwritten.
    private static FileStream OpenTheFileAt(string path) =>
        new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.None);

    private static IOException Failure(string path, Exception failed) =>
        new($"Could not write the picture {path}: {failed.Message}", failed);

    // Read where no picture is in flight on this thread, so an allocation test's two readings differ by what
    // the pictures between them allocated and by nothing else.
    private void CountWhatThisThreadAllocated() =>
        Volatile.Write(ref _allocated, GC.GetAllocatedBytesForCurrentThread());

    // The same failure every time it is asked for: the thread that hit it has stopped, so nothing it was
    // given afterwards was written either.
    private void ThrowAnyFailure()
    {
        if (_failure is { } failed)
        {
            throw new IOException(failed.Message, failed);
        }
    }
}
