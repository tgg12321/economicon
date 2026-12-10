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

    // C#'s own division, which drops the remainder (work/m3-rules-compile/questions.md, A5). It throws for a
    // zero divisor and for the lowest value divided by -1, whose quotient does not fit, so neither reaches it.
    public readonly struct DivideLong : IRuleCheckedBinaryOperation
    {
        public static RuleFailureKind Apply(long left, long right, out long result)
        {
            result = 0;
            if (right == 0)
            {
                return RuleFailureKind.DivideByZero;
            }

            if (left == long.MinValue && right == -1)
            {
                return RuleFailureKind.Overflow;
            }

            result = left / right;
            return RuleFailureKind.None;
        }
    }

    public readonly struct DivideFixed : IRuleCheckedBinaryOperation
    {
        public static RuleFailureKind Apply(long left, long right, out long result)
        {
            var succeeded = Fixed64.TryDivide(Fixed64.FromRaw(left), Fixed64.FromRaw(right), out var quotient);
            result = quotient.Raw;
            if (succeeded)
            {
                return RuleFailureKind.None;
            }

            // The two ways the operator throws (Fixed64.TryDivide).
            return right == 0 ? RuleFailureKind.DivideByZero : RuleFailureKind.Overflow;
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
