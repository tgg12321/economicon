// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Sim;

/// <summary>
/// The differences one answer carries: those of the page it was asked for, and how many there are in all.
/// A comparison counts every difference it finds and keeps only the page's, so an answer stays bounded
/// however far apart the two states are (visibility rule, "Output is bounded").
/// </summary>
public sealed class StateDifferences
{
    private readonly StateDifference[] _page;
    private int _kept;

    private StateDifferences(StatePage page)
    {
        _page = new StateDifference[page.Size];
        From = page.From;
    }

    /// <summary>The difference the page starts at, counted over every difference found.</summary>
    public int From { get; }

    /// <summary>How many differences the two states have in all, the page's and the rest.</summary>
    public int Total { get; private set; }

    /// <summary>How many differences this page holds.</summary>
    public int Count => _kept;

    /// <summary>
    /// The difference the next page starts at, or null when this page reached the last one.
    /// </summary>
    public int? Next => From + _kept < Total ? From + _kept : null;

    /// <summary>The page's <paramref name="index"/>th difference, counted from the start of the page.</summary>
    public StateDifference this[int index] => index < _kept
        ? _page[index]
        : throw new ArgumentOutOfRangeException(
            nameof(index),
            index,
            FormattableString.Invariant($"This page holds {_kept} differences."));

    /// <summary>An empty answer that will keep the differences of <paramref name="page"/>.</summary>
    public static StateDifferences On(StatePage page) => new(page);

    /// <summary>
    /// Counts one difference, and keeps it when it falls in the page. Differences are counted in the order a
    /// comparison finds them, which is the order the page is cut from.
    /// </summary>
    public void Add(in StateDifference difference)
    {
        if (Total >= From && _kept < _page.Length)
        {
            _page[_kept++] = difference;
        }

        Total++;
    }
}
