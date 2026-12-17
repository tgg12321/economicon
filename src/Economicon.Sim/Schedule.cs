// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Sim;

/// <summary>
/// The systems of a world in the one order its ticks run them. Built once, read by index for the rest of the
/// world's life: a tick walks three arrays laid out in run order and touches no ID text and no lookup.
/// </summary>
internal sealed class Schedule
{
    private readonly ISystem[] _systems;
    private readonly NamespacedId[] _ids;
    private readonly NamespacedId[] _modules;
    private readonly SystemPhase[] _phases;
    private readonly string[] _names;
    private readonly SystemRegistration[] _registrations;

    private Schedule(
        ISystem[] systems,
        NamespacedId[] ids,
        NamespacedId[] modules,
        SystemPhase[] phases,
        string[] names,
        SystemRegistration[] registrations)
    {
        _registrations = registrations;
        _systems = systems;
        _ids = ids;
        _modules = modules;
        _phases = phases;
        _names = names;
        while (StructuralChangesAt < phases.Length
            && phases[StructuralChangesAt] < SystemPhase.ApplyStructuralChanges)
        {
            StructuralChangesAt++;
        }
    }

    internal int Count => _systems.Length;

    /// <summary>
    /// How many systems a tick runs before the world applies its structural changes: every system of the
    /// phases before <see cref="SystemPhase.ApplyStructuralChanges"/>. The system at this order, if there
    /// is one, is the first to run on the changed world.
    /// </summary>
    internal int StructuralChangesAt { get; }

    internal ISystem SystemAt(int order) => _systems[order];

    internal NamespacedId IdAt(int order) => _ids[order];

    /// <summary>
    /// The module that registered the system at <paramref name="order"/>, held from world build so that a
    /// tick that fails can name it without a lookup.
    /// </summary>
    internal NamespacedId ModuleAt(int order) => _modules[order];

    internal SystemPhase PhaseAt(int order) => _phases[order];

    /// <summary>
    /// The text of the ID of the system at <paramref name="order"/>, held from world build so that setting
    /// the log's system each tick is a reference store and no tick builds a string.
    /// </summary>
    internal string NameAt(int order) => _names[order];

    /// <summary>
    /// The system at <paramref name="order"/> as it was registered: what it declared and which module
    /// brought it. For the world's build, never a tick.
    /// </summary>
    internal SystemRegistration RegistrationAt(int order) => _registrations[order];

    /// <summary>
    /// The schedule the registered systems give, in the one order <see cref="SystemOrder"/> works out.
    /// </summary>
    /// <exception cref="WorldLoadException">
    /// Two systems share an ID, a module's system takes the engine's phase, a constraint names a system no
    /// module registered, the phase order contradicts a constraint, or the constraints form a cycle.
    /// </exception>
    internal static Schedule Of(IReadOnlyList<SystemRegistration> registered)
    {
        var declared = ByIdWithNoDuplicates(registered, out var ids);
        NoModuleTakesTheEnginesPhase(declared);
        var phases = PhasesOf(declared);
        var order = SystemOrder.Of(declared, ids, phases);

        var systems = new ISystem[order.Length];
        var inRunOrder = new NamespacedId[order.Length];
        var modules = new NamespacedId[order.Length];
        var phasesInRunOrder = new SystemPhase[order.Length];
        var names = new string[order.Length];
        var registrations = new SystemRegistration[order.Length];
        for (var i = 0; i < order.Length; i++)
        {
            registrations[i] = declared[order[i]];
            systems[i] = declared[order[i]].Declaration.System;
            inRunOrder[i] = ids[order[i]];
            modules[i] = declared[order[i]].Module;
            phasesInRunOrder[i] = phases[order[i]];
            names[i] = ids[order[i]].ToString();
        }

        return new Schedule(systems, inRunOrder, modules, phasesInRunOrder, names, registrations);
    }

    // Sorted by system ID first, so "the lowest ID that is ready" is just "the first index that is ready", a
    // constraint resolves by binary search, and two systems sharing an ID land next to each other.
    private static SystemRegistration[] ByIdWithNoDuplicates(
        IReadOnlyList<SystemRegistration> registered, out NamespacedId[] ids)
    {
        var declared = new SystemRegistration[registered.Count];
        ids = new NamespacedId[registered.Count];
        for (var i = 0; i < registered.Count; i++)
        {
            declared[i] = registered[i];
            ids[i] = registered[i].Declaration.Id;
        }

        Array.Sort(ids, declared);
        for (var i = 1; i < ids.Length; i++)
        {
            if (ids[i] == ids[i - 1])
            {
                // Equal IDs land next to each other in either order, so the message names the two modules in
                // ID order: what a host prints may not depend on which module happened to register first.
                var left = declared[i - 1].Module;
                var right = declared[i].Module;
                throw new WorldLoadException(
                    $"Two systems have the system ID '{ids[i]}': one from module " +
                    $"'{(left <= right ? left : right)}' and one from module " +
                    $"'{(left <= right ? right : left)}'.");
            }
        }

        return declared;
    }

    private static void NoModuleTakesTheEnginesPhase(SystemRegistration[] declared)
    {
        foreach (var registration in declared)
        {
            if (registration.Declaration.Phase == SystemPhase.ApplyStructuralChanges
                && !registration.IsEngineStep)
            {
                throw new WorldLoadException(
                    $"System '{registration.Declaration.Id}' of module '{registration.Module}' takes the " +
                    $"{SystemPhase.ApplyStructuralChanges} phase, which is the engine's own: a module's " +
                    "systems take one of the other five phases.");
            }
        }
    }

    private static SystemPhase[] PhasesOf(SystemRegistration[] declared)
    {
        var phases = new SystemPhase[declared.Length];
        for (var i = 0; i < declared.Length; i++)
        {
            phases[i] = declared[i].Declaration.Phase;
        }

        return phases;
    }
}
