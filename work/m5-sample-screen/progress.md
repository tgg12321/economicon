# Progress: m5-sample-screen

## Orchestrator note (2026-12-24): how to work here
- Everything under goal.md *Dependencies* is on `main`. Every screen here is a layout file in the sample's pack; read
  `work/m5-layout-files/summary.md`, `work/m5-charts/summary.md` and `work/m5-ui-control/summary.md` first.
- Other goals change the samples, the host and the control service at the same time: `m7-idle-game`, `window-settings`,
  `engine-audio`, `crash-reports`, `m5-devtools-console`. Keep edits to shared files small and commit them on their own.
- Every `dotnet build` and `dotnet test` you run takes `-m:8`: each one otherwise starts a helper per processor and six agents
  together run this PC out of memory (owner, 2026-12-24).
- **Never show or focus a window on the owner's PC:** hidden or unfocusable windows only.
- A new project in `Economicon.slnx` must also be in every `.github/*.slnf`.
- The plan's text is fixed once written: only `passes` and `blocked_by` change, and an added task goes at the END of the
  list. No two tasks may depend on each other in a circle. A task that proves too big stays open with a progress entry
  that says what is done.
- **Do not wait for online runs in a session.** The full check runs on the goal's pull request (workflow doc).
- For every open choice take the recommended option and log it as "Owner review:" (goal.md).
- Timings on the owner's PC go in one last task, blocked with "waits on a quiet window the orchestrator arranges". A
  budget that is missed stays `passes: false`; only the owner may read one more loosely.
- Deleting files: only what you made, by absolute path, after listing it. Never a bare glob, an empty variable or after
  a `cd`; stop if the folder holds anything you do not recognise.

## 2026-12-24 - Planned 10 tasks

The goal's eight *Done when* items became ten tasks. **Why ten and not eight** (plan-goal, step 3): four items
each need a proof of their own across Windows, Linux and macOS (the size references, the modded references,
the five injected inputs, the native publication), and item 1 names six widget groups that each need their
own layout data, binding, module-side synthetic data and test. Eight tasks would have put two CI matrices or
three widget groups in one session. T5 (two criteria) and T3 (three) are small and sit next to the tasks in
their own area, so a session may pair either with its neighbour (workflow doc, *Spend context on the task*).

**Order** follows goal.md's *Approach*: the program and an empty screen from a pack (T1), one widget group per
task through the control API (T2-T5), then the sizes and the references (T6, T7), then the data mod (T8), then
the native build (T10). T9 (input on the next frame) depends only on the button and the table, so it can be
taken as soon as T3 and T4 pass rather than waiting for the references.

**What is already there, and what this goal adds.** Everything under *Dependencies* is on `main`. The engine
has every widget kind this screen needs (`src/Economicon.UI`: tabs, list, table, line and bar charts, button,
checkbox, tooltip, text and number fields), screens as pack data opened by `pack:name`
(`ScreenLibrary.Load.cs`), bindings to published view models, the six `ui:*` control methods, and the
reference-picture machinery the scene sample uses (`.github/sample-capture.ps1`,
`.github/sample-comparison.ps1`, `econ compare-pictures`, `.github/sample-references/`). What is missing is a
game-shaped program that puts a real screen in a real window: `work/m5-ui-control/questions.md` A11 says the
engine's own check screen is laid out and served but never drawn, and "a window waits on the sample screen".
So the tasks are mostly the sample's own pack data, its tier L module and its program, not engine work.

**Engine gaps go in the engine** (goal.md, *Approach*). A task that finds a missing engine piece adds it to
`Economicon.UI`, `Economicon.Host` or the renderer with its own test there, never a workaround in the sample,
and lists the addition in its progress entry. That is the one way a task here touches `src/`.

**Risks, and why neither needs a spike.** Text rasterizing differently per system is already answered by the
scene sample, whose committed references are exact-pixel per system and include drawn glyphs
(`work/m4-sample-ci/summary.md`); this goal reuses that comparison and tolerance unchanged, and T7's first
criterion forbids raising it. Software rendering being slow in CI is handled inside T7, whose first criterion
measures the screen's capture time and records which cases get a full-resolution render.

**Settings, CI and golden files these tasks will change**, each with its reason at the time (workflow doc,
*Settings and test changes are yours*): `Economicon.slnx` and every `.github/*.slnf` (T1, the new projects);
`PublicAPI.Unshipped.txt` of any engine project a gap is filled in; `.github/workflows/ci.yml` and the capture
and comparison helpers beside it (T7, T8, T9, T10); and new committed reference pictures with their provenance
(T7, T8). No task needs a process file.

**Two assumptions were taken at planning**, both marked for owner review in questions.md: the screen is a new
program beside the scene sample rather than a second mode of it (A1), and its reference pictures are kept the
way the scene sample's are (A2). No question is parked: nothing here is a creative choice or a guardrail.

**Outcome 8** (the full gate, CI on three systems and `tradegame-game`'s gate) is confirmed once, at the end,
by `finish-goal`; no task re-runs gates. T1 keeps the solution and its filters whole so the gate stays green
from the first commit.

## 2026-12-25 - T1: the sample screen's program opens an empty screen from its own pack

**What changed.** Three new projects and one new test project, all in `Economicon.slnx` and in every
`.github/*.slnf` (the test project in `gate-rest` and `macos-gate` alone, as `GateSolutionTests` requires):

- `samples/SampleScreenPack/` (tier L) - the sample screen's base pack. It holds the screen as layout data
  (`pack/defs/screens.json`: the screen `samplescreen:main` and the one container `samplescreen:body`, written
  in 1920x1080 logical units) and the simulation side that publishes what the screen will show: a bounded set
  of 16 lines, each with its own number and a fixed-point reading that is a function of the tick, published as
  `samplescreen:lines`. The pack ships the repository's one font at `fonts/samplescreen/syncopate.ttf` with its
  licence and notice.
- `samples/SampleScreen.Presentation/` - the reader's side: the published row type, its writer, and `ScreenView`,
  which opens the screen out of the loaded library, lays it out each frame and writes it to a draw list.
- `samples/SampleScreen.Run/` - the program: its command line, its report, the composition (pack, world,
  session, host, view) and `DrawnScreen`, the one frame of interface that gives the view's list to the renderer.
- `tests/SampleScreen.Run.Tests/` - the command line, the report and every failure the program can reach
  without a GPU.

**Evidence.** `pwsh -NoProfile -File scripts/check.ps1`: `GREEN in 146.5s` (build, fast tests, guard scan).
The task's own tests: `SampleScreenArgumentsTests` (13), `SampleScreenReportTests` (5),
`SampleScreenFailureTests` (4), `SampleScreenWithoutSdlTests` (1) - 23 passed in
`tests/SampleScreen.Run.Tests`; `SampleScreenContentTests` (9) and `SampleScreenRendererBuildTests` (1) in
`tests/Economicon.Quality.Tests`, with `PresentationArchitectureTests` (71 with the rest of its class) green.

**Looked at, not only tested** (CLAUDE.md, *Agents must be able to see everything*):
- `dotnet SampleScreen.Run.dll --capture screen.png --size 320x192 --tick 2 --frames 3` exits 0 and writes
  `{"contentRoot": ".../samples/SampleScreenPack/pack", "packs": ["samplescreen"], "screen":
  "samplescreen:main", "widgets": 2, "publicationTick": 2, "gpuBackend": "direct3d12", "host": {...}}` with the
  host's whole frame report nested, including `render.frameTimeMilliseconds` 0.492 on an RTX 3090, and the
  report written again beside the picture.
- `econ content validate samples/SampleScreenPack/pack` exits 0 and prints
  `1 screen / samplescreen:main at samplescreen defs/screens.json:7`, with every field of the widget and its
  line. With `engine:column` replaced by a kind nothing registers it exits 1 with
  `checks samplescreen/defs/screens.json:15:13: unknown-widget-kind: ...` naming the registered kinds.

**Decisions.** All routine, one line each:
- *The sample screen's interface code reaches no renderer at all, rather than merely not calling one.*
  `Economicon.UI` references `Economicon.Render` (a draw list's quad carries an `Rgba`), so the reference would
  arrive through it. `samples/SampleScreen.Presentation` sets `DisableTransitiveProjectReferences`, so the
  renderer is not there to call: the view writes a draw list and `SampleScreen.Run`, which keeps the renderer
  reference, gives that list to it. Chose this over a banned-API list because it is a property of the one
  project rather than a rule the whole repository is held to, and because it makes a renderer call a compile
  error (`SampleScreenRendererBuildTests`) rather than an analyzer finding.
- *A new pack family (`samplescreen`) rather than more packs under `sample`.* Chose it over extending the scene
  sample's `sample` pack so a failure in either sample points at exactly one of them (goal.md A1 already split
  the programs).
- *The program's own module declares the engine's screen and widget def types* (`ScreenDefsModule`,
  `ScreenDefs`), as `Economicon.Cli` does for itself: a presentation assembly holds no static field of its own
  and a serializer context is made of them. `SampleScreen.Run` therefore joins
  `AssembliesThatReadADefTypeOfTheirOwn` in `PresentationArchitectureTests`.
- *`--show` and not `--window` is what opens a window a person can see.* A windowed run is hidden and
  unfocusable unless the line asks for it, because the owner plays on the machine agents work on; that is also
  what lets the hidden-window case exit 0 on its own while the owner's own run draws until he closes it.
- *The screen is written in 1920x1080 logical units.* Every size T6 names is a whole scale of it.

**Notes for review the change added**, each with its reason:
- `.github/gate-cli.slnf`, `.github/gate-rest.slnf`, `.github/gate-values.slnf`, `.github/macos-gate.slnf`:
  the four new projects, which `GateSolutionTests` requires of every project of the solution.
- `samples/SampleScreen.Presentation/PublicAPI.*.txt` and `samples/SampleScreen.Run/PublicAPI.*.txt`: the
  declared public API of two new projects. The program's are empty on purpose: it is a composition, so anything
  that leaks out of it fails the build.
- `tests/Economicon.Quality.Tests/PresentationArchitectureTests.cs`: the new list of renderer projects is
  written one name a line because the guard scan reads a bracket followed by the word `Platform` as a test
  marked for one operating system. The scan's note was a false positive, not a test marked anything.

**Follow-ups noticed** (not tasks: no *Done when* item is unmet without them):
- A run reaches the tick it was asked for by drawing frames until the simulation gets there on the real clock,
  so `--tick 2` drew 1190 frames in about half a second and `frames` in the report is the frames drawn rather
  than the frames asked for. The scene sample stops its simulation on the asked tick with a clock of its own
  (`samples/SampleScene.Run/CaptureClock.cs`); T7 needs that for a picture to be the same every run, and is
  where it belongs. `--frames` is documented as the fewest frames a run draws.
- Nothing rasterizes glyphs off the frame thread yet (the empty screen shows no text).
  `samples/SampleScene.Run/SceneLoadingThread.cs` is the shape that will be needed from T2 on.
- The screen is laid out at `UiScale.One` and ignores the display scale the frame carries. T6 is where the
  scale comes in.
- A frame of this screen has no allocation test yet; goal.md's zero-allocation item is T4's, where the table
  gives it something to measure.

## 2026-12-25 - T2: tabs, a heading and a list of published rows on the screen

**What changed.**

- `samples/SampleScreenPack/pack/defs/screens.json` now declares the view model the screen reads
  (`engine:view samplescreen:screen`, one bound list of one column), the screen bound to it, and six widgets
  under the body column: a heading (`engine:text`), a strip of two tabs (`engine:tabs`) holding a column per
  tab, the list of published lines (`engine:list`, bound to `Lines`) in the first, and a label in the second.
  Every size is written at scale 1 of 1920x1080, as T1 settled.
- `samples/SampleScreenPack/SampleScreenModule.cs`: the publication carries one column, the reading. The line
  number is what the reading is built from and never moves, so it stays a component and is not published - a
  list shows one column, and the one worth showing is the one that moves. `ModuleId` is now a static, which is
  what registers the sample's view model as a registrant.
- `samples/SampleScreen.Presentation/SampleScreenView.cs` (new): the sample's view model. It is the
  publication's own writer (the shape `src/Economicon.Cli/BindLoadView.cs` already uses) and holds the one
  `[Bound] RowsOf<PublishedLine> Lines`. `PublishedLineWriter.cs` is gone; `PublishedLine` is now one field,
  the reading in `Fixed64`, because a bound row's fields are its columns and a row of a bound list holds only
  the engine's two exact numbers.
- `ScreenView` opens the screen against those bindings, exposes the `WidgetTree` an agent reads and drives,
  and splits `Frame(lease, ...)` into `Show(tick, rows)` and `Draw(width, height, list)`. The lease is
  unwrapped in one place, so what a frame does with a publication is drivable without a GPU behind it.
- `samples/SampleScreen.Run`: the load registers the sample's view models (`ScreenView.ViewModels()`) and the
  `engine:view` def type, and the draw list is sized for what a frame of this screen can write (a background
  and a run per widget, one more of each per tab header and per row the list lays out).
- Engine: `TabsType` answers the header seam `WidgetTree.SortBy` presses, so a tab is chosen by widget ID.

**Evidence.** `pwsh -NoProfile -File scripts/check.ps1`: `GREEN in 141.4s`, with the same four `.slnf` and
four `PublicAPI` notes T1 left and no new ones. Tests: `SampleScreenTreeTests` (4) in
`tests/SampleScreen.Run.Tests` - the tree holds the heading's text, the tabs with their chosen tab and tab
count, and the list with its rows, row total and selected row; a screen handed no publication holds no row at
all; a second tick's readings differ from the first's; pressing the second tab's header by ID shows it chosen
and the first tab's widgets `shown: false`. `ScrollingAndSortingByIdTests` grew two (a tab strip's second
header pressed by ID, and a tab the strip has not), 18 in the class, 1,682 in `Economicon.UI.Tests`.
`SampleScreenContentTests` grew one (every widget and binding named with its file and line), 10 in the class.

**The tests are load-bearing.** Two probes, each reverted: making the publication writer store `Fixed64.Zero`
instead of the tick's reading failed `Tree_AfterAPublicationWhoseValuesMoved_HoldsTheMovedValues`, and
changing the heading's text in the layout file failed `Tree_TheSampleScreen_HoldsTheTabsTheHeadingAndTheList`.
The two engine tests were written red first and the `TabsType` override is what turned them green.

**Looked at, not only tested** (CLAUDE.md, *Agents must be able to see everything*):
- The screen's whole tree, taken through `ScreenCopy` and written with `ScreenCopyJson` - the JSON the control
  API answers `ui:tree` with - printed from a throwaway test since deleted: 8 widgets,
  `samplescreen:heading` saying "Sample lines", `samplescreen:sheets` `chosen=0 tabCount=2`,
  `samplescreen:lines` with `rowCount=16`, `selectedRow=-1` and 16 rows reading `0.0000000000` to
  `15.0000000000` at tick 0, and `samplescreen:notes-tab` and `samplescreen:notes` `shown: false` under the
  tab nothing chose.
- `dotnet run --project src/Economicon.Cli -- content validate samples/SampleScreenPack/pack` exits 0 and
  prints 9 engine defs, every widget as `<id> engine:widget slot <n> at samplescreen defs/screens.json:<line>`
  and the list's `binding text Lines at samplescreen defs/screens.json:68`.
- `SampleScreen.Run --capture ... --size 1920x1080 --tick 3` exits 0, reports `widgets: 8`,
  `publicationTick: 3` and 20 sprites in the interface pass (the tab strip, its two headers, the list's
  background and its sixteen rows), with a frame time of 0.149 ms on an RTX 3090. The picture shows those
  boxes and no text: nothing rasterizes glyphs yet, which is T1's own follow-up and is listed again below.

### Decision: how a tab is chosen by widget ID (T2, 2026-12-25)

**Question:** The second acceptance item needs a click on the second tab *by ID*, and a tabs widget is one
widget with a strip of headers inside it: `WidgetTree.Click` puts the pointer at the middle of the widget,
which is below the strip, so no header is chosen. What reaches a header by index?

**Options:**
- *Answer the seam the engine already has.* `WidgetTree.SortBy(id, column, at)` presses the header at an index
  through the pointer; which headers a kind has comes from `WidgetType.SortableColumns` and
  `HeaderOfColumn`, which only `TableType` answers. A tabs widget answering them makes a press choose that
  tab, because `TabsType.Clicked` already does. No public API added or changed, so `tradegame-game`, whose
  gate must pass unchanged, cannot be broken by it. The cost is the name: `SortBy` and `ui:sort` say sort,
  and a tab strip sorts nothing.
- *Rename the mechanism* (`WidgetTree.SortBy` to `PressHeader`, the two seam members with it). Honest, and
  `WidgetTree.SortBy` is still in `PublicAPI.Unshipped.txt`, so renaming it breaks no shipped surface. But
  `WidgetType` is the class a mod derives a widget kind from and both seam members are declared public API, and
  the control method `ui:sort` and its `column` argument are already served, tested and driven by CI. A rename
  touches `src/DrivenHost/ScreenControl.cs`, `src/Economicon.Cli/ServedScreen.cs`, nine test call sites and the
  CI steps that drive a screen - for a naming gain, in a task whose job is to put widgets on a screen.
- *A second public input beside it* (`PressHeader` added, `SortBy` left alone). Two public names for one
  mechanism, which the code-quality rule refuses.

**Sources:** the engine's own code read this session: `src/Economicon.UI/WidgetTree.Driving.cs:139` (`SortBy`
and `WhyTheHeaderCannotBePressed`, which is already kind-neutral: it asks the kind for its headers and presses
the middle of one through the pointer), `src/Economicon.UI/WidgetType.cs:200` (the two seam members),
`src/Economicon.UI/TabsType.cs:110` (`Clicked` chooses the header under the pointer), and
`src/Economicon.UI/PublicAPI.Unshipped.txt:1876,1892`. A search of `tradegame-game` found no use of `SortBy`
or either seam member, so only the engine's own callers are at stake.

**Chosen:** the first. `TabsType` answers `SortableColumns` with its tab count and `HeaderOfColumn` with that
header's box, and the docs and the out-of-range message are reworded to say *header* rather than *column*, so
the mechanism reads as what it is. The rename is a follow-up for the engine, not this goal's work.

**Routine choices**, one line each:
- *The heading's words are a `text` field in the layout file, not a wording by ID.* Chose it over `says` with
  a text def because a mod patches that field by widget ID just as it patches a colour, and no *Done when*
  item asks for the screen to be reworded. A wording library costs a text load the run does not have yet.
- *The sample's screen tests live in `tests/SampleScreen.Run.Tests`.* Chose it over a test project per sample
  project: they reach no GPU, so the SDL resolver that fixture sets cannot bite them, and the alternative is a
  fifth project in `Economicon.slnx` and in two `.slnf` files for four tests. `OpenPacks`, `ContentRootOf`,
  `TheScreensOf`, `TheFontOf` and `TheFaceOf` went from private to internal so the tests compose what the
  program composes rather than a copy of it.
- *The tests drive a real world.* A `WorldBuilder` over `SampleScreenModule`, `world.Advance()`, and
  `Handover.TryTake` into `ScreenView.Show`: the rows reach the screen the way a run's do, with no host and no
  GPU, which is what proves the rows are the simulation's.

**Notes for review the change added:** none beyond T1's. `samples/SampleScreen.Presentation/PublicAPI.*.txt`
changed again (the view model's row type lost two fields, `ScreenView` gained `Tree`, `Show`, `Draw` and
`ViewModels`); `src/Economicon.UI/PublicAPI.*.txt` did not change at all, which is the point of the decision
above.

**Follow-ups noticed** (not tasks: no *Done when* item is unmet without them):
- Still nothing rasterizes glyphs off the frame thread, so the screen draws its boxes and no text. T1 named
  this and named `samples/SampleScene.Run/SceneLoadingThread.cs` as the shape. T7 is where a picture has to
  match a reference, so it is where the thread belongs; `src/Economicon.Cli/TextWorkThread.cs` is a second copy
  of the same thread already, so T7 should share one rather than write a third.
- `WidgetTree.SortBy` and the control method `ui:sort` are the engine's press-a-header input and are named
  after the one thing a table does with it. `PressHeader` would read right for both kinds.
- `DrawnScreen` does not call `frame.ReportBinding`, so the run's report says `rowsCompared: 0` however many
  rows the frame took. T4 measures exactly that and is where it belongs.
- The screen is laid out at the target's pixel size, so a run at 960x540 lays a 1920x1080 screen out inside it
  and clips. T6 brings the scale in.

## 2026-12-25 - T3: buttons that submit sim commands, a tooltip and a text field

The toolbar is in the layout file: a button bound to the view model's one command, a second the file turns
off, and a text field, with a tooltip about the first button. A click on the first by ID reaches the
simulation and the tick that applies it leaves the effect where a state query reads it.

**What changed**

*Engine (two pieces the sample needed and the engine did not have):*
- `WidgetDef.TurnedOff` (a `TruthDef`) with `WidgetType.CanBeTurnedOff`: a layout file turns a button, a check
  box or either field kind off, and a kind that is on whenever the screen shows it reports a file that wrote
  the field, with the pack, the file and the line. Without it only C# could turn a widget off, which is a
  widget no mod can reach (`.claude/rules/moddability.md`).
- `WidgetType.ShownNow`, which `WidgetTree.IsShown` asks of each widget's own kind, overridden by
  `TooltipType` to answer whether the tooltip is open. A closed tooltip now reads as a widget the screen is
  not showing, so an agent reading the tree can tell a note that is on the screen from one that is not
  (`.claude/rules/visibility.md`). `TooltipType.WriteDrawList` was already deciding this and now asks the same
  question rather than repeating it.

*Sample:*
- `SampleScreenModule` registers a one-row table store `samplescreen:steps`, an action
  `samplescreen:step-the-lines` that steps the lines on, and the command type `samplescreen:step` that runs
  it. `SampleLines.Move` reads the steps, so every reading moves a tick's worth per step ordered; the steps
  are kept modulo the cycle, so no run of orders can overflow. The action refuses an order of nothing, of a
  step backwards, or of more than the whole cycle at once: the number comes off a wire or a save.
- `SampleScreenView` gains a `[Bound]` command `Step`, and `ScreenView` a `Click(id, atMilliseconds)` that
  clicks and gives what the clicked widget was bound to - the step a game's own frame takes after reporting
  the pointer (`BoundValues.Clicked`, as `Economicon.RenderSmoke.CheckScreen` does).
- `SampleScreen.Run` maps the bound action `samplescreen:step` to that command type on the host's own command
  map after the simulation starts, lists the command type on the session, and hands `ScreenView` a delegate
  that submits it. The heading shrank from 120 to 48 logical pixels to make room for the 72-pixel toolbar; the
  tab strip, the list and their heights are untouched, so T2's row count still holds.
- The draw list's quad count is now `MostQuadsAWidgetWrites` (4) per widget: a text field writes its face, its
  selection, its caret and an input method's composition box.

**Evidence**
- `pwsh -NoProfile -File scripts/check.ps1`: `GREEN in 304.1s` (build, fast tests, guard scan).
- Engine: `TurnedOffWidgetTests` (3) and `TooltipWidgetTests.IsShown_*` (3), written red first - the
  `turnedOff` tests failed on the def type refusing the field, the `IsShown` ones on a closed tooltip reading
  as shown.
- Sample: `SampleScreenCommandTests`, 10 tests. The acceptance ones are
  `Click_TheStepButtonById_ShowsTheOrderInAStateQueryAfterTheTickThatAppliesIt` (0 before the click, 1 after
  the tick that applies it, read through `samplescreen:steps/0/0` by the same `WorldStateJson` reader
  `econ inspect` and the control API answer with),
  `Click_TheButtonTheLayoutFileTurnedOffById_IsRefusedAsDisabledAndOrdersNothing`,
  `Tree_WhileThePointerRestsOnTheButtonTheNoteIsAbout_HoldsTheNoteWithItsText`,
  `Tree_OnceThePointerHasLeftThatButton_HoldsTheNoteNoLonger` and
  `TypeInto_TheTextFieldById_ShowsItsTextItsCaretAndItsSelectionInTheNextTree`.
- `Click_TheStepButtonById_ShowsEveryLineATicksWorthFurtherAlongInTheNextTree` compares the stepped screen
  against a second world and screen of the same module with no step: the stepped rows equal that screen's
  rows one tick later and differ from its rows at the same tick, so the step and the tick are told apart.
- The two refusal cases were checked against a probe: with the action's range check replaced by one that
  refuses nothing, `an order of a step backwards` and `an order of more than the whole cycle` both turn red.
- `SampleScreenTreeTests` kept its four tests; its JSON readers moved to `TreeJson` so both fixtures read the
  tree through one helper.

**Looked at, not only tested** (CLAUDE.md, *Agents must be able to see everything*):
- `econ content validate samples/SampleScreenPack/pack` exits 0 with `no faults` and names every new line:
  `gives[0] text Step at samplescreen defs/screens.json:16`, `samplescreen:step ... command text Step` at
  line 58, `samplescreen:hold ... turnedOff.truth truth true` at line 69, `samplescreen:note` the text field
  and `samplescreen:step-note ... belongsTo text samplescreen:step` at line 90.
- `SampleScreen.Run --capture ... --size 1920x1080 --tick 3` exits 0 and reports `widgets: 13` (was 8),
  `publicationTick: 3`, `refusedOrders: 0` and 23 sprites in the interface pass (was 20): the two buttons and
  the field's face are the three new ones, the toolbar is a container that draws nothing, and the tooltip is
  closed so it draws nothing either. The picture shows the toolbar under the heading with the step button in
  the plain surface colour and the held button in the disabled one, the field beside them, then the tab strip
  and the rows. Still no glyphs: nothing rasterizes text yet, which is T7's.

### Decision: how a click on the sample's screen reaches the simulation (T3, 2026-12-25)

**Question:** The engine's own path from a click to a command is `ActionCommands` (an action ID mapped to a
command type and its payload, submitted through the host's session), which is what `Economicon.RenderSmoke`'s
check screen uses. `ActionCommands` lives in `src/Economicon.Platform`, and
`tests/Economicon.Quality.Tests/PresentationArchitectureTests.cs:61` forbids the sample's interface assembly
from naming `Economicon.Platform` or `Economicon.Render` at all, which is what holds goal.md's *Only engine
UI*. So how does the screen's button order anything?

**Options:**
- *A delegate handed to `ScreenView`, wired by the program.* The view model's bound command calls it; the
  program that composes the host wires it to `host.Commands.Submit(StepAction)` and maps that action to the
  command type with its payload. The interface assembly names no command type, no payload and no Platform
  type; the mapping lives where the host's key bindings already live, so a key bound to the same action in a
  pack gives the same order. The cost is one more constructor parameter on `ScreenView`.
- *Reference `Economicon.Platform` from the interface assembly and use `ActionCommands` directly*, as the
  check screen does. Fewer moving parts, but it fails `TheSampleScreensInterfaceCode_NamesNoRendererProject`
  and with it goal.md's *Only engine UI*, which is a *Done when* item of this goal. The check screen is in
  `src/Economicon.RenderSmoke`, which is a host-side program and not a game's interface code.
- *The view model submits to the world itself.* The world is the simulation's and commands come from the host
  between two ticks through the session, so presentation reaching it would cross the line design section 4.2
  draws and would not work in lockstep at all.

**Sources:** read this session - `src/Economicon.Platform/ActionCommands.cs` (the map and `Submit`),
`src/Economicon.Host/GameHost.Simulation.cs:29,87` (the host builds one over its session driver and exposes it
as `Commands`), `src/Economicon.RenderSmoke/HostSmoke.cs:68-82` and `CheckScreenView.cs` (how a screen in a
host-side program maps and gives one), `tests/Economicon.Quality.Tests/PresentationArchitectureTests.cs:58-65,
180-196` (the forbidden projects and the test that holds them), and
`samples/SampleScreen.Presentation/SampleScreen.Presentation.csproj` (`DisableTransitiveProjectReferences`).

**Chosen:** the first. It is the only one that keeps goal.md's *Only engine UI*, and it is what a game ships:
the interface says what a click means by name, and the composition decides what that name orders.

**To change it later:** if the architecture rule were relaxed, the delegate would become an `ActionCommands`
field on the view model and the program would stop passing one; the layout file, the command type and the
action would not change.

**Routine choices**, one line each:
- *`turnedOff` is a `TruthDef` record and not a `bool`.* Chose it over a plain truth because the content
  system refuses a def field that is neither required nor nullable
  (`src/Economicon.Content/DefTypeRegistry.cs:166`), and over making `bool?` a def field kind because
  `tests/Economicon.Content.Tests/DefTypeRegistryTests.cs:118` exists to refuse exactly that: a nullable value
  type is not one of the kinds a def file holds. A record for an optional value is what `PixelsDef`,
  `ColumnIndexDef` and `MillisecondsDef` already are, so the file reads `"turnedOff": { "truth": true }`.
- *A closed tooltip reads as `shown: false` rather than reporting an `open` field of its own.* Chose it
  because `WidgetTree.IsShown` already means "whether the screen shows a widget at all" and T2's own test
  reads a hidden tab's widgets the same way, so an agent has one question to ask and not two.
- *The command's payload is a whole number of steps, not an empty payload.* Chose it over a command carrying
  nothing because a command type needs an input type anyway, and a number gives the action something real to
  refuse - which is the point of validating a payload a player, a peer or a save wrote.
- *The sample's steps are kept modulo the cycle in the store.* Chose it over a running sum with a checked add
  because the readings are already a function of the tick modulo the cycle, so nothing is lost and no sum of
  orders can overflow however long a run goes.

**Notes for review the change added:** none beyond those already listed.
`samples/SampleScreen.Presentation/PublicAPI.*.txt` changed (`ScreenView`'s constructor takes the step
delegate; `ScreenView.Click` is new) and `src/Economicon.UI/PublicAPI.Unshipped.txt` gained four lines
(`WidgetDef.TurnedOff`, `TruthDef` and its record members, `WidgetType.CanBeTurnedOff` and
`WidgetType.ShownNow`). The `.slnf` and `SampleScreen.Run/PublicAPI.*` notes are T1's and unchanged.

**Follow-ups noticed** (not tasks: no *Done when* item is unmet without them):
- The run's frame never reports the window's pointer to the screen (`samples/SampleScreen.Run/DrawnScreen.cs`
  lays out and draws and no more), so a player's own click and hover do nothing in a shown window; only
  injected input by widget ID reaches the screen. T9 is the task about input reaching a frame and is where
  the window's own pointer belongs.
- `host.Commands` counts a refused order in `Report.RefusedOrders`, which the run already prints, but nothing
  reads the sim's own rejection events: a command the action refused is invisible in the report beyond that
  count.
- Still nothing rasterizes glyphs off the frame thread, so the screen draws its boxes and no text (T1's
  follow-up, due in T7).

## 2026-12-24 (T4): Ten thousand published rows in a table that scrolls and sorts

**What changed**

*Engine (`src/Economicon.UI`):*
- `WidgetTree` counts two more numbers a frame can be read by: `RowsLaidOut`, the rows of every
  row-holding widget the layout laid out again, and `RowsDrawn`, the rows the draw list it wrote holds.
  Both are added up over whatever kind holds rows, so a mod's own kind counts too.
- `UiFrameReport` carries them and `UiFrameReportJson` writes them as `rowsLaidOut` and `rowsDrawn`.

*Sample:*
- `SampleReading` holds the synthetic reading formula both sets of data move by; `SampleLines` keeps the
  entity side and no longer holds a copy of it.
- `SampleEntries` registers a table store of 10,000 rows and four columns (the row's own number, its group,
  its reading, that reading as a share of the range). A store and not entities: the set is dense, its size is
  fixed and nothing spawns or is removed, so a publication of it copies four spans. Two whole-number columns
  and two fixed-point ones, so the screen's table shows both column kinds and both of a table's sorting
  paths; many rows share a group, so sorting by that column is a sort full of ties.
- `SampleScreenModule` registers the store, a system that numbers the rows on the first tick, a system that
  moves their readings with the tick and the steps the lines move by (so one click on the step button moves
  the list and the table together), and the publication `samplescreen:entries` of all four columns.
- `SampleScreenView` reads that publication too, as a second `IPublicationWriter`, into a second bound list
  `Entries` of `PublishedEntry`. `ScreenView` gains `EntryHandover`, `ShowEntries`, `ShownEntryTick` and a
  subscribe and unsubscribe per publication, because a host opens one view per publication and each view owns
  its own subscription.
- The layout file declares `samplescreen:entries`, a table of four named columns bound to `Entries`, beside
  the list in the first tab, which became a row so both are on show at once.
- `SampleScreen.Run` opens the entries' view before the lines' one, so the rows of this frame's publication
  are in the view model before the frame that lays the screen out reads them, and its report gained a `ui`
  object: the engine's own interface frame report, written whole.

**Evidence**
- `pwsh -NoProfile -File scripts/check.ps1`: `GREEN in 108.4s` (build, fast tests, guard scan).
- Engine: `UiFrameRowsTests` (5), written red first - all five failed on `WidgetTree` having no such
  members. A screen whose table holds 10,000 rows counts 60 laid out and 60 drawn in an area 60 rows high,
  none laid out on a frame that changed nothing, and 60 drawn on that same frame.
- Sample: `SampleScreenTableTests` (7). The acceptance ones are
  `Tree_TheSampleScreensTable_HoldsFourColumnsTenThousandRowsAndTheNextRowToAskFor` (kind `engine:table`, a
  row total of 10,000, the 15 rows on show, `next` at 15, four cells a row),
  `ScrollBy_TheTableById_MovesItsFirstVisibleRowInTheNextTree`,
  `SortBy_TheGroupColumnsHeaderById_ShowsTheFirstGroupsRowsFirstInTheNextTree`,
  `SortBy_TheSameHeaderASecondTime_TurnsTheOrderRoundInTheNextTree` and
  `RowsLaidOut_AFrameOfTheScreen_CountsOnlyTheRowsTheTableShows` (31 of 10,016).
  `StateQuery_TheEntriesStore_ReadsTheNumberOfTheFirstRowAndOfTheLast` reads the store itself through
  `WorldStateJson`, which is what `econ inspect` and the control API answer with.
- `SampleScreenFrameAllocationTests.Frame_WhileTheTableScrollsSortsAndTakesChangedRows_AllocatesNothing`:
  0 bytes over 8 measured frames at 960x540 after 16 warm-up frames, each frame taking a publication whose
  every one of 10,000 rows moved, turning the wheel and sorting by the next column round. Checked against a
  probe: with one `new object()` added to `ScreenView.ShowEntries` the test reads 192 bytes and turns red.
  The wheel and the header press are checked to be accepted before the measured runs, so a frame whose input
  was refused cannot pass as a frame that allocated nothing.

**Looked at, not only tested** (CLAUDE.md, *Agents must be able to see everything*):
- `econ content validate samples/SampleScreenPack/pack` exits 0 with `no faults` and names the new lines:
  `shows[1].name text Entries at samplescreen defs/screens.json:15` and `samplescreen:entries engine:widget
  slot 1 ... binding text Entries` at lines 136 and 142.
- `SampleScreen.Run --capture ... --size 1920x1080 --tick 3` exits 0 and reports `widgets: 14` (was 13),
  `publicationTick: 3` for both `samplescreen:entries` and `samplescreen:lines`, 102 sprites in the interface
  pass (was 23), and the new `ui` object: `rowsLaidOut: 31`, `rowsDrawn: 31`, `widgetsLaidOut: 2`. Thirty-one
  is the table's 15 visible rows and the list's 16, out of 10,016 rows the two publications hold. The picture
  shows the list on the left and the table's header strip and rows filling the rest of the first tab. Still
  no glyphs: nothing rasterizes text yet, which is T7's.

### Decision: how the 10,000 rows reach the screen (T4, 2026-12-24)

**Question:** The table's rows change every tick. Does the simulation publish every row at every tick, publish
only the rows that changed, or publish nothing and let the view model generate the rows the table asks for?

**Options:**
- *Every row at every publication.* The publication copies four spans of 10,000 values at each tick boundary
  on the simulation thread; the frame takes that copy into the bound list, which compares it field by field
  against what it held and reports the rows that moved. Measured here (AMD Ryzen 9 9950X3D, Release, this
  checkout): a tick of a world publishing the whole set costs 42.1 µs against 0.7 µs for the same world with
  one row, so the whole set costs about 41 µs of a tick, and the tick is 62.5 ms at the sample's 16 ticks a
  second. On the frame side the take costs 22.0 µs for 10,000 rows whose every value moved, against a frame
  of 6.9 ms at 144 fps, and it happens once a publication (16 a second) and not once a frame. The frame
  report says 31 rows were laid out and drawn of the 10,016 the two publications hold, and the frame
  allocates 0 bytes.
- *Only the rows that changed.* Would need a mechanism the engine does not have: a publication copies whole
  columns (`PublicationDeclaration`), and the change detection this repo does have is on the reader's side
  (`RowsOf.Take` and `RowSource.ReportChanged`), which already keeps a table from rebuilding the text of a row
  that stood still. It would save part of the 41 µs a tick and part of the 22 µs a take, neither of which is
  near a budget, and it would buy that with a new engine mechanism, a second way for a publication to arrive
  and a reader that has to hold rows the newest publication did not carry.
- *A row generation the view model reads on demand.* The table reads cells by row and column
  (`RowSource`), so a source could work a cell out from the row number and the tick and copy nothing at all:
  the cheapest of the three. It would also mean the rows on the screen are not the simulation's. goal.md
  settles that: *the sim side is tier L modules like any game's; the screen sees only published view models*.
  A sample whose table invents its own rows would prove nothing about a game's table.

**Sources:** read this session - `src/Economicon.Sim/PublicationDeclaration.cs` (whole columns, no deltas),
`src/Economicon.Sim/IPublicationWriter{T}.cs` (one call per column, never per row),
`src/Economicon.UI/RowsOf.cs` and `RowSource.cs` (the take, the field-by-field comparison and the per-row
change counts), `src/Economicon.UI/TableWidget.cs:255-290` and `src/Economicon.UI/RowOrder.cs` (only the rows
the area shows are laid out, and the sort is a hand-written merge sort over reused buffers). Measurements: the
timings above, taken with a throwaway fixture in `tests/SampleScreen.Run.Tests` run in Release over 200 ticks
and 200 takes after 50 warm-up runs, and removed again; and the allocation test and frame report that stayed.

**Chosen:** the first. The cost it pays is tens of microseconds on a thread that has milliseconds to spare,
and on the frame side a take that happens once a publication and still leaves the frame at 0 bytes. What it
buys is that every row on the screen is a row the simulation published, which is the thing this sample exists
to show, with no engine mechanism added.

**To change it later:** the store, the publication and the view model's writer would change together; the
layout file, the table and the bound list would not. The reader's own change detection is already in place,
so a delta publication would be an engine change and not a sample one.

**Routine choices**, one line each:
- *A table store for the entries, against entities with components as the lines use.* Chose the store because
  the set is dense, fixed and never spawns or is removed, which is what a table store is for
  (`ModuleBuilder.AddTableStore`), and it keeps the world's live entity ids at the sixteen the lines need.
- *A second publication rather than growing the lines' one.* Chose it because a list shows a one-column
  source and the table needs four, so one row type cannot serve both; it also shows the sample reading two
  publications, which is what a real screen does.
- *A subscribe and an unsubscribe per publication rather than one call for both.* Chose it because the host
  opens one view per publication and each view is handed its own subscribe and unsubscribe; one call for both
  would have meant a no-op pair on the second view.
- *The entries' view is opened before the lines' one.* Chose it because views are drawn in the order they
  were opened and the lines' view is the one that lays the screen out, so this frame's entries are in the
  view model before that layout reads them rather than a frame late.
- *The first tab became a row holding the list and the table.* Chose it over a third tab because a table in a
  tab nobody chose is laid out and drawn no more than any other hidden widget, and the frame report and the
  allocation test are both about a table on show.

**Notes for review the change added**, with the reason for each:
- `src/Economicon.UI/PublicAPI.Unshipped.txt`: `WidgetTree.RowsLaidOut`, `WidgetTree.RowsDrawn` and
  `UiFrameReport`'s two new members, which is what the frame report shows a table's per-frame cost through.
- `samples/SampleScreen.Presentation/PublicAPI.*.txt`: `PublishedEntry`, `ScreenView.EntryHandover`,
  `ShowEntries`, `ShownEntryTick`, the per-publication subscribe and unsubscribe, and the constructor's new
  entry count.
- `tests/SampleScreen.Run.Tests/SampleScreen.Run.Tests.csproj`: `ConcurrentGarbageCollection` off and a
  reference to `Economicon.Testing`, both needed by the allocation test, as the engine's own allocation test
  projects already ask.

**Follow-ups noticed** (not tasks: no *Done when* item is unmet without them):
- The table's rows and its cells take their colours from the same neutral style, so a picture of it shows one
  flat surface until a theme gives them apart. T8 patches the theme and is where that will show.
- `SampleScreenRun` holds the table's column count, row height and the screen's height as constants beside
  the layout file's own; a layout file a mod grows past them would need the draw list sized from the tree
  rather than from constants. The numbers are counted against the whole screen, so only a taller screen
  could reach them.

## T5 — Chart a published value as a line on the screen (2026-12-25)

**What changed**

Sim side (`samples/SampleScreenPack`):
- `SampleRange` registers `samplescreen:range`, a table store of one row and two fixed-point columns: the
  highest and the lowest reading the lines hold on a tick. `ReadingRange` is the pair as a value.
- `SampleLines.RangeOfReadings(tick)` works that pair out from the tick and the steps ordered so far, the
  same rule the readings themselves are made of, and a `samplescreen:range-the-lines` system records it every
  tick. `SampleScreenModule` publishes the two columns as `samplescreen:range`, a third publication beside
  the lines and the entries; `Register` grew past the length limit, so the three publications moved into a
  `Publish` helper.

Presentation (`samples/SampleScreen.Presentation`):
- `PublishedRange` is the one row a reader holds. `SampleScreenView` is a third `IPublicationWriter`, with
  `[Bound] Fixed64 Highest` and `Lowest` - values and not rows, because a chart series follows one number.
- `ScreenView` gains `RangeHandover`, `SubscribeToTheRange`, `UnsubscribeFromTheRange`, `ShownRangeTick` and
  `ShowTheRange`, which takes the row **and calls `BoundValues.Refresh(tick)`**. The refresh sits on the
  publication and not on the frame, so the chart records one point per publication however many frames are
  drawn over it. The bindings now pass `point: view.FixedPoint`.

Layout file (`samples/SampleScreenPack/pack/defs/screens.json`):
- The view declares `Highest` and `Lowest` as `fixedPoint`. `samplescreen:spread` is an `engine:line-chart`
  holding 256 points, two series bound by name with a colour each, beside the table in the first tab;
  `samplescreen:spread-note` is an `engine:tooltip` that belongs to it. The table narrowed from 1440 to 1040
  and its columns from 360 to 260 to make room, so the list's 16 lines and the table's 15 visible rows are
  unchanged and no existing expectation moved.

Engine (`src/Economicon.UI`), three gaps the goal's own use reached:
- `WidgetTree.PointAt(id, atMilliseconds)` rests the pointer on a widget the screen names, where a click by
  ID would put it, with no button down. Without it a tooltip or a chart's note could only be opened with raw
  pixel coordinates, so acceptance's "pointing at the chart by ID" had no verb (visibility).
- `WidgetType.Noted(tree, widget, note)`, called from `TooltipType.BelongsTo`, hands a widget the note a
  layout file wrote about it; `LineChartType` and `BarChartType` override it to set `Note`. Before this only
  C# could give a chart its note, so no mod could put a readable chart on a screen (moddability).
- `LineChartType.WriteState` reports `lowest`, `highest` and `labels` beside `series` and `points`, from new
  `LineChartWidget.Values` and `LabelsDrawn`, so the axis a chart was drawn against is readable from the
  tree. Axis labels are glyph runs and nothing else carried them.

**Evidence**
- `pwsh -NoProfile -File scripts/check.ps1`: `GREEN in 196.6s` at the chart commit, and green again at the end
  of the session (build, fast tests, guard scan).
- Engine: `DrivingByIdTests` (4 new: a widget left hovered, the resting time a note's delay is read against,
  and the hidden and unknown refusals), `ScreenChartTests.Build_APackWritingANoteAboutALineChart_FillsItWith
  TheReadingThePointerRestsOn` and the bar chart's twin, `ReportedStateTests.Take_ALineChartAFrameHasDrawn_
  ReportsTheEndsOfItsValueAxisAndTheLabelsItKept` (and the undrawn chart's `lowest=0 highest=0 labels=0`),
  `BoundChartsTests.Refresh_TheFirstPublicationCarryingWhatThePropertyAlreadyHeld_AppendsItAllTheSame` and
  `Refresh_BeforeTheWorldHasPublishedOnce_LeavesTheHistoryEmpty`. 1,702 pass in `Economicon.UI.Tests`.
- The note test was checked against a revert: with the one line of `TooltipType.BelongsTo` removed it reads
  `TakesNoPointer` and an empty note.
- Sample: `SampleScreenChartTests` (5). `Tree_AfterARunOfPublications_HoldsOnePointPerPublicationInEachOfThe
  ChartsSeries` (12 points over 6 publications, two series), `Tree_AfterManyFramesOfOnePublication_HoldsNo
  SecondPointOfThatTick` (20 more frames add none), `Tree_AfterARunOfPublications_HoldsAnAxisLabelledOverThe
  ReadingsTheSeriesHold`, `PointAt_TheChartById_NotesTheExactReadingsOfTheNearestPointInTheNextTree` (two
  lines, each a point the series really holds) and `StateQuery_TheRangeStore_ReadsTheHighestAndTheLowestReading
  OfTheTickJustRun`.
- `SampleScreenFrameAllocationTests.Frame_WhileTheTableScrollsSortsAndTakesChangedRows_AllocatesNothing` now
  publishes a moving spread on every measured frame and asserts the chart drew points: 0 bytes over 8 measured
  frames at 960x540 after 16 warm-up frames. Checked against a probe: with one `new object()` added to
  `BoundValues.AppendedPoints` the test reads 192 bytes and turns red.
- 50 tests pass in `SampleScreen.Run.Tests`.

**Looked at, not only tested** (CLAUDE.md, *Agents must be able to see everything*):
- `econ content validate samples/SampleScreenPack/pack` exits 0 with `no faults` and names the new lines:
  `shows[2].name text Highest`, `shows[3].name text Lowest`, `samplescreen:spread engine:widget slot 12` with
  `series list 2` and both bindings and colours, and `samplescreen:spread-note ... belongsTo text
  samplescreen:spread`.
- `SampleScreen.Run --capture ... --size 1920x1080 --tick 60` exits 0, reports `widgets: 16` (was 14),
  `publicationTicks` now holding `samplescreen:range: 60` beside the lines and the entries, and
  `lineSegmentsDrawn: 400` in the interface pass. The picture shows the two series climbing together across
  the 60 ticks with the lowest dropping where the cycle wraps, beside the list and the table. Axis labels
  still draw no glyphs: nothing rasterizes text yet, which is T7's.
- The first picture taken caught a real defect and the capture is how it was found: the series were crushed
  onto one flat line because the spread published on the world's first tick was the ends of the number range.

### Decision: where the chart's published value comes from (T5, 2026-12-25)

**Question:** A line chart series follows one published number per tick. The sample publishes rows (16 lines,
10,000 entries) and no scalar. Where does the number the chart draws come from?

**Options:**
- *A reduction the view model works out from the rows it already takes.* No simulation change at all: the
  view model would pick the highest and lowest of the 16 published lines as it takes them. It is the smallest
  change, and the values would still be derived from published data. Against it: goal.md settles what the
  sample is for - *the sim side is tier L modules like any game's; the screen sees only published view
  models* - and a chart whose numbers presentation invented proves nothing about how a game charts its
  simulation. It is also the one option that could not show an engine path a game needs: the `fixedPoint`
  binding of `ScreenBindings.Of`, which only a published scalar reaches.
- *A one-row table store the simulation writes and publishes.* A third publication, as the entries are a
  second: `PublicationDeclaration(Range, PublishedColumn(RangeId, 0), PublishedColumn(RangeId, 1))`, two
  fixed-point columns, one row. Measured here: the tick's extra work is one pass over 16 numbers, and the
  frame side takes a span of one row per publication (16 a second) and still allocates 0 bytes over 8
  measured frames with the chart drawing. It costs the boilerplate of a row type, a writer, a handover, a
  subscription and a view opened in the run - about 130 lines, all of it the shape a game's own aggregate
  would take.
- *Publishing the steps store that already exists.* `samplescreen:steps` is already a one-row, one-column
  table store, so this would add a publication and nothing else. It is the cheapest by far and was rejected
  on the data: steps only move when the player presses the button, so the chart would hold one point per
  click and not one per publication, which is the acceptance item itself.

**Sources:** read this session - `src/Economicon.Sim/PublicationDeclaration.cs` and `PublishedColumn`
(a publication copies whole store columns), `src/Economicon.UI/BoundValues.Charts.cs:28-55` (a series follows
a `whole` or a `fixedPoint` property by name, one point per publication in which it moved),
`src/Economicon.UI/ScreenBindings.cs:64-90` (`point:` is the reader a chart series of fixed point needs),
`src/Economicon.UI/LineChartType.Written.cs:44-58` (what a layout file writes a series as), and this repo's
own `work/m5-sample-screen/progress.md` T4 decision, which settled the same question for the table's rows.
Measurements: the allocation test and the capture's frame report above.

**Chosen:** the second. It pays about 130 lines of the same boilerplate the entries already pay to keep the
one thing this sample exists to show: every number on the screen is a number the simulation published, and
the chart reaches it through the public binding a game's own chart would.

**To change it later:** the store, the system, the publication and the view model's writer change together;
the layout file, the chart and its two series do not.

### Decision: how the spread is worked out, given the world's first tick (T5, 2026-12-25)

**Question:** The first version of `RangeOfReadings` walked the lines' entity query. It reported no lines at
all on tick 0, because the lines are spawned in `PreUpdate` and spawns are not applied until
`SystemPhase.ApplyStructuralChanges`, which runs after every system and before `Publish`. The lines'
publication at tick 0 therefore holds 16 rows while a system reading the same lines sees none. Where should
the spread come from?

**Options:**
- *Walk the query and accept the empty first tick.* The first publication would carry no spread, so the chart
  would start a publication after the list does and hold one point fewer per series than there were
  publications. Measured: 10 points over 6 publications instead of 12.
- *Work the spread out from the tick and the steps, as the readings themselves are.* `SampleReading.At` is a
  pure function of the tick, the steps and the line's number, and `SampleLines.Move` and `SampleEntries.Move`
  both already recompute from it rather than reading state back. The spread is then exact from tick 0 on, with
  no query at all and one pass over 16 numbers. Measured: 12 points over 6 publications, which is the
  acceptance item.
- *Move the system to a later phase.* `PostUpdate` still runs before the structural changes are applied, so it
  changes nothing; nothing a module can declare puts a system after them.

**Sources:** read this session - `src/Economicon.Sim/SystemPhase.cs` (the order: `ApplyCommands`,
`PreUpdate`, `Update`, `PostUpdate`, `ApplyStructuralChanges`, `Publish`), `samples/SampleScreenPack/
SampleReading.cs` (a reading is a function of the tick and the number, "so a view that joins the run late
reads the same values as one that watched from the start"), `SampleEntries.Move`. Measurement: the point
counts above, printed per tick from the tree while the fixture ran.

**Chosen:** the second. It is the pack's own existing rule for where a reading comes from, it is exact and
the same on every machine, and it is the only one of the three that gives the first publication a point.

**To change it later:** only `SampleLines.RangeOfReadings` and the system's declared `Reads`.

### Decision: a chart's first publication, when its value is the one the property started at (T5, 2026-12-25)

**Question:** `BoundValues` records a point only for a publication in which the bound property's version
moved. The sample's lowest reading is 0 on tick 0, which is what a `Fixed64` property starts at, so that
publication moved nothing and recorded nothing: the chart held 11 points over 6 publications of two series
instead of 12. Is that right?

**Options:**
- *Leave it: nothing moved, so nothing is recorded.* It is the documented rule and costs no engine change.
  Against it: it is not a rule about the data but about a coincidence. Every game whose first published value
  happens to be the zero, false or empty its property started at loses that publication, and the loss is
  invisible - the chart simply begins a publication late. The acceptance item here is "one point per
  publication", and this is the one case that breaks it.
- *Record the first publication whatever it carries.* A series holding no point has nothing to have moved
  against, which is a state the engine already distinguishes (`ChartSeries.PointsHeld`). The guard becomes
  `version == bound.Version && bound.Series.PointsHeld > 0`. It needs one more guard beside it, because the
  tick before the world has published once is -1 and must still record nothing: `AppendedPoints` now returns
  early on a tick below zero, which is what the method's own documentation already promised and had been
  relying on the version check for.

**Sources:** read this session - `src/Economicon.Analyzers/ViewModelSource.cs:195-216` (the generated setter
bumps the version only when the value differs, so an equal write is invisible),
`src/Economicon.UI/BoundValues.Charts.cs` (`AppendedPoints`, and the remarks promising -1 records nothing),
`ChartSeries.AppendIfNewer` (which still refuses a tick already held). Measurement: the per-tick point counts
printed from the tree, 11 before and 12 after.

**Chosen:** the second, with both guards and a test each, and the two `Charts` doc comments and the remarks
updated to say so. It is a correctness fix for every game, not only this sample, and reverting it is one
condition.

**To change it later:** one condition in `AppendedPoints` and the two tests that pin it.

**Routine choices**, one line each:
- *Two series rather than one.* Chose two because the note the acceptance asks for says one line per series,
  which one series could not show, and a spread reads as a band; both move on every tick of the cycle.
- *The highest and the lowest rather than a mean.* Chose them because they are comparisons only - no sum and
  no division - so the pair is exact fixed point with nothing rounded and no overflow to reason about.
- *The refresh on the publication rather than on the frame.* Chose it because the tick a point belongs at is
  the publication's, and a frame would have to be handed a tick from a publication it may not have taken.
- *`PointAt` reuses `WhyThePointerCannotReach`, so its refusals are a click's.* Chose it over a helper of its
  own because the chart is enabled and takes the pointer; a hover of a disabled widget is a case nothing in
  this repo reaches, and it is refused by name rather than driven anyway.
- *`BarChartType.Noted` beside the line chart's.* Chose to do both because the hook is the mechanism and both
  kinds hold a `Note` no file could set; it is one method each and both are tested.
- *The table narrowed rather than shortened to make room.* Chose width over height because the table's height
  decides how many rows a frame lays out, which three existing tests and the frame report are written against.
- *The chart in the first tab.* Chose it over a tab of its own because a chart in a tab nobody chose is never
  drawn, so it would answer no pointer and the allocation test would measure a frame that drew no chart.

**Notes for review the change added**, with the reason for each:
- `src/Economicon.UI/PublicAPI.Unshipped.txt`: `WidgetTree.PointAt`, `WidgetType.Noted`,
  `LineChartWidget.Values` and `LabelsDrawn` - the three engine additions above, each with its reason there.
- `samples/SampleScreen.Presentation/PublicAPI.*.txt`: `PublishedRange`, `ScreenView.RangeHandover`,
  `ShowTheRange`, `ShownRangeTick`, `SubscribeToTheRange` and `UnsubscribeFromTheRange`, which is the third
  publication the chart reads.
- `tests : test removed or renamed: Take_ALineChartHoldingPoints_ReportsItsSeriesAndThePointsTheyHoldBetween
  Them`: renamed to `Take_ALineChartHoldingPointsItHasNotDrawnYet_ReportsItsPointsAndAnAxisOverNothing` and
  extended, because the chart kind now reports three more fields and the fixture asserts the whole field
  string; a second test covers a chart a frame has drawn.

**Follow-ups noticed** (not tasks: no *Done when* item is unmet without them):
- `SampleScreenRun.TheDrawList` now sizes the chart's polylines and line points from
  `ChartSeriesOnTheScreen = 2`, a constant of what the layout file holds today, while every other number
  there is counted at the most a widget kind can be "so a widget a mod adds (T8) needs no new number here".
  A mod adding a third series would need that constant raised. T8 is where that would show.
- `BarChartType.WriteState` still reports only `bars`: a bar chart's value axis is not readable from the tree
  the way a line chart's now is. Nothing in this goal puts a bar chart on the screen.
- The chart's series take their colours from the layout file rather than the theme, so T8's mod patches the
  widget and not the style to recolour them.

## 2026-12-24, T6: one layout at every size, and the player's scale on the command line

**What changed.** The sample's program now takes the display's scale and the player's scale on its command
line and lays the screen out at the two multiplied; the screen holds one layout at the three sizes the goal
names and reflows when the player scales the interface up.

- `SampleScreenArguments` takes `--display-scale <whole number or numerator/denominator>` and
  `--player-scale <percentage>`, and exposes the one `Scale` they make. Each is refused on its own terms,
  and a picture too small to hold one logical unit at the scale asked for is refused where the two meet.
- `ScreenView.Draw` and `.Frame` take a `UiScale`; `DrawnScreen` is built with the run's scale and both lays
  out and draws at it. The run's draw list is now sized from the screen's own logical height rather than the
  1080 the layout file is written in, because a scale below 1 gives the picture more logical units and so
  more table rows to lay out.
- The run's report carries `"scale": "4/3"`, which is what lets a picture be named after the case that drew
  it (T7).
- `samplescreen:body` is written with no width of its own, so the screen's root stretches it to the screen.
  Without that the column kept 1920 units whatever the screen was, and nothing below it reflowed at all.
- `TooltipType.WriteState` reports the box a note is really drawn in. A tooltip is laid out against the
  screen rather than by the container holding it, so the rectangle the tree keeps for it is not where it
  stands: an agent could read that a note was shown but never where, nor how big its layout file's padding
  made it (.claude/rules/visibility.md). One engine fix with its own engine test, as goal.md's *Approach*
  asks, never in the sample.

**Evidence.** `pwsh -NoProfile -File scripts/check.ps1` GREEN in 275.2s (build 57.7s, fast tests 207.4s,
guard scan 10.0s). New tests: `SampleScreenSizeTests` (four), `SampleScreenFailureTests`
`Run_WithASizeOrAScaleItCannotDraw_SaysSoBeforeItLoadsAnything` (four cases) and
`Run_WithAPictureTooSmallToHoldOneLogicalUnitAtItsScale_SaysSoBeforeItLoadsAnything`,
`SampleScreenArgumentsTests` `Parse_OfADisplayScaleAndAPlayerScale_GivesTheOneScaleTheyMakeTogether` (five
cases) and `Parse_WithNoScaleAsked_...`, ten more refusal cases, and
`TooltipWidgetTests.Take_AnOpenTooltip_ReportsTheBoxItIsReallyDrawnIn`. The whole of
`Economicon.UI.Tests` stayed green (1703 tests).

**Each acceptance item against the test that proves it.**

1. *Same tree at the three sizes.* `LayOut_AtTheThreeSupportedSizes_HoldsTheSameWidgetsInTheSameOrderUnderTheSameHolders`
   compares the widget index, ID, holder and kind of every widget, read off the tree copy the control API
   answers with, at 1920x1080 scale 1, 2560x1440 scale 4/3 and 3840x2160 scale 2.
2. *Bounds within one pixel, red when the layout file moves a widget.*
   `LayOut_AtTheThreeSupportedSizes_PutsEveryWidgetWithinOnePixelOfTheSameLogicalBox` takes the farthest any
   one edge of any one widget is apart between two of the three; they in fact agree exactly, because all
   three are the same number of logical units across and nothing in them rounds.
   `LayOut_AtTheSizeTheLayoutFileIsWrittenIn_BoxesEveryWidgetWhereThatFileSays` freezes the whole layout in
   `SampleScreenLayout.verified.txt`. Both halves were shown by hand: widening the step button from 320 to
   324 in the layout file turned it red naming that widget (`'samplescreen:step 0,48 320x72' but the test
   produced '...324x72'`), and moving the step note's left padding from 12 to 20 turned it red on the note's
   own box (`380x33` became `388x33`). Both were reverted.
3. *Reflow at a player scale of 1.25.* `LayOut_AtAPlayerScaleOfOneAndAQuarter_ReflowsTheScreenAndKeepsEveryWidget`
   names the heading and the first tab, both of which are boxed differently, while the shape of the tree is
   unchanged. Eight widgets reflow in all: the screen itself, the column, the heading, the toolbar, the
   tabs, the first tab and the two notes.
4. *The command line, and a refusal for each.* The parse tests above and the four exit-code tests through
   `Program.Run`, each `ExitCode.UsageError` with its own message and the usage line, before a device, a
   world or a frame costs anything.

**What was looked at, not only the tests.** Four captures through the program itself, read back as JSON and
as pictures:

| case | asked | scale | widgets | sprites | rows drawn |
|------|-------|-------|---------|---------|------------|
| 1080p | 1920x1080 | 1/1 | 16 | 112 | 31 |
| 1440p | 2560x1440, display 4/3 | 4/3 | 16 | 112 | 31 |
| 4K | 3840x2160, display 2 | 2/1 | 16 | 113 | 31 |
| player 1.25 | 1920x1080, player 125 | 5/4 | 16 | 90 | 25 |

The first two are the same frame sprite for sprite. The 4K one draws one sprite more and two line segments
fewer: the chart's series are reduced to the pixel columns of their plot, which is twice as wide in pixels at
that scale, so what is drawn differs where the layout does not. That is why T7 keeps a reference per size
case rather than one reference scaled. The player case draws 25 table rows instead of 31, because the screen
is 864 logical units tall instead of 1080: the reflow is visible in the picture as well as in the tree.

### Decision: where the sample's reflow stops, and why no share was added to the layout file (T6, 2026-12-24)

Recorded in full as assumption A5 in questions.md, marked for the owner. In short: a layout file can say how
wide and how high a widget is and nothing else, so the column holding the screen follows the screen's width
but the fixed-width list, table and chart inside the first tab are cut off rather than shrunk at a player
scale above 1. `WidgetLayout.Grow` and `WidgetLayout.Shrink` exist in the engine and are reachable only from
code (`src/Economicon.Cli/LayoutLoad.cs` sets them; `ScreenLibrary.TheBox` reads only `width` and `height`
from a file, and `StyleDef` has no share either). `work/m5-layout-files/questions.md` A6 left that out on
purpose and handed it to the style classes of `m5-themes-text`, so deciding here where a share is written
would settle another goal's open design question from inside this one.

**Routine choices**, one line each:
- *Two options rather than one combined scale.* Chose them because the engine's own `UiScale.Of` takes the
  two apart and each then gets the refusal it deserves; recorded as A4 because the alternative was real.
- *A ratio rather than a float for the display scale.* Chose it because the float that means 4/3 cannot be
  typed and the one that can be typed does not mean 4/3 (`UiScale` reads a reported float back as a ratio of
  at most a thousandth, so 1.333 would be 1333/1000).
- *The display scale is never below 1.* Chose it because no display scales a screen down, and that floor
  with the player's own 50 percent is what bounds the logical screen a run has to lay out at all.
- *A golden file for the layout rather than a table of boxes in the test.* Chose it because the repo already
  freezes formats this way (`Economicon.Testing.Golden`) and a diff of one line names the widget that moved.
- *The tolerance comparison kept beside the golden.* Chose to keep both because the acceptance asks for two
  different things: that the three sizes agree, and that the file's own numbers are frozen.
- *The pointer helper moved to `ScreenFrames`.* Chose to move rather than copy it, because the command
  fixture already had it and a near-duplicate is what the code-quality rule warns against.

**Notes for review the change added**, with the reason for each:
- `samples/SampleScreen.Presentation/PublicAPI.Unshipped.txt`: `ScreenView.Frame` now takes a `UiScale`
  (its one caller is the run's own frame) and `ScreenView.Draw` has an overload taking one beside the
  unscaled one, which is the pair `WidgetTree.LayOut` itself has and which seventeen existing tests use.
- `tests/SampleScreen.Run.Tests/SampleScreenLayout.verified.txt`: a new golden, checked line by line against
  the layout file before it was committed, and shown to turn red on a size and on a padding.

**Follow-ups noticed** (not tasks, except the one that became T11):
- **T11, a new task:** the sample draws no text at all. A capture of the screen holds eight colours - the
  panel greys and the chart's two series - and not one glyph pixel, at every size. The frames build their
  glyph runs (46 of them) but nothing ever rasterizes or uploads them: `GlyphSupply.Rasterize` and
  `TextDrawer.SendGlyphsToTheGpu` are never called, and the run's own render report says `uploadedBytes: 0`
  and `texturesLoaded: 0`. `src/Economicon.Cli/UiScene.cs` shows the sequence a scene needs
  (`DrawOneFrame` then a glyph pass, until nothing is pending). It earns a task because *The screen runs ...
  with synthetic data* is not met by a screen with no words on it, and because T7's reference pictures would
  be captured from a textless screen and have to be taken again. T7 now depends on it; nothing else in an
  existing task changed.
- A tab header's own padding (`headerPadding`) is still not readable from the tree: it insets a label inside
  the tabs widget rather than boxing a widget of its own, so the layout golden cannot catch a change to it.
  T7's reference pictures will.
- The setup of `SampleScreenTreeTests`, `SampleScreenChartTests`, `SampleScreenTableTests`,
  `SampleScreenCommandTests` and now `SampleScreenSizeTests` is the same forty lines five times over. Worth
  one fixture base or one helper; nothing in this goal is wrong without it.

## 2026-12-25, T9: every injected input answered in the frame before the one that shows it

**What changed.** The five inputs the goal names - a click on a button, a click on a table header, Tab, an
arrow key and typed text - are each applied at one named frame of the sample's screen and show their effect in
the first frame begun after that one, with the simulation running and with it held at a tick. They are
drivable over the control API on all three systems.

- **`ui:navigate`, a new control method** (`src/DrivenHost/ScreenControl.cs`). Tab and the arrow keys had no
  way in at all: the API drove a click, a focus move, typed text, a scroll and a sort by widget ID, and a
  navigation action names no widget. It takes `action` as the navigation action's own ID
  (`economicon.ui:focus-the-next`, `economicon.ui:move-down`, ten more) and answers the action, the widget
  that answered it or nothing where none did, and the frame it fired at. A key is never named: which key fires
  an action is the pack's (`NavigationAction`). An engine fix in the engine with its own tests, as goal.md's
  *Approach* asks; the serve under `econ serve` and the engine's smoke host answer it too, because all three
  compile the same wiring.
- **`ServedScreen`** (`samples/SampleScreen.Run/`): the point of each frame where the screen stands still, the
  clock a hover and a press are timed by, and the click that gives whatever command the widget was bound to.
  The frame itself lays the screen out (`DrawnScreen`), so this lays out nothing: an input applied here
  reaches the screen the frame just drew, which is what puts its effect in the next frame.
- **`--control <run folder>`**, a third way of running the program beside `--window` and `--capture`. It draws
  offscreen and answers the host's own methods and its screen's until a client stops it. The run links the
  control wiring the scene sample and the smoke program link.
- **`.github/sample-screen-control.ps1`** and a check-job step on the three systems: a client holds the run at
  a tick, drives the five inputs reading the tree after each, lets the run go and drives all five again. Every
  tree, every reply, the report and both streams are uploaded, after a failure too.

**Evidence.** `pwsh -NoProfile -File scripts/check.ps1` GREEN in 155.6s (build 61.7s, fast tests 86.3s, guard
scan 7.5s). New tests: `SampleScreenInputTests` (eleven), `ScreenControlTests` five more over `ui:navigate`,
`SampleScreenControlStepsTests` (eight), `SampleScreenControlTests` (two, slow, run here: 6 s and 0.9 s), and
two more cases plus one test in `SampleScreenArgumentsTests`.

**Each acceptance item against the test that proves it.**

1. *Each input shows in the first frame begun after the one its answer names.* `SampleScreenInputTests` owns
   the frame loop - it lays the screen out and then serves the still point, as the run's own loop does - so it
   can say which frame an effect landed in. One test per input: `Click_TheStepButton_...`,
   `Click_ATableHeader_...`, `Navigate_ToTheNextWidget_...`, `Navigate_DownInsideTheFocusedTable_...` and
   `Type_IntoTheField_...`. Each lodges the input from a thread of its own, draws frames until the frame
   thread applies it, then draws one more and reads the tree of that frame: the answer's frame plus one, with
   the effect in it (pressed, sorted by that column with its rows reordered, the answered widget holding the
   keyboard, the selected row one down, the text and its caret).
2. *Running and paused.* Each of the five is a `[TestCase]` pair: with the simulation advancing a tick a frame
   and with it advancing none. The held case asserts the tick either side of the input is the same, so the
   effect was the screen's and no tick ran for it; the running case asserts the tick really did move, so the
   pair is not two names for one thing. Over the control API the same two rounds are driven with `world:pause`
   and `world:resume`, and the held round's tick is checked either side of all five.
3. *The probe.* `Click_AnsweredAgainstTheFrameAlreadyInFlight_...` serves the input's own frame as the one
   already in flight while answering reads truthfully, and shows the effect landing two frames past the one
   the answer names. Shown by hand as well: numbering every input that way turned all ten of the tests above
   red, each on the line `the first frame begun after the one the answer names`, and nothing else.
4. *CI on three systems.* `SampleScreenControlStepsTests` holds the step to the `captures` flag (which is set
   on windows-x64, linux-x64 and macos-arm64 and nowhere else), to running whatever failed before it, to a
   bound, to piping nothing (so the step is the script's exit code), to being built before it is driven, to a
   run folder of its own, and to uploading the trees under a name carrying the system and the architecture.
   `SampleScreenControlTests` runs the script the way CI runs it and reads back the thirty-one requests in
   order, every reply's exit code, the fourteen trees by round, that no input of either round was refused, and
   that a run which serves nothing exits red with both streams kept.

**What was looked at, not only the tests.** The program driven by hand with the shipped client, twice: once at
640x360 and once at 1920x1080.

| asked | answered |
|-------|----------|
| `world:pause` | `{"tick":51,"paused":true}` |
| `ui:click --widget samplescreen:step` | `{"widget":"samplescreen:step","refusal":"none","frame":9641}` |
| `ui:sort --widget samplescreen:entries --column 2` | `{"refusal":"none","frame":2982}` at 1920x1080 |
| `ui:navigate --action economicon.ui:focus-the-next` | `{"action":"...","widget":"samplescreen:note","frame":11306}` |
| `ui:navigate --action economicon.ui:move-down` | `{"action":"...","widget":"samplescreen:entries","frame":5463}` |
| `ui:type --widget samplescreen:note --text note` | `{"widget":"samplescreen:note","refusal":"none","frame":11857}` |

The paused world stayed at tick 165 across every input of the small run, and the run left with code 0 and
nothing on its error stream. The 640x360 run refused the press on the table's header as `covered`, which is
the screen being bigger than the target: its widgets carry the sizes the layout file is written in, so a
target the screen does not fit in clips the table's own header out of sight. That is why the driven run is
specified at 1920x1080 here and in the tests of the script.

### Decision: how an agent asks for a key press over the control API (T9, 2026-12-25)

**Options:** (a) a method naming the *key* (`ui:key --key Tab`); (b) a method naming the *navigation action* a
pack bound a key to (`ui:navigate --action economicon.ui:focus-the-next`); (c) no method at all, injecting the
key through the host's own input injection as `DrivenTicks.Press` does for a bound game action.

**Sources:** the engine's own documentation of the boundary, read this session: `src/Economicon.UI/NavigationAction.cs`
("A host turns the actions a frame's bindings resolved into these and tells the screen, so the interface never
learns which key was pressed"), `src/Economicon.UI/NavigationActions.cs`, and `src/Economicon.Cli/TypingLoad.cs:180-208`,
which is the one place in the repo that joins a real keyboard to a screen: it looks each press up in the
loaded bindings and tells the screen the action, naming no key. `src/DrivenHost/DrivenTicks.cs` `Press` shows
(c): it needs a pack to have bound a key to the action and draws a frame of its own for the press.

**Chosen:** (b). A key would make the control API the one place in the engine that knows which key does what,
and the keys are the pack's to move; (c) cannot reach navigation at all, because navigation actions are the
screen's and never go through the host's command map. The action is also what a mod patching the bindings
leaves unchanged, so a test driving Tab keeps working when a pack rebinds it.

**Routine choices**, one line each:
- *The answer carries the widget that answered the action.* Chose to answer it over answering only the frame,
  because an agent driving a screen it cannot see would otherwise have to diff two trees to learn what
  happened (.claude/rules/visibility.md).
- *A navigation answer has no `refusal` field.* Chose to leave it out rather than invent a reason: nothing was
  named, so nothing was refused by name; an action nothing answered reached the screen and the screen had
  nothing to do with it.
- *`--control` is its own way of running, not an addition to `--window`.* Chose exactly one of the three
  because CI drives it offscreen and the owner watches a window; the scene sample allows `--window --control`
  and nothing here needs it.
- *A test-side helper for opening the screen (`OpenedScreen`).* Chose to write the sixth fixture against a
  helper rather than copy the forty-line setup a sixth time, which is the follow-up T6 noticed; the five
  existing fixtures are untouched, so that follow-up still stands.
- *The driven run is specified at 1920x1080.* Chose the size the layout file is written in over a small one,
  because a smaller target covers the table's header and pressing it is one of the five inputs.

**Notes for review the change added**, with the reason for each:
- `.github/workflows/ci.yml` and `.github/sample-screen-control.ps1`: the CI step and the script this task's
  fourth acceptance item asks for - the five inputs driven over the control API on the three systems, with the
  trees kept as artifacts.

**Follow-ups noticed** (not tasks):
- The shared steps every host that serves a screen is held to (`tests/Economicon.Cli.Tests/ScreenMethodsByWidgetId.cs`)
  do not drive `ui:navigate`. Both hosts compile the same wiring, so they cannot differ on it; a step there
  would still be worth having the day one of them stops compiling it.
- A controlled run free-runs its frames: the driven run above drew some twenty thousand frames in a few
  seconds. Nothing is wrong with it, but a served run that waited between frames would cost a hosted runner
  far less.

## 2026-12-25, T11: the screen's glyphs carried to the GPU on every frame the run draws

**What changed.** The sample screen's capture held every box it draws and not one of its words: the program
built a text drawer and a glyph atlas and never asked anything to rasterize into them, so every glyph a frame
wanted came back pending and was skipped. A capture now holds the screen's text, and a run that could not get
its glyphs says so rather than writing a wordless picture.

- **A thread of the run's own for the glyph work** (`samples/Shared/GlyphWorkThread.cs`). Rasterizing a glyph
  and expanding an atlas page into colours may not happen on the thread that draws (design section 4.2), and
  the engine hands out the work and not the thread. The scene sample already owned such a thread; it is now
  one file both sample programs link, renamed from `SceneLoadingThread`, rather than a second copy of it. Every
  frame of the screen - the capture's, the hidden window's and a served run's, which draws only the frames its
  client asks for - wakes it and goes on; no frame waits for a glyph.
- **`DrawnScreen.SendGlyphsToTheGpu` and `DrawnScreen.Text`**: the one pass that thread runs, and what the
  last frame's text drawing did. The drawer is built on the first frame, because it needs the renderer that
  frame carries, so both go through `Volatile` and a run with no frame yet reports no glyph drawn.
- **The run waits for its words.** The capture loop already drew on until the tick its line asked for had
  reached the screen; it now also draws on until the frame drew glyphs, is waiting for none it asked for and
  has no atlas page still on its way to the GPU. A glyph pass that threw ends the wait at once and the run
  fails naming it, rather than reporting a screen whose words never arrived.
- **`text` in the run's report**, the engine's own `TextFrameReport` nested whole beside `host` and `ui`, and
  `Complete` now reads it: a run whose words are missing writes no picture and exits 1. That is what keeps a
  wordless reference from being committed for T7 as if it were the screen. The line such a run prints names
  the glyphs it drew, the ones it is still waiting for and the pages that never reached the GPU, so the cause
  is in the failure itself and not only in the report beside it; the sentence moved out of the program and
  onto the report, beside the numbers it describes, which is what lets a test drive it.

**Evidence.** `pwsh -NoProfile -File scripts/check.ps1` GREEN in 232.3s (build, fast tests, guard scan). Slow
tests run here because this changes what the GPU draws: `Economicon.Quality.Tests` filtered to `SampleScreen`
34/34 (the two new ones among them), `SampleScene.Run.Tests` 50/50 and `SampleScene.Control.Tests` 9/9, which
are what say the moved thread left the scene sample as it was.

**Each acceptance item against the test that proves it.**

1. *The capture holds the text its widgets say.*
   `SampleScreenPicture_OfTheScreenAsItIsCaptured_HoldsTheInkOfItsHeadingButtonAndRows`
   (`tests/Economicon.Quality.Tests/SampleScreenTextTests.cs`) starts the program as a player's machine would,
   reads the picture it wrote and counts the pixels of the screen's own ink inside the heading's box, the step
   button's box and the lower half of the table's box, which holds its rows and not its header. The boxes come
   from the same packs laid out at the same size, not from numbers written down in the test, so a layout that
   moves moves them with it. *Turns red when the glyphs stop being carried:* shown by hand. With the glyph
   pass made a no-op and the two waits that notice it taken out - the run exactly as it was before this task -
   the test failed on all three boxes, each on its own line ("the heading's own box holds no text", the
   button's, the table's), and the report test failed on "the frame the picture came from handed the renderer
   no glyph at all". Both pass again with the probe reverted.
2. *The run reports none pending and no page waiting, and says so.*
   `SampleScreenProgram_AskedForAPicture_ReportsEveryGlyphItAskedForDrawnAndNoPageWaiting` reads `text` off
   the run's own line of JSON: glyphs drawn above nothing, none pending, no page waiting, and an atlas holding
   glyphs. That a run which cannot say that writes no picture is held by
   `Complete_OfARunWhoseGlyphsDidNotAllReachThePicture_IsFalse`
   (`tests/SampleScreen.Run.Tests/SampleScreenReportTests.cs`), three cases: no glyph drawn at all, glyphs
   still pending, a page still on its way. `ToJson_OfARunThatDrewTheScreen_CarriesWhatItsTextDrawingDid` holds
   the field itself.
3. *A warmed frame still allocates nothing.*
   `Frame_WhileTheTableScrollsSortsAndTakesChangedRows_AllocatesNothing` at the reduced size (960x540) now
   wakes a glyph thread in each measured frame, as a run's frame does, and still measures 0 bytes over 8
   frames after 16 warm-up ones. It also asserts the thread it woke really ran, so the zero is a zero over a
   frame that woke it and not over a wake that went nowhere.

**What was looked at, not only the tests.** The capture at 1920x1080, opened: the screen now reads its
heading, both buttons, both tab headers, the list's values, the table's four headers and every cell on show,
and both of the chart's axes - where before it was boxes and two coloured lines on a dark field. A served run
driven with the shipped client over the control API, which is the path a client and CI use:

| asked | answered |
|-------|----------|
| `world:screenshot` | a 1920x1080 picture, 32 frames timed, longest 86.7 ms |
| `host:stop` | `{"stopping":true}`, exit 0, nothing on the error stream |
| the run's own line | `"text":{"glyphsDrawn":701,"glyphsPending":0,"pagesWaitingForTheGpu":0,...}` |

Counting the ink in that screenshot by hand gave 244 pixels inside the heading, 266 inside the step button and
4,804 inside the table's rows, and 0 in a strip of background beside the chart - the same three places and the
same measure the test uses, from the served path rather than the capture one.

**Routine choices**, one line each:
- *One glyph thread file shared by both sample programs.* Chose to move the scene sample's thread to
  `samples/Shared/` and link it from both over writing a second one, because it is the same work for the same
  reason and the repo already shares program composition this way (`src/DrivenHost`); the scene sample's own
  50 and 9 tests say the move changed nothing there.
- *The text report is nested whole, not flattened into the run's own fields.* Chose the engine's writer over
  three fields of the sample's own, as `host` and `ui` already are, so a number the engine adds arrives here
  without the sample being edited.
- *A wordless capture is a failed run.* Chose to fail rather than write the picture, because T7 commits these
  pictures as per-system references and a wordless one would be committed as if it were the screen; the cost
  is that a machine that cannot carry glyphs now exits 1 where it used to exit 0 with a picture.
- *How a test says a pixel is the text's ink.* Chose "grey, opaque, at least three quarters of the way to the
  ink and no brighter than it" over an exact colour match, because the glyphs are antialiased: measured on a
  real capture, the exact ink colour appears 38 times in the whole picture and not once inside the heading or
  the button, while the chosen band finds 244, 266 and 4,240 pixels in the three boxes and 0 in background
  beside them. This is a test for ink being present, not a reference comparison: it neither is nor touches the
  exact-pixel comparison and tolerance T7 commits references against.
- *The test reads the widget boxes by laying the screen out itself.* Chose to open the same packs and lay the
  same screen out in the test over writing the boxes down or driving a second run for its tree, which is why
  `samples/SampleScreen.Run` now makes its internals visible to `Economicon.Quality.Tests` as it already does
  to its own two test projects.

**Notes for review the change added**, with the reason for each: none. The guard scan's list is unchanged from
T9's.

**Follow-ups noticed** (not tasks):
- `samples/SampleScreen.Run/SampleScreen.Run.csproj` still names `SampleScreen.Control.Tests` as a friend
  assembly and no such project exists: T9 put the screen's control tests in `Economicon.Quality.Tests`
  instead. Harmless, and one line to drop when something else touches that file.
- The atlas pages are never written out by this run (`atlasPages` is always empty). `TextDrawer.WritePages`
  exists and would let an agent look at what the atlas is holding when a glyph goes missing; nothing needs it
  yet.

## 2026-12-25, T7: one picture per size case, captured and compared per machine

**What changed.** The screen's capture could not be a reference: repeats of the same command gave different
pictures. The run drew on while the world went on ticking, so which state the chart and the table were showing
when the words settled was a matter of how busy the machine was - measured here, nine captures of
`--tick 120 --size 1920x1080` gave four different pictures, two of them with the three publications the screen
reads at different ticks (entries at 119 while the lines were at 120) and one taken at tick 123. A capture now
holds its simulation on the tick its line names, and the capture and comparison this goal needs are in CI.

- **The capture holds its tick and is let through the ticks one at a time** (`samples/SampleScreen.Run/SampleScreenRun.cs`).
  The clock the scene sample already captures with moved to `samples/Shared/CaptureClock.cs` and is linked by
  both programs, as `GlyphWorkThread` is. A capture gives the simulation that clock, so nothing runs past the
  target; the run then lets it through tick by tick, drawing frames until all three publications show that
  tick, because the chart's history is the publications a frame was handed and a frame is handed only the
  newest one waiting. A window and a served run have no clock and are untouched.
- **Every publication, not only the one the run waited on.** `EveryPublicationHasReached` holds the wait to
  the entries, the spread and the lines together; before, a frame could show one of them a tick behind the
  others and the picture was of no single tick.
- **`.github/sample-screen-capture.ps1`**: one named size case at one recorded specification, leaving the
  picture, the report the sample wrote beside it and both streams under `screen-<system>-<architecture>-<case>`.
  The four cases are the goal's own: `fullhd` (1920x1080, scale 1/1), `quadhd` (2560x1440, 4/3), `ultrahd`
  (3840x2160, 2/1) and `playerscaled` (1920x1080 at a player scale of 1.25, 5/4). The scales are the case's
  and no argument moves them.
- **`.github/sample-screen-comparison.ps1`**: `econ compare-pictures` against this machine's own reference,
  found from the system and the architecture the script reads itself. **The rule and the tolerance are the
  scene sample's: `exact-pixels`, tolerance 0 per channel, neither widened nor raised for this screen**
  (`SampleScreenComparison_OfACaseMatchingItsReference_Holds_AndKeepsTheReportBesideTheCapture` asserts both
  fields). No argument names a machine, and the tests prove a second machine's and a second case's reference
  sitting beside it are not read.
- **CI**: four capture steps, four comparison steps and four uploads on each machine whose references are
  committed, each bound, each run whatever the step before it did, none with a pipe.

**Evidence.** `pwsh -NoProfile -File scripts/check.ps1` GREEN in 139.1s. New tests: `SampleScreenPictureTests`
2, `SampleScreenCaptureTests` 20, `SampleScreenComparisonTests` 13, `SampleScreenCaptureStepsTests` 17.
`SampleScene.Run.Tests` 50/50 after the clock moved, and `SampleScreen.Run.Tests` 96/96.

**What was looked at, not only the tests.** The four captures opened. The full-HD one now reads its heading,
both buttons, both tab headers, the list, the table's four headers and rows, and a chart with both series
drawn as a 120-point history over labelled axes - where a capture taken before this task showed a chart of two
line segments or of whatever history the frames had happened to catch. The player-scaled one is the reflow A5
records: right down the left and top, cut off on the right and at the bottom, with the chart off the picture.

### Decision: how a capture of this screen is made the same picture every time (T7, 2026-12-25)
**Options:** (a) hold the simulation on the tick asked for with the clock the scene sample captures with, and
let it through the ticks one at a time so the screen is handed every publication; (b) hold it on the tick and
let the run free-run to it, which is what the scene sample does; (c) pause the simulation and step it with
`DrivenTicks`, the mechanism the control API drives a run by.
**Sources:** measured here, on this PC, with the program this checkout built. Nine captures of one
specification before the change: four distinct pictures (sha256 `0cce79f0`, `e77b29a6`, `51d8c0b7`, `d6c9794c`
and two more), differing in the line segments the chart drew (204, 208, 214, 236, 240) and in the publication
ticks the report showed (119/120/120, 120/120/120, 123/123/123). With (b): six captures, one picture, but the
chart held 2 line segments instead of 240 - the 120 publications were coalesced into the handful of frames
that happened to be drawn while each arrived. With (a): six captures of each of the four cases, one picture
each, chart at 240 segments. (c) was not built: `Thread.Sleep` is banned in this project (RS0030, "Never
sleep; wait on a real condition"), and stepping would have needed a paused simulation whose first boundary is
itself a race unless a clock holds it there, so (c) is (a) with a second mechanism on top.
**Chosen:** (a). It is the only one of the three that both repeats exactly and draws the screen the goal
describes - a chart of a published history rather than of the few points a fast machine caught. It costs the
capture the tick's own schedule: the run waits out the simulation's interval at each of the 120 ticks, which
is about six seconds of the wall time measured below and is why a capture's cost barely follows its size.

**Measured capture times on this PC** (Windows 11, RTX 3090, Direct3D 12, Release build, two runs each, wall
time of the whole process):

| case | picture | wall | frames | bytes |
|------|---------|------|--------|-------|
| `fullhd` | 1920x1080 at 1/1 | 13.2s, 9.1s | 21,331 / 25,863 | 87,282 |
| `quadhd` | 2560x1440 at 4/3 | 10.4s, 8.0s | 30,731 / 33,302 | 105,677 |
| `ultrahd` | 3840x2160 at 2/1 | 11.1s, 11.6s | 31,245 / 12,735 | 151,429 |
| `playerscaled` | 1920x1080 at 5/4 | 12.2s, 7.8s | 29,436 / 21,033 | 65,163 |

The four sha256 values this machine's captures gave, which are the references to commit for windows-x64:
`0cce79f0d0a2db3f5dcd4a4967ef6b703b54044fb4287c2b3247153b3c09a64d` (fullhd, 87,282 bytes),
`717fb13db52c65607b8b48b45ac02d9277ee5f9fb1c7ac2738836255224f25ba` (quadhd, 105,677),
`20a29bd62249dcf4cbb1bbbc601369bb28527b3131a18da9c8f219b3bd1cc4c5` (ultrahd, 151,429),
`9a78b9cdc9274ee90115d3ef49377a146fea47305dbc649be7165c90eeec9245` (playerscaled, 65,163),
all at revision `1285122a`.

**Routine choices**, one line each:
- *The cases are named `fullhd`, `quadhd`, `ultrahd` and `playerscaled`.* Chose one word each over `1080p`
  and the like, because the name is a single token in every file name and the comparison reads the case back
  out of it by its last dash.
- *The capture checks the reported scale and not the two scales apart.* Chose the one field the report
  already writes (`"scale":"5/4"`), because it is the product of the two and is what tells the full-HD case
  from the player-scaled one, which are the same number of pixels.
- *A capture is red when its frame was still waiting for a glyph or an atlas page.* Chose to say so in the
  helper as well as in the program, because the helper's message names the numbers and T11's exit code alone
  does not.
- *The screen's helpers are their own files beside the scene's.* Chose two more scripts over parameterising
  `sample-capture.ps1`, because the two programs take different command lines and write different reports;
  what they do share - the naming, the stream keeping, the stale-file removal - is twenty lines of each.

**Notes for review the change added**, with the reason for each:
- `.github/sample-screen-capture.ps1`, `.github/sample-screen-comparison.ps1` and `.github/workflows/ci.yml`:
  the capture, the comparison and the twelve CI steps this task's second and fourth acceptance items ask for.

**Blocked, and on what.** Three of the five acceptance items need a check run on this branch, which an
unattended session cannot start: `main` runs a branch in full only on its pull request, and a run by hand is
the owner's (`.github/workflows/ci.yml`, and the same note in work/m4-sample-ci/progress.md, where T7's runs
were started by the orchestrator). What waits:
1. **The references.** A reference per system is committed only once each system has drawn the screen and
   printed its own sha256, the way the scene sample's six were. This machine's four are measured above; the
   Linux and macOS ones are whatever their runners print.
2. **The capture times under software rendering**, which the first acceptance item asks the choice of which
   cases are drawn at full resolution to be recorded against. Nothing here can measure them: this PC has a
   graphics card and the hosted runners do not. On the numbers above the cost of a capture is mostly the 120
   ticks' own schedule and not the drawing, so all four cases are expected to hold at full resolution inside
   the 15-minute step bound; that is an expectation until a runner has drawn them.
3. **The deliberate move of one widget**, which has to be red against committed references, so it comes after
   them, on a throwaway branch of its own.

Parked as Q1 so the owner can say how the runs are started.

**Follow-ups noticed** (not tasks):
- `CaptureClockTests` stays in `tests/SampleScene.Run.Tests` though the clock is now linked by both sample
  programs. It tests the file, not the scene, and would sit as well under a test project of the shared files'
  own; nothing needs one yet.
- A capture's frames are mostly spent redrawing one screen while the simulation waits out its tick interval
  (21,000 frames for 120 ticks here). Nothing is wrong with it on a machine with a graphics card, and on a
  software renderer the loop draws far fewer; a capture that waited on the publication rather than on frames
  would cost a hosted runner less.
- `CaptureClockTests.GetTimestamp_OnceTheRunIsHandedBackToRealTime_FollowsTheRealClock` failed once in this
  session's first gate run (measured 100.2 ms against a 50 ms sleep allowed +/- 50 ms) while other programs
  held 75% of this PC, and passed on its own immediately after. It is a wall-clock test with no room for a
  busy machine, which the workflow doc rules out; widening it is not this task's to do.

## 2026-12-25: main merged in, and the four pictures did not move

`origin/main` at `a5da2b55` is merged (`8854915d`). What the five conflicts came to:

- **`SampleSceneRun.cs`**: main's composition (crash guard, crash on purpose, sound, `TheClockFor`) over this
  branch's shared files. Main's `SceneLoadingThread` and this branch's `GlyphWorkThread` are the same class, so
  only `samples/Shared/GlyphWorkThread.cs` stays. `TheClockFor` gives a controlled run the clock too, so it
  still stops at its named tick.
- **`PublicAPI.Unshipped.txt`** of the UI: main's file with this branch's 25 lines added and its two replaced
  `UiFrameReport` lines gone; the analyzer accepts it as it is.
- **The two gate filters and `PresentationArchitectureTests`**: both sides' entries.

The sample screen's program needed nothing new: its pack holds no sound, bus or crash report, so it registers
no audio def type.

**The four captures match** the sha256 values listed under T7 above, all four cases, taken twice each at
`f9b0d216` with `.github/sample-screen-capture.ps1` and a Release build on the same PC.

- *`CaptureClockTests.GetTimestamp_OnceTheRunIsHandedBackToRealTime_FollowsTheRealClock` was rewritten*
  (`f9b0d216`), because a busy PC could fail it (the follow-up noted under T7). Each reading is now bracketed by
  two of the real clock. Seen red with the clock standing still (0 ms), still stepping (1 s) and running a
  tenth too fast (57 ms against at most 53.6 ms).

**Evidence.** Release, slow tests included: the quality project's sample and crash tests 190/190,
`SampleScene.Control.Tests` 9/9, `SampleScene.Run.Tests` 63/63, `SampleScreen.Run.Tests` 96/96.

## 2026-12-25 - Orchestrator: the hosted pictures for T7

Run 51755783928 (by hand, revision 7360e7b9) drew the four cases on Windows x64 and Linux x64. The two systems' pictures
are the same bytes: fullhd `61d61788...` (87,291 bytes), quadhd `e312d8dd...` (105,647), ultrahd `55e49882...` (151,365),
playerscaled `8e51e188...` (65,164). They differ from this PC's four, which has a graphics card, so the references to
commit are the hosted ones. The pictures, frame reports and streams are in `tmp/ci-51755783928/`, one folder per
artifact, already downloaded; the capture times are in the reports and in the run's log.

- **Commit the Windows and Linux references with their provenance now.** The Mac's picture comes from the same run once a
  Mac is free; the orchestrator puts it beside the others. Until then T7 stays open with only that left.
- **For the deliberate move**, push a throwaway branch `try/m5-sample-screen-moved` holding it and say so in questions.md;
  the orchestrator starts the run and records its number here.
- **The order of the tasks stays as planned.** While only the Mac's picture is missing, set T7's `blocked_by` to say so; the
  orchestrator clears it when the picture is here.

## 2026-12-25 - T7: the Windows and Linux reference pictures are stored and proved

**What changed.** `.github/sample-screen-references/` now holds eight files per machine's worth of evidence:
the four size cases of `windows-x64` and of `linux-x64`, each picture beside a `.provenance.json` recording
the system, the architecture, the card and backend that drew it, the 40-character revision, the capture
helper and its exact arguments, the size, the two scales and the scale they multiply to, the tick and the
publication tick, the sha256 and the byte count, how the file was obtained and why it is the reference. The
pictures are run 51755783928's own uploaded artifacts at revision `7360e7b9`, which the orchestrator
downloaded into `tmp/ci-51755783928/`.

`tests/Economicon.Quality.Tests/SampleScreenReferenceTests.cs` (5 tests, `Slow`) holds that folder to:

- every committed machine has a picture for **all four** cases (a machine with three has a comparison step
  with nothing to compare against);
- each picture is the pixel size its case is captured at;
- each provenance answers for the file beside it - the sha256 and byte count are recomputed, the machine in
  the file name must be the machine the provenance names, the case must match, and the capture arguments must
  be exactly what `.github/sample-screen-capture.ps1` passes for that case;
- the folder holds nothing but those pictures and their provenance;
- no reference is committed for a machine `ci-machines.ps1` does not capture on.

**Evidence.** `pwsh -NoProfile -File scripts/check.ps1` GREEN in 97.6s. The new slow tests run on their own:
`SampleScreenReferenceTests` 5/5 (red first with 5 failures, on a references folder that did not exist).

**What was looked at, not only the tests.** The four Windows captures from the run were put in a folder and
compared with the committed references through the real helper,
`.github/sample-screen-comparison.ps1 -Case <case> -Captures tmp/screen-verify`: all four printed `Same`,
`rule: exact-pixels, tolerance 0 per channel`, `0 of N pixels differ, largest channel difference 0`, exit 0,
against the reference the script found for this machine by itself - 2,073,600 pixels for `fullhd` and
`playerscaled`, 3,686,400 for `quadhd`, 8,294,400 for `ultrahd`. The full-HD reference was opened: heading,
both buttons, both tab headers, the list, the table's four headers and rows, and the chart's two series over
labelled axes, which is the screen goal.md describes.

**The two hosted machines drew the same bytes on different backends.** `windows-latest` drew on Direct3D 12's
Microsoft Basic Render Driver (WARP) and `ubuntu-latest` on Vulkan's llvmpipe (LLVM 22.1.2), and the two
machines' pictures are byte-identical in all four cases (`61d61788` fullhd / 87,291 bytes, `e312d8dd` quadhd /
105,647, `55e49882` ultrahd / 151,365, `8e51e188` playerscaled / 65,164). Two unrelated software rasterizers
agreeing to the byte is evidence these pixels are the screen's and not one backend's rounding. They are not
this PC's pictures: an RTX 3090 on Direct3D 12 draws `0cce79f0` for `fullhd`, confirmed again in this session
at `cb0e719a`.

### Which size cases are drawn at full resolution in CI, and why (T7, 2026-12-25)
**All four, at their full pixel size: 1920x1080, 2560x1440, 3840x2160 and 1920x1080 at a player scale of
1.25. None is reduced.**

The cost of a capture is the simulation's own 120-tick schedule, not the drawing. Measured on the hosted
runners, which have no graphics card: the capture step's own wall time, taken from the step boundaries in the
log of run 51755783928, beside the frames each capture drew and what its last frame cost (frame report):

| case | pixels | step, WARP / llvmpipe | frames drawn | last frame |
|------|--------|-----------------------|--------------|------------|
| `fullhd` | 1920x1080 | 8.1 s / 11.3 s | 666 / 748 | 9.53 ms / 7.06 ms |
| `quadhd` | 2560x1440 | 8.0 s / 9.5 s | 382 / 478 | 24.36 ms / 12.29 ms |
| `ultrahd` | 3840x2160 | 9.8 s / 8.4 s | 224 / 241 | 37.16 ms / 27.69 ms |
| `playerscaled` | 1920x1080 | 8.3 s / 8.7 s | 533 / 753 | 12.66 ms / 7.34 ms |

Four times the pixels costs a capture nothing: a frame at ultra HD costs about four times a frame at full HD
under software rendering, and the capture simply draws about four times fewer of them in the same span, so
every case takes between 8 and 11.3 seconds. The 15-minute step bound and the helper's own 600-second stop
are two orders of magnitude away from the largest case, and dropping ultra HD to a smaller picture would save
nothing while losing the only case that proves the screen lays out at a 2/1 scale.

**The comparison and its tolerance are the scene sample's, unchanged.** `exact-pixels`, tolerance 0 per
channel, as every line of output above shows. Nothing in this task widened a rule or raised a tolerance.

### The deliberate move, pushed as its own branch (T7, 2026-12-25)
`try/m5-sample-screen-moved` (`fbe78f1c`, pushed) is this branch plus one four-pixel move and nothing else:
`samplescreen:lines` is 436 logical pixels wide instead of 440. The layout golden records what that moves -
the list's own box, and the table and the chart four pixels left with it (`samplescreen:lines 0,184 436x896`,
`samplescreen:entries 436,184`, `samplescreen:spread 1476,184`) - so the gate is green on that branch and the
capture steps actually run. No reference picture and no tolerance is touched. (The branch's commit message
says the move shifts the list's edge alone; the golden above is the accurate account.)

Proved here before pushing, on this PC at Release: the unmoved capture is `0cce79f0...` of 87,282 bytes and
the moved one `5f3de8b0d882d44aa48a33802c603a0f6d6ef29ce8606f863bfdf74ddd39f3d6` of 87,507 bytes, and the real
comparison helper held the second against the first and printed `PixelsDiffer`, `rule: exact-pixels, tolerance
0 per channel`, `88715 of 2073600 pixels differ, largest channel difference 190`, wrote the difference picture
and the report beside the capture, and exited 1. A four-pixel move is red by 88,715 pixels; the branch now
needs the same on the three hosted machines, which is a run the orchestrator starts.

**Routine choices**, one line each:
- *The provenance carries a `case` field and the helper's argument line.* Chose writing the specification out
  over referring to the helper, because a reference taken at another size or scale is then a failing test and
  not a picture nobody can date.
- *The reference tests are `Slow`.* Chose it because one of the five starts pwsh to read the machines that
  capture, the same reason `SampleReferenceTests` is slow.

**Notes for review the change added**, with the reason for each:
- `.github/sample-screen-references/*` (16 files): the reference pictures and provenance this task's third
  acceptance item asks for. The scan calls anything under `.github` a CI change.

**The Mac drew its four after all, later in the same run.** The macOS job was refused a runner on its first
attempt ("The job was not acquired by Runner of type hosted even after multiple attempts") and ran at the
second, as job 160007795569 of run 51755783928, at the same revision `7360e7b9`. It captured all four cases
on Metal and uploaded them as `screen-macos-arm64-<case>`. Its pictures are its own, not the two software
renderers': the log prints `cd99d8748c1ea7659477586d9e6dd9fc7d75b8bcc61d539a91edfd6a347d17c2` of 87,439 bytes
(fullhd), `bac3fa79846a95a7e9130b3cbd46ebf3ee19b13e60c93b1e197f5d4be3055498` of 105,743 (quadhd),
`3d6a4e09a9c29e20141e689e9efb40ba34067d158ead0e28b12ccf2d6788face` of 151,704 (ultrahd) and
`9fec03ffbcbe45e25b158316fcd05728f27e01e6603030d2f7ea2852971df938` of 65,260 (playerscaled). A real graphics
card draws this screen differently from WARP and llvmpipe, which is exactly why a reference is per system.
Its capture steps took 17.4, 16.7, 16.3 and 16.9 seconds - again flat across four times the pixels.

**A machine with no reference is a red step, not a quiet pass**, which that job also showed: all four of its
comparison steps failed with `The reference picture '.../screen-macos-arm64-fullhd.png' is not there.` and a
nonzero exit, because the references in this entry were committed after that run started.

**Blocked, and on what.** Only on getting the Mac's four files here: `gh run download` is outside the set of
commands a session may use, so the orchestrator or the owner has to download
`screen-macos-arm64-{fullhd,quadhd,ultrahd,playerscaled}` from run 51755783928 the way the Windows and Linux
artifacts were downloaded into `tmp/ci-51755783928/`. A session cannot rebuild those bytes: unlike the m4
scene references, whose hosted pictures a local capture reproduced byte for byte, the Mac's are a real GPU's
and no machine here draws them. What waits on them:
1. **The four `macos-arm64` references and their provenance**, whose sha256 and byte counts are already
   known from the log above, so the download can be checked against them.
2. **The coverage test**, `every machine that captures has four committed references`, which is the strict
   form of the first test above and is red until the Mac's four are in. The weaker direction is already
   tested (no reference for a machine that does not capture), and a machine with no reference at all is a red
   comparison step in CI, never a quiet pass.
3. **The deliberate-move run** on `try/m5-sample-screen-moved`, which can only be red on three machines once
   all three have references.

**Follow-ups noticed** (not tasks):
- A capture's own elapsed time is in the workflow log's step boundaries and not in the frame report it writes.
  A capture that printed its elapsed time would put that number in the artifact instead of only in the log,
  which is kept for ninety days.

## 2026-12-25 - Orchestrator: the Mac's pictures are here

All four `screen-macos-arm64-<case>` artifacts of run 51755783928 are in `tmp/ci-51755783928/`, and their sha256 are the four
in the entry above. Next for T7: commit them with their provenance and the strict coverage test, then merge this branch
into `try/m5-sample-screen-moved` and push it. **A run starts by itself on each new head of that branch** (the
orchestrator watches it) and takes 30 to 60 minutes, so do not wait for it in a session: say in `blocked_by` that T7 waits
on that run only.

## 2026-12-25 - T7: the Mac's four references are committed, and the move waits on a dispatched run

**What changed.** The four `macos-arm64` reference pictures from run 51755783928 are committed with their
provenance, and the coverage test is now the strict one.

- `screen-macos-arm64-{fullhd,quadhd,ultrahd,playerscaled}.png`, taken from that run's own uploaded
  artifacts in `tmp/ci-51755783928/`. Their sha256 are the four the run's log printed, recomputed here:
  `cd99d874` / 87,439 bytes, `bac3fa79` / 105,743, `3d6a4e09` / 151,704, `9fec03ff` / 65,260.
- A provenance beside each, in the same shape as the other eight: the system, the architecture, the case, the
  backend (`metal`) and the card (the Apple Paravirtual device, the macos-latest runner's virtualised Apple
  GPU, the only one of the three runners that is a real card and not a software rasterizer), the revision
  `7360e7b9`, the capture arguments written out, the sha256 and the byte count. Each says it came from job
  160007795569, the second attempt at that job after the first was refused a hosted runner.
- `SampleScreenReferences_AreCommittedForEveryCase_OfEveryMachineTheCheckCapturesOn` (was
  `...OfEveryMachineTheyCover`) reads its machines from `CiMachines.TrailsThatCaptureAsync()` instead of from
  the folder. The old form could only catch a machine missing *some* of its four; the new one catches a
  machine missing all four, which is exactly the hole the Mac sat in.

**Evidence.** Red first, for that reason alone: `macos-arm64 ... Missing (4): < "fullhd", "quadhd",
"ultrahd", "playerscaled" >`. Green after the pictures went in: `SampleScreenReferenceTests` 5/5.
`pwsh -NoProfile -File scripts/check.ps1` GREEN in 77.0s.

**What was looked at, not only the tests.** The Mac's full-HD reference was opened: heading, both buttons,
both tab headers, the list, the table's four headers and rows, and the chart's two series over labelled axes
- the same screen the Windows and Linux references show. Then the real comparator was pointed at the Windows
and the Mac full-HD references: `exact-pixels`, tolerance 0, `11984 of 2073600 pixels differ, largest channel
difference 1`, verdict `PixelsDiffer`. A real GPU and the two software rasterizers agree on this screen to within one
channel step on half a percent of the pixels, and at tolerance 0 that is still a different picture. That is
the whole case for a reference per system, measured rather than asserted.

**Why a per-system reference and not one shared picture.** The alternative to three references is one
reference and a tolerance wide enough to absorb the Mac's one-step difference. That would be raising the
scene sample's exact-pixel rule, which this task's first acceptance item forbids and which only the owner may
do; and a tolerance of 1 per channel over 1 in 170 pixels is wide enough to hide a real one-pixel shift in a
hairline or a glyph edge. Three committed pictures cost 410 KB and hide nothing.

**The deliberate-move branch is pushed, and the run has to be dispatched by hand.**
`try/m5-sample-screen-moved` is now `60f9e879`, this branch merged into `fbe78f1c` (the four-pixel move)
with no conflict; the move survives the merge, the layout golden still reads `samplescreen:lines 0,184
436x896`, and all twelve references are in that tree.

**Correcting the note in the entry above: no run starts by itself on that branch.** `.github/workflows/ci.yml`
line 7 triggers on `push` only for `main`, plus `pull_request`, `schedule` and `workflow_dispatch`, and that
branch has no pull request. `gh run list --branch try/m5-sample-screen-moved` is empty after the push, which
confirms it. The Mac is a further reason: `.github/ci-machines.ps1:45` adds `macos-latest` only for
`schedule` and `workflow_dispatch`, so a pull request on that branch would still check two machines, not
three. Run 51755783928, the one that drew every reference, was itself a `workflow_dispatch`.

So the last acceptance item needs a `workflow_dispatch` of `check` on `try/m5-sample-screen-moved` at
`60f9e879`, which a session may not start: `gh workflow run` is outside the read-and-create-PR set. Expected
of it: twelve capture steps, and all twelve comparison steps red, each with the moved picture against its own
machine's committed reference, exit 1 and a difference picture uploaded. On this PC the same move was already
measured red by 88,715 pixels, largest channel difference 190 (entry above).

**Everything else T7 asks for is in and proved.** What is left is that one recorded run.

**Notes for review the change added**, with the reason for each:
- `.github/sample-screen-references/screen-macos-arm64-*` (8 files): the macos-arm64 half of the third
  acceptance item's reference-per-system-per-case. The scan calls anything under `.github` a CI change.
- `SampleScreenReferences_AreCommittedForEveryCase_OfEveryMachineTheyCover` renamed: it now reads the
  machines that capture rather than the machines the folder covers, so its old name was wrong. Same test,
  strictly stronger.

**Follow-ups noticed** (not tasks):
- The references folder is 410 KB of PNG over twelve files and grows with every machine and case. Nothing
  needs doing at this size; worth remembering before a fifth case or a fourth capturing machine.

## 2026-12-25 - Orchestrator: the moved widget is red on all three systems

Run 51765688128 of `try/m5-sample-screen-moved` at 60f9e879, started by hand. All four comparison steps failed with `PixelsDiffer`
(exact pixels, tolerance 0, largest channel difference 190) and exit code 1 on each system, and every other capture step passed:

| Case | Windows x64 | Linux x64 | macOS ARM64 | of |
|---|---|---|---|---|
| fullhd | 88,733 | 88,733 | 88,868 | 2,073,600 |
| quadhd | 119,232 | 119,232 | 119,315 | 3,686,400 |
| ultrahd | 206,986 | 206,986 | 206,986 | 8,294,400 |
| playerscaled | 51,495 | 51,495 | 51,501 | 2,073,600 |

That is T7's last acceptance item. **The Mac's gate was red as well, and one of the two reasons is this goal's:**
`Run_WithAScreenNameNoPackPublishes_NamesItAndTheOnesTheyDo_AndWritesNoPicture` expected exit 1 and got 3, "SDL could not create a
GPU device: No supported SDL_GPU backend found!", in the gate step, although the capture steps draw on Metal. See how the other tests
that need a device behave in that step. A screen no pack publishes can be refused before a device is made; prefer that to
skipping the test. Fix it first. The other reason, `Ready_OverATrackFarLongerThanItsRing_...` (1.50 MB held against 1.05 MB), is the
audio library's and the orchestrator takes it: do not touch it.

**Then merge `origin/main`**, which gained the developer tools and the new speed scenes since this branch last did.

## 2026-12-25 - T7: the screen's own red test on the Mac is fixed, and main is merged

**What changed.** Two things, each its own commit.

**1. A screen no pack publishes is refused before a device is made** (`327d1821`). The macOS gate's one
failure that belongs to this goal: `Run_WithAScreenNameNoPackPublishes_NamesItAndTheOnesTheyDo_AndWritesNoPicture`
expected exit 1 and got 3 with "SDL could not create a GPU device: No supported SDL_GPU backend found!"
(run 51765688128, the macOS gate step). A test holds no main thread, and macOS makes a Metal device only
there, so the run reported rendering as what failed and never reached the mistake in its own command line.
`SampleScreenRun.Draw` now calls `TheScreenAsked` straight after `TheScreensOf`, before `TheHost`, and
`TheViewOf` takes the resolved ID rather than resolving it itself. The order is the one
`RefuseADestinationItCannotWrite` already set: what the run can tell is wrong before it spends a device, a
world and seconds is refused there.

- Red first, in `SampleScreenWithoutSdlTests`, whose fixture makes SDL unloadable for the whole process:
  `Run_WithAScreenNameNoPackPublishes_SaysSoWhereNoDeviceCanBeMade` asserted exit 1 and got 3 with the same
  rendering message the Mac printed. That fixture is the one place in the repo where a machine that can make
  no device is reproduced, which is exactly the Mac's condition in a test.
- Green after the move: `SampleScreenWithoutSdlTests` and `SampleScreenFailureTests` 11/11,
  `SampleScreen.Run.Tests` 97/97 in 628 ms. With the device gone from the screen-name test, **no test in that
  assembly reaches a GPU at all**, which is what the fixture's own remark has always required of it.
- `Draw` was already at the analyzer's 50-line limit, so the refusal cost two lines elsewhere:
  `RefuseADestinationItCannotWrite` now takes the capture path as it is, `string?`, and returns where a run
  asked for no picture, instead of the caller testing that in a four-line `if`. Same two refusals, one idea.

**Looked at, not only the tests.** The real program, Release, from the command line: `--screen
samplescreen:nowhere` exits 1, prints `No pack beside the sample publishes a screen of ID
'samplescreen:nowhere'. Published: samplescreen:main.` on standard error, prints nothing on standard output
and writes no picture; the ordinary run beside it still exits 0, draws 16 widgets and 689 glyphs on
direct3d12 and writes its 71 KB picture.

**2. `origin/main` is merged** (`45b4f915`), 162 commits: the development tools, the console, the held scenes
and the new speed scenes. Six conflicts, each resolved to keep both sides:

- `.github/gate-rest.slnf`, `src/Economicon.UI/PublicAPI.Unshipped.txt`,
  `tests/Economicon.Quality.Tests/PresentationArchitectureTests.cs`: both sides only added, so both
  additions are in.
- `src/Economicon.Cli/ServedScreen.cs`: main renamed `ServedMethod` to `ConsoleEntry` and `ServedArgument` to
  `ConsoleArgument` while this branch added `ui:navigate` (T9). The navigation method and its `action`
  argument are now `ConsoleEntry` and `ConsoleArgument`, and `Methods` lists all seven.
- `src/DrivenHost/ScreenArguments.cs`: main removed `ControlMethod` from `Economicon.Session`; nothing in the
  file reaches that namespace any more, so the `using` goes with it.
- `samples/SampleScene.Run/SampleSceneRun.cs`: this branch renamed `SceneLoadingThread` to `GlyphWorkThread`
  and moved it to `samples/Shared/` (both samples link it); main added uses of the old name inside its new
  `ECONOMICON_DEVELOPMENT_TOOLS` arms and in `DevelopmentToolsOverTheScene.cs`. Every use is the new name, and
  that file now has the `Economicon.Samples` using the moved type needs.
- `tests/SampleScene.Run.WithoutTheTools.Tests` is new on main and compiles the scene sample's sources by
  glob; `CaptureClock.cs` and `GlyphWorkThread.cs` are no longer in that folder, so the project links them
  from `samples/Shared/` exactly as `SampleScene.Run.csproj` does. Without that the release build of the
  scene sample does not compile.
- The merged `SampleSceneRun.Draw` was one line over the 50-line limit, both sides having added to it. The
  two-line comment over the crash guard's `WhatThisRunIs` is one line now, saying the same thing.

**The merge moved no pixel of this screen.** A full-HD capture on this PC after the merge is
`0cce79f0d0a2db3f5dcd4a4967ef6b703b54044fb4287c2b3247153b3c09a64d` of 87,282 bytes: the same picture, byte
for byte, as the capture recorded here before the merge. Held against the committed windows-x64 reference it
reads `PixelsDiffer`, `1368 of 2073600 pixels differ, largest channel difference 1` - this PC's RTX 3090
against the runner's WARP, the same one-channel disagreement already measured between the Mac and the two
software rasterizers, and the reason a reference is per system. CI holds each machine's capture against its
own machine's reference, never against this PC's.

**Evidence.** `pwsh -NoProfile -File scripts/check.ps1` GREEN in 156.9s before the merge and GREEN in 160.2s
after it. `dotnet build Economicon.slnx` clean.

**T7 is done.** All five acceptance items are met and recorded: the cases and capture times (entry of
2026-12-25 above), the capture helper and its refusals, twelve references with provenance across three
machines, CI running every capture and comparison on all three with a test over the workflow, and the
deliberate move red on all three (run 51765688128, 51,495 to 206,986 pixels per case, exit 1 everywhere).

**What a later session should know.** The fix above has not yet been seen green on the Mac itself: a pull
request's run has no macOS job (`.github/ci-machines.ps1:45` adds it for `schedule` and `workflow_dispatch`
only), so confirming it needs a dispatched run, which a session may not start. The test now creates no device
on any machine, so there is nothing machine-specific left in it. The other macOS failures in run 51765688128
are the audio library's and are not this goal's.

**Notes for review this change added**, with the reason for each:
- `.github/gate-rest.slnf`, `.github/gate-cli.slnf`, `.github/gate-values.slnf`, `.github/macos-gate.slnf`,
  `.github/workflows/nightly.yml`: main's own changes arriving through the merge, plus the one conflict
  resolution above that keeps both sides' test projects in the rest gate.
- `src/Economicon.UI/PublicAPI.Unshipped.txt` and the samples' API files: main's additions beside this
  branch's, kept whole.
- `benchmarks/baselines.jsonl`: main's, through the merge; nothing here re-recorded a baseline.

**Follow-ups noticed** (not tasks):
- `SampleScreenFailureTests` and `SampleScreenWithoutSdlTests` now both cover the unpublished screen name,
  from the two sides of the same refusal: with a device available and with none. Worth keeping as two; a
  later reader may think one redundant.

## 2026-12-25 - T8: a data-only mod restyles and extends the screen, and CI draws it as a fifth case

**What changed.** The sample screen can now be restyled, moved and extended by a pack that carries no code,
and the modded screen is captured and compared in CI beside the four base cases.

- *The base pack declares a theme* (`samples/SampleScreenPack/pack/defs/look.json`): `samplescreen:plain`
  plus one `engine:ui-style` per widget kind on the screen. Every value is the engine's own `NeutralLook`
  value written out, so the picture is unchanged and the twelve committed references stay valid; before the
  theme the colours came from code, where a mod cannot reach them. `ScreenView` now takes a `ResolvedTheme`
  and restyles the tree on every open.
- *A press opens the screen its widget names* (A8): `engine:widget` gained an `opens` field, the screen load
  reports a name no pack of the load declares with the pack, file and line, `WidgetTree.ScreenOpenedBy`
  answers which screen a press on a widget opens, and the sample's `ScreenView.Click` opens it.
  `ScreenLibrary.Load.cs` passed the 400-line limit, so its two "not there" reporters moved to the new
  partial `ScreenLibrary.Names.cs`.
- *The mod* (`samples/SampleScreenModPack`, `id: samplescreen.mod`, `dependencies: ["samplescreen"]`,
  `carriesCode: false`): patches seven styles one field per line, moves `samplescreen:hold` out of the
  toolbar into the notes tab, adds a list of its own bound to the published lines and a button that opens
  `samplescreen.mod:notes`, a screen the mod declares with three widgets of its own, and ships its own `.ttf`
  at the base pack's font path so the whole screen is laid out in another face (A9).
- *The run loads it on request*: `--variant base|modded` (`SampleScreenArguments`), the packs and load order
  from the new `SampleScreenPacks`, and the report says which variant it drew.
- *CI*: a fifth `modded` case in `.github/sample-screen-capture.ps1` (drawn at the full-HD specification, so
  the mod is the whole difference between the two pictures), its capture, comparison and upload steps in
  `ci.yml`, and the helper now refuses a run whose report names another variant.

**Evidence.**
- `scripts/check.ps1` GREEN after each of the five commits; the last, `GREEN in 161.2s`
  (`[ok] build`, `[ok] tests (fast)`, `[ok] guard scan`).
- The theme is pixel-neutral, measured not assumed: the full-HD capture before and after the theme was
  `sha256 0cce79f0d0a2db3f5dcd4a4967ef6b703b54044fb4287c2b3247153b3c09a64d of 87282 bytes` both times.
- New tests: `ScreenOpenedByAPressTests` (5, the engine piece, including the load fault with its line),
  `SampleScreenLookTests` (12, every widget's resolved colour held to the neutral value, so a careless base
  colour edit that would invalidate the references is red), `SampleScreenModPackTests` (10, the moved
  widget's new parent, the mod's list showing the published lines, the `opens` field in the tree, a click on
  the mod's button by ID opening the mod's screen, four patched colours, the font coming from the mod's pack
  at the base pack's path, and the heading laying out to another width), `SampleScreenModPackValidateTests`
  (10, the content tool over both packs and over the mod alone).
- **A change to the mod's colours turns the modded comparison red and leaves the base one green**, measured
  here with the real comparator. One mod style colour moved by one step (`#4b6b32` to `#4b6b33`) and both
  cases recaptured with the capture helper: `compare-pictures` on the modded pair is `exact-pixels`,
  tolerance 0, `50516 of 2073600 pixels differ, largest channel difference 1`, verdict `PixelsDiffer`, exit
  1; on the base pair, `0 pixels differ`, verdict `Same`, exit 0. The base picture's sha256 was identical
  across the change (`0cce79f0...`), the modded picture's was not (`31324968...` to `9ddd9667...`).

**What was looked at, not only the tests.** The real program was run as the modded variant
(`--variant modded --capture --tick 10`): the report says `"packs":["samplescreen","samplescreen.mod"]`,
`"variant":"modded"`, `"widgets":18`, and the picture shows the mod's green buttons and table, the yellow
heading, the red chart grid, the heavier face, the moved button gone from the toolbar and the mod's own
button in its place. `econ content validate` was run by hand over both packs (exit 0, packs in load order)
and over the mod alone (exit 1, `ordering samplescreen.mod/pack.json:13:20: missing-dependency`), and
`econ content def` names each patched field against the mod's own file and line
(`surface text #4b6b32 at samplescreen.mod defs/changes.json:22`).

**The three modded reference pictures wait on a run, as T7's did.** A reference can only be a runner's own
uploaded artifact, and the capture step that draws it is in this commit, so the pictures cannot exist before
a run of this branch. The next run draws and uploads `screen-<machine>-modded.png` on all three machines; its
three modded comparison steps are red until those pictures and their provenance are committed, exactly as the
first run's four base cases were (Q1). Nothing else is outstanding: the fifth case is wired, tested over the
workflow, and its red-on-change behaviour is measured above.

**The committed provenance now records the variant.** The helper names the variant on every case, so each of
the twelve provenance files gained `"variant": "base"` and `--variant base` in its recorded arguments. The
pictures are untouched and their sha256 and byte counts still answer for them; `--variant base` is the
default, so the recorded command still draws the same picture.

**Notes for review this change added**, with the reason for each:
- `.github/sample-screen-capture.ps1`, `.github/sample-screen-comparison.ps1`, `.github/workflows/ci.yml`:
  the fifth case's capture, comparison and upload steps, and the helper's new variant check.
- `.github/sample-screen-references/*.provenance.json` (12 files): the variant, as above.
- `src/Economicon.UI/PublicAPI.Unshipped.txt`: `WidgetDef.Opens`, `ButtonWidget.Opens`,
  `WidgetType.OpensAScreen`, `WidgetType.ScreenItOpens` and `WidgetTree.ScreenOpenedBy`, the engine piece A8
  records.
- `samples/SampleScreen.Presentation/PublicAPI.Unshipped.txt`: `ScreenView`'s theme parameter and `Open`,
  and the `SampleScreenPacks` the run and its tests load packs through.

**Follow-ups noticed** (not tasks):
- Nothing in the repo draws text from `ThemeArt`, so a theme cannot style a font (A9). If a game wants a font
  per widget kind, that is an engine capability of its own with its own budget.
- The mod's list is 700 px tall at 56 px rows, so it shows 13 of the 16 published lines. That is the layout
  the mod asked for, not a defect; a reader may expect all 16.
- `SampleScreenPacks` is public so the sample's tests can load the same roots in the same order. If a later
  sample needs the same, it is the place to put it.

## 2026-12-25 - Orchestrator: the modded pictures are drawn; T8 can close
- Run 51786546928 (commit af7740f4) drew them on all three systems. They are in `tmp/ci-51786546928/screen-<machine>-modded/`. sha256:
  Windows and Linux 2912f1f5..., macOS c60fb6a7... (at most 2 of 255 colour steps apart from Windows). I looked: the mod's font, colours,
  moved widget and own button show, and the chart is whole. Commit them with their provenance.
- The Mac job also failed `SampleScreenPicture_CapturedThreeTimes...`: that is T13, a real fault. Its other failures are not this goal's: the
  music test (fixed in `goal/theme-font`) and three `TestModPresentationBenchTests` that need a graphics card (being fixed on its own).
- T12 waits on `m7-idle-game`, which merges before this goal does.

## 2026-12-25 - T8 closed: the modded screen's three reference pictures are committed

**What changed.** The three pictures run 51786546928 drew and uploaded for the fifth case are now the
committed references, with a provenance file each
(`.github/sample-screen-references/screen-{windows-x64,linux-x64,macos-arm64}-modded.{png,provenance.json}`).
Nothing else changed: the capture, comparison and upload steps, the mod itself and all its tests were built
in the previous session and are untouched. This was the one piece of T8 that could not exist before a run of
this branch, exactly as T7's four base cases could not (Q1).

**The pictures and where they came from.**
- Windows (`direct3d12`, WARP) and Linux (`vulkan`, llvmpipe) drew the same bytes:
  `sha256 2912f1f598c2d4a222661cfe1aa8bcd4e7797fed280352a068ddac920e98bfbf of 93188 bytes`, from jobs
  160107887744 and 160107887396 of run 51786546928 at revision `af7740f4`.
- macOS (`metal`, Apple Paravirtual device) drew its own:
  `sha256 c60fb6a75470f88e0f99de446a33ddc3dd11fe98413eb5b40375cf988c3041e2 of 93754 bytes`, job 160107886084.
  Measured against the Windows picture with the repo's own comparator: `17908 of 2073600 pixels differ,
  largest channel difference 2`. A real difference, tiny and everywhere text and lines are antialiased, which
  is why a reference is per system and not shared.
- The only failed step of the Windows and Linux capture jobs in that run was `Compare the modded screen
  capture with its reference`, the step that had nothing to compare against. The Mac job also failed the
  gate; those failures are T13 and two other branches' (orchestrator note above), not this case.

**Evidence.**
- `scripts/check.ps1` `GREEN in 501.1s` (`[ok] build`, `[ok] tests (fast)`, `[ok] guard scan`).
- `SampleScreenReferenceTests` (5 slow tests, run on their own): all green. They are what holds these files
  honest - every machine that captures has all five cases, each picture is 1920x1080, each provenance names
  its machine, case, backend, 40-character revision and the exact helper arguments
  (`--tick 120 --size 1920x1080 --display-scale 1 --player-scale 100 --variant modded`), each sha256 and byte
  count answers for the file beside it, and nothing else sits in the folder.
- **The step that was red is green with these files**: the workflow's own comparison helper run here over the
  runner's uploaded Windows artifact against the committed reference - `screen-windows-x64-modded  Same`,
  `rule: exact-pixels, tolerance 0 per channel`, `0 of 2073600 pixels differ`, exit 0.
- The deliberate-red half of the acceptance item (a change to the mod's colours turns the modded comparison
  red while the base one stays green) was measured in the previous session with the real comparator and is
  recorded above; it needed no runner.

**What was looked at, not only the tests.** Both committed pictures were opened and read: the yellow heading,
the mod's two green buttons (`Step the lines` and the mod's own `The mod's own screen`, the moved widget gone
from the toolbar), the green table with its 4 columns and 16 published lines, the red chart grid with both
series whole across the full tick range, and the mod's heavier face on every string. The Windows and macOS
pictures show the same screen; only antialiasing differs.

**Notes for review this change added**, with the reason:
- `.github/sample-screen-references/screen-*-modded.png` and `.provenance.json` (6 files): the fifth case's
  reference per system and its provenance, the files T8's third acceptance item asks for. They are new, not
  changed: no committed picture was replaced.

**Follow-ups noticed** (not tasks, and not this goal's code):
- `HoldAndGoOn_ClickedOverAndOverWhileTicksRun_LeaveEveryFrameTheyLandInInsideTheBudget`
  (`tests/Economicon.DevTools.Tests/TimeControlsOnTheFrameThreadTests.cs:32`, from `m5-devtools-console`) went
  red once in this session's last check at 18.2 ms against its 13.9 ms budget, with the check reporting that
  other programs used 88% of this PC during the tests. It passed on its own and the whole fast check was
  green on the three other runs here, including the two around the same change. The test measures wall-clock
  frame time in the fast tier, so a frame the scheduler took away counts the same as one that waited on the
  tick in flight; on the owner's PC, which the workflow says is never quiet, that is a flake waiting to
  happen. Nothing here touches that code and a budget is the owner's to loosen, so it is left as it is and
  written down for its own goal.

## 2026-12-25 - T10 done: the sample screen publishes and draws as the build games ship as

**What changed.** The NativeAOT job now publishes the sample screen's program and draws the screen with the
published binary itself, and a new helper holds the two builds of the commit to the same picture and the
same report.

- `.github/workflows/ci.yml`, job `native-aot`: build the sample screen for the regular runtime, publish it
  with `-p:PublishAot=true -r linux-x64`, capture the full HD case on both builds into one folder (the
  published binary from its own output directory, so nothing can be read out of the checkout), compare the
  native picture with this machine's committed reference, compare the two builds, and upload both builds'
  pictures, reports, streams and comparison results as `screen-linux-x64-aot-fullhd`. Every step runs
  whatever went before, is bounded, and has nothing after the helper to swallow its exit code.
- `.github/sample-screen-builds.ps1`: the two-build comparison. The pictures go through
  `econ compare-pictures` under the rule the references are compared under (exact pixels, tolerance 0), and
  the reports are compared field by field over everything but what two runs of the same screen may differ in.
- One case, not five: the other four are drawn by the check job on every machine, and what this job is for is
  the build, not the fifth size.

**Why the two builds are not held to every field, measured and not assumed.** The run draws frames until the
tick it was asked for has been published, so how many it gets through is the machine's speed. Over seven runs
of the two builds on this PC (320x192, tick 3) the frame count ran from 1,579 to 10,157, and exactly these
fields moved with it: `frames`, `hostFrame`, `submittedFrame`, `completedFrame`, `fenceObservation.frames`
(the same count again), every field whose name ends in `Milliseconds`, and the three counters saying what the
frame the picture came out of laid out *again* - `ui.widgetsLaidOut` (1 or 2), `ui.glyphRunsRebuilt` and
`ui.rowsLaidOut` (0 or 1). Nothing else moved: what that frame *drew* - 51 sprites, 2 draw calls, the pass
order, 46 glyphs, the atlas's 25 cached glyphs and its fraction used, the widgets, the screen, the packs, the
scale, the tick shown, the backend and the device - was identical in all seven. So those are compared and
these are not. `contentRoot` and `capture` differ by build and run by design. `unfinishedFrames` never moved
here; it is excluded anyway, because it is a count of frames still in flight when the picture was read back
and `.github/sample-builds.ps1` excludes it for that reason.

**Evidence.**
- `scripts/check.ps1` `GREEN in 178.7s` before the last two one-line edits, and green again after them.
- `SampleScreenNativeStepsTests` (12 fast tests over the workflow): red with 12 failures before the steps
  existed, green after. They hold the job to publishing the sample screen itself for its own runner, with no
  warning lowered for it by the step or by the project; to running the published binary from its own output
  directory with no assembly in front of it; to the regular runtime's capture of the same case; to the one
  recorded specification; to the reference comparison with no references folder of its own; to the two-build
  comparison; to one capture folder; to `!cancelled()`, a bound and no pipe on every step; to the software
  driver first; and to one upload carrying both builds' files, red when it finds nothing.
- `SampleScreenBuildsTests` (37 slow tests): the helper against pictures the test draws and the report the
  real sample wrote, with one field changed each time - 17 fields that must agree and 13 that may, so neither
  a helper that compares nothing nor one that compares everything can pass. The list of fields the builds may
  differ in is held by name (proved red here with a field the script does not list), so adding one needs a
  case.
- `SampleNativeStepsTests`, `SampleScreenCaptureStepsTests` and `CiWorkflowTests` (72 with the new ones): the
  scene's own native steps and the check job's screen steps are untouched by this change.

**What was looked at, not only the tests: the whole job rehearsed on this PC.** The program was published
with NativeAOT (`dotnet publish samples/SampleScreen.Run -c Release -r win-x64 -p:PublishAot=true`,
exit 0, 37 MB of output beside `SDL3.dll` and the sample's packs), and then the four new steps were run by
hand with the real helpers:
- the regular runtime drew the full HD case: `1920x1080 scale 1/1 screen samplescreen:main`, tick 120 of 120,
  16 widgets, 696 glyphs, `sha256 0cce79f0...3b09a64d of 87282 bytes`;
- the published binary drew it from its own output directory: the same line and **the same
  `sha256 0cce79f0...3b09a64d of 87282 bytes`**;
- `sample-screen-builds.ps1` over the pair: `Same`, `exact-pixels, tolerance 0`, `0 of 2073600 pixels differ`,
  exit 0 - the two builds agreed on the picture and on every compared field of the report;
- `sample-screen-comparison.ps1` is exit 1 here and expected to be: this PC has a real graphics card and the
  committed `windows-x64` reference was drawn by the hosted runner's software renderer (`1368 of 2073600
  pixels differ, largest channel difference 1`). That step is CI's, on the machine whose reference it is; the
  scene sample's identical step on the same two jobs is green in run 51786546928, and the committed Linux
  reference's provenance records the same `vulkan`/llvmpipe backend the NativeAOT job renders with.

**Notes for review this change added**, with the reason for each:
- `.github/workflows/ci.yml`: the publish, the two captures, the two comparisons and the upload T10 asks for.
- `.github/sample-screen-builds.ps1`: new - the two-build comparison of the screen, T10's second acceptance
  item. It is the screen's own helper rather than a parameter on `.github/sample-builds.ps1`: the two name
  their files differently (a case against a variant) and may differ in different fields, and the repository
  already keeps a capture and a comparison helper per sample for that reason.

**Follow-ups noticed** (not tasks):
- The native-aot job now draws two 1080p screens in software. It ran in 5m32s before this change against a
  45-minute bound, and each capture has a 15-minute step bound of its own, so there is room; if the job ever
  crowds that bound, the regular-runtime capture is the one to drop, because the committed reference already
  says what the regular runtime draws.

## 2026-12-25 - T13 done: a capture's chart holds every tick, however late its frames are

**The cause of run 51786546928's Mac failure.** `SampleScreenPicture_CapturedThreeTimesAtOneSpecification_IsTheSameBytesEveryTime`
reported `cd99d8748c1ea765 at tick 120 with 240 line segments, e3277fa9c1535bbd at tick 120 with 2 line
segments, e3277fa9c1535bbd at tick 120 with 2 line segments`: all three captures were of tick 120 on all three
publications, and two of them had drawn the chart with one segment a series instead of a hundred and twenty.

The capture's hold on the simulation (T7, `A7`) was not in place when the simulation's own thread started.
`SampleScreenRun` built the clock as `new CaptureClock(arguments.Tick)` - holding the *last* tick - and only
then entered the frame loop that lets the world through one tick at a time with `RunOnTo`. Between
`host.StartSimulation` returning and that loop's first `RunOnTo(0)`, the simulation thread was free to run
every tick to the target, and `RunOnTo` cannot take back a tick already run. A hand-over keeps only the newest
publication and never a queue of them (`src/Economicon.Sim/PublicationHandover{T}.cs:20-23`), and a chart
records a point per publication the frame was handed (`src/Economicon.UI/BoundValues.Charts.cs:112`), so every
publication the frames were not there for was lost. Which of the two threads won the race is the machine's:
this PC wins it every time, the hosted Mac won it once in three.

**Reproduced here, and measured.** With the first frame held back 500 ms on purpose (and nothing else
changed), two captures at `--tick 120 --size 1920x1080` gave `a217439cec674e12` with **2 line segments**,
while an undisturbed capture gave `0cce79f0d0a2db3f` with **240**. The report still said tick 120 on all three
publications in both, which is why the run that failed on the Mac passed every check but the picture's.

**The fix: the run holds the simulation on its first tick, not its last.** `TheClockFor` now builds
`new CaptureClock(FirstTick)`, so the hold is in place before the thread that reads the clock exists and the
frame loop steps the world on one tick at a time from there. With the same 500 ms lateness the capture is
`0cce79f0d0a2db3f` with 240 segments again - byte for byte the undisturbed picture. No wait was lengthened:
`Program.LongestWait` is the 30 seconds it was.

**The sample can be made to draw late on purpose.** A capture takes `--late-first-frame <milliseconds>`, which
holds the run before its first frame the way a cold machine's first frame is held by the device, the pipeline
and its first page of glyphs. It spins rather than sleeps, because nothing here sleeps
(`quality/BannedSymbols.txt`), and it is held before the run's own wait starts, so lateness asked for does not
eat the wait budget. Without it, a machine that draws fast cannot be held to what a slow one sees.

### Decision: should the chart keep what the frames missed, or should the run not let the world past them? (T13, 2026-12-25)
**Options:** *keep the history* - have the publication carry every tick since the last one taken, or have the
view model hold the series itself. The hand-over's own design is the opposite of this by choice: three buffers
swapped with one atomic exchange, "a reader that falls behind loses the publications it did not take: the
hand-over keeps the newest, never a queue of them"
(`src/Economicon.Sim/PublicationHandover{T}.cs:5-24`), so a queue would be a new engine mechanism with its own
bound, its own loss policy when the bound is reached, and a cost on every publication every game makes.
*Step the simulation* - a capture already exists to draw one picture of one tick and already lets the world
through one tick at a time (A7); the bug was that its hold started on the wrong tick. One constant, no engine
change, and the frames may then be as slow as they like, because the world cannot be anywhere but where they
left it.
**Sources:** the hand-over's own documented policy, cited above; `BoundValues.Charts.cs:108-145`, where a point
is recorded per publication taken; the measurements above (2 segments against 240, and the same picture back
once the hold was moved).
**Chosen:** step the simulation. It is where the goal's own capture already decided this belongs, it needs
nothing new in the engine, and it makes the picture independent of how fast the machine draws rather than
merely likelier to be right. Keeping a history would not have fixed a capture anyway: the chart would hold the
points, but the table and the list still show one publication, so the picture would still depend on which one
the frames landed on.

**Does a player's own game lose chart points the same way?** Yes, and the fix is deliberately not there. A
game whose frames fall behind its publications (a fast-forward, a catch-up, a hitch) loses the publications
its frames did not take, and a chart bound to one of them loses those points - that is the hand-over's stated
policy, not a defect in this goal. A capture is the one run that must not depend on it, because its whole
purpose is one repeatable picture, and it is the one run that can hold the world still. **Follow-up for the
engine (not this goal):** a game that must chart every tick needs the series filled from the simulation's own
history rather than from what a frame was handed - `ChartSeries.Fill` already exists for exactly that, so the
missing piece is a published history to fill it from, not a change to the hand-over.

**No committed reference changed.** The capture this PC draws is `0cce79f0...3c09a64d` before the change and
the same after it, with 240 line segments both times, and against the committed
`screen-windows-x64-fullhd.png` the repo's own comparator reports `1368 of 2073600 pixels differ, largest
channel difference 1` - the same antialiasing-only difference T10 recorded for this PC against a reference the
hosted runner drew in software. The references already hold the whole chart; nothing about what CI draws
moves.

**Evidence.**
- `scripts/check.ps1` GREEN.
- `SampleScreenPicture_CapturedWithItsFirstFrameFarBehind_HoldsTheSameChartAsAnUndisturbedRun`
  (`tests/Economicon.Quality.Tests/SampleScreenPictureTests.cs`, slow): captures once undisturbed and once
  with `--late-first-frame 1000`, and holds the two to the same line-segment count and the same bytes. Red
  before the fix with both of its assertions (2 segments against 240, and two different pictures), green
  after. Reverting the one constant turns it red again, because the lateness is longer than the world takes
  to run the whole way to tick 120.
- `SampleScreenPictureTests` (4 slow tests, run together): green, 43 s - the three-captures test and the
  every-publication-stopped test are untouched by the change.
- `SampleScreenArgumentsTests` (37 fast tests): `--late-first-frame` is read as milliseconds, defaults to
  nothing at all, and is refused with its own name for a negative or non-numeric value.

**What was looked at, not only the tests.** The picture the fixed run draws was opened: both chart series run
from tick 0 to tick 120 across the plot, on an axis marked to 150, with their saw-teeth whole, the table shows its four columns and
sixteen rows, and the toolbar, tabs and list are as T2 to T6 left them. The two reports were read side by
side: `publicationTicks` is `{entries: 120, range: 120, lines: 120}` in both the undisturbed and the late run,
and `host.render.lineSegmentsDrawn` is 240 in both.

**Notes for review this change added:** none. No setting, golden, CI file or declared API moved.

**Follow-ups noticed** (not tasks):
- The scene sample builds its clock the same way (`samples/SampleScene.Run/SampleSceneRun.cs:326`) and is not
  affected: its picture is the state of one tick, not a history of publications, so a publication its frames
  missed costs it nothing. Left as it is rather than changed for symmetry.

## 2026-12-25 - Finish attempt stopped: T12 is no longer blocked

The goal cannot be finished yet. `m7-idle-game` has reached `main`
(`ef53603d docs: finish m7-idle-game`, and `origin/goal/m7-idle-game` is an ancestor of `origin/main`), so the
dependency T12 was parked on is gone: `src/Economicon.UI/ScreenInput.cs` is the engine's own connection from a
window's input to a widget screen, which is exactly what T12's first item asks the sample to set. T12 is
unblocked in plan.json (`blocked_by` cleared, still `passes: false`); no adversary round was run, because a
review before the last task is a wasted round.

**The branch is 143 commits behind `origin/main`.** A trial `git merge --no-commit --no-ff origin/main` was run
and aborted: it conflicts in 12 files, and the conflicts are T12's own subject, not merge noise -
`src/Economicon.UI/ButtonType.cs`, `ButtonWidget.cs`, `WidgetDef.cs`, `WidgetType.cs`, `PackWidget.cs`,
`ScreenLibrary.Load.cs`, `ScreenLibrary.Names.cs`, `WidgetTree.Drawing.cs`, `PublicAPI.Unshipped.txt`,
`.github/workflows/ci.yml`, `tests/Economicon.Quality.Tests/PresentationArchitectureTests.cs` and its csproj,
and `tests/SampleScene.Run.Tests/CaptureClockTests.cs`. That matches T12's third item ("the sample uses the one
way the engine has for a button to open a screen ... its own duplicate is gone"): both sides now declare a way
for a button to open a screen, and resolving that is the task, not a step before it. The merge was left undone
for the T12 session rather than half-resolved here; the working tree is clean.

**Next:** a `work-task` session takes T12 (merge `origin/main` first, resolve to the engine's single screen-
opening mechanism, then set `ScreenInput` for the shown window), and `finish-goal` runs again from step 1.

## 2026-12-25 - Orchestrator: T12 starts by merging `origin/main`

- `m7-idle-game` is on main. Merge `origin/main` first, in one commit, before T12's own work. 13 files conflict; most
  are the two ways a button opens a screen (`ButtonType`, `ButtonWidget`, `PackWidget`, `ScreenLibrary.Load`,
  `ScreenLibrary.Names`, `WidgetDef`, `WidgetTree.Drawing`, `WidgetType`, the public API file). **Keep main's design**
  (`opens` as the idle game's packs use it) and move this goal's packs and code to it; keep of ours only what main
  cannot do and a *Done when* item needs, and say so here.
- `ci.yml`: both sides' steps stay. `CaptureClockTests`: main made its waits a minute long; keep that and this goal's
  own changes. `PresentationArchitectureTests`: both sides' lines stay.
- The window's mouse, keys and typing go through main's `src/Economicon.UI/ScreenInput.cs`, the way
  `samples/IdleGame.Run` sets it as its input step. The by-hand tests inject at pixels, never by widget ID, and go red
  when that connection is cut.
- On main since: a closing renderer waits for meshes in preparation, builds are capped at eight helpers, and a text that
  gains a character takes no memory in a frame.

## 2026-12-25 - T12: a person uses the shown screen with a real mouse and keyboard

**`origin/main` is merged in, main's design kept.** The branch was 143 commits behind. All 13 conflicts were
resolved to main's side wherever both branches had built the same thing, and this goal's own additions were
carried onto it:

- **A button that opens a screen.** Both sides had built it. Main's names are kept throughout
  (`WidgetType.ScreenOpenedBy`, which both sides had already called `WidgetTree.ScreenOpenedBy` on the tree);
  this goal's `WidgetType.ScreenItOpens` and its duplicate `WidgetTree.ScreenOpenedBy` are gone, and so is its
  `ReportAKindNoPressReaches`, replaced by main's `ReportAKindThatOpensNoScreen` with main's wording. The
  sample already read the screen off the button through `WidgetTree.ScreenOpenedBy`
  (`samples/SampleScreen.Presentation/ScreenView.cs`), so nothing of the sample's own remains - T12's third
  item.
- **Kept of ours, because main has none of it and the pack needs it:** `WidgetType.CanBeTurnedOff`,
  `ButtonType`'s `Enabled` from `WidgetDef.TurnedOff`, and the loader's
  `ReportAWidgetThatCannotBeTurnedOff`. The sample's layout turns a button off
  (`samples/SampleScreenPack/pack/defs/screens.json:75`), which T3 built and T7's pictures show.
- **Both sides' lines kept where both belong:** every capture, comparison and upload step of `ci.yml` beside
  the idle game's own; the sample screen's two projects beside the idle game's in
  `PresentationArchitectureTests` and in the Quality tests' project; `WidgetTree.Drawing`'s
  `ThrowIfWaitingToBeBound()` before `RowsDrawn = 0`.
- **`CaptureClockTests`** took main's rewrite of the real-time test: it holds the clock to having moved and to
  having taken real time to move, with no upper bound at all, where ours bounded the stretch between two
  readings. Main's is the one that cannot be made flaky by a busy PC, which is the machine this runs on.
- **`PublicAPI.Unshipped.txt`** is the union of both sides minus `ScreenItOpens`, less three lines main's
  version carried that this goal's code has widened (`UiFrameReport`'s rows, `PresentationSwitch.Begin`'s
  screens).
- **The merge made one test fail, and it was right to.** Main's `ContentValidateLayoutPackTests` sweeps every
  committed layout pack under `samplepacks`, and this goal's base pack and data mod are two of them now. The
  base pack is listed there like any other. The data mod could not be: it is a pack of files alone, which no
  test file but its own may name (`Economicon.Quality.Tests/SamplePackNamesTests`). So the sweep now leaves out
  a sample pack with no project of its own, read off the checkout and named nowhere, and the mod is held to the
  same verb in `tests/Economicon.Cli.Tests/SampleScreenModPackValidateTests.cs` - the shape this repo already
  uses for `SampleDataMod`. `tests/Economicon.Cli.Tests/Checkout.cs` finds the checkout the way
  `Economicon.Quality.Tests/Worktree.cs` does.

**The window's input reaches the screen, over the engine's own connection and nothing else.** A windowed run
builds one `WindowInput` (`samples/SampleScreen.Run/WindowInput.cs`, 85 lines), which is an `ScreenInput` and
two things the engine leaves to a screen's owner: hand the frame's input over, and run what a press asked the
game for between frames. What a press asks for is `ScreenView.Press(widget)`, which is what `Click(id, ...)`
already did, so a press by pointer, by key and by widget ID all do one thing. The screen is laid out once
before the first frame, which `ScreenInput` asks its owner to see to. A picture and a driven run build none of
this: a pointer reported into a picture would hover whatever the window says it sits over before any mouse has
moved, and no reference picture may depend on that.

**The keys come from the engine's pack** (decision A11): `packs/economicon.ui` is first in the sample's load
order, its `InputBindingDef` type is registered beside the presentation def types, and a windowed run reads it
into bindings of its own (decision A12). The capture this PC draws is unchanged by it, byte for byte.

**An agent can see the connection** (`.claude/rules/visibility.md`): the report says
`"takesTheWindowsInput": true` for a windowed run and `false` for a picture or a driven one. Without it a
window a person could sit at whose input reached nothing would read exactly like one that worked.

**Evidence.**
- `scripts/check.ps1` GREEN in 223.9s.
- `SampleScreenWindowInputTests` (7 fast tests, `tests/SampleScreen.Run.Tests`): chooses the second tab by
  clicking its header's own pixels, sorts the table by clicking a header's pixels, scrolls it with the wheel,
  gives the step button's command by clicking its pixels, types into the field after clicking it, gives the
  step button the keyboard with the key the packs bind to the next-widget move, and presses it with the key
  they bind to activate. Nothing names a widget to the screen: every press is a position in the window's own
  pixels and every key is a key, read off the loaded bindings rather than written down.
  **All 7 go red when the connection is cut:** with `WhatTheScreenTookOfTheWindowsInput` returning a default
  `TakenInput` instead of handing the frame to `ScreenInput`, 7 failed and 0 passed.
- `SampleScreenProgram_BehindAHiddenWindow_DrawsTheScreenAndExitsZero` (slow,
  `tests/Economicon.Quality.Tests`): the program really started with `--window` reports the connection set.
  The capture test beside it reports it unset.
- `tests/SampleScreen.Run.Tests`: 130 tests green. `SampleScreenControlTests` (slow): 2 green, so the control
  API's own click by widget ID still gives its command through the same press.
- `tests/Economicon.Cli.Tests` `ContentValidateLayoutPackTests` + `SampleScreenModPackValidateTests`: 13 green.

**No automated test shows or focuses a window** - T12's fourth item. The fast tests make
`new App(createGpuDevice: false)` and `new Window(..., visible: false, focusable: false)`: real SDL events, no
graphics device, nothing on screen. The windowed program run is `--window` without `--show`, which the host
already builds hidden and unfocusable.

**What was looked at, not only the tests.** Three runs of the program, each read as JSON:
`--window --tick 3 --size 640x360` reports packs `economicon.ui, samplescreen`, screen `samplescreen:main`, 16
widgets and `takesTheWindowsInput: true`; the same with `--capture` reports the same packs and `false`; the
same with `--variant modded` reports `economicon.ui, samplescreen, samplescreen.mod` and 18 widgets, so the
data mod still lands on top. The full HD capture was taken and its sha256 is
`0cce79f0d0a2db3f5dcd4a4967ef6b703b54044fb4287c2b3247153b3c09a64d`, the same hash T13 recorded for this PC,
and against the committed `screen-windows-x64-fullhd.png` the comparator reports `1368 of 2073600 pixels
differ, largest channel difference 1` - the antialiasing-only difference T10 recorded for this PC against a
reference the hosted runner drew in software, unchanged. A framework-dependent publish was taken and carries
`samples/economicon.ui/defs/navigation.json`, so the keys travel with the build games ship as.

**Notes for review this change added:**
- `tests : test removed or renamed: Take_ALineChartHoldingPoints_ReportsItsSeriesAndThePointsTheyHoldBetweenThem`
  - renamed by this goal (T5) to `Take_ALineChartHoldingPointsItHasNotDrawnYet_...`, which says which of the
  two chart states it is about; the note appeared once the merge made `main` the base it is compared against.
- The CI, settings, golden and declared-API files the check lists as changed are the merge bringing `main`'s
  own versions of them in, plus this task's three declared-API lines
  (`SampleScreenPacks.NavigationPackId`, `NavigationPackIn`, `ScreenView.Press`).

**Follow-ups noticed** (not tasks):
- `Economicon.Audio.Tests.MusicTrackTests.Ready_OverATrackFarLongerThanItsRing_HoldsItsRingRatherThanTheTrack`
  failed once in a gate run on this PC while other programs used 71% of it, and passed on its own and in the
  next gate run. It is main's test over main's code, untouched here; its measurement looks sensitive to a busy
  machine. Worth a look in the engine, not in this goal.
- A game with a settings screen wants the host's own bindings behind the connection rather than the load's
  (A12). The sample has no settings screen, so nothing here reaches it.

## 2026-12-25 - Adversary round 1: FIX FIRST, three blocking findings

The goal's own full check on `67d82f45` (`scripts/check.ps1 -Full`, this PC): **RED in 2,493.3s** - build ok
650.2s, `tests (all)` FAIL 1,794.5s, guard scan ok 44.5s. Two slow tests failed:
`SampleScreenBuilds_WhenOtherPacksWereLoaded_ExitsRed` (finding 1 below) and
`Build_OfTheSampleScreensInterfaceCode_FailsOnlyOnceARendererCallIsAddedToIt`, a 3-minute `dotnet build`
timeout. The adversary reproduced the first 3 of 3 times and saw the second pass on a quieter machine; both
full checks were running at once on this PC (the review's worktree and this one), so the timeout is a
busy-machine artifact and is not made a task. Its fast check in its own worktree was **GREEN in 565.5s**, and
every "Notes for review" line has a reason here.

Verdict: **FIX FIRST**. The findings and what each becomes:

1. **The full gate is red: the packs a run loads moved and a test did not** (blocking, bug) -
   `tests/Economicon.Quality.Tests/SampleScreenBuildsTests.cs:179` still expects the run's report to read
   `"packs":["samplescreen"]`, but T12 (A11) put the engine's `economicon.ui` navigation pack first in the
   load, so it reads `["economicon.ui","samplescreen"]`. The fixture asserts that before it builds its case,
   so the test fails outright and *Done when* item 8 is not met. → **task T14**.
2. **A data-only mod that adds a chart series or a second chart crashes the sample** (blocking,
   moddability) - `samples/SampleScreen.Run/SampleScreenRun.cs:66` sizes the draw list's polyline and
   line-point arrays from `ChartSeriesOnTheScreen = 2`, a count of what the base layout holds today, while
   every other count in `TheDrawList` is sized for what a mod may add. The engine reports the shortage
   correctly (`LineChartWidget.ThrowIfTheListHasNoRoom`), but `Program.Run` does not catch `ArgumentException`,
   so the modder gets a stack trace and exit 127 with no picture and no message of the sample's own. The
   adversary reached it with one def file in the mod pack beside the built program (a third series on
   `samplescreen:spread`, and separately a second line chart). T5 recorded this as a follow-up and T8 did not
   reach it; a mod pack is exactly the input the workflow's *boundary, not completeness* rule is about, and
   the sample's own T1 acceptance promises a message and a code rather than a stack trace. → **task T15**.
3. **T13's guard does not go red without T13's fix** (blocking, untested) -
   `tests/Economicon.Quality.Tests/SampleScreenPictureTests.cs:99-117` compares the late-starting run only
   against an undisturbed run, with no absolute expectation of the chart's history, so a regression that
   degrades both runs equally passes. With the per-tick stepping loop in
   `SampleScreenRun.DrawUntilTheScreenShowsTheTickAsked` deleted, the mutated binary drew the exact Mac
   failure the task was written to fix (`segments 2` at tick 120, against 240) and the guard went green 2 runs
   in 6. T13's own acceptance says it "goes red without the fix". → **task T16**.

**NOTES fixed in this session** (no further review):
- `questions.md` opened by telling the owner a question was parked and everything was waiting on it, while
  Q1's own answer records it settled and status.md says on-track. The header now says nothing is waiting on
  him.

**Follow-ups the review found** (not tasks; nothing in the repo reaches them):
- `BoundValues<TView>._charted` (`src/Economicon.UI/BoundValues.Charts.cs:21-23,102-106`) is never cleared
  when a screen is reopened, so every navigation back to a chart screen leaves its old series registered:
  extra work per publication and about 4 KB of points kept. The shipped mod has no way back; the adversary
  reached it by adding a back button. First thing a screen stack over `opens` (A8) would have to fix.
- `samples/SampleScreen.Run/SampleScreen.Run.csproj` declares `InternalsVisibleTo("SampleScreen.Control.Tests")`
  for a project that does not exist.
- The mod pack as committed carries no font file: `SampleScreen.Presentation.csproj` injects the `.ttf` from
  `testmods/` at build time, so `econ content validate` over the checkout never sees the font A9 describes
  (the pack beside the binaries does carry it).
- `samples/Shared/GlyphWorkThread.cs:39` writes `Failure` on the worker thread where the frame thread reads it
  with no volatile or interlock. Shared with the scene sample, so it predates this goal.
- The base pack keeps every label inline in `screens.json` rather than in a text table. Still pack data a mod
  can patch, which is what the goal asks for.
- `--variant` takes only `base` and `modded`, so a third-party pack reaches the sample by adding files inside
  `samples/SampleScreenModPack/pack`.
- At a player scale of 1.25 the right-hand chart is clipped to a sliver, so its reference picture holds 2 line
  segments where the other four cases hold 240. Correct reflow (segments fall 219 → 149 → 2 at scales
  105/110/125, so it is plot width, not lost history), but the owner sees a near-empty chart in that case.

**What the review proved held**, worth keeping: three full-HD captures byte-identical at this PC's recorded
sha256 in Debug and Release; the table reporting `total 10000, from 0, limit 50, rows 15, next 15` with
`rowsLaidOut 31` of 10,016 published rows; a data-only mod removing a widget, patching numbers and opening a
screen both ways over `opens`; `econ content validate` exiting 0 for the pack, 1 for the mod alone on its
missing dependency, 0 for both; the control script answering 31 requests with all five inputs landing in a
later frame, running and paused; three mutations of the window-input connection each turning tests or the
analyzers red; and frames of 0.693 ms at full HD, 1.216 ms at 4K, 0.805 ms player-scaled with no steady-state
allocation.

## 2026-12-25 - T14 done: the build comparison names the packs the run loads today

Adversary finding 1. `SampleScreenBuildsTests.cs:179` still named `"packs":["samplescreen"]`, but T12 (A11) put
the engine's navigation pack first, so the sample reports `["economicon.ui","samplescreen"]`. The fixture
asserts `_report` still contains what a case is about to replace, so it failed outright rather than quietly
comparing nothing - the guard did its job. Red reproduced first: `Expected: String containing
""packs":["samplescreen"]"` against a real report reading `["economicon.ui","samplescreen"]`.

The case now names both packs in load order. Acceptance also asks that another *order* stays red, so a second
case reorders the same two packs: `SampleScreenBuilds_WhenThePacksWereLoadedInAnotherOrder_ExitsRed`. That is
a real assertion, not a restatement of the first: `.github/sample-screen-builds.ps1:100` puts an array's index
in the compared path, so a reordered list is a different path set and the comparison refuses it. Both cases
plus `WhenThePassOrderDiffers` pass (3 of 3).

**The second blocker, found by running the full gate.** The gate was still red, on
`Build_OfTheSampleScreensInterfaceCode_FailsOnlyOnceARendererCallIsAddedToIt` - the 3-minute `dotnet build`
timeout the review had put down to a busy machine. It reproduced on a quieter run (gate RED in 1,565.3s, build
248.7s against the review's 650.2s), so it was not an artifact, and T14's own acceptance names a green full
gate. Measured it instead of guessing: the test takes **33 s on its own** (`Passed! 1, Duration: 33 s`), so the
build is not slow. `quality/TestAssemblyInfo.cs:4` sets `[assembly: Parallelizable(ParallelScope.Fixtures)]`;
20 quality fixtures start a `dotnet build`, and this is the only one that copies the whole worktree *and*
builds a cold project chain twice, on 32 workers beside the other 19. It waited for cores, not for a build.

Fixed by marking the fixture `[NonParallelizable]`, so NUnit runs it on a worker of its own after the parallel
ones - the mechanism the repo already uses for the same reason (`src/Economicon.Testing/Allocation.cs:93`). No
timeout, budget, assertion or golden file was touched, and the gate's notes-for-review list is byte-identical
to the run before it.

### Decision: make the heavy build fixture wait for cores, or let it wait longer (T14, 2026-12-25)
**Options:** (a) `[NonParallelizable]` on the fixture - removes the contention, costs ~33 s of serial gate
time, changes nothing the test asserts, one attribute to revert; (b) raise `FixtureProject.BuildTimeout` past
3 minutes - hides a flake rather than fixing it, weakens the only guard against a genuinely stuck build, and is
the owner's call under *Stop for the owner* (loosening a budget), so it would have parked the task.
**Sources:** measured in this session - 33 s for the fixture alone against a >180 s wait inside the suite, 4
in-suite reproductions (3 by the review, 1 here); `quality/TestAssemblyInfo.cs:4` for the parallel scope;
`src/Economicon.Testing/Allocation.cs:93` for how NUnit schedules a non-parallel fixture here.
**Chosen:** (a). The timeout exists to catch a build that is stuck, not to measure the share of a loaded PC a
fixture was given; taking the fixture out of the race makes the timeout mean that again. It is also the
cheaper option to reverse, which the workflow prefers when the evidence is close.

**Evidence.** Fast gate **GREEN in 256.0s** (build 23.9s, fast tests 221.4s, guard scan 10.6s). The whole slow
quality suite over the sample screen: `dotnet test tests/Economicon.Quality.Tests -c Release --filter
"TestCategory=Slow&FullyQualifiedName~SampleScreen"` -> **93 passed, 0 failed, 56 s**. Full gate
`scripts/check.ps1 -Full`: **GREEN in 1,718.2s** (build 283.3s, tests (all) 1,418.3s, guard scan 16.5s). That
run started at **84 other build and test processes and 93.6% CPU** - other worktrees' agents were hammering
all 32 cores - so the green is from a loaded PC, not an idle one, which is the stronger result.

What I looked at besides the tests: the real report the sample writes, read straight off its stdout
(`"packs":["economicon.ui","samplescreen"]`, `variant base`, `screen samplescreen:main`, `widgets 16`,
`gpuBackend direct3d12`, 45 glyphs drawn, 24 cached), which is the field the fixed case is about.

**Follow-ups noticed** (not tasks; nothing this goal built reaches them):
- An intervening full-gate run, started while other agents used all 32 cores, failed three tests this goal
  never touches and which pass under load otherwise: `MixerMusicTests.Render_OverSeveralMinutesOfALooping
  Track...` (3,451,152 bytes grown against 262,144), `MusicTrackTests.Ready_OverATrackFarLongerThanItsRing...`
  (363,952 against 262,144) and `FrameLoadScenarioTests.FrameLoad_OverItsMeasuredWindow...` (a frame waited for
  a load once). All three passed in the gate before and the gate after. They are load-sensitive memory and
  timing tests in the audio and CLI rendering suites, and three worktrees on this PC
  (`economicon--engine-audio`, `economicon--steady-sound`, `economicon--steady-timing`) are working in exactly
  those areas, so they belong to whoever owns them, not here.
- The two red CI runs on this branch are `workflow_dispatch` runs of the stale commit `af7740f4`, which
  predates `03cfdcbd` committing the modded reference pictures: `screen-linux-x64-modded.provenance.json` did
  not exist at that commit. Nothing to fix on HEAD; a dispatch of the current head would be green.

## 2026-12-25 - T15 done: a mod's chart lines are drawn, and what will not fit is said plainly

Adversary finding 2. `SampleScreenRun.TheDrawList` sized the draw list's polyline and line-point room from
`ChartSeriesOnTheScreen = 2`, the base layout's own series count, while every other count there is sized for
what a mod may add. Reproduced before anything was changed, with one def file in a mod pack beside the
program: a third series on `samplescreen:spread` gave `System.ArgumentException: The draw list has room for
... 2 more lines ... and this chart needs ... 3`, printed as an unhandled stack trace with no picture.

**The room now comes off the opened screen.** `TheChartsOf(view)` walks the tree for widgets of kind
`engine:line-chart` and sums `LineChartWidget.SeriesCount`; the polylines, the line points and the axis labels
and plot quads are all sized from the charts and series that walk found. Line charts are the only widget kind
in the engine that writes a polyline at all (`LineChartWidget.Drawing.cs:100` is the one `AddPolyline`), so a
chart is the only thing that can need that room.

**Three cases, each over a folder of packs of its own**
(`tests/Economicon.Quality.Tests/SampleScreenModChartTests.cs`, slow; each copies the packs beside the program
and writes one more def file into the mod pack, so the pack under test is built exactly as the shipped one is):
- a third series patched onto the base chart: exit 0, picture written, **360 line segments** at tick 120, which
  is 120 a series for three series;
- a second chart the mod declares beside the first, with the table narrowed so both are on screen: exit 0,
  picture written, **480 segments** for four series;
- the boundary: a mod that patches the table's row height down to 8 pixels, which is below the sample's own
  `TableRowHeight` and so lays out far more rows than it counted room for. The run says `The sample screen
  could not draw the packs it loaded: The draw list has room for 290 more quads, 215 more glyph runs and 7304
  more glyphs, and this table needs 559, 448 and 14231.`, exits nonzero, writes no picture and leaves no stack
  trace.

**The guard goes red without the fix.** With `TheChartsOf` replaced by `(Charts: 1, Series: 2)` again, both
chart cases fail (`Expected: 0 But was: 1`, each with the engine's shortage in the output) and the boundary
case still passes: 2 failed, 1 passed. With the fix in place: 3 passed.

**Two things the boundary case needed besides the catch.** `Program.Run` now catches `ArgumentException` at
the top of the program, as it already catches the other four kinds, and names the shortage as the sample's own
failure. That alone was not enough: the frame that threw had submitted nothing it had handed the renderer, so
an atlas page of glyphs was still on its way to the GPU, and `Texture.Dispose` refuses to release a page under
pixels in flight - the run reported *that* instead of the shortage. Draining frames does not settle it (tried
2 and 16 frames of the background alone, with and without waking the glyph thread; `UploadsStopped` is set
only by `Renderer.Dispose` and is internal, so nothing but the renderer can make that release safe). So a
screen whose frame failed is told (`DrawnScreen.AFrameFailed`) and leaves its pages to the renderer, which
stops those uploads as it shuts down. `Run` was split (`WhatItDrew`) to stay inside the method-length rule.

### Decision: how a test puts a third-party pack in front of the program (T15, 2026-12-25)
**Options:** (a) a `--content <folder>` option on the sample, which replaces the `content` parameter only
tests passed - one case in the option reader, one usage line, and the run from a command line and the run from
a test then find their packs the same way; (b) copy the whole program beside the packs for each case - nothing
new on the command line, but about 60 MB of binaries copied to change one file, three times over; (c) write
the def file into the mod pack beside the test binaries - no copy at all, but it mutates build output that
nineteen other fixtures in the same assembly read in parallel, and a crashed test leaves that pack poisoned.
**Sources:** measured in this session - `du -sh` on the program's output folder (38 MB) and on the test
assembly's (58 MB) against 307 KB for the packs alone; `quality/TestAssemblyInfo.cs:4` for the parallel
fixture scope that rules (c) out.
**Chosen:** (a), recorded for the owner as A13. A sample whose point is that a pack changes the screen should
be able to be shown a pack, and the usage line says so where anyone can read it.

**Evidence.** Fast gate **GREEN in 159.8s**. The whole slow quality suite over this screen:
`dotnet test tests/Economicon.Quality.Tests -c Release --filter "TestCategory=Slow&FullyQualifiedName~SampleScreen"`
-> **96 passed, 0 failed, 2 m** (93 before, plus the three new cases), so every committed reference picture
still matches to the byte: sizing the list differently changes nothing that is drawn. The warmed frame still
allocates 0 bytes at reduced size with the base screen (`SampleScreenFrameAllocationTests`, in the fast gate).

What I looked at besides the tests: the report each of the three runs wrote, off its own stdout - the loaded
pack list (`["economicon.ui","samplescreen","samplescreen.mod"]`), `widgets` 18 for the third series and 19
for the second chart, and `lineSegmentsDrawn` 360 and 480 - and the error stream of the boundary run, which is
the one line above and nothing else.

**Notes for review this change adds:** none. No test was removed, renamed, skipped or loosened, no analyzer
setting, package version, CI step or golden file was touched. The one test rewritten is
`Run_WithNoPackBesideIt_NamesTheContentAndWritesNoPicture`, now
`Run_WithNoPackInTheContentFolderItWasGiven_NamesTheContentAndWritesNoPicture`: the same behaviour asked for
through the new option instead of through the parameter it replaced.

**Follow-ups noticed** (not tasks; nothing this goal built reaches them):
- The counts in `TheDrawList` for the table's cells and the list's rows are still sized for one table and one
  list: a mod that puts a second table or a third list where it is really drawn would reach the shortage
  message rather than a picture. Every arrangement tried here (four extra tables, six extra lists, in the
  visible tab) was clipped off the edge of the screen and drew nothing, so nothing in the repo reaches it.
- `SampleScreenPicture_CapturedWithItsFirstFrameFarBehind...` is the next task (T16) and is untouched here.

## 2026-12-26 - T16 done: the late-frames guard names the chart it expects

The guard held the late capture against the undisturbed one and nothing else, so two runs that both lost the
chart's history agreed with each other and passed. Proven, not assumed: with the per-tick stepping loop in
`SampleScreenRun.DrawUntilTheScreenShowsTheTickAsked` deleted, four of five runs gave **the same sha256 for
both captures** (`a217439cec674e12...`, 2 line segments each) - the old test would have been green on those
four and red only on the fifth, where the two broken pictures happened to differ.

**What it names now.** `SegmentsAtTheRunTick = SeriesOnTheChart * RunTick` (2 x 120 = 240): a point a tick
from tick 0 on each of the base chart's two series, and so a segment between every two of them. Both captures
are held to 240 and to each other's bytes, so being as broken as the run beside it no longer passes.

**Red five times, green five times** (`dotnet test tests/Economicon.Quality.Tests -c Release --filter
"FullyQualifiedName~SampleScreenPicture_CapturedWithItsFirstFrameFarBehind"`):
- loop deleted: 5 of 5 **failed**, every one on `Expected: 240 But was: 2` for the undisturbed capture and for
  the late one; run 3 also on the bytes. The loop was restored from a copy and `git diff` on
  `SampleScreenRun.cs` is empty, so nothing of the experiment is in the commit.
- loop in place: 5 of 5 **passed** (17-24 s each).

**Evidence.** Fast gate **GREEN in 212.6s** and again **GREEN in 247.1s**. The whole slow suite over this
screen: `--filter "TestCategory=Slow&FullyQualifiedName~SampleScreen"` -> **96 passed, 0 failed, 1 m 42 s**,
the same 96 as T15, and `git status .github/sample-screen-references/` is empty, so no committed reference
picture moved. 240 was read off a run of the program itself before the constant was written
(`--capture --tick 120 --size 1920x1080`: `lineSegmentsDrawn` 240, `publicationTick` 120, packs
`["economicon.ui","samplescreen"]`, 16 widgets), which is what I looked at besides the tests.

**One gate run was red and its cause is not known.** Between the two greens above, one `check.ps1` came back
`RED in 151.0s`; `check.ps1` deletes its results folder (`scripts/check.ps1:183`) so the failing test was not
captured, and the only `econ-check-*` folder left from that minute holds a failure over
`samplepacks/SampleToolsModPack`, which belongs to the `goal/m5-mod-dev-mode` worktree, not this one - the
temp folder is shared by every session on this PC. The source was byte for byte identical across all five gate
runs (this change touches one slow test file, which the fast gate only compiles), so the red was not this
change. Every green run reported the 3 s fast-test limit unjudged because other sessions used 69-86% of the
PC; a run quiet enough to judge it would be red on any fast test over 3 s, but I could not reproduce it.
Recorded as a follow-up rather than a cause.

**Notes for review this change adds:** none. No test removed, renamed, skipped or loosened; no analyzer
setting, package version, CI step or golden file touched. The `Take_ALineChartHoldingPoints...` rename note
and the CI, public-API and golden notes the gate lists are all from earlier tasks on this branch.

**Follow-ups noticed** (not tasks):
- The fast gate's 3 s limit is judged only when this PC is quiet, and a run that judges it can be red where
  four busy runs are green. Worth a look at which fast test sits nearest 3 s, in a session that owns the PC.
- `SeriesOnTheChart` is written here as 2 rather than read from the opened screen's tree. A mod that adds a
  series changes the count, but this test runs the base packs only and the modded cases pin their own counts
  (`SampleScreenModChartTests`: 360 and 480), so nothing in the repo reaches the difference.

## 2026-12-26 - Adversary round 2: SHIP, all three round-1 fixes confirmed

The goal's own full check on the tip `b5945ccd` (`scripts/check.ps1 -Full`, this PC): **GREEN in 1,182.9s** -
build 107.4s, `tests (all)` 1,058.1s, guard scan 16.8s. The review's own fast gate in its scratch worktree at
the same commit: **GREEN in 195.0s**; the slow quality cases over this screen **96 passed, 0 failed** and
`tests/SampleScreen.Run.Tests` **130 passed, 0 failed**.

Verdict: **SHIP**. No finding. Round 2 confirmed only round 1's three, each by reverting the fix and watching
the guard go red:

1. **The packs a run loads (T14)** - confirmed. The old expectation put back:
   `SampleScreenBuilds_WhenOtherPacksWereLoaded_ExitsRed` **failed** on `Expected: String containing
   ""packs":["samplescreen"]"` against the real `["economicon.ui","samplescreen"]`. The order case is not a
   restatement: dropping the array index from the compared path in `.github/sample-screen-builds.ps1:120` turned
   `WhenThePacksWereLoadedInAnotherOrder_ExitsRed` red while the other two list cases stayed green. The real
   script was also probed on its own, against a report with a pack lost: it named `packs[2] = samplescreen.mod`
   and exited 1 with the pictures reported `Same`.
2. **A mod's chart lines (T15)** - confirmed. With `TheChartsOf` returning the old constant `(1, 2)`, both
   `SampleScreenModChartTests` chart cases **failed**, each on the engine's own shortage message. The room
   really comes from the opened screen: the review patched **seven** series onto the base chart from a data-only
   pack of its own and the run exited 0 with `lineSegmentsDrawn 840` (7 x 120), which no constant could cover.
   The remaining boundary still says what fell short rather than throwing: a pack patching `rowHeight` to 4 px
   gave the sample's own message naming the quads, glyph runs and glyphs it needed, exit 1, no picture, no
   stack frame.
3. **The late-frames guard (T16)** - confirmed. With the per-tick stepping loop in
   `DrawUntilTheScreenShowsTheTickAsked` deleted, all three assertions failed (the absolute 240 for the
   undisturbed capture, the absolute 240 for the late one, and the bytes); restored, the four picture cases
   pass.

The review also swept the diff since `67d82f45` for a weakened check and found none: no test removed, skipped
or loosened, no budget raised, no suppression added, no golden or baseline re-recorded, with
`.github/sample-screen-references/` untouched in that range.

**Follow-ups the round found** (not tasks; nothing the goal's own use reaches):
- `samples/SampleScreen.Run/Program.cs`'s new `catch (ArgumentException)` is broad, so an
  `ArgumentNullException` or `ArgumentOutOfRangeException` from anywhere inside a run would be reported as "the
  packs it loaded" rather than as an engine fault. Still a message and a nonzero code, never a stack trace.
- A failed frame deliberately leaves its atlas pages to the renderer (`DrawnScreen.Dispose` returns early when
  `_failed`), which is right for a process that is exiting but worth remembering if the sample ever draws two
  screens in one process.
- The run writes its report as `<capture>.json` beside the picture, so redirecting stdout to that same path
  makes the run fail on the file being in use. Only the review's own shell reached it.
- T15's follow-up stands: the table and list counts in `TheDrawList` are still sized for one table and one
  list.

**CI has not run on the tip.** The two runs on this branch are dispatches of the stale `af7740f4` (T8), which is
where T13's Mac chart failure and T14's pack-list failure were both found; both are fixed and both guards are
confirmed above. No run has been started since, because a push to a goal branch starts nothing and
`gh workflow run` is outside a session's set. The pull request this session opens brings the branch its own run,
and a failure there comes back as a task.

**Notes for review this change adds:** none; this session changed no code.

**After the hand-over, one busy-PC red and its re-run.** The stop gate's own fast check came back `RED in
384.7s` on `Economicon.Audio.Tests.MixerMusicTests.Render_ToTheEndOfATrackOfAWholeMinute_PlaysEveryFrameAnd
HoldsOnlyItsBuffers` (`held - aShortTrackHeld` 473,296 bytes against a limit of 262,144), with other programs
using 76% of this PC. Nothing was uncommitted and nothing was changed: the test passed **on its own in 2 s**
and the fast gate came back **GREEN in 201.8s** immediately after, on the same commit the full gate was green
on. It is main's test over main's audio code, untouched by this goal, and it is the second audio memory
assertion to flake on a loaded PC (round 1 saw `Ready_OverATrackFarLongerThanItsRing...` do the same at 71%).
Recorded as a follow-up for the engine, not a task here.

## 2026-12-25 - Orchestrator: main and the idle mods merged in after the review

`SceneLoadingThread` had moved to `samples/Shared/GlyphWorkThread.cs` here while the scene sample grew its reload mode on
`main`, so those uses were renamed; `SampleScreen.Run` links the two shared files `src/DrivenHost` was split into.
