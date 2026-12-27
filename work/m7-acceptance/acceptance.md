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
not got, and when a row claims a result over an open proof or is open with no reason given.

T1 wrote this file on 2026-12-26 with four items open. T8 rewrote it on 2026-12-27 against the work T2 to T7
finished: the results below are from running each proof, and `progress.md` holds the commands and what each
printed, under the task that ran it.

| Item | What the epic is accepted on | Proof | Result |
|------|------------------------------|-------|--------|
| `1` | Every child merged and CI on `main` green on all three systems and the NativeAOT job | `job:check` `job:native-aot` `file:.github/ci-machines.ps1` `test:CiMachinesTests.CiMachines_OnAPullRequestOrAPush_AreWindowsAndBothLinuxProcessors` `test:CiMachinesTests.CiMachines_EveryNightOrStartedByHand_HaveTheMacToo_RunningBothHalvesOfTheGate` `open:T8` | open: five of the six children are on `main`; this one is not, so the item cannot close before its own pull request does. Nothing waits on a fix. CI itself is green: run 52027886798 on `main` (`96d8ba99`, 2026-12-26) passed all 28 jobs, among them `check` on Windows x64, Linux x64 and Linux ARM64, `native-aot`, and `compare-trails`, which holds the three systems to one trail |
| `2` | The release build starts, plays, saves, closes and carries on from the save on Windows, Linux and macOS, driven by widget ID | `file:.github/release-start.ps1` `file:.github/idle-control.ps1` `job:release` `test:PackedGameTests.APackedWindowsBuild.ThePackedFolder_HoldsTheProgram` `test:IdleControlStepsTests.CheckJob_PlaysTheGameItBuilt_WithTheClientThatShips` | ran on this PC (T1): the packed win-x64 build (86.4 MB, 265 files) started from an unpacked folder with no SDK in reach and drew its first frame in 2.39 s on direct3d12, then played by widget ID from a new game to a saved game carried on, the carried-on and live runs both hashing `07843314976a426f`. Linux x64 and macOS ARM64: the `release` jobs of run 51961034370 on `main`, and `release` is green again in run 52027886798 |
| `3` | A table in the sample's README names each engine subsystem of design section 3 with the place the game uses it, and a test fails when a public engine assembly is neither referenced nor listed with a reason | `file:samples/IdleGame/README.md` `test:IdleGamePartsTests.TheTable_AgainstTheEnginesProjects_HoldsARowForEveryPublicAssembly` `test:IdleGamePartsTests.TheTable_NamesEverySubsystemOfTheArchitecture` `test:IdleGamePartsTests.EveryPartNoProjectOfTheGameReaches_IsARowWithAReasonAndNoFile` `test:IdleGamePartsTests.EveryPartTheTableSaysTheGameUses_IsReachedByTheProjectOfTheFileItNames` `file:docs/guide/parts-of-the-engine.md` `test:EngineMapTests.TheMap_AgainstTheEnginesProjects_NamesEveryPublicAssembly` | answered by T2: `samples/IdleGame/README.md` is new and holds nineteen rows over eight subsystems, eleven parts used by a named file of the game and eight carrying a reason. `IdleGamePartsTests` (9 tests, 78 ms) holds a row for every project of `src` declaring a public API and no other, every row under a subsystem the architecture has, and - the tooth T1 found missing - every part a row says the game uses reached by the reference closure of the project of the file it names. All three teeth were planted, watched red and reverted (T2's entry). The engine's own map page keeps its separate table, held to `src` by `EngineMapTests` |
| `4` | Bots play for 1,000,000 ticks over 16 seeds with every invariant on | `file:samples/IdleGame.Soak` `job:soak` `file:.github/workflows/nightly.yml` `test:NightlySoakJobTests.NightlyWorkflow_SoaksEverySeedOfTheNightlyOnceBetweenItsShards` `test:ShortSoakTests.TheNightlySoakOverAFractionOfItsTicks_PlaysEverySeedWithBothBots_AndBreaksNoRule` `test:SoakAllocationTests.AWarmedTickOfASoakedSeed_AllocatesNothing` | answered by T4 and T5: `samples/IdleGame.Soak` plays a named seed range with every invariant checked on every tick, and the nightly `soak` job plays all sixteen seeds with both bots for 1,000,000 ticks each, four seeds to a shard. Run [52019144445](https://github.com/tgg12321/economicon/actions/runs/52019144445) (`2fc16403`) passed all four shards, **32,000,000 ticks under every invariant** in 57 to 89 s a shard, each printing its eight seeds and uploading its report; the planted-break run [52018930854](https://github.com/tgg12321/economicon/actions/runs/52018930854) reddened all four within a minute, naming the seed, the bot, the rule and the tick. A short version of the same range runs with the slow tests, and a warmed soaked tick allocates nothing. T9 plays the same million ticks on the owner's own quiet PC, which is this goal's held item, not the epic's |
| `5` | The design's section 9 targets hold at the sizes in the epic's *Performance* | `verb:bench` `file:benchmarks/baselines.jsonl` `open:T10` | open: T10's to measure. Two of the three targets were taken on the owner's quiet PC on 2026-12-26 in a window the orchestrator granted (T9's entry): the large save's tick at a hundred thousand workshops, inside its budget at 0 bytes with its stored baseline untouched, and catching up eight hours away, inside the budget T7 proposed and recorded as that scenario's first baseline - the owner reads that budget as `A3`. The third, a normal game of a thousand workshops drawn at 2560x1440 against section 9's frame budget, has no instrument in this repo: every drawn scenario of `econ bench presentation-acceptance` is an engine scene and neither scenario of `econ bench idle` draws. T10 adds the drawn scenario to the `idle` suite and measures it in a window of its own; the owner reads that choice as `A4` |
| `6` | A data mod and a C# mod each change the game with no game file edited | `test:IdleGameModPackTests.Manifest_OfTheMod_SaysItCarriesNoCode` `test:IdleGameCodeModBuildTests.Build_OfTheCommittedMod_FromTheKitsFeedAlone_Compiles` `test:IdleGameCodeModBuildTests.Run_OfTheScenarioTheModShips_PlaysTheGameTheDataModAndTheCodeModTogether` `test:IdleGameModsNamedByNoGameOrEngineFileTests.TheGamesOwnFolders_NameNeitherMod` `verb:content` | ran here (T1): 57 tests green over the data mod's pack, the code mod's project and the search that no game or engine file names either mod, and 27 green over the code mod built outside the solution from the packed kit, run beside the data mod and replayed. T3 added a four-peer case to that same fixture: the game with both mods ends on one state of its own on all four peers |
| `7` | The game reaches the engine only through its public API | `test:GamePublicApiTests.TheEngine_LetsNoSampleSeeItsInternals` `test:GamePublicApiTests.Build_OfAGameOutsideTheSolution_ReachingPastThePublicApi_Fails` `test:GameOutsideTheSolutionTests.ReleaseBuild_WithTheEngineRootInTheGamesOwnProps_ShipsTheEngineBesideTheGame` | ran here (T1): 15 tests green in 40 s, a game built outside the solution against the engine's assemblies compiling and the negative probe that reaches past the public API failing on `CS0122`. Still true of everything this goal added: `samples/IdleGame.Soak` is a program of the sample's own and declares its own public API |

## This goal's own items, beside the epic's

Two *Done when* items of `work/m7-acceptance/goal.md` are not epic rows and are recorded here:

- **Several players' machines agree.** Answered by T3: four in-process peers of the idle game, each opening the
  packs for itself, driven by the game's own greedy and random bots, play 1,000 ticks and agree on all 1,000
  checkpoints, with the game alone (`dd9f04959a44222f`) and with both mods (`a596651db4e08ea2`).
  `IdleGamePeersTests` also holds that the bots' commands really went round the group, that a command reaching
  one peer only is caught at its tick and names the peer and the store, and that a warmed four-peer tick
  allocates nothing. The agreement is a thing the CLI reports too: `econ run <scenario> --peers 4 --json`.
- **Failures are useful.** Answered by T6: the game can be asked to break one of its own rules, a shipped
  scenario asks it to, and the failed run's bundle is reproduced by one `econ replay` of the bundle the run
  folder holds, with the game's pack given, which met the same rule, source, module and tick over seven of
  seven checkpoints. The soak leaves the same bundle for the first broken seed, so a red nightly shard hands
  back a file and not only a line of text.

## What is still open

Two of the seven epic rows:

- **The merge itself (row 1, T8).** Five children are on `main`; this goal is the sixth and closes the item
  when its pull request does. Nothing is waiting on a fix.
- **The section 9 targets (row 5, T9).** The timings on the owner's PC and the first baselines of the two new
  scenarios. The pause that held them is lifted; T9 takes them in the quiet window.

The epic's row 2 also asks for the release build started once by hand on the owner's PC. It was started and
played here, on his machine, from an unpacked folder with no SDK in reach; whether he wants to see it himself
is his.

## What a game author still lacks

- The engine has no command that plays a game for a long run with bots; a game writes that program itself, as
  the sample did.
- Nothing drives bots across several machines from the command line either; a game proves that agreement in
  its own tests.
- A game gets no ready-made nightly job for its long run; it copies the shape of the sample's.
- The speed limits are still to be measured on the owner's own quiet machine; that is the last task here.
- The limit for catching up on time away is proposed from one measurement and still waits on the owner.
- The machines that run the checks online draw in software, so what the game looks like at speed can only be
  judged on a real machine.
