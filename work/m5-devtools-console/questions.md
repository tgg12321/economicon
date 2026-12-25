# Questions for the owner

Nothing is waiting on you. The entries below are decisions that were taken and carried on with, for you to
review at the end.

## A1 (planning, 2026-12-24): Owner review: the tools are an assembly of their own that the game's program adds

**Question:** Where do the in-game developer tools live, and who reaches whom - given that the game host must
never depend on them and a release build must not load them at all?

**Options:**
- A new `Economicon.DevTools` that references the UI, the renderer, the platform and the game host, with the
  host referencing nothing of it; the game's own program adds the tools to the host it already built. This is
  the epic's section 3 proposal. A release program leaves the line out and the assembly is never loaded, which
  is what the goal's first *Done when* item asks for. Costs the game's program three or four lines, and every
  seam the tools need has to be public API on the host.
- The tools inside `Economicon.UI`. Nothing new to compose, but `Economicon.UI` is referenced by every
  presentation assembly and by the sample's release build, so a release build would load the tools' code and
  the *Done when* item could not be met.
- The host owns the tools and switches them on itself. The game's program needs no line at all, but then
  `Economicon.Host` references `Economicon.DevTools`, every game that uses the host carries the tools into its
  release build, and the dependency runs the wrong way for the epic's layering.

**Chosen:** the separate `Economicon.DevTools` the epic proposed, added by the game's program. It is the only
option under which a release build loads neither the assembly nor the key, and it keeps the one-way layering
the epic's section 3 sets out.

**To change it later:** the project's own references, the two or three lines each composing program uses to
add the tools, the architecture test that pins the direction of those references, and the public API the host
declares for the seams the tools use. T2 sets the project up and the architecture test with it, so the shape
is proved before any tool is built on it.

## A2 (planning, 2026-12-24): Owner review: the registry is built headless, with the control API moved onto it

**Question:** The console and the control API must run the same entries. Does the registry live on the
headless side, with the control API's methods moved onto it, or does it live with the tools and reach the
control API's table from there?

**Options:**
- Headless, beside the control API's own method type, with the control API's table built out of the registry.
  One list for both front ends, and the registry, a module's console commands and every test over them need no
  graphics at all, so most of this goal can be built and proved before the screens exist. The risk the goal
  names is here: moving the control API onto the registry must not change any existing method's name or
  answer.
- With the tools, in `Economicon.DevTools`, reading the control API's table as it stands. Nothing existing
  moves, so the risk disappears, but the registry then needs the UI assembly to exist before a module's
  console command can be tested at all, and the control API would not run a module's command, which the goal's
  second *Done when* item requires.

**Chosen:** headless, with the control API's methods moved onto it. The goal's *Approach* names this order
("registry first, headless, with the control API moved onto it"), and it is the only option under which the
control API runs a module's console command.

**To change it later:** the registry's own place and the control API's table, plus whatever composes them in
`econ serve` and in a windowed host. The existing methods' tests stay exactly as they are and are the guard
on the move, so a mistake shows as a red test rather than as a changed answer.

## A3 (T2, 2026-12-24): The console is typed as a game console is: a name, then its values in order

**Question:** What does a typed line look like, how many lines does a session keep, and what does a
half-typed name complete to?

**Options:**
- A line is the entry's name followed by its values in the order it declares them, a value with spaces in
  quotes; a session keeps its last 64 lines of at most 256 characters each; a half-typed name completes to
  every entry whose name starts with it. This is the shape the Quake-family consoles set and most developer
  consoles still follow, and 256 is exactly what the engine's own text field holds, so nothing that can be
  typed is refused for its length.
- Values named as the command-line client spells them (`--lane 0`). The same spelling in two places and a
  middle argument can be skipped, but twice the typing for the common case.
- Completion by substring rather than by prefix. It would find a name without its pack, but it cannot be
  answered as one range of the one list, and a pack's entries no longer complete together.

**Chosen:** positional values with quotes, 64 lines of 256 characters, prefix completion over the whole name.
The full record, with the sources and the allocation measurement, is in progress.md under T2.

**To change it later:** one method reads the values and one reads a value; the two numbers are constants of
the console; completion is one method on the registry. A screen built on them would not change.

## A4 (T2, 2026-12-24): Owner review: a mod writes a console command the way the engine writes one

**Question:** A console command a module registers now carries the code that runs it. Is that code written the
way the engine's own control API methods are, or does a module get a kind of its own?

**Options:**
- The same kind: a module hands in a method that reads what it was given and writes one answer, exactly as
  every engine method does. The console and a control client then run the very same code, which is why their
  answers are the same text and not merely the same number. It cost moving three files (the request, the
  delegate and the argument reader) down into the engine's foundation, because the module API may not name
  anything above it. A mod's command writes its answer as JSON.
- A kind of its own for modules, wrapped where the two lists meet. Nothing moves, but there are then two ways
  to write one thing and two readers of the same arguments, and a mod's command stops being the same kind of
  code as the engine's.
- No code at all: a module's console command only submits the module's own order. Faithful to replays by
  construction, but such a command cannot answer a question, and the goal asks for commands that answer.

**Chosen:** the same kind for both, with the three files moved. It is the one option under which a console
and a control client cannot drift, which is what this goal is for; their names did not change, so no existing
call moved and every existing method's test passed unchanged.

**To change it later:** the three moved files, the one registration parameter, and every module that
registers a console command, which today is the stand-in mod and the test modules.

## A5 (T5, 2026-12-24): The three tools are one screen, with one layout file each under it

**Question:** Are the console, the tunables panel and the time controls one screen of the tools' pack or
three, given that a widget tree holds one screen at a time?

**Options:**
- *One screen, its widgets split across three layout files.* A widget is a def that names its screen
  (`ScreenDef.cs`), so three files fill one screen and a mod patches one tool's widgets without reading the
  others. The tools then open and close as one view, which is what the goal asks for, and one widget tree and
  one view model serve all three.
- *Three screens, one a tool.* `ScreenLibrary.Open` empties the tree it opens into
  (`src/Economicon.UI/ScreenLibrary.cs:84`), so three screens would need three trees, three layouts and three
  draw-list writes a frame, and the tools would open and close three times over. Nothing in the engine nests
  one screen inside another.

**Chosen:** one screen, `economicon.devtools:tools`, with `defs/time.json`, `defs/tunables.json` and
`defs/console.json` each filling one strip of it and `defs/tools.json` holding the screen, its view and the
three strips in the order they are read. The strips are in one file because widgets under one holder are laid
out in the order they were declared, and a pack's files are read in no order a layout should depend on.

**To change it later:** the `screen` field of every widget def of the pack, the three strips' holders, and
`ToolsScreen.Open`, which opens one screen ID.

## A6 (T5, 2026-12-24): Owner review: the tools reach a world's console and tunables through two calls the game hands in

**Question:** How do the console's Run button and the panel's Set button reach the registry and the tunables,
when a presentation assembly may not name a world or a session?

**Options:**
- *Two delegates the game's program hands to the tools* (`ConsoleRun`, `TunableChange`), each answering the
  line to show. This is the shape the engine already uses for a screen a serve drives
  (`src/Economicon.Cli/OpenScreen.cs:25`), and `PresentationArchitectureTests` forbids the alternative
  outright: `Economicon.Session` is on the list of assemblies no presentation project may reference
  (`tests/Economicon.Quality.Tests/PresentationArchitectureTests.cs:85`).
- *A reference from the tools to `Economicon.Session`.* Red: the architecture test fails the build, and the
  goal's own A1 says the host never references the tools and the tools never reach the sim.

**Chosen:** the two delegates. The tools' view model holds the line typed into each field, which
`ToolsScreen` reads off the field by its ID before it gives a command, because a bound command takes no
argument (`src/Economicon.UI/BoundCommand.cs:9`).

**To change it later:** the two delegate types, the two command methods of `ToolsView`, and whatever a game's
program passes for them; the layout files and the widget IDs stay as they are.

## A7 (T7, 2026-12-25): Owner review: a widget can be told its text as characters, and the console's uses that
**Question:** How does text that changes on every frame reach a widget, when a bound text value is a string
and a frame of this engine allocates nothing?

**Options:**
- *Make the engine's own characters path public.* `Economicon.UI.TextWidget.Say(ReadOnlySpan<char>)` already
  copies characters into a buffer of the widget's own, answers whether the text moved, allocates nothing, and
  builds a string only if something reads `Text`. It was internal, reached only by the wording path. Unity's
  UI Toolkit ships exactly this as `TextElement.SetText(ReadOnlySpan<char>)` for exactly this reason.
- *Teach a view model to hold text as characters.* A new public type, a changed `BoundText`, a changed
  `TextValue` and a taught generator: perhaps 250 to 300 lines, and the transcript would stay a bound value.
- *Show the transcript as rows.* No engine change, and the console would gain scrolling and row paging, but a
  table cell holds 32 characters where a console line holds 256, so longer answers would be cut.

**Chosen:** the first. The mechanism was already written and tested inside the UI assembly; making it public
is one line, it is the same API the one engine that has solved this ships, and it is the cheapest of the three
to reverse. The console's transcript is told its characters by widget ID and so names no binding of its own:
a pack still styles it, moves it and renames it, but cannot point a second widget at the same value. The
other three values the tools show stay bound, because each moves when a person clicks rather than every
frame. The two calls a game's program hands the tools now take and write characters for the same reason: a
call answering a string would put the allocation back in the game's wiring.

**To change it later:** when a view model can hold text as characters, the transcript goes back to being a
bound value by adding one field to one def and one property to the view; `Say` can stay public either way,
since nothing in the engine would be worse for it.

## A8 (T10, 2026-12-25): Owner review: while the tools are open they hold the whole keyboard and the pointer
**Question:** When the tools are open over a running game, which input still reaches the game?

**Options:**
- *The tools take every key and the pointer while they are open*, and the game's bindings resolve to nothing
  until they close. One rule, nothing to get wrong: a console you type into cannot also steer the game, and
  the engine already has the seam for it (the input step answers which keys and the pointer are taken).
- *The tools take only the keys their own widgets use*, so the game keeps the rest. Every letter the console
  needs is a letter some game binds, so a typed line would still order the game about; which keys leak would
  differ from game to game.
- *The tools take nothing and the game filters*: every game that adds the tools repeats the same filter, and
  one that forgets it has a console that fights its own controls.

**Chosen:** the tools take every key and the pointer while open, and nothing while closed. A test proves a
click on their own button gives the game no order, and another proves a click with them closed still reaches
it. This also moved the tools' layout and input onto `DevelopmentTools` itself, so its constructor takes the
game host rather than the bindings (declared in the public API file).

**To change it later:** the one method that answers what the tools took, and the tests of the three cases
above. Nothing in a game's program or in the packs changes, because the game only draws the view.

## A9 (T14, 2026-12-25): The sample's panel lists and sets its own world's tunable; its console runs its recolour
**Question:** What does the console in the sample program actually run, and what does its tunables panel show?

**Options (the panel):**
- *What the world registered, read as it is built.* A world is built on the thread that starts the
  simulation, before the thread that advances it exists, so reading every tunable there reaches no running
  world and the panel lists the run's own knobs rather than a line the program wrote down.
- *A constant line saying the sample registers none.* What T10 did, because the sample advances its world on
  a thread of its own and nothing on the frame thread may read it. It is true but it proves nothing: the
  owner's own check is to change a tunable from the panel.
- *The whole state read live each frame.* A data race: the frame thread would read a world another thread is
  advancing, which the performance rule forbids.

**Chosen:** the sample's scene registers one tunable, how far east the box its figures walk reaches
(`sample:scene-east-span`, whole, 1 to 16, 8 by default), and the panel lists every tunable the run's world
registered, read once while the world is being built. A set typed into the panel is held to the range that
world registered and submitted as an `engine:set-tunable` command through the host's own actions, so it lands
at the next tick and a replay of the run reaches the same hash. Submitting needs no world read, which is why
T10's reason no longer stands in the way. The panel's listing shows the value last submitted, not the value
the world holds this instant: the frame thread may not read a running world, and from the next tick on the
two agree. The console is unchanged: it submits the scene's `recolour` for that one line and refuses anything
else with a plain message.

**To change it later:** the tunable in the scene's own module and the two systems that read it, the sample's
tunables type and the delegate it hands the tools, and the tests of the sample's panel and of the scene under
a set. The tools themselves do not change.

## A10 (T11, 2026-12-25): One time control at a time, with the strip saying the run has not answered yet
**Question:** A time control no longer waits for the simulation, so what happens to a second one clicked
before the run has answered the first?

**Options:**
- *Refuse it while one is outstanding.* The tools hold one entry of the host's control ring, whatever a
  developer does with the mouse, and nothing has to remember what each queued control meant. The strip is
  already saying the run has not answered, so a click that does nothing is a click the panel explains.
- *Queue every click.* Each would be answered in turn, but the host's ring is sized by the game's settings
  and a developer holding a button down would exhaust it and be refused by an exception out of a frame.
- *Hold a count and read every answer the host has.* The same as queueing, and it would take answers that
  belong to anything else driving the same host: a control client's pause, in a run that serves control, is
  read off the same two slots.

**Chosen:** one at a time. The tools queue a control only when the run owes them nothing, and read an answer
only for a control they asked for, so a run serving a control client keeps its own answers. `Waiting` says
which state the panel is in and the time strip shows it in words.

**To change it later:** a count instead of the two flags in `TimeControls`, and a ring of what each queued
control meant. Nothing outside that type reads the flags.

## A11 (T14, 2026-12-25): The sample's panel is tested at the seam the tools hand it, not through a new command line
**Question:** How is "a set from the panel of a run of the sample reaches the simulation" proved?

**Options:**
- *At the seam the tools call.* The sample's own tunables are driven over a real world of the sample's scene
  module and a real `ActionCommands`, and what the set submits is read back: the command type, the tunable
  and the value. The panel's button and its entry fields reaching that seam with the real pointer is already
  proved against the tools themselves (`ToolsWithTheRealPointerTests`, T13), and the host's actions reaching
  a run's simulation is already proved by the key the sample's pack binds to its recolour.
- *A new command-line switch that types into the panel and clicks the button.* It would run the owner's own
  check end to end in one capture, but it is program surface the goal does not name, written only so a test
  can drive it, and it hardcodes the tools' pack's widget IDs inside a game's program.
- *A control method over the sample's own screen.* The same, larger: the sample's control serves no screen
  today, and serving one is its own piece of work.

**Chosen:** the seam. What a test could not see before was the wiring step between the host and the panel, so
that step was removed rather than tested: the sample's tunables ask the host for its actions at the first set
instead of being handed them at startup, and there is no line left for a run to be missing. What the real
program does run, every gate, is the panel listing its world's own tunable, which the capture reports.

**To change it later:** nothing of the engine. A switch could be added to the sample later if the owner wants
his check automated end to end.
