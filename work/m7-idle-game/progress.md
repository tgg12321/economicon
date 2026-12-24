# Progress: m7-idle-game

## Orchestrator note (2026-12-24): how to work here
- Everything under goal.md *Dependencies* is on `main` except **`m5-layout-files`**, which is in its last fixes and is
  expected today. Plan every screen as a layout file from the start; do not build a screen in code to replace later. A
  task that needs layout files is blocked with "waits on `m5-layout-files` reaching main". Put first what does not need
  them: the program and its window, the drawn world, view models, saves and slots, time away.
- **`window-settings` is being built now** (branch `goal/window-settings`): it gives the engine the player's folder, the
  settings file, window modes and the restart. This game uses that and adds no settings storage of its own, whatever
  goal.md's *Risks* says. A task that needs it is blocked with "waits on `window-settings` reaching main". Read that
  branch's `work/window-settings/plan.json` for what it will offer. `crash-reports` and `engine-audio` change the host at
  the same time; sound is out of scope here.
- `m5-ui-control` (screens read and driven by widget ID) and `m5-themes-text` are on `main`: read their `summary.md`.
- The goal needs no new mechanics and never invents any: names, texts and numbers come from `m7-idle-rules`.
- **Never show or focus a window on the owner's PC:** hidden or unfocusable windows only.
- Tests use a player folder of their own, never the real one.
- A new project in `Economicon.slnx` must also be in every `.github/*.slnf`.
- The plan's text is fixed once written: only `passes` and `blocked_by` change, and an added task goes at the END of the
  list. A task that proves too big stays open with a progress entry that says what is done.
- **Do not wait for online runs in a session.** The full check runs on the goal's pull request (workflow doc).
- For every open choice take the recommended option and log it as "Owner review:" (goal.md).
- Timings on the owner's PC go in one last task, blocked with "waits on a quiet window the orchestrator arranges". A
  budget that is missed stays `passes: false`; only the owner may read one more loosely.
- Deleting files: only what you made, by absolute path, after listing it. Never a bare glob, an empty variable or after
  a `cd`; stop if the folder holds anything you do not recognise.

## 2026-12-24 - Planned 10 tasks

Ten rather than eight, with the reason the skill asks for: goal.md has nine *Done when* items and they cover
five separate pieces of machinery that share almost nothing - a program and its window, a drawn view on the
renderer, four screens from pack files, saves in slots, and time away - plus a settings screen, a driven CI
test on three systems, and the timing runs that the performance pause holds back. Folding any two of those
together makes a task no session finishes in one sitting, and the measurement task has to stay on its own
because it is the one the pause blocks.

**What the plan assumes about the engine underneath.** Read this session: `window-settings` T1-T6 pass on its
branch, so the player's folder, the settings registry, window modes, rebinding and the restart all come from
the engine and this game declares settings rather than storing them - goal.md's *Risks* entry about settings
storage is answered by that goal, as the orchestrator's note says. `m5-layout-files` T1-T9 and T11 pass on its
branch, so every screen is a layout file from the start and nothing is built in code to be replaced later.
`m5-ui-control`, `m5-widgets`, `m5-charts`, `m5-data-binding`, `m5-themes-text`, `m4-game-host` and `m2-saves`
are on `main`. `samples/IdleGame` already holds `CatchUp`, which runs missed ticks in slices onto the live
hash, so T5 wires the wall clock, the cap and the stop around it instead of writing it again.

**Order.** T1-T5 need nothing that is not on `main` and come first, exactly as the orchestrator's note asks:
the program and its hidden window, the drawn world, the view models and bound commands, saves, time away.
T6-T8 are the screens and carry `blocked_by` for the goals they wait on; a session clears that line itself
once the goal is on `main` (workflow doc - that is not an owner question). T9 drives the finished game by
widget ID in CI, and T10 holds every timing on the owner's PC.

**Files outside src and tests that tasks will change, each with its reason due in progress.md:** the solution
filter files under `.github/` (T1, so every gate builds the new projects), `.github/workflows/ci.yml` (T9,
the driven test on three systems) and `benchmarks/baselines.jsonl` (T10, first baselines only).

**No parked questions.** goal.md hands the agents screen layout, wording, colours, slot count, autosave
interval, the time-away cap and where settings and saves live, and says every other open choice is taken on
the recommended option and logged as an "Owner review:" assumption rather than parked. Each task that makes
such a choice opens with its decision record.

## 2026-12-24 - T1: the program and its hidden window

The idle game now starts as a program of its own: `samples/IdleGame.Run` composes a game host with a hidden,
unfocusable window, loads the game's pack and `IdleModule`, ticks the world while it draws, and exits 0 when it
is asked to stop. `samples/IdleGame.Presentation` holds the report a run writes. Four projects are new:
those two, `tests/IdleGame.Run.Tests` (the command line, the report, the failures reached with no device) and
`tests/IdleGame.Rendering.Tests` (the run itself, which needs a GPU device).

**Evidence.** `scripts/check.ps1`: GREEN in 212.4s (build, fast tests, guard scan). New tests: 20 in
`IdleGame.Run.Tests` (`IdleGameArgumentsTests`, `IdleGameReportTests`, `IdleGameFailureTests`,
`IdleGameWithoutSdlTests`) and 5 in `IdleGame.Rendering.Tests` (`IdleGameRunTests`), all passing, including
`Frame_OfAWarmedRun_AllocatesNoBytesOnTheFrameThread` (0 bytes over 32 measured frames after 32 warm-up
frames, counted on the frame thread with `Allocation.Measure`; the sim's own tick already has its zero-byte
test in `tests/Economicon.Cli.Tests/IdleGameBenchTests.cs`). The slow probes and architecture tests of
`Economicon.Quality.Tests` run green: 85 tests, 34 s.

**Looked at, not only tested.** `dotnet run -c Release --project samples/IdleGame.Run -- --ticks 20 --size
640x360` wrote its report to stdout: `packs:["idle"]`, `visible:false`, `requestedTicks:20`, `tick:20`,
`played:true`, `gpuBackend:"direct3d12"`, device `NVIDIA GeForce RTX 3090`, 20,590 frames, every render pass
present with 0 draw calls (nothing is drawn yet; that is T2). Exit code 0. No window appeared on the owner's
PC.

### Decision: where the game's program and its presentation code sit (T1, 2026-12-24)
**Options:**
- *Two projects beside the game's simulation side*, as the repo's existing windowed sample already does
  (`samples/SampleScene.Presentation` plus `samples/SampleScene.Run`, with `samples/SampleBasePack` as the
  simulation side): a library for the drawing side and an executable that composes it. The engine's own
  architecture tests are built around exactly this shape -
  `tests/Economicon.Quality.Tests/PresentationArchitectureTests.cs` keeps a list of presentation projects and
  holds each to the engine's rules (no simulation tier, no statics, no reference to anything that writes or
  orders simulation state), and its comment says a later presentation project is added to that list.
- *One executable holding both*: fewer projects, but the drawing side would then be reachable only from the
  program, so nothing else (a test that draws without a window, the later control tests, a second program)
  could compile against it, and the one assembly would be both the composition and the API.
- *Inside `samples/IdleGame` itself*: impossible. That project carries `<EconomiconSimTier>L</EconomiconSimTier>`,
  where the floating point a frame draws from is a build error (design section 5, ECON0100).

**Sources:** the repo itself, read this session: `samples/SampleScene.Presentation/SampleScene.Presentation.csproj`
and `samples/SampleScene.Run/SampleScene.Run.csproj` (the two-project shape and why each reference is there),
`tests/Economicon.Quality.Tests/PresentationArchitectureTests.cs:27-42` (the list a presentation project joins),
`samples/IdleGame/IdleGame.csproj` (the tier stamp that rules the third option out).

**Chosen:** the sample's two-project shape. `samples/IdleGame.Presentation` is the drawing side and declares
its public API in `PublicAPI.*.txt`; `samples/IdleGame.Run` is the executable, a composition whose declared
API stays empty so nothing can leak out of it. Both joined `PresentationProjects`, so the engine's own rules
are enforced on them from the first commit, and both are covered by the public-API probe below. This also
puts T2's view and T3's view models in a library the pixel and allocation tests can reach without a program.

### Decision: what bounds a run (T1, 2026-12-24)
**Options:** a count of *frames* (`--frames`), or a count of the game's own *ticks* (`--ticks`).
**Sources:** measured this session. With `--frames 8` the report came back `tick:0`: the simulation runs on its
own thread at 20 ticks a second (`src/Economicon.Host/SimulationDriver.cs:266, 292`), so eight frames of a
hidden window pass in far less than one tick's 50 ms. A frame count therefore cannot show the world ticked.
**Chosen:** `--ticks`, with the report carrying both the ticks asked for and the tick reached, so `played` is
true only when a run drew a frame *and* its world got where it was asked to. A 30 s bound (`Program.LongestPlay`)
stops a world that cannot tick from hanging a script or a gate, and a run that hits it reports how far it got
and exits nonzero (`Run_WhoseWorldCannotReachTheTicksAskedFor_GivesUpAndSaysHowFarItGot`).

### Decision: how the new projects are covered by the public-API probe (T1, 2026-12-24)
**Options:** widen `GamePublicApiTests.TheGamesSourceFolders` (which finds sample projects by their simulation
tier, so it reaches neither new project), or add a second case source for the game's drawing side with the
wider set of assemblies a frame is drawn through.
**Sources:** `tests/Economicon.Quality.Tests/GamePublicApiTests.cs` as it stood, whose own comment says a
sample's drawing side is left out because it is built from the simulation it draws as well as from the engine.
**Chosen:** a second case source, `TheIdleGamesDrawingFolders`, which finds `samples/IdleGame.*` by name, and a
reference list that adds the host, the renderer, the window system, the session, the network, the interface
library and the game's own two assemblies, less the one the folder itself builds. Both the positive case and
the negative probe (a reference to `Economicon.Sim.ArchetypeTable`, which must fail with CS0122) now run for
`samples/IdleGame.Presentation` and `samples/IdleGame.Run`. The sample scene's own two sides are still not
covered; widening the probe to them is a follow-up, not this goal's work.

**Routine choices, one line each.** Chose a window of 2560x1440 by default over a small one: that is the size
the goal's frame budget is stated at. Chose `MaximumLiveEntityIds = 1,000` over a larger ceiling: goal.md's
*Performance* calls a normal game up to 1,000 workshops. Chose to leave `--window` out of the line altogether
rather than add a hidden-by-default flag: the orchestrator's note says hidden or unfocusable windows only on
the owner's PC, and `Run_HasNoWayToShowItsWindow_AndReportsThatItWasHidden` holds the program to it; the shown
window belongs to the task that lets the owner play by hand. Chose to widen the report's frame count to a
whole number of the host's own width after seeing 20,590 frames in one second of play.

**Reasons for this change's "Notes for review" lines.**
- `.github/gate-cli.slnf`, `.github/gate-rest.slnf`, `.github/gate-values.slnf`, `.github/macos-gate.slnf`: the
  four new projects had to be added so every gate builds them (T1's acceptance). The two source projects are in
  all four; `tests/IdleGame.Run.Tests` is in `gate-rest` and the macOS gate; `tests/IdleGame.Rendering.Tests`
  is in `gate-rest` only and is listed in `GateSolutionTests.TestsThatNeedAGpuDevice`, because the macOS build
  server draws only from a program's main thread, where no test runs.
- `samples/IdleGame.Presentation/PublicAPI.Shipped.txt` and `PublicAPI.Unshipped.txt`: a new project with the
  public API analyzer declares its API; the shipped file holds only the nullable marker and the unshipped file
  declares `IdleGameReport`.
- `samples/IdleGame.Run/PublicAPI.Shipped.txt` and `PublicAPI.Unshipped.txt`: both empty but for the nullable
  marker, which is what makes anything leaking out of the composition fail the build.

**Follow-ups noticed (not this goal's work unless a *Done when* item needs them).**
- A hidden window has no present to pace it, so the frame loop spins as fast as the GPU will take it (20,590
  frames in the second it took to play 20 ticks). Harmless for a bounded run and right for a measured one, but
  the task that shows a real window should check the shown window is paced by the display.
- `IdleGameReport.Visible` is fixed at false until window modes arrive from `window-settings`; the task that
  adds the settings screen should read it from the window rather than from the program's own constant.
- The public-API probe now covers the idle game's drawing side but still not the sample scene's.
