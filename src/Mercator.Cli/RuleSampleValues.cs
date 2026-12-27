// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using Mercator.Content;

namespace Mercator.Cli;

/// <summary>Hands a compiled rule the columns of a <see cref="RuleSample"/>, as a system will hand it its stores'.</summary>
public readonly record struct RuleSampleValues(ImmutableArray<ImmutableArray<long>> Columns) : IRuleValues
{
    public ReadOnlySpan<long> Column(int value, int firstRow, int count) => Columns[value].AsSpan(firstRow, count);
}