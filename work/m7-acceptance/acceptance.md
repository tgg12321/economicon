# M7 acceptance record

One row per item the M7 epic is accepted on (`work/m7-sample-game/goal.md`, `## Done when`), in the order the
epic lists them. A row names the evidence and what answering it gave; an item nothing answers yet is `open`
over the task of this goal's plan that closes it.

A row's proof names what shows the item holds:

- `test:<class>.<method>` - a test method a test project of this repository declares.
- `job:<job>` - a job of `.github/workflows/*.yml`.
- `file:<path>` - a file or folder of this repository the proof reads or runs.
- `verb:<verb>` - a verb of the engine CLI the proof goes through.
- `open:<task>` - nothing answers the item yet; that task of `plan.json` closes it.

`M7AcceptanceRecordTests` reads this file: it fails when an epic item has no row, when a row's proof is of no
known kind, when a row names a test method no test project declares, an `econ` verb this econ has not got, a
path that is not in the repository or a job no workflow has, when an open row waits on a task this goal has
not got, and when a row claims a result over an open proof or is open with no reason given. The results below
are from running each proof on 2026-12-26 in the session that wrote this file (T1); `progress.md` holds the
commands and what each printed.

| Item | What the epic is accepted on | Proof | Result |
|------|------------------------------|-------|--------|
| `1` | Every child merged and CI on `main` green on all three systems and the NativeAOT job | `job:check` `job:native-aot` `file:.github/ci-machines.ps1` `test:CiMachinesTests.CiMachines_OnAPullRequestOrAPush_AreWindowsAndBothLinuxProcessors` `test:CiMachinesTests.CiMachines_EveryNightOrStartedByHand_HaveTheMacToo_RunningBothHalvesOfTheGate` `open:T8` | open: five of the six children are on `main`; this one is not, so the item cannot close before its own pull request does. CI itself is green: run 51995982905 on `main` (`0f17839c`) passed on Windows x64, Linux x64, Linux ARM64 and `native-aot` |
| `2` | The release build starts, plays, saves, closes and carries on from the save on Windows, Linux and macOS, driven by widget ID | `file:.github/release-start.ps1` `file:.github/idle-control.ps1` `job:release` `test:PackedGameTests.APackedWindowsBuild.ThePackedFolder_HoldsTheProgram` `test:IdleControlStepsTests.CheckJob_PlaysTheGameItBuilt_WithTheClientThatShips` | ran on this PC: the packed win-x64 build (86.4 MB, 265 files) started from an unpacked folder with no SDK in reach and drew its first frame in 2.39 s on direct3d12, then played by widget ID from a new game to a saved game carried on, the carried-on and live runs both hashing `07843314976a426f`. Linux x64 and macOS ARM64: the `release` jobs of run 51961034370 on `main` |
| `3` | A table in the sample's README names each engine subsystem of design section 3 with the place the game uses it, and a test fails when a public engine assembly is neither referenced nor listed with a reason | `file:docs/guide/parts-of-the-engine.md` `test:EngineMapTests.TheMap_AgainstTheEnginesProjects_NamesEveryPublicAssembly` `test:EngineMapTests.EveryCommandTheMapNames_IsAVerbThisEconHas` `open:T2` | open: `samples/IdleGame` has no README at all, and nothing holds a row to the game actually referencing the assembly it names, so a row that went stale would stay quiet. The engine's own map is held to the projects of `src` in both directions (7 tests, green) |
| `4` | Bots play for 1,000,000 ticks over 16 seeds with every invariant on | `test:BotSoakTests.GreedyBot_PlayingAHundredThousandTicks_StartsOverAndKeepsItsBooks` `test:BotSoakTests.RandomBot_PlayingAHundredThousandTicks_KeepsItsBooks` `open:T5` | open: the soak that exists plays 100,000 ticks over four seeds a bot in the slow tier, a sixteenth of the ticks and a quarter of the seeds the epic asks for. T4 writes the soak and its short version, T5 splits the 16 seeds across nightly jobs |
| `5` | The design's section 9 targets hold at the sizes in the epic's *Performance* | `verb:bench` `file:benchmarks/baselines.jsonl` `open:T9` | open: held by the owner's pause of 2026-12-22 on heavy performance runs on his PC. The timings and the baselines are T9's and are never run early |
| `6` | A data mod and a C# mod each change the game with no game file edited | `test:IdleGameModPackTests.Manifest_OfTheMod_SaysItCarriesNoCode` `test:IdleGameCodeModBuildTests.Build_OfTheCommittedMod_FromTheKitsFeedAlone_Compiles` `test:IdleGameCodeModBuildTests.Run_OfTheScenarioTheModShips_PlaysTheGameTheDataModAndTheCodeModTogether` `test:IdleGameModsNamedByNoGameOrEngineFileTests.TheGamesOwnFolders_NameNeitherMod` `verb:content` | ran here: 57 tests green over the data mod's pack, the code mod's project and the search that no game or engine file names either mod, and 27 green over the code mod built outside the solution from the packed kit, run beside the data mod and replayed |
| `7` | The game reaches the engine only through its public API | `test:GamePublicApiTests.TheEngine_LetsNoSampleSeeItsInternals` `test:GamePublicApiTests.Build_OfAGameOutsideTheSolution_ReachingPastThePublicApi_Fails` `test:GameOutsideTheSolutionTests.ReleaseBuild_WithTheEngineRootInTheGamesOwnProps_ShipsTheEngineBesideTheGame` | ran here: 15 tests green in 40 s, a game built outside the solution against the engine's assemblies compiling and the negative probe that reaches past the public API failing on `CS0122` |

## What is still open

Four of the seven items are open, each over a task of this goal: the subsystem table (T2), the soak's size
(T4 and T5), the performance targets (T9, held by the owner's pause) and the merge itself (T8). The other
three were answered by running them here.

The epic's item 2 also asks for the release build started once by hand on the owner's PC. It was started and
played here, on his machine, from an unpacked folder with no SDK in reach; whether he wants to see it himself
is his, and T8 lists it for him.

T8 rewrites this file at the end of the goal with what each task closed, and states for the owner what a game
author still lacks.
