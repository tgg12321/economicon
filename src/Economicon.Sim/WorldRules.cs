// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;
using Economicon.Content;
using Economicon.Core;

namespace Economicon.Sim;

/// <summary>
/// The rules of the load a world was built from, bound to that world's own state: a module binds each value
/// its rules name to a column of one of its table stores while it registers, and from then on a rule reads
/// a run of that column as the rows it is evaluated over. One per world, because the stores are one world's;
/// the compiled rules behind it are the load's and are shared by every world built from it.
/// </summary>
public sealed class WorldRules : IRuleValues
{
    // By value number, so a rule's own numbers index this directly: what keeps a tick's reads at one array
    // read and no lookup (the performance rule).
    private readonly RuleValueBinding[] _bindings;

    internal WorldRules(CompiledRules compiled)
    {
        Compiled = compiled;
        _bindings = new RuleValueBinding[compiled.Values.Values.Length];
    }

    /// <summary>
    /// The compiled rules themselves, which a module asks for the rule written on a def's field
    /// (<see cref="CompiledRules.TryFind"/>) once, while it registers, and hands to the system that
    /// evaluates it.
    /// </summary>
    public CompiledRules Compiled { get; }

    /// <summary>
    /// The rows <paramref name="firstRow"/> to <paramref name="count"/> of the column the value numbered
    /// <paramref name="value"/> is bound to, as the raw 64 bits of each row: what a compiled rule is
    /// evaluated over. Nothing is copied, so a rule reads the world's own state.
    /// </summary>
    /// <exception cref="InvalidOperationException">No module bound that value to a column.</exception>
    /// <exception cref="ArgumentOutOfRangeException">
    /// The rows asked for are not rows of the store the value is bound to. A rule is evaluated over one run
    /// of rows of its own store and nothing else: rows gathered from here and there are not a run
    /// (work/m3-rules-world/progress.md, T2).
    /// </exception>
    public ReadOnlySpan<long> Column(int value, int firstRow, int count)
    {
        var binding = Bound(value, firstRow, count);

        // Fixed64 is one long wide and holds nothing but that long, so its rows are the same bytes a rule
        // works in: the cast hands the rule the store's own memory and copies nothing.
        return binding.HoldsFixed64
            ? MemoryMarshal.Cast<Fixed64, long>(binding.Store!.Read<Fixed64>(binding.Column)).Slice(firstRow, count)
            : binding.Store!.Read<long>(binding.Column).Slice(firstRow, count);
    }

    /// <summary>
    /// The same rows as <see cref="Column"/>, to be written: what an effect on the value numbered
    /// <paramref name="value"/> sets or adds to. Writing goes through the store, so the running system must
    /// have declared the write of that store and there must be a system running at all; the store refuses
    /// anything else.
    /// </summary>
    /// <exception cref="InvalidOperationException">No module bound that value to a column.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The rows asked for are not rows of that store.</exception>
    /// <exception cref="StoreAccessException">
    /// The running system did not declare the write, or no system is running.
    /// </exception>
    public Span<long> Target(int value, int firstRow, int count)
    {
        var binding = Bound(value, firstRow, count);

        return binding.HoldsFixed64
            ? MemoryMarshal.Cast<Fixed64, long>(binding.Store!.Write<Fixed64>(binding.Column)).Slice(firstRow, count)
            : binding.Store!.Write<long>(binding.Column).Slice(firstRow, count);
    }

    // The column a module says a value's rows are in. The module's own store, so the world makes no copy and
    // a rule reads what the tick before it wrote.
    internal void Bind(NamespacedId module, string name, TableStore store, int column)
    {
        if (!Compiled.Values.TryNumberOf(name, out var number))
        {
            throw new ArgumentException(
                $"Module '{module}' bound the rule value '{name}', which no module registered.", nameof(name));
        }

        var value = Compiled.Values.Values[number];
        var wanted = ColumnTypeFor(value, module);
        if (store.ColumnTypeAt(column) != wanted)
        {
            throw new ArgumentException(
                FormattableString.Invariant($"Module '{module}' bound the rule value '{name}' to column {column} of store '{store.Id}', which holds {store.ColumnTypeAt(column)} and not {wanted}."),
                nameof(column));
        }

        if (_bindings[number].Store is { } already)
        {
            throw new ArgumentException(
                FormattableString.Invariant($"Module '{module}' bound the rule value '{name}', which is already bound to column {_bindings[number].Column} of store '{already.Id}'."),
                nameof(name));
        }

        _bindings[number] = new RuleValueBinding(store, column, wanted == typeof(Fixed64));
    }

    // Once every module has registered: a rule that names a value nobody bound could only fail in a tick,
    // so the world it would run in is never built (the moddability rule: a bad pack fails loudly at load).
    internal void RefuseAValueNoModuleBound()
    {
        foreach (var rule in Compiled.Rules)
        {
            RefuseTheUnboundOf(rule.Rule, rule.Def, rule.Field);
        }

        foreach (var modifier in Compiled.Modifiers)
        {
            RefuseTheUnboundTarget(modifier.Modifier.Target, modifier.Def, modifier.Field);
            RefuseTheUnboundOf(modifier.Modifier.Value, modifier.Def, modifier.Field);
            RefuseTheUnboundOf(modifier.Modifier.When, modifier.Def, modifier.Field);
        }

        foreach (var effect in Compiled.Effects)
        {
            RefuseTheUnboundTarget(effect.Effect.Target, effect.Def, effect.Field);
            RefuseTheUnboundOf(effect.Effect.Value, effect.Def, effect.Field);
            RefuseTheUnboundOf(effect.Effect.When, effect.Def, effect.Field);
        }
    }

    // A bool is true or false, which no column of a table holds: a rule works out a condition, and nothing of
    // a world's state is one (work/m3-rules-world/progress.md, T2).
    private static Type ColumnTypeFor(RuleValue value, NamespacedId module) => value.Type switch
    {
        RuleValueType.Fixed64 => typeof(Fixed64),
        RuleValueType.Whole => typeof(long),
        _ => throw new ArgumentException(
            $"Module '{module}' bound the rule value '{value.Name}', which is true or false: no column of a "
            + $"table store holds that, and a condition is a rule of its own.",
            nameof(value)),
    };

    private string NameOf(int value) => Compiled.Values.Values[value].Name;

    // The binding a read or a write of one run of rows works out of, with everything a rule may not ask for
    // refused first. Reading and writing part on the last line alone, so they share this.
    private RuleValueBinding Bound(int value, int firstRow, int count)
    {
        if (value < 0 || value >= _bindings.Length)
        {
            throw new ArgumentOutOfRangeException(
                nameof(value),
                FormattableString.Invariant($"No rule value is numbered {value}: the load registered {_bindings.Length} of them."));
        }

        var binding = _bindings[value];
        if (binding.Store is not { } store)
        {
            throw new InvalidOperationException(
                $"The rule value '{NameOf(value)}' is bound to no column of this world's state.");
        }

        if (firstRow < 0 || count < 0 || (long)firstRow + count > store.RowCount)
        {
            throw new ArgumentOutOfRangeException(
                nameof(firstRow),
                FormattableString.Invariant($"The rule value '{NameOf(value)}' was asked for {count} rows from row {firstRow} of store '{store.Id}', which has {store.RowCount} rows."));
        }

        return binding;
    }

    private void RefuseTheUnboundOf(CompiledRule? rule, NamespacedId def, string field)
    {
        if (rule is null)
        {
            return;
        }

        foreach (var number in rule.ValueNumbers)
        {
            RefuseTheUnbound(number, def, field);
        }
    }

    private void RefuseTheUnboundTarget(RuleValue target, NamespacedId def, string field)
    {
        if (Compiled.Values.TryNumberOf(target.Name, out var number))
        {
            RefuseTheUnbound(number, def, field);
        }
    }

    private void RefuseTheUnbound(int number, NamespacedId def, string field)
    {
        if (_bindings[number].Store is null)
        {
            throw new WorldLoadException(
                $"The rule on '{field}' of def '{def}' names the rule value "
                + $"'{Compiled.Values.Values[number].Name}', which no module of this world bound to a column "
                + $"of its state.");
        }
    }

    // Where one value's rows are: the store a module bound it to, the column in it, and whether that column
    // holds Fixed64 rather than whole numbers, settled once at bind time so a tick's read is one array read.
    private readonly record struct RuleValueBinding(TableStore? Store, int Column, bool HoldsFixed64);
}
