// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.UI;

/// <summary>
/// Which of the engine's two exact numbers a field holds. There is no third: a count is a whole number and a
/// price is a fixed-point step, because those are the only numbers a simulation's state is kept in
/// (.claude/rules/determinism.md).
/// </summary>
public enum NumberKind
{
    /// <summary>A count or an amount of money, held as a <see cref="long"/>.</summary>
    WholeNumber,

    /// <summary>A price, a rate or a ratio, held as a <see cref="Fixed64"/>.</summary>
    Step,
}
