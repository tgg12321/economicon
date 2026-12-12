// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;

namespace Economicon.Core;

/// <summary>
/// The page of rows one answer carries: where it starts and how many rows it may hold, already bounded by the
/// host's <see cref="StateLimits"/>. Rows are numbered from 0 upward, and the token that asks for the next
/// page is the row number the next page starts at, which an answer that did not reach the end of the store
/// carries.
/// </summary>
[StructLayout(LayoutKind.Auto)]
public readonly record struct StatePage
{
    private StatePage(int from, int size)
    {
        From = from;
        Size = size;
    }

    /// <summary>The row the page starts at, numbered from 0.</summary>
    public int From { get; }

    /// <summary>The most rows the page holds; the last page of a store holds fewer.</summary>
    public int Size { get; }

    /// <summary>The page a caller asked for, inside the host's limits.</summary>
    /// <param name="limits">The host's default page size and read limit.</param>
    /// <param name="from">The row to start at: 0 for the first page, else the token the last answer carried.</param>
    /// <param name="limit">The rows the caller wants at once, or null for the host's default page size.</param>
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="from"/> is before the first row, <paramref name="limit"/> is no rows at all, or
    /// <paramref name="limit"/> is above the host's read limit.
    /// </exception>
    public static StatePage Of(StateLimits limits, int from, int? limit)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(from);
        if (limit is not { } asked)
        {
            return new StatePage(from, limits.DefaultPageSize);
        }

        ArgumentOutOfRangeException.ThrowIfLessThan(asked, 1, nameof(limit));
        if (asked > limits.LargestPageSize)
        {
            throw new ArgumentOutOfRangeException(
                nameof(limit),
                asked,
                FormattableString.Invariant(
                    $"A limit of {asked} rows is above the {limits.LargestPageSize} this host reads at once."));
        }

        return new StatePage(from, asked);
    }
}
