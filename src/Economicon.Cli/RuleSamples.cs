// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using System.Globalization;
using Economicon.Content;

namespace Economicon.Cli;

/// <summary>
/// The fixed set of generated rules the engine proves its rule arithmetic on: each a rule's text with rows of
/// values to evaluate it over, the same on every machine. The first samples apply each operator and function
/// to values at the ends of their ranges; the rest are rules written from the grammar. Synthetic, with no
/// game meaning. Public so the tests and a published binary can both evaluate the same set.
/// </summary>
public static class RuleSamples
{
    /// <summary>How many samples there are: <see cref="Create"/> takes 0 to one less.</summary>
    public const int Count = 10_000;

    /// <summary>Where a fingerprint over the samples starts (FNV-1a's 64-bit offset basis).</summary>
    public const ulong FingerprintStart = 0xCBF2_9CE4_8422_2325;

    private const ulong FingerprintPrime = 0x0000_0100_0000_01B3;

    private const int RowsOfAnEdgeSample = 64;
    private const int RowsOfAWrittenSample = 8;

    // Operations nested this deep at most: a written rule is a few to a few dozen steps.
    private const int DeepestWrittenRule = 4;

    private const RuleValueType Fixed = RuleValueType.Fixed64;
    private const RuleValueType Whole = RuleValueType.Whole;
    private const RuleValueType Bool = RuleValueType.Bool;

    private const long FixedOne = 1L << 32;

    // The ends of each range, the values next to them and the values around zero. With eight of each, the 64
    // rows of an edge sample give an operation every pair of them, so a result that just fits and one a step
    // past the range are both there, and so is every zero divisor.
    private static readonly ImmutableArray<long> FixedEdges =
        [long.MinValue, long.MinValue + 1, -1, 0, 1, FixedOne, long.MaxValue - 1, long.MaxValue];

    private static readonly ImmutableArray<long> WholeEdges =
        [long.MinValue, long.MinValue + 1, -1, 0, 1, 2, long.MaxValue - 1, long.MaxValue];

    private static readonly ImmutableArray<string> WholeLiterals =
        ["0", "1", "2", "-1", "3", "10", "-7", "9223372036854775807", "-9223372036854775808"];

    private static readonly ImmutableArray<string> Orderings = ["<", "<=", ">", ">=", "==", "!="];

    private static readonly ImmutableArray<(string Text, RuleValueType Type)> EdgeRules =
    [
        ("f0 + f1", Fixed), ("f0 - f1", Fixed), ("f0 * f1", Fixed), ("f0 / f1", Fixed), ("f0 // f1", Fixed),
        ("-f0", Fixed), ("abs(f0)", Fixed), ("sign(f0)", Whole), ("min(f0, f1)", Fixed), ("max(f0, f1)", Fixed),
        ("clamp(f0, f1, f2)", Fixed), ("floor(f0)", Whole), ("ceiling(f0)", Whole), ("round(f0)", Whole),
        ("truncate(f0)", Whole), ("sqrt(f0)", Fixed), ("exp(f0)", Fixed), ("log(f0)", Fixed), ("pow(f0, f1)", Fixed),
        ("f0 < f1", Bool), ("f0 <= f1", Bool), ("f0 > f1", Bool), ("f0 >= f1", Bool), ("f0 == f1", Bool), ("f0 != f1", Bool),
        ("w0 + w1", Whole), ("w0 - w1", Whole), ("w0 * w1", Whole), ("w0 / w1", Fixed), ("w0 // w1", Whole),
        ("-w0", Whole), ("abs(w0)", Whole), ("sign(w0)", Whole), ("min(w0, w1)", Whole), ("max(w0, w1)", Whole), ("clamp(w0, w1, w2)", Whole),
        ("w0 < w1", Bool), ("w0 <= w1", Bool), ("w0 > w1", Bool), ("w0 >= w1", Bool), ("w0 == w1", Bool), ("w0 != w1", Bool),
        ("b0 and b1", Bool), ("b0 or b1", Bool), ("not b0", Bool), ("b0 == b1", Bool), ("b0 != b1", Bool),

        // A side that stopping early does not always reach, and that fails for some of the rows it skips.
        ("w1 == 0 or w0 // w1 > 0", Bool), ("w1 != 0 and w0 / w1 > f0", Bool), ("b0 or f0 * f1 > f2", Bool),
        ("b0 and (b1 or w0 + w1 > 0)", Bool), ("f1 > f0 or clamp(f2, f0, f1) == f2", Bool),
    ];

    /// <summary>The values the samples' rules name: four <c>Fixed64</c>, four <c>long</c> and two <c>bool</c>.</summary>
    public static RuleValueCatalogue Catalogue { get; } = new(
    [
        Readable("f0", Fixed), Readable("f1", Fixed), Readable("f2", Fixed), Readable("f3", Fixed),
        Readable("w0", Whole), Readable("w1", Whole), Readable("w2", Whole), Readable("w3", Whole),
        Readable("b0", Bool), Readable("b1", Bool),
    ]);

    /// <summary>The sample of one number; the same number always gives the same sample.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The number is not 0 to one less than <see cref="Count"/>.</exception>
    public static RuleSample Create(int number)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(number);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(number, Count);

        if (number < EdgeRules.Length)
        {
            return new RuleSample(EdgeRules[number].Text, EdgeRules[number].Type, [.. Catalogue.Values.Select(EdgeColumn)]);
        }

        var draws = new Draws((ulong)number);
        var type = draws.Below(4) switch { 0 => Fixed, 1 => Whole, _ => Bool };
        var text = Written(type, DeepestWrittenRule, ref draws);

        // Every value of a row is drawn before the next row's, in the catalogue's order.
        var columns = Catalogue.Values.Select(_ => new long[RowsOfAWrittenSample]).ToArray();
        for (var row = 0; row < RowsOfAWrittenSample; row++)
        {
            for (var value = 0; value < columns.Length; value++)
            {
                columns[value][row] = Drawn(Catalogue.Values[value].Type, ref draws);
            }
        }

        return new RuleSample(text, type, [.. columns.Select(column => column.ToImmutableArray())]);
    }

    /// <summary>
    /// A fingerprint with one more row's outcome folded in: why the row failed as the number of its
    /// <see cref="RuleFailureKind"/>, 0 for a row that did not, and then its result, 0 for a row that failed
    /// (FNV-1a's step over two words).
    /// </summary>
    public static ulong Fold(ulong fingerprint, int failure, long result) =>
        unchecked((((fingerprint ^ (uint)failure) * FingerprintPrime) ^ (ulong)result) * FingerprintPrime);

    private static RuleValue Readable(string name, RuleValueType type) => new(name, type) { Readable = true };

    // Across the 64 rows the first value of a type takes each edge in turn, the second holds one edge for
    // eight rows, and the others take them in orders of their own, so two operands meet in every pair.
    private static ImmutableArray<long> EdgeColumn(RuleValue value, int number)
    {
        var column = new long[RowsOfAnEdgeSample];
        var place = number % 4;
        for (var row = 0; row < column.Length; row++)
        {
            var edge = place switch
            {
                0 => row % 8,
                1 => row / 8,
                2 => ((row % 8 * 3) + (row / 8 * 5)) % 8,
                _ => ((row % 8 * 5) + (row / 8 * 3) + 1) % 8,
            };
            column[row] = value.Type switch
            {
                Fixed => FixedEdges[edge],
                Whole => WholeEdges[edge],
                _ => place == 0 ? row & 1 : (row >> 1) & 1,
            };
        }

        return [.. column];
    }

    // Mostly values an operation accepts, so that deep rules still give results; one in eight is an edge.
    private static long Drawn(RuleValueType type, ref Draws draws)
    {
        var bits = (long)draws.Next();
        var kind = draws.Below(8);
        return type switch
        {
            // A high bit: the lowest bits of this generator's steps repeat after a few draws.
            Bool => (bits >> 40) & 1,
            Fixed when kind == 0 => FixedEdges[draws.Below(FixedEdges.Length)],
            Fixed when kind < 3 => bits >> 40,
            Fixed => bits >> 26,
            _ when kind == 0 => WholeEdges[draws.Below(WholeEdges.Length)],
            _ when kind < 3 => bits >> 32,
            _ => (long)(((ulong)bits >> 33) % 41) - 20,
        };
    }

    // Every operand that is itself an operation is written in parentheses, so the text groups as it was drawn.
    private static string Written(RuleValueType type, int depth, ref Draws draws)
    {
        if (depth == 0 || draws.Below(4) == 0)
        {
            return Leaf(type, ref draws);
        }

        return type switch
        {
            Fixed => WrittenFixed(depth - 1, ref draws),
            Whole => WrittenWhole(depth - 1, ref draws),
            _ => WrittenBool(depth - 1, ref draws),
        };
    }

    private static string Leaf(RuleValueType type, ref Draws draws)
    {
        var which = draws.Below(4);
        return type switch
        {
            // No Fixed64 literal yet: a rule with one cannot be compiled until the engine converts it exactly.
            Fixed => Invariant($"f{which}"),
            Whole => draws.Below(3) == 0 ? WholeLiterals[draws.Below(WholeLiterals.Length)] : Invariant($"w{which}"),
            _ => which switch { 0 => "true", 1 => "false", _ => Invariant($"b{which - 2}") },
        };
    }

    private static string WrittenFixed(int depth, ref Draws draws)
    {
        var form = draws.Below(15);
        if (form == 14)
        {
            // '/' between two longs, which gives a Fixed64.
            return $"({Written(Whole, depth, ref draws)} / {Written(Whole, depth, ref draws)})";
        }

        var a = Written(Fixed, depth, ref draws);
        if (form is 4 or 5 or 6 or 7 or 8)
        {
            return form switch
            {
                4 => $"-({a})",
                5 => $"abs({a})",
                6 => $"sqrt({a})",
                7 => $"exp({a})",
                _ => $"log({a})",
            };
        }

        var b = Written(Fixed, depth, ref draws);
        return form switch
        {
            0 => $"({a} + {b})",
            1 => $"({a} - {b})",
            2 => $"({a} * {b})",
            3 => $"({a} / {b})",
            9 => $"min({a}, {b})",
            10 => $"max({a}, {b})",
            11 => $"pow({a}, {b})",
            13 => $"({a} // {b})",
            _ => $"clamp({a}, {b}, {Written(Fixed, depth, ref draws)})",
        };
    }

    private static string WrittenWhole(int depth, ref Draws draws)
    {
        var form = draws.Below(15);
        if (form >= 10)
        {
            var from = Written(Fixed, depth, ref draws);
            return form switch
            {
                10 => $"sign({from})",
                11 => $"floor({from})",
                12 => $"ceiling({from})",
                13 => $"round({from})",
                _ => $"truncate({from})",
            };
        }

        var a = Written(Whole, depth, ref draws);
        if (form is 4 or 5 or 6)
        {
            return form switch { 4 => $"-({a})", 5 => $"abs({a})", _ => $"sign({a})" };
        }

        var b = Written(Whole, depth, ref draws);
        return form switch
        {
            0 => $"({a} + {b})",
            1 => $"({a} - {b})",
            2 => $"({a} * {b})",
            3 => $"({a} // {b})",
            7 => $"min({a}, {b})",
            8 => $"max({a}, {b})",
            _ => $"clamp({a}, {b}, {Written(Whole, depth, ref draws)})",
        };
    }

    // 'and' and 'or' are half of the forms: their right sides are where a failure may or may not count.
    private static string WrittenBool(int depth, ref Draws draws)
    {
        var form = draws.Below(10);
        if (form == 0)
        {
            return $"(not {Written(Bool, depth, ref draws)})";
        }

        var operands = form switch { 1 or 2 => Fixed, 3 or 4 => Whole, _ => Bool };
        var a = Written(operands, depth, ref draws);
        var b = Written(operands, depth, ref draws);
        return form switch
        {
            < 5 => $"({a} {Orderings[draws.Below(Orderings.Length)]} {b})",
            5 => $"({a} {(draws.Below(2) == 0 ? "==" : "!=")} {b})",
            6 or 7 => $"({a} and {b})",
            _ => $"({a} or {b})",
        };
    }

    private static string Invariant(FormattableString text) => text.ToString(CultureInfo.InvariantCulture);

    /// <summary>
    /// The samples' own sequence of draws, written out here so every machine draws the same: the generator
    /// the engine's benchmark loads use, seeded by the sample's number, its high bits taken.
    /// </summary>
    private struct Draws
    {
        private ulong _state;

        // Two steps before the first draw, so neighbouring numbers do not start with neighbouring states.
        public Draws(ulong seed) => _state = LoadGenerator.Next(LoadGenerator.Next(seed));

        public ulong Next()
        {
            _state = LoadGenerator.Next(_state);
            return _state;
        }

        public int Below(int count) => (int)((Next() >> 33) % (ulong)count);
    }
}
