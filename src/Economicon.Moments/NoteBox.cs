// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Platform;
using Economicon.UI;

namespace Economicon.Moments;

/// <summary>
/// The box a moment's note is typed in: one line asking for it, the field it is typed on and the submit and
/// cancel controls, built from the layout files of the <c>economicon.moments</c> pack into a widget tree of
/// this box's own. The tree underneath is never touched, so whatever the game is drawing keeps drawing as it
/// was while the box is over it and goes on unchanged when it closes. No file here builds one of the box's
/// widgets: everything it shows is a def of that pack (goal.md, <i>Moddability</i>).
/// </summary>
/// <remarks>
/// <para>
/// A game adds <see cref="MomentReporting.PackFolder"/> to its load order beside its own content, registers
/// the box's view model with <see cref="RegisterTheViewModel"/> before that load, and attaches the screen and
/// theme libraries' own stages to it - the same path a mod's pack goes down, which is what lets a data mod
/// restyle or relay out the box. The press that asks for a note, the keyboard and the pointer all reach it
/// through <see cref="MomentReporting"/>, which is the game's interface step; the game itself only draws
/// <see cref="Tree"/>.
/// </para>
/// <para>
/// <b>Two things it is.</b> While a note is being typed the box holds the keyboard and the pointer. Once the
/// note is submitted or given up it holds neither: it only stands for <see cref="HowLongItsLastWordStands"/>
/// saying where the report went, so the player reads that without the game's controls staying locked for it.
/// </para>
/// </remarks>
public sealed partial class NoteBox
{
    /// <summary>The widget the note is typed on, which the box reads the note off.</summary>
    public const string Field = "economicon.moments:note-field";

    /// <summary>The control that finishes the report with what was typed.</summary>
    public const string Submit = "economicon.moments:note-submit";

    /// <summary>The control that gives the moment up.</summary>
    public const string Cancel = "economicon.moments:note-cancel";

    /// <summary>The line the box says what it is asking for, and then what became of the report, on.</summary>
    public const string Said = "economicon.moments:note-said";

    // The box holds no chart, so the tick a chart would record a point at is nothing to it (BoundValues.Refresh).
    private const long NoChartsToRecord = -1;

    /// <summary>What the box asks for while a note is being typed, which its own line says.</summary>
    private const string WhatItAsksFor = "Say what happened in this moment, then submit or cancel.";

    private readonly ScreenLibrary _screens;
    private readonly ThemeLibrary _themes;
    private readonly TimeProvider _clock;
    private readonly IFontFace _face;
    private readonly int _pixelSize;
    private readonly NoteView _view = new();

    // Read once, in this instance's own fields: a presentation assembly keeps no static state of its own, so
    // one process can show many worlds (PresentationArchitectureTests). Looking a kind up takes an ID, and
    // making one from its text splits the text in two.
    private readonly int _textKind;
    private readonly int _fieldKind;
    private readonly int _buttonKind;
    private readonly NamespacedId _screen = Screen;

    private BoundValues<NoteView> _bound;

    // Whether the box is over the game, which a box built ahead of a press is not until that press shows it.
    private bool _itIsOverTheGame;

    // When the box's last word was said, and nothing while it is being typed in or while what it says has
    // something still coming after it: only a last word stands its time and then closes the box.
    private long? _standingSince;

    /// <summary>
    /// A box read from the screens and the theme <paramref name="screens"/> and <paramref name="themes"/>
    /// loaded, measured and drawn in <paramref name="face"/> at <paramref name="pixelSize"/> logical pixels
    /// and standing for as long as <paramref name="clock"/> measures. It is closed until a report asks it
    /// for a note.
    /// </summary>
    /// <param name="screens">The library the report pack's layout file loaded into.</param>
    /// <param name="themes">The library its theme file loaded into.</param>
    /// <param name="clock">What how long the box's last word has stood is measured by.</param>
    /// <param name="face">The font the box is measured and drawn in.</param>
    /// <param name="pixelSize">How large that font is, in logical pixels.</param>
    public NoteBox(
        ScreenLibrary screens, ThemeLibrary themes, TimeProvider clock, IFontFace face, int pixelSize)
    {
        ArgumentNullException.ThrowIfNull(screens);
        ArgumentNullException.ThrowIfNull(themes);
        ArgumentNullException.ThrowIfNull(clock);
        ArgumentNullException.ThrowIfNull(face);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(pixelSize);
        _screens = screens;
        _themes = themes;
        _clock = clock;
        _face = face;
        _pixelSize = pixelSize;
        _bound = new BoundValues<NoteView>(_view);
        _textKind = this.Tree.KindFor(WidgetTree.Text);
        _fieldKind = this.Tree.KindFor(WidgetTree.TextField);
        _buttonKind = this.Tree.KindFor(WidgetTree.Button);
    }

    /// <summary>
    /// How long the box stands showing its last word once the note has been submitted or given up. Long
    /// enough to read where the report went, short enough that nobody has to dismiss it.
    /// </summary>
    public static TimeSpan HowLongItsLastWordStands => TimeSpan.FromSeconds(6);

    /// <summary>The screen the box is, which opens and closes as one.</summary>
    public static NamespacedId Screen => new("economicon.moments:note");

    /// <summary>The theme it is drawn in, which a pack may patch or build another on.</summary>
    public static NamespacedId Theme => new("economicon.moments:plain");

    /// <summary>The view model its layout file is written against, as that file names it.</summary>
    public static NamespacedId ViewModel => new("economicon.moments:note-view");

    /// <summary>
    /// The tree the box is built in, which is the box's alone: a game lays nothing of it out and only writes
    /// its draw list after its own screen's, so the box is drawn over the game and the game as it was.
    /// </summary>
    public WidgetTree Tree { get; } = new();

    /// <summary>Whether the box is over whatever the game is drawing, typed in or only standing.</summary>
    /// <remarks>
    /// Not the same as the tree holding the box's widgets: a box built before a press holds them and is over
    /// nothing until that press puts it on view (<see cref="PrepareOnePiece"/>).
    /// </remarks>
    public bool IsOpen => _itIsOverTheGame;

    /// <summary>
    /// Whether a note is being typed, which is when the box holds the keyboard and the pointer. False while
    /// it only stands saying what became of the report.
    /// </summary>
    internal bool TheNoteIsBeingTyped { get; private set; }

    /// <summary>
    /// Registers the box's view model, so the load that reads the report pack checks every binding its layout
    /// file wrote. Call it before that load.
    /// </summary>
    /// <exception cref="ArgumentException">Something is registered under that view model ID already.</exception>
    public static void RegisterTheViewModel(ViewModelTypes views)
    {
        ArgumentNullException.ThrowIfNull(views);
        views.Register(Screen, ViewModelType.Of<NoteView>(ViewModel));
    }

    /// <summary>
    /// Opens the box over whatever is being drawn and asks for a note, in the theme the report pack gave it.
    /// The field starts empty and holds the keyboard, so the player types without reaching for the pointer.
    /// </summary>
    /// <exception cref="ArgumentException">
    /// No load published the box's screen or its theme, which means the report pack was not in the load order.
    /// </exception>
    internal void AskForANote()
    {
        _view.Said = WhatItAsksFor;
        PutItOnView();
        Tree.Focus(Field);
        TheNoteIsBeingTyped = true;
        _standingSince = null;
        _ = _view.TakeWhatWasAsked();
    }

    /// <summary>
    /// Says <paramref name="said"/> and asks for no more: the field and the controls go dead and the keyboard
    /// and the pointer are the game's again. The box goes on standing, because what it says has something
    /// coming after it; a box that is closed is left closed, there being nothing to show it for.
    /// </summary>
    internal void Says(string said)
    {
        if (this.IsOpen)
        {
            SaysAndAsksNoMore(said);
        }
    }

    /// <summary>
    /// Says the last thing the box has to say about this report - where it went, or why there is none - and
    /// begins standing down: the box shows it for <see cref="HowLongItsLastWordStands"/> and
    /// <see cref="CloseWhenItsLastWordHasStood"/> closes it. A box that has already closed opens again to
    /// say it, which is how a press that got no report at all is answered.
    /// </summary>
    internal void ItsLastWord(string said)
    {
        if (!this.IsOpen)
        {
            PutItOnView();
        }

        SaysAndAsksNoMore(said);
        _standingSince = _clock.GetTimestamp();
    }

    /// <summary>
    /// Closes the box once its last word has stood its time. Called once a frame; a box being typed in, one
    /// whose word has something coming after it, and one already closed are all left alone.
    /// </summary>
    internal void CloseWhenItsLastWordHasStood()
    {
        if (this.IsOpen && _standingSince is { } since
            && _clock.GetElapsedTime(since) >= HowLongItsLastWordStands)
        {
            ScreenLibrary.Close(Tree, _screen);
            _itIsOverTheGame = false;
            _standingSince = null;
        }
    }

    /// <summary>Lays the box out over a window <paramref name="width"/> by <paramref name="height"/> pixels.</summary>
    internal void LayOut(int width, int height) => Tree.LayOut(width, height);

    /// <summary>The note as it stands in the field, which is what a report is finished with.</summary>
    internal string TheNote() => TheField() is { } field ? field.Editable.Text.ToString() : string.Empty;

    /// <summary>What the box is saying, as the widget that shows it has it.</summary>
    internal string WhatItSaid() =>
        WhatIsThere(Said, _textKind) is { } line ? Tree.StateOf<TextWidget>(line).Text : string.Empty;

    /// <summary>
    /// What was asked of the report since this was last read, and <see cref="WhatThePlayerAsked.Nothing"/>
    /// until the next click or press of a control.
    /// </summary>
    internal WhatThePlayerAsked TakeWhatWasAsked() => _view.TakeWhatWasAsked();

    /// <summary>Puts <paramref name="text"/> in where the caret stands, which is what the system typed.</summary>
    internal void Type(ReadOnlySpan<char> text) => _ = Tree.Type(text);

    /// <summary>Shows what an input method is still composing, with its caret inside it.</summary>
    internal void Compose(ReadOnlySpan<char> text, int caret) => _ = Tree.Compose(text, caret);

    /// <summary>Does one editing action to the field, which is what the bindings said a key was.</summary>
    internal void Edit(EditAction action, Clipboard clipboard) => _ = Tree.Edit(action, clipboard);

    /// <summary>
    /// Tells the box what the pointer did over one frame and gives whatever command the control a click
    /// landed on was bound to, answering that widget or <see cref="WidgetTree.NoWidget"/> when none did.
    /// </summary>
    internal int ReportPointerAndGiveWhatIsBound(PointerFrame frame) =>
        WhatWasClicked(Tree.ReportPointer(frame));

    /// <summary>
    /// Tells the box a navigation action fired and gives whatever command the control that answered it was
    /// bound to, which is how a control is pressed from the keyboard alone.
    /// </summary>
    internal int NavigateAndGiveWhatIsBound(NavigationAction action) =>
        WhatWasClicked(Tree.Navigate(action));

    /// <summary>
    /// Clicks the control called <paramref name="id"/> and gives whatever command it was bound to, which is
    /// the same step as a click the pointer landed. For driving the box by widget ID.
    /// </summary>
    internal InputRefusal ClickAndGiveWhatIsBound(string id)
    {
        var refusal = Tree.Click(id, (long)_clock.GetElapsedTime(0).TotalMilliseconds);
        if (refusal == InputRefusal.None)
        {
            _ = WhatWasClicked(Tree.WidgetOf(id));
        }

        return refusal;
    }

    // The screen built out of the pack's defs, in its theme. Opening a box that is open is building it
    // again, which is what a report asked for while the one before it is still being shown wants: the field
    // comes back empty and both controls come back live.
    private void Build()
    {
        // The end of the preparation, whether it had finished or a press got here first: a bind of a screen
        // this call has emptied the tree of would throw, and the pieces a box makes once are made here
        // (NoteBox.Prepared.cs).
        _builtAhead = null;
        _nothingMoreToPrepare = true;
        _bound = new BoundValues<NoteView>(_view);
        _screens.Open(Tree, _screen, _face, _pixelSize, Bindings());
        Tree.Restyle(_themes.Resolve(Theme));
    }

    // What the box says from here on, with nothing of it answering any more: the keyboard goes back to the
    // game rather than staying on a field nothing reads.
    private void SaysAndAsksNoMore(string said)
    {
        _view.Said = said;
        _ = _bound.Refresh(NoChartsToRecord);
        TheNoteIsBeingTyped = false;
        Tree.FocusNothing();
        WhateverIsTypedIn(dead: true);
    }

    private int WhatWasClicked(int widget)
    {
        if (widget != WidgetTree.NoWidget)
        {
            _ = _bound.Clicked(Tree, widget);
        }

        return widget;
    }

    // Which widget the pack put under one of the box's IDs, and nothing where it renamed it, removed it or
    // made it another kind: the box then still opens and still submits or gives the moment up through
    // whatever the pack did keep, rather than throwing at a player who loaded a mod
    // (.claude/rules/moddability.md).
    private int? WhatIsThere(string id, int kind)
    {
        var widget = Tree.WidgetOf(id);
        return widget != WidgetTree.NoWidget && Tree.KindOf(widget) == kind ? widget : null;
    }

    private TextFieldWidget? TheField() =>
        WhatIsThere(Field, _fieldKind) is { } field ? Tree.StateOf<TextFieldWidget>(field) : null;

    // Turns the field and the two controls on or off together, so a box that only stands saying where the
    // report went does not look like one that can still be typed in.
    private void WhateverIsTypedIn(bool dead)
    {
        if (TheField() is { } field)
        {
            field.Enabled = !dead;
        }

        TheControl(Submit, dead);
        TheControl(Cancel, dead);
    }

    private void TheControl(string id, bool dead)
    {
        if (WhatIsThere(id, _buttonKind) is { } control)
        {
            Tree.StateOf<ButtonWidget>(control).Enabled = !dead;
        }
    }

    private ScreenBindings Bindings() => ScreenBindings.Of(
        ViewModelType.Of<NoteView>(ViewModel), _bound, text: _view.Text, gives: _view.Give);
}
