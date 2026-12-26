// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;
using Economicon.Core;
using Economicon.UI;

namespace IdleGame.Presentation;

/// <summary>
/// One good as a screen shows it: what content calls it, how many units are in stock and what one of them
/// sells for now. One field a column, in the order a screen shows them, and the fields are the widths the
/// publication's own columns are, so a comparison of two rows reads no padding between them as a change.
/// </summary>
[StructLayout(LayoutKind.Sequential)]
public struct GoodRow
{
    /// <summary>What the good's def calls it, which is the name a screen shows the row by.</summary>
    public CellWords Name;

    /// <summary>How many units of the good the game holds.</summary>
    public long Stock;

    /// <summary>What a unit of it sells for at the moment.</summary>
    public Fixed64 Price;
}
