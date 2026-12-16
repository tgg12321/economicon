// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;

namespace Economicon.Core;

/// <summary>
/// How much of a world's state one answer may carry: the page size an answer takes when the caller asks for
/// no particular one, and the most rows a caller may ask for at once. Both are the host's to choose - whoever
/// builds the world or runs the engine passes them in, so neither is a constant of the engine
/// (visibility rule, "Output is bounded").
/// </summary>
[StructLayout(LayoutKind.Auto)]
public readonly record struct StateLimits
{
    private StateLimits(int defaultPageSize, int largestPageSize)
    {
        DefaultPageSize = defaultPageSize;
        LargestPageSize = largestPageSize;
    }

    /// <summary>The rows a page holds when the caller names no limit of its own.</summary>
    public int DefaultPageSize { get; }

    /// <summary>The most rows one answer may carry, whatever a caller asks for.</summary>
    public int LargestPageSize { get; }

    /// <summary>The first page of a store at this host's default size: where a walk of every row starts.</summary>
    public StatePage FirstPage => StatePage.Of(this, from: 0, limit: null);

    /// <summary>The limits of a host that pages at <paramref name="defaultPageSize"/> rows.</summary>
    /// <param name="defaultPageSize">The rows a page holds by default, at least one.</param>
    /// <param name="largestPageSize">The most rows one answer may carry, at least <paramref name="defaultPageSize"/>.</param>
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="defaultPageSize"/> is no rows at all, or <paramref name="largestPageSize"/> is below it.
    /// </exception>
    public static StateLimits Of(int defaultPageSize, int largestPageSize)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(defaultPageSize, 1);
        if (largestPageSize < defaultPageSize)
        {
            throw new ArgumentOutOfRangeException(
                nameof(largestPageSize),
                largestPageSize,
                FormattableString.Invariant(
                    $"A read limit of {largestPageSize} rows is below the default page of {defaultPageSize}."));
        }

        return new StateLimits(defaultPageSize, largestPageSize);
    }
}
