// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;

namespace Economicon.UI.Tests;

/// <summary>
/// A row of the offer list a screen shows as a table: a column of text naming the good, then its stock.
/// </summary>
[StructLayout(LayoutKind.Sequential)]
internal struct Offer
{
    public CellWords Good;

    public long Stock;
}
