// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.UI;

/// <summary>
/// A theme as a pack writes it: a name a game or a player picks, and the theme it is built on. The styles it
/// is made of are defs of their own that name it (<see cref="StyleDef.Theme"/>), because a patch replaces a
/// list whole and a theme holding its styles in a list could not be changed one style at a time
/// (work/m5-themes-text/goal.md, <i>Decisions already made</i>).
/// </summary>
public sealed record ThemeDef
{
    /// <summary>
    /// The <c>pack:name</c> of the theme this one is built on, or nothing when it stands alone: a widget
    /// with no style in this theme takes the one the theme it is built on gives it. Not <c>parent</c>,
    /// which the loader keeps for its own def inheritance and which would copy fields rather than styles.
    /// </summary>
    public string? BasedOn { get; init; }
}
