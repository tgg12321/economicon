// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Content;

/// <summary>
/// One field of a def type that carries a rule: its name as a def file writes it, what kind of rule it holds,
/// the result a formula in it must give, whether the field is a list of them, and how to read it off a bound
/// def.
/// </summary>
internal sealed record DefRulePlace(
    string Name, RuleFieldKind Kind, RuleValueType Result, bool IsList, Func<object, object?> Get);
