// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;

namespace Economicon.Content;

/// <summary>
/// Every effect the loaded content carries for one registered writable value, in the order they are applied:
/// the order each effect's pack, file and line were loaded in, as a value's modifiers are ordered
/// (docs/formats/modifiers.md). An effect never changes once the load is done and the order is fixed by the
/// load, so the same rows give the same state on every machine, however many threads apply them.
/// </summary>
public sealed class ValueEffects
{
    // The kinds as the printed form writes them, made once: naming a failure allocates nothing.
    private static readonly ImmutableArray<string> KindNames = [.. Enum.GetNames<RuleEffectKind>()];

    internal ValueEffects(RuleValue target, ImmutableArray<DefEffect> inOrder)
    {
        Target = target;
        InOrder = inOrder;
    }

    /// <summary>The registered value these effects change.</summary>
    public RuleValue Target { get; }

    /// <summary>The effects in the order applying takes them: the order they were loaded in.</summary>
    public ImmutableArray<DefEffect> InOrder { get; }

    /// <summary>
    /// Applies the effects to <paramref name="rows"/>, which are <paramref name="count"/> rows of the target's
    /// own state from <paramref name="firstRow"/>, reading the values the effects' rules name through
    /// <paramref name="values"/>. A set puts its rule's result on the row and an add adds it to what the row
    /// holds. Allocates nothing and throws nothing for what a row holds: a row whose value rule has no
    /// result, or whose state the result cannot be added to, keeps what it held when that effect was reached,
    /// is reported in <paramref name="failures"/> and is left alone by every effect after it. The other rows
    /// are not affected.
    /// </summary>
    /// <param name="values">Where the effects' rules read their values; asked for the same rows.</param>
    /// <param name="firstRow">The first row, as <paramref name="values"/> numbers its rows.</param>
    /// <param name="count">How many rows to apply to.</param>
    /// <param name="scratch">Working space made for these effects, which no other thread is using.</param>
    /// <param name="rows">
    /// The target's state, read and written in place: a <c>Fixed64</c> as its raw steps, a <c>long</c> as
    /// itself, a <c>bool</c> as 0 or 1.
    /// </param>
    /// <param name="failures">
    /// Gets the default for every row every effect was applied to, and for an abandoned row the effect that
    /// could not be applied to it, which <see cref="FailureOf"/> reads.
    /// </param>
    /// <exception cref="ArgumentException">A buffer is too short, or the space is for other effects.</exception>
    public void Apply<TValues>(
        ref TValues values,
        int firstRow,
        int count,
        RuleScratch scratch,
        Span<long> rows,
        Span<EffectFailure> failures)
        where TValues : IRuleValues
    {
        ArgumentOutOfRangeException.ThrowIfNegative(count);
        ArgumentNullException.ThrowIfNull(scratch);
        if (!ReferenceEquals(scratch.Owner, this))
        {
            throw new ArgumentException("The working space was made for the effects on another value.", nameof(scratch));
        }

        CompiledRule.RefuseABufferTooShort(rows.Length, count, nameof(rows));
        CompiledRule.RefuseABufferTooShort(failures.Length, count, nameof(failures));

        failures[..count].Clear();
        for (var done = 0; done < count; done += CompiledRule.RowsPerBatch)
        {
            var batch = count - done < CompiledRule.RowsPerBatch ? count - done : CompiledRule.RowsPerBatch;
            ApplyOneBatch(ref values, firstRow + done, batch, scratch, rows.Slice(done, batch), failures.Slice(done, batch));
        }
    }

    /// <summary>
    /// What an abandoned row's <see cref="EffectFailure"/> says: what went wrong, the operation it went wrong
    /// in, and where that operation is written. Allocates nothing.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The failure is not one these effects report.</exception>
    public RuleFailure FailureOf(EffectFailure failure)
    {
        if (failure.Effect < 1 || failure.Effect > InOrder.Length)
        {
            throw new ArgumentOutOfRangeException(
                nameof(failure),
                failure,
                "The failure is not one these effects report: the default is a row every effect was applied to.");
        }

        var effect = InOrder[failure.Effect - 1].Effect;
        if (failure.InCondition)
        {
            return effect.When!.FailureOf(failure.Code);
        }

        return failure.Code != 0
            ? effect.Value.FailureOf(failure.Code)
            : new RuleFailure(RuleFailureKind.Overflow, KindNames[(int)effect.Kind], InOrder[failure.Effect - 1].Where);
    }

    /// <summary>
    /// The effects on every value the load carries any for, by the value's name. Built once, when the load is
    /// done: an effect's place in the order is the place its pack, file and line give it.
    /// </summary>
    internal static Dictionary<string, ValueEffects> ByTarget(ImmutableArray<DefEffect> effects)
    {
        var names = new List<string>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var effect in effects)
        {
            if (seen.Add(effect.Effect.Target.Name))
            {
                names.Add(effect.Effect.Target.Name);
            }
        }

        // The names are walked in the order they were loaded in, never a set's or a dictionary's order, so
        // nothing here depends on what a hash gives (the determinism rule).
        var byTarget = new Dictionary<string, ValueEffects>(names.Count, StringComparer.Ordinal);
        foreach (var name in names)
        {
            var onValue = ImmutableArray.CreateBuilder<DefEffect>();
            foreach (var effect in effects)
            {
                if (string.Equals(effect.Effect.Target.Name, name, StringComparison.Ordinal))
                {
                    onValue.Add(effect);
                }
            }

            byTarget[name] = new ValueEffects(onValue[0].Effect.Target, onValue.DrainToImmutable());
        }

        return byTarget;
    }

    /// <summary>The effects on one value with none of them: what a value nothing changes carries.</summary>
    internal static ValueEffects None(RuleValue target) => new(target, []);

    /// <summary>
    /// Whether one effect's condition holds on each row of a batch, with 0 for a row the condition rejects and
    /// for one it abandoned. A row whose condition could not be evaluated is reported in
    /// <paramref name="failures"/> against the condition, which no later effect then touches.
    /// </summary>
    private static ReadOnlySpan<long> Gate<TValues>(
        int index,
        CompiledRule when,
        scoped ref TValues values,
        int firstRow,
        int rows,
        RuleScratch scratch,
        Span<EffectFailure> failures)
        where TValues : IRuleValues
    {
        var gates = scratch.Gates.AsSpan(0, rows);
        var gateFailures = scratch.GateFailures.AsSpan(0, rows);
        when.Evaluate(ref values, firstRow, rows, scratch.Rule, gates, gateFailures);
        for (var row = 0; row < rows; row++)
        {
            if (failures[row].Effect != 0)
            {
                gates[row] = 0;
            }
            else if (gateFailures[row] != 0)
            {
                gates[row] = 0;
                failures[row] = new EffectFailure(index + 1, gateFailures[row], InCondition: true);
            }
        }

        return gates;
    }

    private static void Write<TOperation>(
        int index,
        ReadOnlySpan<long> amounts,
        ReadOnlySpan<int> ruleFailures,
        ReadOnlySpan<long> gates,
        Span<long> rows,
        Span<EffectFailure> failures)
        where TOperation : IRuleCheckedBinaryOperation
    {
        // Read once a batch, not once a row, as combining a value's modifiers does (progress.md, T4).
        var gated = !gates.IsEmpty;
        for (var row = 0; row < amounts.Length; row++)
        {
            if (failures[row].Effect != 0 || (gated && gates[row] == 0))
            {
                continue;
            }

            if (ruleFailures[row] != 0)
            {
                failures[row] = new EffectFailure(index + 1, ruleFailures[row], InCondition: false);
            }
            else if (TOperation.Apply(rows[row], amounts[row], out var written) == RuleFailureKind.None)
            {
                rows[row] = written;
            }
            else
            {
                failures[row] = new EffectFailure(index + 1, 0, InCondition: false);
            }
        }
    }

    // Each effect's value is evaluated for the whole batch and written into the rows before the next one is:
    // one dispatch an effect a batch, and the write is a plain loop over two arrays.
    private void ApplyOneBatch<TValues>(
        ref TValues values,
        int firstRow,
        int count,
        RuleScratch scratch,
        Span<long> rows,
        Span<EffectFailure> failures)
        where TValues : IRuleValues
    {
        var amounts = scratch.Amounts.AsSpan(0, count);
        var ruleFailures = scratch.RuleFailures.AsSpan(0, count);
        for (var index = 0; index < InOrder.Length; index++)
        {
            var effect = InOrder[index].Effect;

            // No condition leaves the gate empty, which every row passes; a gate no row passes leaves the
            // value unevaluated, so a value with no result on a rejected row abandons nothing.
            var gates = ReadOnlySpan<long>.Empty;
            if (effect.When is { } when)
            {
                gates = Gate(index, when, ref values, firstRow, count, scratch, failures);
                if (!gates.ContainsAnyExcept(0L))
                {
                    continue;
                }
            }

            effect.Value.Evaluate(ref values, firstRow, count, scratch.Rule, amounts, ruleFailures);
            if (effect.Kind == RuleEffectKind.Set)
            {
                Write<Replace>(index, amounts, ruleFailures, gates, rows, failures);
            }
            else
            {
                // Adding the raw steps of two Fixed64 values adds the values, so one operation serves both
                // types (RuleBinaryOperations.Add).
                Write<RuleBinaryOperations.Add>(index, amounts, ruleFailures, gates, rows, failures);
            }
        }
    }

    /// <summary>What a set does to a row: the rule's result, whatever the row held, which never fails.</summary>
    private readonly struct Replace : IRuleCheckedBinaryOperation
    {
        public static RuleFailureKind Apply(long left, long right, out long result)
        {
            result = right;
            return RuleFailureKind.None;
        }
    }
}
