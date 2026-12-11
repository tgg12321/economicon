// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Core.Tests;

/// <summary>
/// The forms that report a failure instead of throwing it, for callers that may fail every tick and may not
/// allocate. Each is held to the form that throws: the same bits wherever that one answers, and false with a
/// result of zero exactly where that one throws.
/// </summary>
public class NonThrowingFormsTests
{
    private const long RawOne = 1L << 32;

    // Enough generated operands to reach every path of each form many times, and few enough that the
    // thousands of exceptions the throwing forms raise on them stay well inside the fast tier.
    private const int SpreadSize = 5_000;

    // Beside the ends of the range: where Exp's answers end (21.49 and -22.87), and two to the 31st, the
    // first power of two a Fixed64 does not hold.
    private static readonly long[] Edges =
    [
        .. Fixed64Reference.Raws,
        2 * RawOne, 21 * RawOne, 22 * RawOne, -22 * RawOne, -23 * RawOne, (31 * RawOne) - 1, 31 * RawOne,
    ];

    public delegate bool NonThrowing(long[] operands, out long result);

    [TestCaseSource(nameof(Forms))]
    public void TryForm_OverTheEdgesAndASpread_AnswersAndFailsExactlyAsTheThrowingFormDoes(
        int operands, Func<long[], long> throwing, NonThrowing nonThrowing)
    {
        var outcome = Compare(operands, throwing, nonThrowing);

        Assert.Multiple(() =>
        {
            Assert.That(outcome.Disagreements, Is.Empty);

            // Operands that only ever answered, or only ever failed, would leave half of the claim untested.
            Assert.That(outcome.Answers, Is.GreaterThan(10), "operands the throwing form answers");
            Assert.That(outcome.Failures, Is.GreaterThan(0), "operands the throwing form throws on");
        });
    }

    private static IEnumerable<TestCaseData> Forms()
    {
        yield return Form(
            "DMath.TryAdd", 2, o => DMath.Add(o[0], o[1]), (long[] o, out long result) => DMath.TryAdd(o[0], o[1], out result));
        yield return Form(
            "DMath.TrySubtract",
            2,
            o => DMath.Subtract(o[0], o[1]),
            (long[] o, out long result) => DMath.TrySubtract(o[0], o[1], out result));
        yield return Form(
            "DMath.TryMultiply",
            2,
            o => DMath.Multiply(o[0], o[1]),
            (long[] o, out long result) => DMath.TryMultiply(o[0], o[1], out result));
        yield return Form(
            "DMath.TryFloorDivide(long)",
            2,
            o => DMath.FloorDivide(o[0], o[1]),
            (long[] o, out long result) => DMath.TryFloorDivide(o[0], o[1], out result));
        yield return Form(
            "DMath.TryFloorDivide(Fixed64)",
            2,
            o => DMath.FloorDivide(Fixed(o[0]), Fixed(o[1])).Raw,
            (long[] o, out long result) => Raw(DMath.TryFloorDivide(Fixed(o[0]), Fixed(o[1]), out var quotient), quotient, out result));
        yield return Form("DMath.TryAbs", 1, o => DMath.Abs(o[0]), (long[] o, out long result) => DMath.TryAbs(o[0], out result));
        yield return Form(
            "DMath.TryClamp",
            3,
            o => DMath.Clamp(o[0], o[1], o[2]),
            (long[] o, out long result) => DMath.TryClamp(o[0], o[1], o[2], out result));
        yield return Form(
            "Fixed64.TryMultiply",
            2,
            o => (Fixed(o[0]) * Fixed(o[1])).Raw,
            (long[] o, out long result) => Raw(Fixed64.TryMultiply(Fixed(o[0]), Fixed(o[1]), out var product), product, out result));
        yield return Form(
            "Fixed64.TryDivide",
            2,
            o => (Fixed(o[0]) / Fixed(o[1])).Raw,
            (long[] o, out long result) => Raw(Fixed64.TryDivide(Fixed(o[0]), Fixed(o[1]), out var quotient), quotient, out result));
        yield return Form(
            "DMath.TrySqrt",
            1,
            o => DMath.Sqrt(Fixed(o[0])).Raw,
            (long[] o, out long result) => Raw(DMath.TrySqrt(Fixed(o[0]), out var root), root, out result));
        yield return Form(
            "DMath.TryExp",
            1,
            o => DMath.Exp(Fixed(o[0])).Raw,
            (long[] o, out long result) => Raw(DMath.TryExp(Fixed(o[0]), out var exponential), exponential, out result));
        yield return Form(
            "DMath.TryLog",
            1,
            o => DMath.Log(Fixed(o[0])).Raw,
            (long[] o, out long result) => Raw(DMath.TryLog(Fixed(o[0]), out var logarithm), logarithm, out result));
        yield return Form(
            "DMath.TryPow",
            2,
            o => DMath.Pow(Fixed(o[0]), Fixed(o[1])).Raw,
            (long[] o, out long result) => Raw(DMath.TryPow(Fixed(o[0]), Fixed(o[1]), out var power), power, out result));
    }

    private static TestCaseData Form(string name, int operands, Func<long[], long> throwing, NonThrowing nonThrowing) =>
        new TestCaseData(operands, throwing, nonThrowing).SetArgDisplayNames(name);

    private static Fixed64 Fixed(long raw) => Fixed64.FromRaw(raw);

    private static bool Raw(bool succeeded, Fixed64 value, out long raw)
    {
        raw = value.Raw;
        return succeeded;
    }

    private static Outcome Compare(int operands, Func<long[], long> throwing, NonThrowing nonThrowing)
    {
        var outcome = new Outcome();
        foreach (var given in EdgesAndASpread(operands))
        {
            long? expected;
            try
            {
                expected = throwing(given);
            }
            catch (Exception failure) when (failure is OverflowException or DivideByZeroException or ArgumentOutOfRangeException)
            {
                expected = null;
            }

            var succeeded = nonThrowing(given, out var result);
            if (succeeded == expected.HasValue && result == (expected ?? 0))
            {
                outcome.Answers += succeeded ? 1 : 0;
                outcome.Failures += succeeded ? 0 : 1;
            }
            else if (outcome.Disagreements.Count < 5)
            {
                // The first few, each with its operands: enough to reproduce.
                outcome.Disagreements.Add(
                    $"({string.Join(", ", given)}): {(succeeded ? "answered" : "failed with")} {result}, and the throwing form "
                    + (expected is null ? "throws" : $"answers {expected}"));
            }
        }

        return outcome;
    }

    // Every way of filling the operands from the edges, then operands drawn at every size from one step to
    // the whole range, so sums, products, quotients and powers both fit and do not.
    private static IEnumerable<long[]> EdgesAndASpread(int operands)
    {
        var edges = operands == 3 ? Fixed64Reference.Raws : Edges;
        var combinations = 1;
        for (var operand = 0; operand < operands; operand++)
        {
            combinations *= edges.Length;
        }

        for (var combination = 0; combination < combinations; combination++)
        {
            var given = new long[operands];
            var rest = combination;
            for (var operand = 0; operand < operands; operand++)
            {
                given[operand] = edges[rest % edges.Length];
                rest /= edges.Length;
            }

            yield return given;
        }

        for (var draw = 0; draw < SpreadSize; draw++)
        {
            var given = new long[operands];
            for (var operand = 0; operand < operands; operand++)
            {
                var bits = Mixed((ulong)((draw * 8) + (operand * 2)));
                var size = (int)(Mixed((ulong)((draw * 8) + (operand * 2) + 1)) >> 58);
                given[operand] = (long)bits >> size;
            }

            yield return given;
        }
    }

    // SplitMix64's mixing rounds over the golden-ratio stride times the counter: integer arithmetic only, so
    // every machine draws the same operands.
    private static ulong Mixed(ulong counter)
    {
        var mixed = unchecked((counter + 1) * 0x9E37_79B9_7F4A_7C15);
        mixed = unchecked((mixed ^ (mixed >> 30)) * 0xBF58_476D_1CE4_E5B9);
        mixed = unchecked((mixed ^ (mixed >> 27)) * 0x94D0_49BB_1331_11EB);

        return mixed ^ (mixed >> 31);
    }

    private sealed class Outcome
    {
        public List<string> Disagreements { get; } = [];

        public int Answers { get; set; }

        public int Failures { get; set; }
    }
}
