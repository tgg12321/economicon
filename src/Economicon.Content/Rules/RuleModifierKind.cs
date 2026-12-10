// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Content;

/// <summary>What a modifier does to its target.</summary>
public enum RuleModifierKind
{
    /// <summary><c>add</c>: adds its value to the target.</summary>
    Add,

    /// <summary><c>multiply</c>: multiplies the target by its value.</summary>
    Multiply,
}
