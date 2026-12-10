// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Content;

/// <summary>
/// Where a compiled rule reads the values it names. Rules are evaluated for a run of rows at a time, so a
/// value is handed over as a column: one 64-bit element a row, a <c>Fixed64</c> as its raw steps, a
/// <c>long</c> as itself and a <c>bool</c> as 0 or 1.
/// </summary>
public interface IRuleValues
{
    /// <summary>
    /// The column of one value for <paramref name="count"/> rows from <paramref name="firstRow"/>.
    /// <paramref name="value"/> is the value's place in <see cref="RuleValueCatalogue.Values"/>. What a row
    /// is belongs to the caller of <see cref="CompiledRule.Evaluate"/>, which passes its rows through.
    /// </summary>
    public ReadOnlySpan<long> Column(int value, int firstRow, int count);
}
