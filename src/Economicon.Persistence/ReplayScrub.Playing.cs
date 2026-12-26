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
                // The order being carried drops what the order before it failed with: a failure left
                // standing is rethrown by WaitUntilItStands for ever, over a playback standing correctly
                // wherever a later jump took it (work/m5-replay-scrubber/progress.md, T9).
                TheFailure(failure: null);
                Carry(opening, tick, order);
            }
            catch (Exception failed)
            {
                TheFailure(failed);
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

    // The sentence is taken here, where the failure is, so that nothing reading it per frame builds one
    // (WhyItFailed): an argument exception makes its message afresh on every read.
    private void TheFailure(Exception? failure)
    {
        Volatile.Write(ref _whyItFailed, failure?.Message);
        Volatile.Write(ref _failure, failure);
    }

    private void TheStop(ReplayScrubStop? stop) => Volatile.Write(ref _stop, stop);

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
        var opened = false;
        _recording = opening;
        try
        {
            Rebuild();
            opened = true;
            return true;
        }
        catch (ReplayRecordedElsewhereException refused)
        {
            TheStop(ReplayScrubStop.Of(refused));
            return false;
        }
        finally
        {
            // The recording it had comes back whatever the build failed with and not only on a refusal: the
            // hash trail is published from the recording open, so one of a recording whose world was never
            // built would be read off the wrong checkpoints (work/m5-replay-scrubber/progress.md, T9).
            if (!opened)
            {
                _recording = had;
            }

            // Whether it opened or was refused, it is not waiting to be opened any more: a refusal the
            // caller has been told of is not retried on the next jump.
            Opened(opening);
        }
    }

    // The world as the recording leaves it before a tick of it has been played, which a jump backward starts
    // again from: a replay holds no snapshot of a tick in the middle, so there is nowhere nearer to start.
    // The playback is built outside the gate the world is touched under and only swapped in under it: the
    // world being built is one nothing else can reach yet, and building it is the longest piece of work this
    // thread does, which a caller asking for another tick must not wait behind.
    private void Rebuild()
    {
        var rebuilt = _playback(_recording!);
        lock (_gate)
        {
            _run = rebuilt;
            TheStop(stop: null);
            Volatile.Write(ref _tick, _run.World.Tick - 1);
            Volatile.Write(ref _lastTick, _run.Ticks - 1);
            Volatile.Write(ref _trailEndsAt, BeforeTheFirstTick);
            Volatile.Write(ref _hashThere, 0);
        }
    }

    // One tick of the recording at a time, so that the tick reached is published and a newer order is
    // noticed between any two of them: the playback is resumable by design (ReplayedRun.PlayTo), and the
    // reading of one volatile field per tick is nothing beside a tick of the world.
    private void PlayUpTo(long tick, long order)
    {
        var run = _run!;

        // A tick past the end of the recording is played as far as the recording goes and answered with a
        // stop, rather than left to the reader to fault the thread with: the caller asked for it between two
        // frames (ReplayScrubStop.PastTheEnd).
        var lastTick = run.Ticks - 1;
        var upTo = long.Min(tick, lastTick);

        // The order counter is read without the gate: a newer order noticed one tick late is one tick of work
        // wasted and nothing else.
        while (run.World.Tick <= upTo
            && run.FirstDifference is null
            && Volatile.Read(ref _ordered) == order
            && !_stopped)
        {
            TheGateIsHandedOver();
            if (!PlayedOneTick(run))
            {
                return;
            }
        }

        if (run.FirstDifference is { } difference)
        {
            TheStop(ReplayScrubStop.Of(difference));
            return;
        }

        TheStop(tick > lastTick ? ReplayScrubStop.PastTheEnd(tick, lastTick) : null);
    }

    // Whoever is waiting at the gate goes before the next tick of a jump. The gate is released and taken
    // again every tick, and a monitor lets the thread that has just released it take it again ahead of one
    // blocked on it, so without this the scrub's own thread wins it over and over: a jump of 1,200 core-load
    // ticks in Release kept a JumpTo from another thread waiting 30 ms, which on a frame thread is four
    // frames of a game, and left a host's state hash answered once in a thousand ticks instead of between
    // two of them (work/m5-replay-scrubber/progress.md, T11). With nobody waiting it is one volatile read.
    private void TheGateIsHandedOver()
    {
        var spin = default(SpinWait);
        while (Volatile.Read(ref _callersAtTheGate) > 0)
        {
            spin.SpinOnce();
        }
    }

    // One tick of the recording, under the gate the world is touched under so that a host reading the world
    // between ticks never reads one this is changing. The gate is taken per tick and not for a whole jump,
    // so a host's state hash or state query waits for one tick of the playback and never for the jump.
    // False once a recorded content reload has stopped the playback: it stands at the reload, having not run
    // that tick, and so does every jump past it asked for afterwards, because the playback throws this again
    // rather than playing on.
    private bool PlayedOneTick(ReplayedRun run)
    {
        lock (_gate)
        {
            try
            {
                run.PlayTo(run.World.Tick);
            }
            catch (ReplayStoppedAtAReloadException stopped)
            {
                TheStop(ReplayScrubStop.Of(stopped));
                return false;
            }

            Volatile.Write(ref _tick, run.World.Tick - 1);
            PublishTheTrail(run);
            return true;
        }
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
