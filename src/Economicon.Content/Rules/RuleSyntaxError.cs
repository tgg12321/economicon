// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Content;

/// <summary>The first fault in a rule's text: what kind it is, where it is and what to do about it.</summary>
public sealed class RuleSyntaxError
{
    internal RuleSyntaxError(RuleSyntaxErrorKind kind, RulePosition position, string message)
    {
        Kind = kind;
        Position = position;
        Message = message;
    }

    public RuleSyntaxErrorKind Kind { get; }

    /// <summary>The faulty character's place in the content file the rule came from.</summary>
    public RulePosition Position { get; }

    public string Message { get; }
}
