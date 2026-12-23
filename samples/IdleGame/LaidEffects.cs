// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;
using Economicon.Core;
using Economicon.Sim;

namespace IdleGame;

/// <summary>
/// The effects a set of defs carries, compiled at load against the rule values the game binds to its stores,
/// with the working space laying one of them needs. Both the upgrades the player owns and the restarts he
/// has taken change the game's numbers this way, so a pack adds either with no code.
/// </summary>
/// <remarks>
/// The game lays each def's effects itself rather than handing a value's effects to the engine in one go,
/// because whether an effect applies hangs on a row of another store: ownership is one row of the carrier's
/// own store, while what it changes is a row per workshop kind or per good, and an effect's own condition can
/// only read the rows of the store it is applied over.
/// </remarks>
internal sealed class LaidEffects
{
    private readonly DefEffect[] _effects;

    // The rules of the world, which a compiled rule reads and writes through. Not readonly: evaluating a rule
    // takes the values by reference.
    private WorldRules _values;

    // Room for one rule of one def at a time, made once: the longest rule's working space, and a row of each
    // buffer for every row the widest target has.
    private readonly long[] _scratch;
    private readonly long[] _results;
    private readonly long[] _gate;
    private readonly int[] _failures;

    /// <summary>Reads the effects every def in <paramref name="rowOfDef"/> carries.</summary>
    /// <param name="builder">The world being built, whose compiled rules the effects come from.</param>
    /// <param name="carrier">What one of these defs is called, for the message of a bad one.</param>
    /// <param name="rowOfDef">The row each def of the carrying kind holds, as the game numbers them.</param>
    /// <param name="targets">Each rule value the game binds that such a def may change, and how many rows it has.</param>
    /// <exception cref="ArgumentException">
    /// A def changes a value this game does not bind to a store of its own. The message names the def and the
    /// value.
    /// </exception>
    internal LaidEffects(
        ModuleBuilder builder,
        string carrier,
        Dictionary<NamespacedId, int> rowOfDef,
        (string Value, int Rows)[] targets)
    {
        _values = builder.Rules;
        _effects = [.. Carried(builder.Rules.Compiled, carrier, rowOfDef, targets)];
        var rows = 0;
        var longest = 0;
        foreach (var effect in _effects)
        {
            rows = effect.Rows > rows ? effect.Rows : rows;
            longest = Longer(longest, effect.Effect);
        }

        _scratch = new long[longest];
        _results = new long[rows];
        _gate = new long[rows];
        _failures = new int[rows];
    }

    /// <summary>Every effect these defs carry, in the order the load read them.</summary>
    internal ReadOnlySpan<DefEffect> All => _effects;

    /// <summary>
    /// Lays one effect over the number it changes, as if it had been laid <paramref name="times"/> times over,
    /// on a number the caller has already written back to what the content says it is without any of these
    /// defs. Allocates nothing: every buffer a rule works in was made while the world was built.
    /// </summary>
    internal void Lay(in SystemContext context, in DefEffect laid, long times)
    {
        var rows = laid.Rows;
        var gate = _gate.AsSpan(0, rows);
        var failures = _failures.AsSpan(0, rows);
        if (laid.Effect.When is { } when)
        {
            when.Evaluate(ref _values, firstRow: 0, rows, _scratch, gate, failures);
            for (var row = 0; row < rows; row++)
            {
                // A row the condition could not be worked out for is a row this effect leaves alone.
                if (failures[row] != 0)
                {
                    gate[row] = 0;
                }
            }

            Report(in context, when, failures);
        }
        else
        {
            gate.Fill(1);
        }

        var results = _results.AsSpan(0, rows);
        laid.Effect.Value.Evaluate(ref _values, firstRow: 0, rows, _scratch, results, failures);
        Report(in context, laid.Effect.Value, failures);
        var target = _values.Target(laid.Value, firstRow: 0, rows);
        for (var row = 0; row < rows; row++)
        {
            if (gate[row] == 0 || failures[row] != 0)
            {
                continue;
            }

            // Adding the same amount n times over is that amount times n, whether the column holds a count or
            // the raw of a fraction; setting the same number n times over is setting it once.
            target[row] = laid.Effect.Kind == RuleEffectKind.Set
                ? results[row]
                : DMath.Add(target[row], DMath.Multiply(results[row], times));
        }
    }

    // A rule the world could not work out for a row is reported against the system that was running it, and
    // the row keeps the number it had: a pack that writes an effect the sim cannot carry out shows up in the
    // world's report rather than faulting the run.
    private void Report(in SystemContext context, CompiledRule rule, ReadOnlySpan<int> failures)
    {
        for (var row = 0; row < failures.Length; row++)
        {
            if (failures[row] != 0)
            {
                _values.ReportAbandonedRows(in context, rule.FailureOf(failures[row]), rows: 1);
            }
        }
    }

    // Every effect the load compiled that one of these defs carries, in the order the load read them, with
    // the value it changes and how many rows that value has. The order is the packs' load order, so two defs
    // that change the same number land in the same order on every machine.
    private static List<DefEffect> Carried(
        CompiledRules rules,
        string carrier,
        Dictionary<NamespacedId, int> rowOfDef,
        (string Value, int Rows)[] targets)
    {
        var carried = new List<DefEffect>();
        foreach (var effect in rules.Effects)
        {
            if (!rowOfDef.TryGetValue(effect.Def, out var row))
            {
                continue;
            }

            var name = effect.Effect.Target.Name;
            if (!rules.Values.TryNumberOf(name, out var value) || RowsOf(targets, name) is not { } rows)
            {
                throw new ArgumentException(
                    $"The {carrier} '{effect.Def}' changes '{name}', which this game holds no numbers for.",
                    nameof(rules));
            }

            carried.Add(new DefEffect(row, value, rows, effect.Effect));
        }

        return carried;
    }

    private static int? RowsOf((string Value, int Rows)[] targets, string value)
    {
        foreach (var target in targets)
        {
            if (string.Equals(target.Value, value, StringComparison.Ordinal))
            {
                return target.Rows;
            }
        }

        return null;
    }

    // One rule of an effect is worked out at a time, its condition before the number it gates, so the longest
    // of them says how much room the whole set needs.
    private static int Longer(int longest, CompiledEffect effect)
    {
        longest = effect.Value.ScratchLength > longest ? effect.Value.ScratchLength : longest;
        return effect.When is { } when && when.ScratchLength > longest ? when.ScratchLength : longest;
    }

    /// <summary>One effect of one def, ready to lay over the number it changes.</summary>
    /// <param name="Carrier">The row of the def that carries the effect.</param>
    /// <param name="Value">The number the effect changes, as the load numbers the game's rule values.</param>
    /// <param name="Rows">How many rows that number has.</param>
    /// <param name="Effect">The effect itself, compiled at load.</param>
    internal readonly record struct DefEffect(int Carrier, int Value, int Rows, CompiledEffect Effect);
}
