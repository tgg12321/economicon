// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Sim;

/// <summary>
/// How a world runs one tick: the phases in their fixed order, the systems of each one timed, and the close
/// of the tick that records the hashes and the metrics (design section 4.4). The tick lives here, apart from
/// what the world is and what it holds, because it is the one thing in a world that moves.
/// </summary>
public sealed partial class World
{
    /// <summary>
    /// Runs one tick: the six phases in their fixed order, and the systems of each phase one after another,
    /// each started on the thread that called this; a system may split its own work across the threads of
    /// the scheduler its context hands it. Every line a system writes carries this tick and that system's ID.
    /// The spawns and removals the systems recorded are applied where
    /// <see cref="SystemPhase.ApplyStructuralChanges"/> begins, in the same order whatever the number of
    /// threads. The tick ends by recording every store's hash in the <see cref="HashTrail"/> when it is a
    /// hash tick, and by closing the tick on the world's metrics, so what any phase recorded is in that tick's
    /// sample (design section 4.4).
    /// </summary>
    public void Advance()
    {
        var tick = Tick;
        try
        {
            RunTick(tick);
        }
        finally
        {
            // Also when a system threw: nothing may publish into a world no tick of which is running, and a
            // host that looks at a world whose tick failed is nobody's system.
            _events.NoPublishing();

            // A tick that threw never reached its own close, so the world's tick number is still the one
            // that was running: that is what says the tick failed. What it published and what its systems
            // recorded are of a tick that did not happen, and are dropped rather than carried over the
            // boundary, so the event queue is empty at every boundary (design section 4.7) and the next
            // Advance runs the tick over on a world whose per-tick state is empty. The commands it applied
            // left the queue in the command step's own finally. What its systems wrote to the stores stays
            // written: nothing short of a snapshot takes a failed tick's writes back.
            if (Tick == tick)
            {
                _events.DropTheFailedTicksEvents();
                _entityCommands.DropTheFailedTicksRecords();
            }
        }
    }

    private void RunTick(long tick)
    {
        // The refusals a host reads are of the tick that ran last: the tick about to run takes the list, so
        // nothing of the one before it is read as this one's and no run grows it.
        _rejectedCommands.ForgetTheLastTicks();

        var changesAt = _schedule.StructuralChangesAt;
        RunSystems(0, changesAt, tick);

        // Where the engine's own phase begins (work/m1-entities/progress.md, T4): after the last system of
        // the phases before it and before any step a part added to it, so the steps and the Publish systems
        // run on the world the tick's spawns and removals made.
        _entityCommands.Apply();
        _watches?.AfterStructuralChanges(tick);
        RunSystems(changesAt, _schedule.Count, tick);

        // A line written between two ticks belongs to no system and to no entity, so the tick takes both
        // back off the log.
        Log.System = "";
        Log.Entity = default;

        // The close of the tick is where Publish takes the hashes (design section 4.4): after the last
        // system, so a hash is of everything the tick did. The checkpoint tick is worked out from the tick's
        // number, so the world holds no countdown a save would have to keep. A checkpoint records every
        // store, so a tick between two of them only hashes the stores due at it; hashing a store early never
        // changes what a checkpoint records, because a store written since its last hash is hashed again.
        if (tick % CheckpointInterval == 0)
        {
            HashTrail.Record(tick);
        }
        else
        {
            HashTheStoresDueAt(tick);
        }

        // Before the tick closes on the metrics, so the tick's events are in its own sample, and after the
        // last system, so no system of the tick reads an empty buffer. Once a tick with the tick's total: a
        // counter's sample is what the ticks it covers added, so nothing is recorded per event.
        _eventsPublished.Add(_events.CloseTick());
        Metrics.EndTick(tick);
        _nextTimedTick = _nextTimedTick + 1 == TimedTickCapacity ? 0 : _nextTimedTick + 1;
        if (_timedTicksHeld < TimedTickCapacity)
        {
            _timedTicksHeld++;
        }

        Tick = tick + 1;
    }

    // The systems a tick runs from one order up to another, one after another, each timed.
    private void RunSystems(int from, int until, long tick)
    {
        var slot = _nextTimedTick * _schedule.Count;

        // One reading before the first system and one after each: a system's time is the span between the two
        // readings around it, so a run reads the clock once per system instead of twice. The reading is
        // taken afresh for each run, so what the world does between two runs is in no system's time.
        var boundary = _time.GetTimestamp();

        // The systems of a tick all run on the thread that called Advance, and that is the only thread a
        // sim event may be published from: a publish compares against this mark.
        _events.PublishingOnThisThread();
        for (var order = from; order < until; order++)
        {
            var name = _schedule.NameAt(order);
            Log.Tick = tick;
            Log.System = name;

            // A line of this system is about no entity until the system says so: whatever the system before
            // it logged about is not this one's (work/m1-entities/progress.md, T8).
            Log.Entity = default;
            var context = ContextAt(order);
            _access.Grant(order);
            _running = order;
            try
            {
                using (Profiler.OpenZone(name))
                {
                    _schedule.SystemAt(order).Run(in context);
                }
            }
            finally
            {
                // Also when the system threw: a host that looks at the stores of a world whose tick failed
                // is nobody's system, and may read them.
                _access.Revoke(order);
                _running = NoSystem;
            }

            var closed = _time.GetTimestamp();
            _times[slot + order] = closed - boundary;
            boundary = closed;

            // Watches compare after the grant is taken back and after the system's time is closed, so a
            // watch reads the stores as a host between two ticks does and costs the system nothing. With no
            // watch set this is the whole of the watch path: one test of a field per system.
            _watches?.AfterSystem(order, tick);
        }
    }

    /// <summary>What the system a tick runs <paramref name="order"/>th is told when the next tick runs it.</summary>
    internal SystemContext ContextAt(int order) =>
        new(Tick, Seed, _schedule.IdAt(order), order, _jobs, ChunkSize, _entityCommands, Log, _access);
}
