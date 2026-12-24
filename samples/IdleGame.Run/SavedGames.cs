// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Persistence;
using Economicon.Session;
using Economicon.Sim;

namespace IdleGame.Run;

/// <summary>
/// Saves the game while it plays, without a frame or a tick ever waiting for a disk. Three threads have a
/// part: the one that draws asks for a save, the one that owns the world copies it at a tick boundary, and
/// a thread of this class's own compresses the copy and writes it to a slot.
/// </summary>
/// <remarks>
/// <para>
/// The copy is what makes that division possible. Taking it costs the world's thread the copying of its
/// stores and nothing else (<see cref="WorldSnapshot.TakeAgain"/>), and the save's real work - the head, the
/// compressing and the writing - all happens on the saving thread, which is what the save format promises
/// (docs/formats/save-file.md, *A tick costs it nothing*).
/// </para>
/// <para>
/// One copy is kept and reused, so one save is written at a time. A save asked for while one is being
/// written is not lost and does not make the world's thread wait: the ask stays where it is and is taken at
/// the first tick boundary after the writing thread is free again. The timer never takes the place of a save
/// a player asked for.
/// </para>
/// <para>
/// The wall clock is read here, on the thread that draws, and never inside the simulation: how long a game
/// has been playing is not part of what the world runs, so two machines running the same game run the same
/// ticks (work/m7-idle-game/goal.md, *Decisions already made*).
/// </para>
/// </remarks>
internal sealed class SavedGames : IDisposable
{
    /// <summary>
    /// How often the game saves itself when nothing else is asked for: every minute, which is short enough
    /// that a crash costs a player little and long enough that the writing thread is idle almost always
    /// (work/m7-idle-game/progress.md, T4).
    /// </summary>
    public static readonly TimeSpan EveryMinute = TimeSpan.FromMinutes(1);

    /// <summary>The interval that switches the game's own timer off, leaving only the saves asked for.</summary>
    public static readonly TimeSpan NoTimer = TimeSpan.Zero;

    /// <summary>What the asked-for slot holds while no save has been asked for.</summary>
    private const int NothingAsked = -1;

    private readonly SaveSlots _slots;
    private readonly PlaySession _session;
    private readonly TimeProvider _clock;
    private readonly WorldSnapshot _snapshot;
    private readonly IReadOnlyList<SavedModule> _modules;
    private readonly IReadOnlyList<SavedStoreVersion> _stores;
    private readonly ContentFingerprint? _content;
    private readonly Thread _thread;

    // One permit a copy handed over, and one more for a stop, so the saving thread waits on a real condition
    // and nothing here sleeps or spins (SnapshotWriter, whose handover this follows).
    private readonly SemaphoreSlim _waiting = new(0);

    // How long between the game's own saves, in the units this clock counts in, or zero for no timer.
    private readonly long _interval;

    // Read and written by the thread that draws alone.
    private long _lastAskedAt;

    // The slot a save was asked for, written by the thread that draws and taken by the world's thread.
    private int _asked = NothingAsked;

    // The handover of the one copy. _taken is the world's thread's to write and _handedBack the saving
    // thread's; neither ever writes the other's, which is what keeps a save free of a lock on the tick's side.
    private long _taken;
    private long _handedBack;
    private long _saved;

    // Which slot the copy now in the saving thread's hands goes to. Written by the world's thread before
    // the count that hands the copy over, and read by the saving thread after it.
    private int _slot;

    // The session's state beside the copy, taken on the world's thread at the same tick boundary.
    private SaveSession? _savedSession;

    private volatile bool _stopped;

    /// <summary>
    /// Saves <paramref name="world"/> and the session playing it into <paramref name="slots"/>, recording
    /// <paramref name="content"/> as what built it, saving itself every <paramref name="autosave"/> as
    /// <paramref name="clock"/> counts it, and starts the thread the saves are written on. Built on the
    /// thread that owns the world, between two ticks: the first copy of the world is taken here, so every
    /// save asked for later costs that thread only another copy.
    /// </summary>
    /// <exception cref="ArgumentNullException">An argument is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="autosave"/> is negative.</exception>
    /// <exception cref="InvalidOperationException">The world is not at a tick boundary.</exception>
    public SavedGames(
        World world,
        PlaySession session,
        SaveSlots slots,
        ContentFingerprint? content,
        TimeProvider clock,
        TimeSpan autosave)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(slots);
        ArgumentNullException.ThrowIfNull(clock);
        ArgumentOutOfRangeException.ThrowIfLessThan(autosave, TimeSpan.Zero);
        _slots = slots;
        _session = session;
        _clock = clock;
        _snapshot = WorldSnapshot.Of(world);
        _modules = SavedModule.AllOf(world);
        _stores = SavedStoreVersion.AllOf(world);
        _content = content;
        _interval = (long)(autosave.TotalSeconds * clock.TimestampFrequency);
        _lastAskedAt = clock.GetTimestamp();
        _thread = new Thread(WriteSavesUntilStopped)
        {
            // A run that forgets to dispose this must still be able to exit, as the engine's own saving
            // thread is (src/Economicon.Cli/SnapshotWriteThread.cs).
            IsBackground = true,
            Name = "Idle game saves",
        };
        _thread.Start();
    }

    /// <summary>How many saves have been written in full.</summary>
    public long Written => Volatile.Read(ref _saved);

    /// <summary>
    /// What a save threw, or null. A save fails on the thread that writes it, where nothing above would see
    /// it, so without this a game that could not write its saves would report that it had. The game plays
    /// on; no further save is written.
    /// </summary>
    public Exception? Failure { get; private set; }

    /// <summary>
    /// Asks for a save of <paramref name="slot"/>, taken at the next tick boundary. Called on the thread
    /// that draws, from a click or a line; it allocates nothing and waits for nothing. Asking again before
    /// the world's thread has taken the first leaves the later slot the one saved.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">There is no such slot.</exception>
    public void AskForASave(int slot)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(slot);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(slot, SaveSlots.SlotCount);
        Volatile.Write(ref _asked, slot);
    }

    /// <summary>
    /// Asks for a save in the timer's slot where the game's own interval has passed, and answers whether it
    /// did. Called on the thread that draws, once a frame: it reads the clock, allocates nothing and waits
    /// for nothing. A save already asked for is left to be taken first, and the interval comes round again.
    /// </summary>
    public bool AskIfItIsTime()
    {
        if (_interval == 0 || Volatile.Read(ref _asked) != NothingAsked)
        {
            return false;
        }

        var now = _clock.GetTimestamp();
        if (now - _lastAskedAt < _interval)
        {
            return false;
        }

        _lastAskedAt = now;
        Volatile.Write(ref _asked, SaveSlots.TimerSlot);
        return true;
    }

    /// <summary>
    /// Copies the world and the session into the one kept copy and hands it to the saving thread, where a
    /// save was asked for and the last one is written. Called on the thread that owns the world, at a tick
    /// boundary, which is where a snapshot may be taken at all.
    /// </summary>
    /// <remarks>
    /// Nothing here opens a file or waits for one. Where the saving thread still holds the copy the ask is
    /// left as it is and taken at a later boundary, so a save asked for is a save written, and the tick that
    /// follows runs at once either way.
    /// </remarks>
    /// <exception cref="WorldFaultedException">A tick of the world failed.</exception>
    /// <exception cref="InvalidOperationException">The world is not at a tick boundary.</exception>
    public void TakeWhatWasAskedFor()
    {
        var slot = Volatile.Read(ref _asked);
        if (slot == NothingAsked || _stopped || Volatile.Read(ref _handedBack) != _taken)
        {
            return;
        }

        // The world first: a session saved beside a world it does not belong to is a save that loads into a
        // session a tick ahead of its own world.
        _snapshot.TakeAgain();
        _savedSession = _session.StateToSave();
        _slot = slot;
        Volatile.Write(ref _asked, NothingAsked);

        // The count last: it is what tells the saving thread the copy and its slot are ready to write.
        Volatile.Write(ref _taken, _taken + 1);
        _waiting.Release();
    }

    /// <summary>
    /// Writes the saves already asked for and ends the saving thread. Called once the world has stopped
    /// ticking; calling it twice does nothing the first call did not.
    /// </summary>
    public void WaitForTheSavesAskedFor()
    {
        _stopped = true;
        _waiting.Release();
        _thread.Join();
    }

    /// <summary>Writes the saves already asked for, ends the saving thread and lets its wait go.</summary>
    public void Dispose()
    {
        this.WaitForTheSavesAskedFor();
        _waiting.Dispose();
    }

    // The root of a thread, which is where a game catches what its own work threw: nothing above would see
    // it, and a save that failed is a fact the game has to report.
    private void WriteSavesUntilStopped()
    {
        try
        {
            while (WriteOneSave())
            {
            }
        }
        catch (Exception failure)
        {
            this.Failure = failure;
        }
    }

    // Waits for a copy to write and writes it, and answers whether there was one. False means the saving was
    // stopped and nothing is left: every copy handed over before the stop is written first.
    private bool WriteOneSave()
    {
        _waiting.Wait();
        if (Volatile.Read(ref _taken) == _handedBack)
        {
            return false;
        }

        try
        {
            _slots.Write(_slot, WriteTheCopy);
            _saved++;
        }
        finally
        {
            // Whatever the write did, the copy goes back to the world's thread, so a save that failed does
            // not leave the game unable to save again.
            _savedSession = null;
            Volatile.Write(ref _handedBack, _handedBack + 1);
        }

        return true;
    }

    private void WriteTheCopy(Stream into) =>
        SaveWriter.Write(into, new SaveContents
        {
            Snapshot = _snapshot,
            Modules = _modules,
            Stores = _stores,
            Content = _content,
            Session = _savedSession,
        });
}
