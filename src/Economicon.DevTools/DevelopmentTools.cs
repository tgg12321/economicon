// SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics;
using Economicon.Core;
using Economicon.Host;
using Economicon.Platform;
using Economicon.UI;

namespace Economicon.DevTools;

/// <summary>
/// The tools on the key their pack binds them to: what a game's program hands its host as the interface step,
/// which opens the tools over whatever is being drawn on one press of that key and closes them again on the
/// next. While they are open the keyboard and the pointer are theirs: what is typed goes into their own
/// fields, their buttons answer the pointer, and no key or mouse button reaches an action the game bound.
/// Once they close, every key and the pointer reach the game as before.
/// </summary>
/// <remarks>
/// <para>
/// <b>What a development build is.</b> One whose program builds one of these. The engine ships nothing that
/// decides it: no assembly of the engine references this one and no pack of the engine binds
/// <see cref="OpenAction"/>, so a program that does not compose the tools neither loads this assembly nor
/// registers their key, and a program that does has them (work/m5-devtools-console/progress.md, T6, the
/// decision record).
/// </para>
/// <para>
/// <b>Whose frame step this is.</b> The tools' own: it lays their screen out over the window, works their
/// keyboard and their pointer, and leaves a game's own view nothing to do but write their draw list and draw
/// it. A frame of it allocates nothing: the action's ID is read once here, the keys taken go into one set
/// that is cleared and filled again, and laying a screen out that has not moved writes no object
/// (.claude/rules/performance.md).
/// </para>
/// </remarks>
public sealed class DevelopmentTools
{
    private readonly ToolsScreen _tools;
    private readonly GameHost _host;
    private readonly IFontFace _face;
    private readonly int _pixelSize;
    private readonly KeySet _keysTaken = new();

    // The tools' own clipboard. A developer cutting and pasting inside the console is cutting and pasting
    // inside the tools, and reaching the system's would make a game's program hand one in for a window the
    // tools may not even have.
    private readonly InMemoryClipboard _clipboard = new();

    // The clock the tools' pointer frames are timed by, which is what a hover and a double click are measured
    // against. Monotonic and the tools' own, so nothing of a game's or a world's time reaches a screen.
    private readonly Stopwatch _since = Stopwatch.StartNew();

    // Read once, because reading an ID from its text splits the text in two and a frame may allocate nothing.
    private readonly NamespacedId _openAction = OpenAction;

    /// <summary>
    /// The tools of <paramref name="tools"/> over <paramref name="host"/>, on whatever key its bindings bound
    /// <see cref="OpenAction"/> to, measured and drawn in <paramref name="face"/> at
    /// <paramref name="pixelSize"/> logical pixels. They are closed until that key is pressed.
    /// </summary>
    /// <param name="tools">The screen the key opens and closes.</param>
    /// <param name="host">The host the tools open over, whose bindings the tools' pack was loaded into.</param>
    /// <param name="face">The font the tools are measured and drawn in.</param>
    /// <param name="pixelSize">How large that font is, in logical pixels.</param>
    public DevelopmentTools(ToolsScreen tools, GameHost host, IFontFace face, int pixelSize)
    {
        ArgumentNullException.ThrowIfNull(tools);
        ArgumentNullException.ThrowIfNull(host);
        ArgumentNullException.ThrowIfNull(face);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(pixelSize);
        _tools = tools;
        _host = host;
        _face = face;
        _pixelSize = pixelSize;
    }

    /// <summary>
    /// The action the tools open and close on, which their pack binds to a key. A player's or a mod's pack
    /// rebinds them by patching that binding, so nothing here and nothing else in the engine names a key.
    /// </summary>
    public static NamespacedId OpenAction => new("economicon.devtools:open-the-tools");

    /// <summary>
    /// When the frame being drawn is, on the clock the tools' own frames are timed by, which is what a hover
    /// rests against. Whoever serves the tools to a client applies an injected click at this time, so an
    /// agent's click lands on the same clock as a press of the real pointer.
    /// </summary>
    public long AtMilliseconds => _since.ElapsedMilliseconds;

    /// <summary>
    /// What the tools take of one frame's input, which is what a host asks its interface for after the pump
    /// and before it resolves its bindings. A press of the open key is taken, so the game never acts on the
    /// press that opened or closed the tools, and while they are open every key and the pointer over one of
    /// their widgets are theirs.
    /// </summary>
    /// <param name="input">The frame's input, whose key events are read in the order they happened.</param>
    public TakenInput WhatTheToolsTook(InputState input)
    {
        ArgumentNullException.ThrowIfNull(input);
        _keysTaken.Clear();
        if (_tools.IsOpen)
        {
            LayOutOverTheWindow();
        }

        WhatTheKeyboardDid(input);
        if (!_tools.IsOpen)
        {
            return new TakenInput { KeysTaken = _keysTaken };
        }

        _keysTaken.AddEveryKey();
        _ = _tools.ReportPointerAndGiveWhatIsBound(WhatThePointerDid(input));
        return new TakenInput
        {
            KeysTaken = _keysTaken,
            PointerIsTaken = _tools.Tree.PointerIsTaken,
            TextIsBeingTyped = _tools.Tree.KeyboardIsTaken,
        };
    }

    /// <summary>
    /// Lays the tools out over the whole window, which is theirs to do and not a game's view's: the pointer
    /// is reported here, before the frame draws, so the boxes it is tested against have to be this frame's.
    /// A window the tools' panel does not fit in shows as much of them as there is room for.
    /// </summary>
    private void LayOutOverTheWindow()
    {
        var (width, height) = _host.Size;
        _tools.Tree.LayOut(width, height);
    }

    // The frame's keys, event by event in the order they happened, because an action's state over a whole
    // frame cannot tell a press from the repeat of a held key and a key pressed and let go inside one frame
    // still opened the tools. Which key does what stays the pack's business: the binding is asked what the
    // key means, with the modifiers the frame held, so Shift and a key is not the key on its own. The walk is
    // one pass, so a key that arrived before the press that opened the tools belongs to the game and a key
    // that arrived after it is theirs.
    private void WhatTheKeyboardDid(InputState input)
    {
        for (var at = 0; at < input.EventCount; at++)
        {
            var happened = input.EventAt(at);
            switch (happened.Kind)
            {
                case InputEventKind.KeyPress or InputEventKind.KeyRepeat:
                    WhatAKeyDid(input, happened);
                    break;
                case InputEventKind.TypedText when _tools.Tree.KeyboardIsTaken:
                    _ = _tools.Tree.Type(happened.Text);
                    break;
                case InputEventKind.Composition when _tools.Tree.KeyboardIsTaken:
                    _ = _tools.Tree.Compose(happened.Text, happened.CompositionCaret);
                    break;
                default:
                    break;
            }
        }
    }

    // One key of the frame: the press that opens or closes the tools, and, while they are open, the
    // navigation move or the edit the bindings say that key is. Nothing else: every other key is taken from
    // the game anyway (WhatTheToolsTook), because the tools hold fields a letter belongs to.
    private void WhatAKeyDid(InputState input, in InputEvent happened)
    {
        if (!_host.Bindings.TryAction(happened.Key, input, out var action))
        {
            return;
        }

        if (action == _openAction && happened.Kind == InputEventKind.KeyPress)
        {
            _keysTaken.Add(happened.Key);
            OpenOrClose();
            return;
        }

        if (!_tools.IsOpen)
        {
            return;
        }

        if (NavigationActions.TryOf(action, out var navigation))
        {
            _ = _tools.Tree.Navigate(navigation);
        }
        else if (EditActions.TryOf(action, out var edit))
        {
            _ = _tools.Tree.Edit(edit, _clipboard);
        }
    }

    private void OpenOrClose()
    {
        if (_tools.IsOpen)
        {
            _tools.Close();
            return;
        }

        _tools.Open(_face, _pixelSize);

        // Before anything is told the pointer or the keyboard: a screen that has not been laid out has no
        // boxes to hit test against and no room to scroll a focused widget into.
        LayOutOverTheWindow();
    }

    // What the pointer did over the frame, in the pixels the window reports it in. Which button this is, is
    // the engine's own: a screen answers the one the player points with, and a game's own bindings on it are
    // what the tools take while the pointer is over one of their widgets.
    private PointerFrame WhatThePointerDid(InputState input) =>
        new((int)input.MouseX, (int)input.MouseY)
        {
            WentDown = input.WasMouseButtonPressed(MouseButton.Left),
            WentUp = input.WasMouseButtonReleased(MouseButton.Left),
            IsDown = input.IsMouseButtonHeld(MouseButton.Left),
            WheelNotches = (int)input.WheelY,
            AtMilliseconds = _since.ElapsedMilliseconds,
        };
}
