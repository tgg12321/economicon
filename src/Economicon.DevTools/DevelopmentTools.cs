// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Platform;
using Economicon.UI;

namespace Economicon.DevTools;

/// <summary>
/// The tools on the key their pack binds them to: what a game's program hands its host as the interface step,
/// which opens the tools over whatever is being drawn on one press of that key and closes them again on the
/// next. While they are open they hold the keyboard, so no key reaches an action the game bound; once they
/// close, every key reaches the game as before.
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
/// A frame of this allocates nothing: the action's ID is read once here and the keys taken go into one set
/// that is cleared and filled again (.claude/rules/performance.md).
/// </para>
/// </remarks>
public sealed class DevelopmentTools
{
    private readonly ToolsScreen _tools;
    private readonly InputBindings _bindings;
    private readonly IFontFace _face;
    private readonly int _pixelSize;
    private readonly KeySet _keysTaken = new();

    // Read once, because reading an ID from its text splits the text in two and a frame may allocate nothing.
    private readonly NamespacedId _openAction = OpenAction;

    /// <summary>
    /// The tools of <paramref name="tools"/> on whatever key <paramref name="bindings"/> bound
    /// <see cref="OpenAction"/> to, measured and drawn in <paramref name="face"/> at
    /// <paramref name="pixelSize"/> logical pixels. They are closed until that key is pressed.
    /// </summary>
    /// <param name="tools">The screen the key opens and closes.</param>
    /// <param name="bindings">The host's own bindings, which the tools' pack was loaded into.</param>
    /// <param name="face">The font the tools are measured and drawn in.</param>
    /// <param name="pixelSize">How large that font is, in logical pixels.</param>
    public DevelopmentTools(ToolsScreen tools, InputBindings bindings, IFontFace face, int pixelSize)
    {
        ArgumentNullException.ThrowIfNull(tools);
        ArgumentNullException.ThrowIfNull(bindings);
        ArgumentNullException.ThrowIfNull(face);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(pixelSize);
        _tools = tools;
        _bindings = bindings;
        _face = face;
        _pixelSize = pixelSize;
    }

    /// <summary>
    /// The action the tools open and close on, which their pack binds to a key. A player's or a mod's pack
    /// rebinds them by patching that binding, so nothing here and nothing else in the engine names a key.
    /// </summary>
    public static NamespacedId OpenAction => new("economicon.devtools:open-the-tools");

    /// <summary>
    /// What the tools take of one frame's input, which is what a host asks its interface for after the pump
    /// and before it resolves its bindings. A press of the open key is taken, so the game never acts on the
    /// press that opened or closed the tools, and while they are open every key is theirs.
    /// </summary>
    /// <param name="input">The frame's input, whose key events are read in the order they happened.</param>
    public TakenInput WhatTheToolsTook(InputState input)
    {
        ArgumentNullException.ThrowIfNull(input);
        _keysTaken.Clear();
        OpenOrCloseOnTheKey(input);
        if (_tools.IsOpen)
        {
            _keysTaken.AddEveryKey();
        }

        return new TakenInput
        {
            KeysTaken = _keysTaken,
            TextIsBeingTyped = _tools.Tree.KeyboardIsTaken,
        };
    }

    // The frame's keys, event by event in the order they happened, because an action's state over a whole
    // frame cannot tell a press from the repeat of a held key and a key pressed and let go inside one frame
    // still opened the tools. Which key this is stays the pack's business: the binding is asked what the key
    // means, with the modifiers the frame held, so Shift and a key is not the key on its own.
    private void OpenOrCloseOnTheKey(InputState input)
    {
        for (var at = 0; at < input.EventCount; at++)
        {
            var happened = input.EventAt(at);
            if (happened.Kind != InputEventKind.KeyPress
                || !_bindings.TryAction(happened.Key, input, out var action)
                || action != _openAction)
            {
                continue;
            }

            _keysTaken.Add(happened.Key);
            if (_tools.IsOpen)
            {
                _tools.Close();
            }
            else
            {
                _tools.Open(_face, _pixelSize);
            }
        }
    }
}
