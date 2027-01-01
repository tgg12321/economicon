// SPDX-License-Identifier: AGPL-3.0-only

using Mercator.Core;
using Microsoft.Extensions.Logging;

namespace Mercator.Host;

/// <summary>
/// One recording from its first picture to its file. A thread of its own opens the encoder and closes the file,
/// pictures are written by the capture thread, and the frame thread only asks and reads.
/// </summary>
internal sealed class VideoRecorder : IDisposable
{
    private readonly RecordingPlan _plan;
    private readonly Action _makeTheBuffers;
    private readonly Func<RecordingPlan, VideoEncoder> _open;
    private readonly Action _waitForThePicturesOnTheirWay;
    private readonly JsonLinesLogger _logger;
    private readonly Thread _thread;

    private readonly object _gate = new();
    private readonly Lock _encoding = new();

    private VideoEncoder? _encoder;
    private bool _takesPictures;

    private RecordingState _state;
    private string _path;
    private string? _encoderName;
    private string? _message;
    private string? _failure;
    private bool _finish;
    private bool _cancel;
    private long _end;
    private long _nextNumber;
    private long _written;
    private long _dropped;
    private long _bytes;
    private bool _full;

    internal VideoRecorder(
        RecordingPlan plan, Action makeTheBuffers, Func<RecordingPlan, VideoEncoder> open,
        Action waitForThePicturesOnTheirWay, JsonLinesLogger logger)
    {
        _plan = plan;
        _path = plan.Path;
        _makeTheBuffers = makeTheBuffers;
        _open = open;
        _waitForThePicturesOnTheirWay = waitForThePicturesOnTheirWay;
        _logger = logger;
        _thread = new Thread(Run) { IsBackground = true, Name = "mercator:recorder" };
        _thread.Start();
    }

    internal RecordingStatus Status
    {
        get
        {
            lock (_gate)
            {
                return new RecordingStatus
                {
                    State = _state,
                    Path = _path,
                    Encoder = _encoderName,
                    Message = _message,
                    Width = _plan.Width,
                    Height = _plan.Height,
                    PicturesPerSecond = _plan.Rate,
                    FramesWritten = _written,
                    FramesDropped = _dropped,
                    FramesAskedFor = _plan.FramesAskedFor,
                    Bytes = _bytes,
                    Length = TimeSpan.FromTicks(_nextNumber * TimeSpan.TicksPerSecond / _plan.Rate),
                };
            }
        }
    }

    /// <summary>Whether a picture handed over now would be written.</summary>
    internal bool TakesPictures
    {
        get
        {
            lock (_gate)
            {
                return _state == RecordingState.Recording && !_full && _failure is null;
            }
        }
    }

    internal bool IsEnding
    {
        get
        {
            lock (_gate)
            {
                return _finish || _cancel || _failure is not null;
            }
        }
    }

    /// <summary>Whether the recording ended by itself, at its largest size or by a failure, and wants closing.</summary>
    internal bool EndedByItself
    {
        get
        {
            lock (_gate)
            {
                return _full || _failure is not null || _state == RecordingState.Failed;
            }
        }
    }

    internal void Dropped()
    {
        lock (_gate)
        {
            _dropped++;
        }
    }

    internal void Write(ReadOnlySpan<byte> rgba, long number)
    {
        lock (_encoding)
        {
            if (!_takesPictures || _encoder is not { } encoder)
            {
                return;
            }

            try
            {
                encoder.Write(rgba, number);
                CountThePicture(encoder, number);
            }
            catch (Exception cause)
            {
                _takesPictures = false;
                Fail(cause);
            }
        }
    }

    private void CountThePicture(VideoEncoder encoder, long number)
    {
        var (written, mayFollow) = encoder.Bytes;
        lock (_gate)
        {
            _written++;
            _nextNumber = number + 1;
            _bytes = written;
            if (_plan.LargestFileBytes > 0 && encoder is not NumberedPictures
                && written + mayFollow >= _plan.LargestFileBytes)
            {
                _full = true;
                _takesPictures = false;
                _message = $"It ends here because the file reached its largest size, {_plan.Settings.LargestFileMegabytes} MB.";
            }
        }
    }

    /// <summary>Lets the pictures on their way in and closes the file, which plays up to <paramref name="end"/>.</summary>
    internal void Finish(long end) => End(() => (_finish, _end) = (true, end));

    internal void Cancel() => End(() => _cancel = true);

    internal void Fail(string reason)
    {
        lock (_gate)
        {
            _failure ??= reason;
            Monitor.PulseAll(_gate);
        }
    }

    private void Fail(Exception cause)
    {
        _logger.Write(LogLevel.Error, "The recording {Path} failed: {Reason}", _plan.Path, cause.ToString());
        Fail(cause.Message);
    }

    private void End(Action how)
    {
        lock (_gate)
        {
            if (_finish || _cancel || _failure is not null)
            {
                return;
            }

            how();
            Monitor.PulseAll(_gate);
        }
    }

    internal void WaitUntilItTakesPictures()
    {
        lock (_gate)
        {
            while (_state == RecordingState.Starting)
            {
                Monitor.Wait(_gate);
            }
        }
    }

    internal void WaitUntilItIsOver() => _thread.Join();

    public void Dispose()
    {
        Cancel();
        _thread.Join();
    }

    private void Run()
    {
        try
        {
            _makeTheBuffers();
            OpenTheEncoder();
            WaitUntilItShouldEnd();
            _waitForThePicturesOnTheirWay();
            lock (_encoding)
            {
                _takesPictures = false;
            }

            CloseTheFile();
        }
        catch (Exception cause)
        {
            Fail(cause);
            GiveUpTheFile();
            EndAs(RecordingState.Failed, _path, _failure, _bytes);
        }
        finally
        {
            _encoder?.Dispose();
        }
    }

    private void OpenTheEncoder()
    {
        var encoder = _open(_plan);
        lock (_encoding)
        {
            _encoder = encoder;
            _takesPictures = true;
        }

        lock (_gate)
        {
            _path = encoder.KeptAt;
            _encoderName = encoder.Name;
            _message = encoder.Message;
            _state = RecordingState.Recording;
            Monitor.PulseAll(_gate);
        }

        _logger.Write(LogLevel.Information, "Recording {Path} by {Encoder}", encoder.KeptAt, encoder.Name);
    }

    private void WaitUntilItShouldEnd()
    {
        lock (_gate)
        {
            while (!_finish && !_cancel && _failure is null)
            {
                Monitor.Wait(_gate);
            }

            _state = RecordingState.Finishing;
        }
    }

    private void CloseTheFile()
    {
        if (_failure is not null)
        {
            GiveUpTheFile();
            EndAs(RecordingState.Failed, _path, _failure, _bytes);
            return;
        }

        if (_cancel || _written == 0)
        {
            GiveUpTheFile();
            EndAs(
                RecordingState.Cancelled, _path,
                _cancel ? null : "It was stopped before its first picture, so there is no video.", bytes: 0);
            return;
        }

        var encoder = _encoder!;
        encoder.Finish(_full ? _nextNumber : Math.Max(_end, _nextNumber));
        encoder.Dispose();
        encoder.Keep();
        lock (_gate)
        {
            _nextNumber = _full ? _nextNumber : Math.Max(_end, _nextNumber);
        }

        var bytes = encoder is NumberedPictures ? encoder.Bytes.Written : new FileInfo(encoder.KeptAt).Length;
        var tooLarge = _plan.LargestFileBytes > 0 && encoder is not NumberedPictures && bytes > _plan.LargestFileBytes;
        EndAs(
            RecordingState.Finished, encoder.KeptAt,
            tooLarge ? "The encoder went over the largest size asked for: a lower quality or a smaller video fits." : _message,
            bytes);
    }

    private void GiveUpTheFile()
    {
        try
        {
            _encoder?.Abandon();
        }
        catch (Exception cause) when (cause is IOException or UnauthorizedAccessException)
        {
            _logger.Write(
                LogLevel.Warning, "Could not remove the unfinished recording {Path}: {Reason}", _path, cause.Message);
        }
    }

    private void EndAs(RecordingState state, string path, string? message, long bytes)
    {
        lock (_gate)
        {
            _state = state;
            _path = path;
            _message = message;
            _bytes = bytes;
            Monitor.PulseAll(_gate);
        }

        _logger.Write(LogLevel.Information, "Recording ended. {Status}", Status.ToString());
    }
}
