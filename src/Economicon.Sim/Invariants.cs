// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Sim;

/// <summary>
/// The invariants of a world in the one order it checks them: ordinal by ID, so what a check reports does
/// not depend on which module registered first or on the order a module added its own.
/// </summary>
internal sealed class Invariants
{
    private readonly NamespacedId[] _ids;
    private readonly NamespacedId[] _modules;
    private readonly IInvariant[] _checks;

    // Taken once at build: a check clears it and fills it only with what it finds broken, so a check that
    // finds nothing allocates nothing.
    private readonly List<InvariantFailure> _failures = [];

    private Invariants(NamespacedId[] ids, NamespacedId[] modules, IInvariant[] checks)
    {
        _ids = ids;
        _modules = modules;
        _checks = checks;
    }

    internal int Count => _ids.Length;

    internal NamespacedId IdAt(int order) => _ids[order];

    internal NamespacedId ModuleAt(int order) => _modules[order];

    /// <summary>The registered invariants in check order.</summary>
    /// <exception cref="WorldLoadException">Two invariants share an ID.</exception>
    internal static Invariants Of(IReadOnlyList<InvariantRegistration> registered)
    {
        var ids = new NamespacedId[registered.Count];
        var atRegistration = new int[registered.Count];
        for (var i = 0; i < registered.Count; i++)
        {
            ids[i] = registered[i].Declaration.Id;
            atRegistration[i] = i;
        }

        // Sorted by ID, which is check order, and which also lands two invariants sharing an ID next to
        // each other.
        Array.Sort(ids, atRegistration);

        var modules = new NamespacedId[registered.Count];
        var checks = new IInvariant[registered.Count];
        for (var order = 0; order < ids.Length; order++)
        {
            var registration = registered[atRegistration[order]];
            modules[order] = registration.Module;
            checks[order] = registration.Declaration.Invariant;
        }

        NoTwoShareAnId(ids, modules);
        return new Invariants(ids, modules, checks);
    }

    /// <summary>
    /// Checks every invariant once, in check order, and reports every rule they found broken together.
    /// </summary>
    /// <exception cref="InvariantFailedException">
    /// At least one invariant reported a broken rule, or an invariant could not hold one of its numbers.
    /// </exception>
    /// <exception cref="InvariantThrewException">An invariant threw instead of reporting.</exception>
    internal void Check(long tick)
    {
        _failures.Clear();
        for (var order = 0; order < _checks.Length; order++)
        {
            var context = new InvariantContext(tick, _ids[order], this, order);

            // The tick's boundary with a module's own code: whatever an invariant throws, the caller is told
            // which invariant and which module it was rather than being handed a bare exception.
            try
            {
                _checks[order].Check(in context);
            }
            catch (OverflowException overflowed)
            {
                // A number the invariant could not hold is the engine's own rule broken, reported against
                // the invariant that was running rather than against the last system of the tick.
                throw InvariantFailedException.OverflowedChecking(
                    _ids[order], _modules[order], tick, overflowed);
            }
            catch (Exception cause)
            {
                throw new InvariantThrewException(_ids[order], _modules[order], tick, cause);
            }
        }

        if (_failures.Count > 0)
        {
            throw new InvariantFailedException(tick, _failures);
        }
    }

    /// <summary>Takes what the invariant <paramref name="order"/>th in check order reported.</summary>
    internal void Failed(int order, long tick, string message) =>
        _failures.Add(new InvariantFailure(_ids[order], _modules[order], tick, message));

    private static void NoTwoShareAnId(NamespacedId[] ids, NamespacedId[] modules)
    {
        for (var i = 1; i < ids.Length; i++)
        {
            if (ids[i] != ids[i - 1])
            {
                continue;
            }

            // Equal IDs land next to each other in either order, so the message names the two modules in ID
            // order: what a host prints may not depend on which module happened to register first.
            var left = modules[i - 1];
            var right = modules[i];
            throw new WorldLoadException(
                $"Two invariants have the invariant ID '{ids[i]}': one from module " +
                $"'{(left <= right ? left : right)}' and one from module " +
                $"'{(left <= right ? right : left)}'.");
        }
    }
}
