// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Host;
using Economicon.Sim;
using Economicon.UI;
using SampleScreenPack;

namespace SampleScreen.Presentation;

/// <summary>
/// The sample's screen as a frame lays it out: the widget tree the pack's layout file declares, bound to the
/// view model the simulation publishes into, laid out at the size of the picture being drawn and written to
/// the draw list the frame hands it. It reads the host's completed publication leases and never the live
/// stores the sim writes, which is what lets it lay out while a tick runs.
/// </summary>
/// <remarks>
/// Nothing here draws. The screen is written to a draw list and the program that composes the host is what
/// gives that list to the renderer (goal.md, <i>Only engine UI</i>), so this assembly reaches no renderer at
/// all and a game's own interface code need not either.
/// </remarks>
public sealed partial class ScreenView
{
    private readonly SampleScreenView _view;
    private readonly BoundValues<SampleScreenView> _bound;
    private readonly ScreenLibrary _screens;
    private readonly IFontFace _face;
    private readonly int _pixelSize;
    private readonly ResolvedTheme _theme;
    private readonly ScreenBindings _bindings;
    private readonly Func<NamespacedId, ScreenBindings?> _whatAPackBinds;

    // How many lines the sample's publication holds, which is the most rows its list can lay out.
    private readonly int _lines;

    /// <summary>
    /// Opens <paramref name="screen"/> out of <paramref name="screens"/> into a tree of its own and keeps
    /// buffers for the lines the sample publishes. The screen is built here, before any frame: a screen name
    /// no loaded pack published is a failure of the run and not of a frame.
    /// </summary>
    /// <param name="screens">The screens the loaded packs published.</param>
    /// <param name="screen">The <c>pack:name</c> of the one to open.</param>
    /// <param name="face">The font its text is measured and laid out in.</param>
    /// <param name="pixelSize">How tall that text is laid out, in pixels.</param>
    /// <param name="lines">How many lines the sample's publication holds.</param>
    /// <param name="entries">How many rows the table's publication holds.</param>
    /// <param name="bufferCount">How many buffers the hand-over keeps.</param>
    /// <param name="theme">
    /// The look the packs declared, resolved, which every widget of the screen is drawn in. The sample's own
    /// pack declares it, so the colours on this screen are pack data a mod patches and no C# of the sample's
    /// names one (goal.md, <i>Moddability</i>).
    /// </param>
    /// <param name="stepTheLines">
    /// What a click on the screen's step button orders. A delegate and not the engine's own map of a click to
    /// a command, because that map belongs to the host's window and input side, which a game's interface code
    /// never reaches (goal.md, <i>Only engine UI</i>): the program that composes the host wires this to it.
    /// </param>
    /// <param name="whatAPackBinds">
    /// What a pack that brought screens of its own binds one of them through, or null for a run with no such
    /// pack loaded. A screen a pack brought is bound to that pack's own view model and filled by that pack's
    /// own code, so this view builds no bindings of the sample's readings for it: it opens the layout the
    /// pack declared with what the pack handed over. A delegate and not a list of packs, because the
    /// loader's own types belong to the program that composes the host and never to interface code.
    /// </param>
    /// <exception cref="ArgumentNullException">
    /// <paramref name="screens"/>, <paramref name="face"/> or <paramref name="stepTheLines"/> is null.
    /// </exception>
    /// <exception cref="ArgumentException">
    /// No loaded pack published a screen of that ID, or that screen is not bound to the sample's view model.
    /// </exception>
    /// <exception cref="ArgumentOutOfRangeException">
    /// Fewer buffers than a hand-over needs, fewer than one line, or fewer than one entry.
    /// </exception>
    public ScreenView(
        ScreenLibrary screens,
        NamespacedId screen,
        IFontFace face,
        int pixelSize,
        int lines,
        int entries,
        int bufferCount,
        ResolvedTheme theme,
        Action stepTheLines,
        Func<NamespacedId, ScreenBindings?>? whatAPackBinds = null)
    {
        ArgumentNullException.ThrowIfNull(screens);
        ArgumentNullException.ThrowIfNull(theme);
        _whatAPackBinds = whatAPackBinds ?? NothingAPackBrought;
        _lines = lines;
        _view = new SampleScreenView(bufferCount, lines, entries, stepTheLines);
        _bound = new BoundValues<SampleScreenView>(_view);
        _bindings = TheBindingsOf(_view, _bound);
        _screens = screens;
        _face = face;
        _pixelSize = pixelSize;
        _theme = theme;
        this.Open(screen);
    }

    // The ID the sample's layout files name its view model by, which is the one its pack declares.
    private static NamespacedId ViewModel => new("samplescreen:screen");

    /// <summary>
    /// The screen as the last frame laid it out: what an agent reads as a widget tree and drives by widget
    /// ID, and what the frame writes to its draw list.
    /// </summary>
    public WidgetTree Tree { get; } = new();

    /// <summary>The buffers a frame takes the sample's lines from and gives back once it has read them.</summary>
    public PublicationHandover<PublishedLine> Handover => _view.Handover;

    /// <summary>The same for the table's entries, which arrive in a publication of their own.</summary>
    public PublicationHandover<PublishedEntry> EntryHandover => _view.EntryHandover;

    /// <summary>The same for the one row the chart's series follow.</summary>
    public PublicationHandover<PublishedRange> RangeHandover => _view.RangeHandover;

    /// <summary>The screen the tree is showing, which is the one the run was asked for.</summary>
    public NamespacedId? Screen => this.Tree.Screen;

    /// <summary>The widgets the screen holds, the tree's own root among them.</summary>
    public int Widgets => this.Tree.Count;

    /// <summary>
    /// The tick whose lines the last frame read, or null while none has arrived. A run reports it so what a
    /// frame drew can be told from outside without a window being opened.
    /// </summary>
    public long? ShownTick { get; private set; }

    /// <summary>
    /// The tick whose entries the last frame read, or null while none has arrived. The table's publication
    /// is its own, so a run reports what the table shows beside what the list shows.
    /// </summary>
    public long? ShownEntryTick { get; private set; }

    /// <summary>
    /// The rows the last take of the table's publication compared against the ones the screen was already
    /// showing, which is the work a frame does to find what moved.
    /// </summary>
    public int EntryRowsCompared => _view.Entries.RowsCompared;

    /// <summary>
    /// How many of those rows it then copied into the view model, which is what the table lays out again.
    /// </summary>
    public int EntryChangesApplied => _view.Entries.ChangesApplied;

    /// <summary>
    /// The tick whose spread of readings the chart's series last recorded, or null while none has arrived.
    /// One point a publication, so this is also the tick of the newest point the chart holds.
    /// </summary>
    public long? ShownRangeTick { get; private set; }

    /// <summary>
    /// The view models the sample's screens bind to, registered the way a game registers its own, for the
    /// content load that checks every binding its layout files wrote.
    /// </summary>
    public static ViewModelTypes ViewModels()
    {
        var views = new ViewModelTypes();
        views.Register(SampleScreenModule.ModuleId, ViewModelType.Of<SampleScreenView>(ViewModel));
        return views;
    }

    /// <summary>
    /// Subscribes to the sample's lines by the ID its module registered, from the thread that owns
    /// <paramref name="world"/>. One subscription per publication, because a host opens one view per
    /// publication and each view owns its own.
    /// </summary>
    /// <exception cref="ArgumentNullException"><paramref name="world"/> is null.</exception>
    /// <exception cref="ArgumentException">No module of the world registered the sample's lines.</exception>
    public void SubscribeToLines(World world) => _view.SubscribeToLines(world);

    /// <summary>The same for the table's entries, which are a publication of their own.</summary>
    /// <exception cref="ArgumentNullException"><paramref name="world"/> is null.</exception>
    /// <exception cref="ArgumentException">No module of the world registered the sample's entries.</exception>
    public void SubscribeToEntries(World world) => _view.SubscribeToEntries(world);

    /// <summary>The same for the spread of readings the chart's series follow.</summary>
    /// <exception cref="ArgumentNullException"><paramref name="world"/> is null.</exception>
    /// <exception cref="ArgumentException">No module of the world registered the sample's range.</exception>
    public void SubscribeToTheRange(World world) => _view.SubscribeToTheRange(world);

    /// <summary>
    /// Clicks the widget <paramref name="id"/> names and gives whatever command the widget the click landed
    /// on was bound to, which is the step a game's own frame takes once the pointer has been reported: the
    /// click is the tree's, and what a click gives is the bindings'. A refused click reached no widget and so
    /// gives nothing.
    /// </summary>
    /// <param name="id">The widget to click, as the tree writes its ID.</param>
    /// <param name="atMilliseconds">When this frame is, on the clock the screen's frames are timed by.</param>
    /// <exception cref="ArgumentNullException"><paramref name="id"/> is null.</exception>
    /// <exception cref="InvalidOperationException">This screen has not been laid out.</exception>
    public InputRefusal Click(string id, long atMilliseconds)
    {
        var refusal = this.Tree.Click(id, atMilliseconds);
        if (refusal != InputRefusal.None)
        {
            return refusal;
        }

        this.Press(this.Tree.WidgetOf(id));
        return refusal;
    }

    /// <summary>
    /// Gives whatever command the widget a press landed on was bound to and opens the screen its layout
    /// named, which is what a press asks the game for. Run between frames, by whoever owns the screen: a
    /// click by widget ID and a press the window's own pointer or keyboard made both come through here, so
    /// one press does one thing however the player made it.
    /// </summary>
    /// <param name="widget">The widget the press landed on, as the tree numbers it.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="widget"/> is no widget of this screen.</exception>
    public void Press(int widget)
    {
        _bound.Clicked(this.Tree, widget);

        // A press on a button whose layout named a screen opens that screen, which is what lets a pack with
        // no code of its own add a screen and reach it: the screen is read off the button and no C# of the
        // sample's names one (WidgetDef.Opens).
        if (this.Tree.ScreenOpenedBy(widget) is { } opens)
        {
            this.Open(opens);
        }
    }

    /// <summary>
    /// Opens <paramref name="screen"/> in this view's tree, in the look the packs declared, replacing
    /// whatever it was showing. A screen bound to the sample's view model is opened through that view model's
    /// bindings and one bound to none through no bindings at all, which is what <see cref="ScreenLibrary"/>
    /// requires of each.
    /// </summary>
    /// <param name="screen">The <c>pack:name</c> of a screen the loaded packs published.</param>
    /// <exception cref="ArgumentException">
    /// No loaded pack published a screen of that ID, or that screen is bound to another view model than the
    /// sample's.
    /// </exception>
    public void Open(NamespacedId screen)
    {
        _screens.Open(this.Tree, screen, _face, _pixelSize, this.BindingsFor(screen));
        this.Tree.Restyle(_theme);
    }

    /// <summary>Drops the lines' subscription, from the thread that owns the world.</summary>
    /// <exception cref="ArgumentNullException"><paramref name="world"/> is null.</exception>
    public static void UnsubscribeFromLines(World world)
    {
        ArgumentNullException.ThrowIfNull(world);
        world.Unsubscribe(SampleScreenModule.Lines);
    }

    /// <summary>Drops the entries' subscription, from the thread that owns the world.</summary>
    /// <exception cref="ArgumentNullException"><paramref name="world"/> is null.</exception>
    public static void UnsubscribeFromEntries(World world)
    {
        ArgumentNullException.ThrowIfNull(world);
        world.Unsubscribe(SampleScreenModule.Entries);
    }

    /// <summary>Drops the range's subscription, from the thread that owns the world.</summary>
    /// <exception cref="ArgumentNullException"><paramref name="world"/> is null.</exception>
    public static void UnsubscribeFromTheRange(World world)
    {
        ArgumentNullException.ThrowIfNull(world);
        world.Unsubscribe(SampleScreenModule.Range);
    }

    /// <summary>
    /// Lays the screen out for one frame and writes it to <paramref name="list"/>, allocating nothing. The
    /// tick the frame's lines came from is kept for the run's report.
    /// </summary>
    /// <param name="lease">The newest publication, valid only during this frame.</param>
    /// <param name="widthInPixels">How wide the picture being drawn is.</param>
    /// <param name="heightInPixels">How tall it is.</param>
    /// <param name="scale">The display's scale times the player's, which the screen is laid out at.</param>
    /// <param name="list">What the frame draws, which the caller gives the renderer.</param>
    /// <exception cref="ArgumentNullException"><paramref name="list"/> is null.</exception>
    public void Frame(
        ViewLease<PublishedLine> lease,
        int widthInPixels,
        int heightInPixels,
        UiScale scale,
        UiDrawList list)
    {
        ArgumentNullException.ThrowIfNull(list);
        this.Show(lease.Tick, lease.Rows);
        this.Draw(widthInPixels, heightInPixels, scale, list);
    }

    /// <summary>
    /// Takes the rows of one publication into the view model the screen's widgets read. The lease is unwrapped
    /// here and nowhere else, so what a frame does with a publication can be driven without a host behind it.
    /// </summary>
    /// <param name="tick">The tick those rows were published at, or below zero for no publication yet.</param>
    /// <param name="lines">The lines of that publication, which are copied into the bound list.</param>
    public void Show(long tick, ReadOnlySpan<PublishedLine> lines)
    {
        // Before the first publication a lease's tick is -1, which is no tick a run can report having drawn.
        this.ShownTick = tick < 0 ? null : tick;
        _view.Lines.Take(lines);
    }

    /// <summary>
    /// Takes the rows of one publication of the table's entries into the view model the table reads. A
    /// publication of its own, taken on its own: the frame that lays the screen out reads whatever of each
    /// has arrived, and neither waits for the other (design section 4.2).
    /// </summary>
    /// <param name="tick">The tick those rows were published at, or below zero for no publication yet.</param>
    /// <param name="entries">The entries of that publication, which are copied into the bound list.</param>
    public void ShowEntries(long tick, ReadOnlySpan<PublishedEntry> entries)
    {
        this.ShownEntryTick = tick < 0 ? null : tick;
        _view.Entries.Take(entries);
    }

    /// <summary>
    /// Takes the one row of a range publication into the values the chart's series follow, and records a
    /// point in each of them at that publication's tick. Recorded here rather than on the frame, because a
    /// chart's history is what the screen was published, not one point per frame drawn: a tick already held
    /// records nothing, so a screen redrawn many times over one publication keeps one point of it.
    /// </summary>
    /// <param name="tick">The tick that row was published at, or below zero for no publication yet.</param>
    /// <param name="range">The row of that publication, or nothing at all before the first.</param>
    public void ShowTheRange(long tick, ReadOnlySpan<PublishedRange> range)
    {
        this.ShownRangeTick = tick < 0 ? null : tick;
        if (!range.IsEmpty)
        {
            _view.ShowTheRange(range[0]);
        }

        _bound.Refresh(tick);
    }

    /// <summary>
    /// Lays the screen out for a target of this many pixels on a display that scales nothing, for a player
    /// who asked for no change.
    /// </summary>
    /// <param name="widthInPixels">How wide the picture being drawn is.</param>
    /// <param name="heightInPixels">How tall it is.</param>
    /// <param name="list">What the frame draws, which the caller gives the renderer.</param>
    /// <exception cref="ArgumentNullException"><paramref name="list"/> is null.</exception>
    public void Draw(int widthInPixels, int heightInPixels, UiDrawList list) =>
        this.Draw(widthInPixels, heightInPixels, UiScale.One, list);

    /// <summary>
    /// Lays the screen out at one size and scale and writes what it draws to <paramref name="list"/>. The
    /// layout itself is in whole logical units, so the same screen comes out the same at every size the
    /// scale makes the same number of units of.
    /// </summary>
    /// <param name="widthInPixels">How wide the picture being drawn is.</param>
    /// <param name="heightInPixels">How tall it is.</param>
    /// <param name="scale">The display's scale times the player's, which the screen is laid out at.</param>
    /// <param name="list">What the frame draws, which the caller gives the renderer.</param>
    /// <exception cref="ArgumentNullException"><paramref name="list"/> is null.</exception>
    public void Draw(int widthInPixels, int heightInPixels, UiScale scale, UiDrawList list)
    {
        ArgumentNullException.ThrowIfNull(list);
        this.Tree.LayOut(widthInPixels, heightInPixels, scale);
        list.StartFrame(this.Tree.RectangleOf(WidgetTree.Root));
        this.Tree.WriteDrawList(list);
    }

    // The bindings a screen is opened through: the sample's view model for a screen bound to it, and none at
    // all for a screen bound to nothing, which is what a screen a data mod adds is (samples/SampleScreenModPack).
    // What a screen is opened with: the bindings a pack handed over for a screen it brought itself, the
    // sample's own for a screen of the sample's view model, and none at all for a screen bound to no view
    // model, which is what ScreenLibrary requires of each.
    private ScreenBindings? BindingsFor(NamespacedId screen) =>
        _whatAPackBinds(screen)
        ?? (_screens.Screens.FirstOrDefault(each => each.Id.Equals(screen))?.View is null ? null : _bindings);

    // A run with no pack of its own loaded, where every screen is the sample's own.
    private static ScreenBindings? NothingAPackBrought(NamespacedId screen) => null;

    // What the screen's widgets read through: the view model's own readers, of the kinds it holds and no
    // others. Two lists of rows, two fractional values and one command are all it holds, so a widget bound to
    // text or to a truth could not be wired up at all.
    private static ScreenBindings TheBindingsOf(
        SampleScreenView view, BoundValues<SampleScreenView> bound) =>
        ScreenBindings.Of(
            ViewModelType.Of<SampleScreenView>(ViewModel),
            bound,
            rows: view.Rows,
            gives: view.Give,
            point: view.FixedPoint);
}
