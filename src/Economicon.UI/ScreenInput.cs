// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Platform;

namespace Economicon.UI;

/// <summary>
/// The window's own input on one screen of widgets: what a game hands its host as <c>GameHost.InputStep</c>
/// so that the pointer, the keyboard and the characters the system made of the keys reach the screen in
/// front of the player, and so that a press or a key the screen used does not also act on the game behind
/// it. No game writes this for itself.
/// </summary>
/// <remarks>
/// <para>
/// <b>One frame of it.</b> The frame's key events are read in the order they happened, because an action's
/// state over a whole frame cannot tell a press from the repeat of a held key: each press and repeat is
/// looked up in the player's bindings and told to the screen as the navigation move or the edit it names,
/// the characters the system typed go into whatever field holds the keyboard, and an input method's
/// composition is shown there. Then the pointer is reported where the window has it, with the button, the
/// wheel and the time the owner's clock says. Nothing here names a key: which key does what is the pack's
/// to say, so a player who rebinds one moves this with it.
/// </para>
/// <para>
/// <b>What it answers.</b> The keys the screen really used, so every other key reaches the game as before,
/// and the whole keyboard while a field is being typed in, because every letter is then the field's. The
/// pointer is taken whenever the screen is using it; a press that began on the game behind the screen stays
/// the game's, which the host sees to.
/// </para>
/// <para>
/// <b>Lay the screen out first.</b> The pointer is reported before the frame draws, so the boxes it is
/// tested against are the ones the screen was last laid out to. A screen is laid out before its first frame
/// and whenever the window's size changes; an owner whose screen covers the window lays it out here, before
/// handing the frame over.
/// </para>
/// <para>
/// <b>A frame of it allocates nothing</b> (.claude/rules/performance.md): the keys taken go into one set
/// that is cleared and filled again, and nothing else of a frame is new.
/// </para>
/// </remarks>
public sealed class ScreenInput
{
    private WidgetTree _screen;
    private readonly InputBindings _bindings;
    private readonly Clipboard _clipboard;
    private readonly Func<long> _milliseconds;

    // The keys the screen used over a frame. Kept and cleared each frame, as TakenInput asks of whoever
    // fills it.
    private readonly KeySet _keysTaken = new();

    // Whether the window held the keyboard focus in the frame before, so that the frame it loses it can be
    // told apart from the frames after it. A window that never had the focus - an offscreen run, a hidden
    // one - loses none.
    private bool _theWindowHadTheFocus;

    /// <summary>
    /// The window's input on <paramref name="screen"/>, read through the bindings of
    /// <paramref name="bindings"/>, cutting and pasting through <paramref name="clipboard"/>, and timed by
    /// <paramref name="milliseconds"/>.
    /// </summary>
    /// <param name="screen">The screen the input reaches, which must be laid out before its first frame.</param>
    /// <param name="bindings">
    /// The player's bindings, which say what each key means. These are the host's, so a rebinding the player
    /// made reaches the screen with no further work.
    /// </param>
    /// <param name="clipboard">
    /// Where this screen's copying, cutting and pasting go. A game hands in the system's clipboard; a screen
    /// that should not reach the PC's own hands in one of its own.
    /// </param>
    /// <param name="milliseconds">
    /// A monotonic count of milliseconds, which is what a hover and a double click on this screen are
    /// measured against. It is the owner's own clock, so no game's or world's time reaches a screen.
    /// </param>
    public ScreenInput(WidgetTree screen, InputBindings bindings, Clipboard clipboard, Func<long> milliseconds)
    {
        ArgumentNullException.ThrowIfNull(screen);
        ArgumentNullException.ThrowIfNull(bindings);
        ArgumentNullException.ThrowIfNull(clipboard);
        ArgumentNullException.ThrowIfNull(milliseconds);

        _screen = screen;
        _bindings = bindings;
        _clipboard = clipboard;
        _milliseconds = milliseconds;
    }

    /// <summary>
    /// The screen the input reaches. An owner whose screen was built again as another tree, which is what a
    /// layout file read again does (<see cref="ScreenReload"/>), sets the one on view here before the frame's
    /// input is asked for: the tree before it answers nothing any more. The new one must be laid out first.
    /// </summary>
    public WidgetTree Screen
    {
        get => _screen;
        set
        {
            ArgumentNullException.ThrowIfNull(value);
            _screen = value;
        }
    }

    /// <summary>
    /// Whether the screen is in front of the player this frame. While it is not, the screen is told nothing
    /// at all - no pointer, no key, no character - and nothing of it is left hovered or pressed; the host
    /// hears only of the keys
    /// <see cref="OwnerKeeps"/> kept. A game whose screen is always in front leaves this alone.
    /// </summary>
    public bool Showing { get; set; } = true;

    /// <summary>
    /// The say the screen's owner keeps over a key before the screen is told of it, or nothing where it
    /// keeps none. An owner that shows and hides the screen on a key of its own answers here, and may turn
    /// <see cref="Showing"/> over in the same breath: the keys of a frame are read in the order they
    /// arrived, so the keys before that press are the game's and the keys after it are the screen's.
    /// </summary>
    public KeyTheOwnerKeeps? OwnerKeeps { get; init; }

    /// <summary>
    /// The widget a click landed on in the last frame, or <see cref="WidgetTree.NoWidget"/> where no click
    /// landed. An owner that acts on a click itself - running the command the widget is bound to, pressing
    /// what the player chose - reads this once its host has asked for the frame's input.
    /// </summary>
    public int WidgetTheClickLandedOn { get; private set; }

    /// <summary>
    /// The widget a key activated in the last frame, or <see cref="WidgetTree.NoWidget"/> where none did.
    /// The keyboard's half of <see cref="WidgetTheClickLandedOn"/>: a player using the keyboard alone presses
    /// a widget by giving it the focus and activating it, so an owner that runs what a widget is bound to
    /// reads both.
    /// </summary>
    public int WidgetTheKeyboardPressed { get; private set; }

    /// <summary>
    /// What the screen took of one frame's input, which is what a host asks its interface for after the pump
    /// and before it resolves its bindings.
    /// </summary>
    /// <param name="input">The frame's input, whose key events are read in the order they happened.</param>
    public TakenInput WhatTheScreenTook(InputState input)
    {
        ArgumentNullException.ThrowIfNull(input);

        _keysTaken.Clear();
        WidgetTheKeyboardPressed = WidgetTree.NoWidget;
        var theFocusWasJustLost = this.TheWindowJustLostTheFocus(input);
        if (Showing && _screen.KeyboardIsTaken)
        {
            _keysTaken.AddEveryKey();
        }

        WhatTheKeyboardDid(input);
        if (!Showing || theFocusWasJustLost)
        {
            // A screen taken out of the player's way must not still hold a button looking hovered or
            // pressed for whenever its owner shows it again, and neither must one the player has just left
            // for another window: the system lets go of everything held when a window loses the focus, so a
            // button still held here would read as released over the widget, which is a whole click.
            _screen.ReportThePointerLeft();
            WidgetTheClickLandedOn = WidgetTree.NoWidget;
            return new TakenInput { KeysTaken = _keysTaken };
        }

        WidgetTheClickLandedOn = _screen.ReportPointer(WhatThePointerDid(input));
        return new TakenInput
        {
            PointerIsTaken = _screen.PointerIsTaken,
            KeysTaken = _keysTaken,
            TextIsBeingTyped = _screen.KeyboardIsTaken,
        };
    }

    // The one frame in which the player went from this window to another one. The focus is read as a state
    // rather than as an event because that is what the pump leaves behind, and only the change matters: a
    // screen whose window simply never had the focus goes on taking the input injected into it.
    private bool TheWindowJustLostTheFocus(InputState input)
    {
        var lost = _theWindowHadTheFocus && !input.WindowFocused;
        _theWindowHadTheFocus = input.WindowFocused;
        return lost;
    }

    private void WhatTheKeyboardDid(InputState input)
    {
        for (var at = 0; at < input.EventCount; at++)
        {
            var happened = input.EventAt(at);
            switch (happened.Kind)
            {
                case InputEventKind.KeyPress or InputEventKind.KeyRepeat:
                    WhatAKeyDid(input, happened.Key, happened.Kind == InputEventKind.KeyPress);
                    break;
                case InputEventKind.TypedText when Showing && _screen.KeyboardIsTaken:
                    _ = _screen.Type(happened.Text);
                    break;
                case InputEventKind.Composition when Showing && _screen.KeyboardIsTaken:
                    _ = _screen.Compose(happened.Text, happened.CompositionCaret);
                    break;
                default:
                    break;
            }
        }
    }

    // One key of the frame, as the player's bindings name it: what the screen's owner keeps for itself
    // first, then, while the screen is showing, the navigation move or the edit that action is. A key the
    // screen used goes into the set the host is told about; a key it did nothing with reaches the game.
    private void WhatAKeyDid(InputState input, Key key, bool pressed)
    {
        if (!_bindings.TryAction(key, input, out var action))
        {
            return;
        }

        if (OwnerKeeps is not null && OwnerKeeps(action, key, pressed))
        {
            _keysTaken.Add(key);
            return;
        }

        if (!Showing)
        {
            return;
        }

        if (NavigationActions.TryOf(action, out var navigation))
        {
            var answered = _screen.Navigate(navigation);
            if (answered != WidgetTree.NoWidget)
            {
                _keysTaken.Add(key);

                // Named rather than acted on here: what a widget is bound to opens a screen and reads the
                // loaded content, which never belongs inside a frame, so the owner runs it between frames
                // exactly as it does for a click (design section 4.2).
                if (navigation == NavigationAction.Activate)
                {
                    WidgetTheKeyboardPressed = answered;
                }
            }
        }
        else if (EditActions.TryOf(action, out var edit) && _screen.Edit(edit, _clipboard) != WidgetTree.NoWidget)
        {
            _keysTaken.Add(key);
        }
    }

    // What the pointer did over the frame, in the pixels the window reports it in. Which button this is, is
    // the engine's own: a screen answers the one the player points with, and a game's own bindings on it are
    // what the screen takes while the pointer is over one of its widgets.
    private PointerFrame WhatThePointerDid(InputState input) =>
        new((int)input.MouseX, (int)input.MouseY)
        {
            WentDown = input.WasMouseButtonPressed(MouseButton.Left),
            WentUp = input.WasMouseButtonReleased(MouseButton.Left),
            IsDown = input.IsMouseButtonHeld(MouseButton.Left),
            WheelNotches = (int)input.WheelY,
            AtMilliseconds = _milliseconds(),
        };
}
