// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Content;

/// <summary>What an effect does to its target.</summary>
public enum RuleEffectKind
{
    /// <summary><c>set</c>: the target becomes its value.</summary>
    Set,

    /// <summary><c>add</c>: adds its value to the target, which must be a number.</summary>
    Add,
}
