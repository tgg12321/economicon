// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Content;

internal enum RuleTokenKind
{
    End,

    // A character or a run of them that is no token at all; the token says what is wrong with it.
    Fault,
    WholeNumber,
    PointNumber,

    // One name with no dot: a reference, or a function's name when a parenthesis follows.
    Name,
    DottedName,
    And,
    Or,
    Not,
    True,
    False,
    Plus,
    Minus,
    Star,
    Slash,
    SlashSlash,
    Less,
    LessOrEqual,
    Greater,
    GreaterOrEqual,
    EqualEqual,
    NotEqual,
    LeftParenthesis,
    RightParenthesis,
    Comma,
}
