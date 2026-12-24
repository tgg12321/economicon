// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.UI;

/// <summary>
/// The look and the wording a frame draws with, as one value: the theme it resolved to, what each of that
/// theme's styles is drawn with, and the code of the language its texts are read in. A
/// <see cref="PresentationSwitch"/> publishes one of these with a single write, so a frame draws the whole
/// old set or the whole new one and never half of each (work/m5-themes-text/goal.md, <i>Switching</i>).
/// </summary>
public sealed class PresentationSet
{
    /// <summary>The theme in use, resolved: the styles a widget reads by number.</summary>
    public required ResolvedTheme Theme { get; init; }

    /// <summary>The font and the icon every style of that theme is drawn with.</summary>
    public required ThemeArt Art { get; init; }

    /// <summary>The code of the language this set's texts are read in.</summary>
    public required string Language { get; init; }
}
