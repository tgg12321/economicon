// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Render;

namespace Economicon.UI;

/// <summary>
/// The engine's own neutral look: what a widget is drawn with where the theme in use sets that field
/// nothing, which is also what a screen with no theme at all is drawn in. Plain greys that read on a dark
/// screen; a game's look belongs to its own packs (work/m5-themes-text/goal.md, <i>Decisions already made</i>).
/// </summary>
internal static class NeutralLook
{
    /// <summary>What text is drawn in where its style sets no foreground.</summary>
    internal static Rgba Text => new(222, 222, 222, 255);

    /// <summary>What the glyphs of a widget that answers nothing are drawn in.</summary>
    internal static Rgba DisabledText => new(128, 128, 128, 255);

    /// <summary>The fill of a box nothing is doing to: a button's face, a checkbox's box.</summary>
    internal static Rgba Surface => new(58, 58, 58, 255);

    /// <summary>The fill of that box while the pointer rests on it.</summary>
    internal static Rgba HoveredSurface => new(78, 78, 78, 255);

    /// <summary>The fill of a box the pointer is holding down.</summary>
    internal static Rgba PressedSurface => new(38, 38, 38, 255);

    /// <summary>The fill of the box of a widget that answers nothing.</summary>
    internal static Rgba DisabledSurface => new(44, 44, 44, 255);

    /// <summary>How far a button's label sits inside its face, in logical units.</summary>
    internal static Padding ButtonPadding => new(6, 3, 6, 3);

    /// <summary>
    /// The mark inside a checkbox that is on, which is the ink of text until a theme gives the kind an
    /// accent of its own: the engine ships one accent, for the pressed state.
    /// </summary>
    internal static Rgba Tick => Text;

    /// <summary>How wide and how tall a checkbox's box is, in logical units.</summary>
    internal static int CheckboxSize => 14;

    /// <summary>How far a checkbox's label sits from its box, in logical units.</summary>
    internal static int CheckboxGap => 6;
}
