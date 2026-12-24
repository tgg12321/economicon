// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;

namespace Economicon.UI;

/// <summary>
/// One cell of one row a <see cref="ScreenCopy"/> holds: its value as a run of the copy's own character
/// buffer, so that copying the same screen again writes over what is there and allocates nothing.
/// </summary>
[StructLayout(LayoutKind.Auto)]
internal struct CopiedCell
{
    public int TextAt;
    public int TextLength;
}
