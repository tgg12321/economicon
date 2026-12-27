# M5 acceptance record

One row per item the M5 epic is accepted on (`work/m5-game-ui-tools/goal.md`, `## Done when`). The epic gives
eleven items and none of them lists a bullet per child goal, so each item has one row of its own, keyed by its
number.

A row's proof names what shows the item holds:

- `test:<class>` - a test class in `tests/`, run by `check.ps1`.
- `job:<job>` - a job of `.github/workflows/*.yml`.
- `file:<path>` - a file of this repository the proof reads or runs.
- `run:<repository>#<id>` - a CI run of another repository, named by its owner and name with the run id, for a
  gate that cannot be run from here at all. The trading game's own check is the only one.
- `gap:<what is missing>` - nothing in the repository proves this yet; the task in *Checked by* closes it or
  reports it.

A row's verdict is `met` once its proofs are in and none of them is a gap, and `open` until then. T1 filled the
rows in from the inventory and left every verdict `open`; the task named in *Checked by* answers the row, and
T7 answers whatever is still open before the goal closes.

Items 9 and 10 are accounted for child by child as well, in *Mods* and *Visibility* below: each M5 child names
the tests its mod is accepted on and how that mod reaches a run, and the command its JSON surface is read
through with the tests of that surface.

`M5AcceptanceRecordTests` reads this file: it fails when an epic item has no row, when a row names a test
class, job or file that has left the repository, when a row calls an item met while resting on a gap, when a
row points at a task this goal does not have, when a child is missing from *Mods* or *Visibility*, reaches its
mod some other way than as a pack or through the public module API, is read through a command the binary does
not have, or names a test the repository no longer has or the full check does not run.

| Item | What the epic is accepted on | Proof | Checked by | Verdict |
|------|------------------------------|-------|------------|---------|
| `1` | Every child merged and CI green on Windows x64, Linux x64, macOS ARM64, NativeAOT and the hash comparison, with no headless or simulation assembly reaching the UI or the developer tools and the verbs that need neither running without them | `job:check` `job:check-part` `job:native-aot` `job:compare-trails` `test:PresentationArchitectureTests` `test:ReleaseBuildOfTheSampleTests` `test:ReleaseBuildWithoutTheToolsTests` `test:ModeOffCostsNothingTests` `test:HeadlessRunLoadsNoPresentationTests` | T7 | met |
| `2` | 10,000-row table at 144 fps: `ui-frame-load` drawn offscreen at 2560×1440 beside the heaviest tick inside the epic's frame budgets, 0 bytes on the frame thread, only the table's visible rows laid out and drawn, and the sample screen built entirely from engine UI | `test:SampleScreenFrameAllocationTests` `test:PresentationArchitectureTests` `test:UiFrameLoadTests` `test:UiFrameLoadScenarioTests` `test:PresentationAcceptanceTests` `gap:the frame times and the first baseline are held for a quiet window on the owner's PC` | T8 | open |
| `3` | Input on the next frame: a button click, a header click, Tab, an arrow key in the table and typed characters each show in the first frame begun after the event, at full speed and while paused, with the frames recorded, and a bound command's effect in the first frame after the tick that applies it | `test:SampleScreenInputTests` `test:GameHostTests` `test:SampleScreenWindowInputTests` `file:.github/sample-screen-control.ps1` `test:SampleScreenControlTests` `test:SampleScreenControlStepsTests` `job:check` | T4 | met |
| `4` | One layout at every size: the same widget tree and the same visible rows at 1920×1080, 2560×1440 and 3840×2160, every widget within one pixel of its logical bounds times the scale, a player multiplier of 1.25 reflowing it, each case rendered against its reference on all three systems | `test:SampleScreenSizeTests` `file:.github/sample-screen-capture.ps1` `file:.github/sample-screen-comparison.ps1` `test:SampleScreenCaptureTests` `test:SampleScreenComparisonTests` `test:SampleScreenReferenceTests` `job:check` | T7 | met |
| `5` | A data mod restyles one screen and adds another, and a test pack naming an unknown widget type, an unknown binding, an unknown style value and a duplicate widget ID fails `econ content validate` with pack, file and line for each | `test:SampleScreenModPackTests` `test:SampleScreenModPackValidateTests` `test:ModdedScreenTests` `test:ContentValidateScreenTests` `test:ScreenFaultTests` | T7 | met |
| `6` | Claude reads and drives the screen: the UI tree as JSON, bounded by default with totals and paging and the table's row total, then click, type, focus, scroll and sort by widget ID, each showing in the next frame's tree and screenshot, on all three systems and on a machine that cannot render | `test:ServedScreenTests` `test:ScreenCopyJsonTests` `test:ScreenCopyPagingTests` `test:RowsInTheTreeTests` `test:SampleScreenTableTests` `test:ServedScreenWithoutSdlTests` `file:.github/ui-acceptance.ps1` `test:UiAcceptanceTests` `test:UiAcceptanceJobTests` `job:check` | T5 | met |
| `7` | Dev tools: a bound key opens them over the running screen, the console, inspector, plots, profiler view, tunables, time controls and replay scrubber each do their own work driven by widget ID, and the release build without mod-development mode shows none of them and watches no file | `test:ThreeToolsByWidgetIdTests` `test:ToolsOverTheControlApiTests` `test:ServedConsoleTests` `test:RunConsoleEntriesTests` `test:InspectorTests` `test:ServedQueryTests` `test:PlotsTests` `test:ProfilerTests` `test:TunablesFromTheToolsTests` `test:TimeControlsTests` `test:ScrubberPanelTests` `test:ReleaseBuildOfTheSampleTests` `test:ReleaseBuildWithoutTheToolsTests` `file:.github/ui-acceptance.ps1` `test:UiAcceptanceTests` `test:UiAcceptanceJobTests` `job:check` | T5 | met |
| `8` | Mod-development mode: the switch by launch option and by the public settings call, a layout, a theme and a text edit each showing within 1 s, a def edit reloading under M3's rules, a faulty edit keeping the old content and naming pack, file and line, and nothing watching when the mode is off | `test:ModDevelopmentModeTests` `test:DataModReloadedOverTheSampleTests` `test:PresentationReloadTests` `test:PresentationReloadOverARealFolderTests` `test:PresentationReloadJsonTests` `test:ToolsReloadFaultTests` `test:ServedReloadTests` `test:ModeOffCostsNothingTests` | T7 | met |
| `9` | Mods: `TestMod.Presentation`'s view model, widget type, screen, tools panel, style class and bench scene, `TestMod`'s console command and inspector view, a data-only pack restyling the tools, and no engine file naming either mod | `test:WarmthTableTests` `test:WarmthBarTests` `test:ModWidgetLayoutTests` `test:ModInTheToolsTests` `test:TestModPresentationBenchTests` `test:ServedConsoleTests` `test:ServedInspectorViewTests` `test:RestyledToolsTests` `test:EngineSourcesNameNoModTests` `test:ModsPiecesInOneRunTests` | T6 | met |
| `10` | Visibility: `econ bench --json` reports the M4 frame fields plus widgets, rows, glyph runs and view-model changes for each UI scene; `econ info --json` lists both presentation assemblies with no sim tier and their declared public API files; `econ content validate --json` lists every screen, theme and text table by ID with its pack | `test:LayoutLoadTests` `test:DrawnTableLoadTests` `test:WidgetsLoadTests` `test:TypingLoadTests` `test:ChartLoadTests` `test:BindLoadScenarioTests` `test:UiFrameLoadScenarioTests` `test:NightlyInterfaceRowTests` `test:InfoCommandTests` `test:ContentValidatePresentationTests` `test:ContentValidateLayoutPackTests` `test:DeclaredApiFilesEconNamesTests` | T7 | met |
| `11` | `pwsh scripts/check.ps1 -Full` passes in `tradegame-game` built against engine `main`, with no file in that repository changed | `run:tgg12321/tradegame-game#51951166843` | T7 | met |

## Mods

The epic's Mods item child by child: the mod each child's Breakdown clause is about, how that mod reaches a
run, and the tests it is accepted on as `<class>.<test>`. Three mods carry the item between them:
`testmods/TestMod.Presentation`, which registers view models, widget types, screens, a tools panel and a bench
scene; `testmods/TestMod`, which registers a console command, a store and an inspector view through the public
module API; and the data-only packs under `testmods/packs` and the sample data mod, which are loaded as packs
like any other. *A pack* means the run reaches the mod's content only by loading its folder in the pack set;
*the public module API* means a module or a registration of the mod registered something the run then used.
`m5-table-spike` is the one child with no mod: the epic gives a spike none, as M4 did. This goal's own row
stands for its goal.md *Moddability* line rather than an epic clause. Every test named here runs in
`check.ps1 -Full`.

| Child | How the mod reaches the run | Accepted on |
|-------|-----------------------------|-------------|
| `m5-table-spike` | None: a spike | — |
| `m5-layout-tree` | The public module API | `FloorLedgerTests.Paint_TheModsOwnTableInItsOwnContainer_LaysItOutInsideTheContainersPadding` |
| `m5-widgets` | The public module API | `WarmthBarTests.KindFor_TheModsOwnKind_AnswersItBesideTheEnginesOwnKinds` `GameHostTests.NextFrame_AClickOnTheModsOwnWidget_ShowsItsFillMovedInThatFramesPixels` |
| `m5-keyboard-text-entry` | A pack | `NavigationBindingTests.Action_TheKeyTheModPatchedMovingTheFocusOnOnto_MovesItWhereTheKeyItReplacedNoLongerDoes` `NavigationBindingTests.Action_TheBindingTheModAdded_IsOnTheKeyAndModifierTheModNamed` |
| `m5-data-binding` | The public module API | `WarmthTableTests.LayOut_ATableBoundToTheModsWarmthByName_ShowsTheCellsThePublicationHandedOver` `WarmthTableTests.Refresh_ALabelAndACheckboxBoundToTheModsViewModelByName_ShowWhatThePublicationHandedOver` |
| `m5-themes-text` | A pack | `ThemeModPackTests.Load_TheDataModBesideTheBasePack_PatchesThatColourAndFontAndLeavesTheRestOfTheStyle` `ThemeModPackTests.Load_TheDataModBesideTheBasePack_RewordsThatTextAndLeavesTheOtherLanguage` |
| `m5-layout-files` | A pack and the public module API | `ModdedScreenTests.Load_AModMovingAWidgetFourLevelsDownByItsIdAlone_HoldsItUnderTheContainerItNames` `ModdedScreenTests.Load_AModAddingAScreenOverTheGamesViewModel_PublishesItAndBindsItsWidgets` `ModWidgetLayoutTests.Load_TheModsOwnPackNamingItsOwnWidgetKind_BuildsThatKindOnTheScreenItDeclares` |
| `m5-charts` | The public module API | `WarmthTrendTests.Paint_TheModsChartOfItsOwnPublishedValue_DrawsItsLineInsideThePlotAndNowhereElse` `WarmthSparkTests.WriteDrawList_WarmthAcrossTheFloor_DrawsOneLineInTheModsOwnColourAndWidth` |
| `m5-ui-control` | A pack and the public module API | `ServedScreenTests.AModsOwnWidget_IsReadAndDrivenByIdAndItsOwnStateFieldsShowTheChange` `WarmthBarTests.Click_TheModsOwnWidgetByItsId_WarmsItToTheMiddleOfItsTrack` |
| `m5-sample-screen` | A pack | `SampleScreenModPackTests.Open_TheModdedScreen_HoldsTheMovedWidgetUnderTheContainerTheModNames` `SampleScreenModPackTests.Click_TheModsOwnButtonByItsId_ShowsTheModsScreenInTheNextTree` |
| `m5-devtools-console` | A pack and the public module API | `ServedConsoleTests.Call_OfTheModsOwnConsoleCommand_AnswersWhatTheModuleWrites` `RunConsoleEntriesTests.RunningAnEntryFromTheConsoleAndFromTheControlApi_AnswersTheSameForAMethodAndForAModsCommand` `RestyledToolsTests.Open_WithTheDataModLoaded_DrawsEachToolsHeadingInTheInkTheModPatchedIntoTheTheme` |
| `m5-inspector-profiler` | A pack and the public module API | `ModInTheToolsTests.TheTools_OverAWorldTheModRegisteredInto_ShowItsStoreMetricViewAndSystemInOneRun` `ModInTheToolsTests.TheTools_WithTheModsOwnPackLoaded_HoldItsPanelBesideTheirOwnToolsWithItsOwnWidgetKind` |
| `m5-replay-scrubber` | The public module API | `ToolsFollowingAScrubbedWorldTests.TheInspector_AfterAJumpInAModsOwnRecording_ShowsTheStoreTheModPublishesAtThatTick` |
| `m5-mod-dev-mode` | A pack | `DataModReloadedOverTheSampleTests.SavedLayoutOfADataMod_WhileTheSampleRuns_ShowsOnTheScreenItPatches` `DataModReloadedOverTheSampleTests.SavedMistakeInADataMod_WhileTheSampleRuns_NamesThatModsOwnPackFileAndLine` |
| `m5-acceptance` | A pack and the public module API | `ModsPiecesInOneRunTests.TheModsPieces_InOneRun_WorkTogetherAndAreDrivenByWidgetId` `TestModPresentationBenchTests.Scenario_TheModsDrawnScene_IsTestmodFloorFrameAtTheEpicsSizeWindowAndBudget` `EngineSourcesNameNoModTests.EngineSources_NameTheStandInModNowhere` |

## Visibility

The epic's Visibility item child by child: the command an agent reads the child's surface through, and the
tests proving that surface carries what the child's goal asks for. Every command but `econ call` takes
`--json`; `call` answers with the JSON the served world gave, so it asks for none. Every test named here runs
in `check.ps1 -Full`.

| Child | Read through | The surface |
|-------|--------------|-------------|
| `m5-table-spike` | `econ bench engine --only engine:table-load --json` | `BenchTableLoadReportTests.Bench_ATableLoadPass_ReportsItsTimesBytesAndWhatItsFramesLaidOut` `BenchTableLoadReportTests.Bench_ATableLoadPass_ReportsWhatItsLastFrameLaidOutAndDrew` |
| `m5-layout-tree` | `econ bench presentation --only presentation:layout-load --json` | `LayoutLoadTests.LastFrameJson_AfterAFrame_ReportsWhatItLaidOutAndDrew` `DrawnTableLoadTests.LastFrameJson_AfterAFrame_ReportsWhatItLaidOutAndDrew` |
| `m5-widgets` | `econ bench presentation --only presentation:widgets-load --json` | `WidgetsLoadTests.LastFrameJson_AfterAFrame_ReportsWhatItLaidOutAndDrew` |
| `m5-keyboard-text-entry` | `econ bench presentation --only presentation:typing-load --json` | `TypingLoadTests.LastFrameJson_AfterAFrame_ReportsTheKeyboardAndCarriesNoTextOfAnyKind` |
| `m5-data-binding` | `econ bench presentation --only presentation:bind-load --json` | `BindLoadScenarioTests.BindLoadScene_Reported_SaysWhatItsFramesBoundBesideTheHostsOwnFrameNumbers` |
| `m5-themes-text` | `econ bench presentation --only presentation:theme-switch --json` | `PresentationSwitchJsonTests.Write_AfterASwitch_ReportsTheSetInUseAndWhatTheSwitchCost` `ContentThemeAndTextTests.ContentDef_ThatStyleWithTheDataModLoadedBesideIt_PrintsTheColourTheModPatchedIn` |
| `m5-layout-files` | `econ content validate <packs> --json` | `ContentValidatePresentationTests.ContentValidate_APackSetOfScreensThemesAndTextTables_ListsEachWithThePackItCameFrom` `ContentValidatePresentationTests.ContentValidate_AskedForOneOfEachPastTheFirst_BoundsEveryListingAndSaysWhatItPassedOver` |
| `m5-charts` | `econ bench presentation --only presentation:chart-load --json` | `ChartLoadTests.LastFrameJson_AfterAFrame_ReportsWhatTheChartsHeldReadAndDrew` `ReportedStateTests.Take_ALineChartAFrameHasDrawn_ReportsTheEndsOfItsValueAxisAndTheLabelsItKept` |
| `m5-ui-control` | `econ call ui:tree` | `ServedScreenTests.TheUiMethods_FromAServeWithAScreenHandedIn_AnswerTheShapesEveryHostAnswers` `ScreenCopyPagingTests.Take_AScreenPastTheDefaultLimit_HoldsTheLimitAndSaysMoreFollow` `RowsInTheTreeTests.Take_MoreRowsThanTheLimitAllows_HoldsTheLimitAndSaysWhereTheNextPageStarts` |
| `m5-sample-screen` | `econ call ui:tree` | `SampleScreenTreeTests.Tree_TheSampleScreen_HoldsTheTabsTheHeadingAndTheList` `SampleScreenTableTests.Tree_TheSampleScreensTable_HoldsFourColumnsTenThousandRowsAndTheNextRowToAskFor` |
| `m5-devtools-console` | `econ call world:console` | `ServedConsoleTests.Console_OfAServedWorld_ListsEveryOneTheWorldsModulesRegistered` `TunablesFromTheToolsTests.Tunables_OfAWorldOfBothKinds_AnswerEachWithItsTypeRangeAndValue_InIdOrder` |
| `m5-inspector-profiler` | `econ call world:query` | `ServedQueryTests.Query_OfATableStoreAtALimit_AnswersThatPageAndWhereTheNextStarts` `ServedInspectorViewTests.Query_OfAModsOwnView_AnswersTheRowsTheModWrote` `HostControlTests.MethodsFor_Frame_AnswersEachPassOfTheFrameTheHostLastSubmittedWithWhatItCost` |
| `m5-replay-scrubber` | `econ call ui:tree` | `ScrubbedRecordingOfTheSampleTests.TheScrubber_TakenForwardAndBackByWidgetId_LeavesTheHostHoldingTheRecordingsOwnStateThere` `ScrubbedRecordingOfTheSampleTests.AScrubbingRun_StoppedAfterAJump_ReportsTheRecordingAndWhereItsPlaybackStands` |
| `m5-mod-dev-mode` | `econ call world:reloads` | `ServedReloadTests.Reloads_AnEditThatLands_CarriesItsTickItsResultAndTheNewFingerprint` `PresentationReloadJsonTests.Write_AfterASaveWithAMistakeInIt_ReportsThePackFileAndLineAndTheContentStillInUse` |
| `m5-acceptance` | `econ bench presentation-acceptance --json` | `PresentationAcceptanceTests.BenchJson_AnAcceptancePass_ReportsEachScenesWindowItsPolicyItsBaselineIdentityAndTheBuild` `PresentationAcceptanceTests.RequiredScenes_OfTheAcceptanceSuite_AreExactlyTheScenesItDeclares` |

## The result

**Verdict:** 10 of the milestone's 11 requirements are met. One is open: the 144 fps run of the full-size
table, held for a quiet window on the owner's PC.

T1 opened this record with every row open and eight gaps; T2 to T6 closed six of them and T7 the last two.
What each row now rests on is in its own line above. Three things a reader should know about the evidence,
said here rather than left to be discovered:

- **The Mac leg is the nightly one.** Three rows (4, 6 and 7) rest on `job:check` for "all three systems".
  Windows x64, Linux x64 and Linux ARM64 run on every pull request; macOS ARM64 joins on the nightly schedule
  and on a dispatch (`.github/ci-machines.ps1`). So the three-system reading of a row is complete after the
  night that follows a merge - or before the merge, on a `workflow_dispatch` of the `check` workflow on this
  branch, which is what that trigger is there for.
- **Row 1's CI half is this goal's own pull request.** All fourteen other children are merged (the commits are
  in progress.md, T1); the row's "CI green" is green on the branch that carries this record, and the goal's
  own last *Done when* item is that run.
- **Row 11 was read from the game's own run of the morning of 2026-12-26** (run 51951166843, engine
  `ce2d5504`, GREEN in 39.8s). That engine commit was `main`'s tip about four hours before `m5-replay-scrubber`
  reached it, so the run holds thirteen of the milestone's fourteen other children; the game's gate runs
  against engine `main` every day at 13:00 UTC, which reads it again over the whole milestone after this goal
  merges. Between that commit and the one holding every child the engine's declared public API gained 88
  lines and replaced two: a record's constructor and deconstructor, and a console's constructor, each gaining
  one optional member (progress.md, T7).
