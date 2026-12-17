// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;

namespace Economicon.Cli;

/// <summary>
/// The rows of the trail's kept-math section: the members of <c>double</c> and <c>float</c> that a simulation
/// assembly may still call, which quality/BannedSymbols.Sim.txt keeps because IEEE 754 fixes their results to
/// the last bit. The trail holds them to that, so the three OS jobs and the native build compare what tier A
/// is allowed to call as well as what the float math library answers (goal.md, *Done when*, **Machines**).
/// </summary>
public static class KeptMathRows
{
    // The trail's inputs read as the numbers they are, the reading the float-math rows take: 2^-32 a step, so
    // the set spans 2^-32 to 2^31 in both signs, every magnitude between, and the zero and the edges.
    private const double AStepOfTheInputs = 1.0 / 4294967296.0;

    // What ScaleB is given, from the low bits of the second input: 11 bits centred on zero reach -1024 to
    // 1023, past the 1024 where a double overflows to infinity and the -1074 where it loses the last bit.
    private const int TheExponentsBits = 2047;

    private const int HalfTheExponents = 1024;

    // The float width takes the exponent eight times smaller, because 128 is where a float overflows: the
    // wider range would answer infinity for most of the set and compare nothing but the sign.
    private const int TheExponentsOfTheNarrowerWidth = 8;

    /// <summary>
    /// One row a width, each folding every member that width keeps. A row of its own for each of the 42
    /// members would be 84 rows of 128 sample lines, most of the trail's 1 MB bound, for results that are one
    /// rounding each; folded, a member whose answer moved on one machine moves that machine's row
    /// (progress.md, T8).
    /// </summary>
    public static TrailRow[] Operations() =>
    [
        new("kept-double", 3, TheDoubleMembers),
        new("kept-single", 3, TheSingleMembers),
    ];

    private static string TheDoubleMembers(long left, long right, long third)
    {
        var value = left * AStepOfTheInputs;
        var other = right * AStepOfTheInputs;
        var bound = third * AStepOfTheInputs;

        var fold = TrailFingerprint.OffsetBasis;
        fold = TheShapeOfTheDouble(fold, value, other, bound);
        fold = TheRoundingOfTheDouble(fold, value, other, ExponentOf(right));
        fold = WhatTheDoubleIs(fold, value);

        return TrailRow.Hex(TheDoubleMadeOf(fold, value, left));
    }

    private static string TheSingleMembers(long left, long right, long third)
    {
        var value = (float)(left * AStepOfTheInputs);
        var other = (float)(right * AStepOfTheInputs);
        var bound = (float)(third * AStepOfTheInputs);

        var fold = TrailFingerprint.OffsetBasis;
        fold = TheShapeOfTheSingle(fold, value, other, bound);
        fold = TheRoundingOfTheSingle(
            fold, value, other, ExponentOf(right) / TheExponentsOfTheNarrowerWidth);
        fold = WhatTheSingleIs(fold, value);

        return TrailRow.Hex(TheSingleMadeOf(fold, value, left));
    }

    private static ulong TheShapeOfTheDouble(ulong fold, double value, double other, double bound)
    {
        fold = Folded(fold, double.Abs(value));

        // The size, not the value: the square root of a negative is the one NaN here, and which NaN a machine
        // answers with is not fixed (FloatMath's SpecialValueTests pin that one instead).
        fold = Folded(fold, double.Sqrt(double.Abs(value)));
        fold = Folded(fold, double.CopySign(value, other));
        fold = Folded(fold, double.Sign(value));
        fold = Folded(fold, double.Clamp(value, double.Min(other, bound), double.Max(other, bound)));
        fold = Folded(fold, double.Min(value, other));
        fold = Folded(fold, double.Max(value, other));
        fold = Folded(fold, double.MinNumber(value, other));
        fold = Folded(fold, double.MaxNumber(value, other));
        fold = Folded(fold, double.MinMagnitude(value, bound));
        fold = Folded(fold, double.MaxMagnitude(value, bound));
        fold = Folded(fold, double.MinMagnitudeNumber(value, bound));

        return Folded(fold, double.MaxMagnitudeNumber(value, bound));
    }

    private static ulong TheShapeOfTheSingle(ulong fold, float value, float other, float bound)
    {
        fold = Folded(fold, float.Abs(value));
        fold = Folded(fold, float.Sqrt(float.Abs(value)));
        fold = Folded(fold, float.CopySign(value, other));
        fold = Folded(fold, float.Sign(value));
        fold = Folded(fold, float.Clamp(value, float.Min(other, bound), float.Max(other, bound)));
        fold = Folded(fold, float.Min(value, other));
        fold = Folded(fold, float.Max(value, other));
        fold = Folded(fold, float.MinNumber(value, other));
        fold = Folded(fold, float.MaxNumber(value, other));
        fold = Folded(fold, float.MinMagnitude(value, bound));
        fold = Folded(fold, float.MaxMagnitude(value, bound));
        fold = Folded(fold, float.MinMagnitudeNumber(value, bound));

        return Folded(fold, float.MaxMagnitudeNumber(value, bound));
    }

    private static ulong TheRoundingOfTheDouble(ulong fold, double value, double other, int exponent)
    {
        fold = Folded(fold, double.Floor(value));
        fold = Folded(fold, double.Ceiling(value));
        fold = Folded(fold, double.Truncate(value));
        fold = Folded(fold, double.Round(value));

        // A divisor of zero is the other NaN this section would reach, so the step stands in for it: what the
        // remainder has to agree on is the rounding of the quotient, which every other divisor asks for.
        fold = Folded(fold, double.Ieee754Remainder(value, other == 0.0 ? AStepOfTheInputs : other));
        fold = Folded(fold, double.ScaleB(value, exponent));
        fold = Folded(fold, double.ILogB(value));
        fold = Folded(fold, double.BitIncrement(value));

        return Folded(fold, double.BitDecrement(value));
    }

    private static ulong TheRoundingOfTheSingle(ulong fold, float value, float other, int exponent)
    {
        fold = Folded(fold, float.Floor(value));
        fold = Folded(fold, float.Ceiling(value));
        fold = Folded(fold, float.Truncate(value));
        fold = Folded(fold, float.Round(value));
        fold = Folded(fold, float.Ieee754Remainder(value, other == 0f ? (float)AStepOfTheInputs : other));
        fold = Folded(fold, float.ScaleB(value, exponent));
        fold = Folded(fold, float.ILogB(value));
        fold = Folded(fold, float.BitIncrement(value));

        return Folded(fold, float.BitDecrement(value));
    }

    private static ulong WhatTheDoubleIs(ulong fold, double value)
    {
        fold = Folded(fold, double.IsFinite(value));
        fold = Folded(fold, double.IsNaN(value));
        fold = Folded(fold, double.IsInfinity(value));
        fold = Folded(fold, double.IsPositiveInfinity(value));
        fold = Folded(fold, double.IsNegativeInfinity(value));
        fold = Folded(fold, double.IsNormal(value));
        fold = Folded(fold, double.IsSubnormal(value));
        fold = Folded(fold, double.IsInteger(value));
        fold = Folded(fold, double.IsEvenInteger(value));
        fold = Folded(fold, double.IsOddInteger(value));
        fold = Folded(fold, double.IsPow2(value));
        fold = Folded(fold, double.IsRealNumber(value));
        fold = Folded(fold, double.IsNegative(value));

        return Folded(fold, double.IsPositive(value));
    }

    private static ulong WhatTheSingleIs(ulong fold, float value)
    {
        fold = Folded(fold, float.IsFinite(value));
        fold = Folded(fold, float.IsNaN(value));
        fold = Folded(fold, float.IsInfinity(value));
        fold = Folded(fold, float.IsPositiveInfinity(value));
        fold = Folded(fold, float.IsNegativeInfinity(value));
        fold = Folded(fold, float.IsNormal(value));
        fold = Folded(fold, float.IsSubnormal(value));
        fold = Folded(fold, float.IsInteger(value));
        fold = Folded(fold, float.IsEvenInteger(value));
        fold = Folded(fold, float.IsOddInteger(value));
        fold = Folded(fold, float.IsPow2(value));
        fold = Folded(fold, float.IsRealNumber(value));
        fold = Folded(fold, float.IsNegative(value));

        return Folded(fold, float.IsPositive(value));
    }

    private static ulong TheDoubleMadeOf(ulong fold, double value, long raw)
    {
        fold = Folded(fold, double.ConvertToInteger<long>(value));
        fold = Folded(fold, double.CreateChecked(raw));
        fold = Folded(fold, double.CreateSaturating(raw));
        fold = Folded(fold, double.CreateTruncating(raw));

        // The text and the number it reads back as: the trail compares the formatting as well, because a
        // machine that wrote one digit differently would read a different number back.
        var text = value.ToString(CultureInfo.InvariantCulture);
        fold = Folded(fold, text);
        fold = Folded(fold, double.Parse(text, CultureInfo.InvariantCulture));
        fold = Folded(fold, double.TryParse(text, CultureInfo.InvariantCulture, out var read));

        return Folded(fold, read);
    }

    private static ulong TheSingleMadeOf(ulong fold, float value, long raw)
    {
        fold = Folded(fold, float.ConvertToInteger<long>(value));
        fold = Folded(fold, float.CreateChecked(raw));
        fold = Folded(fold, float.CreateSaturating(raw));
        fold = Folded(fold, float.CreateTruncating(raw));

        var text = value.ToString(CultureInfo.InvariantCulture);
        fold = Folded(fold, text);
        fold = Folded(fold, float.Parse(text, CultureInfo.InvariantCulture));
        fold = Folded(fold, float.TryParse(text, CultureInfo.InvariantCulture, out var read));

        return Folded(fold, read);
    }

    // The exponent ScaleB is given, from the second input's low bits: the input itself is a raw value spread
    // over every magnitude, and what ScaleB needs is a small signed power of two.
    private static int ExponentOf(long right) => (int)(right & TheExponentsBits) - HalfTheExponents;

    private static ulong Folded(ulong fold, double value) =>
        Folded(fold, TrailRow.Hex((ulong)BitConverter.DoubleToInt64Bits(value)));

    private static ulong Folded(ulong fold, float value) =>
        Folded(fold, TrailRow.Hex((uint)BitConverter.SingleToInt32Bits(value)));

    private static ulong Folded(ulong fold, long value) => Folded(fold, TrailRow.Hex((ulong)value));

    private static ulong Folded(ulong fold, bool value) => Folded(fold, value ? 1L : 0L);

    private static ulong Folded(ulong fold, string text) =>
        TrailFingerprint.Folded(fold, TrailFingerprint.OfText(text));
}
