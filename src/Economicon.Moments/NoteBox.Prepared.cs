// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.UI;

namespace Economicon.Moments;

/// <summary>
/// The box a press would otherwise build in the one frame it is read in, built over the frames before it
/// instead: its widgets made out of the pack's defs, bound to what they show, restyled in its theme, laid
/// out once, and its pointer and focus paths walked. A press then only puts what is already there on view
/// and gives the field the keyboard (work/moment-report-frame/goal.md, <c>Done when</c>).
/// </summary>
/// <remarks>
/// A piece a frame, and counted rather than timed: what a frame had to make reads the same on a quiet PC and
/// on one a game is running on (.claude/rules/performance.md). The box is prepared once a run. A press that
/// comes before the last piece builds its own, as a box that was never prepared does, and nothing is
/// prepared after it: what the first box of a run makes is made either way, and building a second for a press
/// that has already happened is work nobody asked for.
/// </remarks>
public sealed partial class NoteBox
{
    // Outside every window there is, so the pointer frame the preparation reports is over no widget: a
    // window's pixels start at zero and a pointer the system reports off the window reads negative.
    private const int NoPixelOfTheWindow = -1;

    // What one frame built and no frame has put on view yet, or null before the first piece and once the
    // bind has taken it (BuiltScreen.Bind).
    private BuiltScreen? _builtAhead;

    private int _piecesMade;

    // Latched once there is nothing left to prepare, whether because every piece is made or because a press
    // came first and built the box itself.
    private bool _nothingMoreToPrepare;

    // Whether the box built ahead is still standing unused, which is what the first press puts on view
    // instead of building one. Taken by that press, or by the first word the box has to say.
    private bool _theBoxBuiltAheadIsStillThere;

    /// <summary>
    /// How many pieces of the box have had to be made: it built, bound, restyled in its theme and laid out. A
    /// frame that raises this did work that happens once a run, and a press frame that raises it did that
    /// work where the player is watching, which is the hitch preparing the box removes
    /// (.claude/rules/performance.md, .claude/rules/visibility.md).
    /// </summary>
    internal int PiecesOfTheBoxMade => _piecesMade;

    /// <summary>
    /// Makes one of those pieces, for a window <paramref name="width"/> by <paramref name="height"/> pixels,
    /// and answers whether it made one. Nothing is put on view, so a caller calls it on the frames before a
    /// press - one a frame - until it answers false.
    /// </summary>
    internal bool PrepareOnePiece(int width, int height)
    {
        if (_nothingMoreToPrepare)
        {
            return false;
        }

        switch (_piecesMade)
        {
            case 0:
                BuildAhead();
                break;
            // The values each widget shows and then the look it shows them in, apart because either alone
            // costs a frame more than a frame may spend. A tree waiting to be bound refuses a layout, its
            // widgets holding nothing to lay out yet, so both come before the layout (WidgetTree.LayOut).
            case 1:
                _builtAhead!.Bind(Bindings());
                _builtAhead = null;
                break;
            case 2:
                Tree.Restyle(_themes.Resolve(Theme));
                break;
            case 3:
                LayItOutAhead(width, height);
                break;
            case 4:
                WalkThePointerPathAhead();
                break;
            default:
                GiveTheFieldTheKeyboardAhead();
                break;
        }

        _piecesMade++;
        return true;
    }

    // The box's widgets out of the pack's defs. It says what it asks for before the bind, because the bind
    // reads the view model as it stands and a press only puts on view what was bound (BuiltScreen.Bind).
    private void BuildAhead()
    {
        _view.Said = WhatItAsksFor;
        _bound = new BoundValues<NoteView>(_view);
        _builtAhead = _screens.Build(Tree, _screen, _face, _pixelSize);
    }

    // The last piece, after which the box is a box a press can show. The window may be another size by the
    // time of that press, which lays it out again; what cannot happen again is the first layout of a screen,
    // where every glyph of its text is measured for the first time (MomentReporting.LayOutTheBoxIfItIsUp).
    private void LayItOutAhead(int width, int height)
    {
        Tree.LayOut(width, height);
        _theBoxBuiltAheadIsStillThere = true;
    }

    // One pointer frame over the box that is not on view yet, which is the first walk of the
    // tree's own pointer path - the hit test over every widget laid out, and the hover each one is told
    // about. The first press used to walk it in its own frame, where the box it had just opened is reported
    // a pointer (MomentReporting.WhatTheReportTook).
    //
    // Reported where no widget is and with no button down, so the box is left as it was found: nothing
    // hovered, nothing held and the pointer still the game's.
    private void WalkThePointerPathAhead() =>
        _ = Tree.ReportPointer(new PointerFrame(NoPixelOfTheWindow, NoPixelOfTheWindow));

    // The last piece: the field given the keyboard and the keyboard taken off it again, which is the first
    // walk of the tree's own focus path. A press gives the field the keyboard as it puts the box on view
    // (AskForANote), and the first press of a run used to walk that path in its own frame.
    //
    // The keyboard is left on nothing, as it was found: a tree holding a focus while no box is over the game
    // would be a field the player cannot see waiting for his letters.
    private void GiveTheFieldTheKeyboardAhead()
    {
        _ = Tree.Focus(Field);
        Tree.FocusNothing();
        _nothingMoreToPrepare = true;
    }

    // The box put over the game: the one built before any press where that one is still standing unused, and
    // one built here otherwise. Building here is the end of the preparation either way.
    private void PutItOnView()
    {
        if (_theBoxBuiltAheadIsStillThere)
        {
            _theBoxBuiltAheadIsStillThere = false;
        }
        else
        {
            Build();
        }

        _itIsOverTheGame = true;
    }
}
