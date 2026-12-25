// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;

namespace Economicon.UI;

/// <summary>
/// A hold on one widget that survives the screen being rebuilt. A widget's index is reused as soon as the
/// tree is cleared and filled again, so anything that remembers a widget between frames - what the pointer is
/// over, what is pressed, which row is selected - remembers it as a handle, and the tree answers
/// <see cref="WidgetTree.NoWidget"/> for a handle whose widget is gone rather than the widget that took its
/// index. A handle is asked only of the tree that gave it: every tree counts its widgets from the start, so
/// in another tree the same handle is a widget of that one.
/// </summary>
/// <param name="Widget">The index the widget had.</param>
/// <param name="Serial">
/// The number the tree gave that widget, counted up once per widget and never given out twice by that tree.
/// </param>
[StructLayout(LayoutKind.Auto)]
public readonly record struct WidgetHandle(int Widget, int Serial)
{
    /// <summary>A handle on no widget, which every tree answers <see cref="WidgetTree.NoWidget"/> for.</summary>
    public static WidgetHandle None => default;
}
