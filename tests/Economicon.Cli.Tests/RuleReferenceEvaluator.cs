// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;
using Economicon.Core;

namespace Economicon.Cli.Tests;

/// <summary>
/// What a rule means, written the plain way: a walk over its syntax tree, one row at a time, that calls
/// <see cref="Fixed64"/>'s operators and <see cref="DMath"/> directly, stops early at <c>and</c> and
/// <c>or</c> as C# does, and takes Core's exceptions as they come: the first operation that throws is the
/// row's failure. The compiled rule must agree with it bit for bit, and failure for failure.
/// Test-only: it allocates, recurses and catches, which the engine's evaluator may not.
/// </summary>
internal sealed class RuleReferenceEvaluator
{
    private readonly CheckedRule _rule;
    private readonly RuleSample _sample;

    // The operation whose own call threw, for the row being evaluated.
    private RuleSyntax? _threwAt;

    public RuleReferenceEvaluator(CheckedRule rule, RuleSample sample)
    {
        _rule = rule;
        _sample = sample;
    }

    /// <summary>
    /// The rule's result for one row, or which exception the first operation to throw raised and where that
    /// operation is written.
    /// </summary>
    public RuleRowOutcome OutcomeOf(int row)
    {
        try
        {
            return new RuleRowOutcome(Evaluate(_rule.Syntax, row), RuleFailureKind.None, default);
        }
        catch (OverflowException)
        {
            return new RuleRowOutcome(0, RuleFailureKind.Overflow, _threwAt!.Position);
        }
        catch (DivideByZeroException)
        {
            return new RuleRowOutcome(0, RuleFailureKind.DivideByZero, _threwAt!.Position);
        }
        catch (ArgumentOutOfRangeException)
        {
            return new RuleRowOutcome(0, RuleFailureKind.OutOfDomain, _threwAt!.Position);
        }
    }

    private static long Bit(bool value) => value ? 1 : 0;

    private static Fixed64 Fixed(long raw) => Fixed64.FromRaw(raw);

    private static long OnFixed(RuleBinaryOperator @operator, Fixed64 left, Fixed64 right) => @operator switch
    {
        RuleBinaryOperator.Add => (left + right).Raw,
        RuleBinaryOperator.Subtract => (left - right).Raw,
        RuleBinaryOperator.Multiply => (left * right).Raw,
        RuleBinaryOperator.Divide => (left / right).Raw,
        RuleBinaryOperator.FloorDivide => DMath.FloorDivide(left, right).Raw,
        RuleBinaryOperator.Less => Bit(left < right),
        RuleBinaryOperator.LessOrEqual => Bit(left <= right),
        RuleBinaryOperator.Greater => Bit(left > right),
        RuleBinaryOperator.GreaterOrEqual => Bit(left >= right),
        RuleBinaryOperator.Equal => Bit(left == right),
        _ => Bit(left != right),
    };

    // Equal and NotEqual serve a bool too: it is 0 or 1. '/' gives the two longs' quotient as a Fixed64: the
    // ratio of two longs is the ratio of two Fixed64 values with those raw steps, so Fixed64's own operator
    // divides them with no conversion that a long past a Fixed64's range would fail.
    private static long OnWhole(RuleBinaryOperator @operator, long left, long right) => @operator switch
    {
        RuleBinaryOperator.Add => DMath.Add(left, right),
        RuleBinaryOperator.Subtract => DMath.Subtract(left, right),
        RuleBinaryOperator.Multiply => DMath.Multiply(left, right),
        RuleBinaryOperator.Divide => (Fixed(left) / Fixed(right)).Raw,
        RuleBinaryOperator.FloorDivide => DMath.FloorDivide(left, right),
        RuleBinaryOperator.Less => Bit(left < right),
        RuleBinaryOperator.LessOrEqual => Bit(left <= right),
        RuleBinaryOperator.Greater => Bit(left > right),
        RuleBinaryOperator.GreaterOrEqual => Bit(left >= right),
        RuleBinaryOperator.Equal => Bit(left == right),
        _ => Bit(left != right),
    };

    private static long FixedFunction(string name, long[] arguments) => name switch
    {
        "abs" => DMath.Abs(Fixed(arguments[0])).Raw,
        "sign" => DMath.Sign(Fixed(arguments[0])),
        "min" => DMath.Min(Fixed(arguments[0]), Fixed(arguments[1])).Raw,
        "max" => DMath.Max(Fixed(arguments[0]), Fixed(arguments[1])).Raw,
        "clamp" => DMath.Clamp(Fixed(arguments[0]), Fixed(arguments[1]), Fixed(arguments[2])).Raw,
        "floor" => DMath.Floor(Fixed(arguments[0])),
        "ceiling" => DMath.Ceiling(Fixed(arguments[0])),
        "round" => DMath.Round(Fixed(arguments[0])),
        "truncate" => DMath.Truncate(Fixed(arguments[0])),
        "sqrt" => DMath.Sqrt(Fixed(arguments[0])).Raw,
        "exp" => DMath.Exp(Fixed(arguments[0])).Raw,
        "log" => DMath.Log(Fixed(arguments[0])).Raw,
        _ => DMath.Pow(Fixed(arguments[0]), Fixed(arguments[1])).Raw,
    };

    private static long WholeFunction(string name, long[] arguments) => name switch
    {
        "abs" => DMath.Abs(arguments[0]),
        "sign" => DMath.Sign(arguments[0]),
        "min" => DMath.Min(arguments[0], arguments[1]),
        "max" => DMath.Max(arguments[0], arguments[1]),
        _ => DMath.Clamp(arguments[0], arguments[1], arguments[2]),
    };

    private long Evaluate(RuleSyntax node, int row) => node switch
    {
        RuleLongLiteral literal => literal.Value,
        RuleBoolLiteral literal => Bit(literal.Value),
        RuleReference reference => ValueOf(reference.Name, row),
        RuleUnary unary => Unary(unary, row),
        RuleCall call => Call(call, row),
        RuleBinary binary => Binary(binary, row),
        _ => throw new NotSupportedException($"'{node}' cannot be evaluated: no sample holds a number with a fraction."),
    };

    private long ValueOf(string name, int row)
    {
        var values = RuleSamples.Catalogue.Values;
        var number = values.IndexOf(values.Single(value => string.Equals(value.Name, name, StringComparison.Ordinal)));
        return _sample.Columns[number][row];
    }

    private bool IsFixed(RuleSyntax node) => _rule.TypeOf(node) == RuleValueType.Fixed64;

    private long Unary(RuleUnary unary, int row)
    {
        var operand = Evaluate(unary.Operand, row);
        if (unary.Operator == RuleUnaryOperator.Not)
        {
            return Bit(operand == 0);
        }

        return Applied(unary, () => IsFixed(unary.Operand) ? (-Fixed(operand)).Raw : DMath.Subtract(0, operand));
    }

    // The operands are evaluated before this is reached, so an exception passing through here was thrown by
    // the node's own operation and by nothing inside it.
    private long Applied(RuleSyntax node, Func<long> operation)
    {
        try
        {
            return operation();
        }
        catch (Exception failure) when (failure is OverflowException or DivideByZeroException or ArgumentOutOfRangeException)
        {
            _threwAt = node;
            throw;
        }
    }

    private long Binary(RuleBinary binary, int row)
    {
        if (binary.Operator == RuleBinaryOperator.And)
        {
            return Bit(Evaluate(binary.Left, row) != 0 && Evaluate(binary.Right, row) != 0);
        }

        if (binary.Operator == RuleBinaryOperator.Or)
        {
            return Bit(Evaluate(binary.Left, row) != 0 || Evaluate(binary.Right, row) != 0);
        }

        var left = Evaluate(binary.Left, row);
        var right = Evaluate(binary.Right, row);
        return Applied(binary, () => IsFixed(binary.Left)
            ? OnFixed(binary.Operator, Fixed(left), Fixed(right))
            : OnWhole(binary.Operator, left, right));
    }

    // Every argument, left to right, before the function.
    private long Call(RuleCall call, int row)
    {
        var arguments = call.Arguments.Select(argument => Evaluate(argument, row)).ToArray();
        return Applied(
            call,
            () => IsFixed(call.Arguments[0]) ? FixedFunction(call.Function, arguments) : WholeFunction(call.Function, arguments));
    }
}
