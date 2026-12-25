// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;

namespace IdleGame.Presentation;

/// <summary>
/// One kind of workshop as a screen shows it: how many of that kind stand and what the next one costs. One
/// field a column, in the order a screen shows them.
/// </summary>
[StructLayout(LayoutKind.Sequential)]
public struct KindRow
{
    /// <summary>How many workshops of the kind stand.</summary>
    public long Standing;

    /// <summary>What buying the next one of them costs.</summary>
    public long NextCost;
}
