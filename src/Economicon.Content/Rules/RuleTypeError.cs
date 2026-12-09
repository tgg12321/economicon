// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Content;

/// <summary>A fault in a rule that parses: what kind it is, where it is, and the types or names involved.</summary>
public sealed class RuleTypeError
{
    internal RuleTypeError(RuleTypeErrorKind kind, RulePosition position, string message)
    {
        Kind = kind;
        Position = position;
        Message = message;
    }

    public RuleTypeErrorKind Kind { get; }

    /// <summary>The faulty part's place in the content file the rule came from.</summary>
    public RulePosition Position { get; }

    public string Message { get; }
}
