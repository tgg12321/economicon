// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.UI;

// Which widget of a screen the keyboard belongs to, and the order Tab walks the screen in. The focus is held
// as a handle, like what the pointer hovers and presses, so a rebuild leaves it on nothing rather than on
// whichever widget took the index; and it is answered as nothing while the widget it names cannot be reached
// at all, so a widget disabled or chosen away under the player's hands does not keep the keyboard.
public sealed partial class WidgetTree
{
    /// <summary>
    /// The widget the keyboard belongs to, or <see cref="NoWidget"/> when none does: when nothing has been
    /// focused, when the widget that was is gone from a rebuild, when its kind no longer takes the focus
    /// because it was disabled, or when the screen stopped showing it because another tab was chosen.
    /// </summary>
    public int Focused
    {
        get
        {
            var widget = WidgetOf(_focused);
            return widget != NoWidget && TakesFocus(widget) && IsShown(widget) ? widget : NoWidget;
        }
    }

    /// <summary>
    /// Whether the interface is using the whole keyboard: the widget holding the focus is one that reads the
    /// keys itself, which is a field a player types into. A host tells its bindings so, and then no action a
    /// pack put on a key reaches the game while the player is typing.
    /// </summary>
    public bool KeyboardIsTaken
    {
        get
        {
            var focused = Focused;
            return focused != NoWidget
                && (_types.TypeOf(_widgets[focused].Kind)?.TakesTheKeyboard(this, focused) ?? false);
        }
    }

    /// <summary>Whether the keyboard belongs to this widget, as <see cref="Focused"/> answers it.</summary>
    public bool IsFocused(int widget)
    {
        ThrowIfNotAWidget(widget);
        return Focused == widget;
    }

    /// <summary>
    /// Whether the keyboard can reach a widget at all: its kind takes the focus and is not disabled. A
    /// container never does, nor does a label; a button does until it is disabled.
    /// </summary>
    public bool TakesFocus(int widget)
    {
        ThrowIfNotAWidget(widget);
        return _types.TypeOf(_widgets[widget].Kind)?.TakesFocus(this, widget) ?? false;
    }

    /// <summary>
    /// Gives the keyboard to a widget, and scrolls it back into view if a scroll container it sits in had
    /// taken it out of sight. This is what a click on a widget and a screen opening with a field ready to
    /// type in both do.
    /// </summary>
    /// <exception cref="ArgumentException">The widget's kind takes no focus, or it is disabled.</exception>
    public void Focus(int widget)
    {
        ThrowIfNotAWidget(widget);
        if (!TakesFocus(widget))
        {
            throw new ArgumentException(
                $"Widget {widget} is of kind {_types.IdOfKind(_widgets[widget].Kind)} and takes no focus, so "
                + "the keyboard cannot be given to it.",
                nameof(widget));
        }

        _focused = HandleOf(widget);
        ScrollTheFocusIntoView(widget);
    }

    /// <summary>
    /// Takes the keyboard away from whatever holds it, leaving the screen with nothing focused: this is what
    /// Escape in a field does, and what a screen does when it wants the game behind it to have the keys again.
    /// </summary>
    public void FocusNothing() => _focused = WidgetHandle.None;

    /// <summary>
    /// Moves the focus to the next widget that takes it, in tree order - a widget, then what it holds, which
    /// is the order the screen reads in - wrapping round to the first from the last. With nothing focused it
    /// takes the first. Answers whether a widget holds the focus afterwards, which is false only on a screen
    /// where nothing takes it at all; a screen with one such widget keeps it there.
    /// </summary>
    public bool FocusTheNext() => MoveTheFocus(forwards: true);

    /// <summary>
    /// Moves the focus the other way along the order <see cref="FocusTheNext"/> walks, wrapping round to the
    /// last from the first, and taking the last with nothing focused. This is Shift+Tab.
    /// </summary>
    public bool FocusThePrevious() => MoveTheFocus(forwards: false);

    private bool MoveTheFocus(bool forwards)
    {
        var from = Focused;
        var at = from == NoWidget ? Root : from;

        // A walk from any widget reaches every other one in fewer steps than the screen has widgets, so this
        // bound is what stops a screen whose widgets none of them take the focus rather than a guess.
        for (var steps = 0; steps < Count; steps++)
        {
            at = forwards ? TheWidgetAfter(at) : TheWidgetBefore(at);
            if (at == NoWidget)
            {
                at = forwards ? Root : TheLastShownUnder(Root);
            }

            if (at == from)
            {
                break;
            }

            if (TakesFocus(at))
            {
                Focus(at);
                return true;
            }
        }

        return Focused != NoWidget;
    }

    // The widget after this one in tree order: what it holds, else what follows it, else what follows the
    // nearest widget above it that something follows. Nothing follows the last widget of the screen, and the
    // walk carries no stack: every step is a read of a parent or a child.
    private int TheWidgetAfter(int widget)
    {
        var child = TheFirstShownChildOf(widget);
        if (child != NoWidget)
        {
            return child;
        }

        for (var at = widget; at != Root; at = _widgets[at].Parent)
        {
            var next = TheWidgetBeside(at, after: true);
            if (next != NoWidget)
            {
                return next;
            }
        }

        return NoWidget;
    }

    // The widget before this one in tree order: the last widget inside the one before it, else the one above
    // it. Nothing comes before the root.
    private int TheWidgetBefore(int widget)
    {
        if (widget == Root)
        {
            return NoWidget;
        }

        var before = TheWidgetBeside(widget, after: false);
        return before == NoWidget ? _widgets[widget].Parent : TheLastShownUnder(before);
    }

    // The deepest last widget the screen shows under this one, which is where a walk backwards enters a
    // container: the last of its children, and the last of that one's children, down to a widget holding none.
    private int TheLastShownUnder(int widget)
    {
        for (var child = TheLastShownChildOf(widget); child != NoWidget; child = TheLastShownChildOf(child))
        {
            widget = child;
        }

        return widget;
    }

    private int TheFirstShownChildOf(int widget)
    {
        var holder = _widgets[widget];
        if (holder.ChildCount == 0)
        {
            return NoWidget;
        }

        // A kind that shows one child at a time holds the others as widgets the screen does not show: they
        // are laid out, drawn and hit-tested as the tab they belong to is, which is not at all.
        if (holder.ShownChild != EveryChild)
        {
            var only = holder.FirstChild + holder.ShownChild;
            return _widgets[only].HiddenByItsReading ? NoWidget : only;
        }

        return TheNextShownChild(holder, holder.FirstChild, after: true);
    }

    private int TheLastShownChildOf(int widget)
    {
        var holder = _widgets[widget];
        if (holder.ChildCount == 0)
        {
            return NoWidget;
        }

        if (holder.ShownChild != EveryChild)
        {
            var only = holder.FirstChild + holder.ShownChild;
            return _widgets[only].HiddenByItsReading ? NoWidget : only;
        }

        return TheNextShownChild(holder, holder.FirstChild + holder.ChildCount - 1, after: false);
    }

    private int TheWidgetBeside(int widget, bool after)
    {
        var parent = _widgets[widget].Parent;
        if (parent == NoParent || _widgets[parent].ShownChild != EveryChild)
        {
            return NoWidget;
        }

        return TheNextShownChild(_widgets[parent], after ? widget + 1 : widget - 1, after);
    }

    // The first child of this container at or past <paramref name="from"/> whose own reading does not hide
    // it, walking the way <paramref name="after"/> says: a widget the screen does not show is in no tab
    // sequence, and neither is the one beyond the container's own children.
    private int TheNextShownChild(Widget holder, int from, bool after)
    {
        var step = after ? 1 : -1;
        for (var child = from;
            child >= holder.FirstChild && child < holder.FirstChild + holder.ChildCount;
            child += step)
        {
            if (!_widgets[child].HiddenByItsReading)
            {
                return child;
            }
        }

        return NoWidget;
    }

    /// <summary>
    /// Whether the screen shows a widget at all: a kind that shows one child at a time hides the rest, a
    /// widget inside one of those is as far out of reach as the tab it belongs to, a widget whose layout file
    /// put it on the screen only while a reading says so is hidden while that reading is false
    /// (<see cref="WidgetDef.ShownWhile"/>), and a kind that is on the screen only at times says so itself
    /// (<see cref="WidgetType.ShownNow"/>).
    /// </summary>
    public bool IsShown(int widget)
    {
        ThrowIfNotAWidget(widget);
        for (var at = widget; at != Root; at = _widgets[at].Parent)
        {
            if (_widgets[at].HiddenByItsReading)
            {
                return false;
            }

            // A container has no kind object of its own and is on the screen whenever its own holder shows it.
            if (_types.TypeOf(_widgets[at].Kind)?.ShownNow(this, at) == false)
            {
                return false;
            }

            var parent = _widgets[at].Parent;
            if (_widgets[parent].ShownChild != EveryChild
                && _widgets[parent].FirstChild + _widgets[parent].ShownChild != at)
            {
                return false;
            }
        }

        return true;
    }

    // Brings the focused widget inside the content of every scroll container it sits in, innermost first.
    // Moving the content of the inner one moves the widget inside the outer one too, so the box the next
    // container is measured against is carried down by however far the last one really moved: a container
    // already at an end moves less than it was asked to, and the one above it must see that.
    private void ScrollTheFocusIntoView(int widget)
    {
        var box = _widgets[widget].Rectangle;
        for (var above = _widgets[widget].Parent; above != NoParent; above = _widgets[above].Parent)
        {
            if (_widgets[above].Kind != ScrollKind)
            {
                continue;
            }

            var moved = HowFarToScrollToBringIntoView(box, ContentBoxOf(above), _widgets[above]);
            if (moved == 0)
            {
                continue;
            }

            _widgets[above].ScrollOffset += moved;
            ReportChanged(above);
            box = box with { Y = box.Y - moved };
        }
    }

    // How far a container has to scroll to show a box: up to bring its top down into view, down to bring its
    // bottom up, and never so far down that the top leaves. A box taller than the view therefore comes in at
    // its top. The range is what the last layout found the content could be scrolled over, which is the range
    // the next layout will clamp the offset to anyway.
    private static int HowFarToScrollToBringIntoView(LaidOutRect box, LaidOutRect content, Widget container)
    {
        var roomAbove = box.Y - content.Y;
        var hangingBelow = box.Y + box.Height - (content.Y + content.Height);
        var wanted = roomAbove < 0 ? roomAbove : Math.Min(Math.Max(hangingBelow, 0), roomAbove);
        return Math.Clamp(container.ScrollOffset + wanted, 0, container.ScrollLimit) - container.ScrollOffset;
    }
}
