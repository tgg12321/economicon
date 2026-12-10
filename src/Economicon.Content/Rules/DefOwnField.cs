// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Content;

/// <summary>
/// One field of a def type as the rules of that def may name it with <c>self.</c>: its name, the type a rule
/// reads it as (null for a field no rule can read) and how to read it off a bound def.
/// </summary>
internal sealed record DefOwnField(string Name, RuleValueType? Type, Func<object, object?> Get);
