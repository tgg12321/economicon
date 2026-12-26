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
/// life (work/m5-replay-scrubber/progress.md, the T1 decision record). The engine's job pool is not used for it:
/// its workers are sized for the chunks of one tick and a world's own <c>Advance</c> runs on them, so a jump
/// held one for its whole length would take a worker from every tick played during it. A caller asks for a
/// tick (<see cref="JumpTo"/>) or another recording (<see cref="Open"/>) and returns at once; the thread
/// notices the newer order, abandons the jump it was running and carries the new one.
/// </para>
/// <para>
/// What a caller reads while a jump runs - <see cref="Tick"/>, <see cref="GoingTo"/>,
/// <see cref="Jumping"/>, <see cref="CheckpointTheTrailEndsAt"/>, <see cref="HashThere"/>,
/// <see cref="Stop"/> and <see cref="Failure"/> - is published as the thread plays and read without a lock,
/// as a save's progress is (<see cref="SnapshotWriter.Progress"/>), so a frame drawing a jump's progress
/// never waits for a tick of it.
/// </para>
/// <para>
/// The world itself is reached only between two of the playback's ticks, under one gate: the scrub's own
/// thread takes it for each tick it plays, and a game host whose simulation this playback is takes it to play
/// a tick (<see cref="TryPlayTheNextTick"/>), to hash the state (<see cref="StateHashNow"/>) and to answer a
/// state query (<see cref="WriteTheState"/>). A host's simulation thread is the only other thread that
/// touches the world, and never while this one is ticking it. Any thread but the scrub's own counts itself
/// in at that gate, and the scrub's thread hands the gate over to it between two ticks rather than taking it
/// again at once, so an order or a state hash given during a jump waits one tick of it and not hundreds.
/// </para>
/// <para>
/// A playback that cannot reach the tick asked for answers with a <see cref="ReplayScrubStop"/> rather than
/// throwing: a tick past the end of the recording, a checkpoint hash it did not reach, a recording made on
/// something this build is not, or a recorded content reload. A caller that asked for a jump between two
/// frames is not there to catch anything
/// (work/m5-replay-scrubber/goal.md, <i>Done when</i>). Anything else the thread throws is a
/// <see cref="Failure"/>, which <see cref="WaitUntilItStands"/> rethrows.
/// </para>
/// <para>
/// A jump backward re-simulates from the recording's first tick, as M2 chose
/// (work/m5-replay-scrubber/goal.md, <i>Decisions already made</i>); keeping snapshots inside a replay to
/// shorten it is a follow-up of its own.
/// </para>
/// </remarks>
public sealed partial class ReplayScrub : IDisposable
{
    /// <summary>Where a playback stands before a tick of the recording has been played.</summary>
    public const long BeforeTheFirstTick = -1;

    private readonly Func<Replay, ReplayedRun> _playback;
    private readonly Thread _thread;

    // What a caller has asked for and what the thread has carried, which together say whether a jump is still
    // running, and the gate the world is touched under. Monitor, not Lock, because the thread sleeps on this
    // gate between orders, as the job pool's workers sleep on theirs (JobScheduler).
    private readonly object _gate = new();
    private Replay? _recordingToOpen;
    private long _tickAsked = BeforeTheFirstTick;
    private volatile bool _stopped;

    // How many threads other than the scrub's own are waiting at the gate, counted so that the scrub's
    // thread can see between two ticks of a jump that one of them is (TheGateIsHandedOver). Counted with
    // Interlocked and not under the gate, because the whole point of it is to be read by a thread that holds
    // the gate while the thread counting itself in is blocked on it.
    private int _callersAtTheGate;

    // Published by the thread as it plays and read by any thread without waiting. The two counters are only
    // ever written under the gate and only ever grow, so reading them apart cannot see a jump that was never
    // ordered. A stop, a failure and a refusal are references, each written and read in one piece.
    private long _ordered;
    private long _carried;
    private long _tick = BeforeTheFirstTick;
    private long _lastTick = BeforeTheFirstTick;
    private long _goingTo = BeforeTheFirstTick;
    private long _trailEndsAt = BeforeTheFirstTick;
    private ulong _hashThere;
    private int _commandsRefused;
    private string? _commandRefusal;
    private ReplayScrubStop? _stop;
    private Exception? _failure;
    private string? _whyItFailed;

    // The recording being played, which is the thread's own and touched by nothing else.
    private Replay? _recording;

    // The playback: the scrub's own thread builds it and ticks it, and the simulation thread of a host whose
    // simulation it is plays a tick of it and reads the world it holds. Both under the gate above.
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
    /// The last tick the recording open holds, which is the furthest a jump may ask for, or
    /// <see cref="BeforeTheFirstTick"/> while no recording is open. A caller shows how far a recording goes
    /// and refuses a tick past it with this; the recording itself says nothing a reader can derive it from
    /// without knowing how the playback counts its ticks.
    /// </summary>
    public long LastTick => Volatile.Read(ref _lastTick);

    /// <summary>
    /// The tick the jump in progress is heading for, readable the moment <see cref="JumpTo"/> returns, or
    /// <see cref="BeforeTheFirstTick"/> when the last order was an <see cref="Open"/>.
    /// </summary>
    public long GoingTo => Volatile.Read(ref _goingTo);

    /// <summary>Whether an order this scrub was given has still to be carried.</summary>
    public bool Jumping => Volatile.Read(ref _ordered) != Volatile.Read(ref _carried);

    /// <summary>
    /// How many orders this scrub has carried, which only ever grows: a caller that reads it twice and finds
    /// it larger knows the world has been replayed somewhere else since, whoever asked for it. A screen open
    /// over the playback follows it with that, where the tick alone would not say it - a jump to the tick the
    /// playback already stands at moves nothing, and a playback left running moves the tick every tick.
    /// </summary>
    /// <remarks>
    /// An order abandoned for a newer one is counted with the newer one: the thread carries the newest and
    /// publishes the number it was given, so two orders one frame apart may move this by two.
    /// </remarks>
    public long OrdersCarried => Volatile.Read(ref _carried);

    /// <summary>
    /// The recording's last checkpoint tick the playback has compared its own hash at, which is where its
    /// hash trail ends: a jump landing between two checkpoints ends its trail at the one before it.
    /// <see cref="BeforeTheFirstTick"/> before it has compared one.
    /// </summary>
    public long CheckpointTheTrailEndsAt => Volatile.Read(ref _trailEndsAt);

    /// <summary>The hash the playback made at <see cref="CheckpointTheTrailEndsAt"/>; 0 before there is one.</summary>
    public ulong HashThere => Volatile.Read(ref _hashThere);

    /// <summary>
    /// Why the playback stopped short of the tick it was asked for, or null when nothing stopped it. It
    /// stands until another recording is opened or another jump is asked for, and a jump behind the stop
    /// plays the recording again from its first tick, so a person who has read it can go on scrubbing.
    /// </summary>
    public ReplayScrubStop? Stop => Volatile.Read(ref _stop);

    /// <summary>
    /// What the scrub's own thread threw, or null. A jump fails on that thread and not on the one that asked
    /// for it, so without this a caller would never hear of a recording it could not play. It stands until the
    /// next order is taken up, which clears it unless that one fails too: a failure that outlived the jump
    /// it came from would be rethrown over a playback standing correctly somewhere else for ever.
    /// </summary>
    public Exception? Failure => Volatile.Read(ref _failure);

    /// <summary>
    /// The sentence of <see cref="Failure"/>, or null. Made where the jump failed and not where it is read,
    /// so a panel showing it on every frame of a run builds no string on any of them, as the sentence of a
    /// <see cref="Stop"/> is made once with the stop (.claude/rules/performance.md).
    /// </summary>
    public string? WhyItFailed => Volatile.Read(ref _whyItFailed);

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
    /// without waiting for the re-simulation. A tick past <see cref="LastTick"/> is not refused here, because
    /// the recording may still be being opened and its last tick unknown: the playback plays as far as the
    /// recording goes and answers with a <see cref="Stop"/>.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="tick"/> is negative.</exception>
    /// <exception cref="InvalidOperationException">No recording is open.</exception>
    public void JumpTo(long tick)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(tick);
        AtTheGate();
        lock (_gate)
        {
            ThroughTheGate();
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
        AtTheGate();
        lock (_gate)
        {
            ThroughTheGate();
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
        AtTheGate();
        lock (_gate)
        {
            ThroughTheGate();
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
        AtTheGate();
        lock (_gate)
        {
            ThroughTheGate();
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

    // Announced by a thread that is not the scrub's own before it takes the gate, and withdrawn as the first
    // thing it does inside: between the two it is blocked on the gate, which is where the scrub's thread has
    // to see it (TheGateIsHandedOver).
    private void AtTheGate() => _ = Interlocked.Increment(ref _callersAtTheGate);

    private void ThroughTheGate() => _ = Interlocked.Decrement(ref _callersAtTheGate);
}
