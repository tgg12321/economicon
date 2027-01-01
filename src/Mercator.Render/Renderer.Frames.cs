// SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics;
using System.Runtime.InteropServices;
using SDL;
using static SDL.SDL3;

namespace Mercator.Render;

public sealed unsafe partial class Renderer
{
    [StructLayout(LayoutKind.Sequential)]
    private struct Slot
    {
        internal SDL_GPUFence* Fence;
        internal long Unsignalled;
        internal long Finished;
        internal TimeSpan Elapsed;
    }

    // The owner publishes the fence, the watcher publishes its timestamp, then the owner alone
    // releases the handle and returns its upload blocks. Neither thread polls under the gate.
    private readonly Slot[] _slots;

    // The fences of frames that have finished and been retired, kept until this renderer's next submission.
    // SDL's Direct3D 12 backend recognises a submitted command buffer as finished by reading its fence when
    // the next buffer is submitted; a fence released before then is back in SDL's pool, and the next
    // submission resets it to unsignalled, so that frame is never recognised and its command buffer and every
    // resource it drew with are held for the life of the device (progress.md, T11). At most one frame per
    // slot can be retired between two submissions, so the array is never outgrown and never reallocated.
    private readonly nint[] _finished;
    private int _finishedCount;
    private readonly object _gate = new();
    private readonly Thread _watcher;
    private bool _stopping;
    private long _submitted;
    private long _observed;
    private long _retired;
    private long _previousFinish;
    private TimeSpan _latestTime;
    private FenceObservation _observation;
    private long _watcherBytes;

    /// <summary>
    /// Where each frame's time goes, off unless a diagnostic sets a trace on the renderer before its first
    /// frame (<see cref="FenceTrace"/>). A traced frame also polls its own fence on the frame thread.
    /// </summary>
    public FenceTrace? Fences { get; set; }

    internal object WatcherGate => _gate;

    internal long WatcherBytes => Volatile.Read(ref _watcherBytes);

    /// <summary>How many finished frames' fences are waiting for the next submission before being released.</summary>
    internal int HeldFinishedFences => _finishedCount;

    private int Index(long count) => (int)(count % _slots.Length);

    private void Watch()
    {
        while (true)
        {
            lock (_gate)
            {
                while (_observed == _submitted && !_stopping)
                {
                    Monitor.Wait(_gate);
                }

                if (_stopping)
                {
                    return;
                }
            }

            ref var slot = ref _slots[Index(_observed)];

            // The last moment this thread knew the fence was not signalled yet. Taken before each query, so a
            // query that comes back signalled cannot place the signal earlier than it happened, and a watcher
            // the OS took off its core leaves the gap it was away in the frame's delay.
            var unsignalled = Stopwatch.GetTimestamp();
            while (!SDL_QueryGPUFence(_app.Device, slot.Fence))
            {
                Thread.SpinWait(32);
                unsignalled = Stopwatch.GetTimestamp();
            }

            slot.Unsignalled = unsignalled;
            slot.Finished = Stopwatch.GetTimestamp();
            Volatile.Write(ref _watcherBytes, GC.GetAllocatedBytesForCurrentThread());
            lock (_gate)
            {
                _observed++;
                Monitor.PulseAll(_gate);
            }
        }
    }

    // Retires every frame through `required`, and answers how long it had to block for them: the span it spent
    // waiting on the watcher's signal, and nothing at all when the frames were already observed. A caller
    // that judges its own CPU frame takes this span out of it, so only the span it really blocked may be
    // counted (FrameReport.WaitedForAFrameInFlight).
    private TimeSpan RetireThrough(long required)
    {
        if (Fences is { } fences)
        {
            PollThrough(fences, required);
        }

        long finished;
        var waited = TimeSpan.Zero;
        var start = StartTiming();
        lock (_gate)
        {
            Timed(MeshPhase.Gate, start);
            if (_observed < required)
            {
                var blocked = Stopwatch.GetTimestamp();
                while (_observed < required)
                {
                    Monitor.Wait(_gate);
                }

                waited = Stopwatch.GetElapsedTime(blocked);
            }

            finished = _observed;
        }

        Retire(finished);
        return waited;
    }

    // When each fence was signalled as the frame thread itself first saw it, which the trace compares with the
    // watcher's own observation. Only the frame thread releases a fence, so every fence above _retired is live.
    private void PollThrough(FenceTrace fences, long required)
    {
        var last = Math.Min(required, _submitted);
        for (var frame = _retired + 1; frame <= last; frame++)
        {
            ref var slot = ref _slots[Index(frame - 1)];
            while (!SDL_QueryGPUFence(_app.Device, slot.Fence))
            {
                Thread.SpinWait(32);
            }

            fences.Polled(frame, Stopwatch.GetTimestamp());
        }
    }

    // Hands SDL back every fence this renderer was holding for its next submission. The frame thread owns
    // them, so nothing else releases one.
    private void ReleaseFinishedFences()
    {
        for (var held = 0; held < _finishedCount; held++)
        {
            SDL_ReleaseGPUFence(_app.Device, (SDL_GPUFence*)_finished[held]);
            _finished[held] = 0;
        }

        _finishedCount = 0;
    }

    private void Retire(long finished)
    {
        while (_retired < finished)
        {
            var index = Index(_retired);
            ref var slot = ref _slots[index];
            _latestTime = Stopwatch.GetElapsedTime(_previousFinish, slot.Finished);
            slot.Elapsed = _latestTime;
            _previousFinish = slot.Finished;
            var delay = Stopwatch.GetElapsedTime(slot.Unsignalled, slot.Finished);
            _observation = new FenceObservation(
                _retired + 1,
                delay,
                _observation.Total + delay,
                delay > _observation.Longest ? delay : _observation.Longest);
            if (Fences is { } trace)
            {
                // A frame the watcher saw before the gate asked for it is retired with no poll of its own, so
                // retiring it is the first time this thread sees it finished.
                trace.Polled(_retired + 1, Stopwatch.GetTimestamp());
                trace.Finished(_retired + 1, slot.Finished);
            }

            _finished[_finishedCount++] = (nint)slot.Fence;
            _uploads.FrameFinished(index);
            Volatile.Write(ref _retired, _retired + 1);
        }
    }

    /// <summary>
    /// Reads one of the last FramesInFlight completed intervals, by the one-based frame number
    /// in <see cref="FrameReport.CompletedFrame"/>. Read newly completed frames after each submission
    /// and again after the final drain to collect every interval without waiting per frame.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The frame has not completed or has expired.</exception>
    public TimeSpan CompletedFrameTime(long frame)
    {
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(frame, Math.Max(0, _retired - _slots.Length));
        ArgumentOutOfRangeException.ThrowIfGreaterThan(frame, _retired);
        return _slots[Index(frame - 1)].Elapsed;
    }

    /// <summary>Waits for all submitted frames and updates the renderer's shared report with the last completion.</summary>
    public void WaitForSubmittedFrames()
    {
        RetireThrough(_submitted);
        _report.Completion(_retired, _latestTime, _observation);
    }

    /// <summary>
    /// Reads the stopwatch timestamp the fence watcher observed for one of the last FramesInFlight completed
    /// frames, by the one-based frame number in <see cref="FrameReport.CompletedFrame"/>. A latency that ends
    /// at a GPU completion belongs to the submission that carried it, which is not always the latest one.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The frame has not completed or has expired.</exception>
    public long CompletedTimestamp(long frame)
    {
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(frame, Math.Max(0, _retired - _slots.Length));
        ArgumentOutOfRangeException.ThrowIfGreaterThan(frame, _retired);
        return _slots[Index(frame - 1)].Finished;
    }

    internal delegate SDL_GPUFence* SubmitFrame(SDL_GPUCommandBuffer* commands);

    private FrameReport RecordAndSubmit(SubmitFrame submit)
    {
        var target = ThrowIfNoFrameIsRunning();
        var commands = _commands;
        var presentTo = _presentTo;
        _commands = null;
        _target = null;
        _presentTo = null;

        // On the stack, so the frame's own numbers cost no allocation on the way to the report.
        Span<PassReport> passes = stackalloc PassReport[SpriteQueue.PassCount];
        int uploadedBytes;
        TimeSpan waitedForTheWindow;
        try
        {
            uploadedBytes = Fill(commands, target, passes);
            waitedForTheWindow = presentTo?.Present(commands) ?? TimeSpan.Zero;
        }
        catch
        {
            SDL_CancelGPUCommandBuffer(commands);
            _sprites.Reset();
            _sprites.ForgetWhatACancelledFrameCarried();
            _uploads.FrameCancelled(Index(_submitted));
            throw;
        }

        _sprites.Reset();

        var (cpuTimeToSubmit, spentInsideTheSubmission) = Submit(commands, submit);
        _report.Fill(
            cpuTimeToSubmit,
            spentInsideTheSubmission,
            _waited,
            waitedForTheWindow,
            target.Width,
            target.Height,
            _spritesSkipped,
            uploadedBytes,
            _loads?.TexturesPending ?? 0,
            _loads?.TexturesLoaded ?? 0,
            _loads?.TexturesFailed ?? 0,
            HandOversRefused,
            _lights.Of(RenderPass.Scene),
            passes);
        return _report;
    }

    // Everything the frame tells the GPU to do, in the order it must be told: the textures' pixels and the
    // frame's sprite records first, then the passes that draw something, in the order RenderPass declares them
    // (design section 10). The shadow pass draws nothing until there are shadow casters.
    private int Fill(SDL_GPUCommandBuffer* commands, OffscreenTarget target, Span<PassReport> passes)
    {
        // Everything before this was queued by the caller's own draw calls and by the clear passes the frame
        // began with; the trace splits the rest by the SDL calls that record it.
        var queued = Stopwatch.GetTimestamp();
        var uploadedBytes = UploadMeshes(commands);
        var uploaded = Stopwatch.GetTimestamp();
        MeshTiming?.Invoke(MeshPhase.Record, queued, uploaded);
        _sprites.Upload(commands);
        var drawn = Stopwatch.GetTimestamp();
        var beginning = 0L;
        var drawing = 0L;

        // The reading that ends one pass is the reading that starts the next, so timing every pass in full -
        // begun, drawn and ended - costs the frame one clock reading more than the trace's two already did
        // (progress.md, T7, the decision record). A pass that draws nothing takes no reading: it reports no time,
        // and the look at whether it draws falls to the next pass that does.
        var before = drawn;
        for (var pass = 0; pass < SpriteQueue.PassCount; pass++)
        {
            var which = (RenderPass)pass;

            // A pass that draws nothing leaves the picture as it was, and beginning one still costs the GPU a
            // change of the target's state both ways, and the scene's a clear of its depth.
            if (!_sprites.Draws(which))
            {
                passes[pass] = new PassReport(which, DrawCalls: 0, Batches: 0, SpritesDrawn: 0);
                continue;
            }

            var recording = which == RenderPass.Scene ? target.BeginScene(commands) : target.BeginLoadedPass(commands);
            var begun = Stopwatch.GetTimestamp();
            passes[pass] = _sprites.Draw(
                recording, commands, which, _cameras.FlatToClip(which), _lights.ConstantsOf(which));
            var drew = Stopwatch.GetTimestamp();
            SDL_EndGPURenderPass(recording);
            var ended = Stopwatch.GetTimestamp();
            passes[pass] = passes[pass] with
            {
                CpuTimeToRecord = Stopwatch.GetElapsedTime(before, ended),
            };
            beginning += begun - before;
            drawing += drew - begun;
            before = ended;
        }

        Fences?.Recording(_submitted + 1, queued, uploaded, drawn, beginning, drawing, _sprites.TakeDrawTicks());
        ReportMeshes(passes);
        return uploadedBytes;
    }

    internal FrameReport EndFrame(SubmitFrame submit)
    {
        try
        {
            return RecordAndSubmit(submit);
        }
        finally
        {
            ReleaseRetiredMeshes();
        }
    }

    // The whole span from the start of the frame to the submission's end, and the submission's own span
    // inside it: SDL shows a window's picture in that one call, so the display's pacing blocks there
    // whenever the wait for a slot in BeginFrame found one free (FrameReport.SpentInsideTheSubmission).
    private (TimeSpan ToSubmit, TimeSpan InsideTheSubmission) Submit(
        SDL_GPUCommandBuffer* commands, SubmitFrame submit)
    {
        var index = Index(_submitted);
        var recorded = Stopwatch.GetTimestamp();
        var fence = submit(commands);
        if (fence is null)
        {
            // SDL consumes the command buffer even on failure. Only the staged rows can be retried.
            var failure = GpuCommands.Failure("submit a frame");
            _sprites.ForgetWhatACancelledFrameCarried();
            _uploads.FrameCancelled(index);
            throw failure;
        }

        var submitted = Stopwatch.GetTimestamp();
        MeshTiming?.Invoke(MeshPhase.Submit, recorded, submitted);

        // This submission is where SDL read the fence of every frame still submitted, so the finished ones it
        // has now recognised can go back to its pool.
        ReleaseFinishedFences();
        Fences?.Submitted(_submitted + 1, _started, _acquired, recorded, submitted);
        _slots[index].Fence = fence;
        if (_submitted == 0)
        {
            _previousFinish = _started;
        }

        // Only the owner releases fences. Query immediately after submitting, including the new fence.
        var unfinished = 0;
        for (var frame = _retired; frame <= _submitted; frame++)
        {
            if (!SDL_QueryGPUFence(_app.Device, _slots[Index(frame)].Fence))
            {
                unfinished++;
            }
        }

        // Let the watcher start immediately, before the frame thread returns any older upload blocks.
        Retire(PublishSubmission());
        _report.Submission(_submitted, unfinished);
        _report.Completion(_retired, _latestTime, _observation);
        return (Stopwatch.GetElapsedTime(_started, submitted), Stopwatch.GetElapsedTime(recorded, submitted));
    }

    private long PublishSubmission()
    {
        var start = StartTiming();
        lock (_gate)
        {
            Timed(MeshPhase.Gate, start);
            _submitted++;
            Monitor.PulseAll(_gate);
            return _observed;
        }
    }
}
