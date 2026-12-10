// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Content;

/// <summary>
/// A value a rule names: <c>self.field</c> for a field of the def that carries the rule, anything else for a
/// value a module registered.
/// </summary>
public sealed class RuleReference : RuleSyntax
{
    /// <summary>What a name of a field of the def that carries the rule starts with.</summary>
    internal const string OwnFieldPrefix = "self.";


    internal RuleReference(RulePosition position, string name)
        : base(position) => Name = name;

    /// <summary>The whole name as written, its dots included.</summary>
    public string Name { get; }

    public override string ToString() => Name;
}
