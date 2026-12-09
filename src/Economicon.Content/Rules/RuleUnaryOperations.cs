// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Content;

/// <summary>
/// The operations on one value, each exactly the <see cref="DMath"/> member or <see cref="Fixed64"/> operator
/// a module would call, in its form that does not throw where it can fail. A <c>Fixed64</c> arrives and
/// leaves as its raw steps, a <c>bool</c> as 0 or 1.
/// </summary>
internal static class RuleUnaryOperations
{
    // Q32.32 puts the point in a fixed place, so negating a Fixed64 is negating its raw steps, and it leaves
    // the range for the same one value. The same holds for Abs and Sign below.
    public readonly struct Negate : IRuleCheckedUnaryOperation
    {
        public static RuleFailureKind Apply(long value, out long result) =>
            DMath.TrySubtract(0, value, out result) ? RuleFailureKind.None : RuleFailureKind.Overflow;
    }

    public readonly struct Abs : IRuleCheckedUnaryOperation
    {
        public static RuleFailureKind Apply(long value, out long result) =>
            DMath.TryAbs(value, out result) ? RuleFailureKind.None : RuleFailureKind.Overflow;
    }

    public readonly struct Sqrt : IRuleCheckedUnaryOperation
    {
        public static RuleFailureKind Apply(long value, out long result)
        {
            var succeeded = DMath.TrySqrt(Fixed64.FromRaw(value), out var root);
            result = root.Raw;
            return succeeded ? RuleFailureKind.None : RuleFailureKind.OutOfDomain;
        }
    }

    public readonly struct Exp : IRuleCheckedUnaryOperation
    {
        public static RuleFailureKind Apply(long value, out long result)
        {
            var succeeded = DMath.TryExp(Fixed64.FromRaw(value), out var exponential);
            result = exponential.Raw;
            return succeeded ? RuleFailureKind.None : RuleFailureKind.Overflow;
        }
    }

    public readonly struct Log : IRuleCheckedUnaryOperation
    {
        public static RuleFailureKind Apply(long value, out long result)
        {
            var succeeded = DMath.TryLog(Fixed64.FromRaw(value), out var logarithm);
            result = logarithm.Raw;
            return succeeded ? RuleFailureKind.None : RuleFailureKind.OutOfDomain;
        }
    }

    public readonly struct Sign : IRuleUnaryOperation
    {
        public static long Apply(long value) => DMath.Sign(value);
    }

    public readonly struct Not : IRuleUnaryOperation
    {
        public static long Apply(long value) => value == 0 ? 1 : 0;
    }

    public readonly struct Floor : IRuleUnaryOperation
    {
        public static long Apply(long value) => DMath.Floor(Fixed64.FromRaw(value));
    }

    public readonly struct Ceiling : IRuleUnaryOperation
    {
        public static long Apply(long value) => DMath.Ceiling(Fixed64.FromRaw(value));
    }

    public readonly struct Round : IRuleUnaryOperation
    {
        public static long Apply(long value) => DMath.Round(Fixed64.FromRaw(value));
    }

    public readonly struct Truncate : IRuleUnaryOperation
    {
        public static long Apply(long value) => DMath.Truncate(Fixed64.FromRaw(value));
    }
}
