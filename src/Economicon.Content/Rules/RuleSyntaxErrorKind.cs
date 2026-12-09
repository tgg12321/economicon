// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Content;

/// <summary>The ways a rule's text can fail to be a rule.</summary>
public enum RuleSyntaxErrorKind
{
    /// <summary>A character the syntax has no use for, such as <c>%</c>, a quote or a lone <c>=</c>.</summary>
    ForbiddenCharacter,

    /// <summary>The rule ends where a value is still expected.</summary>
    UnexpectedEnd,

    /// <summary>A <c>(</c> that is never closed, or a <c>)</c> that closes nothing.</summary>
    UnbalancedParenthesis,

    /// <summary>An operator, a <c>)</c> or a <c>,</c> where a value is expected.</summary>
    MissingOperand,

    /// <summary>A value or a <c>,</c> where an operator or the end of the rule is expected.</summary>
    UnexpectedToken,

    /// <summary>A second comparison after a first, as in <c>a &lt; b &lt; c</c>.</summary>
    ChainedComparison,

    /// <summary>A number with a point but no digit on one side of it, or run together with a letter.</summary>
    MalformedNumber,

    /// <summary>A whole number outside the range of <see cref="long"/>.</summary>
    IntegerOutOfRange,

    /// <summary>A name with a dot that nothing follows, <c>self</c> with no field, or <c>self</c> with two.</summary>
    MalformedName,

    /// <summary>The rule has more characters than <see cref="RuleParser.MaxLength"/>.</summary>
    TooLong,

    /// <summary>The rule nests deeper than <see cref="RuleParser.MaxDepth"/>.</summary>
    TooDeep,
}
