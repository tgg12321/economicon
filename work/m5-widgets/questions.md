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

## A7 (T3, 2026-12-22): Owner review: the interface gets one say over a frame's input, before the game reads any
**Question:** How does the interface stop a click it answered from also acting on the game behind it, in a
way the keyboard can later be claimed through unchanged?
**Options:** One optional step on the host, run after the pump, that answers what the interface took of the
frame, with the answer handed to `InputBindings.Resolve` so a claimed input reads as though nothing touched it
(one place to claim, and everything downstream - a bound action, a submitted order, the frame's JSON - agrees
by construction; the step must run before resolving, not after it as `plan.json` wrote); the same step, but the
answer handed to `ActionCommands.SubmitWhatWasPressed` instead, so only orders are held back (lets the step run
after resolving, but a game's own view would still read the click as pressed, and an action bound to both a key
and the mouse needs the resolve pass to remember which binding pressed it); let the interface call the host to
swallow events as it handles them (no new frame step, but the order of the frame then depends on where a game
happens to draw its screen, which is exactly what a lockstep host cannot have).
**Chosen:** the first. `GameHost.InputStep` is a `TakeInput` delegate answering a `TakenInput` value; the host
runs it after the pump and before `Bindings.Resolve`, and bindings on a mouse button or the wheel then read as
untouched while bindings on anything else are read as always, so an action on both a key and the mouse still
answers to its key. `TakenInput` carries one member, `PointerIsTaken`; `m5-keyboard-text-entry` adds a second
beside it and nothing that sets or reads one changes. With no step set the host does not call anything and
resolves exactly as before. A press that began on the game is latched in the host and keeps the pointer until
the button comes up, whatever the interface answers meanwhile; a press that began on a widget is the
interface's by the capture rule of A5.
**To change it later:** the claim is applied in one `foreach` in `Resolve` and one latch in the host. Moving it
to submission instead would leave every reader of a bound action to claim for itself.

## A8 (T3, 2026-12-22): Owner review: the wheel is bindable to an action, as a key or a button is
**Question:** The goal says a claimed pointer holds back "mapped actions bound to mouse buttons or the wheel",
but nothing could bind the wheel: a binding def named a key, a mouse button, a gamepad button or a stick.
**Options:** Add the wheel to the binding devices, so a def writes `device: mouse, input: WheelUp` and the
action is pressed in each frame the wheel turned that way, with how far it turned as the action's value (the
wheel reaches a game the one way every other input does, and the claim then needs no second mechanism; it is a
new name in pack data, so changing it later is a content break); leave the wheel unbindable and let a game read
`InputState.WheelY` in its view, with the host hiding the wheel from a claimed frame (nothing new in content,
but the wheel would be the one input a game cannot bind, a modder could not rebind it, and the engine would
carry two ways of reading input); bind the wheel as an axis (no new kind, but an axis is a position held and a
notch is an impulse, so a frame's turn would read as a stick pushed and left there).
**Chosen:** the first. `MouseWheel.WheelUp` and `MouseWheel.WheelDown` join the mouse's names, the wheel is a
binding kind of its own, and a wheel-bound action is pressed and never held. Without it the goal's own
acceptance - that the wheel over a widget gives no order and beside it does - cannot be proven by the orders
the simulation received.
**To change it later:** the names are in pack data, so a pack that bound the wheel would have to be rewritten;
the engine side is one name set, one binding kind and one branch of the read.
