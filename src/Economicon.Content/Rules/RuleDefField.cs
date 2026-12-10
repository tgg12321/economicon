// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Content;

/// <summary>
/// One field of a def as a rule in that def sees it: its name after <c>self.</c>, the type a rule reads it as
/// and its value in the bits the evaluator works in. <see cref="Type"/> is null for a field no rule can read -
/// text, a reference to another def, a list or a nested record - which is a field a rule may still name, so
/// that naming one says what is wrong with it rather than that it does not exist.
/// </summary>
internal readonly record struct RuleDefField(string Name, RuleValueType? Type, long Raw);
