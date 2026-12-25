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
