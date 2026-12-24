# Claude reads and clicks the screens

## For the owner
**What changed for you:**
- Claude can read any game screen as plain data
- It clicks, types, scrolls and sorts by a widget's name
- It works on machines that cannot draw anything

**Before you merge:**
- Your speed runs on this PC still wait on you lifting the heavy-run pause
- You will see a click change the screen in the data it answers, not in a window yet
- Eleven decisions taken along the way are listed below for you to reverse

## Details

### What was built

A screen is now readable as JSON and drivable by widget ID, in process, from a windowed host started with
`--control`, and from `econ serve` with a screen handed in.

- **Every widget has an ID.** A screen gives a widget its ID when it adds it; a widget added without one is
  called by its place in the tree (`/1/0`), and a given ID may not start with `/`, so the two can never
  collide. A duplicate ID in one screen is refused by a message naming both widgets.
- **The screen is copied at one point of the frame** - the end of layout, when every box is settled - and the
  JSON is written from that copy on another thread. Each widget carries its ID, kind, text, logical and pixel
  bounds, parent, children, shown, disabled, focused, its binding, and whatever state its own kind declares.
  The answer is `frame`, `total`, `from`, `limit`, `widgets`, `next`: the shape every other bounded answer in
  this repo already uses. 200 widgets by default; a table gives its visible rows, its row total and the next
  row to ask for, 50 rows by default.
- **A widget kind declares its own state** through one method the engine calls with the copy, at most sixteen
  fields. A button reports its label and whether it is pressed, a checkbox whether it is on, a text field its
  text, caret and selection, a list and a table their selected row, tabs the chosen tab, a chart its series
  and points. `TestMod.Presentation`'s warmth bar reports `{"warmth":...,"warmest":...}` through public API
  only, with no engine file naming the mod.
- **Input by ID is real input.** A click puts the pointer in the middle of what can be seen of the widget and
  presses and releases it through the same report a real mouse leaves, so hit testing, focus and the widget's
  binding all run. Typing goes through the keyboard path. A click on a hidden, disabled, covered or unknown
  widget is turned down naming which of the four, with disabled read from the widget's own state. Scroll turns
  real wheel notches; sort presses the column header. Driving allocates nothing per input after warm-up.
- **The frame is never held up.** 0 bytes on the frame thread per warmed frame, serving or idle, and 0 bytes
  an answer on the thread that asks after warm-up. A read asked for while the loop clears and rebuilds the
  screen comes back whole every time: 1,000 answers over a seeded rebuild run, none holding two frames, none
  out of shape. An input is answered against the frame after the one in flight, shown by the frame number the
  answer carries.
- **Six control methods** - `ui:tree`, `ui:click`, `ui:type`, `ui:focus`, `ui:scroll`, `ui:sort` - registered
  from the presentation side, so no headless project and no simulation-tier assembly references
  `Economicon.UI`. They are in the shipped method listing with their arguments, so a client needs no list of
  its own. One set of test steps runs against the windowed host and against `econ serve`, so an answer that
  differs between the two fails on the side that differs.

### How to see it working

```
# the windowed check screen, served and driven by the econ that ships
dotnet run --project src/Economicon.RenderSmoke -- --host --control <folder>
econ call ui:tree
econ call ui:click --widget buy
econ call ui:sort --widget goods --column 1
econ call ui:type --widget name --text ale
econ call ui:scroll --widget page --notches -1
econ call ui:tree            # the field holds "ale", the page has scrolled, the table has re-sorted
econ call host:stop

# the same six methods from a serve, no window and no graphics needed
econ serve <world.json>      # a serve handed no screen leaves the UI methods out of its table
econ call                    # lists every method with its arguments

# the tests
pwsh -NoProfile -File scripts/check.ps1
dotnet test tests/Economicon.UI.Tests
dotnet test tests/Economicon.Cli.Tests --filter "FullyQualifiedName~ServedScreen"
```

### The final review

**Adversary round 2: SHIP**, no findings. Round 1 was FIX FIRST with one blocking finding - the row clamp on
the default read path was untested - which became T10 and is now pinned by a test that fails on both its
assertions when the clamp is reverted and passes when it is restored. No disagreements were recorded in
either round; nothing is parked.

### Assumptions, for you to reverse

- **A1 (planning):** a widget's ID lives in the tree, given when it is added, rather than in a table beside it
  or not at all.
- **A2 (T1):** a widget with no name of its own is called by its place in the tree, with `/` reserved to it.
- **A3 (T3):** each widget kind declares its own reported fields through a method, not reflection and not one
  fixed set.
- **A4 (T4):** a click by ID lands in the middle of what can be seen, with the pointer's real answer deciding
  whether it lands; typing does not check what covers the widget.
- **A5 (T5):** a widget that cannot scroll or be sorted is turned down with a reason, not failed outright.
- **A6 (T5):** a table answers the wheel itself, as a list already did.
- **A7 (T6):** an agent's input is handed to the frame as the call itself, not as one of five named kinds.
- **A8 (T6):** a read gives up after thirty seconds rather than waiting for a frame for ever.
- **A9 (T7):** a control request draws the run's own frames while its answer is written off the frame thread.
- **A10 (T7):** a click through the control API goes through the host's own click step, so a bound command
  fires.
- **A11 (T7):** the engine's check screen is laid out and served but never drawn, so a click shows in the data
  and not in a window; a window waits on the sample screen.

### Decision records

- **T1:** the ID in the tree, given when the widget is added, with the place derived on demand for an unnamed
  one.
- **T2:** a detached copy taken at the end of the frame's layout, over reading the live tree under a lock or
  writing JSON on the frame thread.
- **T2:** the engine's own flat bounded shape (`frame`, `total`, `from`, `limit`, `widgets`, `next`), over a
  nested or cursor form.
- **T3:** a method on the kind over an attribute read by reflection or a fixed field set - the only one that
  costs nothing per copy and that a mod reaches by the engine's own path.
- **T4:** the middle of the visible part for a click, the pointer's real hit deciding "covered", no such check
  for typing.
- **T4:** one frame for a click rather than two, because a press cleared at the next report would leave nothing
  of the click to read.
- **T8:** `econ serve` is told its screen by a delegate handed in beside the views, the path presentation
  already takes, over naming it on the command line out of a registry that does not exist.

### Notes for review (not failures)

Five, each with its reason in progress.md:

- `src/Economicon.UI/PublicAPI.Unshipped.txt` changed - the declared public API this goal adds (T1, T2, T3,
  T5, T6: the ID on a widget, `ScreenCopy` and its JSON, the state a kind declares, rows, `ScreenReads`).
- `testmods/TestMod.Presentation/PublicAPI.Unshipped.txt` changed - the stand-in mod's own widget kind and the
  state fields it reports (T3).
- `tests/Economicon.UI.Tests/ScreenCopyJson.verified.txt`, `ScreenCopyPageJson.verified.txt` and
  `ScreenCopyRowsJson.verified.txt` changed - the three goldens recording the JSON shape as T2, T3 and T5
  defined it.

No process file, CI file, package or test was changed, removed, renamed or skipped; the only deletion or
rename in the diff is one source file moved (`HostControl.TryOpenTheArguments` to `AskedArguments`).

### Still open

**T9, the timing runs on the owner's PC** - the only task not passed, held by goal.md's *Performance* section
until the 2026-12-22 pause on heavy performance runs is lifted. Command: the check screen started with
`--host --control`, its tree read every frame for 1,000 frames in Release on a quiet PC, plus
`dotnet test tests/Economicon.UI.Tests` for the allocation figures. Budget: no frame over 13.9 ms, each answer
within 100 ms, at most 200 widgets in the default answer, each input answered in the frame after it, and 0
bytes per frame while nobody asks for the tree. What is already measured without the pause: 0 bytes on both
threads after warm-up, 1,000 whole answers over the rebuild run, every count exact, and the review's own light
Release timings (200 widgets at 0.189 ms median / 6.46 ms max, 2,000 at 3.046 ms median / 49.1 ms max, on a PC
that was not idle) - all inside the budget, none of them the owner-PC run the task asks for.

**Nothing is parked for the owner.** questions.md holds assumptions only.

### Follow-ups

- The `econ` binary hands in no screen, so a served screen is reachable only from a program that composes one;
  the sample's own screen belongs to `m5-sample-screen`.
- A read and an input share one slot on a host and on a serve, so a second client waits for the first, and one
  `ScreenCopy` means two screens or two pages cannot be read at once.
- `econ call ui:click --widget ghost` answers a refusal with exit code 0, so a shell chaining with `&&` does
  not notice a refused input; only a bad argument exits 3 (A5 records that choice).
- `ui:scroll --notches -2147483648` wraps and scrolls the wrong way instead of being refused or saturating.
- `WidgetOf("/00")` resolves to the same widget as `WidgetOf("/0")`, so a place is not a canonical name.
- `ScreenCopyJson.Write` allocates a fresh writer per call and is now used only by its own test; `ScreenReads`
  keeps a writer.
- `ScreenControl.cs`, `ScreenArguments.cs` and `AskedArguments.cs` are compiled into each composing program
  rather than shared, so a third host gets a third copy; each method holds one optional second argument, so
  the first input needing two extras rewrites that switch.
- `HostControlTests.Screenshot_WhileTheWorldGoesOnPublishing_AnswersTheTickItsPixelsCameFrom` is a
  load-sensitive race belonging to `m4-control-screenshots`; it reddened round 1's full gate, did not recur
  here after main's own fix was merged in, and could still flake on CI.

### The check

`pwsh -NoProfile -File scripts/check.ps1 -Full` on head `41ba3bae`: **GREEN in 1,087.0s** (build 79.0s, all
tests 904.2s, guard scan 100.0s), with the five notes above and no others. The full gate was run locally
because this goal changes what the graphics card draws. The fast gate is green too, here and in the
adversary's own worktree (`GREEN in 200.7s`). CI runs on this pull request.
