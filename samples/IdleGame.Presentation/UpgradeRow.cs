// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;
using Economicon.UI;

namespace IdleGame.Presentation;

/// <summary>
/// One upgrade as a screen shows it: what content calls it, what it costs and whether the player has bought
/// it. Whether it is bought is a whole number because a row of a bound list holds its numbers that way, so a
/// screen reads it as the one or the nothing it is.
/// </summary>
[StructLayout(LayoutKind.Sequential)]
public struct UpgradeRow
{
    /// <summary>What the upgrade's def calls it, which is the name a screen shows the row by.</summary>
    public CellWords Name;

    /// <summary>What buying it costs, which its def says and no tick changes.</summary>
    public long Cost;

    /// <summary>One once the player has bought it, and nothing until then.</summary>
    public long Bought;
}
