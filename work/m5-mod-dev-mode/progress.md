# Progress: mod-development mode

## 2026-12-25 - Orchestrator: what is here already
- `m5-devtools-console`, `m5-layout-files` and `m5-themes-text` are on `main`. `goal/held-measurements` is reviewed, green and on its
  way to `main`, so it is merged here: a screen's widgets are now built on any thread (`ScreenLibrary.Build`) and bound on the frame
  thread (`BuiltScreen.Bind`). A live reload of a layout should use that split.
- `goal/theme-font` is close behind: switching to a theme with another font file needs `Restyle(theme, face)`, and
  `PresentationSwitch.Begin` takes the screens to warm. Expect that shape for a reloaded theme; do not fix it here.
- `m5-sample-screen` is not on `main` yet. Only a task that needs that screen itself waits on it; use the sample scene and a
  small data-mod pack for the rest.
- Keep scratch scripts in a folder named after this goal, never at a shared name directly under `/tmp`: another lane's script
  was overwritten that way today.

## 2026-12-25 - Planned 8 tasks
Order follows goal.md's *Approach*: the switch and the off-proof first (T1), then text, themes and layouts
(T2, T3) with the error surface over them (T4), then defs through the host (T5), then the save patterns (T6),
then the data mod on three systems (T7), and the held measurements last (T8).

What the repo already gives this goal, read this session:
- The tools are composed by the game's own program, not by the engine
  (`samples/SampleScene.Run/DevelopmentToolsOverTheScene.cs`, gated by `EconomiconDevelopmentTools` in
  `samples/SampleScene.Run/SampleScene.Run.csproj`), and `tests/SampleScene.Run.WithoutTheTools.Tests`
  already proves a build that leaves them out loads no assembly of theirs. T1 turns that compile-time gate
  into a runtime one for the build that keeps the reference, and the existing test keeps proving the other
  case. CI already publishes the sample with the tools in it under NativeAOT
  (`.github/workflows/ci.yml:747`), so the goal's AOT risk is already held down; T1 keeps it that way.
- `PackWatch` (`src/Economicon.HotReload/PackWatch.cs`) already coalesces a save burst, folds an editor's
  rename-over into one edit, and restarts the watcher when the system loses track. T2 reuses it; T6 adds what
  it has not got, the file-time comparison when a burst ends.
- `PresentationSwitch` (`src/Economicon.UI/PresentationSwitch.cs`) already loads off the frame thread, warms
  glyphs over following frames and publishes a whole set with one write, and each library's `Load` stage
  publishes nothing when it reports a fault (`ThemeLibrary.Load`, `TextLibrary.Load`, `ScreenLibrary.Load`).
  That is most of "never load a half-written file" and "a mistake is safe" for the presentation side.
- `econ serve` already runs the whole def-reload loop (`src/Economicon.Cli/RunReloads.cs`: watch, prepare in
  the background, stage on the world, submit the command, record the attempt). T5's first job is to decide
  between lifting that into the engine and writing a second one; `SessionPort`'s per-tick callback
  (`src/Economicon.Host/SessionPort.cs`) is the tick-boundary seam a host would drive it from.
- The tools' screens are pack data (`packs/economicon.devtools/defs/tools.json`) with a view model of three
  text fields, so T4's message is a field and a widget, reachable by a mod like any other.

Eight tasks rather than six: the three content kinds reload by two different mechanisms (a theme and a text
are a set published by one write; a screen is rebuilt and rebound), and the def side goes through M3 and the
host instead, so each is its own vertical slice.

`m5-sample-screen` is not on `main`, so every task above uses the sample scene, its settings screen pack and a
small data-mod pack instead; no task waits on it.

## 2026-12-25 - T1: the switch, and nothing of the tools when it is off

**What changed.** Mod-development mode is now a switch of the engine's own
(`src/Economicon.Platform/ModDevelopmentMode.cs`): a player setting `economicon:mod-development`, declared
over a game's settings registry, off until something turns it on, and taking effect at the next start
(`SettingEffect.AtTheNextStart`, as A1 settled). A game's settings screen calls `TurnOn()`; a launch line
passes `--mod-development`, which the sample's program reads and turns the same switch on with, so there is
one switch and one reader of it. The sample reads it once, where it composes (`SampleSceneRun.Draw`), and
everything of the tools - their two packs, their def types, their view model, their sprite budget, their
view and their panel - now hangs off that one value instead of off the build.

**Evidence.**
- `pwsh -NoProfile -File scripts/check.ps1`: GREEN in 79.3s (build, fast tests, guard scan).
- Slow suites touched: `SampleScene.Run.WithTheModeOff.Tests` (3), `SampleScene.Run.WithoutTheTools.Tests`
  (4), `SampleScene.Control.Tests` (15), `Economicon.DevTools.Tests` (61), `Economicon.Quality.Tests`
  `~SampleSceneContent` (10) - all passed.
- Looked at it, not only at the tests: `samples/SampleScene.Run` run twice at 1024x768, tick 5. Without the
  option the report says `"developmentTools":false`, the load order is the scene's four packs alone and the
  picture is the scene. With `--mod-development --open-the-tools` the report says `"developmentTools":true`,
  the load order gains `economicon.devtools` and `economicon.ui`, 13 widget boxes and 109 characters of the
  tools drew over the scene, and the tunables panel lists `sample:scene-east-span whole 1 to 16 = 8`. The
  picture shows the time controls, the tunables panel and the console over the scene's figures and tick.
- Both runs report `"steadyFrames":4,"steadyFrameBytes":0`.

### Decision: how the mode is switched on, and how the tools stay unreached when it is off (T1, 2026-12-25)
**Options:**
- *Keep the compile-time gate alone (two builds).* What the repo had: a release build of the sample removes
  the four files that reach the tools and the reference with them, and `SampleScene.Run.WithoutTheTools.Tests`
  proves a run of it loads no assembly of theirs. It is the strongest possible "off means absent", but it
  cannot meet this goal: the goal is the tools **in a release build**, reached by a modder who did not
  rebuild the game. Kept all the same, as the comparison the allocation numbers are read against.
- *A runtime switch on the one build (chosen).* The build keeps the reference; one call composes the tools
  and nothing else in the run names a type of theirs. Microsoft's loading algorithm says a managed assembly
  is loaded by a static reference the compiler inserted, that the exact timing is unspecified and that it is
  influenced by inlining - so the design makes the load unlikely and the test is what makes it certain. The
  sample's own `Economicon.Cli.WithoutAudio.Tests` and `SdlStaysUnloadedTests` already hold the engine to
  this shape ("the frame of a host making no sound names no type of it"), so this is the repo's own way.
- *The switch itself: a process-wide static on the engine, or a declared player setting.* A static
  (`ModDevelopment.TurnOn()`) is three lines, but it is mutable static state, a settings screen could not
  say when it takes effect, and `econ settings` could not see it. The engine already declares its own player
  settings with exactly the answer this needs (`SettingEffect.AtTheNextStart`, used for the language), so
  the mode is one more of those: a game's screen sets it by the same call as the window mode, a saved file
  carries it, and nothing new was invented.

**Sources:** [Managed assembly loading algorithm](https://learn.microsoft.com/dotnet/core/dependency-loading/loading-managed)
(the trigger is a static reference; the timing is unspecified and inlining influences it);
[At what point is an Assembly or a Class Loaded?](https://nexus-security.github.io/at-what-point-is-an-assembly-or-a-class-loaded)
(a reference in a method body loads the assembly when that method is JIT-compiled, so moving it into a
method of its own defers the load until it is called); the repo's own
`src/Economicon.Host/GameHost.Audio.cs`, `tests/Economicon.Quality.Tests/SdlStaysUnloadedTests.cs` and
`tests/Economicon.Host.Tests/ReleaseBuildWithoutTheToolsTests.cs`, read this session. Experiment: a run of
the build that ships the tools, with the mode off, holds neither `Economicon.DevTools` nor
`System.IO.FileSystemWatcher` among its loaded assemblies, and its steady frames allocate 0 bytes - the same
0 the build without the tools reports.

**Chosen:** the runtime switch, as a declared player setting, with the compile-time build kept as the
comparison. `DevelopmentToolsOverTheScene.Over` is the only call of the run that reaches the tools' assembly
and the only body that names one of their types; every other mention of them is a call the mode guards.

**Smaller choices, no research needed.**
- The option is `--mod-development` over `--dev-mode` or `--developer`: it is the goal's own words, it is
  what the setting is called, and a modder is who types it. The engine holds the name
  (`ModDevelopmentMode.LaunchOption`) so every game spells it the same.
- `--open-the-tools` with the mode off draws the scene alone rather than being refused, which is what a
  release build of the sample already did with it.
- A run now draws four steady frames before it keeps one and reports what they allocated
  (`steadyFrames`, `steadyFrameBytes`): the frames a run drew before were all still loading something, so
  there was nothing to count. This is how the "0 bytes per frame" budget is read off a run with no window
  open, and both builds are held to `SampleSceneReport.BytesSteadyFramesAllocate`.

**Notes for review, and why.**
- `tests : test removed or renamed: Capture_OfADevelopmentBuild_HoldsTheToolsOwnPackInItsLoadOrder` - renamed
  to `Capture_InModDevelopmentMode_...`: what it is about changed from the build to the run.
- `.github/workflows/ci.yml : changed (CI)` - the NativeAOT publish job now runs the published binary with
  the mode on and checks it drew the tools, so a publish whose tools cannot be reached is a red job.
- `.github/gate-rest.slnf : changed (CI)` - the new test project needs a GPU device, so it joins the filter
  that holds the other such projects and stays out of the macOS one.
- `src/Economicon.Platform/PublicAPI.Unshipped.txt : changed` - declares `ModDevelopmentMode`, the goal's
  public switch.

**Follow-ups (not tasks).**
- `econ settings` does not declare the mode, so an agent cannot list or set it in a game's saved settings
  from the CLI yet. Worth a line in a later task once a game writes the setting to a file.
- `SampleSceneContentTests` no longer checks that the tools' packs load last; `ToolsOverTheSampleTests` now
  checks a run in the mode holds them, but not that they come last.

## 2026-12-25 - T2: a saved theme or text file reaching the running screen
`PresentationReload` (`src/Economicon.UI/PresentationReload.cs`) reads a running game's look and wording out
of its pack folders again. A game tells it a save settled (`SomethingWasSaved`, any thread, allocates
nothing); its frame thread then starts the read that is waiting (`BeginWhatIsDue`), which runs as the load of
the `PresentationSwitch` the game already had - off the frame thread, one read at a time, the newest save
winning - and one frame puts the whole new look and the whole new wording in use. A read that reports a fault
changes nothing and leaves the pack, file and line in the switch's `Faults`.

The wording needed one addition to reach the screen in that same frame: `TextLibrary.Load` published its set
where it read it, which for a reload is a background thread and several frames before the look arrives, so a
frame could have drawn the new wording in the old look. `TextLibrary.Prepare` reads the same defs and the same
checks and publishes nothing; `PutWhatWasPreparedInUse` is the one write, and `PresentationSwitch`'s swap
makes it beside `Choose`. `Load` is now `Prepare` and that write together, so a content load's stage is
unchanged.

**Evidence.**
- `pwsh -NoProfile -File scripts/check.ps1`: GREEN in 81.4s (build, fast tests, guard scan).
- `dotnet test tests/Economicon.UI.Tests --filter "FullyQualifiedName~PresentationReload"`: 13 passed.
  `PresentationReloadTests` (9) covers the theme save, the text save, what survives a reload, a saved mistake
  and its fix, the theme in use saved away, the folding of saves, and the pack order.
  `PresentationReloadAllocationTests` (2) and `PresentationReloadOverARealFolderTests` (1, slow) cover the
  frames and the real save.
- Looked at it, not only at the unit tests: `PresentationReloadOverARealFolderTests` saves a real file into a
  real pack folder and drives the frame loop a game in this mode runs, so a real `FileSystemWatcher` event, a
  real read and a real warming carry the change. **The save reached the screen in 300 ms** on this PC while
  the owner's other work ran - 250 ms of that is the watcher's own quiet window, so the read and the frames
  after it cost about 50 ms. The 1-second budget is held on the owner's PC in T8, with every other timing.
- Both allocation tests report 0 bytes over 2,000 frames: a frame that polls the watcher and finds nothing,
  and a frame that warms a read-in reload. The watcher's own poll is already held to 0
  (`PackWatchAllocationTests`), and so is a warming frame (`PresentationSwitchAllocationTests`).
- Two tests were checked against the bug they catch by reverting the fix: dropping the player order from the
  reload leaves the second pack's colour on screen
  (`BeginWhatIsDue_WithASecondPackTheLoadOrderPutsFirst_ReadsThePacksInThatOrderAgain` fails), and preparing
  the wording before the look is resolved leaves a refused read's wording waiting for the next switch
  (`BeginWhatIsDue_AfterAReadTheLookWasRefusedIn_LeavesNoWordingWaitingForALaterSwap` fails).

**Where the mode's reload is reachable from.** Nothing composes it yet: the engine piece and its tests are
what T2 builds, and the sample's program wires a watcher to it when T3 reloads a layout and T4 shows a bad
edit in the tools - both of those compose the same screen, so wiring it once there rather than twice is why it
waits. Its state is made to be reported: `SavesSeen` and `Reads` are counts, and the switch's own state and
faults already have a JSON report (`PresentationSwitchJson`).

**Smaller choices, no research needed.**
- `BeginWhatIsDue` takes the theme and the language per call rather than holding them: the host knows which
  look is in use and may have switched it since, and holding a copy would reload into a look nobody is in.
- The reload takes the player order beside the folders. The sample's own load passes one
  (`SampleSceneRun.OpenPacks`), and two styles of one slot settle in load order, so a reload that ordered by
  ID would resolve another look out of the same files. A test with two packs whose player order is not their
  ID order proves it.
- The themes publish into the live library during the read, before anything else can fault. No frame reads
  that library - a frame draws the resolved look the swap puts in use - so a fault after that point leaves the
  screen exactly as it was, and what the library holds is what is on disk.
- A theme the modder saved away is a fault naming the first pack folder, not the exception
  `ThemeLibrary.Resolve` throws: an edit of a pack is untrusted input, and a throw would come out of the
  frame.
- Fonts a reloaded style newly names are registered and read on the read's own thread, as the first load
  does. Textures, meshes and sounds are not reloaded (goal.md, *Scope*).

**Notes for review, and why.**
- `src/Economicon.UI/PublicAPI.Unshipped.txt : changed` - declares `PresentationReload` and the text
  library's two new members.
- `src/Economicon.UI/TextLibrary.Load.cs` passed the 400-line limit with `Prepare` in it, so its publishing
  half moved to `TextLibrary.Publishing.cs`: building the one value every thread reads, and the two ways it
  is put in use. No behavior moved with it.
- `tests/Economicon.UI.Tests` now references `Economicon.HotReload`, so one slow test can drive a real save
  through the watcher the engine already ships into a running screen. No engine presentation project
  references it (it reaches `Economicon.Sim`, which the architecture test forbids them).

**Follow-ups (not tasks).**
- `PresentationSwitch`'s swap frame is not held to 0 bytes: it writes a log line. It happens once per reload,
  not per frame, so no budget of this goal is about it; worth a number if a goal ever counts that frame.
- A game that reloads while its own content load is still reading fonts would have two threads in
  `FontLibrary.Load`, which says one thread at a time loads. No path in the repo reaches it, since a reload
  only starts once a run is drawing.

### Decision: what the mode's watcher and its presentation reload reuse of M3's pack watch (T2, 2026-12-25)
**Options:**
- *The engine owns the watcher as well, inside the tools' assembly, the game host or the UI.* It cannot, as
  the repo stands. `PackWatch` and `PackEdit` live in `Economicon.HotReload`, which references
  `Economicon.Sim` because a prepared candidate goes through the loader and the fingerprint
  (`src/Economicon.HotReload/Economicon.HotReload.csproj`), and
  `PresentationArchitectureTests.PresentationProject_ReachesNoProjectThatWritesOrOrdersSimState` forbids
  `Economicon.UI`, `Economicon.Host` and `Economicon.DevTools` from reaching `Economicon.Sim` at all. Taking
  this option means moving both types out of `Economicon.HotReload` first: into a new Sim-free project, or
  `PackEdit` into `Economicon.Content` and `PackWatch` into `Economicon.Platform` - `Economicon.Content` is
  tier L (`EconomiconSimTier`), so a file watcher cannot go there. Either move shifts public API between
  assemblies and rewrites the architecture test's own lists of projects.
- *The game's own program owns the watcher and tells the engine a save settled (chosen).* A game's program is
  held to no such rule: `samples/SampleScene.Run` already references `Economicon.Sim`, `Economicon.Session`
  and `Economicon.Net`, and it is already where the development tools are composed
  (`samples/SampleScene.Run/DevelopmentToolsOverTheScene.cs`, `questions.md` A1 of `m5-devtools-console`), so
  the mode's watcher sits beside them. `PackWatch` stays exactly as M3 shipped it, and the seam the engine
  offers names no type of it: `SomethingWasSaved()` takes nothing, because a presentation reload reads the
  whole pack set however few files changed, exactly as `ReloadPreparation.Read` does. T5 needs the same
  shape: `ReloadPreparation` hands back a `DefDatabase` candidate and a world applies it, and no engine
  presentation project may name either.

**Sources:** read this session - `src/Economicon.HotReload/PackWatch.cs` and `ReloadPreparation.cs`,
`src/Economicon.HotReload/Economicon.HotReload.csproj`, `src/Economicon.Content/Economicon.Content.csproj`
(tier L), `tests/Economicon.Quality.Tests/PresentationArchitectureTests.cs` (the rule and its project lists),
`src/Economicon.UI/PresentationSwitch.cs` and `PresentationContent.cs`. Measurement: the real save above,
300 ms from the write to the colour on screen.

**Chosen:** the game's program owns the watcher. It keeps the engine's layering as the design states it and
costs one loop in a program that already composes the tools; the move is still open if T3 to T7 make that
loop grow, and nothing written for this shape would be thrown away.

**What it reuses, and what it adds.** Reused unchanged: `PackWatch`'s coalescing of a save burst, its folding
of an editor's rename-over, its restart when the system loses track, and its 250 ms quiet window; and
`ReloadPreparation`'s rule that one read runs at a time and the newest save wins, which `PresentationReload`
keeps with two counters instead of a queue, there being nothing to carry but the fact that something changed.
Added: reading the packs again into the libraries a frame draws from, resolving the look and preparing the
wording off the frame thread, and the one frame that puts both in use. Not reused: `ReloadPreparation`
itself. It builds a `DefDatabase` candidate and measures it against `ReloadLimits`, which a presentation
reload needs neither of - no tick boundary and no fingerprint (goal.md, *Decisions already made*).

## 2026-12-25 - T3: Reload a screen's layout while that screen is open

A screen that is open is now built again out of a layout file saved while it ran, off the frame thread, and
one frame puts the tree built again on view with the focus, the scroll positions and the typed lines of the
widgets the edit left alone still in it. The tools' own screen goes down the same path, their pack being pack
content like any other.

**What was built.**
- `src/Economicon.UI/ScreenReload.cs`: `Begin` takes what the widgets of the tree on view are keeping and
  hands the build to a thread of its own; `PutOnViewWhatWasBuilt` binds what the build left and answers the
  tree to draw from then on, or null. `IsWaitingToGoOnView` is what a caller asks before it makes the
  bindings that frame will bind through, so a frame with nothing waiting allocates nothing. `Reloads` and
  `IsBuilding` are the counts a game shows beside its others.
- `src/Economicon.UI/KeptWidgets.cs` (internal): the focus, every scroll offset and every field's line, caret
  and unread change, each by widget ID. `ScreenLibrary.BuildAgain` carries it and `BuiltScreen.Bind` puts it
  back as its last step, after the bindings have shown each field the view model's own value.
- `src/Economicon.UI/ScreenLibrary.Kinds`: the widget kinds a tree of one of its screens must be made with.
- `src/Economicon.DevTools/ToolsScreen`: `BuildItAgain` and `PutOnViewWhatWasBuiltAgain`, and the tools' tree
  is now made of the library's kinds rather than of a set of its own.

**Evidence.** `pwsh -NoProfile -File scripts/check.ps1` GREEN in 137.5s (build 60.7s, fast tests 71.7s, guard
scan 5.1s). New tests: `ScreenReloadTests` (7), `ScreenReloadAllocationTests` (2), `ToolsScreenReloadTests`
(3), and `PresentationReloadOverARealFolderTests.SomethingWasSaved_WhenAnEditorSavesALayoutFile_ReachesTheScreenThatIsOpen`
(slow). The two state tests were watched failing with the carry-over switched off, and pass with it.

**Measurements.** A real editor save of a layout file reached the open screen in **297 ms** on this PC (the
slow test prints it), of which 250 ms is the watcher's own quiet window; the budget is one second. The frames
a build runs under allocate **0 bytes** over 2,000 measured frames, and so do the frames with nothing waiting.
The one frame that binds the tree built again is not held to zero: it makes that screen's bindings and its
widgets' state, which is what opening a screen costs, and it happens once per reload rather than per frame.

**What was looked at.** `econ content validate packs/economicon.devtools --json` reads the tools' pack clean
(36 engine defs, every field with its pack, file and line). The same verb over a copy of that pack whose
console layout names a kind nothing registers answers `1 fault` and
`economicon.devtools/defs/console.json:21:52: unknown-widget-kind: ...`, which is the stage a reload runs and
the pack, file and line a saved mistake is reported with.

**Decisions.**
- Chose a fresh tree per reload over emptying and filling the tree on view: `ScreenLibrary.Build` empties its
  tree and leaves it refusing to be laid out or drawn until it is bound, so a build off the frame thread into
  the tree being drawn would throw out of every frame it ran under. Taking the contents over afterwards is no
  better: `BoundValues` keeps the tree each bound command belongs to, so widgets bound against one tree may
  not be moved into another. `src/Economicon.Cli/ScreenOpenUnderLoad.cs:308` already builds into a tree of its
  own, so this is the path the repo had.
- Chose to put the kept state back at the end of `Bind` over leaving it to the caller: a bound field is shown
  the view model's value while it binds, so anything put back before that would be written over.
- The caret and the field's unread change go back with the typed line, beyond the three the goal names
  (goal.md, *Agents decide*): a player mid-word would otherwise find the caret at the end of the line and the
  game's view would never read what they had typed.
- `ToolsScreen` took an `inTheBackground` of its own, as `PresentationSwitch` and `ScreenReload` have: a game
  with a loading thread hands that in, and a test waits for it rather than sleeping (sleeping is banned).

**Notes for review, and why.**
- `src/Economicon.UI/PublicAPI.Unshipped.txt : changed` - declares `ScreenReload`, its five members and
  `ScreenLibrary.Kinds`.
- `src/Economicon.DevTools/PublicAPI.Unshipped.txt : changed` - declares the tools' two new methods and the
  ctor's new optional `inTheBackground`.

**Follow-ups (not tasks).**
- Nothing yet drives either reload from a frame loop in the sample's program: T4 composes the tools' screen
  and shows a bad edit in them, and wires the watcher there (the T2 decision said it would wait for whichever
  of T3 and T4 came to that file first; T3 needed no program change to prove any of its own items).
- Whoever registers the tools' screen with the control API must make its `ScreenReads` from `ToolsScreen.Tree`
  per request, not keep one: a reload hands over another tree. Nothing in the repo registers it yet.
- `ScreenReload` reports nothing when a saved layout renamed or removed the screen on view; it leaves it on
  view and answers false. T4 is where a fault reaches the tools.

## 2026-12-25 - T4: Show a bad edit in the tools and clear it when it is fixed

A reload that is refused now leaves something behind: the tools show the pack, the file, the line and the
reason in a widget of their own pack while the content in use goes on being drawn, a reload that reaches the
screen clears that message, the log holds one line per refused read naming the same place and reason, and a
run's reloads read as JSON with no window open.

**What was built.**
- `src/Economicon.UI/PresentationReload.cs`: `TakeWhatTheReadLeft` takes the outcome of the read that
  finished, on the frame thread, and answers whether what is to be shown moved; `TheLastFault` is the first
  fault of the last refused read and stays until a read reaches the screen; `Reloads` counts the reads that
  did. A frame with nothing finished takes nothing and allocates nothing.
- `src/Economicon.UI/PresentationReloadJson.cs`: the whole report in one call - `savesSeen`, `reads`,
  `reloads`, `fault` (the content error as every other report writes one) and `inUse` (the theme, language and
  style count, written by `PresentationSwitchJson`'s own writer, now `internal` so one shape serves both).
- `src/Economicon.UI/PresentationSwitch.cs`: the refusal's log line now names where the first fault is and
  what it says, not only how many there were.
- `src/Economicon.DevTools/ToolsScreen.cs` and `ToolsView.cs`: `ShowWhatAReloadReported(ContentError?)` writes
  the message into the tools' own bound value `fault`, or clears it, and answers whether it changed; told the
  same fault again it writes nothing.
- `packs/economicon.devtools/defs/tools.json`: the view model declares `fault`, and
  `economicon.devtools:reload-fault` is the text widget it is bound to, at the top of the panel. The panel is
  730 logical pixels tall rather than 700, which is the 24-pixel strip and its gap; the tests that lay the
  tools out were given the same number.
- `testmods/packs/testpack-devtools-restyle-mod/defs/tools.json`: the restyle mod patches that widget's style
  class, which is how a data mod restyles the message like any other widget of theirs.

**Evidence.** `pwsh -NoProfile -File scripts/check.ps1` GREEN in 181.2s (build 78.1s, fast tests 95.5s, guard
scan 7.6s). New tests: `ToolsReloadFaultTests` (4, the message read out of the tree the control API answers),
`PresentationReloadTests.TakeWhatTheReadLeft_*` (3) and
`BeginWhatIsDue_AfterAReadWasRefused_WritesOneLogLineNamingThePackFileLineAndReason`,
`PresentationReloadJsonTests` (3), `ToolsFrameAllocationTests.AFrameOfTheTools_ShowingTheMistakeTheyWereAlreadyShowing_AllocatesNothing`,
and the slow `PresentationReloadOverARealFolderTests.SomethingWasSaved_WhenAnEditorSavesAMistakeAndThenFixesIt_ReportsBothToAnAgentAsJson`,
which saves a broken theme file in a real folder, waits for the watcher and the read, reads the report, saves
the file fixed and reads it again. Slow tests run here: that one and the six of `ToolsOverTheSampleTests`
(8s), which draw the tools over the sample and so cover the taller panel.

**Measurements.** The frames of a game in mod-development mode still allocate **0 bytes** over 2,000 measured
frames with the watcher running and over the frames a reload warms in (`PresentationReloadAllocationTests`,
which now takes the read's outcome every frame as well), and 200 measured frames of the tools showing the
mistake they are already showing allocate **0 bytes**. One mistake costs one string, built on the frame the
message changes and not on the frames after it.

**What was looked at.** `econ content validate packs/economicon.devtools --json` reads the tools' pack clean
with 37 engine defs (36 before), and `econ content def packs/economicon.devtools --id
economicon.devtools:reload-fault --json` answers the new widget with its binding `fault`, its holder and its
place in `defs/tools.json`, which is the pack a mod patches. The message itself was read as an agent reads
it, out of the `ui:tree` the control API answers, in the new tests.

**Decisions.**
- The message is kept by the tools and only written on the frame it changed, rather than read off the switch
  every frame: `PresentationSwitch.Begin` empties its faults, so a message read from there would blink out
  for the length of every later read (questions.md, A4).
- The first fault of a read, not all of them: a content load stops at the stage that found one, so the faults
  of one read all belong to that stage, and the first is the one to fix first. The whole list stays on the
  switch for whoever wants it.
- `ContentError.ToString` is the message: the pack, the file, the line, the kind and the reason, in the exact
  shape `econ content validate` prints, so a modder reads the same line in the tools and in the tool.
- Chose a fault strip at the top of the panel over the bottom: it is where a modder who has just saved is
  looking, and the strips under it keep the heights they had.

**Notes for review, and why.**
- `src/Economicon.UI/PublicAPI.Unshipped.txt : changed` - declares `PresentationReloadJson`, `Reloads`,
  `TheLastFault` and `TakeWhatTheReadLeft`.
- `src/Economicon.DevTools/PublicAPI.Unshipped.txt : changed` - declares `ShowWhatAReloadReported`.

**Follow-ups (not tasks).**
- No program the repo ships drives a presentation reload yet, so the report is written by the engine and read
  by this goal's tests rather than by a run of the sample (questions.md, A5). T7 is where the sample's own
  program drives one - it has to, to edit a data mod's layout while it runs - and where its report nests what
  `PresentationReloadJson` answers.
- The one line a game's frame loop needs (take what the read left, and tell the tools when it moved) is not
  written anywhere in the repo yet; it lands with that wiring.
- `RestyledToolsTests`'s own summary still says the mod patches one widget of the tools; it patches two now.
