# Questions for the owner

Nothing is parked: no task waits on an answer. Planning found no creative or guardrail choice, and goal.md
already names the recommendation for how the interface claims the pointer, so that is T3's to log rather than
to ask.

The choices goal.md leaves to agents (the widget-type interface, how state is stored, pointer capture rules,
which nested area takes the wheel, the tooltip's delay and placement, the first header click's direction,
whether a click on the selected row clears it, the engine type ids, the neutral default colours and sizes) are
recorded in progress.md by the task that makes each one.

Assumptions the owner can reverse are listed below as they are taken, each under an `A<n>` heading. T3's
claiming decision will be headed `Owner review:`, since it settles how clicks behave in every game built on
the engine.

## A1 (T1, 2026-12-22): Text too wide for its box takes more lines and is clipped, never shortened
**Question:** What does a text widget do with text wider than the box it is given?
**Options:** Wrap it at the box width with the character wrapping `TextLayout.Of` already does (what tables
use, no new code, long words break mid-word); shorten it with an ellipsis (needs a measuring pass per line and
a decision about where the ellipsis goes); let it overflow (the clip already cuts it, but the text reads as cut
off at a random character with nothing to say it continues).
**Chosen:** wrap at the content-box width through `TextLayout.Of`, and let the widget's clip cut whatever does
not fit the height. It is the one path tables already draw text through, so a text widget and a table cell wrap
the same way, and `TextWidgetTests` holds a line wider than its box to two lines.
**To change it later:** an ellipsis is a `TextType` change plus a look parameter for the character; nothing
outside `TextType` reads the laid-out glyphs, so no caller changes.

## A2 (T1, 2026-12-22): Colours, paddings and the tooltip delay all live in one looks value
**Question:** Where do a widget's colours and sizes come from, with no theme system in the engine yet?
**Options:** A `WidgetLooks` value passed into layout and draw (no state anywhere, a game or mod can pass its
own, nothing to register); static defaults on each kind (no parameter to thread, but a mod could not change
them and a presentation assembly must hold no static state); a theme registry (the shape a theme system would
want, but nothing in the goal needs one and it would be speculative).
**Chosen:** `WidgetLooks`, a readonly record struct with `WidgetLooks.Neutral` for its defaults, handed to
`WriteDrawList`. The tooltip delay (500 ms, the delay Windows itself uses) and the button padding sit in it
beside the colours, so every number a kind draws by comes from the caller rather than from the kind.
**To change it later:** a theme system would produce a `WidgetLooks` rather than replace it; the kinds read
their fields and would not change.

## A3 (T1, 2026-12-22): The test mod's own widget kind takes its highest value as a parameter
**Question:** Should the stand-in mod's warmth bar hold its full-scale value as a constant or take it in?
**Options:** A constructor parameter (the bar is content the mod configures, and the test can fill it at any
scale); a constant in the mod (one less parameter, but the number would be baked into code where a pack should
hold it).
**Chosen:** a constructor parameter, because the point of the stand-in mod is to show the path a real pack
takes, and a real pack's numbers come from data.
**To change it later:** one parameter on one test-mod type; nothing in the engine reads it.

## A4 (T2, 2026-12-22): Owner review: pointer state reaches the widgets as a value the interface owns
**Question:** What does a frame of pointer state look like to the widget tree, when `Economicon.UI` does not
reference `Economicon.Platform` and so cannot see `InputState`?
**Options:** Make `Economicon.UI` reference `Economicon.Platform` and take `InputState` directly (one type for
the whole input path, but the interface assembly would then depend on SDL's side of the engine, and a mod or a
test could not report a pointer without a platform); give the tree its own small value, `PointerFrame`, that the
host fills from `InputState` (one more public type, and the host has a line of translation to write in T3, but
the interface stays free of the platform and any caller can report a pointer with no window); pass the four
fields as parameters (no type at all, but five parameters on the call and nothing to extend when the second
button and the horizontal wheel arrive).
**Chosen:** `PointerFrame`, a readonly record struct of where the pointer is, whether the button went down,
came up or is held, and how many notches the wheel turned. `WidgetTree.ReportPointer` takes it and the looks,
and returns the widget that was clicked or `NoWidget`. `ReportThePointerLeft` covers both the pointer leaving
the window and the window losing focus, which have the same consequence. Every pointer test in the goal runs
with no host at all, which is what the acceptance criterion asks for.
**To change it later:** the host's translation in T3 is a handful of lines; dropping the type would mean a
reference from the interface assembly to the platform, which is the dependency this avoids.

## A5 (T2, 2026-12-22): The widget a press starts on keeps the pointer until the button comes up
**Question:** What are the capture rules while a button is held (goal.md, *Agents decide*)?
**Options:** Capture to the widget the press began on, the way every desktop toolkit does: while held, nothing
else hovers, the pressed look shows only while the pointer is back over that widget, and a release anywhere
else is no click (a drag off and back behaves as a user expects, and a press that began on nothing can never
click); no capture, each frame simply hovering and pressing whatever is under the pointer (less state, but a
press slid from one button to another would click the second one, and a drag off a button would leave it
pressed-looking under the finger of whatever is below).
**Chosen:** capture. A press and its release inside one frame still returns the click and leaves the pressed
look showing for the frame about to be drawn, because that frame is the only one that can show it; the next
report clears it. A widget removed while it holds the pointer drops it, because the handle's serial no longer
matches, so a later release over whatever took its index is not a click.
**To change it later:** one field on the tree and the two branches of `PressAndHover`; no caller sees it.

## A6 (T2, 2026-12-22): One wheel notch moves a scroll container 48 units
**Question:** How far should one notch of the wheel scroll, with no theme system and no setting for it?
**Options:** A fixed number in the looks value (the caller can change it, nothing to register); a multiple of
the container's height, as a page-ish scroll (feels right on any size, but a long list would fly); whatever the
operating system reports as its lines-per-notch (correct per machine, but it is per machine, so two players
would scroll different distances and the engine would need the platform to tell the interface).
**Chosen:** `WidgetLooks.WheelStep = 48`, three 16-unit lines, the step desktops have turned a notch into for
decades. It sits beside the other numbers a kind draws by (A2), so a game or a mod passes its own.
**To change it later:** one number in one looks value.
