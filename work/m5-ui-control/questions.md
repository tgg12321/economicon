# Questions for the owner

Nothing is waiting on you. The entry below is a decision that was taken and carried on with, for you to
review at the end.

## A1 (planning, 2026-12-23): Owner review: a widget carries its own name, given when it is added

**Question:** Where does a widget's ID live, when screens are built in code today and will be built from pack
files once layout files land?

**Options:**
- In the tree itself, given when a widget is added, with an ID derived from the widget's place in the tree
  for a widget added without one. One field every screen fills the same way; layout files set it through the
  same call; a rebuilt screen keeps the ID a caller already knows. Costs a string per widget and a lookup
  table per screen.
- Outside the tree, in a table a screen keeps beside it. The tree stays as it is, but every reader needs the
  table too, the control API would have to be handed both, and a mod's widget is only named if the mod keeps
  a table of its own.
- No IDs: drive the screen by the index a widget has in the tree. Nothing to add, but an index changes
  whenever the screen is rebuilt, so an agent's script breaks on any change to the screen, and the design's
  "input by widget ID" (section 9) would not be met.

**Chosen:** in the tree, given when a widget is added. It is the only option that names a mod's widget by the
same path as the engine's, which the goal's *Moddability* row requires, and the only one the control API can
use without a second thing handed in beside the tree. `m5-layout-files` is not on `main` yet and owns "every
widget in a layout has an ID unique in its screen"; this goal defines the field it will set, so the two must
agree. The cost of being wrong is a public API change in `Economicon.UI` plus the screens that call it.

**To change it later:** `WidgetTree.Add` and its declared public API, every screen in the repo that names its
widgets (the interface bench scenes, the host's test screen, the mod's screens), and the tree's JSON writer.
T1 proves the shape before anything is built on it.

## A2 (T1, 2026-12-24): A widget with no name of its own is called by where it sits on the screen

**Question:** What is a widget called when the screen that built it gave it no name, and how is that kept
apart from a name a screen does give?

**Options:**
- The widget's place in the tree, written as which child it is of each widget down from the root after a
  leading `/`: the root is `/`, and the first child of the root's second child is `/1/0`. A name a screen
  gives may not start with `/`, so the two kinds can never collide and a lookup can tell them apart without
  a table. A place can be resolved by walking the tree, which costs nothing.
- The kind and how many of that kind came before it, such as `button[3]`. Easier to read, but it moves when
  a widget of the same kind is added above it, and resolving it means counting kinds on every lookup.
- No name at all: a widget with no name of its own cannot be reached. Rejected: an agent could then reach
  only what a screen remembered to name, and the goal asks for the whole tree.

**Chosen:** the place in the tree, with `/` reserved to it. Both kinds of ID answer the same lookup, so a
screen can name the widgets that matter and leave the rest, which is what every screen in the repo now does.

**To change it later:** the two methods that write and read a place in `src/Economicon.UI/WidgetTree.Ids.cs`,
the tree's JSON writer once T2 exists, and `m5-layout-files`, which must refuse a layout ID starting with `/`
for the same reason this task's `Add` does.

## A3 (T3, 2026-12-24): Each kind of part of a screen says for itself what to report about it
**Question:** How does a kind of screen part declare the state the screen's reading reports about it: a method
on the kind writing into the reading, an attribute on its members read by reflection, or one fixed set of
fields the engine defines for every kind?
**Options:** Flutter has each class fill a builder handed to it, with no reflection and one call a part.
Reflection is against this repo's own build-for-every-machine setting on every assembly, and the official
guidance says to avoid it where possible and calls a type loaded at runtime - which is what a mod is -
unanalysable. Android's tree reports one fixed set for every node and then needs an extras bag and typed
side-objects for whatever the set did not foresee.
**Chosen:** the method on the kind. It is the only one that costs nothing each time the screen is read, and
the only one a mod reaches by exactly the path the engine's own parts use; the stand-in mod's own part
reports two fields of its own through it. A kind may report at most sixteen fields, and one past that is
turned down by name, so a part cannot grow the reading without end.
**To change it later:** the call every kind answers, the three readers around it, each kind's own answer, the
state block of the screen's reading and the two frozen-shape files.

## A4 (T4, 2026-12-24): A click by name goes to the middle of the part that can be seen
**Question:** Where in a part of a screen does a click by name land, how is a part something else is drawn
over told apart from one that can be reached, and does typing by name check what covers the part?
**Options:** The three tools that drive an interface by name all click the middle of what can be seen of a
part and all decide "covered" by asking what the pointer would really hit there; none of them checks what
covers a part before typing into it, because a keyboard does not care what the mouse is over. Clicking some
point of the part without that check would be one step cheaper but could never tell a covered part from a
reachable one, which this goal promises. Scrolling a part into view before clicking it, which two of the
three do, does not work here: moving the content takes until the next time the screen is arranged, so the
click would press where the part is not yet.
**Chosen:** the middle of what can be seen, with the pointer's real answer deciding whether the click lands,
and no such check for typing. A part scrolled out of sight is turned down with that reason, and the next step
of this goal gives an agent scrolling by name so it can bring the part into view and click again. Whether a
part is turned off is read from the part itself before anything else, so a part that is off says so instead
of reading as covered.
**To change it later:** the one place that works out the point and the reason, two of the reasons an input
can be turned down, and the tests that pin the point for an engine part and for the stand-in mod's part.

## A5 (T5, 2026-12-24): A part that cannot scroll or be sorted is turned down, not refused outright
**Question:** When an agent asks to scroll something that does not scroll, or to sort a part with no column
headings to press, should the engine turn the request down the way it turns down a click on a part nobody
can reach, or should it fail outright the way a wrong number does?
**Options:** The list of reasons an input can be turned down already holds three that are about what a part
is rather than what state it is in ("takes no pointer", "takes no focus", "takes no keyboard"), so two more
of the same shape fit the agent's view of the screen: it asked by name, and it is told what that name cannot
do. Failing outright would carry a longer message naming the part and its kind, but it would mean one call
answers an agent two different ways, and the agent would have to handle both.
**Chosen:** turned down, with two reasons added for it. A column number the part does not have is a
different thing - the agent chose that number itself - and still fails outright with a message naming the
part and how many columns it does show.
**To change it later:** the two new reasons, the two places that answer them, and their tests.

## A6 (T5, 2026-12-24): A table scrolls under the wheel, as a list already did
**Question:** A table kept where its rows were scrolled to but never answered the wheel, so only a list did.
Should scrolling a table by name move the page around it, or should a table take the wheel itself?
**Options:** A table on screen with more rows than fit and a wheel that does nothing to it is a gap a player
would notice, and the list already answers the wheel through the very same rows underneath. Leaving it would
have meant an agent told that a table "takes no wheel" while the table plainly holds a scroll position.
**Chosen:** a table takes the wheel, the same way a list does; the list now asks the table rather than
keeping a second copy of how far the rows can go.
**To change it later:** the table's own wheel answer and the two lines that offer it the wheel.

## A7 (T6, 2026-12-24): An agent's input is handed to the frame as a call, not as a kind of input
**Question:** How does a thread that is not the frame's tell the frame which input to apply - a click, a focus
move, typed text, a scroll, a sort - when every one of them is already a call on the screen by widget ID?
**Options:** One method per kind on the mechanism (five of them, each repeating T4's and T5's parameters, and
a sixth whenever a kind of input is added), or one method taking the call itself as a delegate the frame
thread runs at its point. The first spells every input out in the mechanism's own API, at the cost of
duplicating five signatures and growing with every input the screen learns; the second keeps the mechanism
ignorant of what an input is, so a mod's own kind of driving goes through the same path with nothing added.
**Chosen:** the delegate (`DrivenInput`), because the mechanism's job is *when* an input runs, not *what* it
is: the screen already answers every input by ID, and the frame point is the only thing the mechanism adds.
The screen is handed to the call rather than captured by it, so the screen an input runs against is the
frame's and never one the agent kept.
**To change it later:** `DrivenInput`, `ScreenReads.Drive`, and the one field the frame thread reads it from.
Callers would each gain a named method; nothing about the frame point or the answer would move.

## A8 (T6, 2026-12-24): A read gives up after thirty seconds rather than waiting for a frame for ever
**Question:** What should a read do when the frame loop has stopped calling the frame point - wait, or give
up?
**Options:** Wait for ever is the smallest code and never wrong while a host runs, but a host that has stopped
its loop leaves an agent's thread stuck with nothing to read, which in `econ serve` is a request that never
answers. A deadline turns that into a failure that says what happened. `Economicon.Testing.Rendezvous` already
takes the second line for the same reason, with the same thirty seconds.
**Chosen:** give up after thirty seconds with a `TimeoutException` naming how many frames were served, which
is far longer than a frame loop takes to reach its next point on the busiest machine and only ever reached by
a loop that has stopped.
**To change it later:** one constant and the one wait it guards; a caller that wants its own deadline would
need it as a parameter.

## A9 (T7, 2026-12-24): A control request draws the run's own frames while its answer is written
**Question:** A control request runs on the thread that draws, and the screen is copied at a point of a later
frame. How is a read answered without the two waiting on each other?
**Options:** Copy the screen where the request runs, which is between frames and so would read a screen the
frame has not laid out this frame and put the whole serialization on the frame thread; or have the request
draw the run's own frames while the answer is written on a thread of its own, which is what a screenshot
already does (`DrivenTicks.WaitForTheFile`).
**Chosen:** the second. The request hands the read to a thread of its own and draws frames until it is
answered, so the frame point still takes the copy, the JSON is still written off the frame thread, and
nothing waits on anything it is itself holding. Answering on the frame thread instead was tried and deadlocks
until the read's own thirty-second deadline, which is the test that holds it
(`Tree_IsWrittenOffTheThreadThatDrawsAndTheRunKeepsDrawingWhileItIs`).
**To change it later:** one wait in the screen's control wiring, and the frame-drawing callback each host
hands it. Nothing about the frame point, the answer or the method names would move.

## A10 (T7, 2026-12-24): A click through the control API goes through the host's own click step
**Question:** Clicking is the one input a game does something more with - the widget the click landed on gives
whatever command it was bound to. Should the control wiring click the screen itself, or ask the host to?
**Options:** Click the screen directly, which is one line and the same for every host, but then a button
bound to a command gives nothing: the screen answers a refusal and not the widget the click reached, and
binding is the game's own step with that widget. Or have the host hand in how it clicks, which is the step its
own frame already takes with what reporting the pointer answered.
**Chosen:** the host hands it in (`DrivenClick`). The other four inputs are the screen's answer and nothing
else, so the wiring makes those itself; a click is the one that reaches the game. Nothing calls a widget's
handler behind the screen's back either way - the click still goes through the pointer and hit testing.
**To change it later:** one delegate and the one argument each host passes. The alternative is for the screen
itself to answer which widget a click by ID landed on, which would be a change to the engine's own API.

## A11 (T7, 2026-12-24): Owner review: the check's own screen is read and driven but not drawn
**Question:** Should the engine's host check draw the screen it serves, or only lay it out and serve it?
**Options:** Lay it out and serve it, which is what every acceptance item of this task is about and costs the
check nothing; or draw it too, which needs a face that rasterizes glyphs and so a font pack beside the
program - the check loads no packs at all, and the face it measures with
(`src/DrivenHost/FixedAdvanceFace.cs`) draws nothing by design. Drawing would add the glyph supply, atlas,
text drawer and UI drawer a screen needs, which is the composition `m5-sample-screen` exists to write once,
in a game, where it belongs.
**Chosen:** lay out and serve only. `src/Economicon.RenderSmoke/CheckScreen.cs` lays the screen out every
frame and serves it at the frame point; the window still shows the run's clear colour. This is worth the
owner's eye because his own check reads "click a button by its ID and see it change on screen": he will see
every click in the tree that comes back, and in a window only once the sample screen is built.
**To change it later:** a font pack beside the check program and a view that draws the screen's draw list.
Nothing about the methods, the frame point or the answers would move.
