// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.FloatMath;

namespace Economicon.Cli;

/// <summary>
/// The rows of the trail's float-math section: every function <see cref="FMath"/> gives, run over the trail's
/// fixed inputs and written as the raw bits of its result, so the three OS jobs and the native build compare
/// them with no workflow change (goal.md, *Done when*, **Machines**).
/// </summary>
public static class FloatMathRows
{
    // The trail's inputs are raw Fixed64 values, spread over every magnitude the range holds. Read as the
    // numbers they are (2^-32 a step, an exact conversion) they span 2^-32 to 2^31 in both signs, which is
    // what the logarithms are given: positives over 63 binary exponents, the zero whose result is minus
    // infinity, and the negatives whose result is the NaN.
    private const double AStepOfTheInputs = 1.0 / 4294967296.0;

    // The exponential's argument is the same reading shifted down 21 further binary places, so the set runs
    // from -1024 to 1024: past 710, where the result overflows to infinity, and past -746, where it
    // underflows to zero, with every magnitude between them reached.
    private const double AStepOfTheExponentsInputs = AStepOfTheInputs / 2097152.0;

    // The inverse functions of the unit range take the same reading shifted down 31 further binary places,
    // so the set fills [-1, 1) exactly, ends included: every magnitude the domain holds, both signs, and the
    // argument of one where the square root of the reduction takes everything away.
    private const double AStepOfTheUnitRangeInputs = AStepOfTheInputs / 2147483648.0;

    // The float functions take the same readings narrowed to a float, which is an exact comparison of two
    // machines' narrowing as well as of the function: the logarithms and the angles over 2^-32 to 2^31, the
    // unit range filled, and the exponential's argument shifted three further places so the set runs from
    // -128 to 128, past 88.7 where a float result overflows and past -104 where it underflows.
    private const double AStepOfTheSingleExponentsInputs = AStepOfTheExponentsInputs / 8.0;

    /// <summary>
    /// Every function the float math library gives. FingerprintTests folds each over its own arguments; the
    /// trail folds them over the inputs every other number row is taken over, because what two machines must
    /// agree on is the functions, not the input set.
    /// </summary>
    public static TrailRow[] Functions() =>
    [
        new("exp", 1, (value, _, _) => Bits(FMath.Exp(value * AStepOfTheExponentsInputs))),
        new("log", 1, (value, _, _) => Bits(FMath.Log(value * AStepOfTheInputs))),
        new("log10", 1, (value, _, _) => Bits(FMath.Log10(value * AStepOfTheInputs))),

        // The exponent is read on the exponential's scale, which spreads the results the pair gives: a fifth
        // of them within a last place or two of one, a third further out, and a few at either end of the
        // range. The base is the size of the left input, not the input itself, because a negative base with
        // one of these exponents is the one NaN (SpecialValueTests pins those) and a row of NaNs compares
        // nothing; the size is taken after the conversion, as the lowest raw edge has no positive counterpart.
        new(
            "pow",
            2,
            (left, right, _) => Bits(FMath.Pow(
                double.Abs(left * AStepOfTheInputs),
                right * AStepOfTheExponentsInputs))),

        // The angles are the plain reading of the input, which is what the reduction has to cover: from 2^-32,
        // where the answer is the angle itself, through the sizes a game turns in, to 2^31, far past the point
        // where only the wide table of 2/pi can say which quarter turn the angle is in.
        new("sin", 1, (value, _, _) => Bits(FMath.Sin(value * AStepOfTheInputs))),
        new("cos", 1, (value, _, _) => Bits(FMath.Cos(value * AStepOfTheInputs))),
        new("tan", 1, (value, _, _) => Bits(FMath.Tan(value * AStepOfTheInputs))),
        // The pair is two rows because a line carries one result: together they catch a machine that
        // disagrees on either half of it.
        new("sincos-sine", 1, (value, _, _) => Bits(FMath.SinCos(value * AStepOfTheInputs).Sine)),
        new("sincos-cosine", 1, (value, _, _) => Bits(FMath.SinCos(value * AStepOfTheInputs).Cosine)),

        new("asin", 1, (value, _, _) => Bits(FMath.Asin(value * AStepOfTheUnitRangeInputs))),
        new("acos", 1, (value, _, _) => Bits(FMath.Acos(value * AStepOfTheUnitRangeInputs))),

        // Both legs are the plain reading, so the pair covers all four quadrants, both axes, and legs up to
        // 63 binary exponents apart, which is where the division inside the arc tangent has to scale each leg
        // on its own.
        new(
            "atan2",
            2,
            (left, right, _) => Bits(FMath.Atan2(left * AStepOfTheInputs, right * AStepOfTheInputs))),

        .. SingleFunctions(),
    ];

    /// <summary>
    /// The seven float functions, whose answers are the double ones narrowed once (progress.md, T7). They are
    /// rows of their own because a machine that narrowed differently, or a call that resolved to the other
    /// overload, would move these and leave the double rows where they are.
    /// </summary>
    private static TrailRow[] SingleFunctions() =>
    [
        new("single-exp", 1, (value, _, _) => Bits(FMath.Exp((float)(value * AStepOfTheSingleExponentsInputs)))),
        new("single-log", 1, (value, _, _) => Bits(FMath.Log((float)(value * AStepOfTheInputs)))),
        new("single-log10", 1, (value, _, _) => Bits(FMath.Log10((float)(value * AStepOfTheInputs)))),
        new(
            "single-pow",
            2,
            (left, right, _) => Bits(FMath.Pow(
                (float)double.Abs(left * AStepOfTheInputs),
                (float)(right * AStepOfTheSingleExponentsInputs)))),
        new("single-sin", 1, (value, _, _) => Bits(FMath.Sin((float)(value * AStepOfTheInputs)))),
        new("single-cos", 1, (value, _, _) => Bits(FMath.Cos((float)(value * AStepOfTheInputs)))),
        new("single-acos", 1, (value, _, _) => Bits(FMath.Acos((float)(value * AStepOfTheUnitRangeInputs)))),
    ];

    private static string Bits(double value) => TrailRow.Hex((ulong)BitConverter.DoubleToInt64Bits(value));

    private static string Bits(float value) => TrailRow.Hex((uint)BitConverter.SingleToInt32Bits(value));
}
