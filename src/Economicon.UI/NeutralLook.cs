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
}
