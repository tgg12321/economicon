// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;
using Economicon.Render;

namespace Economicon.UI;

/// <summary>
/// Every colour, size and delay the engine's widgets are drawn and timed by, in one value the caller passes to
/// a frame. No widget has a colour of its own: a game or a mod that wants another look passes another one of
/// these, and a theme that comes from content fills it in without any widget changing.
/// </summary>
[StructLayout(LayoutKind.Auto)]
public readonly record struct WidgetLooks
{
    /// <summary>
    /// Plain greys that read on a dark screen, with the delay before a tooltip shows that desktop toolkits
    /// settled on. A game is expected to pass its own look; this is what the engine's tests and tools draw by.
    /// </summary>
    public static WidgetLooks Neutral => new()
    {
        Text = new Rgba(222, 222, 222, 255),
        ButtonFace = new Rgba(58, 58, 58, 255),
        HoveredButtonFace = new Rgba(78, 78, 78, 255),
        PressedButtonFace = new Rgba(38, 38, 38, 255),
        DisabledButtonFace = new Rgba(44, 44, 44, 255),
        ButtonLabel = new Rgba(222, 222, 222, 255),
        DisabledButtonLabel = new Rgba(128, 128, 128, 255),
        ButtonPadding = new Padding(6, 3, 6, 3),
        Table = new TableTints(
            new Rgba(32, 32, 32, 255),
            new Rgba(58, 58, 58, 255),
            new Rgba(222, 222, 222, 255),
            new Rgba(44, 44, 44, 255),
            new Rgba(72, 72, 72, 255),
            new Rgba(58, 78, 108, 255)),
        List = new ListTints(
            new Rgba(26, 26, 26, 255),
            new Rgba(32, 32, 32, 255),
            new Rgba(58, 78, 108, 255),
            new Rgba(222, 222, 222, 255)),
        Checkbox = new CheckboxLooks
        {
            Box = new Rgba(58, 58, 58, 255),
            HoveredBox = new Rgba(78, 78, 78, 255),
            DisabledBox = new Rgba(44, 44, 44, 255),
            Tick = new Rgba(222, 222, 222, 255),
            DisabledTick = new Rgba(128, 128, 128, 255),
            Label = new Rgba(222, 222, 222, 255),
            DisabledLabel = new Rgba(128, 128, 128, 255),
            BoxSize = 14,
            Gap = 6,
        },
        Tabs = new TabTints(
            new Rgba(26, 26, 26, 255),
            new Rgba(44, 44, 44, 255),
            new Rgba(58, 58, 58, 255),
            new Rgba(222, 222, 222, 255)),
        TextField = NeutralFields,
        Tooltip = new TooltipLooks
        {
            Background = new Rgba(44, 44, 44, 255),
            Text = new Rgba(222, 222, 222, 255),
            DelayInMilliseconds = 500,
        },
        WheelStep = 48,
        FocusMark = new Rgba(150, 180, 220, 255),
        FocusMarkThickness = 2,
    };

    /// <summary>
    /// What a field of the neutral look is drawn by: a face darker than the screen behind it, so an empty
    /// field still reads as one, the caret in the same grey as the text, and the face of a refused number in
    /// the one warm tone of the neutral look, as dark as the greys around it.
    /// </summary>
    private static TextFieldLooks NeutralFields => new()
    {
        Background = new Rgba(26, 26, 26, 255),
        DisabledBackground = new Rgba(38, 38, 38, 255),
        RefusedBackground = new Rgba(74, 32, 32, 255),
        Text = new Rgba(222, 222, 222, 255),
        DisabledText = new Rgba(128, 128, 128, 255),
        Selection = new Rgba(58, 78, 108, 255),
        Caret = new Rgba(222, 222, 222, 255),
        CaretThickness = 1,
        DoubleClickMilliseconds = 500,
    };

    /// <summary>What text is drawn in where nothing else says otherwise.</summary>
    public Rgba Text { get; init; }

    public Rgba ButtonFace { get; init; }

    public Rgba HoveredButtonFace { get; init; }

    public Rgba PressedButtonFace { get; init; }

    public Rgba DisabledButtonFace { get; init; }

    public Rgba ButtonLabel { get; init; }

    public Rgba DisabledButtonLabel { get; init; }

    /// <summary>How far a button's label sits inside its face, in logical units.</summary>
    public Padding ButtonPadding { get; init; }

    public TableTints Table { get; init; }

    public ListTints List { get; init; }

    public CheckboxLooks Checkbox { get; init; }

    public TabTints Tabs { get; init; }

    public TextFieldLooks TextField { get; init; }

    public TooltipLooks Tooltip { get; init; }

    /// <summary>
    /// How far one notch of the wheel moves a scroll container's content, in logical units. The neutral
    /// value is three lines of a default row, the step desktops have turned a notch into for decades.
    /// </summary>
    public int WheelStep { get; init; }

    /// <summary>
    /// What the widget holding the keyboard is marked out with, drawn round its edges over everything the
    /// widget itself drew. The neutral value is a pale blue that reads against every face the engine draws.
    /// </summary>
    public Rgba FocusMark { get; init; }

    /// <summary>
    /// How thick the focus mark is, in logical units. A screen that marks the focus another way - a field
    /// that shows its caret instead - passes nothing here and draws no mark.
    /// </summary>
    public int FocusMarkThickness { get; init; }
}
