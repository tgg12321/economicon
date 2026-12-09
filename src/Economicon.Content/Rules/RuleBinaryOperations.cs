// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Content;

/// <summary>
/// The operations on two values, each exactly the <see cref="DMath"/> member or <see cref="Fixed64"/> operator
/// a module would call. A <c>Fixed64</c> arrives and leaves as its raw steps, a <c>bool</c> as 0 or 1.
/// </summary>
internal static class RuleBinaryOperations
{
    // Adding and subtracting Fixed64 values is adding and subtracting their raw steps, and leaves the range
    // exactly when those do (Fixed64.Arithmetic.cs), so one checked operation serves both types. Ordering,
    // Min and Max compare the raw steps too (Fixed64.cs).
    public readonly struct Add : IRuleBinaryOperation
    {
        public static long Apply(long left, long right) => DMath.Add(left, right);
    }

    public readonly struct Subtract : IRuleBinaryOperation
    {
        public static long Apply(long left, long right) => DMath.Subtract(left, right);
    }

    public readonly struct MultiplyLong : IRuleBinaryOperation
    {
        public static long Apply(long left, long right) => DMath.Multiply(left, right);
    }

    public readonly struct MultiplyFixed : IRuleBinaryOperation
    {
        public static long Apply(long left, long right) => (Fixed64.FromRaw(left) * Fixed64.FromRaw(right)).Raw;
    }

    // C#'s own division: it drops the remainder, and throws for a zero divisor and for the lowest value
    // divided by -1, whose quotient does not fit (work/m3-rules-compile/questions.md, A5).
    public readonly struct DivideLong : IRuleBinaryOperation
    {
        public static long Apply(long left, long right) => left / right;
    }

    public readonly struct DivideFixed : IRuleBinaryOperation
    {
        public static long Apply(long left, long right) => (Fixed64.FromRaw(left) / Fixed64.FromRaw(right)).Raw;
    }

    public readonly struct Min : IRuleBinaryOperation
    {
        public static long Apply(long left, long right) => DMath.Min(left, right);
    }

    public readonly struct Max : IRuleBinaryOperation
    {
        public static long Apply(long left, long right) => DMath.Max(left, right);
    }

    public readonly struct Pow : IRuleBinaryOperation
    {
        public static long Apply(long left, long right) => DMath.Pow(Fixed64.FromRaw(left), Fixed64.FromRaw(right)).Raw;
    }

    public readonly struct And : IRuleBinaryOperation
    {
        public static long Apply(long left, long right) => left & right;
    }

    public readonly struct Or : IRuleBinaryOperation
    {
        public static long Apply(long left, long right) => left | right;
    }

    public readonly struct Less : IRuleBinaryOperation
    {
        public static long Apply(long left, long right) => left < right ? 1 : 0;
    }

    public readonly struct LessOrEqual : IRuleBinaryOperation
    {
        public static long Apply(long left, long right) => left <= right ? 1 : 0;
    }

    public readonly struct Greater : IRuleBinaryOperation
    {
        public static long Apply(long left, long right) => left > right ? 1 : 0;
    }

    public readonly struct GreaterOrEqual : IRuleBinaryOperation
    {
        public static long Apply(long left, long right) => left >= right ? 1 : 0;
    }

    public readonly struct Equal : IRuleBinaryOperation
    {
        public static long Apply(long left, long right) => left == right ? 1 : 0;
    }

    public readonly struct NotEqual : IRuleBinaryOperation
    {
        public static long Apply(long left, long right) => left != right ? 1 : 0;
    }
}
