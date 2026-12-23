// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Platform;

namespace Economicon.Host;

/// <summary>What the interface takes of a frame's input before the game reads any.</summary>
public sealed partial class GameHost
{
    // A press that began on the game stays with the game until the button comes up, however far over the
    // interface the pointer travels meanwhile (goal.md of work/m5-widgets, "Claiming input").
    private bool _pressedOnTheGame;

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

    // Which buttons a mouse has is the machine's and not content, so naming all of them is naming the set.
    private static bool AnyMouseButtonHeld(InputState input) =>
        input.IsMouseButtonHeld(MouseButton.Left)
        || input.IsMouseButtonHeld(MouseButton.Middle)
        || input.IsMouseButtonHeld(MouseButton.Right)
        || input.IsMouseButtonHeld(MouseButton.Extra1)
        || input.IsMouseButtonHeld(MouseButton.Extra2);
}
