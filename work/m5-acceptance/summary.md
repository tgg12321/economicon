# The full proof on every system

## For the owner
**What changed for you:**
- Every promise of the screens milestone is now checked in one place
- Windows and Linux drive the screen and all seven tools; the Mac does each night
- One speed run of the big table is left, waiting for a quiet window on your PC

**Before you merge:**
- The speed run on your PC is still open: say when your machine is free and it runs
- The nightly checks stay red until you run the record-taking job once and keep its file
- That job may not finish in one go on one machine; if it does not, it comes back to you

## Details

The milestone's acceptance record is `work/m5-acceptance/acceptance.md`: one row per item the M5 epic is
accepted on, each naming the test class, CI job, repository file or foreign CI run that proves it, and the
task that answered it. `M5AcceptanceRecordTests` reads that file against the epic and against the repository,
so a row cannot name a test, job or file that has left the repository, call an item met over a gap, or leave
a child out of the Mods and Visibility tables.

Beside the record this goal built three proofs the milestone did not have: `presentation:ui-frame-load`, the
full-size interface scene (the sample screen's 10,000-row table bound to a publication with 1,000 rows
changing a tick, the view scrolling, a re-sort a second, a chart taking a point a publication, tabs and a
note, the tools closed), measured functionally for zero bytes on the frame thread and for laying out no more
rows than its box shows; `.github/ui-acceptance.ps1`, one driven run of both samples by widget ID over the
control API covering the screen and all seven developer tools, run in CI on Windows x64, Linux x64 and macOS
ARM64 with every reply, tree and stream uploaded; and `ModsPiecesInOneRunTests`, the stand-in mod's six
presentation pieces working together in one game with no engine file naming it. Every UI scene is now in the
`presentation-acceptance` inventory and in the nightly rows.

### How to see it working

```
dotnet test tests/Economicon.Quality.Tests --filter "FullyQualifiedName~M5AcceptanceRecordTests"
dotnet test tests/Economicon.Cli.Rendering.Tests --filter "FullyQualifiedName~UiFrameLoad"
dotnet test tests/Economicon.Quality.Tests --filter "FullyQualifiedName~UiAcceptanceTests"
dotnet test tests/Economicon.Quality.Tests --filter "FullyQualifiedName~ModsPiecesInOneRunTests"
pwsh -NoProfile -File .github/ui-acceptance.ps1 -Output tmp/ui-acceptance
dotnet run -c Release --project src/Economicon.Cli -- bench presentation --only presentation:ui-frame-load --json
```

### The epic's list, item by item

| # | What the epic is accepted on | What proves it |
|---|------------------------------|----------------|
| 1 | Every child merged, CI green on the three systems, NativeAOT and the hash comparison, with nothing headless reaching the UI or the tools | `check`, `check-part`, `native-aot` and `compare-trails` jobs; `PresentationArchitectureTests`, `ReleaseBuildOfTheSampleTests`, `ReleaseBuildWithoutTheToolsTests`, `ModeOffCostsNothingTests`, `HeadlessRunLoadsNoPresentationTests` |
| 2 | 10,000-row table at 144 fps, drawn at 2560×1440 beside the heaviest tick, 0 bytes on the frame thread | **Open.** The scene, its counts and its zero bytes are proved (`UiFrameLoadTests`, `UiFrameLoadScenarioTests`, `SampleScreenFrameAllocationTests`, `PresentationAcceptanceTests`); the frame times and the first baseline wait for a quiet window on the owner's PC. Command and budget below |
| 3 | Input on the next frame, at full speed and while paused | `SampleScreenInputTests`, `GameHostTests`, `SampleScreenWindowInputTests`, `SampleScreenControlTests`, `.github/sample-screen-control.ps1` in the `check` job |
| 4 | One layout at every size, each case rendered against its reference on all three systems | `SampleScreenSizeTests`, `SampleScreenCaptureTests`, `SampleScreenComparisonTests`, `SampleScreenReferenceTests`, and the five capture and five comparison steps of the `check` job |
| 5 | A data mod restyles one screen and adds another; a faulty pack fails validation with pack, file and line | `SampleScreenModPackTests`, `SampleScreenModPackValidateTests`, `ModdedScreenTests`, `ContentValidateScreenTests`, `ScreenFaultTests` |
| 6 | Claude reads and drives the screen by widget ID, on all three systems and on a machine that cannot render | `ServedScreenTests`, `ScreenCopyJsonTests`, `ScreenCopyPagingTests`, `RowsInTheTreeTests`, `SampleScreenTableTests`, `ServedScreenWithoutSdlTests`, and `.github/ui-acceptance.ps1` in the `check` job |
| 7 | All seven dev tools driven by widget ID in one run; the release build shows none of them | `ThreeToolsByWidgetIdTests`, `ToolsOverTheControlApiTests`, the seven tools' own fixtures, `ReleaseBuildWithoutTheToolsTests`, `UiAcceptanceTests`, `UiAcceptanceJobTests`, `.github/ui-acceptance.ps1` in the `check` job |
| 8 | Mod-development mode: the switch, a layout, theme and text edit within 1 s, a faulty edit naming pack, file and line, nothing watching when off | `ModDevelopmentModeTests`, `DataModReloadedOverTheSampleTests`, `PresentationReloadTests`, `PresentationReloadOverARealFolderTests`, `PresentationReloadJsonTests`, `ToolsReloadFaultTests`, `ServedReloadTests`, `ModeOffCostsNothingTests` |
| 9 | Mods: the stand-in mod's six presentation pieces, its console command and inspector view, a data-only pack restyling the tools, and no engine file naming either mod | `ModsPiecesInOneRunTests`, `TestModPresentationBenchTests`, `WarmthTableTests`, `WarmthBarTests`, `ModWidgetLayoutTests`, `ModInTheToolsTests`, `RestyledToolsTests`, `EngineSourcesNameNoModTests` |
| 10 | Visibility: the bench fields per UI scene, `econ info --json` naming the UI and the tools with their declared API files, `econ content validate --json` listing every screen, theme and text table | The eight scene report fixtures, `NightlyInterfaceRowTests`, `InfoCommandTests`, `DeclaredApiFilesEconNamesTests`, `ContentValidatePresentationTests`, `ContentValidateLayoutPackTests` |
| 11 | `pwsh scripts/check.ps1 -Full` passes in `tradegame-game` against engine `main`, no file of that repository changed | Run `tgg12321/tradegame-game#51951166843`, 2026-12-26 13:00 UTC: GREEN in 39.8s against engine `ce2d5504`, from the daily schedule, which checks out engine `main` rather than the game's pinned version |

### The final review

**Adversary round 1 (2026-12-27, at `1b6f7bfa`): FIX FIRST**, two findings. The owner text of this summary had
left out the nightly record-taking job (fixed in that session; its three bullets are above). "The view
scrolling continuously" was the one element of the scene's shape that neither a test nor its faults held - the
round proved it by deleting the scroll and watching all four tests stay green - and became task T9.

**Adversary round 2 (2026-12-27, at `40fd2e00`): SHIP**, no findings. It re-ran round 1's exact mutation
(three tests now red, the numbers progress.md predicted), attacked the new rule two further ways of its own -
scrolling on alternate frames only, and scrolling that stops after 100 frames - and both are caught, confirmed
the count is read after the table's own clamp rather than echoing the drive, and found the diff weakens no
check. No disagreements with either round are on record.

Round 2 raised three things that are not blocking: the fault's wording is pinned by nothing (the behavior
itself stays caught by two count assertions); a regression inside `TableWidget` that moved the scroll offset
but stopped re-laying rows would still read as a scrolling pass, because `rowsLaidOut` is a per-frame maximum
and not a floor; and the frame-time cost of the fix (two field writes a frame) rests on the allocation tests
and inspection, because the row cannot be timed on this PC until the pause lifts.

### Assumptions, each reversible

- **A1 (T3) Owner review:** the eight new nightly interface rows land without a runner baseline, so the
  scheduled nightly stays red until the owner dispatches the record-taking job once - chosen over holding the
  rows back, because a row nobody measures proves nothing. The *Before you merge* bullets above are A1's
  condition.
- **A2 (T2):** the scene scrolls and sorts by asking the table widget, not by driving a pointer, so it
  exercises the same path a game's own screen does.
- **A3 (T2):** every row of the scene's table changes each tick, above the thousand the epic's shape names:
  the heavier reading, and the shape's number is a floor.
- **A4 (T4) Owner review:** the in-game console runs only what a frame can answer on its own; anything
  needing the simulation's own thread is refused with a message rather than blocking the frame.
- **A5 (T5):** a jump in the replay scrubber reads as landed from the playback's own stop line, whose world
  hash the test compares with the recording's.
- **A6 (T5):** the driven run shows the tunable arriving at a tick; that it is in the command log stays the
  command log's own test, rather than being re-proved through the UI.
- **A7 (T7):** `econ info --json` names the files an assembly declares its public API in, not their contents;
  embedding each declaration would cost 139 KB on one library alone.
- **A8 (T7) Owner review:** the game's gate is read from its own daily scheduled run, which ran four hours
  before the last child reached `main`; the next scheduled run reads it over the whole milestone.

### Decisions on record

- The evidence table is a record file in the goal folder that a test reads, over a prose table in the summary
  alone or one generated from the tests: a prose table cannot go red when a proof it names leaves the
  repository (T1).
- `ui-frame-load` composes the sample screen rather than writing a scene from scratch: that screen already
  holds the whole shape the epic names, read out of a content pack (T2).
- The nightly job's two `timeout-minutes` expressions were raised because the inventory it measures doubled
  (T3).
- "One CI test" is one PowerShell script under `.github/`, run by a slow test here and by the check job in
  CI - the form every other driven run of a sample in this repository already takes (T4).
- The time controls and the tunables panel are driven before the four reading tools, not after: measured, not
  reasoned about - the inspector and the plots hold the run's single state-query slot once open (T5).
- The mod's bench scene is proved by reading its report rather than judging it against a baseline: a baseline
  is six passes of 10,752 frames, and CI draws in software (T6).
- The scroll check is the strict rule - every frame past a pass's first moved the view - over "never scrolled
  at all", because the loose rule would pass a scene that scrolled and then stopped (T9).

### Notes for review from the gate, with their reasons

- `.github/workflows/ci.yml : changed (CI)`, with three removed lines: the `native-aot` job's three `grep -F`
  lines for the tier lines of `econ info --json`, rewritten because those lines now carry the declared API
  files, with a fourth added for the development tools. The byte-for-byte comparison of the JIT and native
  outputs is untouched. The job's new step is the driven run on all three systems, with its uploads.
- `.github/workflows/nightly.yml : changed (CI)`, with its two removed lines: both are the `timeout-minutes`
  expressions above. No step was removed or allowed to fail.
- `.github/ui-acceptance.ps1 : changed (CI)`: this goal's own new script, the driven run the milestone's
  end-to-end item is accepted on.
- `tests/Economicon.Cli.Tests/InfoCommandTests.cs:39` and `tests/Economicon.Quality.Tests/EconProcessTests.cs:56`
  `: skips or retries a test`: neither skips nor retries anything. Both lines are the expected `econ info
  --json` output, which now carries `publicApi` and the tools' assembly, and the scan reads the literal.
- `tests : test removed or renamed: InfoJson_ParsedBack_NamesEconomiconUiAsAPresentationAssemblyWithNoSimTier`:
  renamed and given three cases, because the same reading now has to hold for the development tools as well as
  the interface and the host.
- `samples/SampleScreen.Presentation/PublicAPI.Unshipped.txt : changed (the declared public API)`: seven new
  public members of the sample's presentation assembly, which `econ` now references. Nothing was removed.
- `testmods/TestMod.Presentation/PublicAPI.Unshipped.txt : changed (the declared public API)`: adds
  `FloorScreens.Readings`, which the one run reads to know which published tick the mod's screen shows.
  Nothing was removed.

### What is still open, with its command and budget

The held item is item 2's timing, which the goal was approved with as held (goal.md, *Performance*: the
2026-12-22 pause on heavy performance runs). In a quiet window on the owner's PC:

```
pwsh -NoProfile -File scripts/check.ps1 -Full
dotnet run -c Release --project src/Economicon.Cli -- bench presentation-acceptance --json
```

Budget, unchanged: 99th percentile frame time <= 6.9 ms, no frame over 13.9 ms, hitch count 0, 0 bytes per
frame on the frame thread, at least 10,000 frames at 2560x1440 beside the heaviest tick, with the first
baseline recorded for each scene of the inventory. The run is task T8 of plan.json, blocked on the owner
lifting the pause and on a quiet window.

The second open item is the nightly records (questions.md A1). The eight interface rows this goal added to
the nightly inventory have no runner baseline yet - `benchmarks/runner-baselines.jsonl` holds only M4's eight
rows - and a row with no baseline counts as one failure, so the scheduled nightly workflow stays red until the
owner dispatches `nightly.yml` once with its `record-presentation-baselines` input and commits the
`runner-baselines.jsonl` the run hands back. An agent cannot run it: a workflow dispatch is outside the `gh`
set agents may use. The check workflow, the full gate and this goal's own pull request are unaffected; the
nightly is a scheduled workflow of its own. If the interface scenes cost llvmpipe more than the Linux leg's
limit, that one dispatch records Windows and the Mac only, and narrowing a recording pass to the rows a runner
lacks is an engine change (`PresentationAcceptance.ScenesItWouldMiss` refuses it today) that goes back to the
owner.

The third is the Mac leg: no pull request and no push to `main` runs macOS ARM64 (owner, 2026-12-23), so the
three-system reading of the driven run lands on the first scheduled run after the merge, or on a dispatch of
the `check` workflow on this branch before it.

### Follow-ups (not tasks)

- `RowsBeyondTheBox` (the "+2" allowance) is only ever compared against itself: both tests take the allowance
  from the constant, so raising it would loosen the count rule with nothing going red. The scroll is
  row-aligned, so the edge rows are never reached in practice.
- The new scroll fault's wording is pinned by nothing: deleting only the fault block while keeping the counter
  leaves all five tests green. The behavior itself stays caught by two count assertions.
- A regression inside `TableWidget` that moved the scroll offset but stopped re-laying rows would still read
  as a scrolling pass, because `rowsLaidOut` is a per-frame maximum and not a per-frame floor.
- `econ info --json` gives every library the same `publicApi` pair, and `DeclaredApiFilesEconNamesTests`
  assumes the project folder is the assembly name - friction the day an engine library declares its API
  elsewhere. A shipped build still cannot show the surface itself (A7).
- Recording baselines for only the rows a runner lacks - the fix if the one nightly dispatch times out - needs
  `--record` to narrow a pass, which `PresentationAcceptance.ScenesItWouldMiss` deliberately refuses.
- `_scrollOffsetShown` is the one pass count `Restart` deliberately keeps rather than zeroes, because the view
  really is where the setup frames left it; the frame after a restart is skipped instead.
- T1's gap table credits item 10's `econ info` gap to T3; it was closed in T7. Bookkeeping only.
- `SweepCommandTests.SweptWorld_OfASeed_LeavesTheTrailFoldOfThatSeedRunAlone_AndItsTicksAllocateNothing`
  allocated 8,984 bytes once in three full runs, and nothing on its own. One warm-up world may not be enough
  when the machine runs two gates at once. It is an allocation reading of `m2-sweeps`, and nothing this goal
  builds reaches the sweep path.

### The check

`pwsh -NoProfile -File scripts/check.ps1 -Full`, run here at `40fd2e00`: **GREEN in 1,503.9s** (build
141.7s, tests (all) 1,346.5s, guard scan 15.6s). The full check ran locally because this goal changed a
presentation bench scene (workflow doc, *Review once per goal*). Its first attempt, started beside the
adversary's own full build, was red on nothing but contention - fifteen `dotnet build` and nested-check
timeouts and two frame-timing capture tests, with the build alone taking 615s against 141.7s here - and the
re-run on a quieter machine is the reading above.
