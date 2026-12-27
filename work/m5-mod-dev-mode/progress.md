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

**Measured in Debug only, and wrong in Release (corrected by T9, 2026-12-25.)** The experiment above was run
in the `Debug` configuration, which the fast check builds; `check.ps1 -Full` and CI build `Release`, and
*Done when* item 2 is about the build a game ships. In `Release` the compiler inlined three bodies that name
a type of the tools into the bodies that decide whether to call them, so a mode-off run loaded both
`Economicon.DevTools` and `Economicon.HotReload`. The assembly name in the experiment is wrong too: the
watcher's assembly is `System.IO.FileSystem.Watcher`. The claim as it now stands, measured in `Release`, is
in the T9 entry below; the three bodies carry `[MethodImpl(MethodImplOptions.NoInlining)]`.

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

## 2026-12-25 - T5: Reload game values through the game host at a tick boundary

A game host now reloads its own packs: a value saved in an unpacked pack folder of a running host is read in
the background, staged, and swapped at a tick boundary, so the world ticks on the new value from that tick
on; a reload the engine's limits refuse leaves the world on the content it had and says why in the tools and
in the log; and the driver that does it is engine public API, reached by the sample's own program the way any
game would.

**What was built.**
- `src/Economicon.HotReload/PackReloads.cs` and `PackReload.cs`: the reload driver `econ serve` already ran,
  lifted out of the CLI and made public (it was `RunReloads`/`RunReload` there). A game's program calls
  `PackReloads.Over(world, log, packs, modules, limit, loadOrder)` while its world is built and runs
  `TickClosed` after every tick that closed; the driver watches the folders, prepares candidates off the tick
  loop, stages what the limits allow and answers the command payload to submit. New beside the move:
  `WhyTheWorldKeptItsContent`, the reason the last refused reload gave, written as each reload is recorded
  and read by whatever draws.
- `src/Economicon.Core/StateListing.cs`: moved out of the CLI (it was `Economicon.Cli/StateListing.cs`) and
  made public, because the driver's `Page` answers one.
- `src/Economicon.HotReload/ReloadPreparation.cs`: a preparation now takes the order its host read its packs
  in and reads its candidate in that same order. Without it every candidate of a host whose load order is not
  the ID order moves every def to another slot and is refused (see below).
- `src/Economicon.DevTools`: `ToolsScreen.ShowWhyTheWorldKeptItsContent` and a `kept` value on the view
  model, drawn in a new widget `economicon.devtools:reload-kept` of the tools' own pack. The panel grew from
  730 to 760 pixels for it (a column puts a 6 pixel gap between its children, so a 24 pixel strip costs 30).
- `samples/SampleScene.Run`: the sample's program drives the engine's driver. Its world is now built on the
  content its packs were read into (`SceneContent`), its tools step takes the world and the session's submit
  (`WhileTheWorldIsBuilt`) and answers the step the simulation thread runs after every tick, and its report
  carries `packReloads` and `contentKept` (`ReloadsSeen`).
- `src/Economicon.Testing/WatchFolder.cs`: moved out of `tests/Economicon.HotReload.Tests` and made public, so
  the host tests use the same real temporary folder the hot-reload tests do rather than a copy.

**Evidence.** `pwsh -NoProfile -File scripts/check.ps1`: GREEN in 175.1s (build 11.6s, fast tests 143.3s,
guard scan 20.2s). Slow tests run explicitly: `GameHostReloadsItsPacksTests` 2/2 (3s), the hot-reload project's
slow tier 5/5 (2s), `SampleScene.Run.Tests` 77/77, `SampleScene.Control.Tests` 4/4, `SampleScene.Run.WithoutTheTools.Tests`
4/4, `SampleScene.Run.WithTheModeOff.Tests` 3/3. The tests that hold the acceptance items:
`SomethingWasSaved_WhileAHostTicksOnTheWatchedPack_TicksOnTheNewValueFromATickBoundaryOn` (the world reads the
old value, then the saved one from the swap on),
`SomethingWasSaved_WhenTheEnginesLimitsRefuseIt_KeepsTheContentAndSaysWhyInItsOwnWords` (the refusal's own
reason, the content kept), the three of `ToolsReloadFaultTests` for the new strip (shown beside the fault
message, cleared when a reload goes through, nothing moved when the same reason is written again),
`Begin_WithAnEditOfPacksAHostReadInItsOwnOrder_PreparesTheCandidateRatherThanRefusingIt` for the load order,
and `econ serve`'s own 16 reload tests, which pass unchanged.

**What was looked at.** The sample was run as a modder runs it, in mod-development mode with the tools open:
`--control` serving a run folder, `econ call world:resume --run ...` to let it tick, a `"count": 1` edited to
`"count": 7` in the base pack's `defs/things.json` in the build output, then `econ call host:stop`. The run's
report came back `packReloads: 1, contentKept: null` - the reload applied through the real host. Before the
load-order fix below the same run reported `packReloads: 1` with `contentKept` reading "A reload cannot move
an existing def ID to another slot: sample.sound:chime, ... and 71 more", which is how the defect was found.
A capture run at 1024x768 with the tools open draws them as before (13 quads, 109 glyphs, 8 figures).
`econ content validate packs/economicon.devtools --json` reads the tools' pack clean with 38 engine defs (37
before) and `econ content def packs/economicon.devtools --id economicon.devtools:reload-kept --json` answers
the new widget with its binding, its holder and its line in `defs/tools.json`.

### Decision: lift the reload driver `econ serve` runs into the engine, or write a second one for the host (T5, 2026-12-25)
**Options:**
- *A second driver in the host.* `GameHost` would grow its own watcher, preparation and staging, shaped for
  the session port it already has. Nothing would move, but the two drivers would then drift: every rule about
  what a reload may do (one peer, a quiet window, a superseded candidate) would be written twice, and a game
  would get whichever the host's copy implemented.
- *Lift the CLI's driver into the engine (chosen).* `RunReloads` in `src/Economicon.Cli` already did the whole
  job: `PackWatch` over each folder, `ReloadPreparation` off the tick loop, `World.StageReload` and the reload
  command. Reading it (`RunReloads.cs`, `ScenarioRun.Orders.cs`) and the host's seam (`SessionPort`'s
  `takeEvents`, which the simulation thread runs after every tick that closed) showed nothing in it was the
  CLI's: the one CLI-shaped thing was a constant for "one peer on this machine". Lifting it makes the thing
  the goal asks for - a driver any game's program can reach - out of code that is already proven by 16 tests,
  and leaves `econ serve` running the same driver as every game.
**Sources:** the repo itself, opened this session: `src/Economicon.Cli/RunReloads.cs`,
`src/Economicon.Cli/ScenarioRun.Orders.cs`, `src/Economicon.Host/SessionPort.cs`,
`src/Economicon.Host/SimulationDriver.cs`.
**Chosen:** lifted, as `Economicon.HotReload.PackReloads`. `econ serve` now drives the engine's driver, and
its reload tests pass unchanged.

**Decisions.**
- A strip of its own for the refusal, not the fault strip T4 added: a presentation fault and a def-reload
  refusal can be live at once, are written by different sources on different schedules, and have different
  shapes (a refusal names no file or line). One slot would show whichever was written last.
- The host test lives in `tests/Economicon.Host.Tests`, which already composes a real `GameHost` with a real
  `PlaySession` over real packs; the hot-reload helpers it needs (`LoadedContent`, `WatchingModule`) are
  linked in the way the repo already links test helpers across projects, and `WatchFolder` moved into
  `Economicon.Testing` rather than being linked a third time.
- The sample's world is now built on its packs' content, which it was not before. A world on
  `DefDatabase.None()` has nothing a reload could swap, so the mode could not have been shown working; and
  the moddability rule wants the sample's own content read the way a mod's is (questions.md, A6).
- The load order is a parameter of the preparation, not a default: `econ serve` loads with no player order
  and passes none, so its behavior is unchanged, while a game that loads in its own order passes it
  (questions.md, A7).

**Notes for review, and why.**
- `src/Economicon.Core/PublicAPI.Unshipped.txt : changed` - declares `StateListing<T>`, which the engine's
  driver answers a page of and which was CLI-internal before.
- `src/Economicon.HotReload/PublicAPI.Unshipped.txt : changed` - declares `PackReloads` and `PackReload`, the
  lifted driver, and the preparation's new load-order parameter.
- `src/Economicon.Testing/PublicAPI.Unshipped.txt : changed` - declares `WatchFolder`, moved there so two test
  projects share one real temporary folder.
- `src/Economicon.DevTools/PublicAPI.Unshipped.txt : changed` - declares `ShowWhyTheWorldKeptItsContent`.

**Follow-ups (not tasks).**
- `ServedScreenshotTests.Screenshot_OfARegisteredView_WritesThatViewsPictureIntoTheRunFolder_AtTheSizeAsked`
  failed once at the start of this session while other programs used 80% of the PC, and passed alone in 889ms.
  It predates this goal and nothing in it was touched; it is load-sensitive, not a regression.
- A reload is not checked against the game version the packs declare; neither is a presentation reload. A pack
  whose `gameVersions` stopped matching between a load and a save would still be read.
- The sample serves no reloads query over its control API, so an end-to-end test of the sample's own reload
  has nothing to poll (sleeping in a test is banned) and would have to edit packs in the build output. T7
  needs that query anyway - it edits a data mod's layout live - so the test lands with it.
- The restyle mod patches the tools' panel but not the new strip, as it did not patch T4's either.
- `PatchedContentLoadTests.Profile_PatchedLoad_StaysWithinTheMeasuredLiveMemoryCeiling`, a slow test of the
  CLI, fails on this branch (peak live 46,969,872 bytes against a ceiling of 33,400,000) **and on `origin/main`
  at the same size** (46,969,296 bytes, run from a temporary worktree of main this session). Nothing of this
  goal touches `src/Economicon.Content`, the loader it measures, and the number is the same on two runs, so it
  is not load on the PC. It is a memory budget, so only the owner re-records it: the full check and CI will be
  red on this until he decides. Everything else of the CLI's slow tier passes (263 of 264).

## 2026-12-25 - T6: Give one complete reload for a save however an editor writes it

A save is now one reload however an editor writes it: a file written in pieces over longer than the quiet
window stays one edit until the writer lets the file go, a change the file system never raised an event for is
found by comparing sizes and write times when a burst ends, and several files saved at once still come out as
one edit naming them all.

**What was built.**
- `src/Economicon.HotReload/PackSweep.cs` (new): what a pack folder's files looked like when the last edit went
  out and what they look like now. It takes a sweep (one `DirectoryInfo.EnumerateFiles` walk, whose `FileInfo`s
  carry size and times already, so reading them asks the file system nothing more), answers what changed
  besides what the events named, and answers whether somebody still has one of those files open for writing.
  The files already in the folder when a watch starts are its baseline, so the first save of a run names what
  was saved and not the whole pack.
- `src/Economicon.HotReload/PackWatch.cs`: when the quiet window expires the burst is swept rather than simply
  settled. A burst whose changed files include one somebody is still writing stays open with its window
  started again, so the rest of that save joins the same edit; past `WaitForAWriterAtMost` (2 s) it settles
  anyway and the read reports the file it could not read. The sweep runs on the host's poll, never on the file
  system's thread. PackWatch went over the 400-line limit when the sweep lived in it, which is why the sweep is
  its own type.

**Evidence.** `pwsh -NoProfile -File scripts/check.ps1`: GREEN in 252.1s (build 99.9s, fast tests 144.5s, guard
scan 7.6s), with the PC 82% busy. Slow tests run explicitly: `Economicon.HotReload.Tests` 49/49,
`Economicon.UI.Tests` reload tests 22/22, `GameHostReloadsItsPacksTests` 2/2, the CLI's 16 reload tests. The
tests that hold the acceptance items, one per item:
- `TryTakeEdit_ForSeveralEventsOnOneFileInsideTheQuietWindow_ReportsOneEditNamingItOnce` and
  `TryTakeEdit_WhileAnEditorWritesAFileInPieces_ReportsItOnlyOnceTheWholeFileIsOnDisk` (slow, a real watcher
  over a real folder: nothing is reported while the handle is open, and what is on disk when the edit comes is
  the whole file) - a save written in several steps, read whole.
- `TryTakeEdit_ForATemporaryFileRenamedOverTheOriginal_ReportsOneEditNamingTheFileSaved` (already there) - a
  rename over the old file.
- `TryTakeEdit_ForEventsInsideTheQuietWindow_ReportsOneEditNamingEveryFile` (already there) - many files at once.
- `TryTakeEdit_WhenTheBurstEndsAfterAFileChangedWithNoEventForIt_ReportsThatFileToo` - write times compared
  when a burst ends.
- `TryTakeEdit_WhileAFileOfTheBurstIsStillOpenForWriting_ReportsNothingUntilTheWriterIsDone`,
  `TryTakeEdit_ForAWriterThatKeepsWritingPastTheQuietWindow_ReportsOneEditForTheWholeSave` and
  `TryTakeEdit_WhenAFileStaysOpenForWritingPastTheWait_ReportsTheEditAnyway` - a file still being written is
  never read as content.
Each new test was run against the mechanism switched off and fails there; `TryTakeEdit_ForAFileUntouchedSinceTheWatchStarted_ReportsOnlyWhatChanged`
fails when the baseline sweep is removed.

**What was looked at.** The sample was run as a modder runs it - `--mod-development --open-the-tools --control`
over a run folder, `econ call world:resume`, an edit in the base pack of the build output, `econ call host:stop`
- three times:
- Two def files saved at once (a count in one, a count in another, each written to a sibling file and renamed
  over the original): `packReloads: 1, contentKept: null`. One reload for the pair.
- One def file written in two pieces 1.5 s apart with the handle held open between them: `packReloads: 1`.
- The same slow save **before** the burst-level fix: `packReloads: 2`. That is how the defect was found - the
  first version held the settled edit back rather than the burst, so the second half of the save opened a
  second burst and the world reloaded twice for one save. Nothing in the test suite had caught it, because the
  tests drove one burst; `TryTakeEdit_ForAWriterThatKeepsWritingPastTheQuietWindow_ReportsOneEditForTheWholeSave`
  is the test for it now.

### Decision: how to tell that a save has finished (T6, 2026-12-25)
**Options:**
- *Poll the file's size until it stops changing.* What chokidar does: `awaitWriteFinish`, "hold add / change
  until the file size has stayed constant for stabilityThreshold ms, checked every pollInterval ms", enabled as
  `{ stabilityThreshold: 2000, pollInterval: 100 }`. It cannot tell a pause in a chunked write from the end of
  one, and it needs its own timer; the quiet window already is such a timer for the events that do arrive.
- *Ask the file system who holds the file (chosen).* Opening the file for reading while denying a writer fails
  exactly while another handle has write access, which is what an unfinished save is. It is an answer, not an
  estimate, and it costs two opens per changed file at the end of a burst. fsnotify's README says nothing about
  this at all, and neither library tries an exclusive open, so there is no prior art against it.
**Sources:** https://github.com/paulmillr/chokidar (README: the `awaitWriteFinish` option, its defaults and
"By default add / change fire as soon as a file appears or changes, which for large or chunked writes can be
before the write is finished"; and the polling backend's comparison of "size, modification time, existence"),
https://github.com/fsnotify/fsnotify (README and FAQ: nothing on partial writes beyond the atomic-rename
pattern). Measured here, over a folder of 10, 100 and 1000 files on this PC while other programs used most of
it, each file freshly written: one sweep 0.4 / 0.4 / 1.4 ms on average and 1.5 / 1.1 / 4.1 ms at worst; the two
opens 2.7 / 0.9 / 0.3 ms on average and 6.6 / 5.8 / 2.4 ms at worst.
**Chosen:** ask who holds the file, and compare sizes and write times for what no event named. The two
together need no new timer: the quiet window ends the burst, the sweep says what moved, the open says whether
to wait.

**Decisions.**
- The sweep and the opens happen on the host's own poll, not on a thread of their own, because that is where
  the watch already does its work. Up to about 5 ms on a thousand-file pack is a tick the simulation thread
  spends at the moment of a save, and the frame never waits on the sim; whoever polls a watch for presentation
  reloads must do it off the frame thread, which is written on `PackWatch` itself for the task that wires it.
- Only the files that changed are asked about, never every file of the pack: one nobody touched cannot be
  half-saved, and an open per file would cost a 1000-file pack over a tenth of a second.
- The file system's own event thread still settles a burst that outlived its window, and still does so without
  a sweep: it must stay short, and a host polls far more often than that path is reached.

**Follow-ups (not tasks).**
- A change no event is ever raised for is found only when some later burst ends, which is what the goal asks
  for ("also compare file times when an event burst ends"). A watch that never sees another event never sweeps
  again.
- An in-place write that changes neither a file's size nor its write time is not noticed, the same boundary
  chokidar's own stat comparison has.
- The two tests that assert nothing is reported for a moment pass by waiting rather than by a signal, so on a
  PC too busy to settle a burst in that time they prove less than they say. The fast test with the driven clock
  is the exact one; the slow test is the wiring.

## 2026-12-25 - T7: Edit a data mod's layout live, on all three systems

**What changed.** The sample's modded run in mod-development mode now loads a data-only pack of its own,
`samples/SampleToolsModPack` (`sample.tools.mod`, no code, depends on the tools' pack), which patches the text
of the tools' console heading. The run watches every pack folder it opened and feeds what was saved to the
engine's presentation reload: `samples/SampleScene.Run/PresentationReloadOverTheScene.cs` holds one
`PackWatch` per root, a `PresentationSwitch` reading on a thread of its own, and the one per-frame step
(`TakeWhateverWasSaved`) the tools' input step calls. The tools also answer the control API's screen methods
now (`ui:tree`, `ui:click`, …), so an agent reads what a saved edit did to a running screen without a window,
and the run's report carries the engine's own reload numbers under `presentationReloads`. A run can be pointed
at a copy of its packs with `--content <folder>`, so nothing that edits pack files has to write into the build
output.

**Evidence.**
- `pwsh -NoProfile -File scripts/check.ps1` → `GREEN in 221.6s` (build 90.3s, fast tests 115.3s, guard 15.9s).
- `DataModReloadedOverTheSampleTests`: `SavedLayoutOfADataMod_WhileTheSampleRuns_ShowsOnTheScreenItPatches`
  and `SavedMistakeInADataMod_WhileTheSampleRuns_NamesThatModsOwnPackFileAndLine`, both passing (slow tier).
- `ContentValidateSampleToolsModTests`: the mod loads clean beside the tools' pack, and a broken edit of it is
  reported as `sample.tools.mod`, `defs/tools.json`, line 5, `wrong-field-type` - the mod's own file, not the
  pack it patches (acceptance 3).
- `ToolsOverTheSampleTests`: the data mod is last in the load order of a modded run in the mode, absent from a
  modded run without it, and `Capture_WithTheToolsOpenInTheMode_AllocatesNothingOverItsSteadyFrames` holds the
  mode's per-frame step to 0 bytes.
- `.github/sample-reload.ps1`, run here against the Release build: `held: a data mod's layout edited live`,
  with the saved layout at 1269 ms, the saved mistake at 2114 ms and the file saved fixed at 1461 ms, each
  number including a whole `econ` client process per poll (acceptance 2's step; it runs on every machine with
  `captures` set, which is Windows, Linux and macOS).
- Acceptance 4: the game repo's full gate against this branch, `EngineRoot` pointed at this worktree by
  environment variable, `GREEN in 44.6s`, with `git status` in `tradegame-game` clean.
- Looked at, not only tested: a run with `--mod-development --variant modded --open-the-tools --control`
  answered `ui:tree` with `economicon.devtools:console-heading | Console, from the sample's mod`; after a save
  of the pack file it answered the new words; after a save of `"text": 7` the fault strip read
  `sample.tools.mod/defs/tools.json:9:24: wrong-field-type: text was wanted, a number is here` while the
  heading kept the content in use; a save that fixed it cleared the message.

**Timings.** The live edit took 1029, 1665 and 2645 ms over three Release runs of the test on this PC (and
1510 ms in Debug), and 1269 / 1461 ms over the CI script. The goal's budget is 1 second and goal.md's
*Performance* section measures every timing of this goal on the owner's own PC, which T8 does and which is
held by his 2026-12-22 pause; what the test and the script print is the number of the machine that ran them,
with no limit attached. A quarter of that second is the watcher's own quiet window; the read of the ten pack
folders a modded run in the mode opens is most of the rest (`econ content validate` over ten folders takes
about 0.8 s of wall clock on this PC, process start included), and every reading of the screen here is a whole
client process.

**Decisions.**
- *Where the live-edited pack lives.* Its own shipped sample pack, loaded only when the run is both modded and
  in mod-development mode, rather than a test pack under `testmods/`: the sample's pack list is closed, and the
  pack this patches - the tools' own - exists only in that mode. Its folder is the pack root (like the scene's
  look pack), so the CLI's `samples/*/pack` discovery cannot pick it up with the simulation modules alone.
- *Which pack declares the language.* `packs/economicon.devtools/defs/texts.json`. A presentation switch
  refuses a language no loaded pack declares (`PresentationSwitch.RefuseALanguageNoPackDeclares`), and no
  shipped pack declared one. The tools' pack is loaded only by a run that composes the tools, which registers
  the UI def types itself, and by the CLI, which registers everything - so nothing else had to change but the
  engine's own tools tests, which now register the language and text def types as a game's host does.
- *How the three systems are covered.* `.github/sample-reload.ps1` drives the same live edit against the
  sample as a child process over `econ call`, under `matrix.captures`. The suite's own case starts the run
  inside the test process, which macOS cannot do: a device is made on the main thread there, which is why
  `SampleScene.Control.Tests` is not in `.github/macos-gate.slnf`.
- *The theme id is read once.* `ToolsScreen.Theme` builds a fresh `NamespacedId`, which allocates two
  substrings; reading it every frame cost the steady frame 384 bytes over 4 frames against a budget of 0. It is a
  field now, and the allocation case above fails if that is reverted.

**Notes for review (reasons).**
- `samples/SampleScene.Run/SampleScene.Run.csproj:33` - the new reload wiring reaches the tools, so a release
  build of the program (`EconomiconDevelopmentTools` off) compiles no line of it, as it compiles none of the
  other four files that do. `SampleScene.Run.WithoutTheTools.Tests` is that build and excludes it the same way.
- `.github/sample-reload.ps1`, `.github/workflows/ci.yml` - the new step and its script: the live edit on
  Windows, Linux and macOS (acceptance 2).
- `samples/SampleScene.Presentation/PublicAPI.Unshipped.txt` - `SamplePacks.ToolsModId` and `ToolsModIn`, the
  name and folder of the new sample pack, which the run and the tests both name.
- `src/Economicon.DevTools/PublicAPI.Unshipped.txt` - `DevelopmentTools.AtMilliseconds`, which the control
  API's screen methods need to answer a click at the time the tools measure.

**Follow-ups (not tasks).**
- Every reading of the screen in the CI script is a whole `econ` process, so the milliseconds it prints are
  the save's own time plus a poll. A control method that waits for the next reload would measure the save
  itself.
- The sample starts a thread per read (`OnAThreadOfItsOwn`). A modder saving over and over in one second
  starts one per save; nothing pools them, which is fine for a development run and would not be for a game.
- `SampleTunables.cs` is left out of a release build by the project but not by
  `SampleScene.Run.WithoutTheTools.Tests`, which excludes four files where the project removes five. It
  compiles either way today.

## 2026-12-25 - Adversary round 1

**Verdict: FIX FIRST.** Three blocking findings, seven notes, three risks. The reviewer's own check run was
`GREEN in 354.3s` on the fast tier and green on every slow tier it ran in Release except the one below.

**The full gate here, on `edd463e6`: RED in 1,711.1s.** Build ok, guard scan ok (11 notes, each with a reason
in this file), one test failed: `Run_WithTheModeOff_LoadsNeitherTheToolsAssemblyNorAFileWatcher`. That is
finding 1, found independently by the gate and by the reviewer.

**Finding 1 (goal gap, blocking) - "off means absent" is a Debug-only result.** A *Release* build of the
sample with the mode off loads `Economicon.DevTools` (and `Economicon.HotReload`). The same test passes in
Debug, which is the configuration the fast check builds, so every session of this goal saw it green; Release
is what `check.ps1 -Full` and CI build, and it is the configuration *Done when* item 2 names ("a test on the
release build"). The reviewer's probe over `AppDomain.CurrentDomain.AssemblyLoad` named the trigger: the
Release JIT inlines `DevelopmentToolsOverTheScene.ThePacksItAdds`, whose body names `ToolsScreen.PackFolder`,
into `SampleSceneRun.ThePacksTheToolsAdd` (`samples/SampleScene.Run/SampleSceneRun.cs:128`), which runs with
`inModDevelopment: false`. `[MethodImpl(NoInlining)]` on `OpenTheToolsAndDrawUntilTheyAre` did not fix it. The
T1 decision record's experiment and the comment at `samples/SampleScene.Run/SampleScene.Run.csproj:25-27` both
claim this holds and were measured in Debug only. **Task T9.**

**Finding 2 (bug, blocking) - the "still being written" probe is Windows-only.**
`PackSweep.SomebodyIsStillWriting` (`src/Economicon.HotReload/PackSweep.cs:131`) asks
`CanBeRead(path, FileShare.ReadWrite) && !CanBeRead(path, FileShare.Read)`, which only tells the two apart
where the OS denies by share mode. On Linux and macOS .NET maps every `FileShare` but `None` to an advisory
`LOCK_SH`, so the second probe always succeeds and the method always answers false: a chunked save is read
half-written, and the four tests that assert the behavior fail there. Source the reviewer opened this session:
dotnet/runtime `release/10.0`,
`src/libraries/System.Private.CoreLib/src/Microsoft/Win32/SafeHandles/SafeFileHandle.Unix.cs` ("This is only
advisory locking. FileShare.None implies an exclusive lock ... and all other modes use a shared lock"). The
repo already knows this shape: `tests/Economicon.Reports.Tests/HeldMarker.cs:36-46` holds a file by share mode
only `if (OperatingSystem.IsWindows())`. No CI run exists for this branch, so nothing has exercised Linux or
macOS; *Done when* items 6 and 8 cannot pass as written. A9's "two asks" reasoning needs the same platform
note. **Task T10.**

**Finding 3 (untested, blocking) - the "no file watcher" check can never fail.**
`tests/SampleScene.Run.WithTheModeOff.Tests/ModeOffCostsNothingTests.cs:43` names the watcher's assembly
`System.IO.FileSystemWatcher`; it is `System.IO.FileSystem.Watcher`. A mode-off run that opened a watcher
would still pass. The behavior is right (the Release assembly list above holds no watcher assembly either) -
the proof of it is not. **Folded into task T9**, which rewrites that test anyway.

**Also found, and now not red:** `PatchedContentLoadTests.Profile_PatchedLoad_StaysWithinTheMeasuredLiveMemoryCeiling`,
which T5's follow-ups recorded as failing on this branch and on `main` at ~46.97 MB against a 33.4 MB ceiling,
**passed** in this session's full gate and again on its own in Release (2 s). It measures peak live memory, so
it was the busy PC of that session, not the branch and not `main`. No owner decision is needed on it; the
earlier follow-up is superseded.

**Notes and risks taken as follow-ups (not tasks).**
- `samples/SampleScene.Run/PresentationReloadOverTheScene.cs:135` polls `PackWatch.TryTakeEdit` on the frame
  thread, which `PackWatch`'s own remarks and this file's T6 entry say must happen off it, and the method's
  doc claim "it reads no file itself" is wrong for the settling poll. Measured by the reviewer over a
  1000-file pack folder (Release, this PC): settle median 1.504 ms, p99 5.319 ms, max 7.482 ms and 513,992
  bytes on the frame thread per settle; a quiet poll is 0.000 ms and 0 bytes. Today's packs hold 2-8 files
  (~0.4 ms), so no budget of this goal is crossed, and the budget runs on the owner's PC in T8.
- `PackWatch.OpenOrExtendTheBurst` settles a burst that outlived its window without `_sweep.Remember()`, so
  the next settled edit names that burst's files again: one extra prepared def reload and an edit naming
  files already reloaded. Only the outlived-burst path reaches it. **Folded into T10**, which is in that file.
- A second save can put a background `ThemeLibrary.Load` beside `ToolsScreen.PutOnViewWhatWasBuiltAgain`'s
  `_themes.Resolve` on the frame thread; if that read's content stopped declaring the tools' theme, `Resolve`
  throws out of the frame instead of keeping the old look. The reviewer could not force it.
- `PackWatch`'s restart after `LostTrack` calls `new FileSystemWatcher(_root)` unguarded, and `PackSweep.Take`
  enumerates unguarded: a pack folder deleted or renamed while the game runs throws out of `TryTakeEdit`.
  Predates this goal; the goal is what puts that poll on a frame thread.
- `.github/sample-reload.ps1`'s `Wait-ForTheScreen` busy-spins with no sleep, burning a core on the owner's PC
  and on three CI machines.
- The live edit measured 1.0-3.0 s on this PC (3013 ms for the first save) against the goal's 1 s. The budget
  itself is T8's, on the owner's PC, and is still held by the performance pause.
- `ToolsScreen.PutOnViewWhatWasBuiltAgain` resolves a theme on the frame thread, so T2's "no frame reads that
  library" is not exact; the publish itself is one reference write.

## 2026-12-25 - T9: off means absent on the build that ships

Adversary finding 1 and finding 3, both about the same test. A `Release` build of the sample with
mod-development mode off loaded `Economicon.DevTools` and `Economicon.HotReload`, and the half of the check
that was meant to catch a file watcher could never fail.

**What was wrong, measured.** A probe over `AppDomain.CurrentDomain.AssemblyLoad` in the mode-off run, built
`-c Release`, named three inlined bodies and not one:

| Loaded | Inlined into | Why that body names it |
|---|---|---|
| `Economicon.DevTools` | `SampleSceneRun.ThePacksTheToolsAdd` (SampleSceneRun.cs:128) | `DevelopmentToolsOverTheScene.ThePacksItAdds` names `ToolsScreen.PackFolder` |
| `Economicon.DevTools` | `SampleSceneRun.TheInterfaceThisRunDraws` (SampleSceneRun.cs:268) | `DevelopmentToolsOverTheScene.RegisterTheViewModel` names `ToolsScreen` |
| `Economicon.HotReload` | `SampleSceneRun.Draw`, in the `finally` of `using var tools` | `DevelopmentToolsOverTheScene.Dispose` reads `_reloads`, whose type is `PackReloads` |

The third is the one no reading of the source would have found: a run with the mode off composes no tools and
disposes none, but its `using` still ends in that call, and compiling it was enough. The reviewer's
`[MethodImpl(NoInlining)]` on `OpenTheToolsAndDrawUntilTheyAre` missed all three.

**The fix.** `[MethodImpl(MethodImplOptions.NoInlining)]` on those three members of
`DevelopmentToolsOverTheScene`, which is the shape the engine already holds itself to for SDL
(`src/Economicon.Host/GameHost.Audio.cs`, three such members, and `SdlStaysUnloadedTests`). Chose it over
moving the three bodies into a type of their own: the attribute is one line each where the body is, the repo
already reads that way, and nothing else about the composition changes. The type's remarks now say why.

**The test, which could not fail before.** `tests/SampleScene.Run.WithTheModeOff.Tests/ModeOffCostsNothingTests.cs`:

- `Run_WithTheModeOff_LoadsNeitherTheToolsAssemblyNorAFileWatcher` is now
  `Run_WithTheModeOff_LoadsNoAssemblyTheModeWouldBring` (renamed because it now checks three assemblies, not
  two). It intersects **every** assembly the run loaded with the three the mode brings, and prints the whole
  loaded list when it fails, so whatever else of the mode reached the process shows up by name.
- `Economicon.HotReload` is one of the three. It was not checked at all before.
- The watcher's assembly is `System.IO.FileSystem.Watcher`, not `System.IO.FileSystemWatcher`.
- New: `TheAssembliesTheModeWouldBring_AreNamedAsTheyAreBuilt` looks all three up in
  `TRUSTED_PLATFORM_ASSEMBLIES`, the list of assemblies the run is allowed to load, which holds a path for
  each and whose reading loads nothing. A misspelled name is in no such list, so the bug finding 3 reported
  cannot come back quietly. `Assembly.GetReferencedAssemblies` and `Assembly.Location` were the first two
  tries; both are trim and single-file errors in this repo (IL2026, IL3000), and neither was needed.

**Evidence.**
- Before the fix, `dotnet test tests/SampleScene.Run.WithTheModeOff.Tests -c Release`:
  `Run_WithTheModeOff_LoadsNoAssemblyTheModeWouldBring` failed with
  `But was: < "Economicon.HotReload", "Economicon.DevTools" >`. After it: `Passed! 4 of 4`.
- Both halves of the check were made to fail on purpose and then put back. A `new FileSystemWatcher` opened
  in the mode-off run: `But was: < "System.IO.FileSystem.Watcher" >`. The watcher's name misspelled as
  finding 3 found it: `TheAssembliesTheModeWouldBring_AreNamedAsTheyAreBuilt` failed with
  `But was: < "System.IO.FileSystemWatcher" >`.
- The fast check: `GREEN in 175.9s`. The full gate on this branch, `-Full`, Release and the slow tiers:
  `GREEN in 1,361.9s`, with the eleven notes already in this file and no new one.
- Looked at, not only tested: the `Release` build of the sample run by hand with no mode on the line and
  `--open-the-tools` asked for anyway reports `developmentTools: false`, `toolsQuadsDrawn: 0`,
  `toolsGlyphsDrawn: 0`, `tunablesListed: null`, `steadyFrames: 4`, `steadyFrameBytes: 0`,
  `figuresDrawn: 8`, and `packs` of `economicon.audio, sample.sound, sample, sample.scene` - no pack of
  theirs. It drew its picture and exited 0.

**Where the claim now says which build it was measured in.** The T1 decision record above carries a correction
block saying its experiment was Debug-only and wrong in Release, and the comment at
`samples/SampleScene.Run/SampleScene.Run.csproj:24-28` says the claim is measured on the Release build, which
is what the full gate and CI build and what a game ships.

**One test helper fixed on the way.** The first full gate on this branch after the fix was
`RED in 1,598.8s` on `ProgramsLeftRunningTests.Start_InATestHostThatIsThenKilled_EndsTheProgramAndWhatItStarted`,
with `IOException: the process cannot access the file ... killed-starter.pid`. Nothing to do with this goal:
the helper waited for the `.pid` file's *name* and then read it, and the fixture program still held the file
for writing, which `File.ReadAllText` is refused while it does. It is the same half-written-file race the goal
is about, in a test, and it would have gone on blocking every full gate on a busy PC, so it was fixed rather
than left: `TheProgramNamed` now waits for an ID it can actually read
(`tests/Economicon.Quality.Tests/ProgramsLeftRunningTests.cs`). It passes on its own in Release
(`Passed! 3 of 3`).

**Notes for review this change adds.** None: the guard scan raised no note for either commit, the renamed
test included. The reason for that rename all the same, since no note will carry it to the adversary:
`Run_WithTheModeOff_LoadsNeitherTheToolsAssemblyNorAFileWatcher` now checks three assemblies instead of two
and had to be able to fail at all, which is finding 3. The behavior it asserts is wider, not weaker.

**Follow-ups (not tasks).**
- Nothing stops a fourth member of `DevelopmentToolsOverTheScene` from naming a tools type without the
  attribute. Only the Release run of the mode-off test catches it, and the fast check does not build Release,
  so it would be found on CI or in the full gate rather than while the session that wrote it is still open.
- `ThePackIdsItAdds`, `TheDefTypesItNeeds` and `MostSpritesAFrame` are reached the same way and have no
  attribute, because their bodies name no type outside the sample today. `TheDefTypesItNeeds` is one line
  away from doing so: it builds a `ToolsDefsModule`.

## 2026-12-25 - T10: Settle a half-written save the same way on Linux and macOS as on Windows

**What the task found, and what it changed.** The watch asked whether a file was still being written by trying
to open it twice with two different share modes. That question has an answer on Windows and none at all on
Unix, so the watch would have waited for a writer on Windows and never on Linux or macOS, with four tests
asserting the Windows answer on all three. The boundary is now declared in one place, the tests say what each
system does, and a second fault found on the way - a burst that settles where no sweep runs leaving the
baseline behind - is fixed.

### Decision: what should the watch do where the share mode cannot tell a writer apart? (T10, 2026-12-25)
**Options:**
- *Declare the boundary and lean on the quiet window (chosen).* The watch asks nothing where the ask means
  nothing. Two pieces of a save 250 ms apart or less are already one edit, because each write raises its own
  event and extends the burst; a piece that lands later is its own edit, whose read is refused by the
  validation the goal already asks for, with the content in use kept and pack, file and line named.
- *Wait a fixed time for every save, everywhere.* Nothing on Unix says when a save finished, so the only safe
  wait is the longest a save can take. chokidar's own default for that is 2 s, against the 1 s this goal gives
  a save to reach the screen.
- *Wait until the file stops growing* (chokidar's `awaitWriteFinish`). The same 2 s stability threshold against
  the same 1 s budget, and a sweep per poll while any save is in flight.
**Sources:**
- dotnet/runtime, `src/libraries/System.Private.CoreLib/src/Microsoft/Win32/SafeHandles/SafeFileHandle.Unix.cs`
  (read 2026-12-25): "Lock the file if requested via FileShare. This is only advisory locking.
  FileShare.None implies an exclusive lock on the file and all other modes use a shared lock. While this is not
  as granular as Windows, not mandatory, and not atomic with file opening, it's better than nothing", with
  `lockOperation = (share == FileShare.None) ? LOCK_EX : LOCK_SH` and `FLock(this, lockOperation | LOCK_NB)`.
  Both asks of `SomebodyIsStillWriting` pass a share mode other than `None`, so both take the same `LOCK_SH`
  and the pair can only ever answer "nobody is writing" there.
- The same file's `CanLockTheFile` and `DisableFileLocking`: locking is off altogether on browser, WASI, iOS
  and tvOS, and any error but `EWOULDBLOCK` is ignored, so even the exclusive case is best-effort.
- chokidar's README, for both the 2 s default and "The right threshold depends on the OS and hardware: higher
  is safer and less responsive".
- An editor takes no lock at all, so no other ask does better: nothing in the file system says who has a file
  open. Linux would answer through `/proc`; macOS answers nowhere.
**Chosen:** declare it. `PackSweep.TheShareModeTellsAWriterApart` is the one place that knows, the two opens
are not made where they mean nothing, and `questions.md` A10 carries it to the owner as an assumption to
review.

**The boundary, measured rather than assumed.** `TheShareModeTellsAWriterApart_SaysWhatThisSystemAnswersAboutAFileHeldOpenForWriting`
holds a file open for writing and asks this system the same question the watch asks, then asserts the watch
believes what the system answers. It is the anchor that keeps the declaration from drifting from the OS: with
the property forced to `false` on this Windows PC, that test is the only one of the 23 fast tests in the
project that fails (`Failed: 1, Passed: 22`), and on Linux and macOS it is the one that would fail if the
property ever claimed Windows behavior there.

**The four tests the task names now say what each system does.** Each asserts the per-system count beside the
part that holds everywhere (the save is one edit, naming the file):

| Test | Windows | Linux and macOS |
|---|---|---|
| `..._WhileAFileOfTheBurstIsStillOpenForWriting_ReportsTheSaveAsOneEdit` | nothing while the writer has it | the save's one edit at once |
| `..._ForAWriterThatKeepsWritingPastTheQuietWindow_ReportsOneEditWhereAWriterShows` | one edit | one edit per piece |
| `..._WhenAFileStaysOpenForWritingPastTheWait_ReportsTheEditAnyway` | the edit past the wait | the same edit at once |
| `PackWatchOverARealFolderTests..._WhileAnEditorWritesAFileInPieces_...` | no edit while open | an edit while open |

The expectations are two named values (`EditsSettledWhileAWriterHoldsTheFile`,
`EditsForASaveThatOutlastsTheQuietWindow`), so no test body branches on the system, which is the shape
`tests/Economicon.Reports.Tests/HeldMarker.cs` uses. With the watch driven down the Unix path on this PC, all
four pass unchanged - the code path is proven here, the operating system's own answer only on CI.

The real-folder test's patience is per-system for a reason: where a writer shows, no edit ever goes out while
the file is open, so a few quiet windows are enough and a PC too busy to settle the burst cannot fail the test;
where it does not, one always goes out, so the wait is the class's full 30 s and a busy PC cannot fail it
either.

### The second fault: a burst that settles where no sweep runs left the baseline behind
`OpenOrExtendTheBurst` settles a burst that outlived its quiet window on the watcher's own thread, where no
sweep runs, and nothing made what it named the baseline. The next sweep therefore found those files changed
and the next edit named them a second time, so the host read and swapped content that had not changed since it
last did. `PackWatch` now notes what such an edit covered (`_coveredWithoutASweep`, and
`_wholePackCoveredWithoutASweep` for a blanket edit) and the next sweep makes it the baseline
(`MakeWhatWentOutWithoutASweepTheBaseline`), through a new `PackSweep.Remember(IEnumerable<string>)` that keeps
only those files - and drops one that is gone, so a deletion is not named as gone twice.

Chose the next sweep over reading those files' sizes and times where the edit settles: the second is exact
where the first can miss a change the file system never reported and that landed in between, but it would put
file system work on the watcher's own thread, which "should be as short as possible" (FileSystemWatcher
documentation) because events raised while it runs overflow its buffer. The remark on the method says so.

**The tests, and that they fail when the fix is reverted.**
- `PackSweepTests` (new, fast): `Besides_ForAFileRememberedOnItsOwn_NoLongerNamesIt` and
  `Besides_ForADeletedFileRememberedOnItsOwn_NoLongerNamesIt` both fail with the overload's body neutralised
  (`Failed: 2, Passed: 1`), and `Besides_ForFilesChangedSinceTheLastWholeSweep_NamesThemAll` holds the
  baseline for everything else.
- `PackWatchOverARealFolderTests.TryTakeEdit_ForTwoSavesWithNothingAskingTheWatch_NamesEachSavesFileInItsOwnEdit`
  and `..._ForASaveAfterTheWholePackWentOutUnasked_NamesOnlyWhatWasSavedSince` cover the wiring, and both fail
  with the two `Remember` calls dropped (`Failed: 2, Passed: 3`).

**Why those two are real-folder tests with a clock of their own.** The first attempt drove them entirely by
hand with a fake clock, and they were worse than useless: a `PackWatch` always starts a real watcher, so the
file the test writes raises real events, and an event arriving after the hand-driven burst closed put that
file in the next edit - the very thing being asserted against. They passed only when the file system was slow
enough to deliver the event after everything was over. They now drive their own clock, so the burst outlives
its window with nobody asking, over a real folder, with a second `PackWatch` on the same folder as an observer:
asking the observer is how the test waits on a real condition for the save having been reported at all, since
asking the watch under test would settle its burst on the host's thread, which is the other path. No sleep;
`Thread.Sleep` is banned in this project.

**Evidence.**
- The fast check: `GREEN in 741.8s`, with the eleven notes already in this file and no new one.
- The slow real-folder tests, run three times over: `Passed! 5 of 5` each time, 4 s a run.
- Looked at, not only tested: `.github/sample-reload.ps1` against the Debug sample and CLI, which saves a data
  mod's layout file over the running scene three times. The run reported `savesSeen: 3`, `reads: 3`,
  `reloads: 2`, `fault: null`, 10 packs and `tools drawn in 13 quads`, and the script held the live edit: three
  saves became exactly three reads, with the one carrying a mistake refused and the fix clearing it. The
  saves reached the screen in 1488 ms, 1001 ms and 1519 ms on a PC 52 per cent busy with other programs; the
  script holds no limit on that and the one-second budget is T8's, on the owner's PC.

**What this task cannot do: the last acceptance item.** "CI is green on Windows, Linux and macOS on this
branch" cannot be reached from a task. `.github/workflows/ci.yml` runs on a push to `main`, on a pull request,
nightly and by hand; a push to a goal branch starts nothing (owner, 2026-12-22), so Windows and Linux first run
at the pull request `finish-goal` opens. macOS joins only a nightly or a hand-started run, and `gh workflow
run` is outside the set of `gh` commands an agent may use. The owner has already settled what that means for a
merge: "macOS joins every night and in a run started by hand: hosted Macs are few... A fault only a Mac shows
is seen within a day, not before a merge" (`.github/ci-machines.ps1`, owner 2026-12-22 and 2026-12-23). So
*Done when* item 8's macOS half is met by the nightly after the merge unless the owner starts a run by hand
before it, and the summary says so.

**Test renames, since the guard scan raised no note for them.** Two tests of
`PackWatchTests` were renamed because their names stated the Windows answer as if it were every system's:
`..._ReportsNothingUntilTheWriterIsDone` is now `..._ReportsTheSaveAsOneEdit` (what holds on all three), and
`..._ReportsOneEditForTheWholeSave` is now `..._ReportsOneEditWhereAWriterShows`. Both assert more than before,
not less. The test helper `SomethingWasReportedWithinAFewQuietWindows` was removed: the per-system patience it
hard-coded is now `WaitForAReportWhileTheWriterHoldsIt`, and an unused private member fails the build.

**Follow-ups (not tasks).**
- A change to a file an edit already named that the file system never reported, and that lands between that
  edit settling on the watcher's thread and the next sweep, is not noticed. The remark on
  `MakeWhatWentOutWithoutASweepTheBaseline` says so and says what catching it would cost.
- `PackWatchTests` drives a watch that always has a real `FileSystemWatcher` behind it. Nothing of what it
  asserts depends on that watcher today, but any test that writes a file of the pack and then drives the burst
  by hand races it, as the two first attempts here did.
- On Linux and macOS a save written in pieces more than a quarter of a second apart is read once per piece.
  Each read either succeeds or is refused with pack, file and line, so nothing is lost, but a modder there sees
  a refusal a Windows modder does not. A10 puts the choice to the owner.

## 2026-12-26 - Adversary round 2

**Verdict: SHIP.** No findings. Round 2 confirmed only round 1's three fixes, each with a probe that reverts
the fix and watches a test fail; it swept nothing new, as the second round does not.

**The three fixes, each caught by a revert.**
- *Off means absent in Release.* With the three `[MethodImpl(NoInlining)]` lines taken off
  `DevelopmentToolsOverTheScene` (147, 328, 347), `Run_WithTheModeOff_LoadsNoAssemblyTheModeWouldBring` fails
  with `< "Economicon.HotReload", "Economicon.DevTools" >`; restored, `Passed! 4 of 4`. The assertion is over
  every assembly the run loaded, and the failure prints the whole 90-entry list.
- *The watcher half can fail now.* Misspelling the name back to round 1's value fails
  `TheAssembliesTheModeWouldBring_AreNamedAsTheyAreBuilt`; with the names right, a `FileSystemWatcher` really
  opened in `SampleSceneRun.ThePacksTheToolsAdd` (a body the mode-off run executes) fails the mode-off test
  with `< "System.IO.FileSystem.Watcher" >`. Both halves are load-bearing.
- *The half-written save on every system.* Forcing `TheShareModeTellsAWriterApart` to `false` on this Windows
  PC leaves exactly one failure, the anchor test that asks the operating system itself - so a constant that
  disagrees with its OS fails on whichever OS runs it, and Linux runs on a pull request. With the Unix path so
  forced and the expectations reverted to round 1's Windows-only values, all four named tests fail plus the
  anchor (`Failed: 5, Passed: 50`): that is the red CI round 1 predicted. Dropping either the baseline calls in
  `PackWatch.MakeWhatWentOutWithoutASweepTheBaseline` or the body of `PackSweep.Remember(IEnumerable<string>)`
  fails tests too. A8, A9 and A10 each name what Linux and macOS do.

**Its own checks.** `scripts/check.ps1` `GREEN in 323.7s` on `3ad63cc8` (its first attempt was red on
`TimeControlsOnTheFrameThreadTests.Step_BeforeTheRunHasFinishedIt_...`, 52.5 ms against the 13.9 ms frame
budget with other programs on 81 per cent of the PC - a file this branch does not touch, passing standalone).
`tests/SampleScene.Run.WithTheModeOff.Tests -c Release` 4 of 4; `tests/Economicon.HotReload.Tests -c Release`
55 of 55, five runs over, no flake.

**The full gate here: red twice on a PC another session was building on, green on everything this branch
touches.** Both runs failed on *disjoint* sets of tests, none of them in a file this branch changed, and every
one of them passed standalone in Release afterwards:

| Run | Failed | Standalone afterwards |
|---|---|---|
| 1, `RED in 1,209.4s` | `TimeControlsOnTheFrameThreadTests.Step_BeforeTheRunHasFinishedIt_...`, 88.7 ms against 13.9 ms, inside the nested `Check_AfterEveryPublicApiChangeIsReverted_IsGreen` gate | 6 runs, all passed |
| 2, `RED in 1,656.4s` | `InterfaceSceneScenarioTests.ThemeSwitch_AtASmallSize_...` ("2 frames drew with glyphs missing"); two `pass`-baseline tests whose `dotnet build` hit its 6-minute timeout; `EconProcessTests.Stop_WhileAReaderNeverLetsGoOfTheConnectionFile_...` (file in use) | each passed |

The PC held 76 to 100 per cent CPU and 40 to 65 `dotnet` processes throughout, from a sibling worktree's
session; the second run's build alone took 271.9s against the first run's 93.4s. `scripts/check.ps1` (fast) is
`GREEN in 267.5s` on `3ad63cc8` and reported "other programs used 78% of this PC during the tests"; the
adversary's own fast run was green as well. The branch's own slow tests - the Release mode-off run, the whole
hot-reload suite five times, the rendering test, the quality test - all pass. The pull request's own full run
is the arbiter for the gate as a whole.

**Round 2's notes (non-blocking, no task).**
- With only the body of `PackSweep.Remember(IEnumerable<string>)` neutralised, the real-folder test
  `TryTakeEdit_ForTwoSavesWithNothingAskingTheWatch_...` passed where dropping the call failed it, though the
  two are the same behaviour: that test is timing-sensitive at the margin. `PackSweepTests` is the reliable
  guard and fails either way. Already a follow-up of T10 ("any test that writes a file of the pack and then
  drives the burst by hand races the real watcher").
- Nothing stops a fourth member of `DevelopmentToolsOverTheScene` naming a tools type without the attribute;
  only the Release mode-off test catches it, and the fast check builds Debug, so it shows on CI. Already a
  T9 follow-up.
- All twelve lines under "Notes for review" predate round 1 and each has its reason in this file. Nothing in
  `edd463e6..HEAD` adds a suppression, a skip, a loosened budget, a re-recorded baseline or a package.

## 2026-12-25 - Orchestrator: merged with the inspector, two joins that were not lines

`m5-inspector-profiler` was merged in before the pull request. Two things of the two goals met:

- The tools' input now goes through `ScreenInput`, which held one tree for good, and a reload puts another tree on
  view, so the tools would have gone dead to the keyboard and the pointer from the first saved layout on.
  `ScreenInput.Screen` can now be set, and `DevelopmentTools` hands it the tree on view each frame. A game that reloads
  screens of its own does the same.
- The plots draw into the charts of the tree on view, so `PutOnViewWhatWasBuiltAgain` hands them the new tree's.

Each has a test that was red without it: `Run_ALineTypedAndClickedWithTheRealPointerAfterTheLayoutWasReadAgain_...` and
`Plots_AfterTheLayoutWasReadAgain_GoOnGainingPoints`. `ScreenLibrary.Kinds` was the inspector's `ScreenLibrary.Types`
under another name, so only `Types` stays. The reload members of `ToolsScreen` are in `ToolsScreen.Reload.cs`.

**The first full runs, here and online, were red on three things the merge left:**

- The inspector watches a development build's frames for hitches from the tools' composition, which this goal makes only
  in the mode, so a controlled run outside it answered `hitches: null`. The watching is now in `WatchedFrames.cs`, for
  every development run.
- `Capture_WithTheToolsOpenInTheMode_AllocatesNothingOverItsSteadyFrames` read 1,880 bytes on Linux: a frame over the
  budget is a new line in the profiler panel (reproduced here with the budget at 0.05 ms). That is not a frame's own cost,
  and it would also be drawn into the picture, so a run that only takes a picture watches for none.
- The list of committed layout packs did not know `SampleToolsModPack`.

## 2026-12-26 - T8 Measured on the quiet PC by tool-speed-scenes

The scene, the machine, the command (`econ bench speed-scenes`) and every number are in
`work/tool-speed-scenes/summary.md` ("The seven open measurements") and that goal's progress.md, T9. Every limit this
task states held, and the first baseline is in `benchmarks/baselines.jsonl`.
