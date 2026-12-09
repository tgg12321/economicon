// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using System.Globalization;

namespace Economicon.Content;

/// <summary>
/// A formula or a condition compiled to a flat list of steps. It never changes, so one compiled rule may be
/// evaluated from many threads at once, each with a scratch buffer of its own.
/// </summary>
public sealed class CompiledRule
{
    // Each step runs over this many rows before the next step starts, so a step is dispatched once a batch
    // and its work is a plain loop over arrays. Measured: 64 to 1024 rows are within 20 % of each other and
    // one row at a time is 12 to 30 times slower (work/m3-rules-compile/progress.md, T2).
    internal const int RowsPerBatch = 256;

    internal CompiledRule(
        RuleValueType type,
        ImmutableArray<RuleStep> steps,
        ImmutableArray<long> constants,
        ImmutableArray<RuleValue> values,
        ImmutableArray<int> valueNumbers,
        int resultSlots,
        int guardSlots)
    {
        Type = type;
        Steps = steps;
        Constants = constants;
        Values = values;
        ValueNumbers = valueNumbers;
        ResultSlots = resultSlots;
        GuardSlots = guardSlots;
    }

    /// <summary>The type of the rule's result.</summary>
    public RuleValueType Type { get; }

    /// <summary>How many elements the scratch buffer handed to <see cref="Evaluate"/> must hold.</summary>
    public int ScratchLength => (Constants.Length + ResultSlots + GuardSlots) * RowsPerBatch;

    internal ImmutableArray<RuleStep> Steps { get; }

    /// <summary>The numbers the rule writes, each once: slots 0 to their count.</summary>
    internal ImmutableArray<long> Constants { get; }

    /// <summary>The values the rule names, each once: the slots after the constants.</summary>
    internal ImmutableArray<RuleValue> Values { get; }

    /// <summary>The place of each of <see cref="Values"/> in the catalogue, which is what the value access is asked for.</summary>
    internal ImmutableArray<int> ValueNumbers { get; }

    /// <summary>How many intermediate results are alive at once: the slots after the values.</summary>
    internal int ResultSlots { get; }

    /// <summary>How deep the rule nests sides of <c>and</c> and <c>or</c> that can fail.</summary>
    internal int GuardSlots { get; }

    /// <summary>
    /// Evaluates the rule for <paramref name="count"/> rows from <paramref name="firstRow"/>, reading the
    /// values it names through <paramref name="values"/>. Allocates nothing.
    /// </summary>
    /// <param name="values">Where the rule's values are read; it is asked for the same rows.</param>
    /// <param name="firstRow">The first row, as <paramref name="values"/> numbers its rows.</param>
    /// <param name="count">How many rows to evaluate.</param>
    /// <param name="scratch">
    /// Working space of at least <see cref="ScratchLength"/> elements. What it held before does not matter,
    /// and it may be shared between rules, but not between threads.
    /// </param>
    /// <param name="results">
    /// Gets a result a row: a <c>Fixed64</c> as its raw steps, a <c>long</c> as itself, a <c>bool</c> as 0 or 1.
    /// </param>
    /// <param name="failures">Gets 0 for every row whose result stands.</param>
    /// <exception cref="ArgumentException">A buffer is too short for the run.</exception>
    public void Evaluate<TValues>(
        ref TValues values, int firstRow, int count, Span<long> scratch, Span<long> results, Span<int> failures)
        where TValues : IRuleValues
    {
        ArgumentOutOfRangeException.ThrowIfNegative(count);
        RefuseABufferTooShort(scratch.Length, ScratchLength, nameof(scratch));
        RefuseABufferTooShort(results.Length, count, nameof(results));
        RefuseABufferTooShort(failures.Length, count, nameof(failures));

        failures[..count].Clear();
        var constantRows = count < RowsPerBatch ? count : RowsPerBatch;
        for (var constant = 0; constant < Constants.Length; constant++)
        {
            scratch.Slice(constant * RowsPerBatch, constantRows).Fill(Constants[constant]);
        }

        for (var done = 0; done < count; done += RowsPerBatch)
        {
            var rows = count - done < RowsPerBatch ? count - done : RowsPerBatch;
            new RuleBatch<TValues>(this, ref values, firstRow + done, scratch, results.Slice(done, rows)).Run();
        }
    }

    /// <summary>A slot as the printed form names it: <c>c</c> for a constant, <c>v</c> for a value, <c>r</c> for a result.</summary>
    internal string NameOf(int slot)
    {
        if (slot < Constants.Length)
        {
            return string.Create(CultureInfo.InvariantCulture, $"c{slot}");
        }

        var value = slot - Constants.Length;
        return value < Values.Length
            ? string.Create(CultureInfo.InvariantCulture, $"v{value}")
            : string.Create(CultureInfo.InvariantCulture, $"r{value - Values.Length}");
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
}
