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
