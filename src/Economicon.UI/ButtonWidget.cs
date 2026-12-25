// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.UI;

/// <summary>
/// The state of one widget of the <c>engine:button</c> kind: a label and whether the button can be pressed. A
/// button that cannot shows neither hover nor press, because it takes no pointer at all.
/// </summary>
public sealed class ButtonWidget
{
    public ButtonWidget(string label, IFontFace face, int pixelSize) =>
        Label = new TextWidget(label, face, pixelSize);

    /// <summary>The text on the button, which is laid out inside the button's padding.</summary>
    public TextWidget Label { get; }

    /// <summary>Whether the button answers the pointer. A disabled button is drawn in its own colour.</summary>
    public bool Enabled { get; set; } = true;

    /// <summary>
    /// The view model command a click on this button gives, or null when nothing bound it. Set by the
    /// binding itself (<see cref="BoundValues{TView}.Gives"/>), so that a screen read as a tree says what
    /// each button submits without a screen repeating the name.
    /// </summary>
    public string? Submits { get; internal set; }

    /// <summary>
    /// The screen a press on this button opens, as the layout file named it (<see cref="WidgetDef.Opens"/>),
    /// or null for a button that opens none. A host reads it off the button a press landed on and opens that
    /// screen; nothing here opens anything, because which bindings the next screen gets is the host's.
    /// </summary>
    public NamespacedId? Opens { get; init; }
}
