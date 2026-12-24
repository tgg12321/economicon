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
    /// <param name="looks">The looks the frame is reported with, as a drawn frame would have.</param>
    /// <param name="atMilliseconds">
    /// When this frame is, on the clock the screen's frames are timed by: a host passes its own frame clock
    /// so that an injected click does not leave the hover resting since a time no frame reported.
    /// </param>
    /// <exception cref="ArgumentNullException"><paramref name="id"/> is null.</exception>
    /// <exception cref="InvalidOperationException">This screen has not been laid out.</exception>
    public InputRefusal Click(string id, WidgetLooks looks, long atMilliseconds)
    {
        ArgumentNullException.ThrowIfNull(id);
        ThrowIfThereAreNoPixelsYet();

        var refusal = WhyThePointerCannotReach(WidgetOf(id), out var x, out var y);
        if (refusal != InputRefusal.None)
        {
            return refusal;
        }

        ReportPointer(
            new PointerFrame(x, y) { WentDown = true, WentUp = true, AtMilliseconds = atMilliseconds },
            looks);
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

    // Why a pointer put on this widget would not be a click of its own, and where on it the pointer goes when
    // it would. Whether it is turned off comes from the widget's own state and not from what the pointer
    // hits: a disabled button takes no pointer, so hit testing would report it as covered by whatever is
    // drawn under it and say nothing about why.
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
