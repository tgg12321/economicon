// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Content;

/// <summary>
/// One token of a rule's text: its kind and the characters it covers. A <see cref="RuleTokenKind.Fault"/>
/// starts at the faulty character and carries what is wrong with it.
/// </summary>
internal readonly record struct RuleToken(
    RuleTokenKind Kind,
    int Start,
    int Length,
    RuleSyntaxErrorKind FaultKind = default,
    string FaultMessage = "")
{
    public int End => Start + Length;

    public static RuleToken Fault(RuleSyntaxErrorKind kind, int offset, string message) =>
        new(RuleTokenKind.Fault, offset, 1, kind, message);
}
