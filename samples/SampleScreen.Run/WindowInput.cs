// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Host;
using Economicon.Platform;
using Economicon.UI;
using SampleScreen.Presentation;

namespace SampleScreen.Run;

/// <summary>
/// The window's own input on the sample's screen: the pointer, the wheel, the keys the loaded packs bind and
/// the characters the system made of them all reach the screen over the engine's one connection
/// (<see cref="ScreenInput"/>), and a press or a key the screen used never also reaches the simulation behind
/// it. The sample writes no input of its own: this hands the frame's input over and runs what a press asked
/// the game for between frames, which is the whole of what the engine leaves to a screen's owner.
/// </summary>
internal sealed class WindowInput
{
    private readonly ScreenView _view;
    private readonly ScreenInput _input;

    // What a press landed on, kept from the frame it happened in until the run is between frames: pressing it
    // gives a command and may open a screen, which reads the loaded defs and allocates, and neither belongs
    // on the frame path (design section 4.2).
    private int _pressed = WidgetTree.NoWidget;

    /// <summary>
    /// The window's input on <paramref name="view"/>, read through <paramref name="keys"/>, cutting and
    /// pasting through <paramref name="clipboard"/> and timed by <paramref name="milliseconds"/>.
    /// </summary>
    public WindowInput(ScreenView view, InputBindings keys, Clipboard clipboard, Func<long> milliseconds)
    {
        ArgumentNullException.ThrowIfNull(view);
        _view = view;
        _input = new ScreenInput(view.Tree, keys, clipboard, milliseconds);
    }

    /// <summary>
    /// Sets this as the host's one input step, so every frame's pointer and keys reach the screen before
    /// anything else sees them.
    /// </summary>
    /// <exception cref="ArgumentNullException"><paramref name="host"/> is null.</exception>
    public void TakeTheInputOf(GameHost host)
    {
        ArgumentNullException.ThrowIfNull(host);
        host.InputStep = this.WhatTheScreenTookOfTheWindowsInput;
    }

    /// <summary>
    /// Hands one frame's input to the screen and remembers what a press landed on, which is what a host asks
    /// its interface for after the pump and before it resolves its own bindings.
    /// </summary>
    /// <param name="input">The frame's input, as the window reported it.</param>
    public TakenInput WhatTheScreenTookOfTheWindowsInput(InputState input)
    {
        var taken = _input.WhatTheScreenTook(input);
        var pressed = _input.WidgetTheClickLandedOn != WidgetTree.NoWidget
            ? _input.WidgetTheClickLandedOn
            : _input.WidgetTheKeyboardPressed;
        if (pressed != WidgetTree.NoWidget)
        {
            _pressed = pressed;
        }

        return taken;
    }

    /// <summary>
    /// Runs what the last press asked the game for, between frames, and says whether there was one.
    /// </summary>
    public bool PressWhatWasClicked()
    {
        if (_pressed == WidgetTree.NoWidget)
        {
            return false;
        }

        // Taken before the press, because opening a screen builds the tree afresh and no widget of the new
        // screen stands under the number the old one did.
        var pressed = _pressed;
        _pressed = WidgetTree.NoWidget;
        _view.Press(pressed);
        return true;
    }
}
