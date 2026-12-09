// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Content;

/// <summary>A rule the type checker accepted: its syntax tree with the type of every node.</summary>
public sealed class CheckedRule
{
    private readonly Dictionary<RuleSyntax, RuleValueType> _types;

    internal CheckedRule(
        RuleSyntax syntax, RuleValueType type, Dictionary<RuleSyntax, RuleValueType> types, RuleValueCatalogue catalogue)
    {
        Syntax = syntax;
        Type = type;
        _types = types;
        Catalogue = catalogue;
    }

    public RuleSyntax Syntax { get; }

    /// <summary>The type of the rule's result.</summary>
    public RuleValueType Type { get; }

    /// <summary>The catalogue every name in the rule was found in.</summary>
    internal RuleValueCatalogue Catalogue { get; }

    /// <summary>The type of one node of <see cref="Syntax"/>.</summary>
    public RuleValueType TypeOf(RuleSyntax node)
    {
        ArgumentNullException.ThrowIfNull(node);
        return _types.TryGetValue(node, out var type)
            ? type
            : throw new ArgumentException($"'{node}' is not a node of this rule.", nameof(node));
    }
}
