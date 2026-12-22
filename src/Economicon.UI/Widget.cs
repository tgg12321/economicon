// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;

namespace Economicon.UI;

/// <summary>
/// One widget of a <see cref="WidgetTree"/>: what kind it is, what it carries, which children it holds and
/// the box the last layout gave it. The tree keeps these in one flat array, a parent before its children.
/// </summary>
[StructLayout(LayoutKind.Auto)]
internal struct Widget
{
    public int FirstChild;
    public int ChildCount;
    public int Kind;
    public int Payload;
    public WidgetLayout Layout;
    public LaidOutRect Rectangle;
}
