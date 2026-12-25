// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.UI;

// Where the pointer goes on a screen: which widget it hovers, which one holds a press, which release is a
// click, and which scroll container a wheel notch turns. None of it lays anything out: what the pointer does
// changes only the colours a widget is drawn in, so a frame in which the pointer alone moved re-lays out
// nothing.
public sealed partial class WidgetTree
{
    /// <summary>
    /// Whether the pointer belongs to this screen as the last report left it: the frame reported was over a
    /// widget that blocks the pointer, a disabled button among them, or a press that began on such a widget
    /// is still held. A host asks this to tell the game behind the screen that the click and the wheel are
    /// the interface's and not its own.
    /// </summary>
    public bool PointerIsTaken { get; private set; }

    /// <summary>Whether the pointer is over this widget, as the last report of where it is left things.</summary>
    public bool IsHovered(int widget)
    {
        ThrowIfNotAWidget(widget);
        return WidgetOf(_hovered) == widget;
    }

    /// <summary>Whether this widget is being pressed, as the last report of the pointer's button left things.</summary>
    public bool IsPressed(int widget)
    {
        ThrowIfNotAWidget(widget);
        return WidgetOf(_pressed) == widget;
    }

    /// <summary>Whether a widget's kind answers the pointer at all. A container does not; a button does.</summary>
    public bool TakesPointer(int widget)
    {
        ThrowIfNotAWidget(widget);
        return _types.TypeOf(_widgets[widget].Kind)?.TakesPointer(this, widget) ?? false;
    }

    /// <summary>
    /// Whether a widget keeps the pointer from whatever is behind it. A widget that takes the pointer does,
    /// and so does a disabled button, which answers nothing itself; a container and a label do not.
    /// </summary>
    public bool BlocksPointer(int widget)
    {
        ThrowIfNotAWidget(widget);
        return _types.TypeOf(_widgets[widget].Kind)?.BlocksPointer(this, widget) ?? false;
    }

    /// <summary>
    /// How long the pointer has rested on the widget it is over, in milliseconds of the clock the frames
    /// reported here are timed by. The first frame a widget is hovered in answers zero, and so does a frame
    /// in which nothing is hovered. A kind that waits for the pointer to rest - a tooltip - reads this; how
    /// long it waits is a look and not the widget's own.
    /// </summary>
    public int MillisecondsHovered { get; private set; }

    /// <summary>
    /// Tells this screen what the pointer did over one frame and answers the widget a click landed on, or
    /// <see cref="NoWidget"/> when none did. A click is a release over the same widget the press began on;
    /// a press and its release inside one frame are one click too, and that widget still reads as pressed so
    /// the frame drawn next shows it. A frame whose button is still down when it ends leaves the widget under
    /// the pointer holding that press, however many times the button went down and came up inside the frame.
    /// While a press is held the widget it began on keeps the pointer: nothing else hovers, and a release
    /// anywhere else is no click. A press that began where this screen answers nothing belongs to whatever
    /// is behind it, and no release can turn it into a click here.
    /// </summary>
    public int ReportPointer(PointerFrame frame)
    {
        ThrowIfThereAreNoPixelsYet();
        StartCountingHitTests();
        var hoveredBefore = _hovered;
        _pressing = NoWidget;
        var clicked = PressAndHover(frame);
        TimeTheHover(hoveredBefore, frame.AtMilliseconds);

        // A hovered widget took the pointer, so it has a kind of its own: a container never hovers.
        var hovered = WidgetOf(_hovered);
        if (hovered != NoWidget)
        {
            _types.TypeOf(_widgets[hovered].Kind)!.Hovered(this, hovered, frame);
        }

        if (_pressing != NoWidget)
        {
            // A widget only takes a press when its kind said it answers the pointer, so it has a kind of its
            // own here too.
            _types.TypeOf(_widgets[_pressing].Kind)!.TakeThePointer(this, _pressing, frame);
        }

        if (clicked != NoWidget)
        {
            // A widget only takes a press when its kind said it answers the pointer, so a clicked widget has
            // a kind of its own: a container never reaches here.
            _types.TypeOf(_widgets[clicked].Kind)!.Clicked(this, clicked, frame);
        }

        TurnTheWheel(frame);
        return clicked;
    }

    /// <summary>
    /// Says the pointer is not over this screen at all, because it left the window or the window lost the
    /// focus. Any press ends where it is, without a click, and nothing is left hovered or pressed: a button
    /// the pointer was holding down must not still look held once the player is somewhere else.
    /// </summary>
    public void ReportThePointerLeft()
    {
        _hovered = WidgetHandle.None;
        _pressed = WidgetHandle.None;
        _holdingThePointer = WidgetHandle.None;
        _swallowingAPress = false;
        PointerIsTaken = false;
        MillisecondsHovered = 0;
    }

    // The clock is the frames' own, so a screen needs no clock of its own and a test sets the time by
    // reporting a frame at it. A frame timed before the one before it counts as no time at all rather than
    // as a tooltip that opens the moment the clock steps back.
    private void TimeTheHover(WidgetHandle hoveredBefore, long at)
    {
        if (_hovered == WidgetHandle.None)
        {
            _hoveredSince = at;
            MillisecondsHovered = 0;
            return;
        }

        if (_hovered != hoveredBefore)
        {
            _hoveredSince = at;
        }

        var rested = at - _hoveredSince;
        MillisecondsHovered = rested <= 0 ? 0 : (int)Math.Min(rested, int.MaxValue);
    }

    private int PressAndHover(PointerFrame frame)
    {
        // A widget removed since the press reads as gone here, so its press is dropped rather than handed to
        // whatever took its index.
        var holding = WidgetOf(_holdingThePointer);
        var blocking = WidgetBlockingThePointerUnder(frame.XInPixels, frame.YInPixels);
        var under = blocking != NoWidget && TakesPointer(blocking) ? blocking : NoWidget;

        // The press the screen is holding counts, including in the frame it is released in: the release
        // belongs to the widget the press began on, not to the game behind it.
        PointerIsTaken = holding != NoWidget || blocking != NoWidget || _swallowingAPress;
        if (holding != NoWidget)
        {
            _pressing = holding;
            return ReleaseOrDrag(frame, holding, under, blocking);
        }

        _holdingThePointer = WidgetHandle.None;
        _pressed = WidgetHandle.None;
        if (_swallowingAPress)
        {
            if (frame.IsDown && !frame.WentUp)
            {
                _hovered = WidgetHandle.None;
                return NoWidget;
            }

            // The release was the swallowed press's own. A button still down went down again after it, which
            // is a press beginning here and not a whole click.
            _swallowingAPress = false;
            frame = frame.IsDown ? frame with { WentUp = false } : frame;
        }

        _hovered = HandleOrNone(under);
        if (!frame.WentDown || under == NoWidget)
        {
            _swallowingAPress = IsAPressToSwallow(frame, under, blocking);
            return NoWidget;
        }

        return PressOn(under, frame);
    }

    private int PressOn(int under, PointerFrame frame)
    {
        _pressed = HandleOf(under);
        _pressing = under;
        TakeTheFocus(under);
        if (!frame.WentUp)
        {
            _holdingThePointer = HandleOf(under);
            return NoWidget;
        }

        // The whole click fell inside this frame. The press is left showing for the frame about to be drawn,
        // which is the only one that can show it, and the next report clears it. A button still down as such
        // a frame ends went down twice in it, and that second press began on this widget like the first: it
        // is the widget's to hold, or the frames after it would hand a press still being made to the game.
        if (frame.IsDown)
        {
            _holdingThePointer = HandleOf(under);
        }

        return under;
    }

    private int ReleaseOrDrag(PointerFrame frame, int holding, int under, int blocking)
    {
        // Dragged off the widget it began on, the press keeps its hold but shows nothing, and no other widget
        // hovers: the pointer is spoken for until the button comes up.
        var over = under == holding;
        _hovered = over ? HandleOf(holding) : WidgetHandle.None;
        _pressed = over ? HandleOf(holding) : WidgetHandle.None;
        if (frame.IsDown && !frame.WentUp)
        {
            return NoWidget;
        }

        // The button went down again inside the frame that released this press, so the pointer passes to a
        // press of its own rather than coming free: the widget under it holds that one, and the frames after
        // this one still answer to the screen instead of handing a press still being made to the game.
        _holdingThePointer = frame.WentDown && frame.IsDown ? HandleOrNone(under) : WidgetHandle.None;
        _pressed = _holdingThePointer;
        _swallowingAPress = IsAPressToSwallow(frame, under, blocking);
        if (frame.WentDown && frame.IsDown)
        {
            TakeTheFocus(under);
        }

        // A frame that reports the button no longer down without reporting it coming up ends the press, but
        // nothing says the release happened over this widget, so it is no click.
        return frame.WentUp && over ? holding : NoWidget;
    }

    // A press that began on a disabled widget is nobody's, and it stays the screen's until the button comes up:
    // dragged off the widget it must not turn into a press on the game, nor on another widget.
    private static bool IsAPressToSwallow(PointerFrame frame, int under, int blocking) =>
        frame.WentDown && frame.IsDown && under == NoWidget && blocking != NoWidget;

    // The innermost scroll container under the pointer that can still scroll the way the wheel turned takes
    // the notches; one already at that end passes them out to the next container above it, so a list scrolled
    // to its bottom carries on scrolling the page it sits in.
    private void TurnTheWheel(PointerFrame frame)
    {
        if (frame.WheelNotches == 0)
        {
            return;
        }

        for (var widget = WidgetUnder(frame.XInPixels, frame.YInPixels);
            widget != NoWidget;
            widget = TheWidgetAbove(widget))
        {
            // A kind that scrolls itself, such as a list, is offered the notches first; a scroll container
            // has no kind of its own, so the two never both answer for one widget.
            var step = StyleOf(widget).WheelStep ?? NeutralLook.WheelStep;
            var type = _types.TypeOf(_widgets[widget].Kind);
            if (type is not null && type.TakeTheWheel(this, widget, frame.WheelNotches, step))
            {
                return;
            }

            if (_widgets[widget].Kind == ScrollKind && CanScroll(widget, frame.WheelNotches))
            {
                ScrollByWheel(widget, frame.WheelNotches, step);
                return;
            }
        }
    }

    // How far the last layout found the content could be scrolled is the range the wheel moves inside: the
    // next layout clamps the offset to it anyway, so a notch past either end would do nothing but swallow
    // the wheel the container above it should have had.
    private bool CanScroll(int widget, int notches) =>
        notches > 0
            ? _widgets[widget].ScrollOffset > 0
            : _widgets[widget].ScrollOffset < _widgets[widget].ScrollLimit;

    // The root is held by nothing, and a walk up from any widget ends there.
    private int TheWidgetAbove(int widget) =>
        _widgets[widget].Parent == NoParent ? NoWidget : _widgets[widget].Parent;

    // A press gives the keyboard to the widget it begins on, as every desktop does. A press on a widget the
    // keyboard cannot be given to - a label, a disabled button, or the screen behind them - leaves the focus
    // where it was rather than taking it away: clicking a chart must not silence the field being typed in.
    private void TakeTheFocus(int widget)
    {
        if (widget != NoWidget && TakesFocus(widget))
        {
            Focus(widget);
        }
    }

    private WidgetHandle HandleOrNone(int widget) =>
        widget == NoWidget ? WidgetHandle.None : HandleOf(widget);
}
