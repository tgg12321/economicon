# Progress

## 2026-12-26 - Planned 9 tasks

Nine, not the usual six to eight, for two reasons the goal itself sets. The held runs are a task of their own
because goal.md's *Performance* says so ("Those go in the last task, blocked with that reason"), and that task
can never be worked until the owner lifts his 2026-12-22 pause. And the evidence table is answered twice, at
each end of the goal: the *Approach* puts it first ("The evidence table first, then the usage test, peers, the
nightly job, the planted failure, and the held runs last") so the gaps are known before anything is built, and
the *Done when* item wants the finished answer with "what a game author still lacks" at the end. T1 and T8 are
those two, and T8 also carries the `tradegame-game` gate. Without them the plan is seven tasks.

### What the repo already has, read while planning

- The five other M7 children are all on `main` (`work/m7-idle-*`, `m7-release-build`, `m7-new-game-guide` each
  have their summary there), so no task of this plan waits on a sibling.
- `m5-acceptance` is a listed dependency and is **not** on `main` - only its `goal.md` is, and `goal/m5-acceptance`
  is in flight. Nothing in this goal's *Done when* reaches what that goal builds (`ui-frame-load`, the UI
  nightly rows), so no task is blocked by it. Per goal.md's *Dependencies* that is not an owner question; if a
  task turns out to need it, it is marked "waits on `m5-acceptance` reaching main".
- The subsystem item is half built. `docs/guide/parts-of-the-engine.md` already has a row per public engine
  assembly with what it is for, where the idle game uses it and what shows it, and `EngineMapTests` holds the
  page to the projects of `src` in both directions. What is missing is the sample's own readme (there is no
  `samples/IdleGame/README.md`) and the teeth the goal asks for: nothing today checks that an assembly on the
  page is actually *referenced* by the game, so a row saying "the game uses it here" cannot go stale loudly.
  T2 decides between a second table and one source of truth, and records the duplication either costs.
- Four in-process peers are an engine facility already: `PeerGroup` (`src/Economicon.Session`) with
  `Mismatches` and `CheckpointsCompared`, exercised by `PeerHashCheckTests` at exactly four peers with a
  planted drift. T3 is that construct pointed at the idle game and its two mods, not new engine work.
- The bots (`GreedyBot`, `RandomBot`) are driven only from in-process tests today, through `PlayerControls`;
  `econ run` plays a scenario's fixed command list, so no existing verb can drive a bot. That is what T4's
  decision record has to settle. `tests/IdleGame.Tests/BotSoakTests.cs` already plays 100,000 ticks on four
  seeds per bot under the invariants, in the slow tier.
- The soak cannot be an ordinary slow test: `scripts/check.ps1 -Full` runs every slow test, and CI runs the
  full gate, so a 16-seed million-tick fixture would land on every pull request. The nightly workflow is the
  place for it, and `.github/` is `open` in `quality/protected-paths.txt`, so T5 may write it with a reason.
  `nightly.yml` already has a `push: branches: ['nightly-try/**']` door for proving a job before it merges.
- The bundle item rests on finished engine work: `FailureBundle` and `FailureBundleWriter` are public in
  `Economicon.Persistence`, `econ run` leaves `failure.ebun` in the run folder of a failed tick and names it in
  `report.json`, and `econ replay <bundle>` reproduces it (`docs/formats/failure-bundle-file.md`). T6 plants
  the failure and shows the one command, rather than building any of that.
- `econ bench idle` has one scenario, `idle:game-load`, and one baseline on the owner's PC in
  `benchmarks/baselines.jsonl`. There is no catch-up scenario, which is why the epic left its budget to be set
  here from a measurement (T7).

## 2026-12-26 - T1: the epic's list answered, with the gaps named

`work/m7-acceptance/acceptance.md` holds a row for each of the seven *Done when* items of
`work/m7-sample-game/goal.md`, each with the evidence and what running it gave today, or `open` over the task
of this plan that closes it. Three items are answered by runs made here; four are open (T2, T5, T8, T9).

`M7AcceptanceRecordTests` (8 tests) reads the table. Its teeth were checked by planting each failure the task
asks for and seeing it red, then reverting: `verb:content` changed to `verb:contents` reddens
`Record_NamesOnlyVerbsThisEconHas` ("econ has: audio, bench, bisect, call, ..."), a test method renamed to one
no project declares reddens `Record_NamesOnlyTestMethodsATestProjectDeclares`,
`file:benchmarks/no-such-file.jsonl` reddens `Record_NamesOnlyPathsInTheRepository`, and dropping row 7
reddens `Record_HoldsARowForEveryItemTheEpicIsAcceptedOn`.

### What was run, and what it printed

Every item the record calls answered was run in this session, not read off a sibling's summary.

- **The release build's artifacts.** `dotnet msbuild quality/Economicon.Pack.targets
  -p:EconomiconPackProject=samples/IdleGame.Run/IdleGame.Run.csproj -p:EconomiconPackSystem=win-x64` packed
  265 files / 90,601,276 bytes with `release.json`, `README.txt`, `licences/` and the game's packs under
  `samples/`. The folder was copied to a temp folder of its own and started by
  `.github/release-start.ps1` with the SDK off the child process's path, as CI does: "The win-x64 build of
  version 1.0.0 is 86.4 MB in 265 files. It took 2.39 seconds from being started to the frame it drew, on
  direct3d12." Then `.github/idle-control.ps1` played that unpacked build by widget ID: the played run bought
  its workshop at tick 710 and reached tick 1412, the carried-on run reached 2650, and carried on to tick 2649
  it hashes `07843314976a426f` - the same hash as the same game played live to 2649. Exit 0 from both scripts.
- **The data mod and the C# mod.** `dotnet test tests/Economicon.Quality.Tests --filter
  "FullyQualifiedName~IdleGameModPackTests|FullyQualifiedName~IdleGameModsNamedByNoGameOrEngineFileTests|FullyQualifiedName~IdleGameCodeModProjectTests"`
  - 57 passed, 1 s. `--filter "FullyQualifiedName~IdleGameCodeModBuildTests"` - 27 passed, 28 s.
- **The public-API probe.** `--filter "FullyQualifiedName~GamePublicApiTests"` - 15 passed, 40 s.
- **The engine map, which is what item 3 has today.** `--filter "FullyQualifiedName~EngineMapTests"` -
  7 passed.
- **The three-system CI run on `main`.** `gh run view 51995982905` (`0f17839c`, push): `check`,
  `check-part`, `idle-mods`, `sample-mod`, `release` and `compare-trails` green on windows-latest,
  ubuntu-latest and ubuntu-24.04-arm, with `native-aot`, `packages`, `full-size-acceptance`, `multi-peer` and
  `release-numbers` green too. macOS joins only a scheduled or hand-started run
  (`.github/ci-machines.ps1`): in the scheduled run of the same day, 51961034370, the Mac's `check`,
  `idle-mods`, `multi-peer` and `release` jobs were all green.

### The gaps, against the task that closes each

- **No readme for the sample at all** (epic item 3, **T2**). `samples/IdleGame` has no `README.md`, so the
  table the item asks for is not there. `docs/guide/parts-of-the-engine.md` carries the per-assembly table and
  `EngineMapTests` holds it to the projects of `src` in both directions, but nothing checks that the game
  *references* the assembly a row says it uses, so a row that went stale would stay quiet. Both halves are
  T2's, as its own entry in plan.json says.
- **The soak is a sixteenth of the size** (epic item 4, **T4** and **T5**). `BotSoakTests` plays 100,000 ticks
  over four seeds a bot in the slow tier; the epic asks for 1,000,000 over sixteen. T4 writes the soak with the
  short version, T5 splits the sixteen seeds across nightly jobs.
- **The performance targets are untouched** (epic item 5, **T9**), held by the owner's pause of 2026-12-22.
  Nothing here ran a timing or wrote a baseline.
- **Item 1 cannot close from inside the goal** (**T8**): five of the six children are on `main` and this one is
  not, so the merge itself is the last thing it waits on.

Nothing found breaks an epic item in a way no task of this plan already covers, so no task was added.

Chose a record of M7's own beside M3's over extending `work/m3-acceptance/acceptance.md`: the two answer
different epics and M3's is a merged milestone's accepted evidence, which this goal has no business rewriting.
The proof-kind grammar follows M3's, with `test:` naming a method rather than a class (the task asks for
methods) and `verb:` added for the CLI verbs a proof goes through.

Chose to move the lookups the two records share into `AcceptanceRecord` rather than write a second copy:
backticked cells, the *Done when* block, the test-source search, the workflow jobs, a goal's planned tasks and
the verbs econ prints. `AcceptanceRecordTests` and `EngineMapTests` dropped their copies. Two changes of
behaviour come with it, both narrower risks than the duplication: the test-source search now reads every file
of a partial class, not only the file of the class's own name (a fixture is often a part or a nested class),
and the M3 record's verb check asks the built econ for its verbs instead of parsing `src/Economicon.Cli/Verbs*.cs`,
which is the same question asked of the thing itself. `AcceptanceRecordTests` (26) and `EngineMapTests` (7)
are green over both.

`pwsh -NoProfile -File scripts/check.ps1`: GREEN in 47.5s (8 of 40 test projects), no notes for review.

### Follow-ups

- `compare-trails` went red in the scheduled run 51961034370 because the hosted queue cancelled the Mac's
  `sample-mod` job and the comparison waited for a trail that never arrived. A queue cancellation is not a
  failure (`docs/agents/workflow.md`), and the push run of the same day compared cleanly, so this is a
  follow-up rather than a task: the comparing job could say which machine's trail is missing instead of
  failing on a digest mismatch.
- `AcceptanceRecordTests` still holds its own `TheFullCheckRuns` and `OnlyTheFullCheckRuns`, which the M7
  record has no column for. If T8 gives the record a gate column, they move to `AcceptanceRecord` too.

## 2026-12-26 - T2: the game's own table of the engine, with teeth

`samples/IdleGame/README.md` is new: what the idle game is, the three projects and four packs it is, how to
play it, and a table with one row per public engine assembly - the part, the subsystem of design section 3 it
belongs to, and the file of the game that uses it or the reason it does not. Nineteen rows, eight subsystems;
eleven parts are used by a named file and eight carry a reason.

`IdleGamePartsTests` (9 tests, 78 ms) and the helper `IdleGameParts` read it. The engine's own map keeps its
table as A2 decided, so `EngineMapTests` is untouched: the page is the reader's map of the engine, the readme
is the game's account of itself, and each is held to the projects of `src` by its own test.

What the tests hold:

- a row for every project of `src` declaring `PublicAPI.Shipped.txt`, and no row for anything else
  (`TheTable_AgainstTheEnginesProjects_HoldsARowForEveryPublicAssembly`, `...NamesNoAssemblyTheEngineNoLongerHas`);
- every subsystem of the architecture named, and no row listed under a name the architecture has not got
  (`TheTable_NamesEverySubsystemOfTheArchitecture`, `EveryRow_IsListedUnderASubsystemOfTheArchitecture`);
- a part no project of the game reaches excused with a reason and no file
  (`EveryPartNoProjectOfTheGameReaches_IsARowWithAReasonAndNoFile`);
- every file the table names on disk, in a project of the game, naming the part it is listed against with a
  `using`, and that project's own reference closure reaching that part (`EveryFileTheTableNames_IsAFileOfTheGameOnDisk`,
  `..._NamesThePartItIsListedAgainst`, `EveryPartTheTableSaysTheGameUses_IsReachedByTheProjectOfTheFileItNames`).

The last of those is the tooth T1 found missing: until now nothing checked that the game *references* the
assembly a row says it uses, so a row could go stale quietly.

### The probe, both teeth

Each was planted, run and reverted; the repository is clean of both.

- **A row dropped.** Removing the `Economicon.Persistence` row reddens
  `TheTable_AgainstTheEnginesProjects_HoldsARowForEveryPublicAssembly`: "samples/IdleGame/README.md holds no
  row for these, which declare a public API in src, so the game neither uses them nor says why it does not.
  Expected: <empty> But was: < "Economicon.Persistence" >". `TheTable_NamesEverySubsystemOfTheArchitecture`
  goes red with it, since that row is the whole Persistence subsystem.
- **A project reference dropped.** Removing `Economicon.Mods` from `samples/IdleGame.Run/IdleGame.Run.csproj`
  reddens `EveryPartTheTableSaysTheGameUses_IsReachedByTheProjectOfTheFileItNames`: "samples/IdleGame/README.md
  says the game uses a part in these files, whose project references nothing that reaches it. Expected:
  <empty> But was: < "samples/IdleGame.Run/GameContent.cs (Economicon.Mods)" >", and
  `EveryPartNoProjectOfTheGameReaches_IsARowWithAReasonAndNoFile` with it. Run with `dotnet test
  tests/Economicon.Quality.Tests --no-build --filter "FullyQualifiedName~IdleGameParts"`: the tests read
  project files from disk, so the probe does not need the sample to compile, which it no longer would.
- A third, for the subsystem column: `Foundation` written as `Basis` on the `Economicon.Core` row reddens
  `EveryRow_IsListedUnderASubsystemOfTheArchitecture` with "Economicon.Core (Basis)".

### What was looked at, not only the tests

`dotnet run --project samples/IdleGame.Run -- --ticks 300` played the game headless and printed the readme's
own claims back: packs `economicon.ui`, `idle`, `idle.keys`, `idle.look`, `idle.screens` loaded from
`samples/IdleGame/pack` and the three interface packs, 3 workshops and 3 upgrades at tick 300, the workshops
screen drawn with 13 widgets over direct3d12, and four empty save slots behind an autosave every 60 seconds.
The flags the readme documents (`--window`, `--control`) are the program's own
(`samples/IdleGame.Run/IdleGameArguments.cs`).

### Decisions

Chose a per-row file over a per-row assembly list: the row names the file and the test derives everything from
it (it exists, it has a `using` of the part, its project reaches the part), so there is one place to keep
right rather than two that can disagree.

Chose the project's whole reference closure over its direct references for "reaches": the game compiles
against `Economicon.Persistence` through `Economicon.Session`, and a direct-reference rule would have called
the honest `SavedGames.cs` row a lie. A reference nothing uses counts as reaching, which is what
`ProjectReferences.ReachedFrom` already means elsewhere in these tests.

**The table names files of the game and nothing of its mods**, though the task's wording allows mod files.
`IdleGameModsNamedByNoGameOrEngineFileTests` forbids any file in the game's own folders from naming either
mod, and the readme is such a file; the first draft named the code mod in two rows and reddened that test, as
it should have. Nothing is lost: every part the mods reach (`Economicon.Core`, `Economicon.Content`,
`Economicon.Sim`, `Economicon.Mods`, `Economicon.UI`) is a part the game reaches too, so the table still
accounts for all nineteen. The mod kit hop the first draft needed (a mod reaches the engine through the
`Economicon.ModSdk` package, not project references) came out with it rather than sitting unexercised.

Where the architecture's diagram does not name a part, the row places it by what it is: `Economicon.Host`,
`Economicon.Moments` under Presentation (the rules that keep presentation apart already treat both as
presentation assemblies), `Economicon.Mods` and `Economicon.HotReload` under Content (packs and hot reload are
that row's words), `Economicon.Authority` under Simulation runtime, `Economicon.FloatMath` and
`Economicon.Reports` under Foundation (deterministic maths and diagnostics are that row's words).

`pwsh -NoProfile -File scripts/check.ps1`: GREEN in 75.4s (19 of 40 test projects), no notes for review.

### Follow-ups

- The readme is linked from nowhere: the guide's map page and the repository's readme both describe the
  engine, not the sample. A link from `docs/guide/parts-of-the-engine.md` to the game's own table would give
  a reader the other side of the same ground; the readme already links the page.
