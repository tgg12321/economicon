// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Platform;

namespace Economicon.Host;

/// <summary>What the interface takes of a frame's input before the game reads any.</summary>
public sealed partial class GameHost
{
    // A press that began on the game stays with the game until the button comes up, however far over the
    // interface the pointer travels meanwhile (goal.md of work/m5-widgets, "Claiming input").
    private bool _pressedOnTheGame;

    // Whether the window has been told that text is being typed, which is the telling that loads whatever
    // the system puts behind typing. Latched on the first telling, by the preparation or by the first frame
    // a field was typed in, and set for a host with no window too, so what the preparation has left to make
    // reads the same with a window and without one.
    private bool _theSystemWasToldTextIsBeingTyped;

    private TakenInput WhatTheInterfaceTook()
    {
        if (_inputStep is null)
        {
            return default;
        }

        var taken = _inputStep(_events.Input);
        if (_pressedOnTheGame)
        {
            // The frame the button comes up in is still the game's: it is the release of its own press.
            _pressedOnTheGame = AnyMouseButtonHeld(_events.Input);
            return taken with { PointerIsTaken = false };
        }

        if (!taken.PointerIsTaken && AnyMouseButtonHeld(_events.Input))
        {
            _pressedOnTheGame = true;
        }

        return taken;
    }

    // The system sends text only after text input is started for a window, and an input method opens its
    // composition window wherever it is on, which over a map is not where a player wants it (goal.md,
    // "Considered and not taken"). So the host asks for text exactly while a field is being typed in, and an
    // offscreen host, having no window, neither asks nor fails.
    private void AskTheSystemForText(bool beingTyped)
    {
        if (beingTyped)
        {
            _theSystemWasToldTextIsBeingTyped = true;
        }

        if (_window is null || _window.TextInputStarted == beingTyped)
        {
            return;
        }

        if (beingTyped)
        {
            _window.StartTextInput();
        }
        else
        {
            _window.StopTextInput();
        }
    }

    /// <summary>
    /// How many pieces of what typing needs have had to be made, which is the one telling that starts text
    /// input for the window. A frame that raises this did work that happens once a run - on Windows, the
    /// input method being loaded - so whoever must not pay for it in the frame a player opened a field in
    /// calls <see cref="PrepareTheSystemsTextInput"/> on a frame before that one and reads this to see that
    /// the frame made nothing (.claude/rules/performance.md, .claude/rules/visibility.md).
    /// </summary>
    public int PiecesOfTheSystemsTextInputMade => _theSystemWasToldTextIsBeingTyped ? 1 : 0;

    /// <summary>
    /// Makes that piece where it has not been made, answering whether it had to: the window is told that
    /// text is being typed and told again that it is not, so nothing is being typed in when this returns and
    /// the first field a player opens finds the telling already paid for. A host with no window tells
    /// nothing and still counts the piece.
    /// </summary>
    public bool PrepareTheSystemsTextInput()
    {
        RequireOwner();
        if (_theSystemWasToldTextIsBeingTyped)
        {
            return false;
        }

        AskTheSystemForText(beingTyped: true);
        AskTheSystemForText(beingTyped: false);
        return true;
    }

    // Which buttons a mouse has is the machine's and not content, so naming all of them is naming the set.
    private static bool AnyMouseButtonHeld(InputState input) =>
        input.IsMouseButtonHeld(MouseButton.Left)
        || input.IsMouseButtonHeld(MouseButton.Middle)
        || input.IsMouseButtonHeld(MouseButton.Right)
        || input.IsMouseButtonHeld(MouseButton.Extra1)
        || input.IsMouseButtonHeld(MouseButton.Extra2);
}
