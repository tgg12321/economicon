// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.UI;

/// <summary>
/// One widget of one screen as a pack writes it: which screen it is on, what kind of widget it is, which
/// widget holds it, and the properties that kind reads. It is the engine's own def type, loaded through the
/// content loader's def registry under <see cref="ScreenLibrary.WidgetDefType"/>, so a game's screen and a mod
/// moving, patching, adding or removing one widget of it both arrive by one of these (design section 10).
/// </summary>
/// <remarks>
/// Every widget is a def of its own rather than a record nested in its screen, because the loader addresses a
/// def by its ID alone: that is what lets a mod reach a widget nested any number of levels down and move it
/// with a patch of one field (work/m5-layout-files/progress.md, the T1 decision).
/// <para>
/// Each kind reads the properties it wants and leaves the rest alone (<see cref="WidgetType.StateFrom"/>), so
/// the engine's kinds and a mod's kind go down one path and nothing switches on a kind.
/// </para>
/// </remarks>
public sealed record WidgetDef
{
    /// <summary>
    /// The <c>pack:name</c> of the screen this widget is on, which a screen def of the load declares. Widgets
    /// name their screen rather than the screen listing them, so a mod adds one widget to a screen without
    /// replacing the rest.
    /// </summary>
    public required string Screen { get; init; }

    /// <summary>
    /// The <c>pack:name</c> of the kind of widget this is, under the ID that kind is registered by -
    /// <c>engine:column</c>, <c>engine:text</c>, or a mod's own widget type. Text rather than a reference,
    /// because a widget kind is registered in code and is no def for the loader to resolve a reference to.
    /// </summary>
    public required string Kind { get; init; }

    /// <summary>
    /// The <c>pack:name</c> of the widget that holds this one, or nothing when the screen's own root holds it.
    /// Not <c>parent</c>, which the loader keeps for its own def inheritance and which would copy fields rather
    /// than nest widgets; and holding rather than containing, because a tabs widget holds children without
    /// laying them out as a container does.
    /// </summary>
    public string? Holder { get; init; }

    /// <summary>What a kind that shows a run of text says, which is what <c>engine:text</c> reads.</summary>
    public string? Text { get; init; }
}
