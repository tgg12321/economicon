// SPDX-License-Identifier: AGPL-3.0-only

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
internal sealed partial class SystemStoreAccess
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

    // The publication whose copy is running inside the publish step, which reads the stores it declared and
    // nothing else; none the rest of the time.
    private RegisteredPublication? _publication;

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

    /// <summary>Whether the system at <paramref name="order"/> declared <paramref name="store"/> to write.</summary>
    internal bool Writes(int order, IWorldStore store) => Array.IndexOf(_writes[order], store) >= 0;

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
        WorldPublications publications,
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

            publications.CheckedBy(access);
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
    /// Before a publication's copy runs inside the publish step: the stores it declared are its to read.
    /// The step itself declares none, so a column of any other store is refused.
    /// </summary>
    internal void EnterPublication(RegisteredPublication publication)
    {
        _publication = publication;
        Declare(publication.Reads, DeclaredAccess.Read);
    }

    /// <summary>After the copy ran, whatever it did: the stores it declared are nobody's again.</summary>
    internal void LeavePublication(RegisteredPublication publication)
    {
        Declare(publication.Reads, DeclaredAccess.None);
        _publication = null;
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

        if (_publication is { } publication)
        {
            throw new StoreAccessException(
                $"Publication '{publication.Id}' of module '{publication.Module}' reads store '{store}' "
                + "without declaring it: a publication names every store it copies a column of among the "
                + "stores it reads.");
        }

        throw new StoreAccessException(
            _actions.Running
                ? _actions.ReadRefusal(store)
                : $"System '{_schedule.IdAt(_running)}' reads store '{store}' without declaring it: a system "
                    + "names every store it reads or writes when it is declared.");
    }

    /// <summary>
    /// A store's bytes are being read back into it, which replaces every value it holds. A host does it
    /// between two ticks; no system may, whatever it declared, because the rows and values it is holding
    /// would move under it.
    /// </summary>
    /// <exception cref="StoreAccessException">A system is running.</exception>
    internal void Restoring(NamespacedId store)
    {
        if (_running == NoSystem)
        {
            return;
        }

        throw new StoreAccessException(
            $"Something reads bytes back into store '{store}' while system '{_schedule.IdAt(_running)}' is "
            + "running: a store is restored between two ticks, never during one.");
    }

    /// <summary>A store is being written, which only the run of a system that declared the write may do.</summary>
    /// <exception cref="StoreAccessException">
    /// No system is running, a publication's copy is running (a publication only reads), or the system or
    /// action that is running did not declare the store to write.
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

        if (_publication is { } publication)
        {
            throw new StoreAccessException(
                $"Publication '{publication.Id}' of module '{publication.Module}' writes store '{store}': a "
                + "publication only reads the columns it copies, and the frame it is copied for never writes "
                + "back to the world.");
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
}
