// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Persistence;

/// <summary>
/// A recording open for scrubbing: the playback of a <see cref="Replay"/> that a caller moves to any tick of
/// it, forward or backward, without waiting for the re-simulation that gets there
/// (work/m5-replay-scrubber/goal.md, <i>Done when</i>).
/// </summary>
/// <remarks>
/// <para>
/// The re-simulation runs on one background thread of this scrub's own, started here and kept for its whole
/// life, and that thread is the only one that touches the world
/// (work/m5-replay-scrubber/progress.md, the T1 decision record). The engine's job pool is not used for it:
/// its workers are sized for the chunks of one tick and a world's own <c>Advance</c> runs on them, so a jump
/// held one for its whole length would take a worker from every tick played during it. A caller asks for a
/// tick (<see cref="JumpTo"/>) or another recording (<see cref="Open"/>) and returns at once; the thread
/// notices the newer order, abandons the jump it was running and carries the new one.
/// </para>
/// <para>
/// What a caller reads while a jump runs - <see cref="Tick"/>, <see cref="GoingTo"/>,
/// <see cref="Jumping"/>, <see cref="CheckpointTheTrailEndsAt"/> and <see cref="HashThere"/> - is published
/// as the thread plays and read without a lock, as a save's progress is
/// (<see cref="SnapshotWriter.Progress"/>). The world itself is not: it is being ticked.
/// </para>
/// <para>
/// A jump backward re-simulates from the recording's first tick, as M2 chose
/// (work/m5-replay-scrubber/goal.md, <i>Decisions already made</i>); keeping snapshots inside a replay to
/// shorten it is a follow-up of its own.
/// </para>
/// </remarks>
public sealed class ReplayScrub : IDisposable
{
    /// <summary>Where a playback stands before a tick of the recording has been played.</summary>
    public const long BeforeTheFirstTick = -1;

    private readonly Func<Replay, ReplayedRun> _playback;
    private readonly Thread _thread;

    // What a caller has asked for and what the thread has carried, which together say whether a jump is still
    // running. Monitor, not Lock, because the thread sleeps on this gate between orders, as the job pool's
    // workers sleep on theirs (JobScheduler).
    private readonly object _gate = new();
    private Replay? _recordingToOpen;
    private long _tickAsked = BeforeTheFirstTick;
    private long _ordered;
    private long _carried;
    private volatile bool _stopped;

    // Behind the gate rather than published like the ticks: a nullable difference is three words and an
    // exception a reference, neither of which is read or written in one piece, and both are read at most
    // once a frame.
    private ReplayDifference? _difference;
    private Exception? _failure;

    // Published by the thread as it plays and read by any thread without waiting.
    private long _tick = BeforeTheFirstTick;
    private long _goingTo = BeforeTheFirstTick;
    private long _trailEndsAt = BeforeTheFirstTick;
    private ulong _hashThere;

    // The thread's own, touched by nothing else.
    private Replay? _recording;
    private ReplayedRun? _run;

    /// <summary>
    /// A scrub with no recording open yet, its thread waiting for one. <paramref name="playback"/> builds a
    /// playback of a recording - the modules it is played by and the host services behind it - and is asked
    /// for another every time the world has to be built again, which a jump backward does.
    /// </summary>
    /// <remarks>
    /// The seam is a delegate and not the modules and the host themselves because a world registers its
    /// metric series into the sampler it is given and a sampler takes the series of one world only, so two
    /// playbacks of one recording need two hosts, as a bisect of two runs already gives them
    /// (<see cref="RunDivergence"/>). Who owns those services and disposes them stays with the caller, as it
    /// is for any other playback.
    /// </remarks>
    /// <exception cref="ArgumentNullException"><paramref name="playback"/> is null.</exception>
    public ReplayScrub(Func<Replay, ReplayedRun> playback)
    {
        ArgumentNullException.ThrowIfNull(playback);
        _playback = playback;
        _thread = new Thread(ScrubUntilStopped)
        {
            // A program that forgets to dispose this must still be able to exit, as the job pool's workers are.
            IsBackground = true,
            Name = "Economicon replay scrub",
        };
        _thread.Start();
    }

    /// <summary>
    /// The last tick of the recording the playback has played, whose state the world now holds, or
    /// <see cref="BeforeTheFirstTick"/> while it stands before the first. It moves on as a jump plays, so a
    /// caller reading it repeatedly sees a jump's progress.
    /// </summary>
    public long Tick => Volatile.Read(ref _tick);

    /// <summary>
    /// The tick the jump in progress is heading for, readable the moment <see cref="JumpTo"/> returns, or
    /// <see cref="BeforeTheFirstTick"/> when the last order was an <see cref="Open"/>.
    /// </summary>
    public long GoingTo => Volatile.Read(ref _goingTo);

    /// <summary>Whether an order this scrub was given has still to be carried.</summary>
    public bool Jumping
    {
        get
        {
            lock (_gate)
            {
                return _carried != _ordered;
            }
        }
    }

    /// <summary>
    /// The recording's last checkpoint tick the playback has compared its own hash at, which is where its
    /// hash trail ends: a jump landing between two checkpoints ends its trail at the one before it.
    /// <see cref="BeforeTheFirstTick"/> before it has compared one.
    /// </summary>
    public long CheckpointTheTrailEndsAt => Volatile.Read(ref _trailEndsAt);

    /// <summary>The hash the playback made at <see cref="CheckpointTheTrailEndsAt"/>; 0 before there is one.</summary>
    public ulong HashThere => Volatile.Read(ref _hashThere);

    /// <summary>
    /// The first checkpoint of the recording whose hash the playback did not reach, or null while it
    /// matches. A playback that found one plays no further (<see cref="ReplayedRun.FirstDifference"/>).
    /// </summary>
    public ReplayDifference? Difference
    {
        get
        {
            lock (_gate)
            {
                return _difference;
            }
        }
    }

    /// <summary>
    /// What the scrub's own thread threw, or null. A jump fails on that thread and not on the one that asked
    /// for it, so without this a caller would never hear of a recording it could not play.
    /// </summary>
    public Exception? Failure
    {
        get
        {
            lock (_gate)
            {
                return _failure;
            }
        }
    }

    /// <summary>
    /// Opens <paramref name="replay"/>, leaving the playback before its first tick, and abandons any jump in
    /// progress. Returns without waiting for the world to be built.
    /// </summary>
    /// <exception cref="ArgumentNullException"><paramref name="replay"/> is null.</exception>
    public void Open(Replay replay)
    {
        ArgumentNullException.ThrowIfNull(replay);
        Order(replay, BeforeTheFirstTick);
    }

    /// <summary>
    /// Moves the playback to <paramref name="tick"/> of the recording open, forward from where it stands or
    /// backward by rebuilding the world from the recording, and abandons any jump in progress. Returns
    /// without waiting for the re-simulation.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="tick"/> is negative.</exception>
    /// <exception cref="InvalidOperationException">No recording is open.</exception>
    public void JumpTo(long tick)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(tick);
        lock (_gate)
        {
            if (_ordered == 0)
            {
                throw new InvalidOperationException("No recording is open to jump in: open one first.");
            }
        }

        Order(replay: null, tick);
    }

    /// <summary>
    /// Waits until the last order this scrub was given has been carried, for a caller that has to read the
    /// world or the hash trail rather than draw progress. A caller asking for another tick never needs it.
    /// </summary>
    /// <exception cref="Exception">Whatever the scrub's own thread threw (<see cref="Failure"/>).</exception>
    public void WaitUntilItStands()
    {
        lock (_gate)
        {
            while (_carried != _ordered && !_stopped)
            {
                _ = Monitor.Wait(_gate);
            }
        }

        if (Failure is { } failed)
        {
            throw failed;
        }
    }

    /// <summary>Ends the scrub's thread, abandoning whatever jump it was running.</summary>
    public void Dispose()
    {
        lock (_gate)
        {
            _stopped = true;
            Monitor.PulseAll(_gate);
        }

        _thread.Join();
    }

    // Takes the newest order, whatever it replaced, and tells anyone waiting where the jump is going. The
    // tick it is going to is published here, on the calling thread, so that it can be read the moment this
    // returns and not when the scrub's thread gets to it. A recording waiting to be opened is left standing
    // by a jump ordered over it: the jump is to be played in that recording, so losing it would leave the
    // scrub with no world to play at all.
    private void Order(Replay? replay, long tick)
    {
        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_stopped, this);
            if (replay is not null)
            {
                _recordingToOpen = replay;
            }

            _tickAsked = tick;
            _ordered++;
            Volatile.Write(ref _goingTo, tick);
            Monitor.PulseAll(_gate);
        }
    }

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

    private void TheDifferenceFound(ReplayDifference? difference)
    {
        lock (_gate)
        {
            _difference = difference;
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
        if (opening is not null)
        {
            _recording = opening;
            Rebuild();
            Opened(opening);
        }

        if (tick == BeforeTheFirstTick)
        {
            return;
        }

        if (tick < _run!.World.Tick)
        {
            Rebuild();
        }

        PlayUpTo(tick, order);
    }

    // The world as the recording leaves it before a tick of it has been played, which a jump backward starts
    // again from: a replay holds no snapshot of a tick in the middle, so there is nowhere nearer to start.
    private void Rebuild()
    {
        _run = _playback(_recording!);
        TheDifferenceFound(difference: null);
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
        // The order counter and the stop flag are read without the gate: a tick of the playback must not
        // take a lock, and a newer order noticed one tick late is one tick of work wasted and nothing else.
        while (run.World.Tick <= tick
            && run.FirstDifference is null
            && Volatile.Read(ref _ordered) == order
            && !_stopped)
        {
            run.PlayTo(run.World.Tick);
            Volatile.Write(ref _tick, run.World.Tick - 1);
            PublishTheTrail(run);
        }

        TheDifferenceFound(run.FirstDifference);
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
