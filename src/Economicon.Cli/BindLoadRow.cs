// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;

namespace Economicon.Cli;

/// <summary>
/// One entity of the <c>bind-load</c> world as a table shows it: which entity it is, and the seven values it
/// carries. One field a column, in the order the columns are shown, and all of them whole numbers of the same
/// width, so the struct has no gap between them for a comparison to read as a change and the writer can fill
/// one column by striding over the rows (<see cref="BindLoadView"/>).
/// </summary>
[StructLayout(LayoutKind.Sequential)]
internal struct BindLoadRow
{
    /// <summary>The slot of the entity the row shows.</summary>
    public long Entity;

    public long Value0;
    public long Value1;
    public long Value2;
    public long Value3;
    public long Value4;
    public long Value5;
    public long Value6;
}
