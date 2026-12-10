// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Content;

/// <summary>
/// One rule as a def file wrote it: the text to parse, before anything has read it. A def type declares a
/// field of one of the four kinds below, and the kind is what says which result the rule must give.
/// </summary>
public abstract class WrittenRule
{
    private protected WrittenRule(string text, RuleColumns columns)
    {
        Text = text;
        Columns = columns;
    }

    /// <summary>The rule as text, its file's JSON escapes resolved: what the parser reads.</summary>
    public string Text { get; }

    /// <summary>Where each character of <see cref="Text"/> sits in the line of the file that wrote it.</summary>
    internal RuleColumns Columns { get; }

    public override string ToString() => Text;
}
