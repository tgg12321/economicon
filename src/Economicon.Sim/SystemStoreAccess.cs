// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Sim;

/// <summary>
/// The stores each system of one world declared, and the world's check on them (design section 4.4). Around
/// a system's run it grants the stores that system declared and takes them back, so a store knows what the
/// system now running may do with it. When the run ends it marks the stores the system declared to write,
/// which is how a store no system wrote is not hashed again (design section 6).
/// </summary>
internal sealed class SystemStoreAccess
{
    private const int NoSystem = -1;

    private readonly Schedule _schedule;

    // By run order: the stores the system there declared to read, and those it declared to write.
    private readonly IWorldStore[][] _reads;
    private readonly IWorldStore[][] _writes;

    // The run order of the system now running.
    private int _running = NoSystem;

    private SystemStoreAccess(Schedule schedule, IWorldStore[][] reads, IWorldStore[][] writes, bool checks)
    {
        _schedule = schedule;
        _reads = reads;
        _writes = writes;
        Checks = checks;
    }

    /// <summary>Whether a store of this world refuses a touch the system now running did not declare.</summary>
    internal bool Checks { get; }

    /// <summary>
    /// What every system of <paramref name="schedule"/> declared, resolved to the world's stores. With
    /// <paramref name="checks"/>, every store is handed this check from here on.
    /// </summary>
    /// <exception cref="WorldLoadException">A system declared a store no module registered.</exception>
    internal static SystemStoreAccess Of(Schedule schedule, WorldStores stores, bool checks)
    {
        var reads = new IWorldStore[schedule.Count][];
        var writes = new IWorldStore[schedule.Count][];
        for (var order = 0; order < schedule.Count; order++)
        {
            var system = schedule.RegistrationAt(order);
            reads[order] = Declared(system, system.Declaration.Reads, "reads", stores);
            writes[order] = Declared(system, system.Declaration.Writes, "writes", stores);
        }

        var access = new SystemStoreAccess(schedule, reads, writes, checks);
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
        if (!Checks)
        {
            return;
        }

        foreach (var store in _reads[order])
        {
            store.DeclaredAs(DeclaredAccess.Read);
        }

        // After the reads, so a store named in both lists is the system's to write.
        foreach (var store in _writes[order])
        {
            store.DeclaredAs(DeclaredAccess.Write);
        }

        _running = order;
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

        if (!Checks)
        {
            return;
        }

        foreach (var store in _reads[order])
        {
            store.DeclaredAs(DeclaredAccess.None);
        }

        foreach (var store in _writes[order])
        {
            store.DeclaredAs(DeclaredAccess.None);
        }

        _running = NoSystem;
    }

    /// <summary>A store is being read. Between two ticks anything may read: a host looks at what it likes.</summary>
    /// <exception cref="StoreAccessException">A system is running, and it did not declare the store.</exception>
    internal void Reading(NamespacedId store, DeclaredAccess declared)
    {
        if (_running != NoSystem && declared == DeclaredAccess.None)
        {
            throw new StoreAccessException(
                $"System '{_schedule.IdAt(_running)}' reads store '{store}' without declaring it: a system "
                + "names every store it reads or writes when it is declared.");
        }
    }

    /// <summary>A store is being written, which only the run of a system that declared the write may do.</summary>
    /// <exception cref="StoreAccessException">
    /// No system is running, or the one that is did not declare the store to write.
    /// </exception>
    internal void Writing(NamespacedId store, DeclaredAccess declared)
    {
        if (declared == DeclaredAccess.Write)
        {
            return;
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

    private static IWorldStore[] Declared(
        SystemRegistration system, IReadOnlyList<NamespacedId> ids, string access, WorldStores stores)
    {
        if (ids.Count == 0)
        {
            return [];
        }

        var declared = new IWorldStore[ids.Count];
        for (var i = 0; i < declared.Length; i++)
        {
            declared[i] = stores.Find(ids[i]) ?? throw new WorldLoadException(
                $"System '{system.Declaration.Id}' of module '{system.Module}' declares that it {access} store "
                + $"'{ids[i]}', which no module registered.");
        }

        return declared;
    }
}
