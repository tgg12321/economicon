// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using System.Runtime.InteropServices;

namespace Economicon.Content;

/// <summary>
/// Writes the steps of one checked rule, operands before the operation that takes them, left to right: the
/// order the rule is evaluated in. Like the type checker's walk it keeps its own list of what is left to
/// visit and never calls itself, because a rule's tree can be as tall as its text is long.
/// <para>
/// Nothing a step computes has an effect, so both sides of <c>and</c> and <c>or</c> are evaluated and there is
/// no jump. Only a failure on the right side must not count for the rows that stopping early would not have
/// reached, so a right side that can fail is put between <see cref="RuleOperation.OnlyWhereTrue"/> or
/// <see cref="RuleOperation.OnlyWhereFalse"/> and <see cref="RuleOperation.EndOnly"/>
/// (work/m3-rules-compile/progress.md, T2).
/// </para>
/// </summary>
internal sealed class RuleEmitter
{
    private readonly CheckedRule _rule;
    private readonly List<long> _constants = [];
    private readonly List<RuleValue> _values = [];
    private readonly List<int> _valueNumbers = [];
    private readonly List<Draft> _steps = [];

    // The operands the steps so far have left for the operations still to come, the latest on top.
    private readonly Stack<Operand> _operands = new();

    // Where each bracket still open starts in the steps.
    private readonly Stack<int> _openBrackets = new();

    // Results are numbered as a stack: an operation frees the results it takes and puts its own in the
    // lowest free slot, so a rule needs only as many result columns as are alive at once.
    private int _resultsAlive;
    private int _resultSlots;

    public RuleEmitter(CheckedRule rule) => _rule = rule;

    private enum Visit
    {
        Enter,
        OpenBracket,
        CloseBracket,
        Operate,
    }

    private enum OperandKind
    {
        Constant,
        Value,
        Result,
    }

    public CompiledRule Emit()
    {
        var pending = new Stack<(RuleSyntax Node, Visit Visit)>();
        pending.Push((_rule.Syntax, Visit.Enter));
        while (pending.TryPop(out var next))
        {
            switch (next.Visit)
            {
                case Visit.Enter:
                    Enter(next.Node, pending);
                    break;
                case Visit.OpenBracket:
                    OpenBracket((RuleBinary)next.Node);
                    break;
                case Visit.CloseBracket:
                    CloseBracket(next.Node.Position);
                    break;
                default:
                    Operate(next.Node);
                    break;
            }
        }

        _steps.Add(new Draft(RuleOperation.Return, null, [_operands.Pop()], _rule.Syntax.Position));
        return new CompiledRule(
            _rule.Type, [.. _steps.Select(Placed)], [.. _constants], [.. _values], [.. _valueNumbers], _resultSlots, DeepestBracket());
    }

    private static bool StopsEarly(RuleSyntax node) =>
        node is RuleBinary { Operator: RuleBinaryOperator.And or RuleBinaryOperator.Or };

    private static bool CanFail(RuleOperation operation) =>
        operation is RuleOperation.Negate or RuleOperation.Abs or RuleOperation.Sqrt or RuleOperation.Exp
            or RuleOperation.Log or RuleOperation.Add or RuleOperation.Subtract or RuleOperation.MultiplyLong
            or RuleOperation.MultiplyFixed or RuleOperation.Divide or RuleOperation.FloorDivideLong
            or RuleOperation.FloorDivideFixed or RuleOperation.Pow or RuleOperation.Clamp;

    private static RuleOperation OperationOf(RuleBinaryOperator @operator, bool onFixed) => @operator switch
    {
        RuleBinaryOperator.Add => RuleOperation.Add,
        RuleBinaryOperator.Subtract => RuleOperation.Subtract,
        RuleBinaryOperator.Multiply => onFixed ? RuleOperation.MultiplyFixed : RuleOperation.MultiplyLong,
        // Two longs divide as two Fixed64 values do: see RuleBinaryOperations.Divide.
        RuleBinaryOperator.Divide => RuleOperation.Divide,
        RuleBinaryOperator.FloorDivide => onFixed ? RuleOperation.FloorDivideFixed : RuleOperation.FloorDivideLong,
        RuleBinaryOperator.Less => RuleOperation.Less,
        RuleBinaryOperator.LessOrEqual => RuleOperation.LessOrEqual,
        RuleBinaryOperator.Greater => RuleOperation.Greater,
        RuleBinaryOperator.GreaterOrEqual => RuleOperation.GreaterOrEqual,
        RuleBinaryOperator.Equal => RuleOperation.Equal,
        RuleBinaryOperator.NotEqual => RuleOperation.NotEqual,
        RuleBinaryOperator.And => RuleOperation.And,
        _ => RuleOperation.Or,
    };

    private void Enter(RuleSyntax node, Stack<(RuleSyntax Node, Visit Visit)> pending)
    {
        var operands = RuleSyntax.OperandsOf(node);
        if (operands.IsEmpty)
        {
            _operands.Push(OperandOf(node));
            return;
        }

        // Pushed last to first, so they are visited first to last.
        pending.Push((node, Visit.Operate));
        if (StopsEarly(node))
        {
            pending.Push((node, Visit.CloseBracket));
            pending.Push((operands[1], Visit.Enter));
            pending.Push((node, Visit.OpenBracket));
            pending.Push((operands[0], Visit.Enter));
            return;
        }

        for (var index = operands.Length - 1; index >= 0; index--)
        {
            pending.Push((operands[index], Visit.Enter));
        }
    }

    private Operand OperandOf(RuleSyntax leaf) => leaf switch
    {
        RuleLongLiteral literal => Constant(literal.Value),
        RuleBoolLiteral literal => Constant(literal.Value ? 1 : 0),
        RuleReference reference => OperandOfReference(reference),
        _ => Constant(Converted((RuleFixedLiteral)leaf)),
    };

    // A field of the def that carries the rule is fixed once the content has loaded, so it is folded in as a
    // constant: the evaluator asks the value access for nothing a def has already decided (progress.md, T8).
    private Operand OperandOfReference(RuleReference reference) =>
        reference.Name.StartsWith(RuleReference.OwnFieldPrefix, StringComparison.Ordinal)
            ? Constant(OwnField(reference))
            : Value(reference);

    // The type checker found the field already, so one that reaches here is one the def has.
    private long OwnField(RuleReference reference)
    {
        var name = reference.Name[RuleReference.OwnFieldPrefix.Length..];
        return _rule.Catalogue.DefFields is { } def && def.TryFind(name, out var field)
            ? field.Raw
            : throw new InvalidOperationException(
                $"{RulePrinter.Place(reference.Position)}: '{reference.Name}' was compiled without being checked.");
    }

    // The type checker converted it already, so a literal that reaches here is one the parser reads.
    private static long Converted(RuleFixedLiteral literal) => literal.TryConvert(out var value, out _)
        ? value.Raw
        : throw new InvalidOperationException(
            $"{RulePrinter.Place(literal.Position)}: '{literal}' was compiled without being checked.");

    private Operand Constant(long value)
    {
        var index = _constants.IndexOf(value);
        if (index < 0)
        {
            index = _constants.Count;
            _constants.Add(value);
        }

        return new Operand(OperandKind.Constant, index);
    }

    private Operand Value(RuleReference reference)
    {
        var number = _rule.Catalogue.NumberOf(reference.Name);
        var index = _valueNumbers.IndexOf(number);
        if (index < 0)
        {
            index = _values.Count;
            _values.Add(_rule.Catalogue.Values[number]);
            _valueNumbers.Add(number);
        }

        return new Operand(OperandKind.Value, index);
    }

    // The left side is on top of the operands: the right side is reached only where it did not decide.
    private void OpenBracket(RuleBinary stopsEarly)
    {
        var only = stopsEarly.Operator == RuleBinaryOperator.And ? RuleOperation.OnlyWhereTrue : RuleOperation.OnlyWhereFalse;
        _openBrackets.Push(_steps.Count);
        _steps.Add(new Draft(only, null, [_operands.Peek()], stopsEarly.Position));
    }

    // A right side that cannot fail needs no bracket, and most cannot: comparisons, references, literals.
    private void CloseBracket(RulePosition position)
    {
        var open = _openBrackets.Pop();
        for (var index = open + 1; index < _steps.Count; index++)
        {
            if (CanFail(_steps[index].Operation))
            {
                _steps.Add(new Draft(RuleOperation.EndOnly, null, [], position));
                return;
            }
        }

        _steps.RemoveAt(open);
    }

    private void Operate(RuleSyntax node)
    {
        var operands = new Operand[RuleSyntax.OperandsOf(node).Length];
        for (var index = operands.Length - 1; index >= 0; index--)
        {
            operands[index] = _operands.Pop();
            if (operands[index].Kind == OperandKind.Result)
            {
                _resultsAlive--;
            }
        }

        var target = new Operand(OperandKind.Result, _resultsAlive);
        _resultsAlive++;
        _resultSlots = _resultsAlive > _resultSlots ? _resultsAlive : _resultSlots;
        _steps.Add(new Draft(OperationOf(node), target, [.. operands], node.Position));
        _operands.Push(target);
    }

    private RuleOperation OperationOf(RuleSyntax node) => node switch
    {
        RuleUnary unary => unary.Operator == RuleUnaryOperator.Negate ? RuleOperation.Negate : RuleOperation.Not,
        RuleCall call => RuleFunctions.Named(call.Function)[0].Operation,
        _ => OperationOf(((RuleBinary)node).Operator, _rule.TypeOf(((RuleBinary)node).Left) == RuleValueType.Fixed64),
    };

    private RuleStep Placed(Draft step) => new(
        step.Operation,
        step.Target is { } target ? SlotOf(target) : RuleStep.NoTarget,
        [.. step.Operands.Select(SlotOf)],
        step.Position);

    private int SlotOf(Operand operand) => operand.Kind switch
    {
        OperandKind.Constant => operand.Index,
        OperandKind.Value => _constants.Count + operand.Index,
        _ => _constants.Count + _values.Count + operand.Index,
    };

    private int DeepestBracket()
    {
        var open = 0;
        var deepest = 0;
        foreach (var step in _steps)
        {
            if (step.Operation is RuleOperation.OnlyWhereTrue or RuleOperation.OnlyWhereFalse)
            {
                open++;
                deepest = open > deepest ? open : deepest;
            }
            else if (step.Operation == RuleOperation.EndOnly)
            {
                open--;
            }
        }

        return deepest;
    }

    [StructLayout(LayoutKind.Auto)]
    private readonly record struct Operand(OperandKind Kind, int Index);

    // A step before its slots are numbered: the constants and values are counted only when the walk ends.
    private sealed record Draft(
        RuleOperation Operation, Operand? Target, ImmutableArray<Operand> Operands, RulePosition Position);
}
