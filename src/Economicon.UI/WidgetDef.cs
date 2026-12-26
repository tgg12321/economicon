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
/// <para>
/// Not sealed, so a kind whose properties the engine has no name for declares a record of its own deriving
/// from this one, registers it as a def type beside its kind, and reads it back in
/// <see cref="WidgetType.StateFrom"/>. The loader binds that record and the stage below reads every field
/// here off it, so a widget of a mod's kind is checked, patched and built down the one path an engine kind's
/// goes down (work/m5-layout-files/progress.md, the T7 decision).
/// </para>
/// </remarks>
public record WidgetDef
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

    /// <summary>
    /// The <c>pack:name</c> of the widget of this same screen that this one is about, for a kind that says
    /// something about another widget rather than about itself: a tooltip opens while the pointer rests on
    /// the widget it belongs to. Not the holder, because such a widget sits beside the one it is about rather
    /// than inside it, so the container it is laid out in keeps no room for it.
    /// </summary>
    public string? BelongsTo { get; init; }

    /// <summary>
    /// How wide this widget asks the container it sits in to make it, in logical pixels. Nothing written asks
    /// for no width of its own, which along a row is a widget of nothing and across it one stretched to the
    /// container (<see cref="WidgetLayout.Width"/>). Read by the tree for every kind, not by the kind itself.
    /// </summary>
    public PixelsDef? Width { get; init; }

    /// <summary>How high this widget asks to be; the other half of <see cref="Width"/>.</summary>
    public PixelsDef? Height { get; init; }

    /// <summary>What a kind that shows a run of text says, which is what <c>engine:text</c> reads.</summary>
    public string? Text { get; init; }

    /// <summary>
    /// The <c>pack:name</c> of the text a kind that shows a run of text says instead of a run of its own,
    /// which a wording def of the load words in each language (<see cref="TextDef.Text"/>). A widget written
    /// with this says the wording of the language in use and says it again when that language changes, so a
    /// line a player reads is written once per language and never in the layout. Text rather than a
    /// reference, because the text itself is no def for the loader to resolve a reference to - only its
    /// wordings are.
    /// </summary>
    public string? Says { get; init; }

    /// <summary>
    /// The style class the theme styles this widget by, over the plain style of its kind
    /// (<see cref="StyleDef.StyleClass"/>), or nothing for that plain style itself. A class no style of the
    /// load sets on this kind of widget is a fault of the pack rather than a widget nothing styles.
    /// </summary>
    public string? StyleClass { get; init; }

    /// <summary>
    /// The name of the bound property of the screen's view model (<see cref="ScreenDef.View"/>) this widget
    /// shows, or nothing when it shows a value of its own. The name is the one the view model publishes, not
    /// the member it was written as, and it is resolved to that lookup's index at load: a name no view model
    /// has is a fault of the pack rather than a widget that opens blank.
    /// </summary>
    public string? Binding { get; init; }

    /// <summary>
    /// The name of the bound command of the screen's view model a click on this widget gives, for a kind that
    /// answers clicks. Resolved at load like <see cref="Binding"/>.
    /// </summary>
    public string? Command { get; init; }

    /// <summary>
    /// The <c>pack:name</c> of the screen a press on this widget asks to be opened, for a kind that answers
    /// presses, or nothing for a widget that moves nowhere. A screen no pack of the load declares is a fault
    /// of the pack. Text rather than a reference, so a pack naming a screen another pack declares resolves
    /// the same way a widget's own <see cref="Screen"/> does.
    /// </summary>
    /// <remarks>
    /// Opening the screen is not the tree's: building one reads the loaded defs and allocates, which belongs
    /// off the thread that draws (design section 4.2). The tree answers which screen a widget opens
    /// (<see cref="WidgetTree.ScreenOpenedBy"/>) and whoever owns the screens opens it between frames.
    /// </remarks>
    public string? Opens { get; init; }

    /// <summary>
    /// What a kind that shows a strip of headers says on each of them, in strip order, which is what
    /// <c>engine:tabs</c> reads: one header per child it holds and shows one of.
    /// </summary>
    public IReadOnlyList<string>? Headers { get; init; }

    /// <summary>
    /// How high a header strip is, for a kind that shows one. A record and not a number, because a def file
    /// has no optional number and only the kinds that show a strip read this one
    /// (<see cref="PixelsDef"/>).
    /// </summary>
    public PixelsDef? HeaderHeight { get; init; }

    /// <summary>
    /// How far a header's own label sits from each side of it, for a kind that shows a header strip. Nothing
    /// written is no space at all, which is a strip a file may ask for.
    /// </summary>
    public PixelsDef? HeaderPadding { get; init; }

    /// <summary>
    /// The whole numbers a number field accepts, or nothing for a field of steps or a kind that holds no
    /// number at all. Exactly one of this and <see cref="StepRange"/> is written for a number field.
    /// </summary>
    public WholeRangeDef? WholeRange { get; init; }

    /// <summary>The fixed-point steps a number field accepts; the other half of <see cref="WholeRange"/>.</summary>
    public StepRangeDef? StepRange { get; init; }

    /// <summary>
    /// How wide a kind that wraps its own text lets a line of it run, for a kind the tree gives no box of its
    /// own, which is what <c>engine:tooltip</c> is: it is as wide as its longest line and no wider.
    /// </summary>
    public PixelsDef? WidestLine { get; init; }

    /// <summary>
    /// The space a kind that keeps its own keeps between its edges and its text, for a kind the tree gives no
    /// box of its own. Nothing written is no space at all.
    /// </summary>
    public PaddingDef? Padding { get; init; }

    /// <summary>
    /// The columns a table shows, in column order: one of these per column of the rows it is bound to, which
    /// a load checks (<see cref="WidgetType.ColumnsShown"/>). A list needs none: it shows the one column its
    /// rows have.
    /// </summary>
    public IReadOnlyList<ColumnDef>? Columns { get; init; }

    /// <summary>How high every row of a kind that shows rows is, which a list and a table both read.</summary>
    public PixelsDef? RowHeight { get; init; }

    /// <summary>
    /// The series a line chart draws, in the order it draws them: one of these per property of the screen's
    /// view model the chart records. A chart of no series has nothing to show, which a load reports.
    /// </summary>
    public IReadOnlyList<SeriesDef>? Series { get; init; }

    /// <summary>
    /// How many of the newest readings a kind that keeps a history keeps, which is what a line chart reads:
    /// every series of one holds this many points.
    /// </summary>
    public PointsDef? PointsHeld { get; init; }

    /// <summary>
    /// Which column of the rows this widget is bound to it reads, for a kind that reads one of them rather
    /// than all of them, which is what a bar chart stands its bars for.
    /// </summary>
    public ColumnIndexDef? Column { get; init; }

    /// <summary>
    /// The one colour a kind drawn in a colour of its own is drawn in, written as <c>#rrggbb</c> or
    /// <c>#rrggbbaa</c>, or nothing to leave it to the theme. A line chart writes a colour per series
    /// (<see cref="SeriesDef.Colour"/>) rather than this one.
    /// </summary>
    public string? Colour { get; init; }

    /// <summary>
    /// Whether the widget starts turned off, for a kind that holds whether it is on at all
    /// (<see cref="WidgetType.CanBeTurnedOff"/>): a turned-off widget takes neither the pointer nor the
    /// keyboard, so an input named by its ID is refused as <see cref="InputRefusal.Disabled"/>. A record and
    /// not a truth, for the reason <see cref="TruthDef"/> gives: nothing written is a widget that is on,
    /// which is what a widget is unless a pack says otherwise.
    /// </summary>
    public TruthDef? TurnedOff { get; init; }

    /// <summary>
    /// The name of the bound truth property of the screen's view model that says whether this widget is on
    /// the screen at all, or nothing for a widget that is on it whenever whatever holds it is. A widget the
    /// reading hides takes no space in the container it sits in, is not drawn, takes no click and takes no
    /// keyboard (<see cref="WidgetTree.IsShown"/>). Resolved against the same lookup
    /// <see cref="Binding"/> is, so a name no view model has, or one that holds anything but truth, is a
    /// fault of the pack.
    /// </summary>
    /// <remarks>
    /// Read by the tree for every kind, as <see cref="Width"/> and <see cref="StyleClass"/> are, and not by
    /// the kind itself: a container reads it too, which is how a pack hides a line and its button together.
    /// It is apart from <see cref="TurnedOff"/>, which a pack sets once and only some kinds carry: a
    /// turned-off button keeps its place on the screen and is drawn as a button nobody may press.
    /// </remarks>
    public string? ShownWhile { get; init; }
}
