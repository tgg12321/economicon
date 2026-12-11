// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using System.Globalization;

namespace Economicon.Content;

/// <summary>
/// One parse of one rule's text, by recursive descent over the grammar the syntax decision fixed
/// (work/m3-rules-compile/progress.md, T1), loosest level first:
/// <code>
/// rule        = or ;
/// or          = and  { "or"  and } ;
/// and         = not  { "and" not } ;
/// not         = "not" not | comparison ;
/// comparison  = sum [ ( "&lt;" | "&lt;=" | "&gt;" | "&gt;=" | "==" | "!=" ) sum ] ;
/// sum         = product { ( "+" | "-" ) product } ;
/// product     = unary   { ( "*" | "/" | "//" ) unary } ;
/// unary       = "-" unary | primary ;
/// primary     = NUMBER | "true" | "false" | call | REFERENCE | "(" rule ")" ;
/// call        = NAME "(" [ rule { "," rule } ] ")" ;
/// </code>
/// A method returns null once the first fault is recorded, and every caller passes the null straight up, so
/// nothing is read after a fault and no second error can follow from the first.
/// </summary>
internal sealed class RuleGrammar
{
    private readonly string _text;
    private readonly RulePosition _start;
    private readonly RuleColumns _columns;

    // The token the grammar is looking at: read, not yet accepted.
    private RuleToken _next;
    private int _depth;

    public RuleGrammar(string text, RulePosition start, RuleColumns columns)
    {
        _text = text;
        _start = start;
        _columns = columns;
    }

    public RuleSyntaxError? Error { get; private set; }

    public RuleSyntax? ParseRule()
    {
        if (_text.Length > RuleParser.MaxLength)
        {
            return Fail(
                RuleSyntaxErrorKind.TooLong,
                0,
                string.Create(
                    CultureInfo.InvariantCulture,
                    $"the rule is {_text.Length} characters, over the limit of {RuleParser.MaxLength}"));
        }

        _next = RuleScanner.Read(_text, 0);
        var rule = ParseChain(Chain.Or);
        if (rule is null || _next.Kind == RuleTokenKind.End)
        {
            return rule;
        }

        return _next.Kind == RuleTokenKind.RightParenthesis
            ? Fail(RuleSyntaxErrorKind.UnbalancedParenthesis, _next.Start, "this ')' has no '(' before it")
            : FailAtUnexpectedToken("an operator");
    }

    // The four levels whose operators group left to right: read one operand, then an operator and another
    // operand for as long as the next token is one of the level's operators.
    private RuleSyntax? ParseChain(Chain chain)
    {
        var left = ParseOperandOf(chain);
        while (left is not null && OperatorOf(chain, _next.Kind) is { } @operator)
        {
            var position = PositionAt(_next.Start);
            Accept();
            var right = ParseOperandOf(chain);
            left = right is null ? null : new RuleBinary(position, @operator, left, right);
        }

        return left;
    }

    private RuleSyntax? ParseOperandOf(Chain chain) => chain switch
    {
        Chain.Or => ParseChain(Chain.And),
        Chain.And => ParseNot(),
        Chain.Sum => ParseChain(Chain.Product),
        _ => ParseUnary(),
    };

    private static RuleBinaryOperator? OperatorOf(Chain chain, RuleTokenKind kind) => (chain, kind) switch
    {
        (Chain.Or, RuleTokenKind.Or) => RuleBinaryOperator.Or,
        (Chain.And, RuleTokenKind.And) => RuleBinaryOperator.And,
        (Chain.Sum, RuleTokenKind.Plus) => RuleBinaryOperator.Add,
        (Chain.Sum, RuleTokenKind.Minus) => RuleBinaryOperator.Subtract,
        (Chain.Product, RuleTokenKind.Star) => RuleBinaryOperator.Multiply,
        (Chain.Product, RuleTokenKind.Slash) => RuleBinaryOperator.Divide,
        (Chain.Product, RuleTokenKind.SlashSlash) => RuleBinaryOperator.FloorDivide,
        _ => null,
    };

    private RuleSyntax? ParseNot()
    {
        if (_next.Kind != RuleTokenKind.Not)
        {
            return ParseComparison();
        }

        var not = _next;
        if (!TryGoDeeper(not.Start))
        {
            return null;
        }

        Accept();
        var operand = ParseNot();
        _depth--;
        return operand is null ? null : new RuleUnary(PositionAt(not.Start), RuleUnaryOperator.Not, operand);
    }

    private RuleSyntax? ParseComparison()
    {
        var left = ParseChain(Chain.Sum);
        if (left is null || ComparisonOf(_next.Kind) is not { } comparison)
        {
            return left;
        }

        var position = PositionAt(_next.Start);
        Accept();
        var right = ParseChain(Chain.Sum);
        if (right is null)
        {
            return null;
        }

        // The grammar would simply stop here and leave the second comparison as an unexpected token; this
        // says what is wrong instead. (a < b) < c could never type-check, and a == b == c would compare a
        // bool with c, which is never what was meant.
        return ComparisonOf(_next.Kind) is null
            ? new RuleBinary(position, comparison, left, right)
            : Fail(
                RuleSyntaxErrorKind.ChainedComparison,
                _next.Start,
                "comparisons do not chain; join two comparisons with 'and', or put one in parentheses");
    }

    private static RuleBinaryOperator? ComparisonOf(RuleTokenKind kind) => kind switch
    {
        RuleTokenKind.Less => RuleBinaryOperator.Less,
        RuleTokenKind.LessOrEqual => RuleBinaryOperator.LessOrEqual,
        RuleTokenKind.Greater => RuleBinaryOperator.Greater,
        RuleTokenKind.GreaterOrEqual => RuleBinaryOperator.GreaterOrEqual,
        RuleTokenKind.EqualEqual => RuleBinaryOperator.Equal,
        RuleTokenKind.NotEqual => RuleBinaryOperator.NotEqual,
        _ => null,
    };

    private RuleSyntax? ParseUnary()
    {
        if (_next.Kind != RuleTokenKind.Minus)
        {
            return ParsePrimary();
        }

        var minus = _next;
        Accept();

        // A minus straight before a number is that number's sign, not an operator on it: it is the only
        // way to write the lowest long, whose digits alone are one past the highest.
        if (_next.Kind is RuleTokenKind.WholeNumber or RuleTokenKind.PointNumber)
        {
            return ParseNumber(minus.Start);
        }

        if (!TryGoDeeper(minus.Start))
        {
            return null;
        }

        var operand = ParseUnary();
        _depth--;
        return operand is null ? null : new RuleUnary(PositionAt(minus.Start), RuleUnaryOperator.Negate, operand);
    }

    private RuleSyntax? ParsePrimary()
    {
        var token = _next;
        switch (token.Kind)
        {
            case RuleTokenKind.WholeNumber or RuleTokenKind.PointNumber:
                return ParseNumber(token.Start);
            case RuleTokenKind.True or RuleTokenKind.False:
                Accept();
                return new RuleBoolLiteral(PositionAt(token.Start), token.Kind == RuleTokenKind.True);
            case RuleTokenKind.LeftParenthesis:
                return ParseGroup();
            case RuleTokenKind.Name or RuleTokenKind.DottedName:
                Accept();
                return token.Kind == RuleTokenKind.Name && _next.Kind == RuleTokenKind.LeftParenthesis
                    ? ParseCall(token)
                    : new RuleReference(PositionAt(token.Start), TextOf(token));
            case RuleTokenKind.End:
                return Fail(RuleSyntaxErrorKind.UnexpectedEnd, token.Start, "the rule ends where a value is expected");
            case RuleTokenKind.Fault:
                return Fail(token.FaultKind, token.Start, token.FaultMessage);
            default:
                return Fail(
                    RuleSyntaxErrorKind.MissingOperand,
                    token.Start,
                    $"a value is expected before '{TextOf(token)}'");
        }
    }

    // The number at the next token, with the minus before it when signStart is not the number's own start.
    private RuleSyntax? ParseNumber(int signStart)
    {
        var number = _next;
        var written = signStart == number.Start ? TextOf(number) : "-" + TextOf(number);
        var position = PositionAt(signStart);
        Accept();
        if (number.Kind == RuleTokenKind.PointNumber)
        {
            return new RuleFixedLiteral(position, written);
        }

        return long.TryParse(written, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var value)
            ? new RuleLongLiteral(position, value)
            : Fail(
                RuleSyntaxErrorKind.IntegerOutOfRange,
                signStart,
                string.Create(
                    CultureInfo.InvariantCulture,
                    $"{written} is outside the range of a whole number, {long.MinValue} to {long.MaxValue}"));
    }

    private RuleSyntax? ParseGroup()
    {
        var open = _next;
        if (!TryGoDeeper(open.Start))
        {
            return null;
        }

        Accept();
        var inner = ParseChain(Chain.Or);
        _depth--;
        return inner is not null && TryAcceptClosing(open.Start, "an operator or ')'") ? inner : null;
    }

    private RuleCall? ParseCall(RuleToken function)
    {
        var open = _next;
        if (!TryGoDeeper(open.Start))
        {
            return null;
        }

        Accept();
        var arguments = ImmutableArray.CreateBuilder<RuleSyntax>();
        while (_next.Kind != RuleTokenKind.RightParenthesis || arguments.Count > 0)
        {
            var argument = ParseChain(Chain.Or);
            if (argument is null)
            {
                return null;
            }

            arguments.Add(argument);
            if (_next.Kind != RuleTokenKind.Comma)
            {
                break;
            }

            Accept();
        }

        _depth--;
        return TryAcceptClosing(open.Start, "an operator, ',' or ')'")
            ? new RuleCall(PositionAt(function.Start), TextOf(function), arguments.ToImmutable())
            : null;
    }

    private bool TryAcceptClosing(int openStart, string expected)
    {
        if (_next.Kind == RuleTokenKind.RightParenthesis)
        {
            Accept();
            return true;
        }

        if (_next.Kind == RuleTokenKind.End)
        {
            Fail(RuleSyntaxErrorKind.UnbalancedParenthesis, openStart, "this '(' is never closed");
        }
        else
        {
            FailAtUnexpectedToken(expected);
        }

        return false;
    }

    // The next token is neither what continues the rule nor what ends it.
    private RuleSyntax? FailAtUnexpectedToken(string expected) => _next.Kind == RuleTokenKind.Fault
        ? Fail(_next.FaultKind, _next.Start, _next.FaultMessage)
        : Fail(
            RuleSyntaxErrorKind.UnexpectedToken,
            _next.Start,
            $"{expected} is expected before '{TextOf(_next)}'");

    // One level further in: parentheses, a prefix operator or a call's arguments. Every level the parser
    // goes down is a run of calls on the stack, and a pack's text decides how many there are, so the count
    // is checked before the calls are made.
    private bool TryGoDeeper(int offset)
    {
        if (_depth == RuleParser.MaxDepth)
        {
            Fail(
                RuleSyntaxErrorKind.TooDeep,
                offset,
                string.Create(
                    CultureInfo.InvariantCulture,
                    $"the rule nests deeper than the limit of {RuleParser.MaxDepth} levels"));
            return false;
        }

        _depth++;
        return true;
    }

    private void Accept() => _next = RuleScanner.Read(_text, _next.End);

    private string TextOf(RuleToken token) => _text.Substring(token.Start, token.Length);

    private RulePosition PositionAt(int offset) =>
        _start with { Column = _start.Column + _columns.OffsetOf(offset) };

    private RuleSyntax? Fail(RuleSyntaxErrorKind kind, int offset, string message)
    {
        Error = new RuleSyntaxError(kind, PositionAt(offset), message);
        return null;
    }

    private enum Chain
    {
        Or,
        And,
        Sum,
        Product,
    }
}
