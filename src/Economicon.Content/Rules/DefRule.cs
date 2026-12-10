// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Content;

/// <summary>A formula or a condition one def carries, compiled, and where its def file wrote it.</summary>
/// <param name="Def">The def that carries the rule.</param>
/// <param name="Field">The field of the def the rule is in, as a bound field names it.</param>
/// <param name="Kind">Whether the field is a formula or a condition.</param>
/// <param name="Where">Where the rule's first character is.</param>
/// <param name="Rule">The compiled rule.</param>
public sealed record DefRule(
    NamespacedId Def, string Field, RuleFieldKind Kind, RulePosition Where, CompiledRule Rule);
