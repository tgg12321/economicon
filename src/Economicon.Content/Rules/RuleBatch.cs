// SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using Economicon.Core;

namespace Economicon.Content;

/// <summary>
/// One batch of rows going through a compiled rule: every step runs over all the rows before the next step
/// starts. The scratch buffer holds a column for each constant, each intermediate result and each guard.
/// </summary>
internal ref struct RuleBatch<TValues>
    where TValues : IRuleValues
{
    private readonly CompiledRule _rule;
    private readonly ref TValues _values;
    private readonly int _firstRow;
    private readonly Span<long> _scratch;
    private readonly Span<long> _results;

    public RuleBatch(CompiledRule rule, ref TValues values, int firstRow, Span<long> scratch, Span<long> results)
    {
        _rule = rule;
        _values = ref values;
        _firstRow = firstRow;
        _scratch = scratch;
        _results = results;
    }

    public void Run()
    {
        // The rows a failure counts for: every row outside a bracket (an empty span), and inside one the rows
        // its guard column marks, which are the rows stopping early would have reached.
        ReadOnlySpan<long> reached = default;
        var guards = 0;
        foreach (var step in _rule.Steps)
        {
            switch (step.Operation)
            {
                case RuleOperation.OnlyWhereTrue:
                case RuleOperation.OnlyWhereFalse:
                    var guard = Guard(guards);
                    Mark(In(step.Operands[0]), step.Operation == RuleOperation.OnlyWhereTrue ? 1 : 0, reached, guard);
                    reached = guard;
                    guards++;
                    break;
                case RuleOperation.EndOnly:
                    guards--;
                    reached = guards == 0 ? default : Guard(guards - 1);
                    break;
                case RuleOperation.Return:
                    In(step.Operands[0]).CopyTo(_results);
                    break;
                default:
                    // Until a failure is reported without an exception, an operation that can fail is not
                    // applied to a row that is not reached: Core's forms throw.
                    Operate(step, step.CanFail ? reached : default);
                    break;
            }
        }
    }

    private static void Unary(RuleOperation operation, ReadOnlySpan<long> value, Span<long> target, ReadOnlySpan<long> applied)
    {
        switch (operation)
        {
            case RuleOperation.Negate:
                Each<RuleUnaryOperations.Negate>(value, target, applied);
                break;
            case RuleOperation.Abs:
                Each<RuleUnaryOperations.Abs>(value, target, applied);
                break;
            case RuleOperation.Sign:
                Each<RuleUnaryOperations.Sign>(value, target, applied);
                break;
            case RuleOperation.Not:
                Each<RuleUnaryOperations.Not>(value, target, applied);
                break;
            case RuleOperation.Floor:
                Each<RuleUnaryOperations.Floor>(value, target, applied);
                break;
            case RuleOperation.Ceiling:
                Each<RuleUnaryOperations.Ceiling>(value, target, applied);
                break;
            case RuleOperation.Round:
                Each<RuleUnaryOperations.Round>(value, target, applied);
                break;
            case RuleOperation.Truncate:
                Each<RuleUnaryOperations.Truncate>(value, target, applied);
                break;
            case RuleOperation.Sqrt:
                Each<RuleUnaryOperations.Sqrt>(value, target, applied);
                break;
            case RuleOperation.Exp:
                Each<RuleUnaryOperations.Exp>(value, target, applied);
                break;
            default:
                Each<RuleUnaryOperations.Log>(value, target, applied);
                break;
        }
    }

    /// <summary>False when the operation is not arithmetic: a comparison, <c>and</c> or <c>or</c>.</summary>
    private static bool Arithmetic(
        RuleOperation operation, ReadOnlySpan<long> left, ReadOnlySpan<long> right, Span<long> target,
        ReadOnlySpan<long> applied)
    {
        switch (operation)
        {
            case RuleOperation.Add:
                Each<RuleBinaryOperations.Add>(left, right, target, applied);
                return true;
            case RuleOperation.Subtract:
                Each<RuleBinaryOperations.Subtract>(left, right, target, applied);
                return true;
            case RuleOperation.MultiplyLong:
                Each<RuleBinaryOperations.MultiplyLong>(left, right, target, applied);
                return true;
            case RuleOperation.MultiplyFixed:
                Each<RuleBinaryOperations.MultiplyFixed>(left, right, target, applied);
                return true;
            case RuleOperation.DivideLong:
                Each<RuleBinaryOperations.DivideLong>(left, right, target, applied);
                return true;
            case RuleOperation.DivideFixed:
                Each<RuleBinaryOperations.DivideFixed>(left, right, target, applied);
                return true;
            case RuleOperation.Min:
                Each<RuleBinaryOperations.Min>(left, right, target, applied);
                return true;
            case RuleOperation.Max:
                Each<RuleBinaryOperations.Max>(left, right, target, applied);
                return true;
            case RuleOperation.Pow:
                Each<RuleBinaryOperations.Pow>(left, right, target, applied);
                return true;
            default:
                return false;
        }
    }

    // None of these can fail, so none looks at which rows are reached.
    private static void Compare(RuleOperation operation, ReadOnlySpan<long> left, ReadOnlySpan<long> right, Span<long> target)
    {
        switch (operation)
        {
            case RuleOperation.And:
                Each<RuleBinaryOperations.And>(left, right, target, default);
                break;
            case RuleOperation.Or:
                Each<RuleBinaryOperations.Or>(left, right, target, default);
                break;
            case RuleOperation.Less:
                Each<RuleBinaryOperations.Less>(left, right, target, default);
                break;
            case RuleOperation.LessOrEqual:
                Each<RuleBinaryOperations.LessOrEqual>(left, right, target, default);
                break;
            case RuleOperation.Greater:
                Each<RuleBinaryOperations.Greater>(left, right, target, default);
                break;
            case RuleOperation.GreaterOrEqual:
                Each<RuleBinaryOperations.GreaterOrEqual>(left, right, target, default);
                break;
            case RuleOperation.Equal:
                Each<RuleBinaryOperations.Equal>(left, right, target, default);
                break;
            default:
                Each<RuleBinaryOperations.NotEqual>(left, right, target, default);
                break;
        }
    }

    // A target may be one of the operands' own columns: each row is read before it is written.
    private static void Each<TOperation>(ReadOnlySpan<long> value, Span<long> target, ReadOnlySpan<long> applied)
        where TOperation : IRuleUnaryOperation
    {
        if (applied.IsEmpty)
        {
            for (var row = 0; row < target.Length; row++)
            {
                target[row] = TOperation.Apply(value[row]);
            }

            return;
        }

        for (var row = 0; row < target.Length; row++)
        {
            target[row] = applied[row] != 0 ? TOperation.Apply(value[row]) : 0;
        }
    }

    private static void Each<TOperation>(
        ReadOnlySpan<long> left, ReadOnlySpan<long> right, Span<long> target, ReadOnlySpan<long> applied)
        where TOperation : IRuleBinaryOperation
    {
        if (applied.IsEmpty)
        {
            for (var row = 0; row < target.Length; row++)
            {
                target[row] = TOperation.Apply(left[row], right[row]);
            }

            return;
        }

        for (var row = 0; row < target.Length; row++)
        {
            target[row] = applied[row] != 0 ? TOperation.Apply(left[row], right[row]) : 0;
        }
    }

    // A Fixed64 is clamped as its raw steps: DMath's two Clamps compare the same way and fail the same way.
    private static void Clamp(
        ReadOnlySpan<long> value, ReadOnlySpan<long> minimum, ReadOnlySpan<long> maximum, Span<long> target,
        ReadOnlySpan<long> applied)
    {
        for (var row = 0; row < target.Length; row++)
        {
            target[row] = applied.IsEmpty || applied[row] != 0 ? DMath.Clamp(value[row], minimum[row], maximum[row]) : 0;
        }
    }

    // A row inside a bracket is reached when its side of the 'and' or 'or' is, and the bracket around it too.
    private static void Mark(ReadOnlySpan<long> decides, long wanted, ReadOnlySpan<long> outer, Span<long> guard)
    {
        for (var row = 0; row < guard.Length; row++)
        {
            guard[row] = decides[row] == wanted && (outer.IsEmpty || outer[row] != 0) ? 1 : 0;
        }
    }

    [DoesNotReturn]
    private static void ThrowAColumnOfTheWrongLength(RuleValue value, int given, int asked) =>
        throw new InvalidOperationException(string.Create(
            CultureInfo.InvariantCulture,
            $"The value access handed back {given} rows of '{value.Name}' where {asked} rows were asked for."));

    private readonly void Operate(RuleStep step, ReadOnlySpan<long> applied)
    {
        var target = Out(step.Target);
        switch (step.Operands.Length)
        {
            case 1:
                Unary(step.Operation, In(step.Operands[0]), target, applied);
                break;
            case 2:
                var left = In(step.Operands[0]);
                var right = In(step.Operands[1]);
                if (!Arithmetic(step.Operation, left, right, target, applied))
                {
                    Compare(step.Operation, left, right, target);
                }

                break;
            default:
                Clamp(In(step.Operands[0]), In(step.Operands[1]), In(step.Operands[2]), target, applied);
                break;
        }
    }

    private readonly ReadOnlySpan<long> In(int slot)
    {
        var rows = _results.Length;
        var constants = _rule.Constants.Length;
        if (slot < constants)
        {
            return _scratch.Slice(slot * CompiledRule.RowsPerBatch, rows);
        }

        var value = slot - constants;
        if (value >= _rule.Values.Length)
        {
            return Out(slot);
        }

        var column = _values.Column(_rule.ValueNumbers[value], _firstRow, rows);
        if (column.Length != rows)
        {
            ThrowAColumnOfTheWrongLength(_rule.Values[value], column.Length, rows);
        }

        return column;
    }

    // The scratch holds no column for a value, so the results' columns follow the constants' directly.
    private readonly Span<long> Out(int slot) =>
        _scratch.Slice((slot - _rule.Values.Length) * CompiledRule.RowsPerBatch, _results.Length);

    private readonly Span<long> Guard(int depth) =>
        _scratch.Slice((_rule.Constants.Length + _rule.ResultSlots + depth) * CompiledRule.RowsPerBatch, _results.Length);
}
