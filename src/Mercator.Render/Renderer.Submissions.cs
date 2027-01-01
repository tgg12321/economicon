// SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics;
using SDL;

namespace Mercator.Render;

public sealed unsafe partial class Renderer
{
    // A submission that fails may still have reached the card, with no fence to tell when it is done. The next
    // submission's fence tells it, because the card runs them in order.
    private long _mayStillRead;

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
            _mayStillRead = _submitted + 1;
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
            if (!QueryFence(_app.Device, _slots[Index(frame)].Fence))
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
