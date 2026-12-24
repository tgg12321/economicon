// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.UI;

// What the keyboard does to a screen once a widget holds it: Tab moves between widgets, and every other
// navigation action is the focused widget's own, because a list of ten thousand rows is one stop of the
// order and the arrows inside it are the list's business. Nothing here is timed: a key held down arrives as
// the system's own repeats, one call each, so the interface keeps no timer that could drift from the
// player's keyboard.
public sealed partial class WidgetTree
{
    /// <summary>
    /// Tells this screen that a navigation action fired, and answers the widget that answered it, or
    /// <see cref="NoWidget"/> when none did: nothing holds the focus, no widget of the screen takes it, or
    /// the focused widget has nothing to do with that action. A host turns each of a frame's key events into
    /// one of these (<see cref="NavigationActions"/>) and calls this once per event, in the order they
    /// happened, so the system's own repeat of a held key moves a list on by one more row.
    /// </summary>
    public int Navigate(NavigationAction action) => action switch
    {
        NavigationAction.FocusTheNext => FocusTheNext() ? Focused : NoWidget,
        NavigationAction.FocusThePrevious => FocusThePrevious() ? Focused : NoWidget,
        _ => WhatTheFocusedWidgetMakesOf(action),
    };

    private int WhatTheFocusedWidgetMakesOf(NavigationAction action)
    {
        var focused = Focused;
        if (focused == NoWidget)
        {
            return NoWidget;
        }

        // Only a kind of its own answers that it takes the focus, so a focused widget has one: a container
        // never reaches here.
        return _types.TypeOf(_widgets[focused].Kind)!.Navigate(this, focused, action) ? focused : NoWidget;
    }
}
