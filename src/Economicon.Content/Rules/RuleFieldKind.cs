// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Content;

/// <summary>What kind of rule one field of a def carries.</summary>
public enum RuleFieldKind
{
    /// <summary>A formula, giving the type its field declared.</summary>
    Formula,

    /// <summary>A condition, giving <c>true</c> or <c>false</c>.</summary>
    Condition,

    /// <summary>A modifier: adding to or multiplying a registered value, optionally gated.</summary>
    Modifier,

    /// <summary>An effect: setting or adding to a registered value, optionally gated.</summary>
    Effect,
}
