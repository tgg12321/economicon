// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;
using Economicon.Render;

namespace Economicon.UI;

/// <summary>
/// The colours a list draws in, handed in by whoever draws it. A list invents no colour of its own: a game or
/// a mod reads these from its own content and passes them per frame.
/// </summary>
/// <param name="Background">The fill behind the whole list, which an empty list is all that is left of.</param>
/// <param name="RowBackground">The fill behind one row, drawn over the list's own background.</param>
/// <param name="SelectedRow">The fill behind the row the pointer picked, in place of the row's own.</param>
/// <param name="Text">The colour a row's glyphs are drawn in.</param>
[StructLayout(LayoutKind.Auto)]
public readonly record struct ListTints(
    Rgba Background, Rgba RowBackground, Rgba SelectedRow, Rgba Text);
