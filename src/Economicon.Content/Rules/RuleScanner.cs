// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;

namespace Economicon.Content;

/// <summary>
/// Reads one token of a rule's text at a time. The grammar asks for the next token only once it has accepted
/// everything before it, so a fault here is always the first fault in the rule.
/// </summary>
internal static class RuleScanner
{
    /// <summary>The token that starts at or after <paramref name="offset"/>, past any spaces and tabs.</summary>
    public static RuleToken Read(string text, int offset)
    {
        while (offset < text.Length && text[offset] is ' ' or '\t')
        {
            offset++;
        }

        if (offset == text.Length)
        {
            return new RuleToken(RuleTokenKind.End, offset, 0);
        }

        var first = text[offset];
        if (char.IsAsciiDigit(first))
        {
            return Number(text, offset);
        }

        return IsNameStart(first) ? Name(text, offset) : Symbol(text, offset);
    }

    private static RuleToken Number(string text, int start)
    {
        var end = PastDigits(text, start);
        var kind = RuleTokenKind.WholeNumber;
        if (At(text, end) == '.')
        {
            if (!char.IsAsciiDigit(At(text, end + 1)))
            {
                return RuleToken.Fault(
                    RuleSyntaxErrorKind.MalformedNumber, end, "a number's point needs a digit after it, as in 5.0");
            }

            end = PastDigits(text, end + 1);
            kind = RuleTokenKind.PointNumber;
        }

        var next = At(text, end);
        if (IsNameStart(next) || next == '.')
        {
            return RuleToken.Fault(
                RuleSyntaxErrorKind.MalformedNumber,
                end,
                $"a number is digits, or digits, a point and digits; '{next}' cannot follow one");
        }

        return new RuleToken(kind, start, end - start);
    }

    private static RuleToken Name(string text, int start)
    {
        var end = PastName(text, start);
        var segments = 1;
        while (At(text, end) == '.')
        {
            if (!IsNameStart(At(text, end + 1)))
            {
                return RuleToken.Fault(
                    RuleSyntaxErrorKind.MalformedName, end, "a name must follow the '.', as in sample.stock");
            }

            if (segments == 2 && text.AsSpan(start).StartsWith("self."))
            {
                return RuleToken.Fault(
                    RuleSyntaxErrorKind.MalformedName,
                    end,
                    "'self' takes one field name, as in self.base; a field of a field cannot be named");
            }

            end = PastName(text, end + 1);
            segments++;
        }

        return segments == 1
            ? Word(text, start, end - start)
            : new RuleToken(RuleTokenKind.DottedName, start, end - start);
    }

    private static RuleToken Word(string text, int start, int length)
    {
        var kind = text.AsSpan(start, length) switch
        {
            "and" => RuleTokenKind.And,
            "or" => RuleTokenKind.Or,
            "not" => RuleTokenKind.Not,
            "true" => RuleTokenKind.True,
            "false" => RuleTokenKind.False,
            "self" => RuleTokenKind.Fault,
            _ => RuleTokenKind.Name,
        };
        return kind == RuleTokenKind.Fault
            ? RuleToken.Fault(
                RuleSyntaxErrorKind.MalformedName, start, "'self' needs a field of the def, as in self.base")
            : new RuleToken(kind, start, length);
    }

    private static RuleToken Symbol(string text, int start)
    {
        var first = text[start];

        // Read before the one-character symbols, so '//' is one token and never two '/' in a row.
        if (first == '/' && At(text, start + 1) == '/')
        {
            return new RuleToken(RuleTokenKind.SlashSlash, start, 2);
        }

        if (OneCharacterSymbol(first) is { } kind)
        {
            return new RuleToken(kind, start, 1);
        }

        var followedByEquals = At(text, start + 1) == '=';
        return first switch
        {
            '<' when followedByEquals => new RuleToken(RuleTokenKind.LessOrEqual, start, 2),
            '>' when followedByEquals => new RuleToken(RuleTokenKind.GreaterOrEqual, start, 2),
            '=' when followedByEquals => new RuleToken(RuleTokenKind.EqualEqual, start, 2),
            '!' when followedByEquals => new RuleToken(RuleTokenKind.NotEqual, start, 2),
            '<' => new RuleToken(RuleTokenKind.Less, start, 1),
            '>' => new RuleToken(RuleTokenKind.Greater, start, 1),
            '.' when char.IsAsciiDigit(At(text, start + 1)) => RuleToken.Fault(
                RuleSyntaxErrorKind.MalformedNumber, start, "a number's point needs a digit before it, as in 0.5"),
            _ => RuleToken.Fault(RuleSyntaxErrorKind.ForbiddenCharacter, start, WhyForbidden(first)),
        };
    }

    private static RuleTokenKind? OneCharacterSymbol(char character) => character switch
    {
        '+' => RuleTokenKind.Plus,
        '-' => RuleTokenKind.Minus,
        '*' => RuleTokenKind.Star,
        '/' => RuleTokenKind.Slash,
        '(' => RuleTokenKind.LeftParenthesis,
        ')' => RuleTokenKind.RightParenthesis,
        ',' => RuleTokenKind.Comma,
        _ => null,
    };

    private static string WhyForbidden(char character) => character switch
    {
        '=' => "'=' alone is not an operator; write '==' to compare",
        '!' => "'!' is not an operator; write 'not', or '!=' to compare",
        '&' => "'&' is not an operator; write 'and'",
        '|' => "'|' is not an operator; write 'or'",
        '%' => "'%' is not an operator a rule has",
        >= '!' and <= '~' => $"'{character}' is not allowed in a rule",
        _ => string.Create(
            CultureInfo.InvariantCulture,
            $"the character U+{(int)character:X4} is not allowed in a rule; a rule is plain ASCII on one line"),
    };

    private static int PastDigits(string text, int offset)
    {
        while (char.IsAsciiDigit(At(text, offset)))
        {
            offset++;
        }

        return offset;
    }

    private static int PastName(string text, int offset)
    {
        while (IsNameStart(At(text, offset)) || char.IsAsciiDigit(At(text, offset)))
        {
            offset++;
        }

        return offset;
    }

    private static bool IsNameStart(char character) => char.IsAsciiLetter(character) || character == '_';

    // The character at an offset, or NUL past the end: NUL is no part of any token, so the end of the text
    // ends every token without a length check at each use.
    private static char At(string text, int offset) => offset < text.Length ? text[offset] : '\0';
}
