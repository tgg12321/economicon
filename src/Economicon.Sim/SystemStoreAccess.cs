// SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics.CodeAnalysis;
using Economicon.Core;

namespace Economicon.Sim;

/// <summary>
/// The stores each system and each action of one world declared, and the world's check on them (design
/// section 4.4). Around a system's run it grants the stores that system declared and takes them back, so a
/// store knows what the system now running may do with it. When the run ends it marks the stores the system
/// declared to write, which is how a store no system wrote is not hashed again (design section 6). While an
/// action runs inside that system, the grants narrow to the action's own declarations, so an action is held
/// to them whether the command step or a system of the world ran it.
/// </summary>
internal sealed class SystemStoreAccess
{
    private const int NoSystem = -1;
    private const int NoInvariant = -1;

    private readonly Schedule _schedule;

    // By run order: the stores the system there declared to read, and those it declared to write.
    private readonly IWorldStore[][] _reads;
    private readonly IWorldStore[][] _writes;

    // What the world's actions declared, and which of them is running inside the system now running.
    private readonly ActionStoreAccess _actions;

    // By check order: the invariants of the world and the stores each declared to read. An invariant runs
    // after the tick's last system, so it is granted its own reads and nothing to write.
    private readonly Invariants _invariants;
    private readonly IWorldStore[][] _invariantReads;

    // The run order of the system now running.
    private int _running = NoSystem;

    // The check order of the invariant being checked right now.
    private int _checking = NoInvariant;

    private SystemStoreAccess(
        Schedule schedule,
        IWorldStore[][] reads,
        IWorldStore[][] writes,
        ActionStoreAccess actions,
        Invariants invariants,
        IWorldStore[][] invariantReads,
        bool checks)
    {
        _schedule = schedule;
        _reads = reads;
        _writes = writes;
        _actions = actions;
        _invariants = invariants;
        _invariantReads = invariantReads;
        Checks = checks;
    }

    /// <summary>Whether a store of this world refuses a touch the system now running did not declare.</summary>
    internal bool Checks { get; }

    /// <summary>
    /// What every system of <paramref name="schedule"/>, every action in <paramref name="commands"/> and
    /// every invariant in <paramref name="invariants"/> declared, resolved to the world's stores. With
    /// <paramref name="checks"/>, every store is handed this check from here on.
    /// </summary>
    /// <exception cref="WorldLoadException">
    /// A system, an action or an invariant declared a store no module registered.
    /// </exception>
    internal static SystemStoreAccess Of(
        Schedule schedule,
        WorldStores stores,
        RegisteredCommands commands,
        Invariants invariants,
        bool checks)
    {
        // The actions first: the command step declares what they declared, so an ID no module registered is
        // named with the action that declared it rather than with the step that runs it.
        var actions = ActionStoreAccess.Of(commands, stores);
        var reads = new IWorldStore[schedule.Count][];
        var writes = new IWorldStore[schedule.Count][];
        for (var order = 0; order < schedule.Count; order++)
        {
            var system = schedule.RegistrationAt(order);
            var id = system.Declaration.Id;
            reads[order] = stores.Declared("System", id, system.Module, system.Declaration.Reads, "reads");
            writes[order] = stores.Declared("System", id, system.Module, system.Declaration.Writes, "writes");
        }

        var invariantReads = new IWorldStore[invariants.Count][];
        for (var order = 0; order < invariantReads.Length; order++)
        {
            invariantReads[order] = stores.Declared(
                "Invariant", invariants.IdAt(order), invariants.ModuleAt(order), invariants.ReadsAt(order), "reads");
        }

        var access = new SystemStoreAccess(
            schedule, reads, writes, actions, invariants, invariantReads, checks);
        if (checks)
        {
            foreach (var store in stores.All)
            {
                store.CheckedBy(access);
            }
        }

        return access;
    }

    /// <summary>Before the system at <paramref name="order"/> runs: the stores it declared are its to touch.</summary>
    internal void Grant(int order)
    {
        // Which system is running is kept whether the world checks or not: an action runs only inside one.
        _running = order;
        if (!Checks)
        {
            return;
        }

        Declare(_reads[order], DeclaredAccess.Read);

        // After the reads, so a store named in both lists is the system's to write.
        Declare(_writes[order], DeclaredAccess.Write);
    }

    /// <summary>
    /// After the system at <paramref name="order"/> ran. The stores it declared to write are marked written
    /// here, when the run is over, and not when a column is handed out: whatever the system did during its
    /// run, a hash asked for in the middle of it included, the next hash sees every value it wrote.
    /// </summary>
    internal void Revoke(int order)
    {
        foreach (var store in _writes[order])
        {
            store.MarkWritten();
        }

        _running = NoSystem;
        if (!Checks)
        {
            return;
        }

        Declare(_reads[order], DeclaredAccess.None);
        Declare(_writes[order], DeclaredAccess.None);
    }

    /// <summary>
    /// Before an action runs inside the system now running: what the action declared is granted to read and
    /// nothing is granted to write, because an action's validation reads the world and changes nothing. The
    /// stores the system declared are taken back for as long as the action runs, so the action is held to
    /// its own declarations and not to those of whoever ran it.
    /// </summary>
    /// <param name="action">The action, in the order the modules registered them.</param>
    /// <param name="caller">The context of the system running it.</param>
    /// <exception cref="InvalidOperationException">
    /// No system is running, another action of this world is already running, or the call was made from
    /// inside a chunk of a parallel call, whose actions would run in whichever order the threads ran.
    /// </exception>
    /// <exception cref="StoreAccessException">
    /// The world checks, and the system now running did not declare a store the action writes.
    /// </exception>
    internal void EnterAction(int action, in SystemContext caller)
    {
        if (_running == NoSystem)
        {
            ThrowRanWithNoSystem(action, in caller);
        }

        if (_actions.Running)
        {
            ThrowRanInsideAnAction(action, in caller);
        }

        if (caller.Jobs.RunsAChunkOnThisThread())
        {
            ThrowRanInAChunk(action, in caller);
        }

        if (Checks)
        {
            RefuseAWriteTheSystemDidNotDeclare(action);
            Declare(_reads[_running], DeclaredAccess.None);
            Declare(_writes[_running], DeclaredAccess.None);
        }

        _actions.Enter(action, Checks);
    }

    /// <summary>
    /// The running action's validation accepted its input, so its apply step may write what the action
    /// declared to write.
    /// </summary>
    internal void ApplyingAction() => _actions.Applying(Checks);

    /// <summary>
    /// After the running action ran, whatever it did: the system it ran inside has its own declarations
    /// back. The action's writes are not marked written here; the system or the step that declared them
    /// marks them when its own run ends.
    /// </summary>
    internal void LeaveAction()
    {
        _actions.Leave(Checks);
        if (!Checks)
        {
            return;
        }

        Declare(_reads[_running], DeclaredAccess.Read);

        // After the reads, as the system's own grant does.
        Declare(_writes[_running], DeclaredAccess.Write);
    }

    /// <summary>
    /// Before the invariant <paramref name="order"/>th in check order is checked: the stores it declared are
    /// its to read, and no store of the world is its to write.
    /// </summary>
    internal void EnterInvariant(int order)
    {
        _checking = order;
        if (Checks)
        {
            Declare(_invariantReads[order], DeclaredAccess.Read);
        }
    }

    /// <summary>
    /// After it was checked, whatever it did. Nothing is marked written: an invariant that wrote a store was
    /// refused, so there is nothing of its to hash again.
    /// </summary>
    internal void LeaveInvariant()
    {
        var order = _checking;
        _checking = NoInvariant;
        if (Checks)
        {
            Declare(_invariantReads[order], DeclaredAccess.None);
        }
    }

    /// <summary>A store is being read. Between two ticks anything may read: a host looks at what it likes.</summary>
    /// <exception cref="StoreAccessException">
    /// A system is running, and neither it nor the action running inside it declared the store.
    /// </exception>
    internal void Reading(NamespacedId store, DeclaredAccess declared)
    {
        if (declared != DeclaredAccess.None)
        {
            return;
        }

        if (_checking != NoInvariant)
        {
            throw new StoreAccessException(
                $"Invariant '{_invariants.IdAt(_checking)}' reads store '{store}' without declaring it: an "
                + "invariant names every store it reads when it is declared.");
        }

        if (_running == NoSystem)
        {
            return;
        }

        throw new StoreAccessException(
            _actions.Running
                ? _actions.ReadRefusal(store)
                : $"System '{_schedule.IdAt(_running)}' reads store '{store}' without declaring it: a system "
                    + "names every store it reads or writes when it is declared.");
    }

    /// <summary>A store is being written, which only the run of a system that declared the write may do.</summary>
    /// <exception cref="StoreAccessException">
    /// No system is running, or the system or action that is did not declare the store to write.
    /// </exception>
    internal void Writing(NamespacedId store, DeclaredAccess declared)
    {
        if (declared == DeclaredAccess.Write)
        {
            return;
        }

        if (_checking != NoInvariant)
        {
            throw new StoreAccessException(
                $"Invariant '{_invariants.IdAt(_checking)}' writes store '{store}': an invariant reads the "
                + "world and changes nothing, so that a run which checks its rules leaves the same world "
                + "behind as a run which does not.");
        }

        if (_actions.Running)
        {
            throw new StoreAccessException(_actions.WriteRefusal(store, declared));
        }

        if (_running == NoSystem)
        {
            throw new StoreAccessException(
                $"Something writes store '{store}' while no system is running: a world's store is written "
                + "only by a system that declared the write, during its own run.");
        }

        throw new StoreAccessException(
            declared == DeclaredAccess.Read
                ? $"System '{_schedule.IdAt(_running)}' writes store '{store}', which it declared only to read."
                : $"System '{_schedule.IdAt(_running)}' writes store '{store}' without declaring it: a system "
                    + "names every store it reads or writes when it is declared.");
    }

    /// <summary>
    /// A spawn or a removal of an entity that has <paramref name="component"/> is being recorded
    /// (<paramref name="act"/>: "spawns" or "removes"). It will put a row into the component or take one
    /// out, so only the run of a system that declared the component to write may record it.
    /// </summary>
    /// <exception cref="StoreAccessException">
    /// No system is running, or the one that is did not declare the component to write.
    /// </exception>
    internal void Recording(string act, NamespacedId component, DeclaredAccess declared)
    {
        if (declared == DeclaredAccess.Write)
        {
            return;
        }

        throw new StoreAccessException(
            _running == NoSystem
                ? $"Something {act} an entity that has component '{component}' while no system is running: "
                    + "a spawn or a removal is recorded only by a system, during its own run."
                : $"System '{_schedule.IdAt(_running)}' {act} an entity that has component '{component}', "
                    + "which it did not declare to write: a system names every component of the entities "
                    + "it spawns and removes among the stores it writes.");
    }

    private static void Declare(IWorldStore[] stores, DeclaredAccess access)
    {
        foreach (var store in stores)
        {
            store.DeclaredAs(access);
        }
    }

    // A system reaches as far as the actions it runs, so it declares their writes as its own: without that,
    // the schedule could run it beside a system that reads the store the action writes.
    private void RefuseAWriteTheSystemDidNotDeclare(int action)
    {
        foreach (var store in _actions.WritesOf(action))
        {
            if (Array.IndexOf(_writes[_running], store) < 0)
            {
                throw new StoreAccessException(
                    $"System '{_schedule.IdAt(_running)}' runs action '{_actions.IdOf(action)}', which writes "
                    + $"store '{store.Id}', without declaring that write: a system names every store it reads "
                    + "or writes, the stores of the actions it runs among them.");
            }
        }
    }

    [DoesNotReturn]
    private void ThrowRanWithNoSystem(int action, in SystemContext caller) =>
        throw new InvalidOperationException(
            FormattableString.Invariant(
                $"Action '{_actions.IdOf(action)}' cannot run in tick {caller.Tick}: no system is running. An action changes a world inside the run of a system that declared its writes, and a host between two ticks submits a command instead."));

    [DoesNotReturn]
    private void ThrowRanInsideAnAction(int action, in SystemContext caller) =>
        throw new InvalidOperationException(
            FormattableString.Invariant(
                $"Action '{_actions.IdOf(action)}' cannot run in tick {caller.Tick}: action '{_actions.RunningId}' is already running, and each action is held to the stores it declared. A system runs the actions it needs one after another."));

    [DoesNotReturn]
    private void ThrowRanInAChunk(int action, in SystemContext caller) =>
        throw new InvalidOperationException(
            FormattableString.Invariant(
                $"System '{caller.System}' cannot run action '{_actions.IdOf(action)}' from inside a chunk in tick {caller.Tick}: chunks run on several threads in no fixed order, so what the actions changed would differ from run to run. Run an action on the system's own thread, before or after its parallel call."));
}
