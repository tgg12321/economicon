# M3 acceptance record

One row per item the M3 epic is accepted on (`work/m3-content-data-mods/goal.md`, `## Done when`). An item
that lists a bullet per child goal is accounted for by one row per child instead of a row of its own, so its
key reads `<item>.<child>`.

A row's proof names what shows the item holds:

- `test:<class>` - a test class in `tests/`, run by `check.ps1`.
- `job:<job>` - a job of `.github/workflows/*.yml`.
- `file:<path>` - a file of this repository the proof reads or runs.
- `run:<repository>#<id>` - a CI run of another repository, named by its owner and name with the run id,
  for a gate that cannot be run from here at all. The trading game's own check is the only one.
- `gap:<what is missing>` - nothing in the repository proves this yet; the task in *Checked by* closes it.

Item 3 is accounted for stage by stage as well, in *Validation stages* below: each stage of a content load
names the two seeded-fault tests it is accepted on, as `<class>.<test>`. Items 5 and 6 are accounted for
clause by clause in *Changed-pack saves*, which also names the gate each clause's tests run in. Items 7 and 8
are accounted for child by child as well, in *Mods* and *Visibility* below: each child names the tests its mod
is accepted on and how that mod reaches a run, and the command its JSON surface is read through with the tests
of that surface and of its bound, total and paging.

`AcceptanceRecordTests` reads this file: it fails when an item has no row, when a row names a test class, job
or file that has left the repository, when a stage or a changed-pack case names a test the repository no
longer has or one the full check does not run, when a changed-pack case claims the fast gate for a test only
the full gate runs, when a child of item 7 or 8 is missing from the table below it, reaches its mod some other
way than as a pack or through the public module API, or is read through a command the binary does not have,
or when a row points at a task this goal does not have. The rows are
filled in from the inventory at planning time; each is confirmed, or its gap closed, by the task named in
*Checked by*, which writes its verdict in the last cell. The record is the milestone's acceptance only once
every row reads `met` over a proof that is not a gap, which `AcceptanceRecordTests` holds it to as well, and
the result it comes to is stated for the owner in *The result* at the end of this file.

| Item | What the epic is accepted on | Proof | Checked by | Verdict |
|------|------------------------------|-------|------------|---------|
| `1` | Every child merged and CI green on Windows x64, Linux x64, macOS ARM64, NativeAOT and the cross-machine comparison, and the full gate green on the owner's PC | `job:check` `job:native-aot` `job:compare-trails` `file:.github/compare-trails.ps1` `test:CompareTrailsTests` | T8 | met |
| `2` | Round trip: the sample base pack loads, is written back as def files, and reloads equal def by def with the same fingerprint, byte-identical across four builds | `test:ContentRoundTripTests` `test:ContentFingerprintRoundTripTests` `test:CanonicalContentTests` `job:check` `job:compare-trails` `file:.github/compare-trails.ps1` `test:CompareTrailsTests` `file:.github/sample-fingerprints.ps1` `test:SampleFingerprintsTests` `test:CiWorkflowTests` `file:.github/macos-gate.slnf` `test:GateSolutionTests` | T3 | met |
| `3` | Precise errors: four validation stages, each fault reported exactly once with pack, file, line and IDs, every fault of a stage in one run | `test:ContentValidateDefsTests` `test:ContentValidateReferencesTests` `test:ContentValidateResolvingTests` `test:ContentValidateRulesTests` `test:ContentValidateGoldenTests` `test:PackSetTests` `test:PackVersionRangeTests` `file:.github/sample-validation.ps1` `test:SampleValidationTests` `test:CiWorkflowTests` `job:check` `job:native-aot` | T4 | met |
| `4` | Data mod: adds, replaces, patches and removes defs and patches a parent, in the database and in a world, with no engine file naming it | `test:SampleDataModDatabaseTests` `test:DefOperationTests` `test:SampleDataModWorldSettingsTests` `test:SampleDataModStocktakeTests` `test:EngineSourcesNameNoModTests` | T7 | met |
| `5` | Save after a mod is added: a reference gets a new dense ID, every `pack:name` holds, the diff shows nothing, the log replays, the world ticks on | `test:SampleDataModAddedSaveTests` `test:SampleDataModSnapshotDiffTests` `test:SampleDataModLoadRemapTests` `test:SampleDataModRestoreRemapTests` | T6 | met |
| `6` | Save after a needed mod is removed: nothing loads, `econ run` exits 3, and exactly the missing packs and names are listed to the CLI and to the public load call | `test:SampleDataModLoadMissingContentTests` `test:RunSaveTests` `test:SampleDataModSaveTests` | T6 | met |
| `7.m3-content-packs` | A mod pack loads after the pack it depends on whatever their IDs, a player order is used, a later pack's file wins, a pack carrying code is listed as such | `test:ModPackTests` `test:PackOrderTests` `test:PackSetTests` | T7 | met |
| `7.m3-defs-binding` | `TestMod` declares its own def type and registers it through the public registry, loaded and validated like an engine type | `test:TestModDefsTests` `test:DefTypeRegistryTests` `test:ModuleDefTypesTests` | T7 | met |
| `7.m3-defs-database` | `TestMod`'s defs get dense IDs, appear in the ID table and are cross-referenced from base defs | `test:TestModDefsTests` `test:TestModResolvingTests` `test:ContentIdsCommandTests` | T7 | met |
| `7.m3-inheritance-patching` | The database half of the data mod item | `test:SampleDataModDatabaseTests` `test:DefOperationTests` | T7 | met |
| `7.m3-fingerprint` | Adding the mod changes the fingerprint, patching one world setting changes it, the round trip keeps it | `test:SampleDataModFingerprintTests` `test:ContentFingerprintRoundTripTests` `test:ContentFingerprintPartsTests` | T7 | met |
| `7.m3-schema-session-checks` | Peer and replay refusals name the differing pack or module, the content scenario plays as several peers in CI, `TestMod`'s def type gets its schema | `test:SessionStartCheckTests` `test:TestModPeersTests` `test:TestModReplayTests` `test:SampleDataModSchemaTests` `test:EveryScenarioAsPeersTests` `job:multi-peer` `test:CiWorkflowTests` `file:scenarios/pack-load.json` `file:scenarios/pack-mod-load.json` | T5 | met |
| `7.m3-world-content` | The world half of the data mod item: world settings and tunable defaults are defs the mod patches, and `TestMod` registers its type through the module API | `test:SampleDataModWorldSettingsTests` `test:SampleDataModTunableDefaultTests` `test:TestModWorldDefsTests` `test:ModuleDefTypesTests` | T7 | met |
| `7.m3-rules-compile` | A rule in the mod compiles and evaluates through the base path; a broken one fails validation with pack, file and line | `test:ModRuleTests` `test:TestModRuleTests` `test:ContentValidateRulesTests` | T7 | met |
| `7.m3-rules-world` | The mod patches a formula, adds a modifier and adds a def a base system evaluates; the hash trail changes and matches on every system | `test:SampleDataModRulesTests` `test:ModuleRuleValuesTests` `test:TestModRuleValuesTests` `test:PackRulesTrailTests` `job:compare-trails` `file:.github/compare-trails.ps1` `test:CompareTrailsTests` `test:CiWorkflowTests` | T5 | met |
| `7.m3-hot-reload` | Editing a field in the mod while a headless world runs puts the new value in use at a tick boundary, in the log and the report | `test:SampleDataModReloadTests` `test:RunReportReloadTests` | T7 | met |
| `7.m3-save-pack-changes` | The two save items | `test:SampleDataModAddedSaveTests` `test:SampleDataModLoadMissingContentTests` | T7 | met |
| `8.m3-content-packs` | `econ content validate --json` lists the packs in load order with version, dependencies, why each sits where it does and whether it carries code | `test:ContentValidateGoldenTests` `test:SampleDataModValidateGoldenTests` | T7 | met |
| `8.m3-defs-binding` | Every error carries pack, file, line, stage and the IDs involved | `test:ContentValidateDefsTests` `test:ContentValidateReferencesTests` | T7 | met |
| `8.m3-defs-database` | One resolved def prints by `pack:name` with the pack, file and line each field came from, and the ID table prints | `test:ContentDefCommandTests` `test:ContentIdsCommandTests` `test:DefProvenanceTests` | T7 | met |
| `8.m3-inheritance-patching` | The same printing, with each field's value traced to its own file, a parent or a patch | `test:ContentDefCommandTests` `test:SampleDataModDefPrintTests` `test:DefProvenanceTests` | T7 | met |
| `8.m3-fingerprint` | `econ content validate --json` prints the fingerprint and its pack, module and content-hash parts | `test:ContentValidateFingerprintTests` `test:ContentFingerprintPartsTests` | T7 | met |
| `8.m3-schema-session-checks` | `econ content schema` writes one JSON Schema per def type, `TestMod`'s included; refusals print the differing pack or module and both fingerprints | `test:ContentSchemaCommandTests` `test:SampleDataModSchemaTests` `test:SessionStartClaimTests` `test:PlaySessionRefusalTests` `test:ReplayContentTests` | T7 | met |
| `8.m3-world-content` | Defs and the ID table are reachable by `pack:name` through the state queries and the control API | `test:InspectContentQueryTests` `test:SampleDataModServedQueryTests` `test:ServedDefQueryTests` `test:WorldDefQueryTests` | T7 | met |
| `8.m3-rules-compile` | A compiled rule prints next to its source position | `test:ContentRulesCommandTests` | T7 | met |
| `8.m3-rules-world` | A rule that fails at run time is logged with tick, system, pack, file and line, and the world keeps running | `test:RunRuleFailureTests` `test:RuleFailureTests` `test:InspectRuleBindingsTests` | T7 | met |
| `8.m3-hot-reload` | Every reload is reported with its tick, result, new fingerprint and errors; a refused reload leaves the old content in use and says why | `test:ReloadsJsonTests` `test:ServedReloadTests` `test:ReloadRefusalTests` `test:ReplayReloadTests` | T7 | met |
| `8.m3-save-pack-changes` | A loaded save's report lists the packs it was saved with and the packs now loaded, plus the refusal list | `test:SampleDataModSaveTests` `test:RunSaveTests` `test:SampleDataModLoadMissingContentTests` | T7 | met |
| `9` | Speed: the bench suite exits 0 with a stored baseline per scenario, def lookup, rule evaluation and modifier combining allocate nothing per tick, and `core-load` holds its budget while content reloads | `file:benchmarks/baselines.jsonl` `test:DefDatabaseTests` `test:CompiledRuleAllocationTests` `test:ValueModifiersAllocationTests` `test:DefsLookupLoadTests` `test:RulesLoadTests` `test:ModifierLoadTests` `test:ReloadUnderLoadTests` | T2 | met |
| `10` | `check.ps1 -Full` passes in `tradegame-game` built against engine `main`, with no file in that repository changed | `run:tgg12321/tradegame-game#50484991570` | T8 | met |

**The gate item 10 rests on runs outside this repository.** Nothing here can build the trading game, so the
row names the run that did: run 50484991570 of `tgg12321/tradegame-game`, the scheduled `check` workflow on
that repository's `main` (commit `ea0ed964`) at 2026-12-19T12:03:18Z. It checked the engine out at `main`
rather than at the game's pinned version, printing
`engine: 4f2914df775b53e7ab38b1544a579813843b896c (asked for main)`, ran
`pwsh -NoProfile -File scripts/check.ps1 -Full` and reported `GREEN in 39.2s`. That engine commit is an
ancestor of this repository's `main`. No file of the game's repository is changed by this goal; its last
commit predates the goal.

**The gate item 1 is two gates, and the second one is timed.** CI's gate is the branch's own run 50526683603
of this repository, green over every job on commit `c99e30de`, the last commit of the goal before T9, and run
50544677405, green over every job on `9dd2c38b`, the goal's final code with `main` merged in. Beside
it the full gate `pwsh -NoProfile -File scripts/check.ps1 -Full` is run on the owner's PC, where the goal
began and ends; both of its T9 runs and their times are in `work/m3-acceptance/progress.md`. The local gate is
the one that can redden over a working engine, because the owner games on that PC while agents work and two
slow tests measure elapsed time:
`PublicationHandoverScaleTests.SequenceLock_AtPublishLoadsSize_MakesItsReaderReadAgain`, whose reader-retry
counter overflowed 32 bits during a spin that ran for minutes under contention (fixed in T9: the counter is
64-bit, and `SequenceLock_CountsTheReadsItThrowsAway_InSixtyFourBits` fails if it is narrowed again), and
`FrameReportTests.EndFrame_OfAFrameWhoseGpuWorkIsHeavy_ReportsAFrameTimeFarAboveItsCpuTime`, whose frame held
steady while the CPU's own part of it doubled under load (Q1, answered as A5 in
`work/m3-acceptance/questions.md`: the factor is unchanged and the measurement is now read from the quietest
of five overdrawn frames). Neither test was skipped, loosened or weakened.

## Validation stages

Item 3's four stages, each with the two seeded-fault tests it is accepted on: one fault is reported exactly
once, at its place, carrying the pack, the file and the IDs it is about; and a stage that fails reports every
fault it found in that one run and nothing from a later stage, which never ran. Each stage below stands for
the engine's own stages of a load (`src/Economicon.Content/ContentStage.cs`): `Reading` and `Ordering`,
`Binding`, `Resolving` with `References`, and `Rules`. Every test named here runs in `check.ps1 -Full`.

| Stage | One fault, once, at its place, with the pack, the file and the IDs | Every fault of the stage in one run, and none from a later stage |
|-------|-------------------------------------------------------------------|-----------------------------------------------------------------|
| Packs and load order | `PackSetTests.Open_TwoPacksClaimingOneId_ReportsTheDuplicateNamingBothManifests` | `PackSetTests.Open_EveryKindOfReadingFaultOnePerPack_ReportsThemAllInOneRun` |
| Parsing and fields | `ContentValidateDefsTests.ContentValidate_ADefSeededWithOneFault_ExitsOne_AndReportsItOnceAtItsLineWithWhatItIsAbout` | `ContentValidateDefsTests.ContentValidate_EveryKindOfDefFaultOnePerFile_ReportsThemAllInOneRun` |
| Parents, patches and references | `ContentValidateResolvingTests.ContentValidate_AnOperationOnADefNoPackDeclares_ExitsOne_AndReportsItOnceNamingTheOperation` | `ContentValidateResolvingTests.ContentValidate_EveryKindOfResolvingFaultOnePerFile_ReportsThemAllInOneRun` |
| Rules | `ContentValidateRulesTests.ContentValidate_ADefSeededWithOneRuleFault_ExitsOneAndReportsItOnceAtItsPlace` | `ContentValidateRulesTests.ContentValidate_BothKindsOfRuleFaultOnePerFile_ReportsThemBothInOneRun` |

## Session and replay refusals

Item 2's refusals, each with the tests it is accepted on. A peer whose content or modules differ from the
peer that orders the turns never joins the session, and a replay never runs over content other than the
content it recorded; every refusal names what differs, so the one who ran into it can tell which pack or
which module to change. Every test named here runs in `check.ps1 -Full`.

| What differs | What the refusal names | Accepted on |
|--------------|------------------------|-------------|
| A peer whose packs differ | the pack and its version, the position in the load order, or both whole fingerprints and the part that differs | `SessionStartCheckTests.Build_APeerMissingAPackTheOrderingPeerLoaded_RefusesTheGroupNamingThePackAndItsVersion` `SessionStartCheckTests.Build_APeerLoadingTheSamePacksInAnotherOrder_RefusesTheGroupNamingThePosition` `SessionStartCheckTests.Build_APeerWhoseDefsDifferUnderTheSamePacks_RefusesTheGroupNamingTheContentHash` `SessionStartCheckTests.Build_APeerClaimingOtherContent_CarriesBothWholeFingerprintsInTheRefusal` |
| A peer whose modules differ | the module and both versions, or the one version the group has | `SessionStartCheckTests.Build_APeerAtAnotherVersionOfAModule_RefusesTheGroupNamingTheModuleAndBothVersions` `SessionStartCheckTests.Build_APeerMissingAModuleTheOrderingPeerLoaded_RefusesTheGroupNamingTheOneVersion` `SessionStartCheckTests.Build_APeerLoadingAModuleTheOrderingPeerDidNot_RefusesTheGroupNamingTheOneVersion` `TestModPeersTests.Run_WithAPeerHoldingTheModAtAnotherVersion_RefusesTheRun_NamingTheModAndBothVersions` |
| A replay over other content | the pack the recording had, both content hashes, or the module and both versions | `ReplayContentTests.Of_ARecordingOverAPack_PlayedBackWithoutThatPack_RefusesNamingThePack` `ReplayContentTests.Of_ARecordingOverAPack_PlayedBackWithoutThatPack_CarriesBothFingerprintsAndTheirParts` `ReplayContentTests.Of_ARecordingPlayedBackOverEditedPacks_RefusesNamingBothContentHashes` `ReplayContentTests.Of_ARecordingWhoseModuleRanAtAnotherVersion_RefusesOnlyOnTheModuleList` `TestModReplayTests.Replay_OfTheModsRecording_WithoutTheModInTheCatalog_SaysItHasNoneOfThatModule` `TestModReplayTests.Replay_OfAReplayRecordedByAnotherVersionOfTheMod_SaysBothVersionsOfIt` |

## Changed-pack saves

Items 5 and 6 clause by clause, plus the third save case of the goal: one row per thing a save whose pack
list changed must show, the tests it is accepted on as `<class>.<test>`, and the gate that runs them.
`check.ps1` is the fast gate, which `check.ps1 -Full` runs too; `check.ps1 -Full` alone means at least one of
the tests is slow. The rows above name the test classes; these name the test inside each class that reaches
the clause, so that moving a clause's only assertion out of a class cannot leave the row above still looking
proved.

| Case | What it must show | Accepted on | Gate |
|------|-------------------|-------------|------|
| A reference under another dense ID, on the content it named | adding the data mod moves at least one saved reference's dense ID, and every reference comes back on the `pack:name` it was saved under | `SampleDataModAddedSaveTests.ReadAndRestore_OfABaseWorldsSaveWithTheDataModAdded_LeavesEveryReferenceOnTheContentItNamed` `SampleDataModRestoreRemapTests.Restore_OfASaveWhoseContentMoved_PutsATableColumnsReferenceOnTheSameName` `SampleDataModRestoreRemapTests.Restore_OfASaveWhoseContentMoved_PutsAComponentsReferenceFieldOnTheSameName` | `check.ps1` |
| No difference through the diff by pack and name | M2's snapshot diff between the save and the world it loaded into with the mod added lists nothing, because it compares by `pack:name` and not by dense ID | `SampleDataModAddedSaveTests.Between_ABaseWorldsSaveAndTheWorldItLoadedIntoWithTheModAdded_ListsNoDifference` `SampleDataModSnapshotDiffTests.Between_ASnapshotRestoredOntoTheOthersNumbering_ListsNothing` | `check.ps1` |
| The commands held for ticks to come, replayed | the commands the save carried for ticks that had not run act on the content they named, their payloads rewritten to this run's numbering | `SampleDataModAddedSaveTests.Advance_AfterReplayingTheSessionsCommandsWithTheModAdded_StocksTheContentTheyNamed` `SampleDataModLoadRemapTests.RestoreTheWorld_OfASaveWhoseSessionHoldsACommandForATickToCome_GivesItBackOnThisRunsNumbering` `SampleDataModLoadRemapTests.RestoreTheWorld_WithContentInTheSavedTurn_RemapsItsPayload` | `check.ps1` |
| The world ticking on with the mod's own content | after the load the world keeps ticking and holds content the mod brought, not only the base pack's | `SampleDataModAddedSaveTests.Advance_OfALoadedWorldCommandedToStockTheModsOwnContent_HoldsThatContent` | `check.ps1` |
| Nothing of the save loaded, the run ending in the content-missing code | a save whose state needs a pack that is gone leaves the world as its own packs built it, and `econ run` exits 3 | `SampleDataModSaveTests.Run_WithASaveWhoseStateNeedsAPackThatIsGone_LoadsNothingAndNamesEveryMissingPackAndName` `SampleDataModSaveTests.Start_WithASaveWhoseStateNeedsAPackThatIsGone_LeavesTheWorldItsPacksBuilt` `SampleDataModRestoreRemapTests.RestoreWhatWasChecked_AfterARefusedRemap_RefusesToRestoreAnything` | `check.ps1` |
| Exactly the missing packs and names, each with its state references | the listing holds every missing pack and every missing `pack:name` with how many references the state has to it, and nothing else, in text and as JSON | `SampleDataModSaveTests.Run_WithASaveWhoseStateNeedsAPackThatIsGone_WritesEveryMissingPackAndNameAsJson` `SampleDataModSaveTests.Run_WithAPageOfOneOverASaveMissingTwoNames_PagesThroughThemWithoutLosingAny` `SampleDataModRestoreRemapTests.RemapWhatWasChecked_OfASaveNeedingContentOfAPackThatIsGone_ListsEveryPackAndNameWithItsReferences` | `check.ps1` |
| The same list from the public load call | the engine's own load call gives a game the same packs and names the CLI printed, so a game need not parse the CLI to show them | `SampleDataModLoadMissingContentTests.ReadTheSave_OfASaveNeedingContentOfAPackThatIsGone_GivesBackEveryMissingPackAndName` | `check.ps1` |
| A save referring to none of a gone pack, loaded | a save made with a pack that is now gone still loads when no reference in its state is of that pack's content, through the public load call and through `econ run` | `SampleDataModLoadMissingContentTests.ReadTheSave_OfASaveNamingAGonePacksContentButReferringToNone_RestoresOntoThisRunsNumbering` `SampleDataModRestoreRemapTests.Restore_OfASaveNamingContentOfAPackThatIsGoneButReferringToNone_LoadsOntoThisRunsNumbering` `RunSaveTests.Run_WithASaveMadeWithAPackNothingInItsStateNeeds_LoadsItAnyway` | `check.ps1` |

## Mods

Item 7 child by child: the mod each child's bullet is about, how that mod reaches a run, and the tests it is
accepted on as `<class>.<test>`. Two mods carry the item between them: the data-only pack
`samples/SampleDataMod`, loaded as a pack like any other, and `testmods/TestMod`, which also registers def
types, rules and values through the public module API. *A pack* means the run reaches the mod's content only
by loading its folder in the pack set; *the public module API* means a module of the mod registered something
the run then used. This goal's own row stands for its goal.md *Moddability* line rather than an epic bullet:
the engine and the sample base pack name neither mod. Every test named here runs in `check.ps1 -Full`.

| Child | How the mod reaches the run | Accepted on |
|-------|-----------------------------|-------------|
| `m3-content-packs` | A pack | `ModPackTests.Open_AModWhoseIdSortsBeforeTheBasePacks_LoadsItAfterTheBasePack` `ModPackTests.Open_ThePlayerChoseAnOrderTheIdsDoNotGive_LoadsThePacksInTheOrderHeChose` `ModPackTests.Open_APathTheBasePackAndAModBothHold_FindsTheModsAndSaysWhatItOverrides` `ModPackTests.Open_APackThatSaysItCarriesCode_LoadsItsFilesAndIsListedAsCarryingCode` |
| `m3-defs-binding` | A pack and the public module API | `TestModDefsTests.Load_ThePacksDefOfTheModsOwnType_HasTheValueItsFileWroteForEveryFieldKind` `ModuleDefTypesTests.Of_AModuleThatBringsDefTypes_HoldsTheOnesItRegistered` |
| `m3-defs-database` | A pack and the public module API | `TestModDefsTests.Load_ThePacksOfBothDefTypes_GivesTheModsDefASlotAsItGivesTheBasePacksDefOne` `TestModDefsTests.Load_TheBasePacksDefAndTheModsReferringToEachOther_ResolvesBothAndBuildsTheDatabase` |
| `m3-inheritance-patching` | A pack | `SampleDataModDatabaseTests.Of_TheBasePackAndTheDataMod_GiveEveryDefTheModLeavesASlotUnderItsOwnName` `SampleDataModDatabaseTests.Of_TheChildThatLeavesThePatchedFieldOut_ReadsBackWithTheModsValue` |
| `m3-fingerprint` | A pack | `SampleDataModFingerprintTests.Of_TheBasePackUnderTheDataMod_ChangesTheValueAndListsBothPacks` `SampleDataModFingerprintTests.Of_TheModPatchingAWorldSettingToAnotherValue_ChangesTheValueAndNamesTheContentHash` `SampleDataModFingerprintTests.ContentFingerprint_TheBasePackUnderTheDataModWrittenBackOutAndLoadedAgain_IsTheSame` |
| `m3-schema-session-checks` | A pack and the public module API | `TestModPeersTests.Run_WithAScenarioTheModShips_AsPeers_AgreesAtEveryCheckpoint` `SampleDataModSchemaTests.Of_ADefTheSampleDataModChanges_IsAccepted` |
| `m3-world-content` | A pack and the public module API | `SampleDataModWorldSettingsTests.Build_AWorldHandedTheBasePackAndThenTheMod_RunsOnTheChunkSizeTheModPatchedIn` `SampleDataModTunableDefaultTests.Build_AWorldHandedTheBasePackAndThenTheMod_StartsTheFillStepAtTheValueTheModPatchedIn` `TestModWorldDefsTests.Run_WithAScenarioNamingTheBasePackAndTheModsPack_ListsTheModsOwnDefsAndTheBaseDefsTheyName` |
| `m3-rules-compile` | A pack and the public module API | `ModRuleTests.Of_ARuleInAModLoadedAfterTheBasePack_IsCompiledBesideTheBasePacksOwnRule` `TestModRuleTests.World_OfTheMod_ListsTheModsRuleUnderItsOwnIdAndModule` |
| `m3-rules-world` | A pack and the public module API | `SampleDataModRulesTests.Advance_OfAWorldWithTheMod_EvaluatesTheFormulaTheModPatchedIn` `TestModRuleValuesTests.Run_WithAScenarioNamingTheModsPack_AppliesTheRuleItWroteOverTheValuesItsModuleRegistered` |
| `m3-hot-reload` | A pack | `SampleDataModReloadTests.Advance_AfterAnEditorSavedADefFileOfAMod_ReadsTheSavedValueFromThatTickOn` |
| `m3-save-pack-changes` | A pack | `SampleDataModAddedSaveTests.ReadAndRestore_OfABaseWorldsSaveWithTheDataModAdded_LeavesEveryReferenceOnTheContentItNamed` `SampleDataModLoadMissingContentTests.ReadTheSave_OfASaveNeedingContentOfAPackThatIsGone_GivesBackEveryMissingPackAndName` |
| `m3-acceptance` | A pack and the public module API | `SamplePackNamesTests.NoFileTheEngineShips_NamesASampleDataPack` `SamplePackNamesTests.NoFileOfTheSamplePackThatBringsTheDefTypes_NamesASampleDataPack` `EngineSourcesNameNoModTests.EngineSources_NameTheStandInModNowhere` `EngineSourcesNameNoModTests.TheSampleBasePack_NamesTheStandInModNowhere` |

## Visibility

Item 8 child by child: the command an agent reads the child's surface through, the tests proving the surface
carries what the bullet asks for, and the tests proving that output is bounded, says how many there are in
all, and can be paged. Every command but `econ call` takes `--json`; `call` answers with the JSON the served
world gave, so it asks for none. The twelfth child, `m3-acceptance`, prescribes no surface of its own: its
record is read by `AcceptanceRecordTests`, named in the rows above. Every test named here runs in
`check.ps1 -Full`.

| Child | Read through | The surface | Bounded, with its total and its paging |
|-------|--------------|-------------|----------------------------------------|
| `m3-content-packs` | `econ content validate <packs> --json` | `ContentCommandTests.ContentValidate_AWholePackSet_ExitsZero_AndListsThePacksInLoadOrderWithTheReasonForEachPlace` `ContentValidateGoldenTests.ContentValidate_TheSampleBasePackAsJson_PrintsTheTextOfTheGoldenFile` | `ContentCommandTests.ContentValidate_MorePacksThanTheLimit_ShowsTheLimitAndSaysHowManyThereAre` `ContentCommandTests.ContentValidate_PagedPastTheLastPack_ShowsNoneAndStillSaysHowManyThereAre` |
| `m3-defs-binding` | `econ content validate <packs> --json` | `ContentValidateReferencesTests.ContentValidate_OneReferenceNamingNoLoadedDef_ExitsOne_AndReportsItOnceAtItsLine` | `ContentValidateDefsTests.ContentValidate_MoreDefFaultsThanThePageHolds_SaysHowManyThereAreAndPagesThroughThem` |
| `m3-defs-database` | `econ content ids <packs> --json` | `ContentIdsCommandTests.ContentIds_ThePacksOfASamplePackAndAMod_PrintsEveryDefsDenseIdWithItsName` | `ContentIdsCommandTests.ContentIds_APageOfTheTable_ShowsThatPageAndHowManyEntriesThereAreInAll` |
| `m3-inheritance-patching` | `econ content def --id <pack:name> <packs> --json` | `ContentDefCommandTests.ContentDef_AFieldOfTheDef_PrintsItsValueAndThePackFileAndLineItCameFrom` `SampleDataModDefPrintTests.ContentDef_TheDefTheDataModPatched_PrintsEachFieldWhereItsValueCameFrom` | `SampleDataModDefPrintTests.ContentDef_ADefOfTheDataModsSet_PrintsOnePageOfFieldsAndHowManyThereAreInAll` `ContentDefCommandTests.ContentDef_ThePageAfterTheFirst_PrintsTheFieldsTheFirstPagePassedOver` |
| `m3-fingerprint` | `econ content validate <packs> --json` | `ContentValidateFingerprintTests.ContentValidate_TheSampleBasePack_PrintsTheFingerprintAndItsThreeParts` | `ContentValidateFingerprintTests.ContentValidate_WithAPageSmallerThanThePackSet_StillPrintsEveryPackOfTheFingerprint` |
| `m3-schema-session-checks` | `econ content schema <folder> --json` | `ContentSchemaCommandTests.ContentSchema_WithJson_ListsEveryDefTypeWithItsFileAndTheDefFilesOwn` | `ContentSchemaCommandTests.ContentSchema_WithJsonAndAPageAskedFor_ShowsThatPageWithTheTotalAndWhatWasPassedOver` |
| `m3-world-content` | `econ inspect <run> def/<pack:name> --json` | `InspectContentQueryTests.Inspect_OfTheIdTableOfTheWorldsPacks_NamesEveryStoreAndEveryDefByPackName` | `WorldDefQueryTests.Write_OfTheIdTableFromTheEntryAnAnswerNamesNext_ReadsEveryEntryExactlyOnce` `WorldDefQueryTests.Write_OfADefFromTheFieldAnAnswerNamesNext_ReadsTheRestOfItsFields` |
| `m3-rules-compile` | `econ content rules <packs> --json` | `ContentRulesCommandTests.ContentRules_ARuleOfTheSet_PrintsItsCompiledStepsEachWithWhereItCameFrom` | `ContentRulesCommandTests.ContentRules_ALimitSmallerThanTheSet_ShowsAPageAndHowManyThereAreInAll` `ContentRulesCommandTests.ContentRules_ASkipPastTheFirstRule_ShowsTheRestOfThem` |
| `m3-rules-world` | `econ run <scenario> --json` | `RunRuleFailureTests.Run_AScenarioWhoseEffectDividesByZero_ReportsItWithTickSystemPackFileAndLine` | `RunRuleFailureTests.Run_AScenarioWithMoreFailingRulesThanTheWorldHolds_CountsWhatItHoldsAsTheTotal` |
| `m3-hot-reload` | `econ call world:reloads --limit <n>` | `ServedReloadTests.Reloads_AnEditThatLands_CarriesItsTickItsResultAndTheNewFingerprint` `ServedReloadTests.Reloads_AnEditThatDoesNotLoad_SaysWhereTheFaultIsAndThatTheOldContentStays` | `ReloadsJsonTests.Reloads_OfAPageThatReachesTheTotal_NameNoNextPage` `ServedReloadTests.Reloads_ALimitOutsideWhatTheHostAnswers_IsRefusedWithItsRange` |
| `m3-save-pack-changes` | `econ run <scenario> --json --load <save>` | `SampleDataModSaveTests.Run_WithASaveOfTheSameContentAsJson_ListsThePacksItWasSavedWithBesideThePacksLoadedNow` `SampleDataModSaveTests.Run_WithASaveWhoseStateNeedsAPackThatIsGone_WritesEveryMissingPackAndNameAsJson` | `SampleDataModSaveTests.Run_WithAPageOfOneOverASaveMissingTwoNames_PagesThroughThemWithoutLosingAny` |

## The result

**Verdict:** All 10 of the milestone's requirements are met.

What that comes to: the engine now reads a game's content from packs, an add-on can change what a world does
without a single engine file knowing it exists, and a saved game survives adding or removing one. Every one of
those claims has a check of its own, and every check runs by itself each time the engine is built.

Two of the requirements could not be settled by this engine's own checks alone. The engine was built and
checked on Windows, Linux, macOS and the build games ship as, and the same content produced the same signature
on all four. The trading game was built and checked against the newest engine, not against the version it
normally pins, and came back clean.

Two of the engine's own checks measure how long something takes, so they can go red on this PC when the
machine is busy with something else rather than because the engine is wrong. Both were put right while this
record was finished: one was counting too high a number to fit, and the other now takes the quietest of
several readings. Neither one was made easier to pass.

Nothing was switched off, skipped or loosened to reach this verdict, and no file of the trading game was
touched.
