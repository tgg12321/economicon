// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using System.Globalization;

namespace Economicon.Content;

/// <summary>
/// Every modifier the loaded content carries for one registered value, in the order they are combined:
/// <c>(base + every add) × every multiply</c>, each kind in the order its pack, file and line were loaded in
/// (docs/formats/modifiers.md). A modifier never changes once the load is done and the order is fixed by the
/// load, so the same rows give the same result on every machine, however many threads combine them.
/// </summary>
public sealed class ValueModifiers
{
    // The kinds as the printed form writes them, made once: naming a failure allocates nothing.
    private static readonly ImmutableArray<string> KindNames = [.. Enum.GetNames<RuleModifierKind>()];

    internal ValueModifiers(RuleValue value, ImmutableArray<DefModifier> inOrder, int adds)
    {
        Value = value;
        InOrder = inOrder;
        Adds = adds;
    }

    /// <summary>The registered value these modifiers change.</summary>
    public RuleValue Value { get; }

    /// <summary>
    /// The modifiers in the order combining takes them: the <see cref="Adds"/> adds first, then the
    /// multiplies, each kind in the order it was loaded in.
    /// </summary>
    public ImmutableArray<DefModifier> InOrder { get; }

    /// <summary>How many of <see cref="InOrder"/> are adds: the rest multiply.</summary>
    public int Adds { get; }

    /// <summary>
    /// Combines the modifiers onto <paramref name="baseValues"/> for <paramref name="count"/> rows from
    /// <paramref name="firstRow"/>, reading the values the modifiers' rules name through
    /// <paramref name="values"/>. Allocates nothing and throws nothing for what a row holds: a row whose
    /// amount has no result, or whose value the amount cannot be applied to, keeps the value it had when
    /// that modifier was reached, is reported in <paramref name="failures"/> and is left alone by every
    /// modifier after it. The other rows are not affected.
    /// </summary>
    /// <param name="values">Where the modifiers' rules read their values; asked for the same rows.</param>
    /// <param name="firstRow">The first row, as <paramref name="values"/> numbers its rows.</param>
    /// <param name="count">How many rows to combine.</param>
    /// <param name="baseValues">
    /// The value each row carries before any modifier: a <c>Fixed64</c> as its raw steps, a <c>long</c> as
    /// itself.
    /// </param>
    /// <param name="scratch">Working space made for these modifiers, which no other thread is using.</param>
    /// <param name="results">Gets the combined value a row, in the same form as <paramref name="baseValues"/>.</param>
    /// <param name="failures">
    /// Gets the default for every row whose result stands, and for an abandoned row the modifier that could
    /// not be applied to it, which <see cref="FailureOf"/> reads.
    /// </param>
    /// <exception cref="ArgumentException">A buffer is too short, or the space is for other modifiers.</exception>
    public void Combine<TValues>(
        ref TValues values,
        int firstRow,
        int count,
        ReadOnlySpan<long> baseValues,
        ModifierScratch scratch,
        Span<long> results,
        Span<ModifierFailure> failures)
        where TValues : IRuleValues
    {
        ArgumentOutOfRangeException.ThrowIfNegative(count);
        ArgumentNullException.ThrowIfNull(scratch);
        if (!ReferenceEquals(scratch.Modifiers, this))
        {
            throw new ArgumentException("The working space was made for the modifiers of another value.", nameof(scratch));
        }

        RefuseABufferTooShort(baseValues.Length, count, nameof(baseValues));
        RefuseABufferTooShort(results.Length, count, nameof(results));
        RefuseABufferTooShort(failures.Length, count, nameof(failures));

        baseValues[..count].CopyTo(results);
        failures[..count].Clear();
        for (var done = 0; done < count; done += CompiledRule.RowsPerBatch)
        {
            var rows = count - done < CompiledRule.RowsPerBatch ? count - done : CompiledRule.RowsPerBatch;
            CombineOneBatch(ref values, firstRow + done, rows, scratch, results.Slice(done, rows), failures.Slice(done, rows));
        }
    }

    /// <summary>
    /// What an abandoned row's <see cref="ModifierFailure"/> says: what went wrong, the operation it went
    /// wrong in, and where that operation is written. Allocates nothing.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The failure is not one these modifiers report.</exception>
    public RuleFailure FailureOf(ModifierFailure failure)
    {
        if (failure.Modifier < 1 || failure.Modifier > InOrder.Length)
        {
            throw new ArgumentOutOfRangeException(
                nameof(failure),
                failure,
                "The failure is not one these modifiers report: the default is a row whose result stands.");
        }

        var modifier = InOrder[failure.Modifier - 1].Modifier;
        if (failure.InCondition)
        {
            return modifier.When!.FailureOf(failure.Code);
        }

        return failure.Code != 0
            ? modifier.Value.FailureOf(failure.Code)
            : new RuleFailure(RuleFailureKind.Overflow, KindNames[(int)modifier.Kind], InOrder[failure.Modifier - 1].Where);
    }

    /// <summary>
    /// The modifiers of every value the load carries any for, by the value's name. Built once, when the load
    /// is done: a modifier's place in the order is the place its pack, file and line give it.
    /// </summary>
    internal static Dictionary<string, ValueModifiers> ByValue(ImmutableArray<DefModifier> modifiers)
    {
        var names = new List<string>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var modifier in modifiers)
        {
            if (seen.Add(modifier.Modifier.Target.Name))
            {
                names.Add(modifier.Modifier.Target.Name);
            }
        }

        // The names are walked in the order they were loaded in, never a set's or a dictionary's order, so
        // nothing here depends on what a hash gives (the determinism rule).
        var byValue = new Dictionary<string, ValueModifiers>(names.Count, StringComparer.Ordinal);
        foreach (var name in names)
        {
            var ofValue = ImmutableArray.CreateBuilder<DefModifier>();
            Take(modifiers, name, RuleModifierKind.Add, ofValue);
            var adds = ofValue.Count;
            Take(modifiers, name, RuleModifierKind.Multiply, ofValue);
            byValue[name] = new ValueModifiers(ofValue[0].Modifier.Target, ofValue.DrainToImmutable(), adds);
        }

        return byValue;
    }

    /// <summary>The modifiers of one value with none of them: what a value nothing modifies carries.</summary>
    internal static ValueModifiers None(RuleValue value) => new(value, [], 0);

    private static void Take(
        ImmutableArray<DefModifier> modifiers,
        string name,
        RuleModifierKind kind,
        ImmutableArray<DefModifier>.Builder taken)
    {
        foreach (var modifier in modifiers)
        {
            if (modifier.Modifier.Kind == kind && string.Equals(modifier.Modifier.Target.Name, name, StringComparison.Ordinal))
            {
                taken.Add(modifier);
            }
        }
    }

    private static void RefuseABufferTooShort(int length, int needed, string parameter)
    {
        if (length < needed)
        {
            throw new ArgumentException(
                string.Create(CultureInfo.InvariantCulture, $"The buffer holds {length} elements and the run needs {needed}."),
                parameter);
        }
    }

    // Each modifier's amount is evaluated for the whole batch and folded into the results before the next
    // one is: one dispatch a modifier a batch, and the fold is a plain loop over two arrays.
    private void CombineOneBatch<TValues>(
        ref TValues values,
        int firstRow,
        int rows,
        ModifierScratch scratch,
        Span<long> results,
        Span<ModifierFailure> failures)
        where TValues : IRuleValues
    {
        var amounts = scratch.Amounts.AsSpan(0, rows);
        var ruleFailures = scratch.RuleFailures.AsSpan(0, rows);
        for (var index = 0; index < InOrder.Length; index++)
        {
            var modifier = InOrder[index].Modifier;

            // No condition leaves the gate empty, which every row passes; a gate no row passes leaves the
            // amount unevaluated, so an amount with no result on a rejected row abandons nothing.
            var gates = ReadOnlySpan<long>.Empty;
            if (modifier.When is { } when)
            {
                gates = Gate(index, when, ref values, firstRow, rows, scratch, failures);
                if (!gates.ContainsAnyExcept(0L))
                {
                    continue;
                }
            }

            modifier.Value.Evaluate(ref values, firstRow, rows, scratch.Rule, amounts, ruleFailures);
            if (index < Adds)
            {
                // Adding the raw steps of two Fixed64 values adds the values, so one operation serves both
                // types (RuleBinaryOperations.Add).
                Fold<RuleBinaryOperations.Add>(index, amounts, ruleFailures, gates, results, failures);
            }
            else if (Value.Type == RuleValueType.Fixed64)
            {
                Fold<RuleBinaryOperations.MultiplyFixed>(index, amounts, ruleFailures, gates, results, failures);
            }
            else
            {
                Fold<RuleBinaryOperations.MultiplyLong>(index, amounts, ruleFailures, gates, results, failures);
            }
        }
    }

    /// <summary>
    /// Whether one modifier's condition holds on each row of a batch, with 0 for a row the condition rejects
    /// and for one it abandoned. A row whose condition could not be evaluated is reported in
    /// <paramref name="failures"/> against the condition, which no later modifier then touches.
    /// </summary>
    private static ReadOnlySpan<long> Gate<TValues>(
        int index,
        CompiledRule when,
        scoped ref TValues values,
        int firstRow,
        int rows,
        ModifierScratch scratch,
        Span<ModifierFailure> failures)
        where TValues : IRuleValues
    {
        var gates = scratch.Gates.AsSpan(0, rows);
        var gateFailures = scratch.GateFailures.AsSpan(0, rows);
        when.Evaluate(ref values, firstRow, rows, scratch.Rule, gates, gateFailures);
        for (var row = 0; row < rows; row++)
        {
            if (failures[row].Modifier != 0)
            {
                gates[row] = 0;
            }
            else if (gateFailures[row] != 0)
            {
                gates[row] = 0;
                failures[row] = new ModifierFailure(index + 1, gateFailures[row], InCondition: true);
            }
        }

        return gates;
    }

    private static void Fold<TOperation>(
        int index,
        ReadOnlySpan<long> amounts,
        ReadOnlySpan<int> ruleFailures,
        ReadOnlySpan<long> gates,
        Span<long> results,
        Span<ModifierFailure> failures)
        where TOperation : IRuleCheckedBinaryOperation
    {
        // Read once, not per row: with the emptiness test inside the loop the modifier-load scenario measured
        // 2.61 ms a tick against 2.47 ms before gating existed, and 2.50 ms with it hoisted out (progress.md,
        // T4). Every modifier of that scenario is ungated, so the whole difference is this one test.
        var gated = !gates.IsEmpty;
        for (var row = 0; row < amounts.Length; row++)
        {
            if (failures[row].Modifier != 0 || (gated && gates[row] == 0))
            {
                continue;
            }

            if (ruleFailures[row] != 0)
            {
                failures[row] = new ModifierFailure(index + 1, ruleFailures[row], InCondition: false);
            }
            else if (TOperation.Apply(results[row], amounts[row], out var combined) == RuleFailureKind.None)
            {
                results[row] = combined;
            }
            else
            {
                failures[row] = new ModifierFailure(index + 1, 0, InCondition: false);
            }
        }
    }
}
