// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Sim;

/// <summary>Which of the two states a difference belongs to.</summary>
public enum StateDifferenceSide
{
    /// <summary>Both states hold the thing and what they hold differs.</summary>
    Both,

    /// <summary>Only the first state holds it.</summary>
    TheFirst,

    /// <summary>Only the second state holds it.</summary>
    TheSecond,
}
