// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;
using Economicon.Core;
using Economicon.Sim;

namespace IdleGame;

/// <summary>
/// The upgrades of a world: one row each, holding whether the player owns it, and the effects every owned
/// one lays over the game's numbers each tick. The effects are the content's own, compiled at load against
/// the rule values the game binds to its stores, so a pack adds an upgrade with no code.
/// </summary>
/// <remarks>
/// The game applies each owned upgrade's effects itself rather than handing a value's effects to the engine
/// in one go, because whether an effect applies hangs on a row of another store: an upgrade's ownership is
/// one row of this store, while what it changes is a row per workshop kind or per good, and an effect's own
/// condition can only read the rows of the store it is applied over.
/// </remarks>
internal sealed class Upgrades
{
    private readonly TableStore _owned;
    private readonly long[] _cost;
    private readonly OwnedEffect[] _effects;

    // The rules of the world, which a compiled rule reads and writes through. Not readonly: evaluating a rule
    // takes the values by reference.
    private WorldRules _values;

    // Room for one rule of one upgrade at a time, made once: the longest rule's working space, and a row of
    // each buffer for every row the widest target has.
    private readonly long[] _scratch;
    private readonly long[] _results;
    private readonly long[] _gate;
    private readonly int[] _failures;

    /// <summary>Reads every upgrade the content holds and the effects each of them carries.</summary>
    /// <param name="builder">The world being built, whose defs and compiled rules the upgrades come from.</param>
    /// <param name="owned">The store holding whether each upgrade is owned, one row per upgrade.</param>
    /// <param name="targets">Each rule value the game binds that an upgrade may change, and how many rows it has.</param>
    /// <exception cref="ArgumentException">
    /// An upgrade changes a value this game does not bind to a store of its own. The message names the
    /// upgrade and the value.
    /// </exception>
    internal Upgrades(ModuleBuilder builder, TableStore owned, (string Value, int Rows)[] targets)
    {
        _owned = owned;
        _values = builder.Rules;
        var defs = builder.Defs.AllOf<UpgradeDef>();
        _cost = new long[defs.Length];
        var rowOfDef = new Dictionary<NamespacedId, int>(defs.Length);
        for (var row = 0; row < defs.Length; row++)
        {
            _cost[row] = defs[row].Def.Cost;
            rowOfDef[defs[row].Id] = row;
        }

        _effects = [.. Owned(builder.Rules.Compiled, rowOfDef, targets)];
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

    /// <summary>How many upgrades the loaded content holds.</summary>
    internal int Count => _cost.Length;

    /// <summary>What buying the upgrade in <paramref name="upgrade"/> costs.</summary>
    internal long Cost(int upgrade) => _cost[upgrade];

    /// <summary>Whether the player already owns the upgrade in <paramref name="upgrade"/>.</summary>
    internal bool Owns(int upgrade) => _owned.Read<long>(IdleModule.UpgradeOwned)[upgrade] != 0;

    /// <summary>Records that the player owns the upgrade in <paramref name="upgrade"/>, for the rest of the run.</summary>
    internal void Buy(int upgrade) => _owned.Write<long>(IdleModule.UpgradeOwned)[upgrade] = 1;

    /// <summary>
    /// Lays every owned upgrade's effects over the game's numbers, in the order the load read them, on
    /// numbers the caller has already written back to what the content says they are without upgrades.
    /// Allocates nothing: every buffer a rule works in was made while the world was built.
    /// </summary>
    internal void Apply(in SystemContext context)
    {
        var owned = _owned.Read<long>(IdleModule.UpgradeOwned);
        foreach (var effect in _effects)
        {
            if (owned[effect.Upgrade] != 0)
            {
                Lay(in context, effect);
            }
        }
    }

    private void Lay(in SystemContext context, OwnedEffect owned)
    {
        var rows = owned.Rows;
        var gate = _gate.AsSpan(0, rows);
        var failures = _failures.AsSpan(0, rows);
        if (owned.Effect.When is { } when)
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
        owned.Effect.Value.Evaluate(ref _values, firstRow: 0, rows, _scratch, results, failures);
        Report(in context, owned.Effect.Value, failures);
        var target = _values.Target(owned.Value, firstRow: 0, rows);
        for (var row = 0; row < rows; row++)
        {
            if (gate[row] == 0 || failures[row] != 0)
            {
                continue;
            }

            target[row] = owned.Effect.Kind == RuleEffectKind.Set
                ? results[row]
                : DMath.Add(target[row], results[row]);
        }
    }

    // A rule the world could not work out for a row is reported against the system that was running it, and
    // the row keeps the number it had: a pack that writes an upgrade the sim cannot carry out shows up in the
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

    // Every effect the load compiled that an upgrade def carries, in the order the load read them, with the
    // value it changes and how many rows that value has. The order is the packs' load order, so two upgrades
    // that change the same number land in the same order on every machine.
    private static List<OwnedEffect> Owned(
        CompiledRules rules, Dictionary<NamespacedId, int> rowOfDef, (string Value, int Rows)[] targets)
    {
        var owned = new List<OwnedEffect>();
        foreach (var effect in rules.Effects)
        {
            if (!rowOfDef.TryGetValue(effect.Def, out var upgrade))
            {
                continue;
            }

            var name = effect.Effect.Target.Name;
            if (!rules.Values.TryNumberOf(name, out var value) || RowsOf(targets, name) is not { } rows)
            {
                throw new ArgumentException(
                    $"The upgrade '{effect.Def}' changes '{name}', which this game holds no numbers for.",
                    nameof(rules));
            }

            owned.Add(new OwnedEffect(upgrade, value, rows, effect.Effect));
        }

        return owned;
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

    /// <summary>One effect of one upgrade, ready to lay over the number it changes.</summary>
    /// <param name="Upgrade">The row of the upgrade that carries the effect.</param>
    /// <param name="Value">The number the effect changes, as the load numbers the game's rule values.</param>
    /// <param name="Rows">How many rows that number has.</param>
    /// <param name="Effect">The effect itself, compiled at load.</param>
    private readonly record struct OwnedEffect(int Upgrade, int Value, int Rows, CompiledEffect Effect);
}
