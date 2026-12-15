// SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using Economicon.Core;

namespace Economicon.Content;

/// <summary>
/// One batch of rows going through a compiled rule: every step runs over all the rows before the next step
/// starts. The scratch buffer holds a column for each constant, each intermediate result and each guard.
/// <para>
/// A step is computed for every row, whether or not the row reaches it and whether or not the row has
/// already failed: nothing a step computes has an effect, and an operation that has no result says so
/// instead of throwing. What a row that failed holds from then on means nothing.
/// </para>
/// </summary>
internal ref struct RuleBatch<TValues>
    where TValues : IRuleValues
{
    private readonly CompiledRule _rule;
    private readonly ref TValues _values;
    private readonly int _firstRow;
    private readonly Span<long> _scratch;
    private readonly Span<long> _results;
    private readonly Span<int> _failures;

    public RuleBatch(
        CompiledRule rule, ref TValues values, int firstRow, Span<long> scratch, Span<long> results, Span<int> failures)
    {
        _rule = rule;
        _values = ref values;
        _firstRow = firstRow;
        _scratch = scratch;
        _results = results;
        _failures = failures;
    }

    public void Run()
    {
        // The rows a failure counts for: every row outside a bracket (an empty span), and inside one the rows
        // its guard column marks, which are the rows stopping early would have reached.
        ReadOnlySpan<long> reached = default;
        var guards = 0;
        var steps = _rule.Steps;
        for (var index = 0; index < steps.Length; index++)
        {
            var step = steps[index];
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
                    Operate(step, new RuleStepFailures(_failures, reached, index));
                    break;
            }
        }
    }

    /// <summary>False when the operation is not one of those on one value that can fail.</summary>
    private static bool CheckedUnary(
        RuleOperation operation, ReadOnlySpan<long> value, Span<long> target, RuleStepFailures failures)
    {
        switch (operation)
        {
            case RuleOperation.Negate:
                EachChecked<RuleUnaryOperations.Negate>(value, target, failures);
                return true;
            case RuleOperation.Abs:
                EachChecked<RuleUnaryOperations.Abs>(value, target, failures);
                return true;
            case RuleOperation.Sqrt:
                EachChecked<RuleUnaryOperations.Sqrt>(value, target, failures);
                return true;
            case RuleOperation.Exp:
                EachChecked<RuleUnaryOperations.Exp>(value, target, failures);
                return true;
            case RuleOperation.Log:
                EachChecked<RuleUnaryOperations.Log>(value, target, failures);
                return true;
            default:
                return false;
        }
    }

    private static void Unary(RuleOperation operation, ReadOnlySpan<long> value, Span<long> target)
    {
        switch (operation)
        {
            case RuleOperation.Sign:
                Each<RuleUnaryOperations.Sign>(value, target);
                break;
            case RuleOperation.Not:
                Each<RuleUnaryOperations.Not>(value, target);
                break;
            case RuleOperation.Floor:
                Each<RuleUnaryOperations.Floor>(value, target);
                break;
            case RuleOperation.Ceiling:
                Each<RuleUnaryOperations.Ceiling>(value, target);
                break;
            case RuleOperation.Round:
                Each<RuleUnaryOperations.Round>(value, target);
                break;
            case RuleOperation.Truncate:
                Each<RuleUnaryOperations.Truncate>(value, target);
                break;
            default:
                ThrowUnsupportedOperation(operation);
                break;
        }
    }

    /// <summary>False when the operation is not one of those on two values that can fail.</summary>
    private static bool CheckedBinary(
        RuleOperation operation, ReadOnlySpan<long> left, ReadOnlySpan<long> right, Span<long> target,
        RuleStepFailures failures)
    {
        switch (operation)
        {
            case RuleOperation.Add:
                EachChecked<RuleBinaryOperations.Add>(left, right, target, failures);
                return true;
            case RuleOperation.Subtract:
                EachChecked<RuleBinaryOperations.Subtract>(left, right, target, failures);
                return true;
            case RuleOperation.MultiplyLong:
                EachChecked<RuleBinaryOperations.MultiplyLong>(left, right, target, failures);
                return true;
            case RuleOperation.MultiplyFixed:
                EachChecked<RuleBinaryOperations.MultiplyFixed>(left, right, target, failures);
                return true;
            case RuleOperation.Divide:
                EachChecked<RuleBinaryOperations.Divide>(left, right, target, failures);
                return true;
            case RuleOperation.FloorDivideLong:
                EachChecked<RuleBinaryOperations.FloorDivideLong>(left, right, target, failures);
                return true;
            case RuleOperation.FloorDivideFixed:
                EachChecked<RuleBinaryOperations.FloorDivideFixed>(left, right, target, failures);
                return true;
            case RuleOperation.Pow:
                EachChecked<RuleBinaryOperations.Pow>(left, right, target, failures);
                return true;
            default:
                return false;
        }
    }

    private static void Binary(RuleOperation operation, ReadOnlySpan<long> left, ReadOnlySpan<long> right, Span<long> target)
    {
        switch (operation)
        {
            case RuleOperation.Min:
                Each<RuleBinaryOperations.Min>(left, right, target);
                break;
            case RuleOperation.Max:
                Each<RuleBinaryOperations.Max>(left, right, target);
                break;
            case RuleOperation.And:
                Each<RuleBinaryOperations.And>(left, right, target);
                break;
            case RuleOperation.Or:
                Each<RuleBinaryOperations.Or>(left, right, target);
                break;
            case RuleOperation.Less:
                Each<RuleBinaryOperations.Less>(left, right, target);
                break;
            case RuleOperation.LessOrEqual:
                Each<RuleBinaryOperations.LessOrEqual>(left, right, target);
                break;
            case RuleOperation.Greater:
                Each<RuleBinaryOperations.Greater>(left, right, target);
                break;
            case RuleOperation.GreaterOrEqual:
                Each<RuleBinaryOperations.GreaterOrEqual>(left, right, target);
                break;
            case RuleOperation.Equal:
                Each<RuleBinaryOperations.Equal>(left, right, target);
                break;
            case RuleOperation.NotEqual:
                Each<RuleBinaryOperations.NotEqual>(left, right, target);
                break;
            default:
                ThrowUnsupportedOperation(operation);
                break;
        }
    }

    // A target may be one of the operands' own columns: each row is read before it is written.
    private static void Each<TOperation>(ReadOnlySpan<long> value, Span<long> target)
        where TOperation : IRuleUnaryOperation
    {
        for (var row = 0; row < target.Length; row++)
        {
            target[row] = TOperation.Apply(value[row]);
        }
    }

    private static void Each<TOperation>(ReadOnlySpan<long> left, ReadOnlySpan<long> right, Span<long> target)
        where TOperation : IRuleBinaryOperation
    {
        for (var row = 0; row < target.Length; row++)
        {
            target[row] = TOperation.Apply(left[row], right[row]);
        }
    }

    private static void EachChecked<TOperation>(ReadOnlySpan<long> value, Span<long> target, RuleStepFailures failures)
        where TOperation : IRuleCheckedUnaryOperation
    {
        for (var row = 0; row < target.Length; row++)
        {
            var failure = TOperation.Apply(value[row], out var result);
            target[row] = result;
            if (failure != RuleFailureKind.None)
            {
                failures.Report(row, failure);
            }
        }
    }

    private static void EachChecked<TOperation>(
        ReadOnlySpan<long> left, ReadOnlySpan<long> right, Span<long> target, RuleStepFailures failures)
        where TOperation : IRuleCheckedBinaryOperation
    {
        for (var row = 0; row < target.Length; row++)
        {
            var failure = TOperation.Apply(left[row], right[row], out var result);
            target[row] = result;
            if (failure != RuleFailureKind.None)
            {
                failures.Report(row, failure);
            }
        }
    }

    // A Fixed64 is clamped as its raw steps: DMath's two Clamps compare the same way and fail the same way.
    private static void Clamp(
        ReadOnlySpan<long> value, ReadOnlySpan<long> minimum, ReadOnlySpan<long> maximum, Span<long> target,
        RuleStepFailures failures)
    {
        for (var row = 0; row < target.Length; row++)
        {
            var inOrder = DMath.TryClamp(value[row], minimum[row], maximum[row], out var clamped);
            target[row] = clamped;
            if (!inOrder)
            {
                failures.Report(row, RuleFailureKind.OutOfDomain);
            }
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

    [DoesNotReturn]
    private static void ThrowUnsupportedOperation(RuleOperation operation) =>
        throw new InvalidOperationException(string.Create(
            CultureInfo.InvariantCulture,
            $"The rule operation '{operation}' is not supported for these operands."));

    private readonly void Operate(RuleStep step, RuleStepFailures failures)
    {
        var target = Out(step.Target);
        switch (step.Operands.Length)
        {
            case 1:
                var value = In(step.Operands[0]);
                if (!CheckedUnary(step.Operation, value, target, failures))
                {
                    Unary(step.Operation, value, target);
                }

                break;
            case 2:
                var left = In(step.Operands[0]);
                var right = In(step.Operands[1]);
                if (!CheckedBinary(step.Operation, left, right, target, failures))
                {
                    Binary(step.Operation, left, right, target);
                }

                break;
            case 3 when step.Operation == RuleOperation.Clamp:
                Clamp(In(step.Operands[0]), In(step.Operands[1]), In(step.Operands[2]), target, failures);
                break;
            default:
                ThrowUnsupportedOperation(step.Operation);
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
