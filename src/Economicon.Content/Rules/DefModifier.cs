// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Content;

/// <summary>A modifier one def carries, compiled, and where its def file wrote it.</summary>
/// <param name="Def">The def that carries the modifier.</param>
/// <param name="Field">The field of the def the modifier is in, as a bound field names it.</param>
/// <param name="Where">Where the modifier's record opens.</param>
/// <param name="Modifier">The compiled modifier.</param>
public sealed record DefModifier(
    NamespacedId Def, string Field, RulePosition Where, CompiledModifier Modifier);
