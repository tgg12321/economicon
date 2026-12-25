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
