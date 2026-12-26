// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Platform;

namespace Economicon.UI;

// What a kind of widget does with the pointer, the keyboard and the wheel: which of them it answers at all,
// and the calls it is offered while it holds one of them. Apart from WidgetType.cs, which holds the laying
// out, the drawing and what a layout file may write, so neither file outgrows the length the guard scan
// allows.
public abstract partial class WidgetType
{
    /// <summary>
    /// Whether this widget answers the pointer at all: false means it is never hovered, pressed or clicked,
    /// which is what a label and a disabled button both answer. Whether the pointer then goes on to what is
    /// behind the widget is <see cref="BlocksPointer"/>'s to say.
    /// </summary>
    protected internal abstract bool TakesPointer(WidgetTree tree, int widget);

    /// <summary>
    /// Whether this widget keeps the pointer from whatever is behind it, a widget under it and the game
    /// alike. A widget that takes the pointer always should, and does unless its kind says otherwise; a kind
    /// that can be disabled answers true for a disabled widget too, so a click on a greyed-out button does
    /// nothing at all rather than landing in the game.
    /// </summary>
    protected internal virtual bool BlocksPointer(WidgetTree tree, int widget) => TakesPointer(tree, widget);

    /// <summary>
    /// Whether this widget can hold the keyboard: false leaves it out of the order Tab walks and out of
    /// reach of the navigation keys, which is what a label and a disabled button both answer. A kind that
    /// takes the focus is drawn with the focus mark around it while it holds it.
    /// </summary>
    protected internal virtual bool TakesFocus(WidgetTree tree, int widget) => false;

    /// <summary>
    /// Whether this kind reads the keyboard itself while it holds the focus, which is what a field a player
    /// types into answers: every key is then the interface's, so no action a pack bound to a key reaches the
    /// game behind the screen. A kind the keyboard only navigates - a button, a list, a table - answers
    /// false, and then only the keys navigation itself used are held back from the game.
    /// </summary>
    protected internal virtual bool TakesTheKeyboard(WidgetTree tree, int widget) => false;

    /// <summary>
    /// Offered one navigation action while this widget holds the focus: an arrow, Home, End, a page key,
    /// activating it or leaving it, whichever key the player's bindings put each on. A kind answers true when
    /// the action is its own, which keeps the key inside the widget, and false to leave it to the host. A
    /// kind with nothing to navigate - a label, a button that only activates - answers false to the rest.
    /// Called once per key event, the system's repeats of a held key among them, so a kind needs no timer.
    /// </summary>
    protected internal virtual bool Navigate(WidgetTree tree, int widget, NavigationAction action) => false;

    /// <summary>
    /// Offered the text the system made of the player's keys, while this widget holds the keyboard and reads
    /// it itself (<see cref="TakesTheKeyboard"/>). A kind answers true when it took the text. One call per
    /// text event of a frame, in the order they happened, so an input method committing a whole sentence and
    /// a single letter arrive the same way. A kind the keyboard only navigates never sees this.
    /// </summary>
    protected internal virtual bool Type(WidgetTree tree, int widget, ReadOnlySpan<char> text) => false;

    /// <summary>
    /// Offered what an input method has composed so far, which replaces whatever that method last composed in
    /// this widget; empty text ends the composition with none of it left behind. <paramref name="caret"/> is
    /// where in it new typing goes, in UTF-16 units, or -1 when the method said nothing. A kind that shows no
    /// composition leaves this alone, and then an input method's text reaches it only once it is committed.
    /// </summary>
    protected internal virtual bool Compose(
        WidgetTree tree, int widget, ReadOnlySpan<char> text, int caret) => false;

    /// <summary>
    /// Offered one editing action while this widget holds the keyboard: selecting with the arrows, a word
    /// step, deleting, or the clipboard, whichever key the player's bindings put each on. A kind answers true
    /// when the action is its own. Called once per key event, the system's repeats of a held key among them.
    /// </summary>
    protected internal virtual bool Edit(
        WidgetTree tree, int widget, EditAction action, Clipboard clipboard) => false;

    /// <summary>
    /// Told that a click landed on this widget: the pointer was pressed on it and released over it again,
    /// which is where a kind that answers clicks changes its own state. <paramref name="frame"/> is the frame
    /// the release arrived in, so a kind that cares where the click landed reads the pointer from it. A kind
    /// that answers no click leaves this alone.
    /// </summary>
    protected internal virtual void Clicked(WidgetTree tree, int widget, PointerFrame frame)
    {
    }

    /// <summary>
    /// Told that the pointer is over this widget, in every frame it is reported over it, with the frame it
    /// was reported in: this is where a kind that answers where the pointer is - a chart, which reads the
    /// point under it - works out what it shows. It is told before the frame is laid out, so what it works
    /// out here reaches the pixels of that same frame. A kind that cares only that it is hovered reads
    /// <see cref="WidgetTree.IsHovered"/> instead and leaves this alone.
    /// </summary>
    protected internal virtual void Hovered(WidgetTree tree, int widget, PointerFrame frame)
    {
    }

    /// <summary>
    /// Offered the pointer while this widget holds the press that began on it: the frame that press began
    /// in, every frame it is still down, and the frame it comes up in, which
    /// <paramref name="frame"/> is read for. This is how a kind that follows the pointer itself - a field
    /// dragging a selection out - sees the whole press; a kind that answers only a finished click leaves
    /// this alone and takes <see cref="Clicked"/> instead.
    /// </summary>
    protected internal virtual void TakeThePointer(WidgetTree tree, int widget, PointerFrame frame)
    {
    }

    /// <summary>
    /// Offered the notches a wheel turned over this widget, each worth
    /// <paramref name="stepInLogicalUnits"/>. A kind that scrolls takes them and answers true; one that
    /// cannot move any further the way the wheel turned answers false, which leaves the notches to whatever
    /// holds the widget, so a list scrolled to its bottom carries on scrolling the page it sits in.
    /// </summary>
    protected internal virtual bool TakeTheWheel(
        WidgetTree tree, int widget, int notches, int stepInLogicalUnits) => false;

    /// <summary>
    /// Whether this kind scrolls content of its own at all, however far it happens to be scrolled right now.
    /// A kind that overrides <see cref="TakeTheWheel"/> answers true here, because that call cannot be asked
    /// without turning the wheel and answers false both for a kind that does not scroll and for one that has
    /// run out of room. It is what tells an agent scrolling by widget ID that a widget takes no wheel at all.
    /// </summary>
    protected internal virtual bool Scrolls(WidgetTree tree, int widget) => false;
}
