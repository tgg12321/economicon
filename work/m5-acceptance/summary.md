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

### What is still open, with its command and budget

The held item is item 2's timing, which the goal was approved with as held (goal.md, *Performance*: the
2026-12-22 pause on heavy performance runs). In a quiet window on the owner's PC:

```
pwsh -NoProfile -File scripts/check.ps1 -Full
dotnet run -c Release --project src/Economicon.Cli -- bench presentation-acceptance --json
```

Budget, unchanged: 99th percentile frame time ≤ 6.9 ms, no frame over 13.9 ms, hitch count 0, 0 bytes per
frame on the frame thread, at least 10,000 frames at 2560×1440 beside the heaviest tick, with the first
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
