// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using Economicon.Content;
using Economicon.Core;
using Economicon.UI;

namespace Economicon.DevTools;

/// <summary>
/// The tools as one view over whatever a game is drawing: the console, the tunables panel and the time
/// controls, opened from the layout files of the <c>economicon.devtools</c> pack into a widget tree of this
/// screen's own. The tree underneath is never touched, so the running screen keeps drawing as it was while
/// the tools are open and goes on unchanged when they close. No file here builds one of the tools' widgets:
/// everything the tools show is a def of that pack (work/m5-devtools-console/goal.md, <i>Done when</i>).
/// </summary>
/// <remarks>
/// A game adds <see cref="PackFolder"/> to its load order beside its own content, registers the tools' view
/// model with <see cref="RegisterTheViewModel"/> before that load, and attaches the screen and theme
/// libraries' own stages to it - the same path a mod's pack goes down, which is what lets a data mod restyle
/// the tools. Opening, closing and refreshing happen between frames, on the thread that owns the tree.
/// </remarks>
public sealed partial class ToolsScreen
{
    /// <summary>
    /// How many characters one line of the console holds, in the transcript and in the buffer a game's own
    /// <see cref="ConsoleRun"/> and <see cref="TunableChange"/> write their answer into. The same as the
    /// engine's own text field holds (<see cref="Economicon.UI.EditableText.MostCharactersAFieldHolds"/>),
    /// which is where a typed line comes from, so nothing that can be typed is cut.
    /// </summary>
    public const int MostCharactersALineHolds = EditableText.MostCharactersAFieldHolds;

    /// <summary>
    /// How many plots of a metric series the tools hold at once, which is how many line chart widgets their
    /// pack declares. A pack that declares fewer has fewer.
    /// </summary>
    public const int MostPlots = MetricPlots.MostPlots;

    /// <summary>The screen the three tools share, which opens and closes as one.</summary>
    public static NamespacedId Screen => new("economicon.devtools:tools");

    /// <summary>The theme the tools are drawn in, which a pack may patch or build another on.</summary>
    public static NamespacedId Theme => new("economicon.devtools:plain");

    /// <summary>The view model the tools' screens are written against, as their layout files name it.</summary>
    public static NamespacedId ViewModel => new("economicon.devtools:tools-view");

    // The widgets of the tools' own layout this screen reaches by ID: the three fields read off the tree
    // before a command is given, because a command takes no argument, and the transcript, which is told its
    // characters rather than bound because it moves every frame and a frame allocates nothing (progress.md,
    // T7). A pack that renames one of these renames what the tools write into, which is what a stable ID is
    // for (.claude/rules/moddability.md).
    private const string ConsoleEntry = "economicon.devtools:console-entry";
    private const string ConsoleTranscript = "economicon.devtools:console-transcript";
    private const string TunableName = "economicon.devtools:tunable-name";
    private const string TunableValue = "economicon.devtools:tunable-value";
    private const string InspectorQuery = "economicon.devtools:inspector-query";
    private const string PlotSeries = "economicon.devtools:plot-series";
    private const string ScrubName = "economicon.devtools:scrub-name";
    private const string ScrubTick = "economicon.devtools:scrub-tick";

    // The profiler's own frame-pass widget, told its characters rather than bound because the frame's passes
    // move every frame and a frame of the tools allocates nothing, exactly as the transcript is.
    private const string FramePasses = "economicon.devtools:profiler-frame-passes";

    // And the scrubber's own line, told its characters for the same reason: the tick of a jump in progress
    // moves on every frame of it (ReplayScrubber).
    private const string ScrubState = "economicon.devtools:scrub-state";

    // What a plot's own chart widget is declared as, the plot's number after it from 1: the tools take each
    // plot's series off the widget of that name when the screen opens, so a pack that declares fewer plots
    // has fewer and one that renames a plot renames what the tools draw into (.claude/rules/moddability.md).
    private const string Plot = "economicon.devtools:plot-";

    // A presentation assembly keeps no static field of its own (PresentationArchitectureTests), so the
    // screen's own ID is the instance's.
    private readonly NamespacedId _screen = Screen;

    private readonly ScreenLibrary _screens;
    private readonly ThemeLibrary _themes;
    private readonly ToolsView _view;
    private readonly ScreenReload _reload;
    private BoundValues<ToolsView> _bound;
    private ContentError? _showing;
    private int _textKind;
    private int _fieldKind;
    private int _chartKind;

    /// <summary>
    /// The tools over <paramref name="time"/>'s host, read from the screens and the theme
    /// <paramref name="screens"/> and <paramref name="themes"/> loaded. They are closed until
    /// <see cref="Open"/>.
    /// </summary>
    /// <param name="screens">The library the tools' pack's layout files loaded into.</param>
    /// <param name="themes">The library its theme file loaded into.</param>
    /// <param name="time">The time controls the tools' buttons go through.</param>
    /// <param name="run">What a line typed into the console is run by.</param>
    /// <param name="change">What a tunable changed from the panel is submitted through.</param>
    /// <param name="state">What the inspector asks the run for the state it shows through.</param>
    /// <param name="scrubbing">
    /// How the scrubber panel opens a recording, jumps in it and reads where it stands, or null where the
    /// program composing the tools scrubs no recording at all and the panel says so.
    /// </param>
    /// <param name="inTheBackground">
    /// How a build of the screen again (<see cref="BuildItAgain"/>) is run off the frame thread, or null for a
    /// thread of the pool. A game with a loading thread of its own hands that in, and so does a test that waits
    /// for the build.
    /// </param>
    public ToolsScreen(
        ScreenLibrary screens,
        ThemeLibrary themes,
        TimeControls time,
        ConsoleRun run,
        TunableChange change,
        StateQueries state,
        Action<Action>? inTheBackground = null,
        ReplayScrubbing? scrubbing = null)
    {
        ArgumentNullException.ThrowIfNull(screens);
        ArgumentNullException.ThrowIfNull(themes);
        ArgumentNullException.ThrowIfNull(time);
        ArgumentNullException.ThrowIfNull(run);
        ArgumentNullException.ThrowIfNull(change);
        ArgumentNullException.ThrowIfNull(state);
        _screens = screens;
        _themes = themes;

        // Over the library's own widget kinds, not the engine's alone: a widget carries the kind its load
        // resolved against that registry, so a mod's kind in the tools' screen is a kind of this tree too
        // (work/m5-inspector-profiler/progress.md, T9).
        this.Tree = new WidgetTree(screens.Types);
        _view = new ToolsView(time, run, change, state, scrubbing);
        _bound = new BoundValues<ToolsView>(_view);
        _reload = new ScreenReload(screens, Screen, inTheBackground);
        this.ReadTheKindsOffTheTree();
    }

    /// <summary>Where the tools' pack travels beside the binary, for a game's load order.</summary>
    public static string PackFolder =>
        Path.Combine(AppContext.BaseDirectory, "packs", "economicon.devtools");

    /// <summary>
    /// The tree the tools are built in, which is theirs alone: a host lays it out and writes its draw list
    /// after the running screen's, so the tools are drawn over the game and the game is drawn as it was.
    /// </summary>
    /// <remarks>
    /// Another tree from the frame a layout read again goes on view (<see cref="PutOnViewWhatWasBuiltAgain"/>):
    /// the one before it is left exactly as it was, so a frame half way through drawing it reads no tree being
    /// emptied. Whoever draws the tools reads this each frame rather than keeping it.
    /// </remarks>
    public WidgetTree Tree { get; private set; }

    /// <summary>Whether the tools are open over the running screen.</summary>
    public bool IsOpen => Tree.Screen == _screen;

    /// <summary>
    /// Registers the tools' view model, so the load that reads their pack checks every binding its layout
    /// files wrote. Call it before that load.
    /// </summary>
    /// <exception cref="ArgumentException">Something is registered under the tools' view model ID already.</exception>
    public static void RegisterTheViewModel(ViewModelTypes views)
    {
        ArgumentNullException.ThrowIfNull(views);
        views.Register(Screen, ViewModelType.Of<ToolsView>(ViewModel));
    }

    /// <summary>
    /// Opens the tools over the running screen, in the theme their pack gave them. <paramref name="face"/> is
    /// the font they are measured and drawn in, at <paramref name="pixelSize"/> logical pixels. Opening them
    /// twice is opening them again: the tree is built from the pack's defs once more.
    /// </summary>
    /// <exception cref="ArgumentException">
    /// No load published the tools' screen or their theme, which means their pack was not in the load order.
    /// </exception>
    public void Open(IFontFace face, int pixelSize)
    {
        ArgumentNullException.ThrowIfNull(face);
        _bound = new BoundValues<ToolsView>(_view);
        _view.ForgetThePlotsCharts();
        _screens.Open(Tree, Screen, face, pixelSize, Bindings());
        Tree.Restyle(_themes.Resolve(Theme));
        TheChartsThePlotsDrawInto();
    }

    /// <summary>
    /// Closes the tools, leaving their tree holding none of their widgets. The running screen's own tree was
    /// never touched and goes on drawing whatever it was drawing.
    /// </summary>
    /// <exception cref="ArgumentException">The tools are not open.</exception>
    public void Close() => ScreenLibrary.Close(Tree, Screen);

    /// <summary>
    /// Takes whatever the run has answered a time control, then writes every value the tools show that has
    /// moved into its widget, and answers how many widgets it wrote into. <paramref name="tick"/> is the tick
    /// of the publication the frame is drawing, as every other screen's refresh takes it. This is the redraw
    /// a boundary a click asked for arrives on: the control itself never waited for it
    /// (<see cref="TimeControls"/>). Allocates nothing on a frame the run answered nothing in.
    /// </summary>
    public int Refresh(long tick)
    {
        // Before the answers are read, because reading them is also what writes what the profiler shows into
        // its values: a frame that captured a hitch shows it on this frame and not the next one.
        _view.ReadWhatWentOverTheBudget();
        _view.ReadWhatTheRunAnswered();
        _view.ReadWhatTheStateChannelAnswered();
        _view.ReadTheFramesPasses();
        _view.ReadWhereTheScrubStands();
        return _bound.Refresh(tick)
            + (TheTranscriptSaid() ? 1 : 0)
            + (TheFramePassesSaid() ? 1 : 0)
            + (TheScrubStateSaid() ? 1 : 0);
    }

    /// <summary>
    /// Clicks <paramref name="id"/> and gives whatever command the widget the click landed on was bound to,
    /// which is the step a game's own frame takes with the widget reporting the pointer answered. Whatever is
    /// typed into the tools' three entry fields is read off them first, so a command runs against the line as
    /// it stands.
    /// </summary>
    /// <param name="id">The <c>pack:name</c> of the widget to click.</param>
    /// <param name="atMilliseconds">When the click is, on the clock the tools' frames are timed by.</param>
    public InputRefusal ClickAndGiveWhatIsBound(string id, long atMilliseconds)
    {
        ReadWhatWasTyped();
        var refusal = Tree.Click(id, atMilliseconds);
        if (refusal == InputRefusal.None)
        {
            _bound.Clicked(Tree, Tree.WidgetOf(id));
            EmptyWhatTheScrubberTook();
        }

        return refusal;
    }

    /// <summary>
    /// Gives whatever command the widget a click landed on was bound to, which is what the tools do with a
    /// click once the engine's own connection from the window's input has reported it to their tree
    /// (<see cref="ScreenInput.WidgetTheClickLandedOn"/>). Hit testing, the focus a press takes and each
    /// widget's own answer are the tree's, exactly as they are for a click driven by widget ID. Allocates
    /// nothing on a frame no click landed in.
    /// </summary>
    /// <param name="clicked">
    /// The widget the click landed on, or <see cref="WidgetTree.NoWidget"/> where none did.
    /// </param>
    public void GiveWhatIsBoundTo(int clicked)
    {
        if (clicked == WidgetTree.NoWidget)
        {
            return;
        }

        // After the click and not before it: a click moves the focus and the caret and never the characters
        // standing in a field, and a frame that answered no click pays nothing for this.
        ReadWhatWasTyped();
        _bound.Clicked(Tree, clicked);
        EmptyWhatTheScrubberTook();
    }

    /// <summary>
    /// Lists the tunables of the world in the panel, one to a line with its type, range and value. The host
    /// reads them; the panel only shows them.
    /// </summary>
    public void ListTheTunables(string listing) => _view.Tunables = listing;

    // Read once per tree, in this instance's own fields: reading an ID from its text splits the text in two
    // and looking a kind up takes an ID, and a frame of the tools pays for neither (progress.md, T7). A tree
    // built again is another tree, and a kind index means nothing outside the kinds it was numbered in.
    private void ReadTheKindsOffTheTree()
    {
        _textKind = this.Tree.KindFor(WidgetTree.Text);
        _fieldKind = this.Tree.KindFor(WidgetTree.TextField);
        _chartKind = this.Tree.KindFor(WidgetTree.LineChart);
    }

    // A field whose text the scrubber has taken is emptied, so the next recording or tick typed into it
    // stands alone rather than after the last one: text reaches a field at its caret, exactly as a typed key
    // does (progress.md, T4). A field the panel refused what was typed in is left exactly as it was, so the
    // mistake can be read and corrected: select all and Backspace empty it, whether they come from the
    // keyboard or from the control API's own ui:edit (progress.md, T10).
    private void EmptyWhatTheScrubberTook()
    {
        if (_view.ScrubberTookTheName)
        {
            Empty(ScrubName);
        }

        if (_view.ScrubberTookTheTick)
        {
            Empty(ScrubTick);
        }

        _view.ForgetWhatTheScrubberTook();
    }

    // Empties one of the tools' own fields. A pack that removed it, or made it another kind, has nothing to
    // empty, as it has nothing to read.
    private void Empty(string id)
    {
        var widget = Tree.WidgetOf(id);
        if (widget != WidgetTree.NoWidget && Tree.KindOf(widget) == _fieldKind)
        {
            _ = Tree.StateOf<TextFieldWidget>(widget).Editable.Show(default);
        }
    }

    private void ReadWhatWasTyped()
    {
        _view.TypedIntoTheConsole(WhatIsStandingIn(ConsoleEntry));
        _view.TypedAsTheTunable(WhatIsStandingIn(TunableName));
        _view.TypedAsTheValue(WhatIsStandingIn(TunableValue));
        _view.TypedAsTheQuery(WhatIsStandingIn(InspectorQuery));
        _view.TypedAsTheSeries(WhatIsStandingIn(PlotSeries));
        _view.TypedAsTheRecording(WhatIsStandingIn(ScrubName));
        _view.TypedAsTheTick(WhatIsStandingIn(ScrubTick));
    }

    // Each plot's own chart series, taken off the widget the pack declared for that plot. A pack that
    // declared no widget for a plot, or made it another kind, leaves that plot with nothing to draw into:
    // the tools still open and adding a plot then says every plot the screen holds is taken.
    private void TheChartsThePlotsDrawInto()
    {
        for (var plot = 0; plot < MetricPlots.MostPlots; plot++)
        {
            var widget = Tree.WidgetOf(
                string.Create(CultureInfo.InvariantCulture, $"{Plot}{plot + 1}"));
            if (widget == WidgetTree.NoWidget || Tree.KindOf(widget) != _chartKind)
            {
                continue;
            }

            var chart = Tree.StateOf<LineChartWidget>(widget);
            if (chart.SeriesCount > 0)
            {
                _view.PlotDrawsInto(plot, chart.SeriesAt(0));
            }
        }
    }

    // A pack that removed one of the three fields, or made it another kind, leaves nothing standing in it
    // rather than throwing: the tools still open, and the command bound to the button beside it refuses with
    // a reason of its own.
    private ReadOnlySpan<char> WhatIsStandingIn(string id)
    {
        var widget = Tree.WidgetOf(id);
        return widget == WidgetTree.NoWidget || Tree.KindOf(widget) != _fieldKind
            ? default
            : Tree.StateOf<TextFieldWidget>(widget).Editable.Text;
    }

    // Tells the transcript's widget the console's lines, and answers whether they differ from what it was
    // saying. A pack with no transcript, or one that made it another kind, is told nothing: the console still
    // runs and its lines are still read off the view by whoever asks.
    private bool TheTranscriptSaid()
    {
        var widget = Tree.WidgetOf(ConsoleTranscript);
        return widget != WidgetTree.NoWidget
            && Tree.KindOf(widget) == _textKind
            && Tree.StateOf<TextWidget>(widget).Say(_view.Transcript);
    }

    // Tells the profiler's own widget the passes of the frame last submitted, and answers whether they
    // differ from what it was saying. A pack with no such widget is told nothing: the profiler still reads
    // the passes and whoever asks still reads them off the view.
    private bool TheFramePassesSaid()
    {
        var widget = Tree.WidgetOf(FramePasses);
        return widget != WidgetTree.NoWidget
            && Tree.KindOf(widget) == _textKind
            && Tree.StateOf<TextWidget>(widget).Say(_view.FramePasses);
    }

    // Tells the scrubber's own widget where the playback stands, and answers whether that differs from what
    // it was saying. A pack with no such widget is told nothing: the panel still reads the playback and
    // whoever asks still reads the line off the view.
    private bool TheScrubStateSaid()
    {
        var widget = Tree.WidgetOf(ScrubState);
        return widget != WidgetTree.NoWidget
            && Tree.KindOf(widget) == _textKind
            && Tree.StateOf<TextWidget>(widget).Say(_view.ScrubState);
    }

    private ScreenBindings Bindings() => ScreenBindings.Of(
        ViewModelType.Of<ToolsView>(ViewModel),
        _bound,
        text: _view.Text,
        gives: _view.Give);
}
