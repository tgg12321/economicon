// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;
using Economicon.Render;

namespace Economicon.UI;

/// <summary>
/// The colours and sizes one text field is drawn and timed by: its face, its text, the selection behind the
/// text, the caret, and how close together two presses count as a double click.
/// </summary>
[StructLayout(LayoutKind.Auto)]
public readonly record struct TextFieldLooks
{
    /// <summary>The field's own face, behind the text.</summary>
    public Rgba Background { get; init; }

    /// <summary>The face of a field that cannot be typed in.</summary>
    public Rgba DisabledBackground { get; init; }

    /// <summary>
    /// The face of a number field holding something its range refuses, which is how a refused number is
    /// marked (<see cref="NumberRefusal"/>). A text field is never drawn in it.
    /// </summary>
    public Rgba RefusedBackground { get; init; }

    public Rgba Text { get; init; }

    public Rgba DisabledText { get; init; }

    /// <summary>What is drawn behind the selected characters, under the text and over the face.</summary>
    public Rgba Selection { get; init; }

    /// <summary>The caret, drawn only while the field holds the keyboard.</summary>
    public Rgba Caret { get; init; }

    /// <summary>
    /// How wide the caret is, in logical units. A field drawn with no caret at all passes nothing here.
    /// </summary>
    public int CaretThickness { get; init; }

    /// <summary>
    /// How long after a press a second press on the same field still counts as a double click, which
    /// selects the word under it. The clock is the one the frames reported to the screen are timed by.
    /// </summary>
    public int DoubleClickMilliseconds { get; init; }
}
