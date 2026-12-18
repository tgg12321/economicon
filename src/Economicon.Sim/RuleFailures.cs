// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;
using Economicon.Core;

namespace Economicon.Sim;

/// <summary>
/// Every rule of one world that failed while it ran, folded to one entry a rule and bounded by the room the
/// world was built with. The memory is taken once, when the world is built, so collecting a failure inside a
/// tick allocates nothing however many rows fail.
/// </summary>
internal sealed class RuleFailures
{
    private readonly WorldRuleFailure[] _held;
    private int _count;

    internal RuleFailures(int capacity) => _held = new WorldRuleFailure[capacity];

    /// <summary>How many rules the world has room to hold.</summary>
    internal int Capacity => _held.Length;

    /// <summary>How many it holds.</summary>
    internal int Count => _count;

    /// <summary>
    /// How many times it had no room for a failure, which no entry says anything about: counted every time a
    /// failure is turned away, so one rule turned away on every tick raises it on every tick.
    /// </summary>
    internal long Dropped { get; private set; }

    /// <summary>Every row every rule abandoned, the dropped ones included.</summary>
    internal long Rows { get; private set; }

    internal WorldRuleFailure At(int index) => _held[index];

    /// <summary>
    /// Folds <paramref name="rows"/> more abandoned rows into the entry for this rule failing this way in
    /// this system, or starts one. The entries are walked in the order they were first reported, which is
    /// the order the world's systems ran, so the same run gives the same report on every machine.
    /// </summary>
    internal void Add(NamespacedId system, long tick, in RuleFailure failure, long rows)
    {
        Rows += rows;
        for (var index = 0; index < _count; index++)
        {
            var held = _held[index];
            if (held.System == system && held.Rule == failure)
            {
                _held[index] = held with { LatestTick = tick, Rows = held.Rows + rows };
                return;
            }
        }

        if (_count == _held.Length)
        {
            Dropped++;
            return;
        }

        _held[_count++] = new WorldRuleFailure(system, failure, tick, tick, rows);
    }
}
