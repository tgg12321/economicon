// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;

namespace Economicon.Sim;

/// <summary>
/// What an inspector view writes its rows into: a label and a value for each, in the order the view writes
/// them. A view is asked for its rows between two ticks, where anything may read a store, and only the rows
/// of the page the asker wants are kept - so a view writes every row it has and what is held is bounded by
/// the page whatever the view does.
/// </summary>
/// <remarks>
/// Nothing here draws or knows of a screen: a view's rows go out as the JSON of a state query, which the
/// tools, <c>econ inspect</c> and the control API all read, so what a panel shows and what an agent reads
/// can never disagree (.claude/rules/visibility.md). Both parts of a row are taken as spans, so a view that
/// formats a number into a buffer of its own allocates nothing to write one.
/// </remarks>
public sealed class InspectorRows
{
    /// <summary>
    /// The most rows one view may write. A view lists what a developer reads at a glance, not a store - a
    /// store of any size is read by its own query, a page at a time - so a view that writes past this is a
    /// runaway loop in whoever wrote it, and its answer is refused naming the bound.
    /// </summary>
    public const int MostRowsAViewMayWrite = 4096;

    private readonly int _from;
    private readonly int _size;

    // The page's rows as the characters of their labels and values one after another, with where each row's
    // label begins and how long its two parts are. A page holds a few rows, so one buffer grown to the
    // longest page a world answered is the whole of what this costs.
    private readonly List<char> _text = [];
    private readonly List<int> _begins = [];
    private readonly List<int> _labelLengths = [];
    private readonly List<int> _valueLengths = [];

    internal InspectorRows(int from, int size)
    {
        _from = from;
        _size = size;
    }

    /// <summary>How many rows the view wrote in all, which is the answer's total.</summary>
    internal int Count { get; private set; }

    /// <summary>How many of them the page holds.</summary>
    internal int Held => _begins.Count;

    /// <summary>
    /// Adds one row: what it is called and what it holds, both as the view's own text. Rows outside the page
    /// the asker wants are counted and not kept.
    /// </summary>
    /// <param name="label">What the row is called, which is what a reader looks for it by.</param>
    /// <param name="value">What it holds, as the view prints it.</param>
    /// <exception cref="InvalidOperationException">
    /// The view has written <see cref="MostRowsAViewMayWrite"/> rows already.
    /// </exception>
    public void Add(ReadOnlySpan<char> label, ReadOnlySpan<char> value)
    {
        if (Count == MostRowsAViewMayWrite)
        {
            throw new InvalidOperationException(
                FormattableString.Invariant(
                    $"It has written the {MostRowsAViewMayWrite} rows a view may write and is writing more."));
        }

        var at = Count++;
        if (at < _from || at >= _from + _size)
        {
            return;
        }

        _begins.Add(_text.Count);
        _text.AddRange(label);
        _text.AddRange(value);
        _labelLengths.Add(label.Length);
        _valueLengths.Add(value.Length);
    }

    /// <summary>The label of the page's <paramref name="held"/>th row, from 0.</summary>
    internal ReadOnlySpan<char> LabelAt(int held) =>
        CollectionsMarshal.AsSpan(_text).Slice(_begins[held], _labelLengths[held]);

    /// <summary>The value of the page's <paramref name="held"/>th row, from 0.</summary>
    internal ReadOnlySpan<char> ValueAt(int held) =>
        CollectionsMarshal.AsSpan(_text).Slice(_begins[held] + _labelLengths[held], _valueLengths[held]);
}
