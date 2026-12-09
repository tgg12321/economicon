// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using Economicon.Content;

namespace Economicon.Cli;

/// <summary>
/// One of <see cref="RuleSamples"/>: a rule's text, the type its result must have, and the rows to evaluate
/// it over, as one column for each value of <see cref="RuleSamples.Catalogue"/>.
/// </summary>
public sealed record RuleSample(string Text, RuleValueType Type, ImmutableArray<ImmutableArray<long>> Columns)
{
    public int Rows => Columns[0].Length;
}