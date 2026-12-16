// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Numerics;

namespace Economicon.FloatMath.Tests;

/// <summary>
/// An arbitrary-precision binary floating point number: <see cref="Significand"/> times two to the
/// <see cref="Exponent"/>, where a non-zero significand always holds exactly <see cref="Bits"/> significant
/// bits. The accuracy reference is built from it, so it carries far more precision than a <c>double</c> and
/// rounds every operation to nearest, ties to even, like IEEE 754 itself.
/// </summary>
internal readonly struct Real : IEquatable<Real>, IComparable<Real>
{
    /// <summary>Significant bits every non-zero value carries: 308 bits past a <c>double</c>'s 53.</summary>
    public const int Bits = 320;

    /// <summary>
    /// Aligning two exponents that differ by more than the significand plus a guard and a round bit would
    /// build a pointlessly wide integer; a sticky one at the guard position rounds the same way.
    /// </summary>
    private const int WidestAlignment = Bits + 2;

    private Real(BigInteger significand, int exponent)
    {
        Significand = significand;
        Exponent = exponent;
    }

    public static Real Zero => default;

    public static Real One { get; } = FromInteger(1);

    public BigInteger Significand { get; }

    public int Exponent { get; }

    public bool IsZero => Significand.IsZero;

    public int Sign => Significand.Sign;

    public static Real FromInteger(long value) => Normalized(new BigInteger(value), 0);

    /// <summary>A count of two-to-the-<paramref name="exponent"/> steps, rounded to <see cref="Bits"/>.</summary>
    public static Real FromScaled(BigInteger significand, int exponent) => Normalized(significand, exponent);

    /// <summary>The exact value of a finite <c>double</c>, down to the last subnormal bit.</summary>
    public static Real FromDouble(double value)
    {
        if (!double.IsFinite(value))
        {
            throw new ArgumentOutOfRangeException(
                nameof(value), value, "The reference works with finite numbers only.");
        }

        var bits = BitConverter.DoubleToInt64Bits(value);
        var biasedExponent = (int)((bits >> 52) & 0x7FF);
        var mantissa = bits & 0xF_FFFF_FFFF_FFFF;
        var exponent = -1074;
        if (biasedExponent != 0)
        {
            mantissa |= 1L << 52;
            exponent = biasedExponent - 1075;
        }

        var significand = new BigInteger(mantissa);
        return Normalized(bits < 0 ? -significand : significand, exponent);
    }

    /// <summary>The exact value of a finite <c>float</c>, down to the last subnormal bit.</summary>
    public static Real FromSingle(float value)
    {
        if (!float.IsFinite(value))
        {
            throw new ArgumentOutOfRangeException(
                nameof(value), value, "The reference works with finite numbers only.");
        }

        var bits = BitConverter.SingleToInt32Bits(value);
        var biasedExponent = (bits >> 23) & 0xFF;
        var mantissa = bits & 0x7F_FFFF;
        var exponent = -149;
        if (biasedExponent != 0)
        {
            mantissa |= 1 << 23;
            exponent = biasedExponent - 150;
        }

        var significand = new BigInteger(mantissa);
        return Normalized(bits < 0 ? -significand : significand, exponent);
    }

    /// <summary>
    /// A value written out in decimal, so a test can state a constant to more digits than the reference
    /// carries without computing it here.
    /// </summary>
    public static Real FromDecimalDigits(string digits)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(digits);

        var text = digits.Trim();
        var negative = text[0] == '-';
        if (negative || text[0] == '+')
        {
            text = text[1..];
        }

        var fractionDigits = 0;
        var point = text.IndexOf('.', StringComparison.Ordinal);
        if (point >= 0)
        {
            fractionDigits = text.Length - point - 1;
            text = text.Remove(point, 1);
        }

        if (text.Length == 0 || !text.All(char.IsAsciiDigit))
        {
            throw new ArgumentException($"'{digits}' is not a decimal number.", nameof(digits));
        }

        var value = Normalized(BigInteger.Parse(text, CultureInfo.InvariantCulture), 0)
            / Normalized(BigInteger.Pow(10, fractionDigits), 0);
        return negative ? -value : value;
    }

    public static Real operator -(Real value) => new(-value.Significand, value.Exponent);

    public static Real operator +(Real left, Real right)
    {
        if (left.IsZero)
        {
            return right;
        }

        if (right.IsZero)
        {
            return left;
        }

        var (high, low) = left.Exponent >= right.Exponent ? (left, right) : (right, left);
        var lowSignificand = low.Significand;
        var lowExponent = low.Exponent;
        if (high.Exponent - lowExponent > WidestAlignment)
        {
            lowSignificand = low.Significand.Sign;
            lowExponent = high.Exponent - WidestAlignment;
        }

        return Normalized(
            (high.Significand << (high.Exponent - lowExponent)) + lowSignificand, lowExponent);
    }

    public static Real operator -(Real left, Real right) => left + -right;

    public static Real operator *(Real left, Real right) =>
        Normalized(left.Significand * right.Significand, left.Exponent + right.Exponent);

    public static Real operator /(Real left, Real right)
    {
        if (right.IsZero)
        {
            throw new DivideByZeroException("The reference cannot divide by zero.");
        }

        if (left.IsZero)
        {
            return Zero;
        }

        // The ratio of normalized magnitudes is greater than one half, so Bits + 3 leaves at least
        // three discarded bits: guard, round and sticky. The sticky bit must not carry into the others.
        var widening = WidestAlignment + 1;
        var numerator = left.Significand << widening;
        var quotient = BigInteger.DivRem(numerator, right.Significand, out var remainder);
        if (!remainder.IsZero)
        {
            var magnitude = BigInteger.Abs(quotient) | BigInteger.One;
            quotient = quotient.Sign < 0 ? -magnitude : magnitude;
        }

        return Normalized(quotient, left.Exponent - right.Exponent - widening);
    }

    public static bool operator ==(Real left, Real right) => left.Equals(right);

    public static bool operator !=(Real left, Real right) => !left.Equals(right);

    public static bool operator <(Real left, Real right) => left.CompareTo(right) < 0;

    public static bool operator <=(Real left, Real right) => left.CompareTo(right) <= 0;

    public static bool operator >(Real left, Real right) => left.CompareTo(right) > 0;

    public static bool operator >=(Real left, Real right) => left.CompareTo(right) >= 0;

    public Real Abs() => Significand.Sign < 0 ? -this : this;

    /// <summary>Multiplies by a power of two, which binary floating point does without rounding.</summary>
    public Real ScaleByPowerOfTwo(int powers) => IsZero ? Zero : new Real(Significand, Exponent + powers);

    public static Real Sqrt(Real value)
    {
        if (value.Significand.Sign < 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(value), value.ToDouble(), "A square root needs an argument of zero or more.");
        }

        if (value.IsZero)
        {
            return Zero;
        }

        // Halving the exponent needs it even; Bits + 6 leaves the root at least Bits + 3 bits wide,
        // so the sticky bit sits below both the guard and the round bit.
        var widening = Bits + 6;
        if (((value.Exponent - widening) & 1) != 0)
        {
            widening++;
        }

        var radicand = value.Significand << widening;
        var root = IntegerSquareRoot(radicand);
        if (root * root != radicand)
        {
            root |= BigInteger.One;
        }

        return Normalized(root, (value.Exponent - widening) / 2);
    }

    public int CompareTo(Real other)
    {
        if (Significand.Sign != other.Significand.Sign)
        {
            return Significand.Sign.CompareTo(other.Significand.Sign);
        }

        return (this - other).Significand.Sign;
    }

    public bool Equals(Real other) => Significand == other.Significand && Exponent == other.Exponent;

    public override bool Equals(object? obj) => obj is Real other && Equals(other);

    public override int GetHashCode() => HashCode.Combine(Significand, Exponent);

    /// <summary>
    /// The nearest <c>double</c>, ties to even, saturating to infinity beyond what a <c>double</c> holds.
    /// Used to report what the reference says, never to compute with.
    /// </summary>
    public double ToDouble()
    {
        if (IsZero)
        {
            return 0.0;
        }

        var binade = Exponent + Bits - 1;
        var lastPlace = binade - 52;
        if (lastPlace < -1074)
        {
            lastPlace = -1074;
        }

        var shift = lastPlace - Exponent;
        var mantissa = shift <= 0
            ? Significand << -shift
            : RoundedShiftRight(BigInteger.Abs(Significand), shift) * Significand.Sign;
        return double.ScaleB((double)mantissa, lastPlace);
    }

    public override string ToString() => ToDouble().ToString("R", CultureInfo.InvariantCulture);

    /// <summary>Rounds a raw significand to <see cref="Bits"/> bits, to nearest, ties to even.</summary>
    private static Real Normalized(BigInteger significand, int exponent)
    {
        if (significand.IsZero)
        {
            return Zero;
        }

        var magnitude = BigInteger.Abs(significand);
        var length = (int)magnitude.GetBitLength();
        if (length > Bits)
        {
            var shift = length - Bits;
            magnitude = RoundedShiftRight(magnitude, shift);
            exponent += shift;
            if ((int)magnitude.GetBitLength() > Bits)
            {
                magnitude >>= 1;
                exponent++;
            }
        }
        else if (length < Bits)
        {
            magnitude <<= Bits - length;
            exponent -= Bits - length;
        }

        return new Real(significand.Sign < 0 ? -magnitude : magnitude, exponent);
    }

    private static BigInteger RoundedShiftRight(BigInteger magnitude, int shift)
    {
        var quotient = magnitude >> shift;
        var remainder = magnitude - (quotient << shift);
        var half = BigInteger.One << (shift - 1);
        if (remainder > half || (remainder == half && !quotient.IsEven))
        {
            quotient += BigInteger.One;
        }

        return quotient;
    }

    /// <summary>Newton's method from above, which lands on the floor of the root.</summary>
    private static BigInteger IntegerSquareRoot(BigInteger value)
    {
        var guess = BigInteger.One << (int)((value.GetBitLength() + 1) / 2);
        while (true)
        {
            var next = (guess + (value / guess)) >> 1;
            if (next >= guess)
            {
                return guess;
            }

            guess = next;
        }
    }
}
