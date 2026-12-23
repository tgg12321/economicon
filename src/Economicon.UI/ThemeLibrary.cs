// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using Economicon.Core;

namespace Economicon.UI;

/// <summary>
/// The themes and styles a load's packs declared. A host loads it as a stage of the content load
/// (<see cref="Load"/>), so a style naming nothing the engine can read is a fault of that load with its pack,
/// file and line, and a load that reported anything leaves the themes already in use in use. Nothing here
/// runs on a frame: a widget's style is resolved when the theme changes, never per frame.
/// </summary>
public sealed partial class ThemeLibrary
{
    // The whole published set in one field, so a load that runs off the frame thread replaces it with one
    // assignment: a frame can read the set before or after a load, never half of each.
    private Loaded _loaded = new([], []);

    /// <summary>
    /// The def type ID a style def is registered under: what a def file writes in its <c>type</c> field.
    /// </summary>
    public static NamespacedId StyleDefType => new("engine:ui-style");

    /// <summary>The def type ID a theme def is registered under.</summary>
    public static NamespacedId ThemeDefType => new("engine:ui-theme");

    /// <summary>The themes the loaded packs declared, by ID.</summary>
    public ImmutableArray<PackTheme> Themes => _loaded.Themes;

    /// <summary>
    /// The styles the loaded packs declared, in the order the packs declared them. Two styles of one slot
    /// stay as they were written; which of them a widget takes is the resolving step's to say.
    /// </summary>
    public ImmutableArray<PackStyle> Styles => _loaded.Styles;

    // The themes sorted by ID, so a host walks them in an order nothing the process did before decides, and
    // the styles in the order the packs declared them: the order a later style settles a slot an earlier one
    // also wrote.
    private sealed record Loaded(ImmutableArray<PackTheme> Themes, ImmutableArray<PackStyle> Styles);
}
