// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Content;

/// <summary>
/// The operations on two values, each exactly the <see cref="DMath"/> member or <see cref="Fixed64"/> operator
/// a module would call, in its form that does not throw where it can fail. A <c>Fixed64</c> arrives and
/// leaves as its raw steps, a <c>bool</c> as 0 or 1.
/// </summary>
internal static class RuleBinaryOperations
{
    // Adding and subtracting Fixed64 values is adding and subtracting their raw steps, and leaves the range
    // exactly when those do (Fixed64.Arithmetic.cs), so one checked operation serves both types. Ordering,
    // Min and Max compare the raw steps too (Fixed64.cs).
    public readonly struct Add : IRuleCheckedBinaryOperation
    {
        public static RuleFailureKind Apply(long left, long right, out long result) =>
            DMath.TryAdd(left, right, out result) ? RuleFailureKind.None : RuleFailureKind.Overflow;
    }

    public readonly struct Subtract : IRuleCheckedBinaryOperation
    {
        public static RuleFailureKind Apply(long left, long right, out long result) =>
            DMath.TrySubtract(left, right, out result) ? RuleFailureKind.None : RuleFailureKind.Overflow;
    }

    public readonly struct MultiplyLong : IRuleCheckedBinaryOperation
    {
        public static RuleFailureKind Apply(long left, long right, out long result) =>
            DMath.TryMultiply(left, right, out result) ? RuleFailureKind.None : RuleFailureKind.Overflow;
    }

    public readonly struct MultiplyFixed : IRuleCheckedBinaryOperation
    {
        public static RuleFailureKind Apply(long left, long right, out long result)
        {
            var succeeded = Fixed64.TryMultiply(Fixed64.FromRaw(left), Fixed64.FromRaw(right), out var product);
            result = product.Raw;
            return succeeded ? RuleFailureKind.None : RuleFailureKind.Overflow;
        }
    }

    // '/' gives a Fixed64 for two Fixed64 values and for two longs alike (work/m3-rules-compile/questions.md,
    // A5, reversed 2026-12-10). Fixed64's divide takes the quotient of two raw step counts, and the quotient of
    // two longs is the same ratio, so one call serves both: the exact quotient rounded to the nearest step, ties
    // to even, as (Fixed64)left / (Fixed64)right gives wherever both convert - and no long is converted first,
    // so a long outside a Fixed64's range divides as well, failing only when the quotient does not fit.
    public readonly struct Divide : IRuleCheckedBinaryOperation
    {
        public static RuleFailureKind Apply(long left, long right, out long result)
        {
            var succeeded = Fixed64.TryDivide(Fixed64.FromRaw(left), Fixed64.FromRaw(right), out var quotient);
            result = quotient.Raw;
            return Failure(succeeded, right);
        }
    }

    public readonly struct FloorDivideLong : IRuleCheckedBinaryOperation
    {
        public static RuleFailureKind Apply(long left, long right, out long result) =>
            Failure(DMath.TryFloorDivide(left, right, out result), right);
    }

    public readonly struct FloorDivideFixed : IRuleCheckedBinaryOperation
    {
        public static RuleFailureKind Apply(long left, long right, out long result)
        {
            var succeeded = DMath.TryFloorDivide(Fixed64.FromRaw(left), Fixed64.FromRaw(right), out var quotient);
            result = quotient.Raw;
            return Failure(succeeded, right);
        }
    }

    public readonly struct Pow : IRuleCheckedBinaryOperation
    {
        public static RuleFailureKind Apply(long left, long right, out long result)
        {
            var succeeded = DMath.TryPow(Fixed64.FromRaw(left), Fixed64.FromRaw(right), out var power);
            result = power.Raw;
            if (succeeded)
            {
                return RuleFailureKind.None;
            }

            // The three ways DMath.Pow throws, which the base tells apart (DMath.TryPow).
            if (left < 0)
            {
                return RuleFailureKind.OutOfDomain;
            }

            return left == 0 ? RuleFailureKind.DivideByZero : RuleFailureKind.Overflow;
        }
    }

    // The two ways each divide fails, which the divisor tells apart (Fixed64.TryDivide, DMath.TryFloorDivide).
    private static RuleFailureKind Failure(bool succeeded, long divisor)
    {
        if (succeeded)
        {
            return RuleFailureKind.None;
        }

        return divisor == 0 ? RuleFailureKind.DivideByZero : RuleFailureKind.Overflow;
    }

    public readonly struct Min : IRuleBinaryOperation
    {
        public static long Apply(long left, long right) => DMath.Min(left, right);
    }

    public readonly struct Max : IRuleBinaryOperation
    {
        public static long Apply(long left, long right) => DMath.Max(left, right);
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
