// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Content.Tests;

/// <summary>
/// The value access a system would bind to its stores, filled by hand: a column of 64-bit values for each
/// value of a catalogue, one element a row. Synthetic values with no game meaning.
/// </summary>
internal struct SampleRows : IRuleValues
{
    /// <summary>
    /// Values every operator and function accepts on every row: <c>fb</c> is above zero, <c>fc</c> is small
    /// and never above <c>fb</c>, <c>wb</c> is never zero and never above 100.
    /// </summary>
    public static readonly RuleValueCatalogue Catalogue = new(
    [
        new RuleValue("fa", RuleValueType.Fixed64) { Readable = true },
        new RuleValue("fb", RuleValueType.Fixed64) { Readable = true },
        new RuleValue("fc", RuleValueType.Fixed64) { Readable = true },
        new RuleValue("wa", RuleValueType.Whole) { Readable = true },
        new RuleValue("wb", RuleValueType.Whole) { Readable = true },
        new RuleValue("pa", RuleValueType.Bool) { Readable = true },
        new RuleValue("pb", RuleValueType.Bool) { Readable = true },
    ]);

    public const int Count = 6;

    private const long One = 1L << 32;

    // -37.25, 0, 0.5, 12.125, one step below zero, 1000.75.
    private static readonly long[] FaRaws = [(-37 * One) - (One / 4), 0, One / 2, (12 * One) + (One / 8), -1, (1000 * One) + (3 * One / 4)];

    // 0.25, 1, 2.5, 7, one step above zero, just under 4.
    private static readonly long[] FbRaws = [One / 4, One, 5 * One / 2, 7 * One, 1, (4 * One) - 4096];

    // -3.5, 0, 1, 2.25, -0.75, 3.
    private static readonly long[] FcRaws = [-7 * One / 2, 0, One, 9 * One / 4, -3 * One / 4, 3 * One];

    private static readonly long[] WaValues = [-7, 0, 13, 1_000_000, -123_456_789, 42];
    private static readonly long[] WbValues = [2, -3, 5, 1, -1, 9];
    private static readonly long[] PaValues = [1, 1, 0, 0, 1, 0];
    private static readonly long[] PbValues = [1, 0, 1, 0, 0, 1];

    private readonly long[][] _columns;

    /// <summary>One column for each value of a catalogue, in the catalogue's order.</summary>
    public SampleRows(params long[][] columns) => _columns = columns;

    /// <summary>The rows of <see cref="Catalogue"/>.</summary>
    public static SampleRows OfTheCatalogue => new(FaRaws, FbRaws, FcRaws, WaValues, WbValues, PaValues, PbValues);

    /// <summary>How often a column was asked for.</summary>
    public int ColumnsRead { get; private set; }

    public static Fixed64 Fa(int row) => Fixed64.FromRaw(FaRaws[row]);

    public static Fixed64 Fb(int row) => Fixed64.FromRaw(FbRaws[row]);

    public static Fixed64 Fc(int row) => Fixed64.FromRaw(FcRaws[row]);

    public static long Wa(int row) => WaValues[row];

    public static long Wb(int row) => WbValues[row];

    public static bool Pa(int row) => PaValues[row] != 0;

    public static bool Pb(int row) => PbValues[row] != 0;

    public ReadOnlySpan<long> Column(int value, int firstRow, int count)
    {
        ColumnsRead++;
        return _columns[value].AsSpan(firstRow, count);
    }
}
