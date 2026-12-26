// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.UI;

// Which screen the tree is showing, and emptying it: a screen a pack declared is opened and closed by its ID
// (ScreenLibrary.Open and ScreenLibrary.Close), and a tree built widget by widget in code shows none. Apart
// from WidgetTree.cs, which holds the tree itself, so neither file outgrows the length the guard scan allows.
public sealed partial class WidgetTree
{
    /// <summary>
    /// The <c>pack:name</c> of the screen this tree is showing, or null while it shows none: a screen a pack
    /// declared and <see cref="ScreenLibrary.Open"/> built here. Emptying the tree closes it.
    /// </summary>
    public NamespacedId? Screen { get; private set; }

    /// <summary>
    /// Empties the screen back to its root, so the next frame can build it again. The indexes are handed out
    /// again from the start; the numbers behind <see cref="WidgetHandle"/> are not, so what the pointer was
    /// over, what was pressed and what was selected before the rebuild hold nothing afterwards rather than
    /// holding whichever widget took the index.
    /// </summary>
    public void Clear()
    {
        Screen = null;
        _waitingToBeBound = null;
        Array.Clear(_states, 0, Count);
        Array.Clear(_ids, 0, Count);
        _named.Clear();
        _widgets[Root] = new Widget
        {
            Kind = ColumnKind,
            Parent = NoParent,
            Serial = _widgets[Root].Serial,
            Rectangle = _widgets[Root].Rectangle,
            ShownChild = EveryChild,
            Changed = true,
        };
        Count = 1;
        _drawnCount = 0;

        // The root is built afresh above, so its style and the layout its style fills in are resolved again:
        // a screen rebuilt under a theme is drawn in that theme, not in none.
        _widgets[Root].Style = StyleFor(ColumnKind, null);
        _widgets[Root].Layout = LaidOutUnderItsStyle(Root);
    }

    // Set by the library that built the screen's widgets into this tree: a tree emptied afterwards shows no
    // screen again (Clear).
    internal void NowShowing(NamespacedId screen)
    {
        _waitingToBeBound = null;
        Screen = screen;
    }

    // The screen whose widgets are in this tree and hold no values yet, or null: a frame drawing them would
    // show blanks, so it is refused until the screen is bound (BuiltScreen.Bind) or the tree is emptied.
    private BuiltScreen? _waitingToBeBound;

    internal void WaitToBeBound(BuiltScreen built) => _waitingToBeBound = built;

    internal void ThrowIfNotWaitingFor(BuiltScreen built)
    {
        if (!ReferenceEquals(_waitingToBeBound, built))
        {
            throw new InvalidOperationException(
                $"Screen '{built.Screen}' cannot be bound in this tree: it was bound already, or the tree was "
                + "emptied or built into again since. Build the screen again to show it again.");
        }
    }

    // The state of a widget added without one because its kind reads the view model to make it.
    internal void TakeTheState(int widget, object? state)
    {
        _states[widget] = state;
        TellTheKindItWasRestyled(widget);
    }

    private void ThrowIfWaitingToBeBound()
    {
        if (_waitingToBeBound is { } built)
        {
            throw new InvalidOperationException(
                $"Screen '{built.Screen}' is built in this tree and not bound yet, so its widgets hold no values "
                + $"to draw. Call {nameof(BuiltScreen)}.{nameof(BuiltScreen.Bind)} on the frame thread first.");
        }
    }
}
