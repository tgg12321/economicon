// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.UI;

// Driving a screen by widget ID, which is how an agent with no window works it. Every call here turns into
// the same report a real mouse or keyboard leaves, so hit testing, the focus a press takes and each kind's
// own answer all run: nothing calls a widget's handler behind the screen's back, and a widget a player could
// not reach is refused by name rather than driven anyway.
public sealed partial class WidgetTree
{
    /// <summary>
    /// Clicks the widget <paramref name="id"/> names: the pointer is put at the middle of what is visible of
    /// it and the button goes down and comes up inside one frame, which is one click and leaves the widget
    /// reading as pressed for the frame drawn next. <see cref="InputRefusal.None"/> means the click landed on
    /// that widget, so a host reads what a click on it gives from the widget itself.
    /// </summary>
    /// <param name="id">The widget to click, as <see cref="IdOf"/> writes it.</param>
    /// <param name="atMilliseconds">
    /// When this frame is, on the clock the screen's frames are timed by: a host passes its own frame clock
    /// so that an injected click does not leave the hover resting since a time no frame reported.
    /// </param>
    /// <exception cref="ArgumentNullException"><paramref name="id"/> is null.</exception>
    /// <exception cref="InvalidOperationException">This screen has not been laid out.</exception>
    public InputRefusal Click(string id, long atMilliseconds)
    {
        ArgumentNullException.ThrowIfNull(id);
        ThrowIfThereAreNoPixelsYet();

        var refusal = WhyThePointerCannotReach(WidgetOf(id), out var x, out var y);
        if (refusal != InputRefusal.None)
        {
            return refusal;
        }

        ReportPointer(
            new PointerFrame(x, y) { WentDown = true, WentUp = true, AtMilliseconds = atMilliseconds });
        return InputRefusal.None;
    }

    /// <summary>
    /// Rests the pointer on the widget <paramref name="id"/> names, with no button down and no wheel turned:
    /// the pointer is put where a click by ID would put it, so the widget's own answer to being pointed at -
    /// a chart filling its note with the reading under the pointer, a tooltip counting out its delay - is the
    /// answer a player's pointer gets, and it shows in the tree read next. Call it again at a later time to
    /// let the pointer rest: what a note's delay is measured against is the time between two frames of it
    /// (<see cref="MillisecondsHovered"/>).
    /// </summary>
    /// <param name="id">The widget to point at, as <see cref="IdOf"/> writes it.</param>
    /// <param name="atMilliseconds">When this frame is, on the clock the screen's frames are timed by.</param>
    /// <exception cref="ArgumentNullException"><paramref name="id"/> is null.</exception>
    /// <exception cref="InvalidOperationException">This screen has not been laid out.</exception>
    public InputRefusal PointAt(string id, long atMilliseconds)
    {
        ArgumentNullException.ThrowIfNull(id);
        ThrowIfThereAreNoPixelsYet();

        var refusal = WhyThePointerCannotReach(WidgetOf(id), out var x, out var y);
        if (refusal != InputRefusal.None)
        {
            return refusal;
        }

        ReportPointer(new PointerFrame(x, y) { AtMilliseconds = atMilliseconds });
        return InputRefusal.None;
    }

    /// <summary>
    /// Gives the keyboard to the widget <paramref name="id"/> names, as <see cref="Focus(int)"/> does, and
    /// refuses a widget the keyboard cannot reach rather than throwing: an agent driving a screen it cannot
    /// see is told which reason it was.
    /// </summary>
    /// <param name="id">The widget to focus, as <see cref="IdOf"/> writes it.</param>
    /// <exception cref="ArgumentNullException"><paramref name="id"/> is null.</exception>
    public InputRefusal Focus(string id)
    {
        ArgumentNullException.ThrowIfNull(id);

        var widget = WidgetOf(id);
        var refusal = WhyTheKeyboardCannotReach(widget);
        if (refusal == InputRefusal.None)
        {
            Focus(widget);
        }

        return refusal;
    }

    /// <summary>
    /// Types into the widget <paramref name="id"/> names: it is given the keyboard first, as a press on it
    /// would, and the text then reaches it along the path a typed key takes (<see cref="Type"/>), so the
    /// field's own answer to it - its caret, its selection, what it refuses - is the answer a player gets.
    /// The text shows in the tree read after this one.
    /// </summary>
    /// <param name="id">The widget to type into, as <see cref="IdOf"/> writes it.</param>
    /// <param name="text">What was typed: one character, or a whole input method's commit.</param>
    /// <exception cref="ArgumentNullException"><paramref name="id"/> is null.</exception>
    public InputRefusal TypeInto(string id, ReadOnlySpan<char> text)
    {
        ArgumentNullException.ThrowIfNull(id);

        var widget = WidgetOf(id);
        var refusal = WhyTheKeyboardCannotReach(widget);
        if (refusal != InputRefusal.None)
        {
            return refusal;
        }

        // Asked before the focus moves, so a widget that cannot be typed into does not take the keyboard
        // away from the one being typed in.
        if (!_types.TypeOf(_widgets[widget].Kind)!.TakesTheKeyboard(this, widget))
        {
            return InputRefusal.TakesNoKeyboard;
        }

        Focus(widget);
        Type(text);
        return InputRefusal.None;
    }

    /// <summary>
    /// Turns the wheel over the widget <paramref name="id"/> names, by <paramref name="notches"/> away from
    /// the player, which moves content back towards its top. The notches are reported as a real wheel's frame
    /// and walk up from whatever is under that point exactly as a player's wheel does, so the innermost thing
    /// that can still scroll takes them: a notch over a row inside a page scrolls that page, and one over a
    /// list already at its bottom scrolls the page around it. <see cref="InputRefusal.None"/> means the wheel
    /// reached the widget, whether or not anything had room left to move.
    /// </summary>
    /// <param name="id">The widget to turn the wheel over, as <see cref="IdOf"/> writes it.</param>
    /// <param name="notches">
    /// How far the wheel turned, in notches, each worth the wheel step of the style of the widget that
    /// scrolls. Above zero turns away from the player.
    /// </param>
    /// <param name="atMilliseconds">When this frame is, on the clock the screen's frames are timed by.</param>
    /// <exception cref="ArgumentNullException"><paramref name="id"/> is null.</exception>
    /// <exception cref="InvalidOperationException">This screen has not been laid out.</exception>
    public InputRefusal ScrollBy(string id, int notches, long atMilliseconds)
    {
        ArgumentNullException.ThrowIfNull(id);
        ThrowIfThereAreNoPixelsYet();

        var refusal = WhyTheWheelCannotReach(WidgetOf(id), out var x, out var y);
        if (refusal != InputRefusal.None)
        {
            return refusal;
        }

        ReportPointer(
            new PointerFrame(x, y) { WheelNotches = notches, AtMilliseconds = atMilliseconds });
        return InputRefusal.None;
    }

    /// <summary>
    /// Presses one of the headers the widget <paramref name="id"/> names shows along its top, by clicking the
    /// middle of that header: the press goes through the pointer, so the widget answers it exactly as it does
    /// under a player's click. What the press means is the widget's own - a table sorts by that column and a
    /// second call on the same one turns the order round, a tabs widget chooses that tab - and the answer is
    /// in the tree read after this one.
    /// </summary>
    /// <param name="id">The widget whose header to press, as <see cref="IdOf"/> writes it.</param>
    /// <param name="column">The header to press, below what the widget's kind says it shows.</param>
    /// <param name="atMilliseconds">When this frame is, on the clock the screen's frames are timed by.</param>
    /// <exception cref="ArgumentNullException"><paramref name="id"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">
    /// The widget shows no such header, which names the widget and how many it does show.
    /// </exception>
    /// <exception cref="InvalidOperationException">This screen has not been laid out.</exception>
    public InputRefusal SortBy(string id, int column, long atMilliseconds)
    {
        ArgumentNullException.ThrowIfNull(id);
        ThrowIfThereAreNoPixelsYet();

        var refusal = WhyTheHeaderCannotBePressed(WidgetOf(id), id, column, out var x, out var y);
        if (refusal != InputRefusal.None)
        {
            return refusal;
        }

        ReportPointer(
            new PointerFrame(x, y) { WentDown = true, WentUp = true, AtMilliseconds = atMilliseconds });
        return InputRefusal.None;
    }

    // Why a wheel turned over this widget would move nothing, and where the pointer goes when it would. The
    // pointer is put at the middle of what is visible of the widget, as a click by ID is, but the questions
    // are the wheel's own: a wheel reaches a label and a disabled button alike, and what it moves is whatever
    // scrolls at or above the point - so the only reasons it cannot reach are that nothing in that chain
    // scrolls at all, or that the point is over something outside the widget altogether.
    private InputRefusal WhyTheWheelCannotReach(int widget, out int x, out int y)
    {
        x = 0;
        y = 0;
        if (widget == NoWidget)
        {
            return InputRefusal.NoSuchWidget;
        }

        if (!IsShown(widget))
        {
            return InputRefusal.Hidden;
        }

        if (!AnythingFromHereUpScrolls(widget))
        {
            return InputRefusal.TakesNoWheel;
        }

        var visible = PixelRectangleOf(widget).IntersectedWith(_scale.PixelsOf(ClipOf(widget)));
        x = visible.X + (visible.Width / 2);
        y = visible.Y + (visible.Height / 2);

        // The notches go to the chain above whatever is drawn at the point, so they pass through this widget
        // exactly when the point is on it or on something inside it. A widget a scroll container has clipped
        // away holds no point at all, which lands here as well.
        for (var under = WidgetUnder(x, y); under != NoWidget; under = TheWidgetAbove(under))
        {
            if (under == widget)
            {
                return InputRefusal.None;
            }
        }

        return InputRefusal.Covered;
    }

    // Whether a wheel turned at this widget would find anything to scroll: the widget's own kind, or a scroll
    // container holding it. Asked of the kinds rather than of the wheel, because the wheel cannot be offered
    // the notches without turning them and answers the same false for a kind that does not scroll as for one
    // scrolled to its end.
    private bool AnythingFromHereUpScrolls(int widget)
    {
        for (var step = widget; step != NoWidget; step = TheWidgetAbove(step))
        {
            if (_widgets[step].Kind == ScrollKind
                || _types.TypeOf(_widgets[step].Kind)?.Scrolls(this, step) == true)
            {
                return true;
            }
        }

        return false;
    }

    // Why clicking a column's header would not sort this widget, and where that header's middle is when it
    // would. A header is part of the widget, so the widget's own reachability is asked first, as a click by
    // ID asks it; then the point is the middle of what is visible of the header itself, because the rows
    // under it are no part of the sort.
    private InputRefusal WhyTheHeaderCannotBePressed(
        int widget, string id, int column, out int x, out int y)
    {
        x = 0;
        y = 0;
        if (widget == NoWidget)
        {
            return InputRefusal.NoSuchWidget;
        }

        if (!IsShown(widget))
        {
            return InputRefusal.Hidden;
        }

        if (!IsEnabled(widget))
        {
            return InputRefusal.Disabled;
        }

        var type = _types.TypeOf(_widgets[widget].Kind);
        var columns = type?.SortableColumns(this, widget) ?? 0;
        if (columns == 0)
        {
            return InputRefusal.TakesNoSort;
        }

        ThrowIfThatIsNoSortableColumn(id, column, columns);
        var visible = _scale.PixelsOf(type!.HeaderOfColumn(this, widget, column))
            .IntersectedWith(_scale.PixelsOf(ClipOf(widget)));
        x = visible.X + (visible.Width / 2);
        y = visible.Y + (visible.Height / 2);
        return WidgetUnder(x, y) == widget ? InputRefusal.None : InputRefusal.Covered;
    }

    private static void ThrowIfThatIsNoSortableColumn(string id, int column, int columns)
    {
        if (column >= 0 && column < columns)
        {
            return;
        }

        throw new ArgumentOutOfRangeException(
            nameof(column),
            column,
            $"Widget '{id}' shows {columns} headers a press can reach, so its header {column} cannot be "
            + "pressed.");
    }

    // Why a pointer put on this widget would not be a click of its own, and where on it the pointer goes when
    // it would. Whether it is turned off comes from the widget's own state and not from what the pointer
    // hits: a disabled button takes no pointer, and answering only that would say nothing about why.
    //
    // The point is the middle of what is visible of the widget - its box cut down by the clip of every scroll
    // container above it - which is what WebDriver's in-view centre point and UI Automator's visible centre
    // both put a click at. Nothing is scrolled into view first: a scroll offset only moves content at the
    // next layout, so a widget clipped away is refused rather than driven at a point it is not at yet.
    private InputRefusal WhyThePointerCannotReach(int widget, out int x, out int y)
    {
        x = 0;
        y = 0;
        if (widget == NoWidget)
        {
            return InputRefusal.NoSuchWidget;
        }

        if (!IsShown(widget))
        {
            return InputRefusal.Hidden;
        }

        if (!IsEnabled(widget))
        {
            return InputRefusal.Disabled;
        }

        if (!TakesPointer(widget))
        {
            return InputRefusal.TakesNoPointer;
        }

        var visible = PixelRectangleOf(widget).IntersectedWith(_scale.PixelsOf(ClipOf(widget)));
        x = visible.X + (visible.Width / 2);
        y = visible.Y + (visible.Height / 2);

        // Hit testing is what decides whether the click lands, and it is also what answers a widget clipped
        // away to nothing: a widget drawn over this one at that point takes the press instead, and a widget
        // with nothing of it left in view holds no point at all, so neither is a click of this widget's.
        return WidgetUnder(x, y) == widget ? InputRefusal.None : InputRefusal.Covered;
    }

    // Why the keyboard cannot be given to this widget. Nothing is hit tested: the keyboard goes where the
    // focus goes, and a field under another widget is still typed into, which is what WebDriver and
    // Playwright both do - neither checks what covers an element before sending it keys.
    private InputRefusal WhyTheKeyboardCannotReach(int widget)
    {
        if (widget == NoWidget)
        {
            return InputRefusal.NoSuchWidget;
        }

        if (!IsShown(widget))
        {
            return InputRefusal.Hidden;
        }

        if (!IsEnabled(widget))
        {
            return InputRefusal.Disabled;
        }

        return TakesFocus(widget) ? InputRefusal.None : InputRefusal.TakesNoFocus;
    }
}
