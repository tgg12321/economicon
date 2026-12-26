// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Platform;

namespace Economicon.UI;

/// <summary>
/// One kind of widget: what a text, a button or a table of its own does when a screen is laid out, drawn or
/// pointed at. A game or a mod registers one instance of a type per kind in a <see cref="WidgetTypes"/>, and
/// every widget of that kind on every screen is served by that one instance, so a type holds no state of its
/// own: a widget's state is the object the tree was given for it (<see cref="WidgetTree.StateOf{T}"/>).
/// </summary>
/// <remarks>
/// The engine's own kinds subclass this through the same registry a mod uses, so a screen cannot tell them
/// apart. The members are what the engine calls each frame; a kind that has nothing to do in one of the
/// phases that has a default leaves it alone.
/// </remarks>
public abstract class WidgetType
{
    protected WidgetType(NamespacedId id) => Id = id;

    /// <summary>The ID this kind is registered under, which is what anything outside this run reads.</summary>
    public NamespacedId Id { get; }

    /// <summary>
    /// Measures and places whatever the widget holds inside the box the tree gave it, which is
    /// <see cref="WidgetTree.RectangleOf"/>, clipped to <paramref name="clip"/>. Called only for a widget the
    /// tree is laying out again, never for one whose box and state both stood still. Answers how many glyph
    /// runs this call laid out again, which the tree adds up as <see cref="WidgetTree.GlyphRunsRebuilt"/> so
    /// an agent can see what a frame's text cost; a kind with no text in it answers zero.
    /// </summary>
    protected internal abstract int LayOut(WidgetTree tree, int widget, LaidOutRect clip);

    /// <summary>
    /// Writes the widget into a frame of a draw list, in the colours and sizes of its own style
    /// (<see cref="WidgetTree.StyleOf"/>), and in the engine's neutral look where the theme in use sets a
    /// field nothing. The clip is already set to the area the widget is drawn inside. A type that writes more
    /// than the list has room for must say so rather than write half of itself: check
    /// <see cref="UiDrawList.RoomForQuads"/> and its neighbours first.
    /// </summary>
    protected internal abstract void WriteDrawList(WidgetTree tree, int widget, UiDrawList list);

    /// <summary>
    /// What this widget says, which is what an agent reads a screen by: a label, a note, the text of a
    /// field. A kind that says nothing of its own - a container, or one whose content is rows - leaves this
    /// alone and answers nothing. The run must belong to state the widget already holds: it is read straight
    /// into a copy of the screen, so building a string here would allocate on every frame a host copies.
    /// </summary>
    protected internal virtual ReadOnlySpan<char> TextOf(WidgetTree tree, int widget) => default;

    /// <summary>
    /// Adds every run of text this widget draws, with the size it draws it at, so a switch of the look can
    /// have the glyphs of it ready before the first frame that needs them
    /// (<see cref="PresentationSwitch.Begin"/>). Called on the frame thread as a switch begins, never per
    /// frame. A kind that draws no text leaves this alone.
    /// </summary>
    protected internal virtual void WriteShownText(WidgetTree tree, int widget, ShownText into)
    {
    }

    /// <summary>
    /// Writes what an agent reads this widget by beyond its text and its box: whether a button is being
    /// pressed, where a field's caret sits, which row a table has picked, what a widget is bound to. Each
    /// field goes in under a name of this kind's own, and a kind with nothing of its own to report leaves
    /// this alone and carries no fields at all.
    /// </summary>
    /// <remarks>
    /// Called once per widget while a screen is copied (<see cref="ScreenCopy.Take"/>), on the frame path, so
    /// a kind writes only runs of state it already holds: building a string or a number's digits here would
    /// allocate on every frame a host copies. A kind may report at most
    /// <see cref="ScreenCopy.MostFieldsAKindReports"/> fields.
    /// </remarks>
    protected internal virtual void WriteState(WidgetTree tree, int widget, ReportedState state)
    {
    }

    /// <summary>
    /// Whether this widget is turned on. A kind that cannot be turned off leaves this alone and is always
    /// on. This is what an agent is refused a click by, and it is separate from
    /// <see cref="TakesPointer"/>, which a kind also answers false to while it is merely covered.
    /// </summary>
    protected internal virtual bool IsEnabled(WidgetTree tree, int widget) => true;

    /// <summary>
    /// Whether this widget answers the pointer at all: false means it is never hovered, pressed or clicked,
    /// which is what a label and a disabled button both answer. Whether the pointer then goes on to what is
    /// behind the widget is <see cref="BlocksPointer"/>'s to say.
    /// </summary>
    protected internal abstract bool TakesPointer(WidgetTree tree, int widget);

    /// <summary>
    /// Whether this widget keeps the pointer from whatever is behind it, a widget under it and the game
    /// alike. A widget that takes the pointer always should, and does unless its kind says otherwise; a kind
    /// that can be disabled answers true for a disabled widget too, so a click on a greyed-out button does
    /// nothing at all rather than landing in the game.
    /// </summary>
    protected internal virtual bool BlocksPointer(WidgetTree tree, int widget) => TakesPointer(tree, widget);

    /// <summary>
    /// Whether this widget can hold the keyboard: false leaves it out of the order Tab walks and out of
    /// reach of the navigation keys, which is what a label and a disabled button both answer. A kind that
    /// takes the focus is drawn with the focus mark around it while it holds it.
    /// </summary>
    protected internal virtual bool TakesFocus(WidgetTree tree, int widget) => false;

    /// <summary>
    /// Whether this kind reads the keyboard itself while it holds the focus, which is what a field a player
    /// types into answers: every key is then the interface's, so no action a pack bound to a key reaches the
    /// game behind the screen. A kind the keyboard only navigates - a button, a list, a table - answers
    /// false, and then only the keys navigation itself used are held back from the game.
    /// </summary>
    protected internal virtual bool TakesTheKeyboard(WidgetTree tree, int widget) => false;

    /// <summary>
    /// Offered one navigation action while this widget holds the focus: an arrow, Home, End, a page key,
    /// activating it or leaving it, whichever key the player's bindings put each on. A kind answers true when
    /// the action is its own, which keeps the key inside the widget, and false to leave it to the host. A
    /// kind with nothing to navigate - a label, a button that only activates - answers false to the rest.
    /// Called once per key event, the system's repeats of a held key among them, so a kind needs no timer.
    /// </summary>
    protected internal virtual bool Navigate(WidgetTree tree, int widget, NavigationAction action) => false;

    /// <summary>
    /// Offered the text the system made of the player's keys, while this widget holds the keyboard and reads
    /// it itself (<see cref="TakesTheKeyboard"/>). A kind answers true when it took the text. One call per
    /// text event of a frame, in the order they happened, so an input method committing a whole sentence and
    /// a single letter arrive the same way. A kind the keyboard only navigates never sees this.
    /// </summary>
    protected internal virtual bool Type(WidgetTree tree, int widget, ReadOnlySpan<char> text) => false;

    /// <summary>
    /// Offered what an input method has composed so far, which replaces whatever that method last composed in
    /// this widget; empty text ends the composition with none of it left behind. <paramref name="caret"/> is
    /// where in it new typing goes, in UTF-16 units, or -1 when the method said nothing. A kind that shows no
    /// composition leaves this alone, and then an input method's text reaches it only once it is committed.
    /// </summary>
    protected internal virtual bool Compose(
        WidgetTree tree, int widget, ReadOnlySpan<char> text, int caret) => false;

    /// <summary>
    /// Offered one editing action while this widget holds the keyboard: selecting with the arrows, a word
    /// step, deleting, or the clipboard, whichever key the player's bindings put each on. A kind answers true
    /// when the action is its own. Called once per key event, the system's repeats of a held key among them.
    /// </summary>
    protected internal virtual bool Edit(
        WidgetTree tree, int widget, EditAction action, Clipboard clipboard) => false;

    /// <summary>
    /// Told that a click landed on this widget: the pointer was pressed on it and released over it again,
    /// which is where a kind that answers clicks changes its own state. <paramref name="frame"/> is the frame
    /// the release arrived in, so a kind that cares where the click landed reads the pointer from it. A kind
    /// that answers no click leaves this alone.
    /// </summary>
    protected internal virtual void Clicked(WidgetTree tree, int widget, PointerFrame frame)
    {
    }

    /// <summary>
    /// Told that the pointer is over this widget, in every frame it is reported over it, with the frame it
    /// was reported in: this is where a kind that answers where the pointer is - a chart, which reads the
    /// point under it - works out what it shows. It is told before the frame is laid out, so what it works
    /// out here reaches the pixels of that same frame. A kind that cares only that it is hovered reads
    /// <see cref="WidgetTree.IsHovered"/> instead and leaves this alone.
    /// </summary>
    protected internal virtual void Hovered(WidgetTree tree, int widget, PointerFrame frame)
    {
    }

    /// <summary>
    /// Offered the pointer while this widget holds the press that began on it: the frame that press began
    /// in, every frame it is still down, and the frame it comes up in, which
    /// <paramref name="frame"/> is read for. This is how a kind that follows the pointer itself - a field
    /// dragging a selection out - sees the whole press; a kind that answers only a finished click leaves
    /// this alone and takes <see cref="Clicked"/> instead.
    /// </summary>
    protected internal virtual void TakeThePointer(WidgetTree tree, int widget, PointerFrame frame)
    {
    }

    /// <summary>
    /// Offered the notches a wheel turned over this widget, each worth
    /// <paramref name="stepInLogicalUnits"/>. A kind that scrolls takes them and answers true; one that
    /// cannot move any further the way the wheel turned answers false, which leaves the notches to whatever
    /// holds the widget, so a list scrolled to its bottom carries on scrolling the page it sits in.
    /// </summary>
    protected internal virtual bool TakeTheWheel(
        WidgetTree tree, int widget, int notches, int stepInLogicalUnits) => false;

    /// <summary>
    /// Whether this kind scrolls content of its own at all, however far it happens to be scrolled right now.
    /// A kind that overrides <see cref="TakeTheWheel"/> answers true here, because that call cannot be asked
    /// without turning the wheel and answers false both for a kind that does not scroll and for one that has
    /// run out of room. It is what tells an agent scrolling by widget ID that a widget takes no wheel at all.
    /// </summary>
    protected internal virtual bool Scrolls(WidgetTree tree, int widget) => false;

    /// <summary>
    /// The rows this kind shows, for a kind whose content is rows: the source, the order it shows them in,
    /// and the run of that order its last layout laid out. A reader of the screen carries the laid-out run by
    /// default and may ask for any other page of the order, which it reads from the source without laying a
    /// row out. Every other kind answers <c>default</c> and carries no rows at all.
    /// </summary>
    protected internal virtual WidgetRows RowsOf(WidgetTree tree, int widget) => default;

    /// <summary>
    /// How many headers this kind shows along its top for a press by index to reach, which is none for every
    /// kind that shows no strip of them. What such a press means is the kind's own: a table sorts by that
    /// column, a tabs widget chooses that tab. An agent pressing a header by widget ID is refused a widget
    /// that answers none.
    /// </summary>
    protected internal virtual int SortableColumns(WidgetTree tree, int widget) => 0;

    /// <summary>
    /// Where the last layout put one of those headers, in logical units, for a kind that answers more than
    /// none to <see cref="SortableColumns"/>. The point a press by widget ID lands on is the middle of it.
    /// </summary>
    /// <param name="tree">The screen the widget is on.</param>
    /// <param name="widget">The widget whose header is asked for.</param>
    /// <param name="column">A header below <see cref="SortableColumns"/>.</param>
    protected internal virtual LaidOutRect HeaderOfColumn(WidgetTree tree, int widget, int column) => default;

    /// <summary>
    /// Which one of a widget's children this kind shows, for a kind that holds the content of several things
    /// and shows one at a time, as tabs do, and <paramref name="box"/> the part of the widget that child is
    /// laid out in. The tree lays out, draws and hit-tests the shown child alone; the rest cost one read
    /// each. Every other kind answers <see cref="WidgetTree.EveryChild"/> and holds no children at all: only
    /// a container lays several out.
    /// </summary>
    protected internal virtual int ChildShown(WidgetTree tree, int widget, out LaidOutRect box)
    {
        ArgumentNullException.ThrowIfNull(tree);
        box = tree.ContentBoxOf(widget);
        return WidgetTree.EveryChild;
    }

    /// <summary>
    /// Whether this kind is drawn over the whole frame, after every other widget and under the frame's own
    /// area rather than the clips of the containers above it. A tooltip is: it must not be cut off by the
    /// scroll container the widget it belongs to sits in, nor drawn under a widget written after it.
    /// </summary>
    protected internal virtual bool DrawnOverEverything => false;

    /// <summary>
    /// Whether a kind that is on the screen only at times is on it now, which a tooltip answers: it is on the
    /// screen only while it is open. Every other kind is on the screen whenever whatever holds it shows it,
    /// so it answers true and <see cref="WidgetTree.IsShown"/> is the holders' question alone.
    /// </summary>
    protected internal virtual bool ShownNow(WidgetTree tree, int widget) => true;

    /// <summary>
    /// Told to every widget of this kind as a layout of the screen starts, whether or not that layout reaches
    /// the widget. It answers true when the widget's own state has moved since the last layout, so the tree
    /// lays it out again even though its box stood still.
    /// </summary>
    protected internal virtual bool StartLayout(WidgetTree tree, int widget) => false;

    /// <summary>
    /// Told that the widget's style has been resolved again, because it was added or the screen's theme
    /// changed. A kind whose parts are styled apart from the whole, as a table's header strip is, looks up
    /// the style numbers of those classes here and keeps them, so a frame reads them out of an array rather
    /// than looking one up by text.
    /// </summary>
    protected internal virtual void Restyled(WidgetTree tree, int widget)
    {
    }

    /// <summary>
    /// Throws away whatever the widget cached of the last layout, because something no mark can describe
    /// reached it, such as the screen changing scale.
    /// </summary>
    protected internal virtual void MakeStale(WidgetTree tree, int widget)
    {
    }

    /// <summary>
    /// Reports whatever this kind cannot use of the properties a layout file set on one of its widgets: a
    /// property it needs and the file left out, or one whose value it refuses. Called once per widget of this
    /// kind as a content load is checked, never on a frame, so a screen that opens has been read whole
    /// already (goal.md of work/m5-layout-files, <i>Done when</i>, "Mistakes are caught at load"). A kind
    /// that takes whatever it is given leaves this alone.
    /// </summary>
    protected internal virtual void ReportWhatItCannotUse(WrittenWidget written)
    {
    }

    /// <summary>
    /// Which fields of <see cref="WidgetDef"/> this kind reads of the widgets a layout writes for it. A
    /// field a layout wrote that this names none of is read by nobody, and a load reports it with the pack,
    /// the screen, the widget and the field rather than dropping the value in silence. A kind that reads
    /// none of a widget's own fields - a container the tree lays out itself - leaves this alone.
    /// </summary>
    protected internal virtual WidgetFields FieldsItReads => WidgetFields.None;

    /// <summary>
    /// The kind of value a widget of this kind shows when a layout file binds one to it
    /// (<see cref="WidgetDef.Binding"/>), or null for a kind that shows no bound value at all, which is what a
    /// container answers. A load checks the bound property a file named against this, so a text widget bound to
    /// a truth property is a fault of the pack and never a widget showing nothing.
    /// </summary>
    protected internal virtual BoundKind? ShowsBoundValue => null;

    /// <summary>
    /// Whether a widget of this kind is about another widget of its screen, which a layout file names on it
    /// (<see cref="WidgetDef.BelongsTo"/>), and which is what a tooltip answers. A file naming one on a kind
    /// that answers false is a fault of the pack.
    /// </summary>
    protected internal virtual bool BelongsToAnotherWidget => false;

    /// <summary>
    /// Whether a widget of this kind holds whether it is on at all, which a layout file sets on it
    /// (<see cref="WidgetDef.TurnedOff"/>). A file turning off a kind that answers false is a fault of the
    /// pack: a label and a container are on whenever the screen shows them, so turning one off would be an
    /// order nothing carries out.
    /// </summary>
    protected internal virtual bool CanBeTurnedOff => false;

    /// <summary>
    /// Told which widget of the screen this one is about, as the screen is built. Called once per widget of
    /// this kind whose file named one, after a load that reported nothing, so the widget named is one of the
    /// same screen and is already in the tree. A kind that is about nothing but itself leaves this alone.
    /// </summary>
    protected internal virtual void BelongsTo(WidgetTree tree, int widget, int another)
    {
    }

    /// <summary>
    /// Told that <paramref name="note"/> is the note about this widget, as the screen is built, so a kind
    /// that fills a note itself has one to fill. Called once for each tooltip whose file named a widget of
    /// this kind, from <see cref="BelongsTo"/>'s own pass. A kind whose note says only what the file wrote
    /// leaves this alone: the tooltip already knows the widget it opens over.
    /// </summary>
    protected internal virtual void Noted(WidgetTree tree, int widget, TooltipWidget note)
    {
    }

    /// <summary>
    /// Whether a click on a widget of this kind gives the command a layout file named on it
    /// (<see cref="WidgetDef.Command"/>), which is what a button answers. A file naming a command on a kind
    /// that answers false is a fault of the pack.
    /// </summary>
    protected internal virtual bool GivesACommand => false;

    /// <summary>
    /// Whether a press on a widget of this kind asks for the screen its layout file named on it
    /// (<see cref="WidgetDef.Opens"/>) to be opened, which is what a button answers. A file naming a screen
    /// on a kind that answers false is a fault of the pack.
    /// </summary>
    protected internal virtual bool OpensAScreen => false;

    /// <summary>
    /// The screen a press on this widget asks to be opened, or null where its file named none. Read between
    /// frames by whoever owns the screens, off the widget a press landed on, so nothing reading it has to
    /// know what kind the widget is. A kind that opens no screen leaves this alone.
    /// </summary>
    protected internal virtual NamespacedId? ScreenOpenedBy(WidgetTree tree, int widget) => null;

    /// <summary>
    /// Binds the state of one widget of this kind to the view model property and command the layout file
    /// wrote on it, by handing that state to <paramref name="binding"/>. Called once per widget as a screen is
    /// built, never on a frame, and only after a load that reported nothing, so the names it carries are names
    /// the screen's view model has. A widget the file bound nothing to passes through it unchanged, so a kind
    /// binds whatever it was written with and asks no questions; a kind that binds nothing leaves this alone.
    /// </summary>
    protected internal virtual void Bind(WidgetTree tree, int widget, WidgetBinding binding)
    {
    }

    /// <summary>
    /// How many columns a widget of this kind shows, for a kind that shows rows in columns, or null for a
    /// kind that shows none. A load checks it against the columns of the list property the file bound to the
    /// widget, so a table short of a column, or a list bound to rows of several, is a fault of the pack and
    /// never a screen that throws as it opens.
    /// </summary>
    protected internal virtual int? ColumnsShown(WidgetDef written) => null;

    /// <summary>
    /// Which column of the rows a widget of this kind reads, for a kind that reads one column of rows of
    /// several rather than all of them, which is what a bar chart does; null for every other kind, and for a
    /// widget whose file wrote no column a kind could read, which the kind itself reported. A load checks it
    /// against the rows the file bound, so a bar chart standing for a column those rows have not is a fault
    /// of the pack rather than a screen that throws as it opens.
    /// </summary>
    protected internal virtual int? ColumnReadOfTheRows(WidgetDef written) => null;

    /// <summary>
    /// Whether <see cref="StateFrom"/> reads the binding it is handed, as a table does, which takes its columns
    /// off the rows it is made over. The state of such a kind is made on the frame thread as the screen is bound
    /// (<see cref="BuiltScreen.Bind"/>), because the view model is that thread's. A kind that answers false has
    /// its state made ahead, on whatever thread builds the screen (<see cref="ScreenLibrary.Build"/>), which
    /// costs the frame that shows it nothing; it binds that state in <see cref="Bind"/>. True unless a kind says
    /// otherwise, which is always right and only slower.
    /// </summary>
    protected internal virtual bool StateReadsTheViewModel => true;

    /// <summary>
    /// The state one widget of this kind keeps, built from the properties a layout file set on it and from
    /// the rows it was bound to (<see cref="WidgetBinding.Rows"/>), which a kind built over a source reads
    /// here rather than in <see cref="Bind"/>. Called only after a load that reported nothing, so what
    /// <see cref="ReportWhatItCannotUse"/> let through is what arrives here. A kind the tree lays out itself
    /// keeps no state and answers nothing. <paramref name="face"/> is the font the screen's text is measured
    /// and drawn in, at <paramref name="pixelSize"/> logical pixels. A kind that answers false to
    /// <see cref="StateReadsTheViewModel"/> is called on any thread and touches nothing but what it is handed.
    /// </summary>
    protected internal virtual object? StateFrom(
        WidgetDef written, WidgetBinding binding, IFontFace face, int pixelSize) => null;
}
