// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.UI;

/// <summary>
/// The state of one widget of the <c>engine:checkbox</c> kind: whether it is on, the label beside it, and
/// whether the pointer can turn it. A checkbox that cannot shows neither hover nor a click, because it takes
/// no pointer at all.
/// </summary>
public sealed class CheckboxWidget
{
    public CheckboxWidget(string label, IFontFace face, int pixelSize) =>
        Label = new TextWidget(label, face, pixelSize);

    /// <summary>The text beside the box, which is laid out in whatever the box leaves of the widget.</summary>
    public TextWidget Label { get; }

    /// <summary>
    /// Whether the checkbox is on. Presentation state: a click turns it at once, and whatever the game does
    /// about it follows as a command.
    /// </summary>
    public bool Checked { get; set; }

    /// <summary>Whether the checkbox answers the pointer. A disabled one is drawn in its own colours.</summary>
    public bool Enabled { get; set; } = true;

    /// <summary>
    /// The view model property this checkbox was bound to show, or null when nothing bound it. Set by the
    /// binding itself (<see cref="BoundValues{TView}.Shows(CheckboxWidget, string, BoundTruth)"/>).
    /// </summary>
    public string? BoundTo { get; internal set; }
}
