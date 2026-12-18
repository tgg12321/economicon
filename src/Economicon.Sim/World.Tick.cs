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
    /// sample (design section 4.4). Every <see cref="CheckInterval"/>th tick is checked against the world's
    /// invariants before that hash and that sample.
    /// </summary>
    /// <exception cref="InvariantFailedException">
    /// This tick broke rules its modules gave the world, or, while the world is checking its rules, a system
    /// or an invariant could not hold one of its numbers. The tick is not finished: the world's
    /// <see cref="Tick"/> still names it.
    /// </exception>
    /// <exception cref="OverflowException">
    /// A system could not hold one of its numbers and the world checks no rules, so there was no rule to
    /// report it as broken. It never wraps either way (docs/design, section 5).
    /// </exception>
    /// <exception cref="InvariantThrewException">An invariant threw instead of reporting a broken rule.</exception>
    /// <exception cref="WorldFaultedException">
    /// A tick of this world failed before: the world is faulted, holds what that tick wrote, and refuses to
    /// run on. <see cref="Fault"/> says how it broke; restoring it from a save or a snapshot is the way back.
    /// </exception>
    public void Advance()
    {
        ThrowIfFaulted(nameof(Advance));

        var tick = Tick;
        try
        {
            RunTick(tick);
        }
        catch (Exception failure) when (TheFaultOf(tick, failure))
        {
            throw;
        }
        finally
        {
            // Also when a system threw: nothing may publish into a world no tick of which is running, and a
            // host that looks at a world whose tick failed is nobody's system.
            _events.NoPublishing();

            // A tick that threw never reached its own close, so the world's tick number is still the one
            // that was running: that is what says the tick failed. What it published and what its systems
            // recorded are of a tick that did not happen, and are dropped rather than carried over the
            // boundary, so the event queue is empty at every boundary (design section 4.7). The commands it
            // applied left the queue in the command step's own finally. What its systems wrote to the stores
            // stays written: nothing short of a restore takes a failed tick's writes back, which is why the
            // world is faulted from here on and every call that would run it on is refused.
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
        ApplyTheStructuralChanges(tick);
        RunSystems(changesAt, _schedule.Count, tick);

        // A line written between two ticks belongs to no system and to no entity, so the tick takes both
        // back off the log.
        Log.System = "";
        Log.Entity = default;

        // After the tick's last system and before its hash and metric sample: an invariant sees everything
        // every phase of this tick wrote, the check's own time lands in no system's measured time, and a tick
        // that broke a rule records no hash and publishes no sample, because it has not finished (T1's
        // decision record). A world with checks off pays the one comparison that short-circuits here.
        CheckTheRulesAt(tick);

        // The close of the tick is where Publish takes the hashes (design section 4.4): after the last
        // system, so a hash is of everything the tick did. The checkpoint tick is worked out from the tick's
        // number, so the world holds no countdown a save would have to keep. A checkpoint records every
        // store, so a tick between two of them only hashes the stores due at it; hashing a store early never
        // changes what a checkpoint records, because a store written since its last hash is hashed again.
        HashTheStoresAt(tick);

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

    // Applies what the tick's systems recorded and tells the watches about it, naming itself in a filter of
    // its own: the step runs under no system, and a fault that said only "the tick" would send a host looking
    // everywhere. The filter costs a tick that finishes nothing.
    private void ApplyTheStructuralChanges(long tick)
    {
        try
        {
            _entityCommands.Apply();
            _watches?.AfterStructuralChanges(tick);
        }
        catch (Exception failure) when (TheFaultOfTheStep(
            tick,
            new NamespacedId(Watches.StructuralChangeStep),
            new NamespacedId(Watches.EntitiesModule),
            failure))
        {
            throw;
        }
    }

    // The world's rules, on a tick the check interval falls on.
    private void CheckTheRulesAt(long tick)
    {
        if (CheckInterval > 0 && tick % CheckInterval == 0)
        {
            // Counted before the check, so the check that finds a broken rule is one that ran: the count and
            // the failure's own tick agree in what a run reports.
            ChecksRun++;
            _invariants.Check(tick, _access);
        }
    }

    // Every store on a checkpoint tick, and the stores due at it on any other.
    private void HashTheStoresAt(long tick)
    {
        if (tick % CheckpointInterval == 0)
        {
            HashTrail.Record(tick);
        }
        else
        {
            HashTheStoresDueAt(tick);
        }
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
            RunSystem(order, name, tick);

            var closed = _time.GetTimestamp();
            _times[slot + order] = closed - boundary;
            boundary = closed;

            // Watches compare after the grant is taken back and after the system's time is closed, so a
            // watch reads the stores as a host between two ticks does and costs the system nothing. With no
            // watch set this is the whole of the watch path: one test of a field per system.
            _watches?.AfterSystem(order, tick);
        }
    }

    // One system of the tick, granted its stores while it runs and in a zone of its own.
    private void RunSystem(int order, string name, long tick)
    {
        var context = ContextAt(order);
        _access.Grant(order);
        _running = order;

        // The tick's boundary with a module's own code, where a number it could not hold becomes the engine's
        // own rule broken rather than an engine error. The filter is what keeps a world that checks no rules
        // paying nothing: with checks off the handler never runs, so the overflow leaves Advance as it did
        // before this goal (work/m2-invariants-bundles/progress.md, T1).
        try
        {
            using (Profiler.OpenZone(name))
            {
                _schedule.SystemAt(order).Run(in context);
            }
        }
        catch (OverflowException overflowed) when (CheckInterval > 0)
        {
            throw InvariantFailedException.OverflowedIn(
                _schedule.IdAt(order), _schedule.ModuleAt(order), tick, overflowed);
        }
        finally
        {
            // Also when the system threw: a host that looks at the stores of a world whose tick failed is
            // nobody's system, and may read them.
            _access.Revoke(order);
            _running = NoSystem;
        }
    }

    /// <summary>What the system a tick runs <paramref name="order"/>th is told when the next tick runs it.</summary>
    internal SystemContext ContextAt(int order) =>
        new(Tick, Seed, _schedule.IdAt(order), order, _jobs, ChunkSize, _entityCommands, Log, _access, Defs);
}
