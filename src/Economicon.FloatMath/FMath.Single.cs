// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.FloatMath;

public static partial class FMath
{
    /// <summary>
    /// The one NaN every <c>float</c> function here returns. A narrowing conversion is not required to carry
    /// a NaN's payload across, so the functions do not rely on <see cref="NotANumber"/> narrowing to this.
    /// </summary>
    private const float NotANumberSingle = float.NaN;

    /// <summary>e raised to <paramref name="x"/>.</summary>
    public static float Exp(float x) => AsSingle(Exp((double)x));

    /// <summary>The natural logarithm of <paramref name="x"/>.</summary>
    public static float Log(float x) => AsSingle(Log((double)x));

    /// <summary>The logarithm of <paramref name="x"/> to base ten.</summary>
    public static float Log10(float x) => AsSingle(Log10((double)x));

    /// <summary><paramref name="x"/> raised to <paramref name="y"/>.</summary>
    public static float Pow(float x, float y) => AsSingle(Pow((double)x, (double)y));

    /// <summary>The sine of <paramref name="x"/> radians.</summary>
    public static float Sin(float x) => AsSingle(Sin((double)x));

    /// <summary>The cosine of <paramref name="x"/> radians.</summary>
    public static float Cos(float x) => AsSingle(Cos((double)x));

    /// <summary>The angle in radians, from zero to half a turn, whose cosine is <paramref name="x"/>.</summary>
    public static float Acos(float x) => AsSingle(Acos((double)x));

    /// <summary>
    /// The <c>float</c> nearest <paramref name="value"/>. Every function above widens its argument exactly,
    /// works in double, and rounds here once: the double result is within one last place of a double, which is
    /// 2^-29 of a last place of a float, so the two errors together stay under half a last place of a float
    /// plus that, inside the one last place the library promises (work/m2-decimal-math/progress.md, T7).
    /// </summary>
    private static float AsSingle(double value)
    {
        var narrowed = (float)value;

        return float.IsNaN(narrowed) ? NotANumberSingle : narrowed;
    }
}
