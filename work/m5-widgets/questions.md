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

## A9 (T4, 2026-12-23): Owner review: a widget kind is told about a click and offered the wheel itself
**Question:** How does a click, and a wheel notch, reach the state of the widget kind it landed on, so that a
checkbox toggles, a list picks a row and a mod's own kind can do the same?
**Options:**
- A kind is told: `WidgetType` gains `Clicked(tree, widget, frame)` and `TakeTheWheel(tree, widget, notches,
  step)`, both called by `WidgetTree.ReportPointer`. A kind holds its own answer to the pointer beside its own
  measure and draw, which is what goal.md asks a mod's kind to have (*Done when* 6). Two more members on the
  public base class every kind derives from, and every kind pays a virtual call per click.
- The game is told: `ReportPointer` already answers which widget was clicked, so game code could read that and
  change the state itself. Nothing is added to `WidgetType`, but the game then has to know every kind it
  shows: a mod's kind could only answer a click through game code written for that kind, which is the thing
  goal.md says a mod must not need.
**Chosen:** the kind is told. The click and the wheel are part of a kind, the way its measure and its draw
are, and a mod's kind reaches both through the same public base class the engine's kinds use. A scroll
container is still the tree's own: it has no kind, so the two never both answer for one widget, and a kind
that cannot scroll any further the way the wheel turned answers false, which leaves the notches to the
container above it (the rule T2 already set for nested scroll areas).
**To change it later:** both members are virtual with a do-nothing default, so a kind that ignores them is
unaffected; taking them off the base class again would mean rewriting the list, the checkbox and every later
kind that answers the pointer (tabs, the tooltip and the table's own clicks), and the two lines in
`ReportPointer` that call them.

## A10 (T4, 2026-12-23): A list is one column of rows, built on the table that already shows only what fits
**Question:** How does a list lay out and draw only the rows its box reaches, and what does it show?
**Options:** goal.md's *Decisions already made* settles that the list uses the table's realization and change
counts rather than a copy, so the list holds a `TableWidget` of one column over the caller's row source. The
alternative, a realization of its own over `CellText`, is the copy that decision rules out.
**Chosen:** `ListWidget` holds a one-column `TableWidget` and refuses a source of any other column count,
naming how many columns it had. The list places its rows across its own box, so the table's one column carries
no width of its own, and nothing of the table leaks: the list answers with its own rows, their rectangles and
their glyphs. A list of several columns is a table, and which column of a wide source a list would show is a
choice about what is on screen that nothing in the engine can make.
**To change it later:** a list over one column of a wider source would need the table to take a column to show,
or the list to hold its own realization after all, and the refusal and its test would go.

## A11 (T5, 2026-12-23): Owner review: a kind can hold several children and show one of them, and can draw over the whole frame
**Question:** Tabs show the content of one tab at a time and a tooltip must be drawn over everything else in
the frame. How do both reach the tree, so that a mod's own kind can do either?
**Options:**
- Two members on the public base class every kind derives from: `WidgetType.ChildShown(tree, widget, out
  box)`, which a kind answers with the one child of its own the screen shows and the part of itself that
  child is laid out in, and `WidgetType.DrawnOverEverything`, which says a kind's widgets are written after
  every other widget and under the frame's own area rather than the clips of the containers above them. The
  tree stores the answer to the first on the widget during the layout, so the draw and a hit test read a
  number instead of asking again, and the walk that carries children skips the ones a kind does not show.
  Tabs and the tooltip are then ordinary kinds, and a mod's drop-down menu or its own tabs reach both.
- Tabs and the tooltip known to the tree by name: the tree would test for `engine:tabs` and `engine:tooltip`
  as it walks. No public API at all, and no mod could ever have a widget that holds alternatives or floats
  over the screen - the thing goal.md says a mod must not need game code for.
- The game builds only the chosen tab's widgets each frame and adds the tooltip last: no engine change, but
  the screen would have to be rebuilt whenever a tab is chosen, throwing away the layout cache the whole goal
  is built on, and "drawn over everything" would hold only while the game remembered to add it last.
**Chosen:** the two members. They are virtual with the old behaviour as their default, so every existing kind
is unaffected and no widget pays for them unless it holds children or floats. A widget whose kind is no
container and answers that it shows all of its children still fails the way it did before, naming the widget
and the kind.
**To change it later:** both are virtual defaults, so a kind that ignores them is unaffected; taking them off
would mean rewriting tabs, the tooltip, the one field on the widget record and the three walks that read it
(layout, draw, hit test).

## A12 (T5, 2026-12-23): A tooltip waits half a second, opens under what it belongs to and is pushed back inside the window
**Question:** How long does a tooltip wait before it opens, where does it go, and what keeps it inside the
window at a corner of the screen?
**Options:** 400, 500 or 1000 milliseconds; anchored to the pointer or to the widget it belongs to; cut off at
the window's edge, flipped to the other side, or pushed back inside it. Desktop toolkits settled on about half
a second (Windows' own default is 500 ms), and on a note under the thing it describes that is nudged back
inside the screen rather than hung over the edge.
**Chosen:** 500 milliseconds, the engine's neutral default and a look a theme replaces. The tooltip sits under
the widget it belongs to, lined up with that widget's left edge; where the window has no room below it goes
above that widget instead; and on both axes it is then pushed back inside the window, so a tooltip asked for
at any of the four corners is wholly inside it. Anchored to the widget and not to the pointer, so the box
moves only when the widget does and a frame in which the pointer alone moved lays out nothing.
**To change it later:** the delay is one number in the frame's looks, which a game or a theme already passes.
The placement is one method of the tooltip's own state with a test per corner; changing the rule means
rewriting those four expectations.

## A13 (T5, 2026-12-23): A frame of the pointer carries the time it happened at
**Question:** A tooltip opens on time and not on frames, so the screen needs a clock. Where does it come from?
**Options:**
- The pointer's own frame carries it: `PointerFrame.AtMilliseconds`, and the tree counts how long the pointer
  has rested on the widget it is over (`WidgetTree.MillisecondsHovered`). A host already times its frames, a
  test sets the clock by reporting a frame at a time, and the tree holds no clock of its own, so one process
  can show many screens and nothing in presentation reads a wall clock.
- A clock handed to the tree, as a function or an interface. One more thing every game must supply, and a
  seam with one consumer.
**Chosen:** the frame carries it. Only the distance between two frames is read, so the clock may start
wherever the host likes as long as it only goes forwards; a frame timed before the one before it counts as no
time at all rather than as a tooltip that opens the moment the clock steps back.
**To change it later:** one property on the pointer frame and one on the tree; the host passes a number it
already has.

## A14 (T6, 2026-12-23): Owner review: a table's column names are given when it is built, and the rows start under them
**Question:** A click on a header has to land on a header, so where do a table's headers come from, how high
is the strip, and what does a table without them do?
**Options:**
- The names come in as one string per column when the table is built, beside the column widths, and the strip
  is as high as a row. The same constructor without names builds a table with no strip at all, which is what a
  one-column list is. Tabs already take their header labels this way, so a caller meets one shape for both.
- A strip the caller lays out itself as its own widgets above the table. Every game would then have to keep
  the header boxes lined up with the columns by hand, and a click on one would reach the table only through
  game code - the thing a widget kind is for.
- The row source answers the names, beside the kind of each column. It would tie the names of the columns to
  the data behind them, so two tables over the same source could not name a column differently, and a source
  over live simulation data would carry display text.
- A separate height for the strip, as tabs take. One more number for every table that wants the plain thing,
  and a strip of another height is a look, which `m5-themes-text` replaces wholesale.
**Chosen:** names at construction, one per column or none at all (a count that is neither is refused naming
both counts), and the strip a row high at the top of the table's own box with the rows laid out under it. A
table no higher than its strip gives the strip what there is and lays out no row, as tabs do with their own.
The names are laid out as text that wraps inside its column and is clipped, which is what a cell's value does
(A1). The header of the sorted column is drawn in its own colour, so which column is sorted can be seen as
well as read.
**To change it later:** the constructor is public API, so another source for the names means a second
constructor and the existing one deprecated; the strip's height is one expression and the layout tests that
pin where the rows start.

## A15 (T6, 2026-12-23): A first click on a header sorts smallest first and a second click turns it round
**Question:** Which way does the first click on a column's header sort it, and what does the next click do?
**Options:** smallest first then biggest first, or the other way round. Desktop file managers, spreadsheets
and web tables settle on ascending for the first click on a fresh column, and on turning the same column round
on the next click; the table's own unsorted state already reads as ascending, so a first click that sorts
smallest first changes one thing (the column) rather than two.
**Chosen:** the first click on a column sorts it smallest first, a second click on the same column sorts it
biggest first, and a click on another column starts that column smallest first again whichever way the last
one was. Text sorts by its characters, so smallest first reads as A to Z.
**To change it later:** one expression in the table's header click, and the three header tests that name a
direction.

## A16 (T6, 2026-12-23): A click on the row already picked leaves it picked
**Question:** Does a second click on the row a table already has picked clear the pick, or leave it?
**Options:** leave it picked, or clear it. Clearing would mean a game that acts on the picked row sees it go
when the player clicks the row they are looking at, and the list built in T4 already leaves it; a player who
wants nothing picked clicks past the last row or the game clears it itself.
**Chosen:** a click on the picked row leaves it picked. A click under the last row of the table picks nothing,
and whoever holds the table can pick nothing at any time. The list and the table share one implementation of
what is picked, so both behave the same.
**To change it later:** one line in the table's row pick and the test that names it.

## A17 (T6, 2026-12-23): Owner review: what a table has picked is a row number, dropped when the source no longer reaches it
**Question:** The pick must survive sorting and scrolling and go when its row goes. What is a picked row,
exactly, and when does it go?
**Options:**
- The source's own row number. Sorting and scrolling move rows about the screen but not their numbers, so the
  pick follows the row with no work at all, and it is dropped by the next layout when the source has shrunk
  past it. A source that loses a row from the middle renumbers the rows after it, so the pick then rests on
  whatever row took that number.
- An identity the source hands out per row, which the table remembers. It would survive a row leaving the
  middle, but every game and mod would have to invent stable ids for rows the simulation already numbers, and
  the table would read an id per visible row per frame.
**Chosen:** the source's row number, dropped when it falls outside the source's rows and nothing picked in its
place. Nothing in the engine takes a row out of the middle of a source today, and the row sources this goal
reaches grow and shrink at their end.
**To change it later:** the pick is one field and one comparison in the table's layout; a source-given identity
would add a member to the public row source every game and mod derives from.

## A18 (T7, 2026-12-23): Owner review: a response the interface drew is reported even when no key or button was pressed

**Question:** The host reports the frame a view said it responded in. It recorded the frame a press arrived
in, which is nothing at all on a frame where the pointer merely moved, rested or turned the wheel. Three of
this goal's responses are exactly those. What frame should a response name?

**Options:**
- The frame the view was drawing, whatever carried it. A hover, a resting pointer and a wheel notch are then
  all reported, and on a frame with a press the number is the same one as before, because the frame a press
  is pumped in is the frame it is drawn in. The time from a press to its pixels is still measured on press
  frames alone, so nothing M4 measures changes.
- Leave it as the frame a press arrived in. A hover that visibly answered would then be reported as no
  response at all, and the goal's own *Done when* item could not be shown for three of its seven answers.
- Count a pointer move and a wheel notch as presses. That would change what every game's press count and
  response timing mean, to make one report read better.

**Chosen:** the frame the view was drawing. Every call the engine, the samples and the tests make is already
guarded by a press, so no existing report changes; what changes is that a response to the pointer alone is
now reported instead of being lost.

**To change it later:** one line in the view frame and the one test that names a response without a press.

## A19 (T7, 2026-12-23): A picked table row is drawn in its colour across its whole width

**Question:** A table draws a background quad per row and then a box quad per cell over it. The boxes tile
the background exactly, so the colour a picked row's background is drawn in never reaches a pixel: on screen
a picked row looked like every other row. How should a picked row read?

**Options:** draw the picked row's cell boxes in the picked colour too, so the whole row reads as picked;
or leave a gap between cells for the background to show through, which would change every table's spacing;
or draw no cell boxes over the picked row, which would make the quads a frame writes depend on what is
picked.

**Chosen:** the picked row's cell boxes take the picked colour. The row reads as picked wherever a pixel of
it is read, every table keeps its spacing, and a frame writes the same quads whatever is picked.

**To change it later:** one expression in the table's quad writing and the two tests that name the tints.

## A20 (T7, 2026-12-23): A click on the mod's own widget sets it from where the click landed

**Question:** The mod's widget kind had to answer a click so a test could see its pixels change. A bar that
shows a number has no obvious click behaviour of its own; what should a click do?

**Options:** set the bar to how far along it the click landed, which is what a bar a player can drag does and
needs nothing but the click's own position; or step it by one, which would show a change too but says less
about the kind; or leave the kind answering no click and prove the mod's pixels another way, which would
leave the registry's click path untested from a mod.

**Chosen:** a click sets the warmth to how far along the bar it landed. The test mod is the engine's proof
that a mod's kind reaches everything an engine kind does, and answering a click where it landed is the
smallest behaviour that proves it.

**To change it later:** one method on the bar and the kind's click, both in the test mod; no engine code
names them.

## A21 (T8, 2026-12-23): The widget load is a grid of panels, each one holding every kind at once

**Question:** goal.md names a load of 2,000 widgets of every kind but not how they are arranged. A load scene
has to pick a shape, and the shape decides what a frame really costs: how deep the tree is, how many boxes a
hit test walks, and how much text a frame draws.

**Options:** a grid of panels, each panel a column holding a label, a button, a checkbox, a list, tabs over a
table and a tooltip of its own (ten widgets), repeated until the count is reached, which puts every kind in
the load in the proportions a game screen has and nests the tree six deep; or one of each kind and the rest
made up of containers, which would reach the count with far less text and hit-test work and understate the
budget; or one widget of each kind at a time in a long flat row, which no real screen looks like and which
would leave the scroll container, the clip and the tooltip's placement barely exercised.

**Chosen:** the grid of panels. The full-size screen is 198 panels, ten grid rows and nine labels that make
the count exactly 2,000: 2,000 widgets, 396 tab headers, 1,185 rows laid out, 4,045 quads and 17,676 glyphs
in two interface draw calls. The labels are there because a whole panel is ten widgets and a grid row costs
one more, so no number of whole panels lands on 2,000 exactly; they go in the last panel.

**To change it later:** the panel's parts and the two numbers that count its quads and glyphs, all in the
scene's own files, and the three reduced-size tests that name the rows and the tabs.
