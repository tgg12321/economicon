// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Content;

/// <summary>An effect one def carries, compiled, and where its def file wrote it.</summary>
/// <param name="Def">The def that carries the effect.</param>
/// <param name="Field">The field of the def the effect is in, as a bound field names it.</param>
/// <param name="Where">Where the effect's record opens.</param>
/// <param name="Effect">The compiled effect.</param>
public sealed record DefEffect(NamespacedId Def, string Field, RulePosition Where, CompiledEffect Effect);
