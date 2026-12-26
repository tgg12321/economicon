// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using System.Numerics;
using System.Text;
using Economicon.Core;
using Economicon.Host;
using Economicon.Platform;
using Economicon.Render;
using Economicon.UI;

namespace IdleGame.Presentation;

/// <summary>
/// The game's screens as the window shows them: the widget tree one of the base pack's layouts was built
/// into, the look and wording a theme and a language gave it, and the frame that draws it over the yard.
/// Nothing of a screen is built here - every widget, binding, command, colour and line of text comes out of
/// the pack (samples/IdleGameScreens/pack), and this opens one by its ID and draws it.
/// </summary>
/// <remarks>
/// Every widget a player uses carries the ID its layout entry was written under, so <see cref="Click"/> and
/// <see cref="TreeAsJson"/> name the same widgets a modder patches by.
/// </remarks>
public sealed class GameScreens : IDisposable
{
    /// <summary>The size the screens' text is laid out at, in logical pixels.</summary>
    public const int PixelSize = 14;

    /// <summary>
    /// The widget a player types a new interface size into, as the base pack's layout names it. Only the
    /// settings screen holds it; every other screen of the game has nothing to take from a field.
    /// </summary>
    private const string TheScaleField = "idle.screens:interface-scale-field";

    /// <summary>
    /// The most sprites one frame of a screen puts before the renderer: every quad it fills and every glyph
    /// it draws reach the GPU as sprites, so a host sizes its renderer with room for these beside the game's
    /// own.
    /// </summary>
    public const int MostSprites = MostQuads + MostGlyphs;

    // How much one frame of interface may draw. A screen of this game is a panel of a few dozen widgets, and
    // the longest run of lines on it is the price chart's, which the chart reduces to the pixels of its plot.
    private const int MostQuads = 256;
    private const int MostGlyphRuns = 128;
    private const int MostGlyphs = 2_048;
    private const int MostLines = 8;
    private const int MostLinePoints = 4_096;

    private readonly ScreenLook _look;
    private readonly GameReadings _readings;
    private readonly ScreenReads _reads = new();
    private readonly ViewModelType _view = ViewModelType.Of<GameReadings>(View);
    private readonly WidgetTree _tree = new();

    // The screens the run's packs brought, by the view model each registered. Empty for a run with no pack
    // of its own loaded, which is every run of the game alone.
    private readonly ImmutableArray<ScreensOfAPack> _fromThePacks;

    private readonly UiDrawList _list = new(
        new DrawQuad[MostQuads],
        new DrawGlyphRun[MostGlyphRuns],
        new LaidOutGlyph[MostGlyphs],
        new DrawPolyline[MostLines],
        new Vector2[MostLinePoints]);

    // The engine's own connection from the window's input to the tree above, or null until a run gives the
    // screens the window's input. The tree is built afresh into the same object by every Show, so one
    // connection stands for every screen the game opens.
    private ScreenInput? _input;

    // What the widgets on view are bound through, or null before a screen was shown. The game's own screens
    // are bound to the game's readings and a pack's to that pack's own view model, so this is the handle
    // with the view model's type erased: refreshing, rewording and clicking go the same way for both.
    private ScreenBindings? _bindings;
    private TextDrawer? _text;
    private UiDrawer? _drawer;
    private PresentationSet? _drawnWith;
    private int _font = PackFontResult.NoFont;
    private bool _laidOut;
    private long _framesDrawn;

    // The widget the pointer last pressed and let go of, waiting for what that press asks the game for, or
    // NoWidget where nothing is waiting. The two halves are apart because a press opens a screen, which
    // reads the loaded defs and allocates: the pointer is reported where the screen stands still, inside the
    // frame, and what the press asks for happens between frames (work/m7-idle-game/questions.md, A7).
    private int _clicked = WidgetTree.NoWidget;

    /// <summary>
    /// Shows the screens of <paramref name="readings"/> out of <paramref name="look"/>, and the screens
    /// <paramref name="fromThePacks"/> says the run's packs brought. Nothing is on screen until
    /// <see cref="Show"/> names one.
    /// </summary>
    /// <param name="look">Everything the screens are read, styled, worded and drawn from.</param>
    /// <param name="readings">What the game's own screens show and what their buttons give.</param>
    /// <param name="fromThePacks">
    /// The view model each loaded pack registered and new bindings of it, for a screen of that pack's own
    /// layout. Left out by a run with no pack of its own loaded.
    /// </param>
    /// <exception cref="ArgumentNullException"><paramref name="look"/> or <paramref name="readings"/> is null.</exception>
    public GameScreens(
        ScreenLook look, GameReadings readings, ImmutableArray<ScreensOfAPack> fromThePacks = default)
    {
        ArgumentNullException.ThrowIfNull(look);
        ArgumentNullException.ThrowIfNull(readings);
        _look = look;
        _readings = readings;
        _fromThePacks = fromThePacks.IsDefault ? [] : fromThePacks;
    }

    /// <summary>The ID the game registers its view model under, which both layouts name as their view.</summary>
    public static NamespacedId View => new("idle.screens:game");

    /// <summary>The theme the screens are drawn in, whose styles hold every colour on them.</summary>
    public static NamespacedId Dusk => new("idle.screens:dusk");

    /// <summary>The screen of what the player owns and what the next of each kind costs.</summary>
    public static NamespacedId Workshops => new("idle.screens:workshops");

    /// <summary>The screen of the market: stock, price, the price over time and the two orders.</summary>
    public static NamespacedId Market => new("idle.screens:market");

    /// <summary>The screen of what each upgrade costs, whether it is bought, and starting the run over.</summary>
    public static NamespacedId Upgrades => new("idle.screens:upgrades");

    /// <summary>
    /// The screen of what the player chose about the program: how large the interface is, the size and mode
    /// the window opens in, and the key one of the game's actions answers to.
    /// </summary>
    public static NamespacedId Settings => new("idle.screens:settings");

    /// <summary>The font the theme's styles name, read out of the screens' own pack.</summary>
    public static NamespacedId BodyFont => new("idle.screens:body");

    /// <summary>The view of the host the screen is drawn in, which draws after the yard beneath it.</summary>
    public static NamespacedId Drawn => new("idle.screens:drawn");

    /// <summary>The screen on view, or null before one was shown.</summary>
    public NamespacedId? Screen => _tree.Screen;

    /// <summary>How many widgets the screen on view holds, the root among them.</summary>
    public int Widgets => _tree.Count;

    /// <summary>
    /// The ID of the widget the keyboard belongs to, or null when none does: nothing has taken it yet, or
    /// the screen on view was built afresh and left it on nothing. Read every frame, so an agent playing by
    /// the keyboard alone sees where the focus is without a window (.claude/rules/visibility.md).
    /// </summary>
    public string? Focused => _tree.Focused == WidgetTree.NoWidget ? null : _tree.IdOf(_tree.Focused);

    /// <summary>How many glyphs of the screen the last frame drew.</summary>
    public int GlyphsDrawn => _text?.Report.GlyphsDrawn ?? 0;

    /// <summary>How many glyphs the last frame wanted and the atlas did not hold yet.</summary>
    public int GlyphsPending => _text?.Report.GlyphsPending ?? 0;

    /// <summary>
    /// How many of the atlas's pages are still carrying rows to the GPU. A page in flight refuses to be
    /// given up, because a frame the GPU has not finished may be reading those pixels, so whoever owns the
    /// frames draws them until this is zero before disposing the screens (<see cref="Dispose"/>).
    /// </summary>
    public int PagesWaitingForTheGpu => _text?.Report.PagesWaitingForTheGpu ?? 0;

    /// <summary>
    /// What a control client reads this screen through and drives it by: the tree as JSON and an input by
    /// widget ID, each served at the point of a frame where the screen stands still
    /// (<see cref="ScreenReads"/>), so an agent reaches the game exactly where a real pointer does.
    /// </summary>
    public ScreenReads Reads => _reads;

    /// <summary>The theme the screen is drawn in, or null before a switch put one on it.</summary>
    public NamespacedId? LookInUse => _drawnWith?.Theme.Theme;

    /// <summary>The code of the language the screen is worded in, or null before a switch put one on it.</summary>
    public string? LanguageInUse => _drawnWith?.Language;

    /// <summary>
    /// Opens the screen's own view of <paramref name="host"/>, which draws whatever <see cref="Show"/> put on
    /// view. It is opened after the views that read the game's publications, so a frame draws the numbers of
    /// the publication the readings have just taken.
    /// </summary>
    /// <exception cref="ArgumentNullException"><paramref name="host"/> is null.</exception>
    public void Open(GameHost host)
    {
        ArgumentNullException.ThrowIfNull(host);
        host.OpenView(Drawn, this.Draw);
    }

    /// <summary>
    /// Builds <paramref name="screen"/> out of the pack's layout and puts it on view, closing whatever was on
    /// view before it. Heavy one-off work that reads the loaded defs, so it is called off the thread that
    /// draws, before the frame that shows the screen.
    /// </summary>
    /// <param name="screen">The <c>pack:name</c> of a screen the base pack's layout declares.</param>
    /// <exception cref="ArgumentException">No load published a screen of that ID.</exception>
    public void Show(NamespacedId screen)
    {
        // A screen of a pack's own is bound to that pack's view model and filled by that pack's own code, so
        // the game builds no bindings of its readings for it and fills none of its wordings: all it does is
        // open the layout the pack declared with what the pack handed it.
        if (this.WhatAPackBindsTheScreenThrough(screen) is { } brought)
        {
            _look.Screens.Open(_tree, screen, _look.Face, PixelSize, brought);
            _bindings = brought;
            this.ScreenIsNew();
            return;
        }

        var bound = new BoundValues<GameReadings>(_readings);
        var bindings = ScreenBindings.Of(
            _view,
            bound,
            text: _readings.Text,
            truth: _readings.Truth,
            rows: _readings.Rows,
            gives: _readings.Give,
            whole: _readings.Whole,
            point: _readings.FixedPoint,
            texts: _look.Texts);
        _look.Screens.Open(_tree, screen, _look.Face, PixelSize, bindings);
        FillTheWordingsOfTheScreen(bound, _tree, _readings);
        _bindings = bindings;
        this.ScreenIsNew();
    }

    // Which pack's bindings a screen is opened with, or null for a screen of the game's own view model and
    // for one that names no view model at all. The view a screen names is the pack's word for it, read off
    // the load rather than guessed from the screen's ID, so a pack that adds a screen to the game's own view
    // model is still the game's to bind.
    private ScreenBindings? WhatAPackBindsTheScreenThrough(NamespacedId screen)
    {
        if (TheViewNamedBy(_look.Screens, screen) is not { } view || view == View)
        {
            return null;
        }

        foreach (var brought in _fromThePacks)
        {
            if (brought.View == view)
            {
                return brought.Bindings();
            }
        }

        throw new ArgumentException(
            $"Screen '{screen}' reads view model '{view}', and no pack of this run brought screens of it. "
            + $"The packs brought {(_fromThePacks.Length == 0 ? "none" : TheViewsBrought(_fromThePacks))}.",
            nameof(screen));
    }

    private static NamespacedId? TheViewNamedBy(ScreenLibrary screens, NamespacedId screen)
    {
        foreach (var published in screens.Screens)
        {
            if (published.Id == screen)
            {
                return published.View;
            }
        }

        return null;
    }

    private static string TheViewsBrought(ImmutableArray<ScreensOfAPack> fromThePacks) =>
        string.Join(", ", fromThePacks.Select(brought => brought.View.ToString()));

    // The widgets are new, so the look in use has reached none of them and none of them has a place yet: the
    // next frame styles, words and lays out the whole screen rather than leaving it in the plain style every
    // widget opens in.
    private void ScreenIsNew()
    {
        _drawnWith = null;
        _laidOut = false;
    }

    /// <summary>
    /// Gives the screen on view the window's own input, which is what a person at the window plays with: the
    /// pointer, the keyboard through the player's own bindings and the characters the system made of the keys
    /// all reach the screen over the engine's one connection, and a press or a key the screen used never also
    /// reaches the game behind it. What a press asks the game for is run between frames by
    /// <see cref="PressWhatWasClicked"/>, exactly as a click by widget ID is.
    /// </summary>
    /// <param name="host">The host whose window the input comes from and whose bindings name the keys.</param>
    /// <param name="clipboard">Where the screen's copying, cutting and pasting go.</param>
    /// <param name="milliseconds">
    /// A monotonic count of milliseconds, which is what a hover and a double click on the screen are measured
    /// against. The caller's own clock, so no world's time reaches a screen.
    /// </param>
    /// <exception cref="ArgumentNullException">Any argument is null.</exception>
    public void TakeTheWindowsInput(GameHost host, Clipboard clipboard, Func<long> milliseconds)
    {
        ArgumentNullException.ThrowIfNull(host);
        _input = new ScreenInput(_tree, host.Bindings, clipboard, milliseconds);
        host.InputStep = this.WhatTheScreenTookOfTheWindowsInput;
    }

    /// <summary>
    /// Clicks the widget <paramref name="id"/> names, as a player's pointer would: the press and the release
    /// both land on it, so a button gives the command its layout entry names.
    /// </summary>
    /// <param name="id">The ID the layout gave the widget.</param>
    /// <param name="atMilliseconds">When the click happened, in the clock the screen is driven by.</param>
    /// <returns>Why the screen refused it, or <see cref="InputRefusal.None"/>.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="id"/> is null.</exception>
    public InputRefusal Click(string id, long atMilliseconds)
    {
        var refusal = this.ReportAClickOn(id, atMilliseconds);
        _ = this.PressWhatWasClicked();
        return refusal;
    }

    /// <summary>
    /// Reports the pointer pressing and letting go of the widget <paramref name="id"/> names, leaving what
    /// that press asks the game for to <see cref="PressWhatWasClicked"/>. Nothing here reads the loaded defs
    /// or allocates, so this half is the half a frame may serve: it is what a client's click by widget ID is
    /// applied through (<see cref="Reads"/>).
    /// </summary>
    /// <param name="id">The ID the layout gave the widget.</param>
    /// <param name="atMilliseconds">When the click happened, in the clock the screen is driven by.</param>
    /// <returns>Why the screen refused it, or <see cref="InputRefusal.None"/>.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="id"/> is null.</exception>
    public InputRefusal ReportAClickOn(string id, long atMilliseconds)
    {
        var refusal = _tree.Click(id, atMilliseconds);
        if (refusal == InputRefusal.None)
        {
            // A screen has been shown by the time a click reaches a widget, because an unlaid-out tree
            // refuses the pointer outright.
            _clicked = _tree.WidgetOf(id);
        }

        return refusal;
    }

    /// <summary>
    /// Types <paramref name="text"/> into the widget <paramref name="id"/> names, as a player at the
    /// keyboard would: the widget is given the keyboard first and the text then reaches it along the path a
    /// typed key takes, so what the field refuses is what a player would be refused. What was typed is read
    /// by the next frame (<see cref="Draw"/>). Nothing here reads the loaded defs or allocates.
    /// </summary>
    /// <param name="id">The ID the layout gave the widget.</param>
    /// <param name="text">What was typed: one character, or a whole input method's commit.</param>
    /// <returns>Why the screen refused it, or <see cref="InputRefusal.None"/>.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="id"/> is null.</exception>
    public InputRefusal TypeInto(string id, string text) => _tree.TypeInto(id, text);

    /// <summary>
    /// Asks the game for whatever the last reported click asks of it - the command the widget was bound to
    /// and the screen its layout entry opens - and answers whether there was one to ask for. Called between
    /// frames, because opening a screen reads the loaded defs and allocates (design section 4.2).
    /// </summary>
    public bool PressWhatWasClicked()
    {
        if (_clicked == WidgetTree.NoWidget)
        {
            return false;
        }

        // Taken before the press, because opening a screen builds the tree afresh and no widget of the new
        // screen stands under the number the old one did.
        var pressed = _clicked;
        _clicked = WidgetTree.NoWidget;
        this.WhatAPressOnItAsksFor(pressed);
        return true;
    }

    /// <summary>
    /// Tells the screen a key fired <paramref name="action"/>, as a host does once per key event its
    /// bindings resolved: the focus moves between widgets, the widget holding it answers the rest, and
    /// activating one gives the command its layout entry names and opens the screen that entry names.
    /// Answers the ID of the widget that answered, or null where none did.
    /// </summary>
    /// <remarks>
    /// Called between frames, as <see cref="Click"/> is and for the same reason: opening a screen reads the
    /// loaded defs and allocates, which never belongs on the thread that draws (design section 4.2).
    /// </remarks>
    public string? Navigate(NavigationAction action)
    {
        var answered = _tree.Navigate(action);
        if (answered == WidgetTree.NoWidget)
        {
            return null;
        }

        // Read before the screen is opened: opening one builds the tree afresh, and no widget of the new
        // screen stands under the number the old one did.
        var id = _tree.IdOf(answered);
        if (action == NavigationAction.Activate)
        {
            this.WhatAPressOnItAsksFor(answered);
        }

        return id;
    }

    /// <summary>
    /// The screen on view as one JSON object in the engine's own shape: every widget with its ID, its kind,
    /// what it says, where it sits, where it was laid out and the rows it carries, so an agent reads the whole
    /// widget tree without a window (.claude/rules/visibility.md). Null until a frame has laid the screen
    /// out, because a widget has no place before then. Called between frames.
    /// </summary>
    /// <param name="frame">The frame the copy is of, which the copy carries.</param>
    public string? TreeAsJson(long frame)
    {
        if (!_laidOut)
        {
            return null;
        }

        var copy = new ScreenCopy();
        copy.Take(_tree, frame);
        using var bytes = new MemoryStream();
        ScreenCopyJson.Write(copy, bytes);
        return Encoding.UTF8.GetString(bytes.GetBuffer(), 0, (int)bytes.Length);
    }

    /// <summary>
    /// Rasterizes the glyphs the frames asked for and carries the atlas pages to the GPU, answering how many
    /// glyphs it rasterized. Heavy one-off work, so it runs on a thread of the caller's own and never on the
    /// thread that draws (design section 4.2): a frame that finds a glyph missing draws without it rather
    /// than waiting. Nothing to do until the first frame has built the drawer.
    /// </summary>
    public int SendGlyphsToTheGpu() => _text?.SendGlyphsToTheGpu() ?? 0;

    /// <summary>
    /// Drops the atlas pages the screens' text was drawn from and the slot a client's asks are served in. They are textures of the host's own renderer,
    /// so this goes before the host is disposed, and after frames have been drawn until
    /// <see cref="PagesWaitingForTheGpu"/> is zero.
    /// </summary>
    public void Dispose()
    {
        _reads.Dispose();
        _text?.Dispose();
    }

    // One frame of the window's input on the screen, which is the host's interface step. The widget the
    // player pressed is written down and never acted on here: what it is bound to opens a screen and reads
    // the loaded defs, which belongs between frames (design section 4.2). The pointer's click wins over a
    // key's activation in the one frame that holds both, because a player who clicked is looking at what
    // they clicked. Allocates nothing.
    private TakenInput WhatTheScreenTookOfTheWindowsInput(InputState input)
    {
        // A screen built afresh has no widget's place until a frame has laid it out, and the pointer is
        // reported against the boxes a layout gave: so until then the screen is not yet in front of the
        // player, and the frame that opens one carries no input onto it. Nothing a player can do inside one
        // frame is lost by that.
        _input!.Showing = _laidOut;
        var taken = _input.WhatTheScreenTook(input);
        var pressed = _input.WidgetTheClickLandedOn != WidgetTree.NoWidget
            ? _input.WidgetTheClickLandedOn
            : _input.WidgetTheKeyboardPressed;
        if (pressed != WidgetTree.NoWidget)
        {
            _clicked = pressed;
        }

        return taken;
    }

    // What a press on one widget asks the game for: the command it was bound to, and then the screen its
    // layout entry opens. The command goes first, because opening a screen builds the tree afresh and the
    // widget that was pressed is no longer in it.
    private void WhatAPressOnItAsksFor(int widget)
    {
        this.TakeWhatTheScreenPicked();
        _bindings!.Clicked(_tree, widget);
        if (_tree.ScreenOpenedBy(widget) is { } screen)
        {
            this.Show(screen);
        }
    }

    // What the player picked out of the tables on the screen, read just before a command is given: the row
    // picked in a table is the good, the kind of workshop or the upgrade that command is of, so picking a row
    // and pressing the button beneath it is all a player does. A table nothing is picked in, and a table the
    // screen on view does not hold, leave the choice as it was, which is the first row of a new game.
    private void TakeWhatTheScreenPicked()
    {
        if (RowPickedIn(_tree, "idle.screens:goods") is { } good)
        {
            _readings.ChosenGood = good;
        }

        if (RowPickedIn(_tree, "idle.screens:kinds") is { } kind)
        {
            _readings.ChosenKind = kind;
        }

        if (RowPickedIn(_tree, "idle.screens:upgrades-table") is { } upgrade)
        {
            _readings.ChosenUpgrade = upgrade;
        }
    }

    // The row picked in the table of that ID, or nothing where the screen on view holds no such table or no
    // row of it is picked.
    private static int? RowPickedIn(WidgetTree tree, string id)
    {
        var widget = tree.WidgetOf(id);
        if (widget == WidgetTree.NoWidget)
        {
            return null;
        }

        var picked = tree.StateOf<TableWidget>(widget).SelectedRow;
        return picked == TableWidget.NoRow ? null : picked;
    }

    // Which of the game's own readings fills the {name} of which widget's wording. A layout file names the
    // text a widget says, and each language words it, but nothing in the file says what fills a placeholder
    // of that wording, so the game says it here (work/m7-idle-game/questions.md, A6). The names are the
    // readings' own, so a wording that names another placeholder shows its braces rather than a number.
    private static void FillTheWordingsOfTheScreen(
        BoundValues<GameReadings> bound, WidgetTree tree, GameReadings readings)
    {
        FillWithACount(bound, tree, "idle.screens:workshops-purse", nameof(GameReadings.Purse), readings);
        FillWithACount(bound, tree, "idle.screens:market-purse", nameof(GameReadings.Purse), readings);
        FillWithACount(bound, tree, "idle.screens:upgrades-purse", nameof(GameReadings.Purse), readings);
        FillWithAPrice(bound, tree, "idle.screens:market-price", nameof(GameReadings.ShownPrice), readings);
        FillWithACount(bound, tree, "idle.screens:carrying-on", nameof(GameReadings.SecondsCaughtUp), readings);
        FillWithACount(bound, tree, "idle.screens:carrying-on", nameof(GameReadings.SecondsAway), readings);
        FillWithACount(bound, tree, "idle.screens:interface-scale", nameof(GameReadings.InterfaceScaleInForce), readings);
        FillWithAText(bound, tree, "idle.screens:window-size", nameof(GameReadings.WindowSizeInForce), readings);
        FillWithAText(bound, tree, "idle.screens:window-mode", nameof(GameReadings.WindowModeInForce), readings);
        FillWithTheWordingOfAnId(bound, tree, "idle.screens:key", nameof(GameReadings.ActionInForce), readings);
        FillWithAText(bound, tree, "idle.screens:key", nameof(GameReadings.KeyInForce), readings);
        FillWithTheWordingOfAnId(
            bound, tree, "idle.screens:when-the-change-acts", nameof(GameReadings.WhenTheChangeActs), readings);
    }

    private static void FillWithAText(
        BoundValues<GameReadings> bound, WidgetTree tree, string widget, string reading, GameReadings readings)
    {
        if (SayingWidget(tree, widget) is { } said)
        {
            bound.Fills(said, reading, readings.Text);
        }
    }

    // The action on view is an ID, and which actions there are is the packs' to say, so the screen reads the
    // wording content gives that ID rather than the ID itself; an action no pack words reads as its ID.
    private static void FillWithTheWordingOfAnId(
        BoundValues<GameReadings> bound, WidgetTree tree, string widget, string reading, GameReadings readings)
    {
        if (SayingWidget(tree, widget) is { } said)
        {
            bound.FillsWithTheWordingOf(said, reading, readings.Text);
        }
    }

    private static void FillWithACount(
        BoundValues<GameReadings> bound, WidgetTree tree, string widget, string reading, GameReadings readings)
    {
        if (SayingWidget(tree, widget) is { } said)
        {
            bound.Fills(said, reading, readings.Whole);
        }
    }

    private static void FillWithAPrice(
        BoundValues<GameReadings> bound, WidgetTree tree, string widget, string reading, GameReadings readings)
    {
        if (SayingWidget(tree, widget) is { } said)
        {
            bound.Fills(said, reading, readings.FixedPoint);
        }
    }

    // What the player typed into the screen's own number field, taken once, when they type it: a field left
    // holding a number must not put that number back into force every frame, or a change made anywhere else
    // while the screen is open - econ settings set, the control API - would be undone by the frame after it.
    // The settings are then brought up to whatever is in force, however it was changed. A screen holding no
    // such field has nothing to take, which is every screen of this game but the settings.
    private void TakeWhatWasTypedIn()
    {
        var widget = _tree.WidgetOf(TheScaleField);
        if (widget != WidgetTree.NoWidget)
        {
            var typed = _tree.StateOf<NumberFieldWidget>(widget);
            if (!_laidOut)
            {
                // The field opens holding the size in force, so a player reads what he has before he types
                // and the screen is not drawn as a refusal - an empty field holds no number - before anyone
                // has typed in it. Only on the screen's first frame: a field the player is in must never be
                // written over by the frame after him, and showing a value leaves his change untaken.
                //
                // Shown with all of it selected, so the first digit he types puts a size of his own in place
                // of this one rather than onto the end of a number he never typed.
                typed.ShowTheWholeNumber(_readings.InterfaceScaleInForce);
                typed.Editable.SelectAll();
            }
            else if (typed.Editable.Changed && typed.Refusal == NumberRefusal.None)
            {
                typed.Editable.TakeTheChange();
                _ = _readings.ScaleTheInterface(typed.WholeNumber);
            }
        }

        _readings.ShowWhatIsInForce();
    }

    // The text widget of that ID, or nothing where the screen on view has none: each screen holds its own
    // widgets, and the fills above cover both screens.
    private static TextWidget? SayingWidget(WidgetTree tree, string id) =>
        tree.WidgetOf(id) is var widget && widget != WidgetTree.NoWidget
            ? tree.StateOf<TextWidget>(widget)
            : null;

    // One frame of the screen, as a game draws one: take what the player typed into the screen's own field,
    // take whatever look the switch has put in use, refresh the bound values from the publication the
    // readings took, lay the screen out for this frame's pixels at the player's own interface scale, write
    // its draw list and draw it. Allocates nothing.
    private void Draw(ViewFrame frame)
    {
        var (width, height) = frame.SizeInPixels;
        _text ??= new TextDrawer(frame.Renderer, _look.Glyphs);
        _drawer ??= new UiDrawer(frame.Renderer, _text);

        // Laid out from the frame it is handed, never from the host's own size, so the same screen draws a
        // window's frame and an offscreen picture of whatever size was asked for.
        frame.Renderer.UseCamera(RenderPass.Ui, OrthographicCamera.OverPixels(width, height));
        _text.StartFrame();
        this.TakeWhatWasTypedIn();
        var changed = this.TookANewLook();
        if (_bindings is { } bindings && _readings.ShownTick > GameReadings.NothingPublished)
        {
            changed += bindings.Refresh(_readings.ShownTick);
        }

        // The player's own scale multiplies the display's, so a screen laid out here is the size the player
        // asked for. The draw list is written in logical units and the drawer turns them into pixels, so the
        // layout and the draw are given the same scale. The frame's own pixels go in as they are: the layout
        // turns them into logical units itself, and converting them here first halved the screen at twice the
        // size and doubled it at half (progress.md, 2026-12-26).
        var scale = UiScale.Of(frame.DisplayScale, frame.InterfaceScalePercent);
        _tree.LayOut(width, height, scale);
        _laidOut = true;
        _list.StartFrame(_tree.RectangleOf(WidgetTree.Root));
        _tree.WriteDrawList(_list);
        if (_font != PackFontResult.NoFont)
        {
            _drawer.Draw(_list, scale, _font);
        }

        // Last, which is where this frame's own glyphs have already been asked for: the switch warms the
        // glyphs of the look it is bringing without refilling the atlas under the frame.
        _look.Switching.Advance();

        // After the draw list is written, which is the point of the frame where the screen stands still and
        // nothing this frame draws can change under it: a client waiting for the tree has its copy taken
        // here and an input it asked for is applied here. Two volatile reads where nobody is waiting, so a
        // frame nobody drives allocates nothing.
        _reads.ServeTheFrame(_tree, _framesDrawn++);
        frame.ReportBinding(changed, rowsCompared: 0, rowsRebuilt: 0);
    }

    // What a game writes to put a new look and wording on screen: one comparison a frame, and when the
    // switch has published a set the screen is not drawn in, every widget's style is resolved again and
    // every text it says is filled again, both before this frame draws anything.
    private int TookANewLook()
    {
        if (_look.Switching.InUse is not { } set || ReferenceEquals(set, _drawnWith))
        {
            return 0;
        }

        _drawnWith = set;
        _tree.Restyle(set.Theme);
        var reworded = _bindings?.Reword() ?? 0;

        // One font for the whole screen: a draw list is drawn from one font's pages, and every style of this
        // theme names the same font. It is read from the style of the screen's own panel, which is the one
        // widget both layouts put under the root, so nothing here names a screen.
        _font = _tree.ChildCountOf(WidgetTree.Root) > 0
            ? set.Art.FontOf(_tree.StyleNumberOf(_tree.ChildOf(WidgetTree.Root, 0)))
            : PackFontResult.NoFont;
        return reworded;
    }
}
