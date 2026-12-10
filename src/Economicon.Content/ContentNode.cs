// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;

namespace Economicon.Content;

/// <summary>
/// One value of a file, as a record in the file's table: 28 bytes, no object header and no reference, so a
/// 7 MB file costs 18 MB of tree instead of the 275 MB an object per value costs (work/m3-content-packs,
/// T1). Pack and path are held once on the file, not here; the text is a slice of the file's bytes, so a
/// number keeps the digits that were written and nothing parses it.
/// </summary>
[StructLayout(LayoutKind.Auto)]
internal struct ContentNode
{
    internal ContentValueKind Kind;
    internal int Line;
    internal int Column;
    internal int TextStart;
    internal int TextLength;
    internal int ChildStart;
    internal int ChildCount;
}
