// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Persistence;

/// <summary>
/// What the scrub's own thread runs: it sleeps on the gate until there is an order nobody has carried, then
/// opens the recording, builds the world again where it has to, and plays the recording a tick at a time up
/// to the tick asked for. Nothing here runs on a caller's thread, and nothing outside this file touches the
/// world or the playback.
/// </summary>
public sealed partial class ReplayScrub
{
    // The recording has been opened, so the next order is to be played in it rather than opening it again.
    // Nothing is cleared when another recording was ordered meanwhile: that one is still waiting.
    private void Opened(Replay opened)
    {
        lock (_gate)
        {
            if (ReferenceEquals(_recordingToOpen, opened))
            {
                _recordingToOpen = null;
            }
        }
    }

    // The root of the scrub's thread, which is where its work's exceptions are caught: nothing above would
    // see one, and a recording that cannot be played is a fact the caller has to hear (Failure). A failure
    // leaves the order counted as carried, so a caller waiting for it is let go to read it.
    private void ScrubUntilStopped()
    {
        while (TheNextOrder(out var opening, out var tick, out var order))
        {
            try
            {
                Carry(opening, tick, order);
            }
            catch (Exception failed)
            {
                Failed(failed);
            }

            Carried(order);
        }
    }

    // Sleeps until there is an order nobody has carried, and takes it. False once the scrub is disposed.
    private bool TheNextOrder(out Replay? opening, out long tick, out long order)
    {
        lock (_gate)
        {
            while (_carried == _ordered && !_stopped)
            {
                _ = Monitor.Wait(_gate);
            }

            opening = _recordingToOpen;
            tick = _tickAsked;
            order = _ordered;
            return !_stopped;
        }
    }

    private void Failed(Exception failed)
    {
        lock (_gate)
        {
            _failure = failed;
        }
    }

    private void TheStop(ReplayScrubStop? stop)
    {
        lock (_gate)
        {
            _stop = stop;
        }
    }

    private void Carried(long order)
    {
        lock (_gate)
        {
            _carried = order;
            Monitor.PulseAll(_gate);
        }
    }

    // An order carried out on the scrub's own thread: the recording to open if there is one, then the world
    // rebuilt when the tick asked for lies behind where the playback stands, then the ticks up to it.
    private void Carry(Replay? opening, long tick, long order)
    {
        if (opening is not null && !OpenTheRecording(opening))
        {
            return;
        }

        // A first recording refused as it was opened leaves no world for a jump to play in, and the stop
        // already says why: a jump asked for before the caller has read it is answered by that same stop.
        if (tick == BeforeTheFirstTick || _run is null)
        {
            return;
        }

        if (tick < _run.World.Tick)
        {
            Rebuild();
        }

        PlayUpTo(tick, order);
    }

    // True once the recording is open and its world built. A recording this build cannot play at all is
    // refused here and answered to the caller (Stop) instead of faulting the jump: the playback keeps the
    // recording and the world it had, so a person looking at one recording does not lose it by opening
    // another that turns out to have been made elsewhere.
    private bool OpenTheRecording(Replay opening)
    {
        var had = _recording;
        _recording = opening;
        try
        {
            Rebuild();
            return true;
        }
        catch (ReplayRecordedElsewhereException refused)
        {
            _recording = had;
            TheStop(ReplayScrubStop.Of(refused));
            return false;
        }
        finally
        {
            // Whether it opened or was refused, it is not waiting to be opened any more: a refusal the
            // caller has been told of is not retried on the next jump.
            Opened(opening);
        }
    }

    // The world as the recording leaves it before a tick of it has been played, which a jump backward starts
    // again from: a replay holds no snapshot of a tick in the middle, so there is nowhere nearer to start.
    private void Rebuild()
    {
        _run = _playback(_recording!);
        TheStop(stop: null);
        Volatile.Write(ref _tick, _run.World.Tick - 1);
        Volatile.Write(ref _trailEndsAt, BeforeTheFirstTick);
        Volatile.Write(ref _hashThere, 0);
    }

    // One tick of the recording at a time, so that the tick reached is published and a newer order is
    // noticed between any two of them: the playback is resumable by design (ReplayedRun.PlayTo), and the
    // reading of one volatile field per tick is nothing beside a tick of the world.
    private void PlayUpTo(long tick, long order)
    {
        var run = _run!;
        try
        {
            // The order counter and the stop flag are read without the gate: a tick of the playback must not
            // take a lock, and a newer order noticed one tick late is one tick of work wasted and nothing
            // else.
            while (run.World.Tick <= tick
                && run.FirstDifference is null
                && Volatile.Read(ref _ordered) == order
                && !_stopped)
            {
                run.PlayTo(run.World.Tick);
                Volatile.Write(ref _tick, run.World.Tick - 1);
                PublishTheTrail(run);
            }
        }
        catch (ReplayStoppedAtAReloadException stopped)
        {
            // The playback stands at the reload, having not run that tick, and so does every jump past it
            // asked for afterwards: the playback throws this again rather than playing on.
            TheStop(ReplayScrubStop.Of(stopped));
            return;
        }

        TheStop(run.FirstDifference is { } difference ? ReplayScrubStop.Of(difference) : null);
    }

    // Where the playback's hash trail now ends: the tick of the last checkpoint it compared, and the hash it
    // made there. The recording's checkpoints are in the order it wrote them, so the one compared last is at
    // that index.
    private void PublishTheTrail(ReplayedRun run)
    {
        if (run.CheckpointsCompared == 0)
        {
            return;
        }

        var reached = _recording!.Checkpoints[run.CheckpointsCompared - 1];
        Volatile.Write(ref _trailEndsAt, reached.Tick);
        Volatile.Write(ref _hashThere, run.LastPlayedHash);
    }
}
