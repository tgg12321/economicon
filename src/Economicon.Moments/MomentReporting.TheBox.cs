// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Platform;
using Economicon.UI;

namespace Economicon.Moments;

/// <summary>
/// The note box over a running frame: where it is laid out, what of the frame's keyboard and pointer reaches
/// it, and what its two controls ask the report for. The box itself is <see cref="NoteBox"/>; this is only
/// the frame step's side of it.
/// </summary>
public sealed partial class MomentReporting
{
    // Lays the box out over the whole window, which is this surface's to do and not a game's view's: the
    // pointer is reported here, before the frame draws, so the boxes it is tested against have to be this
    // frame's, and a box opened part way through a frame has to be laid out before the keys after the press
    // that opened it reach it. Laying out a box that has not moved writes no object
    // (.claude/rules/performance.md). A window the box does not fit in shows as much of it as there is room
    // for.
    private void LayOutTheBoxIfItIsUp()
    {
        if (!_box.IsOpen)
        {
            return;
        }

        using var layout = OpenTheLayoutZone();
        var (width, height) = _host.Size;
        _box.LayOut(width, height);
    }

    // One key of the frame: the press the report is bound to, and, while a note is being typed, the
    // navigation move or the edit the bindings say that key is. Nothing else: every other key is taken from
    // the game anyway while the box is up, because the box holds a field a letter belongs to.
    private void WhatAKeyDid(InputState input, in InputEvent happened)
    {
        if (!_host.Bindings.TryAction(happened.Key, input, out var action))
        {
            return;
        }

        if (action == _reportAction && happened.Kind == InputEventKind.KeyPress)
        {
            // Taken whether or not a report is begun: the key belongs to the report either way, so a refused
            // press does not also act on the game.
            _keysTaken.Add(happened.Key);
            AskForAReport();
            return;
        }

        if (!_box.TheNoteIsBeingTyped)
        {
            return;
        }

        if (NavigationActions.TryOf(action, out var navigation))
        {
            _ = _box.NavigateAndGiveWhatIsBound(navigation);
            WhateverThePlayerAsked();
        }
        else if (EditActions.TryOf(action, out var edit))
        {
            _box.Edit(edit, _clipboard);
        }
    }

    // What a click or a press on one of the box's two controls asked for. Read where it is given, so the
    // frame of the click is the frame the report acts on.
    private void WhateverThePlayerAsked()
    {
        switch (_box.TakeWhatWasAsked())
        {
            case WhatThePlayerAsked.ToSubmit:
                // Read before the box is told to ask for no more, so what is submitted is what stood in the
                // field and never what a box being closed down left in it.
                var note = _box.TheNote();
                _box.Says(TheReportIsBeingWritten);
                this.Submit(note);
                break;
            case WhatThePlayerAsked.ToCancel:
                _box.Says(TheMomentIsBeingGivenUp);
                this.Cancel();
                break;
            default:
                break;
        }
    }

    // What the pointer did over the frame, in the pixels the window reports it in. Which button this is, is
    // the engine's own: a screen answers the one the player points with, and a game's own bindings on it are
    // what the report takes while the pointer is over the box.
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
