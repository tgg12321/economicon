// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using System.Globalization;
using Economicon.Core;

namespace Economicon.Content;

/// <summary>
/// One walk over one rule's syntax tree that gives every node its type, operands before the operator that
/// takes them. A node with a fault has no type, and whatever holds it is then not checked, so a fault is
/// reported once and nothing that follows from it; the rest of the rule is still checked.
/// <para>
/// The walk keeps its own list of what is left to visit and never calls itself: a rule is untrusted text,
/// and a chain such as <c>1 + 1 + 1</c> is a tree as tall as the chain is long, up to 512 operators in a
/// rule of the longest length (measured: walking it by recursion overflows a 128 KB stack in a Debug build).
/// </para>
/// </summary>
internal sealed class RuleExpressionChecker
{
    private readonly RuleValueCatalogue _catalogue;
    private readonly List<RuleTypeError> _faults;
    private readonly Dictionary<RuleSyntax, RuleValueType> _types = [];

    public RuleExpressionChecker(RuleValueCatalogue catalogue, List<RuleTypeError> faults)
    {
        _catalogue = catalogue;
        _faults = faults;
    }

    /// <summary>The rule with its types, or null when a fault in it was added to the faults.</summary>
    public CheckedRule? Check(RuleSyntax tree)
    {
        // A node with operands is visited twice: once to put its operands ahead of it, the left one first,
        // and again when they have their types.
        var pending = new Stack<(RuleSyntax Node, bool OperandsTyped)>();
        pending.Push((tree, false));
        while (pending.TryPop(out var visit))
        {
            var operands = visit.OperandsTyped ? [] : RuleSyntax.OperandsOf(visit.Node);
            if (operands.IsEmpty)
            {
                GiveType(visit.Node);
                continue;
            }

            pending.Push((visit.Node, true));
            for (var index = operands.Length - 1; index >= 0; index--)
            {
                pending.Push((operands[index], false));
            }
        }

        return TypeOf(tree) is { } type ? new CheckedRule(tree, type, _types, _catalogue) : null;
    }

    private void GiveType(RuleSyntax node)
    {
        RuleValueType? type = node switch
        {
            RuleLongLiteral => RuleValueType.Whole,
            RuleFixedLiteral literal => TypeOfFixed(literal),
            RuleBoolLiteral => RuleValueType.Bool,
            RuleReference reference => TypeOfReference(reference),
            RuleUnary unary => TypeOfUnary(unary),
            RuleCall call => TypeOfCall(call),
            _ => TypeOfBinary((RuleBinary)node),
        };
        if (type is { } known)
        {
            _types[node] = known;
        }
    }

    // The conversion is the exact decimal parser's, so a literal no Fixed64 holds is found here rather than
    // when the rule is compiled, and every fault of a rule is a syntax error or a type error.
    private RuleValueType? TypeOfFixed(RuleFixedLiteral literal) =>
        literal.TryConvert(out _, out var fault)
            ? RuleValueType.Fixed64
            : Fault(
                RuleTypeErrorKind.NumberOutOfRange,
                literal.Position,
                $"'{literal.Text}' is not a number this engine holds: {NumberText.SaidPlainly(fault)}");

    /// <summary>The type an operand was given, or null when it has a fault.</summary>
    private RuleValueType? TypeOf(RuleSyntax operand) => _types.TryGetValue(operand, out var type) ? type : null;

    private RuleValueType? TypeOfReference(RuleReference reference)
    {
        if (reference.Name.StartsWith(RuleReference.OwnFieldPrefix, StringComparison.Ordinal))
        {
            return TypeOfOwnField(reference);
        }

        if (!_catalogue.TryFind(reference.Name, out var value))
        {
            return Fault(RuleTypeErrorKind.UnknownName, reference.Position, $"no value named '{reference.Name}' is registered");
        }

        return value.Readable
            ? value.Type
            : Fault(
                RuleTypeErrorKind.NotReadable,
                reference.Position,
                $"'{reference.Name}' is registered, but rules may not read it");
    }

    // A field of the def that carries the rule. It is checked against that def type, so a name no field
    // carries, and a field of a kind no rule can read, each name the field and the def.
    private RuleValueType? TypeOfOwnField(RuleReference reference)
    {
        var name = reference.Name[RuleReference.OwnFieldPrefix.Length..];
        if (_catalogue.DefFields is not { } def)
        {
            return Fault(
                RuleTypeErrorKind.UnknownName,
                reference.Position,
                $"'{reference.Name}' names a field of the def that carries the rule, and this rule is in no def");
        }

        if (!def.TryFind(name, out var field))
        {
            return Fault(
                RuleTypeErrorKind.UnknownName,
                reference.Position,
                $"'{def.Id}' has no field '{name}', so there is nothing for '{reference.Name}' to read");
        }

        return field.Type ?? Fault(
            RuleTypeErrorKind.FieldNotAValue,
            reference.Position,
            $"the field '{name}' of '{def.TypeId}' is not a Fixed64, a long or a bool, so no rule can read it");
    }

    private RuleValueType? TypeOfUnary(RuleUnary unary)
    {
        if (TypeOf(unary.Operand) is not { } operand)
        {
            return null;
        }

        var negates = unary.Operator == RuleUnaryOperator.Negate;
        if (negates == IsNumber(operand))
        {
            return operand;
        }

        return Fault(
            RuleTypeErrorKind.OperatorNotForType,
            unary.Position,
            negates
                ? $"'-' takes a long or a Fixed64, not a {RuleValueTypeNames.Of(operand)}"
                : $"'not' takes a bool, not a {RuleValueTypeNames.Of(operand)}");
    }

    private RuleValueType? TypeOfBinary(RuleBinary binary)
    {
        if (TypeOf(binary.Left) is not { } left || TypeOf(binary.Right) is not { } right)
        {
            return null;
        }

        if (!Takes(binary.Operator, left))
        {
            return Fault(RuleTypeErrorKind.OperatorNotForType, binary.Position, NotTaken(binary.Operator, "left", left));
        }

        if (!Takes(binary.Operator, right))
        {
            return Fault(RuleTypeErrorKind.OperatorNotForType, binary.Position, NotTaken(binary.Operator, "right", right));
        }

        if (left != right)
        {
            return Fault(
                RuleTypeErrorKind.MixedOperands,
                binary.Position,
                $"'{RuleBinary.Symbol(binary.Operator)}' has a {RuleValueTypeNames.Of(left)} on its left and a "
                + $"{RuleValueTypeNames.Of(right)} on its right; both sides must be the same type"
                + RuleWholeDivision.HintFor([binary.Left, binary.Right], TypeOf)
                + WholeNumberHint(binary, left, right));
        }

        return binary.Operator switch
        {
            // A quotient with a fraction, whatever the two types: Python 3's and Lua 5.3's '/' (questions.md,
            // A5, reversed 2026-12-10). '//' is the whole-number division.
            RuleBinaryOperator.Divide => RuleValueType.Fixed64,
            _ when IsArithmetic(binary.Operator) => left,
            _ => RuleValueType.Bool,
        };
    }

    private static bool IsArithmetic(RuleBinaryOperator @operator) =>
        @operator is RuleBinaryOperator.Add or RuleBinaryOperator.Subtract
            or RuleBinaryOperator.Multiply or RuleBinaryOperator.FloorDivide;

    // + - * / and the four orderings take numbers, 'and' and 'or' take bools, == and != take anything.
    private static bool Takes(RuleBinaryOperator @operator, RuleValueType operand) => @operator switch
    {
        RuleBinaryOperator.Equal or RuleBinaryOperator.NotEqual => true,
        RuleBinaryOperator.And or RuleBinaryOperator.Or => operand == RuleValueType.Bool,
        _ => IsNumber(operand),
    };

    private static string NotTaken(RuleBinaryOperator @operator, string side, RuleValueType operand)
    {
        var takes = @operator is RuleBinaryOperator.And or RuleBinaryOperator.Or
            ? "a bool on each side"
            : "two long or two Fixed64 values";
        return $"'{RuleBinary.Symbol(@operator)}' takes {takes}; its {side} side is a {RuleValueTypeNames.Of(operand)}";
    }

    // The commonest mix is a whole number written beside a Fixed64, and nothing converts one to the other.
    private static string WholeNumberHint(RuleBinary binary, RuleValueType left, RuleValueType right)
    {
        var literal = (left, right) switch
        {
            (RuleValueType.Whole, RuleValueType.Fixed64) => binary.Left as RuleLongLiteral,
            (RuleValueType.Fixed64, RuleValueType.Whole) => binary.Right as RuleLongLiteral,
            _ => null,
        };
        return literal is null ? string.Empty : $"; write {literal}.0 to make {literal} a Fixed64";
    }

    private RuleValueType? TypeOfCall(RuleCall call)
    {
        var overloads = RuleFunctions.Named(call.Function);
        if (overloads.IsEmpty)
        {
            return Fault(
                RuleTypeErrorKind.UnknownFunction,
                call.Position,
                $"there is no function '{call.Function}'; the functions are {RuleFunctions.Names}");
        }

        var taken = overloads[0].Parameters.Length;
        var given = call.Arguments.Length;
        return taken == given
            ? TypeOfOverload(call, overloads)
            : Fault(
                RuleTypeErrorKind.WrongArgumentCount,
                call.Position,
                string.Create(
                    CultureInfo.InvariantCulture,
                    $"'{call.Function}' takes {taken} argument{(taken == 1 ? string.Empty : "s")}, not {given}"));
    }

    // Narrows the overloads one argument at a time, so the fault is at the first argument that no overload
    // fitting the arguments before it can take.
    private RuleValueType? TypeOfOverload(RuleCall call, ImmutableArray<RuleFunction> overloads)
    {
        var fitting = overloads;
        for (var index = 0; index < call.Arguments.Length; index++)
        {
            if (TypeOf(call.Arguments[index]) is not { } given)
            {
                return null;
            }

            var parameter = index;
            fitting = fitting.RemoveAll(overload => overload.Parameters[parameter] != given);
            if (fitting.IsEmpty)
            {
                return Fault(
                    RuleTypeErrorKind.WrongArgumentType,
                    call.Arguments[index].Position,
                    string.Create(
                        CultureInfo.InvariantCulture,
                        $"argument {index + 1} of '{call.Function}' is a {RuleValueTypeNames.Of(given)}; "
                        + $"'{call.Function}' takes {Signatures(overloads)}")
                    + RuleWholeDivision.HintFor(call.Arguments[..(index + 1)], TypeOf));
            }
        }

        return fitting[0].Result;
    }

    private static string Signatures(ImmutableArray<RuleFunction> overloads) =>
        string.Join(
            " or ",
            overloads.Select(overload => $"({string.Join(", ", overload.Parameters.Select(RuleValueTypeNames.Of))})"));

    private static bool IsNumber(RuleValueType type) => type != RuleValueType.Bool;

    private RuleValueType? Fault(RuleTypeErrorKind kind, RulePosition position, string message)
    {
        _faults.Add(new RuleTypeError(kind, position, message));
        return null;
    }
}
