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

## A6 (T5, 2026-12-24): The tools reach a world's console and tunables through two calls the game hands in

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
