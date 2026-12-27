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

## 2026-12-26 - T3: four peers play the idle game with its own bots, with and without the mods

`IdleGamePeers` (`tests/Economicon.Quality.Tests`) is four peers of one idle game in one process: each opens
the packs for itself, builds its own world through `ModdedWorld`, and is driven by one of the game's own bots
playing the player slot that peer holds (`PeerGroup.PeerOwning(p) == p`). Greedy bots sit on peers 0 and 2 and
random bots on 1 and 3, so the peers have to agree on what the game refuses as well as on what it does.

`IdleGamePeersTests` (3 tests) plays the game's own pack; `IdleGameCodeModBuildTests.AsFourPeers.cs` plays it
with the data mod and the built C# mod, in the fixture that already builds that mod once.

What the tests hold:

- **One state on all four, over counted checkpoints.** 1,000 ticks, 1,000 checkpoints compared, no mismatch,
  one hash over the four peers (`FourPeersWithBots_PlayingTheGameTogether_EndOnOneStateWithNoMismatch`). It
  also holds that the bots' commands really went round the group: every peer refused the same number of
  commands (2,075 of them) and the run earned coins (113), so a run whose commands never left their own peer
  cannot pass it.
- **Both mods, one state, and a state of their own.** The same run with `samples/IdleGameMod` and the built C#
  mod ends on `a596651db4e08ea2` on all four peers where the game alone ends on `dd9f04959a44222f`, and the
  C# mod's heap holds the 3,000 units its system salvaged on peer 3 as well as on peer 0
  (`FourPeersWithBots_PlayingTheGameAndBothMods_EndOnOneStateOfTheirOwn`).
- **The drift is caught and named.** A standing order submitted straight into peer 2's world - a player's
  command that reached one machine and not the rest - is reported at tick 2, peer 2, store `idle:auto-sell`,
  with the three other peers still on one hash
  (`ACommandThatReachedOnePeerOnly_IsCaughtAtItsTick_AndNamesThePeerAndTheStore`).
- **Nothing allocates per tick.** A warmed tick of four peers with their bots allocates zero bytes
  (`AWarmedTickOfFourPeersWithBots_AllocatesNothing`).

### The probe, both ways

Planted, run and reverted; the repository is clean of it. Giving each bot `new PlayerControls(world, slot)`
instead of the peer's session - commands into its own world rather than round the group - reddens all three
unmodded cases at once: "PeerHashMismatch { Tick = 0, Peer = 1, Store = idle:auto-sell, Expected =
4217098621699756246, Found = 663339243924384686 }" and the same for peer 3, the drift case names two peers
where it should name one, and the allocation case reports 1 tick run of 1,500 because the group stops
advancing. That is the hole the refusal and earnings assertions close: without them a run that dropped every
command would have agreed.

### What was looked at, not only the tests

`econ run <scenario> --peers 4 --json` over a scratch scenario of the game's own pack, four slots, 300 ticks:
`"peers":4,"turnDelay":2,"ticksRun":300,"systems":8,"checkpointsCompared":6,"checkpointsAgreed":true,
"mismatches":[],"errors":[]`. So the agreement the tests hold is a thing an agent can ask the CLI for on any
scenario of the game, not only something a test asserts. `dotnet run --project samples/IdleGame.Run --
--ticks 300` still plays the game after the controls changed: 3 workshops, the workshops screen drawn with 13
widgets, 0 refused orders.

### Decisions

**The bots play through a command sink, not a world** (`samples/IdleGame/PlayerCommandSink.cs`). A peer of a
lockstep game submits through its session, which numbers and times the command and hands every peer the same
turn; `PlayerControls` submitted straight into a `World`, so the bots could not drive a peer at all. Options
were (a) a second set of controls for peers, (b) `PlayerControls` taking `PlaySession`, which would make the
game's simulation project depend on `Economicon.Session`, and (c) one delegate seam. Chose (c): the game
writes the payload once, and the single-machine constructor is the same class with a sink of its own. The
engine has no typed submit for a session - `PlaySession.Submit` and `PeerGroup.Submit` take bytes - so a game
writes its own payload either way, and this is the smallest place to do it.

Chose a planted *command* over a planted module: a drift module per peer, as `PeerHashCheckTests` uses, would
name a store of its own rather than one of the game's, and the goal asks for a drift in one peer's store. The
order switches ore's auto-sell to whatever that peer does not hold it at, so it always changes state, and the
test first asserts that peer holds no ore (nothing has been dug by tick 2), because a switch that set off a
sale would name `idle:stock` instead.

Chose 1,000 ticks over the 120 the first draft had: at 120 the game had earned nothing, so the test could not
tell a run that played from one that dropped every command.

The allocation case warms up for 1,000 ticks rather than the 50 the other allocation cases use. Measured here:
at 50 warm-up ticks the four peers read 608 bytes over 50 measured ticks and the greedy bot alone 152, at 500
measured ticks 1,888 and 576, and at 2,000 warm-up ticks both read zero. The command path itself is already
zero at 50 ticks of warm-up (500 measured ticks of a world submitting one standing order a tick, through both
the old call and the new sink: 0 bytes either way), as is the group's own tick with no commands, so what the
long warm-up covers is the runtime recompiling the bots' decision code, not an allocation of the work.

**Timing.** The unmodded fixture is in the fast tier: 588 ms, 136 ms and 82 ms per case on a PC the owner was
using 51% of (the 3-second limit was not judged for that reason). The modded case is slow only because it
lives in `IdleGameCodeModBuildTests`, which restores and builds the C# mod from the kit once for every case in
it; the case itself takes 453 ms.

`pwsh -NoProfile -File scripts/check.ps1`: GREEN in 156.7s (19 of 40 test projects), no notes for review.

### Follow-ups

- Both random bots draw from their own world's seed and tick, which is the same seed and tick on every peer,
  so peers 1 and 3 send identical commands. A bot keyed by its player slot as well would have the four peers
  sending four different streams; nothing in the goal asks for it.
- No `econ` verb drives a bot, so the four-peer run with bots exists only as a test. T4 settles how a bot is
  driven from the command line for the soak; if it gives the CLI a bot, a peered bot run becomes a verb too.

## 2026-12-26 - T4: one command soaks a seed range of the idle game with every rule on

`samples/IdleGame.Soak` is a program of the sample's own: it plays a named seed range for a named number of
ticks with the world's invariants checked on every tick, and writes one line of JSON holding a row per seed
and bot. A row carries the seed, the bot, the ticks played, the restarts, the commands refused, the invariant
checks, the peak coins and stock, the final state hash, and the rule the run broke where it broke one.

```
dotnet run -c Release --project samples/IdleGame.Soak                      # the nightly: 16 seeds, both bots, a million ticks each
dotnet run --project samples/IdleGame.Soak -- --seeds 3 --ticks 1000       # one seed, briefly
dotnet run --project samples/IdleGame.Soak -- --seeds 8-11 --bots greedy   # a shard of the nightly, one bot
```

### Decision: what runs the soak, and how it is split (T4, 2026-12-26)

**Options:**

- *A test fixture in the slow tier.* `check.ps1 -Full` runs every slow test and CI runs the full gate on every
  pull request, so a sixteen-seed million-tick fixture would land on every pull request: measured below at
  about 77 seconds of play in Release on this PC, and more on a hosted runner. A nightly job also cannot hand
  NUnit a seed range as a command - it would need an environment variable - so "one command plays a named seed
  range" would not hold. T1 already recorded the first half of this.
- *An `econ` verb.* The engine CLI references no sample, and the bots, the game's module and its four
  invariants all live in `samples/IdleGame`. `econ run` plays a scenario's fixed command list and no verb can
  drive a bot at all (progress.md, T1). A verb would mean either moving the sample into the engine or adding a
  path for naming a bot that nothing else in the engine needs.
- *A program of the sample's own.* `samples/IdleGame.Run` is the precedent: a sample program with its own
  command line, its own JSON report, its own exit codes and its own test project. It draws nothing and listens
  for nothing, so a nightly job on a machine with no GPU runs it, and a shard is a seed range on the line.

**Sources:** the measurements below, run in this session; `tests/IdleGame.Tests/BotSoakTests.cs` for what the
slow tier already plays; `src/Economicon.Cli/Verbs*.cs` for what the engine CLI's verbs reach;
`samples/IdleGame.Run/Program.cs` and `IdleGameArguments.cs` for the shape a sample's program already takes.

**Chosen:** a program of the sample's own, split by seed range on its command line. It keeps the game out of
the engine, keeps 32 million ticks off every pull request, and gives T5 the only thing a nightly split needs:
`--seeds <first>-<last>`. Its cost is two projects (`samples/IdleGame.Soak`, `tests/IdleGame.Soak.Tests`)
listed in the solution and in the four gate filters.

**What it would cost to change later:** the pass itself (`SoakedSeed`, `SoakRun`) is composition over the
engine's public API and would move into a fixture or a verb unchanged; the command line and the report writer
would be rewritten.

### The ticks a second, and what the nightly costs

Release, this PC, which the owner was using while these ran (the gate's own run reported other programs using
43% of it). Wall time, process start included.

| Pass | Ticks | Seconds | Ticks a second |
|------|-------|---------|----------------|
| 1 seed, greedy | 1,000,000 | 3.23 | ~310,000 |
| 1 seed, random | 1,000,000 | 3.55 | ~280,000 |
| 4 seeds, both bots | 8,000,000 | 19.6 | ~415,000 |

So a **full nightly soak of 32,000,000 ticks** (16 seeds, both bots, a million ticks each, per A1) is about
**77 seconds of play on this PC**, under two minutes. That is the number T5 splits across jobs, and it is why
a hosted nightly job is affordable at all; it is also why the same soak as a slow test would have cost every
pull request minutes rather than seconds. The million-tick pass itself is **not** claimed as passed here: T9
holds that run and its baselines under the owner's pause.

Debug, for sizing the short version: 200,000 ticks of the greedy bot in 2.2 seconds, about 110,000 ticks a
second. The short soak plays the nightly's own sixteen seeds with both bots over 5,000 ticks each (160,000
ticks) and the whole fixture takes about 5 seconds.

### What the tests hold

- **The command line.** `SoakArgumentsTests` (19 cases): the defaults are the nightly's sixteen seeds, both
  bots and a million ticks; a range, a single seed and the largest seed there is are read; a range that ends
  before it starts, one of more than 1,024 seeds, no ticks, a bot the game does not ship, one bot named twice
  and an option a soak does not take are each refused with the part that was wrong and the usage line.
- **A pass reports what each seed came to.** `SoakPassTests`: a row per seed and bot in play order; the greedy
  bot's row restarts, earns coins, makes stock and checks its rules once per tick; the random bot's row is
  refused commands; two passes of one seed write the same report, byte for byte.
- **A planted break names the seed, the tick and the rule, and the range keeps going.**
  `Run_GivenASeedWhoseWorldBreaksARule_NamesTheSeedTheTickAndTheRule_AndPlaysEverySeedAfterIt` soaks seeds 1
  to 3 with `BreaksOnOneSeedModule`, whose rule breaks on seed 2's world at tick 3 alone. The command exits 1,
  the report counts one broken row, seed 2's row stops at tick 3 and names `soakprobe:this-seed-is-allowed`
  with its message, seeds 1 and 3 play their whole 500 ticks clean, and the error stream carries
  "Seed 2 played by the greedy bot broke the rule 'soakprobe:this-seed-is-allowed' on tick 3".
- **Nothing allocates per tick.** `AWarmedTickOfASoakedSeed_AllocatesNothing` reads zero bytes over 500
  measured ticks for each bot, after 2,000 warm-up ticks (the warm-up T3 measured the bots' decision code to
  need). It also holds that every measured tick really advanced the world and checked its rules.
- **The short version runs with the slow tests.** `ShortSoakTests` plays the nightly's own range and both bots
  over a two-hundredth of its ticks: 32 rows, every row played its ticks and had its rules checked on each of
  them, no two rows ended on one state, every greedy row restarted and earned, every random row was refused.
- **A world that cannot be built says so.** `SoakRefusalTests` hands the soak a second module claiming the
  game's own ID: exit 1, the module named on the error stream, and no report written.
- **The existing soak stays green beside it.** `dotnet test tests/IdleGame.Tests --filter
  "FullyQualifiedName~BotSoakTests"`: 8 passed in 7 s.

### What was looked at, not only the tests

`dotnet run --project samples/IdleGame.Soak -- --seeds 1-2 --ticks 500` wrote four rows by hand-eye: seeds 1
and 2 end on `a315606d349a1bbc` and `c5f12c681a2abc3a` under the greedy bot with 12 restarts each, and on
`835d2f65564183e6` and `a9f5a96d143492f5` under the random bot with 425 and 411 commands refused. The
eight-row Release pass in the table above is the same report at a million ticks a seed, where the greedy bot
restarts 43,468 times and the random bot is refused 675,325. So what the tests assert is a thing an agent can
ask the command for on any range, not only something a fixture knows.

### Decisions made along the way

Chose a seed **range** on the line over a list of seeds: a nightly job shards a range by arithmetic, which is
all T5 needs, and a list would have to be written out in the workflow.

Chose **both bots by default** over one: the nightly plays both, and because each row names its bot, two
shards' reports merge without losing which bot a row was.

Chose `Stream.Null` for the world's log over the memory stream the test fixture uses: a million ticks of log
held in memory grows without end and nothing in a soak reads what a tick logged.

Chose to report **the first rule** a failed tick broke rather than all of them. A tick reports every rule it
broke, in the world's check order; the row names the first, which is stable, and carries that invariant's own
words. A tick that broke two rules is still a tick that broke one.

Chose to leave `ChecksStoreAccess` at its default (on), as `BotSoakTests` does: a soak is where a system
writing a store it never declared should be caught, and the ticks a second above are measured with it on.

`Program.Run` takes the modules its worlds are built with, defaulting to the game alone, the way
`IdleGame.Run.Program.Run` takes a content folder: it is how a soak of a game whose packs carry code would be
handed their modules, and how the probe module is handed in to drive the broken-rule path.

### Notes for review, with their reasons

- `.github/gate-cli.slnf`, `.github/gate-values.slnf`, `.github/gate-rest.slnf`, `.github/macos-gate.slnf`:
  the two new projects have to appear in a gate filter or `GateSolutionTests` is red. Placed exactly as the
  other idle game projects are - a sample in all three split filters and the macOS one, a test project in one
  split filter and the macOS one.
- `samples/IdleGame.Soak/PublicAPI.Shipped.txt`, `PublicAPI.Unshipped.txt`: the declared API files a new
  project needs, empty for the same reason `IdleGame.Run`'s are - the program is a composition and nothing
  outside it consumes a type of its own, so anything that leaks out fails the build.

`pwsh -NoProfile -File scripts/check.ps1`: GREEN in 275.8s (every project), with the six notes above.

### Follow-ups

- The greedy bot plays the same course on every seed: 43,468 restarts and a peak stock of 217,331 on all four
  seeds measured at a million ticks, with only the peak coins differing through the market's price drift. So
  sixteen seeds of the greedy bot soak sixteen slightly different markets and one identical course of play. A
  bot that drew from its seed as well would spread that; nothing in the goal asks for it, and T3 noticed the
  same about the two random bots on four peers.
- No `econ` verb drives the soak: a game's long run is the game's own program, as decided above. If a later
  goal wants the engine to soak any game, the seam is a bot the CLI can name.

## 2026-12-26 - T5: the million-tick soak runs every night, four seeds to a job

`.github/workflows/nightly.yml` gained a `soak` job: the idle game played for **1,000,000 ticks on each of
sixteen seeds** by both of its bots, with every rule the world holds itself to checked on **every** tick,
split four ways by seed range. The soak program gained the one thing a job needs that a developer does not,
`--reports <folder>`, so the report and anything else a failed seed leaves are written into one folder the job
uploads whether the soak passed or failed.

### Decision: how the nightly soak is split across jobs (T5, 2026-12-26)

goal.md leaves this to the agent (*Agents decide*: "how the soak is split").

**Options:**
- *One job, all sixteen seeds.* Simplest, and the cheapest in runner minutes: one checkout and one build. But
  a red night says only "the soak failed" until somebody opens the report, every seed after the first fault
  still has to be played inside one step's limit, and there is nothing to read while it runs.
- *Four jobs, four seeds each.* The job name carries the seeds (`soak (4-7)`), so a red night names the four
  seeds to look at on the run's own page. Four checkouts and four builds, which the measurement below shows
  cost more than the play itself.
- *Sixteen jobs, one seed each.* The finest grain: a red job is one seed. Sixteen checkouts and sixteen
  builds for 2,000,000 ticks of play each, which is about 16 times the setup for the same ticks; the run page
  becomes sixteen rows of mostly build.

**Sources:** the ticks-a-second table in this file (T4), measured in Release on the owner's PC; the two proof
runs below, which are the only measurement of what a hosted runner really takes; GitHub's own matrix
documentation for how a strategy shards a job.

**Chosen:** four jobs of four seeds. The proof runs put a whole shard at **57 to 89 seconds**, of which the
build is most: 8,000,000 ticks of play is a fraction of a minute on the runner, so going finer buys nothing
but build time and going coarser costs the naming. Four is also the split that keeps every shard far inside
the 20 minutes its step is given, with the 30 minutes its job is given above that, so a shard that hangs is
killed by the step and still prints and uploads what it had.

### Decision: what the job says and what it leaves the soak to say (T5, 2026-12-26)

The shard's command line is `--seeds <range> --reports <folder>` and **nothing else**. The million ticks and
the two bots are the soak's own defaults, which its command line already calls the nightly's: said in one
place, so a line in the workflow cannot quietly shrink what the night plays.
`NightlyWorkflow_LetsTheSoaksOwnDefaultsSayHowLongAndWithWhichBots` fails if a shard names `--ticks` or
`--bots`, and `SoakArgumentsTests` holds the defaults to a million ticks and both bots.

Chose `--reports <folder>` over a shell redirect of the program's output: a redirect can only ever hand back
the report, and the artifact has to be able to carry the failure bundle a broken seed leaves beside it
(T6's *Done when*). Giving the soak the folder makes the upload path and the folder the soak writes into the
same string, which is what `NightlyWorkflow_UploadsTheFolderTheSoakWritesInto_WhetherItPassedOrFailed`
checks. The soak makes the folder itself, so the job needs no step for it.

### What the tests hold

- **The split covers the nightly exactly once.** `NightlyWorkflow_SoaksEverySeedOfTheNightlyOnceBetweenItsShards`
  reads the matrix's seed ranges out of the workflow and parses each one **with the soak's own command line**,
  so a shard is read here exactly as the program reads it on the runner, then holds the seeds they name
  between them to the nightly's sixteen. Proved to bite by four mutations of the workflow, each run and each
  red: `12-14` for the last shard (a seed nothing soaks), `3-7` for the second (a seed two shards soak),
  the second shard deleted, and a fifth shard `16-19` added.
- **The job leaves the length and the bots to the soak**, as above.
- **The folder the soak writes into is the folder the job uploads**, with `if: ${{ !cancelled() }}` and
  `if-no-files-found: error`, so a shard that wrote nothing reddens its own job instead of handing back an
  empty download.
- **A line a reader can judge each seed by** is printed from that same report, by the one name the soak writes
  it under, and on a failed shard too.
- **A shard's step is given less time than its job** (`NightlyWorkflow_GivesTheSoakStepATighterLimitThanItsJob`),
  which is what leaves the report behind to be printed and uploaded when a shard is killed.
- **The report folder itself**: `SoakReportFolderTests` - the report lands in the folder and not on the
  output, a folder that is not there yet is made, no folder still writes to the output as before, a line that
  was wrong writes nothing into the folder, and `--reports` with nothing but spaces is refused.

## T5's proof is already in: do not wait for the runs (orchestrator, 2026-12-26)

The last session waited about 90 minutes for two whole nightly runs. T5 needs only their `soak` jobs, and those ended
by 22:38 UTC; what kept the runs open was `bench`, which this goal does not touch.

- Planted break: run 52018930854, head `abe5d6d3`. All four `soak` jobs are red within a minute. Read a job's log and
  record that it names the seed and the rule (a job red for another reason proves nothing).
- Green: run 52019144445, head `2fc16403`. All four `soak` jobs passed, in about 1 to 2 minutes each.

Record those with their links, finish T5 and go on. The owner's rule from today: **nobody waits on online runs.** Push,
go on with the next task, and read the result when it is there. Read the one job that matters, not the whole run.

### The proof runs (T5, 2026-12-26)

Both pushed to `nightly-try/m7-soak-break`, which the nightly workflow runs on. Only the `soak` jobs are read
here; `bench` is this nightly's other job and nothing this goal touches.

**Red, with a break planted in the idle game's price band** - run
[52018930854](https://github.com/tgg12321/economicon/actions/runs/52018930854), head `abe5d6d3`
(`test: plant a price out of band to redden the nightly soak`). All four shards failed, each within a minute:

| Job | Seeds | Took | Result |
|-----|-------|------|--------|
| `soak (0-3)` | 0, 1, 2, 3 | 49s | failure |
| `soak (4-7)` | 4, 5, 6, 7 | 52s | failure |
| `soak (8-11)` | 8, 9, 10, 11 | 41s | failure |
| `soak (12-15)` | 12, 13, 14, 15 | 48s | failure |

`soak (4-7)` named the seed, the bot, the rule and the tick on the program's own output and again on the line
printed from the report, e.g.

```
BROKE   seed 7 by the greedy bot: 15729 ticks, 674 restarts, 0 commands refused, 15730 rule checks, peak 23109 coins and 3361 of one good, ending on 7102043d4386b1d1
        broke 'idle:prices-in-band' from idle:prices-in-band in idle:game on tick 15729: A unit of the good 'idle:plate' sells for 25.0000000000, outside 6.0000000000 to 24.0000000000.
8 passes of seeds 4 to 7, 8 of them broke a rule
```

and still uploaded `nightly-soak-4-7` (the report) from the failed job, which is the `if: ${{ !cancelled() }}`
working.

**Green, the break reverted** - run
[52019144445](https://github.com/tgg12321/economicon/actions/runs/52019144445), head `2fc16403`
(`Revert "test: plant a price out of band to redden the nightly soak"`). All four shards passed:

| Job | Seeds | Took | Ticks played | Result |
|-----|-------|------|--------------|--------|
| `soak (0-3)` | 0, 1, 2, 3 | 57s | 8,000,000 | success |
| `soak (4-7)` | 4, 5, 6, 7 | 63s | 8,000,000 | success |
| `soak (8-11)` | 8, 9, 10, 11 | 82s | 8,000,000 | success |
| `soak (12-15)` | 12, 13, 14, 15 | 89s | 8,000,000 | success |

Each shard printed its eight passes, e.g. `ok      seed 12 by the greedy bot: 1000000 ticks, 43468 restarts,
0 commands refused, 1000000 rule checks, peak 1560973 coins and 217331 of one good, ending on
bc17931c8ce76320`, then `8 passes of seeds 12 to 15, 0 of them broke a rule`, and uploaded its report. The
nightly therefore plays **32,000,000 ticks a night under every invariant**, in under 90 seconds a shard, well
inside the 20 minutes a shard's step is given.

**One acceptance item is carried to T6.** "a failed seed's bundle among the artifacts": the red shards uploaded
one file each, the report, because the soak does not write a failure bundle yet - that is T6's own *Done when*
(*The soak's own failure leaves the same bundle*). The upload needs no change when it lands: the job uploads
the whole folder the soak writes into, which `NightlyWorkflow_UploadsTheFolderTheSoakWritesInto_WhetherItPassedOrFailed`
pins, so a bundle written beside the report is carried. T6 records the red artifact listing the bundle.

### Reasons for this session's "Notes for review" lines (T5)

- `.github/workflows/nightly.yml`: this task's own acceptance names the workflow as the file to change.
- `.github/gate-*.slnf`, `.github/macos-gate.slnf`: the gate's solution filters gained the soak project and its
  test project, added in T4/T5, so CI builds and tests them.
- `samples/IdleGame.Soak/PublicAPI.{Shipped,Unshipped}.txt`: the declared API of the soak program, which the
  analyzer requires for every public member added to it.

**Evidence:** `pwsh -NoProfile -File scripts/check.ps1` - `GREEN in 62.3s` (build 47.6s, fast tests 9.1s, guard
scan 5.6s).

**Follow-up noticed:** the hosted runner warns that `actions/checkout@v4` and `actions/setup-dotnet@v4` are
forced onto Node 24 because Node 20 is deprecated. Nothing fails today; bumping both to `@v5` is a one-line
change for a later goal.

## 2026-12-26 - T6 is a task of its own: what this session found before stopping

T5 finished with a small amount of work (reading the two proof runs and recording them), so T6 was scoped for a
second turn in the same session and then **left to its own session**: it is not a small task, and the workflow
only allows a second small one. What the scoping found, so the next session does not pay for it again:

- **The engine side already exists.** `econ run` writes `failure.ebun` beside `report.json` for a run's first
  failure (`src/Economicon.Cli/ScenarioRun.Bundle.cs`, `RunFiles.Bundle`), a broken invariant among the three
  kinds it bundles, and `econ replay <bundle>` reads it back (`ReplayCommand.Bundle.cs`,
  `ReproducedFailure.cs`). T6 is about reaching that path from the idle game, not about building it.
- **A code mod cannot plant this break.** `ModuleBuilder` has no way for one module to reach another's store
  (`AddTableStore` only makes its own), `Market` is `internal` to `samples/IdleGame`, and the clamp and
  `PricesInBandInvariant` both read the band from the same good def - so narrowing a band in a pack moves both
  and breaks nothing. The reverted proof-run plant (`abe5d6d3`) was a source edit to `Market.Drift`, which is
  exactly what acceptance item 3 forbids.
- **The engine's own precedent is a planted-fault command.** `DesyncDemoModule` (`src/Economicon.Sim`) ships in
  `ModuleCatalog.OfTheEngine` with a command type whose whole purpose is to plant one difference, named by the
  three demo scenarios and by nothing else. The same shape for the idle game - a command the game's module
  registers that puts a price a coin outside its band - is reachable from `econ run` through a scenario, from a
  test, and from the soak's own play, and an ordinary run that never sends it plants nothing.
- **The soak writes no bundle today.** `SoakedSeed.PlayOneTick` catches `InvariantFailedException` and turns it
  into a `BrokenRule` row (`samples/IdleGame.Soak/SoakedSeed.cs`); it builds its worlds with `WorldBuilder`
  directly and never goes through `ScenarioRun`, and `samples/IdleGame.Soak` references only Core, Content, Sim
  and the game - not `Economicon.Persistence`, where `FailureBundleWriter` lives. Acceptance item 4 (*the soak's
  own failure leaves the same bundle*) is therefore the task's largest piece: the soak has to record a replay
  and write the bundle itself, or the red seed has to be handed to the scenario path that already does.

## 2026-12-27 - T6: a planted fault, the bundle it leaves, and the one command that reproduces it

The idle game can now be asked to break one of its own rules, a shipped scenario asks it to, and the bundle the
failed run leaves is reproduced by one `econ replay`. The soak leaves the same bundle for the first seed whose
world breaks a rule, so a red nightly shard hands back a file rather than a line of text.

**The one command, as the summary's Details will carry it:**

```
econ replay <the run folder>/failure.ebun --pack samples/IdleGame/pack
```

### What was built

- **A planted fault in the game** (`samples/IdleGame`): a command type `idle:plant-a-fault` with the payload
  `PlantedFault(int Good)`, an action that arms it in a one-row store `idle:planted`, and a system
  `idle:planting` in the Publish phase that puts the armed good's price a coin under its floor and disarms.
  `Market.PlantAFaultIn` is the one line that writes a price past the clamp. Nothing of `PlayerControls`
  sends it, so a bot, a screen and a script cannot: a scenario file and a test can.
- **A shipped scenario** `scenarios/planted-faults/idle-planted-fault.json`, in a folder of its own with a
  README, because every file directly in `scenarios/` is played as peers and replayed by the NativeAOT build
  and expected to pass both times - a run meant to fail would redden those two sweeps. `Economicon.Cli.csproj`
  copies the new folder beside the binary as it already does `single-machine/`.
- **The soak's own bundle** (`samples/IdleGame.Soak`): `SoakFailureBundle` plays the first broken seed again
  from its start with a `ReplayWriter` recording, snapshots the world before the broken tick, and writes the
  bundle with the replay beside it into the folder `--reports` names. `GameContent` now carries the content
  fingerprint the replay head records; `SoakedSeed` exposes its `ReplayWorldInputs` and its command types, and
  sends every bot command through one `PlayerCommandSink` whether it is recording or not.

### Decision: how the game reaches a broken rule on purpose (T6, 2026-12-27)

**Options:**
- *A command whose action writes the price out of band.* The shape the engine's own `DesyncDemoModule` uses
  (a command type whose whole purpose is to plant one difference). It does not work here: everything that
  moves a price clamps it to the good's band, and the market's own drift (`idle:trading`, PostUpdate) runs
  after the commands, so a price written in the command phase is back inside the band before the rules are
  checked. Proved by reading `Market.Drift` and the phase order in `World.Tick.cs`.
- *A command that writes a negative count into the stock or the purse.* Nothing clamps those, and
  `NothingOwedTests` shows a hand-written `-1` surviving a tick. But the working system adds output and the
  auto-selling system adds coins in the same tick, so whether the plant survives depends on what else that
  tick does - a demonstration that sometimes fails to fail.
- *A command that arms, and a Publish-phase system that plants.* **Chosen.** Publish is a tick's last phase
  and the rules are checked after it (design section 4.4, confirmed in `World.Tick.RunTick`), so what the
  system writes is what the rule sees, on any tick, under any bot, in any scenario. The cost is one one-row
  store and one system; a tick nothing armed reads one number and writes nothing, so the store is not hashed
  again.

**Sources:** `src/Economicon.Sim/SystemPhase.cs` and `src/Economicon.Sim/World.Tick.cs` lines 72-98 (phase order
and where the rules are checked), `src/Economicon.Sim/DesyncDemoModule.cs` (the engine's own planted-fault
command), `samples/IdleGame/Market.cs` (the clamp on every path that moves a price),
`tests/IdleGame.Tests/NothingOwedTests.cs` (what a hand-written negative does to a tick).

**Chosen:** one coin *under* the floor rather than over the ceiling: a floor is validated to be at least
nothing, so a coin under one is always a price `Fixed64` can hold, whatever band a pack writes. Over the
ceiling would need an overflow branch for a pack whose ceiling sits at the top of the range.

### Decision: how the soak gets a failure bundle (T6, 2026-12-27)

**Options:**
- *Record a replay on every pass.* Sixteen seeds of a million ticks would write sixteen replays, fifteen of
  which nobody reads, and every pass would pay for the recording.
- *Play the broken seed again with the replay recorded.* **Chosen.** The bots are a function of the world and
  the seed (`BotDeterminismTests`), so the second pass sends what the first sent and reaches the same tick. A
  soak that passes pays nothing; a soak that fails pays one more play of one seed, which at the nightly's
  numbers is about ten seconds against the shard's twenty-minute step. It is the same shape
  `ScenarioRun.BundleTheFirstFailure` already uses: re-simulate rather than keep.
- *Hand the red seed to the scenario path.* `econ run` plays a scenario file's scripted commands; it cannot
  drive a bot, so there is no scenario to hand it.

**Chosen:** the first broken row only, not every one of them: a soak carries on past a fault, and a shard whose
every seed broke would otherwise play each of them twice over.

### Decision: how dense the bundled replay's hash trail is (T6, 2026-12-27)

A soaked world hashes itself every tick, because that is where its reported figures come from. Recorded
straight into the replay that costs 21 bytes a tick in the replay and another 21 in the bundle's own trail, so
the first pass measured, at 20,000 ticks:

| Bot | Replay, a hash every tick | Bundle | Replay, a hash every thousandth | Bundle |
|-----|--------------------------|--------|---------------------------------|--------|
| greedy | 452,894 bytes (22.6/tick) | 873,831 | 33,335 bytes (**1.7**/tick) | 34,708 |
| random | 1,176,469 bytes (58.8/tick) | 1,597,475 | 756,910 bytes (**37.8**/tick) | 758,347 |

At the nightly's million ticks a break at the very end would be a 59 MB replay inside an 80 MB bundle with
every tick hashed, against the 64 MiB a replay may be read at (`ReplayReadLimits.MaxReplayBytes`): it fits,
with 12 per cent to spare. Every thousandth tick makes it 38 MB with 44 per cent to spare, and a red greedy
shard hands back 1.7 MB instead of 23.

**A trap found on the way, worth writing down:** the trail's density cannot simply be thinned. A playback
reads how far a recording got as *its last checkpoint plus the interval the replay's head declares*
(`ReplayedRun.TicksTheRecordingHolds`), so a sparse trail under a head declaring every tick says the run
stopped a tick after its last checkpoint, and the playback is refused with a `ByteFormatException` instead of
meeting the failure. The bundle test caught exactly that. **Chosen:** the pass that records the replay builds
its world to hash every thousandth tick, so the head and the trail agree and the playback reads the right
length. How often a world hashes itself changes nothing it computes (design section 4.4), and the proof of
that here is the bundle test itself: the recording pass reaches the same broken rule on the same tick as the
pass that reported it, every build.

### Why a soak's bundle is one `econ replay` can open

`ReplayedRun.TheContentHere` builds the fingerprint it compares from the **replay's own** module list and the
host's packs, code and content hash, so the module part is never compared - it is adopted from the replay. The
packs and the content hash are the ones the game's pack gives, and the soak takes its fingerprint over the same
load, packs and def types a run does (`GameContent.Of`). A soak bundle is therefore in exactly the position an
`econ run` bundle is, which CI already records with one build and replays with another every commit.

### Evidence

**The planted run and its reproduction**, both run here on 2026-12-27:

```
$ econ run scenarios/planted-faults/idle-planted-fault.json --runs tmp/t6-runs
Ran 'idle:planted-fault': 61 of 120 ticks of 9 systems, seed 7. Fail.
Run 20261227-004106-b0ca34 written to ...\tmp\t6-runs\20261227-004106-b0ca34
World built from 1 pack: idle 1.0.0
Rule 'idle:prices-in-band' of module 'idle:game' broke on tick 61: A unit of the good 'idle:plate' sells for
5.0000000000, outside 6.0000000000 to 24.0000000000.
(exit 1)
```

The run folder holds the command log, the bundle, the log, the replay and the report, and the report names
both the bundle and the rule:

```
"bundle": {"file": "failure.ebun", "milliseconds": 162, "reSimulations": 1, "checkpointsCompared": 7,
           "difference": null}
"brokenRules": [{"invariant": "idle:prices-in-band", "source": "idle:prices-in-band", "module": "idle:game",
                 "tick": 61, "message": "A unit of the good 'idle:plate' sells for 5.0000000000, outside
                 6.0000000000 to 24.0000000000."}]
```

```
$ econ replay tmp/t6-runs/20261227-004106-b0ca34/failure.ebun --pack samples/IdleGame/pack
Met the bundled failure again over 61 ticks, 7 of 7 checkpoints: invariant 'idle:prices-in-band' at tick 61.
It says: A unit of the good 'idle:plate' sells for 5.0000000000, outside 6.0000000000 to 24.0000000000.
(exit 1)

$ econ replay ... --json
{"matched":true,"runId":"20261227-004106-b0ca34","scenario":"idle:planted-fault","kind":"invariant","tick":61,
 "rule":"idle:prices-in-band","source":"idle:prices-in-band","module":"idle:game","message":"...","ticks":61,
 "checkpoints":7,"checkpointsCompared":7,"differed":null,"milliseconds":157}
```

**A clean soak leaves no bundle**, looked at here: `--seeds 0-1 --ticks 500 --bots greedy --reports tmp/t6-soak`
exited 0 and left the report alone in the folder.

**Tests.** The soak's four were watched fail with the search for the broken row blinded, and all four went red
but the clean-soak one.

- `PlantedFaultTests`: the plant breaks `idle:prices-in-band` on the tick that applies it and names the good;
  it leaves the price a coin under the good's floor; a plant on a good the content does not hold is refused as
  `idle:no-such-good`; and three hundred ticks of the greedy bot on the shipped pack arm no fault and break no
  rule.
- `IdlePlantedFaultScenarioTests`: the shipped file fails on tick 61 and leaves the bundle its report names;
  one replay of that bundle meets the same rule, source, module and tick and reports seven of seven
  checkpoints compared.
- `SoakFailureBundleTests`: a soak whose middle seed breaks leaves the bundle of that failure beside its
  report with the rule, tick, message and ticks run; that bundle played back out of its own replay breaks the
  same rule on the same tick; a soak whose seeds all passed leaves no bundle; and a soak with no folder says
  so instead of writing a file where it was started.

**Gate:** `pwsh -NoProfile -File scripts/check.ps1` - `GREEN in 86.2s` (build 52.9s, fast tests 27.9s, guard
scan 5.4s). The whole-repo pass earlier in the task was `GREEN in 272.6s`.

### Notes for review

This task added no new line to the check's "Notes for review": the seven it lists are T5's, already reasoned
about above. `src/Economicon.Cli/Economicon.Cli.csproj` gained one content line, which the task's own
acceptance needs so the new scenario travels with the binary.

### Follow-ups noticed

- A red random-bot seed that breaks at the end of a million ticks hands back about 38 MB, which is 56 per cent
  of what a reader will read a replay at. Nothing the nightly asks for comes near the limit, but a later goal
  that lengthened the soak past about two million ticks would have to thin the trail again or snapshot the
  world shortly before the break and record from there.
- `econ replay` says the rule and the tick in words and the module and source only in `--json`. A reader of the
  plain line who wants the module has to ask for JSON.

## T7 (2026-12-26): catching up eight hours away is a benchmark scenario, and its budget is proposed

`econ bench idle` gained a second scenario, `idle:catch-up`: a normal game of a thousand workshops put down
for eight hours and caught up through the game's own bounded slices. Eight hours at the rate this game plays
at is 576,000 ticks, which the game's slice of 200 cuts into 2,880 slices; a pass runs one of them as its
warm-up and measures the other 2,879, so it catches up the whole absence and not one tick more, and reports
the ticks missed, the ticks run and the slices it took beside its times.

`IdleGameLoad`, the world the game's bench scenarios run, now takes the crowd it opens the game at
(`IdleGameCrowd`: the large save's hundred thousand, or a normal game's thousand) instead of holding the
hundred thousand itself, so both scenarios reach their size through the same generated pack and the same
patch of the base pack's defs. The two sizes keep separate pack folders, so neither overwrites the other's
files between passes.

The slice size and the game's tick rate moved onto `CatchUp`, which both sides now read: the host asks for
its slices there (`IdleGame.Run.CatchingUp`) and the arithmetic that turns an absence into ticks
(`IdleGame.Run.TimeAway`) counts at the same rate. Chose one definition read from two assemblies over
restating 200 and 20 in the benchmark: a game that changed either number would otherwise have left the
benchmark measuring an absence the game no longer has.

### Decision: what a pass of the catch-up scenario measures (T7, 2026-12-26)

**Options:** *A tick.* `econ bench` budgets one unit of work per measured tick, so a tick would put the budget
on the thing the engine already budgets at the large save. But a catch-up does not run loose ticks: the
simulation runs a whole slice and the thread that draws collects it a frame later
(`samples/IdleGame.Run/CatchingUp.cs`), so a per-tick window would measure something the game never does and
would lose the slice's own cost. *A slice.* The unit the game really catches up in, and the only unit at which
"it never runs a tick more than was missed" and "a stopped catch-up leaves the world on a tick boundary" are
visible at all. Its drawback is that the budget's number is not comparable with `idle:game-load`'s, which is
per tick.

**Sources:** the repository, read in this session: `src/Economicon.Core/BenchmarkScenario.cs` (a scenario is a
tick run a stated number of times, with `Counts`, `Faults` and `StateHashes` read once after the pass),
`samples/IdleGame/CatchUp.cs` and `samples/IdleGame.Run/CatchingUp.cs` (the slice is the unit the host asks
for), and `src/Economicon.Cli/IdleGameSuite.cs` for how `idle:game-load` states its window.

**Chosen:** a slice. The report carries the arithmetic that makes it comparable anyway - a slice is 200 ticks,
so the median divided by 200 is the tick - and the number a player feels is the whole wait, which is the
median times 2,880. A pass that stopped short of the absence is a `Faults` line naming the ticks it ran, so a
shorter window cannot be read as a catch-up that finished.

### Decision: the budget proposed for catching up eight hours away (T7, 2026-12-26)

**The measurement.** Owner's PC, AMD Ryzen 9 9950X3D, 32 logical processors the run may use, Release,
`econ bench idle --only idle:catch-up`, eight passes on 2026-12-26. No baseline was recorded (T7's acceptance;
`--record` was never passed) and the PC was not quiet: other lanes of this repo built beside the first four.

| pass | beside | median | 99th percentile | maximum | hitches | bytes |
|------|--------|--------|-----------------|---------|---------|-------|
| 1 | a build | 2.681 ms | 6.822 ms | 48.27 ms | 0 | 0 |
| 2 | a build | 2.573 ms | 12.873 ms | 131.30 ms | 0 | 0 |
| 3 | a build | 2.880 ms | 7.974 ms | 62.34 ms | 0 | 0 |
| 4 | a build | 2.462 ms | 4.397 ms | 39.88 ms | 0 | 0 |
| 5 | quieter | 1.463 ms | 1.726 ms | 2.65 ms | 0 | 0 |
| 6 | quieter | 2.199 ms | 4.632 ms | 7.82 ms | 0 | 0 |
| 7 | quieter | 2.128 ms | 2.920 ms | 3.46 ms | 0 | 0 |
| 8 | quieter | 2.229 ms | 3.030 ms | 3.58 ms | 0 | 0 |

Every pass ran all 576,000 ticks in 2,880 slices, allocated 0 bytes on the tick thread and on the eight
workers alike, and ended on the same final state hash `0x4178E10EBB6B971A` over 12 stores.

**The arithmetic.** A slice is 200 ticks, so a median of 1.463 to 2.880 ms is **7.3 to 14.4 us a tick** at a
thousand workshops (against 121 to 223 us a tick at a hundred thousand, `work/m7-idle-rules/progress.md`, T9:
a hundredth of the crowd costs about a tenth of the tick, because what is not the workshops' work is the same
at either size). Eight hours is 2,880 slices, so the **wait measured is 4.2 to 8.3 seconds**. The game's own
default cap on an absence is one hour (`TimeAway.DefaultCapSeconds`), an eighth of this, so an ordinary load
waits about a second.

**The budget proposed:** median **6 ms** a slice, 99th percentile **30 ms**, maximum **250 ms**.
- The median is 2.1x the slowest median of the eight passes, the kind of headroom `idle:game-load`'s 350 us
  carries over its own 121 to 223 us, and it holds the eight-hour wait under 2,880 x 6 ms = **17.3 seconds**.
- The 99th percentile is 2.3x the worst tail seen. A percentile of a pass is 29 slices, so even at the limit
  the tail adds 29 x 30 ms = under a second to that wait.
- The maximum is not the frame budget `idle:game-load`'s 6.9 ms is. The thread that draws asks for a slice and
  collects it a frame later, so a frame never waits for one; what a long slice costs is a progress line that
  looks frozen. A quarter of a second is where a player would see that, and about twice the 131.30 ms worst
  slice measured beside another build.

**Where it is written:** `IdleGameSuite.CatchUpBudget`, with this derivation in the comment beside it.

**Not recorded here:** the timing on the owner's quiet PC and the first baseline. They are T9's, whose
acceptance now names the command (`econ bench idle --only idle:catch-up --record`) and this proposed budget,
and which is blocked on the owner's 2026-12-22 pause. T9's acceptance item for the catch-up was the one
existing task entry this task changed, because T7's own acceptance asks for the command and the budget to be
listed there. A miss measured beside other lanes is timed again on a quiet machine before it is treated as a
fault, and the budget is never loosened (goal.md, *Performance*).

The budget is logged for the owner as `A3` in questions.md, headed `Owner review:`.

### Evidence

**Looked at it, not only the tests.** Read the whole report through `econ bench idle --only idle:catch-up
--json`: `ticksMissed` 576000, `ticksRun` 576000, `slicesRun` 2880, `produced` `103199383 units of goods
made`, `allocatedBytes` 0, `allocatedOnTheTickThread` 0, `parallelWork` of 8 threads x 1,024 x 1 chunk (a
thousand workshops is one chunk), the nine systems each with their own three times - `idle:working` the
slowest at 3.9 us a tick - the final state hash `0x4178E10EBB6B971A` over 12 stores, and `judged` carrying
the window (1 warm-up slice, 2,879 measured) and the three budget numbers. Then ran the whole suite,
`econ bench idle`: `idle:game-load` still stands its hundred thousand workshops and makes its 19,646,666
units after the crowd moved into `IdleGameCrowd`, and both rows report only the one failure there is - no
baseline on this machine yet, which is T9's to record.

**Tests.**
- `Scenarios_TheIdleGamesSuite_HoldEightHoursOfTimeAwayInTheGamesOwnSlices`: the suite's second scenario is
  `idle:catch-up` over 576,000 ticks and 2,880 slices, one warm-up and 2,879 measured, with no byte allowed.
- `Bench_TheCatchUpScenario_RunsEveryTickTheGameMissed_InTheGamesOwnSlicesWithNoByteAllocated` (slow): a whole
  pass in-process against a standing clock, green at 0 bytes with all 576,000 ticks run in 2,880 slices.
- `CatchUpAllocationTests.RunOneSlice_OverANormalGame_AllocatesNothingPerTick` (fast): slices of one tick over
  a thousand workshops allocate nothing, which covers what the tick costs and what the catch-up records around
  it.
- `CatchUp_OfEightHoursAwayInANormalGame_GivesTheSameHashAsPlayingThoseTicksLive` (slow): 576,000 ticks caught
  up in the game's own slices land on the state hash of a world that played them live, at a thousand
  workshops, with every rule checked every tick in both.

**Watched them fail.** With the measured window shortened by one slice, so a pass stops 200 ticks short of
the absence, the declaration test failed on the measured count and the bench test failed three ways at once -
`counted ticksRun 575800`, `counted slicesRun 2879`, and the scenario's own fault line, `The catch-up ran
575800 of the 576000 ticks the game missed, in 2879 slices.` - which is the fault that stops a shortened
window being read as a catch-up that finished. The window was put back and both went green.

**Gate:** `pwsh -NoProfile -File scripts/check.ps1` - `GREEN in 100.9s` (build 12.3s, fast tests 77.5s, guard
scan 11.1s). The slow tests this task added were run on their own and passed: `IdleGame.Tests` filtered to
`CatchUp` (12 tests, 2m 14s on a busy PC) and `Economicon.Cli.Tests` filtered to `IdleGameBenchTests`
(4 tests, 21s).

### Notes for review

This task added no new line to the check's "Notes for review": the seven it lists are earlier tasks', already
reasoned about above.

### Follow-ups noticed

- `CatchUp_OfEightHoursAwayInANormalGame_GivesTheSameHashAsPlayingThoseTicksLive` plays 1,152,000 ticks with
  every rule checked every tick, which is about a minute on a quiet PC and over two on a busy one. It is the
  longest test in `IdleGame.Tests`. If the slow tier ever needs to come down, turning the rule checks off for
  that one world would cut most of it, and the nightly soak already checks every invariant over a million
  ticks.
- A slice's budget is in milliseconds and a tick's in microseconds, so the two scenarios of `econ bench idle`
  cannot be read against each other without dividing by 200. A later goal could report a scenario's unit
  beside its times.

## T9 may run after T8, and task text stays as planned (orchestrator, 2026-12-26)

- The autopilot stopped because T7's session wrote its command and proposed budget into T9's acceptance. The planned
  text is back: a task's wording never changes after planning. The command and the numbers T9 needs are T7's entry above
  and `A3` in questions.md: `econ bench idle --only idle:catch-up`, median 6 ms a slice, 99th percentile 30 ms, maximum
  250 ms over 2,880 slices.
- The owner has said the PC is free for tests, so T9 is no longer blocked. Do T8 first. For T9:
  1. Do everything that needs no quiet first: build Release and have the exact commands ready.
  2. Create the empty file `tmp/quiet-wanted` in this worktree and wait for `tmp/quiet-granted` (poll every few seconds; it
     can take some minutes, as the other lanes are frozen for you). Build and test nothing while the window is open.
  3. The window lasts 40 minutes at most; `tmp/quiet-granted` goes away when it closes, and a run under way then does not
     count. Ask for a second window the same way if one is not enough. One run at a time.
  4. Delete `tmp/quiet-wanted` as soon as the last run ends, before writing anything up.
  5. Record first baselines only, from five `--record` runs, for rows inside all their limits. Nothing already stored is
     re-recorded and no limit is loosened; a miss is recorded as a miss with its suspected cause.
- Once T9 is measured, refresh the rows of acceptance.md that waited on it.

## 2026-12-27 - T8: the record refreshed, the game repo's gate green against this branch, the follow-ups gathered

`work/m7-acceptance/acceptance.md` is rewritten against the finished work. Two of the seven epic rows closed
in this task's reading of them (the subsystem table, T2; the soak's size, T4 and T5), two stay open with the
reason and what they wait on (the merge itself, T8; the section 9 targets, T9), and the three T1 answered are
re-checked and still hold. The file gained two sections it did not have: this goal's own two *Done when* items
that are not epic rows (the four peers and the useful failure), and **what a game author still lacks** - six
lines a reader who does not read code can judge.

### What changed in each row

- **Row 3, the subsystem table (was `open:T2`).** Now `file:samples/IdleGame/README.md` with four of
  `IdleGamePartsTests`' nine methods, the engine's own map page beside it. The tooth T1 found missing - nothing
  held a row to the game actually *referencing* the part it names - is
  `EveryPartTheTableSaysTheGameUses_IsReachedByTheProjectOfTheFileItNames`.
- **Row 4, the soak's size (was `open:T5`).** Now `file:samples/IdleGame.Soak`, `job:soak` and three tests,
  with the green nightly run 52019144445 (all four shards, 32,000,000 ticks under every invariant) and the
  planted-break run 52018930854 (all four red within a minute, each naming seed, bot, rule and tick). The row
  says plainly that T9 plays the same million ticks on the owner's PC, which is *this goal's* held item and not
  the epic's, so nothing here is claimed twice.
- **Row 1, the merge (stays `open:T8`).** Refreshed to the newest green `check` on `main`: run 52027886798
  (`96d8ba99`, 2026-12-26), all 28 jobs green, among them `check` on Windows x64, Linux x64 and Linux ARM64,
  `native-aot` and `compare-trails`. The item itself cannot close before this goal's own pull request does.
- **Row 5, the section 9 targets (stays `open:T9`).** The reason changed: the owner's 2026-12-22 pause is
  lifted and a quiet window is open, so the row now waits on T9 taking the measurements rather than on the
  owner. It carries T7's proposed catch-up budget and points at `A3`.
- **Rows 2, 6 and 7** keep T1's results, each with what this goal added to them: `release` green again in the
  newest run, T3's four-peer case in the mods fixture, and `samples/IdleGame.Soak` declaring its own public API
  like every other program here.

**Watched it fail.** The record's teeth were proved on one of this task's own new names:
`NightlySoakJobTests.NightlyWorkflow_SoaksEverySeedOfTheNightlyOnceBetweenItsShards` written with an `X` on the
end reddens `Record_NamesOnlyTestMethodsATestProjectDeclares` - "the record names
NightlySoakJobTests.NightlyWorkflow_SoaksEverySeedOfTheNightlyOnceBetweenItsShardsX, which no test project
declares". So the new rows are read by the same check the old ones were, including the names in the test
project T4 added. Put back, 8 of 8 green in 191 ms.

### `tradegame-game`'s gate, against this branch, unchanged

That repo on `main` at `ea0ed96`, `git status --porcelain` empty before the run. With the environment variable
`EngineRoot` set to this worktree's path **with its trailing slash** and the working directory in that repo,
its own `pwsh -NoProfile -File scripts/check.ps1 -Full`:

```
[ok  ] build             9.5s
[ok  ] tests (all)       6.8s
[ok  ] guard scan        0.2s
GREEN in 16.5s
```

exit 0. Afterwards `git status --porcelain` in that repo printed nothing and its head was still `ea0ed96`: **no
file there changed and no commit was made there.** That it really built *this* branch's engine: the game's
`src/Game/bin/Release/net10.0/Economicon.Core.dll` is byte for byte this worktree's
`src/Economicon.Core/bin/Release/net10.0/Economicon.Core.dll` (both MD5 `DA984BC7F9B86DD9BB0FAD5C53CA005B`,
169,984 bytes), where the main checkout's copy is a different file (`36D5BB2949EC4EBF0968CAC3AB173209`,
168,960 bytes).

**And the reachability argument beside it**, which the acceptance offers as the alternative. That repo reaches
the engine through exactly two seams: `ProjectReference` to `$(EngineRoot)src/Economicon.Core/Economicon.Core.csproj`
(`src/Game/Game.csproj:11`, its test project referencing only the game) and the imports of
`$(EngineRoot)quality/Economicon.props` and `quality/Packages.props`
(`Directory.Build.props:7`, `Directory.Packages.props:5`). Against `origin/main`, this branch changes nothing
in either: `git diff --stat origin/main...HEAD -- src/ quality/ global.json Directory.Build.*` is four files,
all of them `src/Economicon.Cli` (`Economicon.Cli.csproj`, `IdleGameCrowd.cs`, `IdleGameLoad.cs`,
`IdleGameSuite.cs`), and the CLI is not on either seam. So the green gate above is a confirmation of something
the diff already settles, not the only thing holding the item up.

### Every follow-up this goal found, for the summary

Thirteen, none of them a *Done when* item and none earning a task (workflow doc, *Keep the goal the size it was
approved at*). In the order they were noticed:

1. **T1** - `compare-trails` went red in scheduled run 51961034370 because the hosted queue cancelled the Mac's
   `sample-mod` job and the comparison waited for a trail that never arrived. A queue cancellation is not a
   failure; the comparing job could name the machine whose trail is missing instead of failing on a digest
   mismatch.
2. **T1** - `AcceptanceRecordTests` still holds its own `TheFullCheckRuns` and `OnlyTheFullCheckRuns`, which the
   M7 record has no column for. T8 gave the record no gate column, so they stay where they are.
3. **T2** - `samples/IdleGame/README.md` is linked from nowhere: the guide's map page and the repository readme
   both describe the engine, not the sample. A link from `docs/guide/parts-of-the-engine.md` would give a reader
   the other side of the same ground; the readme already links the page.
4. **T3** - both random bots draw from their own world's seed and tick, which is the same on every peer, so peers
   1 and 3 send identical commands. A bot keyed by its player slot as well would have the four peers sending
   four different streams; nothing in the goal asks for it.
5. **T3** - no `econ` verb drives a bot, so the four-peer run with bots exists only as a test.
6. **T4** - the greedy bot plays the same course on every seed: 43,468 restarts and a peak stock of 217,331 on
   every seed measured at a million ticks, only the peak coins differing through the market's price drift. A bot
   that drew from its seed as well would spread that.
7. **T4** - no `econ` verb drives the soak either: a game's long run is the game's own program, as T4 decided. If
   a later goal wants the engine to soak any game, the seam is a bot the CLI can name.
8. **T5** - the hosted runner warns that `actions/checkout@v4` and `actions/setup-dotnet@v4` are forced onto
   Node 24 because Node 20 is deprecated. Nothing fails today; bumping both to `@v5` is a one-line change.
9. **T6** - a red random-bot seed that breaks at the end of a million ticks hands back about 38 MB, 56 per cent
   of what a reader will read a replay at. A later goal that lengthened the soak past about two million ticks
   would have to thin the trail again or snapshot nearer the break.
10. **T6** - `econ replay` says the rule and the tick in words and the module and source only in `--json`.
11. **T7** - `CatchUp_OfEightHoursAwayInANormalGame_GivesTheSameHashAsPlayingThoseTicksLive` plays 1,152,000
    ticks with every rule checked every tick, the longest test in `IdleGame.Tests`. If the slow tier ever needs
    to come down, turning the rule checks off for that one world would cut most of it.
12. **T7** - a slice's budget is in milliseconds and a tick's in microseconds, so the two scenarios of
    `econ bench idle` cannot be read against each other without dividing by 200. A later goal could report a
    scenario's unit beside its times.
13. **T8, new here** - the nightly on `main` has two red jobs that predate this goal and that this goal does not
    touch: `bench` fails on one of 53 scenarios (`engine:autosave-load`, median 5.9 to 6.0 ms against a 4.0 ms
    budget) on the hosted 4-processor EPYC runner, and `presentation` fails
    `presentation-acceptance:heaviest-world` and `:sprites-load` on Windows and Linux because the hosted
    machines draw in software (run 51970097027, `80c637e2`, 2026-12-26). Neither is a `check` job, so neither
    touches epic row 1, and both are judged on the owner's PC, not a runner. The summary carries them so the
    owner is not surprised by a red nightly on `main`.

### Evidence

**Looked at it, not only the tests.** Read the rewritten record end to end as a reader would, and each row's
claims against the task that made them: the nineteen rows and eight subsystems of `samples/IdleGame/README.md`,
the four shard rows of the green nightly, and the two open rows' reasons. `econ` itself answered the two verbs
the record names: `econ content` and `econ bench` are both verbs this econ has, which
`Record_NamesOnlyVerbsThisEconHas` runs the built binary to confirm.

**Tests.** `dotnet test tests/Economicon.Quality.Tests --filter "FullyQualifiedName~M7AcceptanceRecordTests"` -
8 passed, 202 ms. The eight hold a row for every epic item in order, every proof of a known kind, every test
method declared somewhere in `tests/`, every verb this econ has, every path in the repository, every job in a
workflow, every open row waiting on a task this goal has, and every row saying either what running it gave or
why it is open and never both.

**Gate:** `pwsh -NoProfile -File scripts/check.ps1` - `GREEN in 100.0s` (build 67.4s, fast tests 22.4s, guard
scan 10.1s), with the fast-test time limit not judged because other programs used 87 per cent of this PC.

**CI:** this branch has no runs of its own; a push to a branch without a pull request starts nothing
(`gh run list --branch goal/m7-acceptance` is empty). The newest run on `main` is green, as row 1 records.

### Notes for review

This task added no new line to the check's "Notes for review": the seven it lists are T5's, each already
reasoned about in T5's entry. No settings, CI, golden or public-API file was touched here.

### Follow-ups noticed

None new beyond number 13 above, which is itself the follow-up this task found.

## 2026-12-26 T9: the million-tick soak and the two simulation budgets, measured on the quiet PC

The owner's PC, AMD Ryzen 9 9950X3D, Release, in a quiet window the orchestrator granted at 02:15:01Z and
that this task released at 02:18:13Z, three minutes later: every other lane of the repo was frozen for it and
nothing was built or tested inside it. Every run below is a Release binary built before the window opened.

**What the runs may use.** `econ bench` prints it: *processors this run may use: 16-31 (mask 0xFFFF0000)*. The
agent job keeps every agent process off the cores the owner games on (`scripts/agent-job.ps1`), and a quiet
window freezes the other lanes rather than lifting that mask. So these numbers are 16 of the machine's 32
logical processors, which is what every row of `benchmarks/baselines.jsonl` on this PC was recorded under -
the stored rows say `logicalProcessors: 16` - and the new row is read beside them on the same footing.

### The 1,000,000-tick soak over all sixteen seeds

```
samples/IdleGame.Soak/bin/Release/net10.0/IdleGame.Soak.exe --reports tmp/t9/soak
```

the program's own defaults, which are the nightly's: seeds 0 to 15, both bots, 1,000,000 ticks each
(`SoakArguments.TicksOfTheNightly`). **73.9 seconds**, exit 0, `broke: 0`.

Thirty-two rows, every one of them 1,000,000 ticks played and **1,000,000 invariant checks** - a check on
every tick - and no `brokenRule` anywhere: **32,000,000 ticks under every invariant in 1.2 minutes.**

| seed | greedy: peak coins | greedy: final hash | random: restarts | random: peak coins | random: peak stock | random: final hash |
|------|--------------------|--------------------|------------------|--------------------|--------------------|--------------------|
| 0 | 1,565,509 | `11ac72164fc70783` | 44,254 | 79,368,341 | 7,797,865 | `0ffe3ce906767107` |
| 1 | 1,549,337 | `8a4f03c1650ee594` | 44,200 | 88,338,262 | 4,042,356 | `c1102b12737889b5` |
| 2 | 1,539,085 | `7d2847ec646f3121` | 44,302 | 113,738,803 | 6,878,158 | `0facfe3eb128968d` |
| 3 | 1,576,464 | `74cddb59ff851648` | 44,541 | 95,106,805 | 5,049,022 | `3f9c3c26ca336035` |
| 4 | 1,532,974 | `49b99f6d3870c692` | 44,397 | 104,150,286 | 5,691,429 | `63df0f682018799c` |
| 5 | 1,552,435 | `6b112047c00d3ac7` | 44,446 | 103,551,081 | 4,583,860 | `9c644be39f1f8d0d` |
| 6 | 1,556,588 | `921182b44353a4c1` | 44,283 | 152,868,248 | 3,513,567 | `2011a3410962d5ae` |
| 7 | 1,560,738 | `5c13678311ce6381` | 44,375 | 95,652,666 | 5,054,163 | `130d575e42f1f3ef` |
| 8 | 1,543,101 | `1ad2773596eb494a` | 44,178 | 145,403,152 | 4,091,657 | `4c02f8f1d4dea5cc` |
| 9 | 1,554,785 | `ae3149bbefa7175c` | 44,003 | 113,563,082 | 3,662,205 | `526efc1b0e380bba` |
| 10 | 1,559,779 | `ba2090e2b0c5c221` | 44,279 | 115,486,120 | 4,356,367 | `09eef60134b1217a` |
| 11 | 1,561,144 | `8eefa68d12fa83a1` | 44,412 | 175,654,641 | 3,676,381 | `b2e03f3017f7c76b` |
| 12 | 1,560,973 | `269158319a35be38` | 44,155 | 80,255,951 | 4,621,130 | `eee768001cfb5198` |
| 13 | 1,550,779 | `876f1cc3ea224e50` | 44,264 | 88,921,805 | 4,383,553 | `98ff3c125699e642` |
| 14 | 1,546,063 | `efac21d01990b592` | 44,120 | 95,051,095 | 4,326,742 | `c09f736f14718275` |
| 15 | 1,558,557 | `914feb599232121f` | 44,401 | 94,731,530 | 4,431,002 | `82aad88c2c949393` |

The greedy bot's 43,468 restarts and 217,331 peak stock are the same on every seed, which is T4's follow-up 6
seen again at a million ticks: that bot plays one course and only the market's price drift moves its coins.
The random bot had 10,800,409 commands refused over the sixteen seeds and the greedy bot none - a random bot
offers moves the rules decline, which is the point of running it, and a refusal is not a fault: the fault
signal is `brokenRule`, and there is none.

### `idle:game-load`: the large save of a hundred thousand workshops

```
src/Economicon.Cli/bin/Release/net10.0/econ.exe bench idle --record
```

five passes, then a sixth judged against the baselines. 100,000 workshops standing, 19,646,666 units made and
the final state hash `0xF4CE1C33D237D983` over 12 stores on every pass.

| pass | median | 99th percentile | maximum | hitches | bytes | against its stored baseline |
|------|--------|-----------------|---------|---------|-------|-----------------------------|
| 1 | 116.3 us | 149.8 us | 232.8 us | 0 | 0 | median -5.7 %, 99th -4.0 % |
| 2 | 116.3 us | 147.7 us | 160.8 us | 0 | 0 | median -5.7 %, 99th -5.4 % |
| 3 | 120.4 us | 149.1 us | 157.8 us | 0 | 0 | median -2.4 %, 99th -4.5 % |
| 4 | 119.6 us | 149.3 us | 159.6 us | 0 | 0 | median -3.0 %, 99th -4.4 % |
| 5 | 132.4 us | 162.5 us | 217.1 us | 0 | 0 | median +7.4 %, 99th +4.1 % |
| judged | 120.1 us | 149.4 us | 154.4 us | 0 | 0 | median -2.6 %, 99th -4.3 % |

`ok` on all six: inside its budget, **0 bytes on the tick thread and on the workers**, no hitch. Its baseline
was already stored and **was not re-recorded**; the percentages above are this build read against it.

### `idle:catch-up`: eight hours away in a normal game, against T7's proposed budget

The same six passes, the same command. 576,000 ticks missed, 576,000 run, 2,880 slices, 103,199,383 units made
and the final state hash `0x4178E10EBB6B971A` over 12 stores on every pass - the same hash T7 measured, so a
quiet machine plays the absence to the identical state.

| pass | median | 99th percentile | maximum | hitches | bytes |
|------|--------|-----------------|---------|---------|-------|
| 1 | 1.3288 ms | 1.6921 ms | 1.9515 ms | 0 | 0 |
| 2 | 1.2932 ms | 1.6413 ms | 2.0785 ms | 0 | 0 |
| 3 | 1.2323 ms | 1.7679 ms | 1.9795 ms | 0 | 0 |
| 4 | 1.4176 ms | 1.7291 ms | 2.0316 ms | 0 | 0 |
| 5 | 1.3074 ms | 1.7037 ms | 1.8875 ms | 0 | 0 |
| judged | 1.2811 ms | 1.6387 ms | 2.0525 ms | 0 | 0 |

**It meets the budget `A3` proposed, with room to spare.** Against median 6 ms, 99th percentile 30 ms and
maximum 250 ms a slice: the worst median of the six is **1.418 ms, 4.2x inside** the median limit; the worst
99th percentile is **1.768 ms, 17x inside**; the worst maximum is **2.079 ms, 120x inside**. The budget is
left exactly as T7 set it (goal.md, *Scope*: nothing is loosened, and nothing here asks to tighten it either -
tightening would be a change the owner has not read yet, and `A3` is still his to reverse).

**What the wait really is.** 2,880 slices at the judged median of 1.2811 ms is **3.7 seconds** for the whole
eight hours, against the 17.3 seconds the budget allows. T7 measured 4.2 to 8.3 seconds on a PC that was not
quiet, so a quiet machine is at the fast end of that range and the budget's headroom is what T7 said it was.
The game's own default cap on an absence is one hour, an eighth of this, so an ordinary load waits under half
a second.

### The first baseline recorded

`benchmarks/baselines.jsonl` gained **one line and only one** (this task's file to change, as its acceptance
says; the reason is this entry):

```
{"scenario":"idle:catch-up", ... "medianNanoseconds":1307400,"percentile99Nanoseconds":1703700,"maximumNanoseconds":1979500}
```

`econ bench --record` forms a baseline from **five quiet passes and takes the median of each column** - the
recorded 1,307,400 / 1,703,700 / 1,979,500 ns are the medians of the five passes' medians, 99th percentiles and
maximums above - and it stores a row **only where the baseline is missing** (`BenchCommand.Reported`, guarded
by `OnlyTheBaselineIsMissing`). So the five `--record` passes left `idle:game-load` and all 80 other rows
untouched by construction, which the one-line diff shows.

Before the five passes `idle:catch-up` reported `FAILED` with *recorded run n of 5 of the baseline*: a missing
baseline is the only thing it was failing on. The sixth pass, with no `--record`, is the proof: `econ bench
idle` now exits **0**, *2 scenarios: 2 passed, 0 failed*.

### What is not measured yet: the frame at 2560x1440

The other half of this task's second acceptance item - *a normal game of up to 1,000 workshops at 2560x1440
holds 144 fps with no hitch* - **has no instrument in this repo yet**, which the plan did not foresee. What
exists and what does not:

- `econ bench presentation-acceptance` draws at 2560x1440 against exactly this budget (a 99th percentile of
  6.9 ms and no frame over 13.9 ms, `PresentationSuite.HeaviestWorld.cs:17-22`), but every one of its scenes
  is an engine scene: `FrameLoad` draws `SampleScene` and `SampleBasePack` content
  (`FrameLoad.cs:10-11`), and no presentation scenario touches the idle game.
- `econ bench idle` is a simulation suite: its two scenarios measure a tick and a catch-up slice, not a frame.
- `samples/IdleGame.Run` opens the real game at any `--size` with its real screens and writes a report, but
  the report has `frames`, `tick`, `width`, `height` and `visible` and **no frame times**
  (`IdleGameReport.cs:50-127`); the engine's per-frame `FrameReport` holds the latest frame only
  (`FrameReport.cs:164-171`), and the run **arms no hitch capture** - `GameHost.CaptureHitchesOver` is armed
  in `samples/SampleScene.Run/WatchedFrames.cs:38` and nowhere in `samples/IdleGame.Run`, so
  `HostFrameReport.Hitches` is null there (`HostFrameReport.cs:82`).
- `work/m7-idle-game` left this same measurement open as its own T10, blocked on the pause; its summary says
  the one shown-window start it made "ran 18 frames in six seconds, which is no measurement". So nothing
  upstream of this goal built the instrument either.

The engine's own rows show a hidden window renders for real at that size - `HostLoad` opens
`new GameHost(log, settings, 2560, 1440)` with no window shown (`HostLoad.cs:44-45,118-122`) - so the
measurement does not need a window on the owner's screen. The instrument is the next commit of this task:
`samples/IdleGame.Run` keeps its own frame times and arms the hitch capture, so the game measures its own
frame the way a game shipping on this engine would. Then one more quiet window takes the numbers.

### Decision: where the idle game's frame at 2560x1440 is measured from (T9, 2026-12-26)

**Options.**
- *Add the frame times to `samples/IdleGame.Run`.* The game's own program already opens the real game with its
  real screens at any `--size` and writes a report, so this looked like the small change: keep the frame times
  in an array and arm `GameHost.CaptureHitchesOver` as `samples/SampleScene.Run/WatchedFrames.cs:33-40` does.
  But a frame's own time is the interval between **GPU completions** (`FrameReport.FrameTime`, `:67-75`), which
  lags the submitted frame by the frames-in-flight depth, so a correct collector has to consume each completion
  exactly once and in order and fault when a newer submission has taken a slot. That is what
  `src/Economicon.Cli/FramePass.cs` already is - 191 lines of exactly that reasoning, with the retirement
  window sized from SDL's own limit (`:22-28`) - and it is `internal` to the CLI. Doing it again in the sample
  would be a second copy of the engine's hardest per-frame bookkeeping, in the place least likely to be kept
  right; making it public engine API to share it is a bigger decision than this measurement.
- *Add a drawn scenario to the `idle` suite in `econ bench`.* Every other drawn budget in this repo is judged
  there: `presentation-acceptance` draws at 2560x1440 against this very budget
  (`PresentationSuite.HeaviestWorld.cs:17-22`), `HostLoad` shows a hidden `new GameHost(log, settings, 2560, 1440)`
  renders for real with no window on screen (`HostLoad.cs:44-45,118-122`), and the baseline file already carries
  `measuredUnder` strings of the shape *"direct3d12, 2560x1440, 2 frames in flight, 10240 measured frames,
  frame completion intervals"*. A scenario there reuses `FramePass`, `FrameEvidence`, the budget judging, the
  hitch capture, the zero-byte retry and the baseline machinery, and the CLI already references
  `samples/IdleGame` and `samples/SampleScene.Presentation`, so referencing `samples/IdleGame.Presentation`
  is the same seam again.

**Sources:** the files above, all read in this session. No outside source: the question is which of two places
in this repo already holds the mechanism, and the repo is the evidence.

**Chosen:** the drawn scenario in the `idle` suite. It is the one place that already measures a frame
correctly, it puts the game's frame beside the engine's in one report and one baseline file, and a game in a
repo of its own declares its suite the same way `IdleGameSuite` does, so the seam a mod or another game reaches
is the seam the sample uses.

**Why it is a task and not this one's last commit.** Taking that route is roughly `HostLoad`'s shape - a host
at 1440p, the game's module and screens opened as views, a `FramePass` over the measured frames, a report and a
budget - which is hundreds of lines with its own tests, not a measurement. The workflow doc's
*Keep the goal the size it was approved at* makes it a new task: the epic's *Done when* row for the section 9
targets is not met without it. So **T10** is appended, T9 is marked as waiting on it, and the owner reads the
trade-off as `A4`. The goal has now grown by one task against the nine it was planned with, well under half,
so the ordinary rule still applies.

### T9's state at the end of this session

Three of four acceptance items are met and recorded above: the 1,000,000-tick soak over all 16 seeds with the
command, the minutes and the per-seed numbers; the large save's tick budget at 0 bytes; and the catch-up
measured against the budget T7 proposed, met with 4.2x headroom on the median, with the budget left as it is.
The first baseline of the one new scenario is recorded and committed. The fourth item's other half, the frame
at 2560x1440, is T10's, and T9 is marked `blocked_by` that rather than passing on an item it has not measured.

**Follow-up noticed.** `econ bench --record` says *"recorded run n of 5 of the baseline of <scenario>"* and
reports the row as `FAILED` while it gathers them, because a missing baseline is a failure. A row that is only
gathering its baseline reads as a broken budget to anyone who did not pass `--record` themselves; naming that
state something other than `FAILED` would be a one-line change. Not a *Done when* item and not reached by this
goal's own use.

**One test constant moved with the new baseline.** `CommittedBaselinesTests.RecordedWithNoShape` counts the
committed baselines that name no `measuredUnder` shape, and its own comment says the count *"only grows with
such a scene's first record"*: a scenario that draws nothing names no shape. `idle:catch-up` draws nothing, as
`idle:game-load` and all 54 `engine:` rows do not, so recording it moved the count from 71 to 72 and the
comment now names `idle:catch-up` as the last of them. That is the documented growth, not a loosened test:
`TheCommittedBaselines_EveryEntry_IsFoundUnderItsOwnNameMachineAndShape` and
`TheCommittedBaselines_TheAcceptanceScenes_EachNameTheShapeTheyWereMeasuredUnder` are untouched and still hold
every row, including the new one, under its own identity. The gate found this, not a reading of the diff:
`check.ps1` was red on it before the constant moved. 6 of 6 green in 41 ms after.

**The mask a judged pass has to run under, found after the window closed.** A pass run after the window,
with the other lanes back, printed *32 logical processors, mask 0xFFFFFFFF* and
*"the baseline for this machine is missing, so nothing says whether it got slower"* - not a slowdown but a
**different machine identity**, because `logicalProcessors` is part of the identity a baseline is stored and
found under (`BaselineFile.Of`). Inside the window every pass printed *16 logical processors, mask
0xFFFF0000*. `scripts/agent-job.ps1 -Show` explains it: the job agents run in is configured for *processors
16-31 (mask 0xFFFF0000)*, the cores away from the 3D V-Cache the owner's games sit on (`:12,123-126`), and that
affinity limit was being applied to the processes inside the window and is not being applied now - the 116
members read `affinity 0xFFFFFFFF` at the time of writing.

So: **the new row, like all 81 rows already in the file, is keyed to `logicalProcessors: 16`, and a pass meant
to be judged against it must run under the same mask.** `econ bench` prints the mask on its first two lines, so
a pass that is not comparable says so before its numbers. Two things follow and are worth having written down:

- The measurement is the **conservative** one. Sixteen of the machine's thirty-two logical processors, at
  `BelowNormal` priority, is a harder condition than a player's game gets, and the budget was met there with
  4.2x headroom on the median. A pass on the whole machine can only do better on a quiet PC.
- A later session, or the adversary, running `econ bench idle` outside that mask will read
  *"the baseline for this machine is missing"* on both idle rows and should not take it for a lost or wrong
  record. **Follow-up:** that message is the same one a genuinely unrecorded scenario gets; saying which part of
  the identity did not match - here the processor count - would tell the two apart. Not a *Done when* item.

## 2026-12-27 - T10: the game's own frame, drawn at 1440p and measured against the budget

`econ bench idle` has a third scenario, `idle:game-frame`: the idle game's real screens over the thousand
workshops the epic calls a normal game, drawn at 2560x1440 on a hidden target and judged against design
section 9's frame. The scene is `src/Economicon.Cli/IdleGameFrameLoad.cs` with its composition in
`IdleGameFrameLoad.Setup.cs` and its report in `IdleGameFrameLoad.Report.cs`; the scenario is declared in
`IdleGameSuite.GameFrame.cs`.

### What the scene is

The game as a player has it, composed rather than started, which is how `presentation:frame-load` draws the
engine's own sample scene (`FrameLoad.Setup.cs` says the same of it: *the acceptance composes the sample
rather than rebuilding it*). Every part of it is the game's own:

- **Its packs, in a player's own load order**: the engine's navigation keys under everything, then
  `samples/IdleGame/pack`, `IdleGameLook`, `IdleGameScreens`, `IdleGameKeys`, and last the generated crowd
  pack that opens the game at 500 digsites, 300 pressworks and 200 toolworks - the same pack
  `idle:catch-up` opens its world with, loaded exactly where a mod of a player's loads
  (`IdleGameLoad.PackFolderOf`, extracted for this).
- **Its world**: `IdleModule` alone, on the pool the host made for the simulation, with the defs and rules
  that load gave.
- **Its drawing side**: `WorkshopsView` for the yard and `GameScreens` for the screen over it, both out of
  `samples/IdleGame.Presentation`, with the look, theme, wording and font read out of the packs as the game's
  own program reads them. The screen shown is `idle.screens:workshops`, in the `idle.screens:dusk` theme.
- **Its session**: a `PlaySession` over a one-peer loopback transport with the world's own command types, not
  a bare world. *Chose the game's own session over `OnePlayerSession` (which `HeaviestWorldLoad` and
  `FrameLoad` use): the frames are meant to be the frames a player gets, and a player's run records its
  commands through a session; the cost falls on the simulation thread either way.*
- **Its frame**: `GameHost.NextFrame` at the game's own queue depth of two, with the renderer sized for every
  workshop a normal game stands plus `GameScreens.MostSprites`, as the game's program sizes it.

The measurement is the engine's: the scenario's start answers with `FramePass.Tick`, so the times are the
intervals between GPU completions, every completion is consumed once and in order, the bench verb arms the
hitch capture over the scenario's own maximum by itself (`ScenarioMeasurement.PassOf` reads
`runTick.Target as FramePass`), and `_host.Profiler = pass.Zones` puts every stage of the host's own frame
inside the pass's frame zone, so a frame over 13.9 ms says which zones it was in. This is the route T9's
decision record chose, and the reason it chose it: the one place in this repo that already measures a frame
correctly.

### Decision: which tick a frame of this game is said to have drawn (T10, 2026-12-27)

**Options.** *The host's own common tick* (`HostFrameReport.PublicationTick`), which every engine drawn scene
uses: it is null where the frame's views showed different ticks. *The yard's own view*
(`WorkshopsView.ShownTick`), the view that draws the game itself.

**Sources:** `src/Economicon.Host/HostFrameReport.cs:27-50` (*null where no view drew one or they showed
different ticks*) and the first pass of this scene, which reported **152 of 10,240 measured frames with no
published tick** on the host's reading. The engine's drawn scenes each open one view, so the two readings are
the same thing for them; this game draws through five publications - the yard, the purse, the goods, the
workshop kinds and the bought upgrades - and on the frame a tick lands on, some have taken it and some still
hold the one before.

**Chosen:** the yard's own view, with the frames whose views were spread over two ticks counted in the report
as `framesWithViewsOnDifferentTicks` rather than faulted (12 of 10,240 in the quiet pass). A frame that drew
the yard at tick 24 and the purse at tick 23 drew the game; calling it a frame that drew no game would have
made a true statement about a real game into a fault, and the fault it would then report - *152 measured
frames drew no published tick* - would have been wrong.

### The numbers, on the owner's PC in a quiet window

`pwsh -NoProfile -File scripts/check.ps1` was green before the window;
`dotnet build src/Economicon.Cli/Economicon.Cli.csproj -c Release` built the binary that measured.

**Command:** `econ bench idle --only idle:game-frame` (five of them with `--record`), from
`src/Economicon.Cli/bin/Release/net10.0/econ.exe`.

**Machine:** the owner's PC, AMD Ryzen 9 9950X3D, Windows x64, Release, in a quiet window the orchestrator
granted at 2026-12-27T03:40:25Z and which was given back at 03:40:58Z. Every pass printed *16 logical
processors, processors this run may use: 16-31 (mask 0xFFFF0000)*, which is the machine identity all 89
committed rows are keyed to (T9's entry above). The frames drew on **direct3d12, NVIDIA GeForce RTX 3090,
2560x1440, 2 frames in flight, frame completion intervals**.

| Pass | Median | 99th percentile | Maximum | Hitches | Bytes |
|------|--------|-----------------|---------|---------|-------|
| 1 (`--record`) | 95.8 us | 160.1 us | 1.803 ms | 0 | 0 |
| 2 (`--record`) | 95.1 us | 148.5 us | 1.778 ms | 0 | 0 |
| 3 (`--record`) | 94.5 us | 114.1 us | 1.708 ms | 0 | 0 |
| 4 (`--record`) | 94.8 us | 115.2 us | 2.232 ms | 0 | 0 |
| 5 (`--record`) | 94.5 us | 104.3 us | 1.401 ms | 0 | 0 |
| 6 (judged) | **95.1 us** | **119.3 us** | **1.732 ms** | **0** | **0** |

The sixth pass, with no `--record`, is the proof: `ok idle:game-frame: median 95100 ns, 99th percentile
119300 ns, maximum 1731900 ns, hitches 0, bytes 0`, *1 scenario: 1 passed, 0 failed*, **exit 0**.

**Against the budget.** The 99th percentile of 119.3 us is **58 times** inside the 6.9 ms a frame has at 144
frames a second; the worst of 10,240 frames, 1.73 ms, is **8 times** inside the 13.9 ms no frame may exceed.
A pass taken *before* the window, with the other lanes building beside it on all 32 processors, read median
166.0 us, 99th percentile 531.7 us and maximum 2.715 ms - still inside the budget on a busy machine, which is
the condition `docs/agents/workflow.md` says a budget has to hold under.

**Zero bytes a frame, proved by the pass's own count.** `bytes 0` over all 10,240 measured frames, counted on
the thread that draws *and* on the thread that rasterizes glyphs: the scenario declares
`AllocatedOnOtherThreads` as the glyph thread's count and leaves `MayAllocate` false, so a glyph rasterized
inside the window would fail the row. The report carries `glyphThreadBytesSinceItStarted` (5,637,232 bytes),
all of it setup's: the atlas is whole before the first measured frame, which is what
`DrawUntilTheGameIsOnScreen` waits for.

**What the frames really drew**, from the pass's own report: 1,000 workshops standing and 1,000 drawn, as
1,000 mesh instances and 1,000 sprites of the scene pass, with 179 sprites and 171 glyphs of the screen over
them in 13 widgets; 25 setup frames, 512 warm-up, 10,240 measured and 10,240 completions consumed; 0 frames
short of the yard, 0 with no published tick of the game, 0 that waited on the GPU for their own submission,
0 publication waits; ticks 5 to 45 drawn across the window, so the game went on playing while they drew.

**The first baseline, recorded.** One line added to `benchmarks/baselines.jsonl` and nothing already there
touched (`git diff --stat`: *1 file changed, 1 insertion*), because `BenchCommand.Reported` stores a row only
where the baseline is missing. The row is
`{"scenario":"idle:game-frame",...,"logicalProcessors":16,"measuredUnder":"direct3d12, 2560x1440, 2 frames in
flight, frame completion intervals","medianNanoseconds":94800,"percentile99Nanoseconds":115200,"maximumNanoseconds":1778000}`
- the medians of the five passes' medians, 99th percentiles and maximums. **Reason for the baselines file
change:** this task's acceptance asks for the scenario's first baseline, recorded from five quiet passes;
nothing stored was re-recorded and no budget was loosened.

### The seam a mod or another game reaches it by

`TheDrawnScene_EveryEngineTypeItIsComposedFrom_IsPublicApiAModWouldReach` holds every type the scene is
composed from - its constructor parameters and its fields - to public API, and names
`IdleGame.Presentation` among the assemblies it reaches: the game's screens and yard come in through the
same public types a mod's screens are built on, and nothing of the engine's internals is touched. The
scenario itself is a plain `BenchmarkScenario`, which is how `TestMod.Presentation.FloorBenchmark` hands a
mod's drawn scene to `econ bench` and how a game in a repository of its own hands in its own
(`Program.Run` with scenarios of the caller's).

### Watched it fail

The pass test was red before the tick decision above (*152 measured frames drew no published tick of the
game*), and the two declaration tests were red before the scenario existed at all. The guard scan was red on
the scene's first shape - *IdleGameFrameLoad.cs : 515 lines (limit 400)* - which is why the composition sits
in a file of its own.

### Follow-ups noticed

- The screen's kinds table shows `9007199254740991` as the next workshop's cost for a capped kind, because
  the bench crowd pack sets `mostOwned` to the standing count and a kind that can take no more reads that
  sentinel. No shipped pack of the game caps a kind, so the game's own use does not reach it; it is a
  follow-up, not a task.
- A pass of the whole `idle` suite now needs a GPU for its last row. Every machine that runs `econ bench
  idle` here has one, and `--only` reaches either of the other two without a device, but a hosted runner
  asked for the whole suite would fail on `idle:game-frame` rather than skipping it.

### T9 is unblocked

T9 waited on this task for one thing: *the frame at 2560x1440 has no instrument in this repo yet*. It has one
now, and the measurement and the first baseline are above, so T9's `blocked_by` is cleared. What is left of
T9 is reading its four acceptance items against the record - three of them measured in its own session on
2026-12-26, the fourth here - and refreshing the rows of `work/m7-acceptance/acceptance.md` that waited on it
(row 5, the section 9 targets). No measuring is left: the quiet window this task used gave back every number
T9 was missing. It is a task of its own and not this session's, which built and measured a drawn scene and
should not also close the task that waited on it.

## 2026-12-27 - T9: the four acceptance items read against the record, and row 5 closed

No measuring in this session: every number T9 asks for was taken in the two quiet windows the orchestrator
granted (T9's own entry of 2026-12-26 and T10's of 2026-12-27), and this session read the four acceptance
items against that record, closed the one row of `work/m7-acceptance/acceptance.md` that waited on it, and
checked each claim against the files it rests on.

### The four items against the record

1. **The 1,000,000-tick soak over all 16 seeds.** `samples/IdleGame.Soak/bin/Release/net10.0/IdleGame.Soak.exe
   --reports tmp/t9/soak` on the owner's PC, 73.9 s, exit 0, `broke: 0`: 32 rows, each 1,000,000 ticks played
   with 1,000,000 invariant checks, the per-seed peak coins, restarts and final hashes in the table of the
   2026-12-26 entry. **Met.**
2. **Both halves of the second item.** The large save of 100,000 workshops: judged median 120.1 us, 2.6 %
   inside its stored baseline, 0 bytes on the tick thread and the workers, no hitch, baseline untouched. The
   normal game of 1,000 workshops at 2560x1440: 10,240 measured frames on direct3d12, 99th percentile 119.3 us
   against the 6.9 ms a 144 fps frame has, worst frame 1.73 ms against the 13.9 ms no frame may exceed, 0
   hitches, 0 bytes on the drawing thread and on the glyph thread (T10's entry). **Met.**
3. **Catching up eight hours away, against T7's budget.** 576,000 ticks in 2,880 slices: judged median
   1.2811 ms, slowest pass 1.418 ms against the 6 ms the budget allows a slice's median, slowest 99th
   percentile 1.768 ms against 30 ms, worst slice 2.079 ms against 250 ms, 0 bytes. Met with room to spare and
   **the budget left exactly as T7 set it** - nothing loosened and nothing tightened. **Met.**
4. **The first baseline of each new scenario.** `benchmarks/baselines.jsonl:56` is `idle:catch-up` (recorded by
   T9) and `:57` is `idle:game-frame` with its `measuredUnder` shape (recorded by T10), both from five quiet
   passes, both keyed to `logicalProcessors: 16` like every other row of this machine, each added as a single
   line with nothing stored re-recorded. `idle:game-load` at `:58` was already there and was not touched.
   **Met.** This session added no line to that file and changed none.

### What changed in acceptance.md

- **Row 5 closed.** Its proof was `open:T10`; it now names `verb:bench`, `file:benchmarks/baselines.jsonl` and
  the five tests that hold the three scenarios to the sizes, the budgets and the zero-byte promise the row is
  about, and its result states the three measurements with their headroom and names `A3` and `A4` as the two
  assumptions the owner reads beside them.
- **Row 4's last sentence** said T9 *plays* the million ticks on the owner's PC; it now says it played them,
  with the 32,000,000 ticks, the 73.9 s and `broke: 0`.
- **"What is still open"** drops row 5 and keeps one open row, the merge itself, which only this goal's pull
  request can close.
- **"What a game author still lacks"** no longer says the speed limits are still to be measured. In its place:
  a game measures its own frame by declaring a drawn scene for the bench verb, as the sample now does, and the
  engine ships no ready-made one over a game's screens - which is what T10 found when it looked for an
  instrument. The catch-up limit line now says it is proposed from this goal's own measurements.

### Evidence

- **Watched it fail.** Row 5's result was written closed while its proof still said `open:T10`:
  `M7AcceptanceRecordTests.Record_SaysOfEveryRowWhatRunningItGaveOrWhyItIsOpen` went red with *row 5 is
  answered "answered by T9 and T10..." over a proof that is open* (1 failed, 7 passed). Swapping the proof for
  the real ones made it green. A second tooth was planted and reverted: renaming the drawn pass test in the row
  to `IdleGameFrameGpu_OnePass_MeetsTheFrameBudgetOfSectionNine`, a name nothing declares, reddened
  `Record_NamesOnlyTestMethodsATestProjectDeclares` with *the record names ... which no test project declares*.
  So the row's new proofs are held to real test methods, not to prose.
- `dotnet test tests/Economicon.Quality.Tests --filter "FullyQualifiedName~M7AcceptanceRecordTests"`: **8 of 8
  green**, 324 ms.
- **Each proof the row names was run here, not only named.** `IdleGameBenchTests` and `CommittedBaselinesTests`
  (`tests/Economicon.Cli.Tests`): 12 of 12 green in 24 s. The drawn pass itself,
  `IdleGameFrameScenarioTests.IdleGameFrameGpu_OnePass_DrawsTheWholeGameFromItsOwnPublicationsWithNoByteAllocated`
  (slow tier, a real GPU pass): **green in 11 s on this busy machine**, no fault and no byte allocated - the
  scene draws the whole game here and not only in its quiet window.
- `pwsh -NoProfile -File scripts/check.ps1`: **GREEN in 21.5s**, 1 of 41 test projects rebuilt. Its seven
  "Notes for review" lines are the ones earlier tasks left and already reasoned in their entries (the four
  solution filters and the nightly workflow under T5, the soak's two public API files under T4); this session
  added none.
- **Looked at, not only tested:** `benchmarks/baselines.jsonl:56-58`, read row by row, is the proof behind
  acceptance item 4 - three idle rows, one per scenario, each under this machine's identity, the drawn one
  carrying its backend, size and queue depth.

### No new measurement, and why that is right

The task's acceptance asks for measurements on the owner's *quiet* PC. Both windows are closed and the other
lanes are back: a pass run now reports *32 logical processors, mask 0xFFFFFFFF*, a different machine identity
from the one all 89 rows are keyed to, so it would read *"the baseline for this machine is missing"* and
could not be judged against the record (T9's 2026-12-26 entry, last section). Re-measuring outside a window
would add a number nobody could compare and would not strengthen a single item. The numbers the items ask for
are in, and this session's job was to read them against the four items and say so.

### The goal's state

**Ten of ten tasks pass.** What remains of the goal is `finish-goal`: the adversarial review, the full check in
Release - which this goal needs locally as well as on CI, because T10 changed what the graphics card draws -
and the pull request. Two things the summary must carry to the owner: the one epic row still open is the merge
itself, and the catch-up budget (`A3`) and the drawn-scenario choice (`A4`) are his to reverse.

## 2026-12-27 - Adversary round 1: FIX FIRST, one blocking finding

Ran the `adversary` agent over the whole goal at `d2f3cc04`, branch `goal/m7-acceptance`. It worked in a
detached worktree of its own and changed nothing here.

**Verdict: FIX FIRST.** Its own fast gate in that worktree was `GREEN in 546.2s`, and every slow test of what
this goal changed was green there: `IdleGame.Soak.Tests` 44/44, `IdleGame.Tests` 131/131, the three
`Economicon.Cli.Tests` fixtures 14/14, `IdleGameFrameScenarioTests` 1/1 on a real direct3d12 device, and the
four `Economicon.Quality.Tests` fixtures 48/48.

### The one blocking finding, and what it earns

**The soak can only ever play the base game's pack** (`samples/IdleGame.Soak/SoakArguments.cs:69-110`,
`Program.cs:48`, `GameContent.cs:27`). The game's own program takes `--mod <pack folder>`
(`samples/IdleGame.Run/IdleGameArguments.cs:74`); the soak takes only `--seeds`, `--ticks`, `--bots` and
`--reports`, and `Program` is `internal` with an empty declared public API, so nothing outside
`IdleGame.Soak.Tests` can reach the `modules` seam either. `GameContent.Of(IModule[] modules, params string[]
folders)` already has the pack-folder parameter and **no caller passes a folder**: the plumbing is half built
and dead. The adversary patched one folder through the parameter that is already there and it worked first
time - seed 0 greedy over 500 ticks went from 12 restarts and hash `7eea608b0be75b26` unmodded to 70 restarts
and `f1d2460f2009b346` with `samples/IdleGameMod/pack`, both reporting `broke: 0`.

**Agreed, and it becomes T11.** No *Done when* item of this goal asks the soak to run with mods - goal.md's
*Moddability* names only the peers item, which T3 answered - so this is not, strictly, a goal gap. It is taken
as a task anyway, on the repository's own ethos: *a feature a mod cannot reach is unfinished*, and the soak is
the main thing this goal built. The fix is small and already proved, and it also removes dead plumbing and
corrects T4's decision record, which claims of the `modules` seam that "it is how a soak of a game whose packs
carry code would be handed their modules" while nothing ever hands it one. Code-carrying mods still need a
module seam no command line can express; T11 says so in one line rather than building it.

### The full gate came back red once, on a test this goal does not touch

`pwsh -NoProfile -File scripts/check.ps1 -Full` in this worktree: **`RED in 2,013.4s`**, build and guard scan
ok, one test failed -
`EveryPageOfTheGuide_FollowedInOrderFromAnEmptyFolder_BuildsAndPlaysTheGameItDescribes`, because the game the
guide builds failed its own
`GainingSystemTests.AdvancingTheWorld_OnceItHasWarmedUp_AllocatesNothing` with *Expected: 0 But was: 1008*.

That test is not this goal's and not the guide's: it comes from the `econ new` starter template,
`src/Economicon.Cli/starter/GainingSystemTests.cs.template:37-46`, which has been on `main` since before this
goal (`git merge-base --is-ancestor bcf091c9 origin/main` succeeds). The starter game reaches
`Economicon.Core`, `Economicon.Content` and `Economicon.Sim`, none of which this branch changes: everything
this goal touched under `src/` is `src/Economicon.Cli`, which no generated game references.

**Re-run alone, it passes:** `dotnet test tests/Economicon.Quality.Tests -c Release --filter
"FullyQualifiedName~EveryPageOfTheGuide_FollowedInOrderFromAnEmptyFolder_BuildsAndPlaysTheGameItDescribes"` -
`Passed! - Failed: 0, Passed: 1, Duration: 3 m 9 s`. The red pass ran while three other autopilot sessions and
the adversary's own gate were on the machine; 1008 bytes inside a 100-tick measured window after 50 warm-up
ticks is the runtime retiering the starter's system under that load, which is the same effect T3 measured and
answered with a longer warm-up. **Recorded as a follow-up against the engine, not a task of this goal**: the
starter template's allocation test warms up for 50 ticks where this goal's own four-peer case needed 2,000 on
a busy PC, so it is the template's warm-up that is thin. The full gate is re-run at the next finish attempt.

### Findings taken as follow-ups, not tasks

Each is true and none is reached by this goal's own use; they join the thirteen under T8.

14. The soak always builds its worlds with `JobScheduler(threadCount: 1)`, so the nightly's 32,000,000 ticks
    never exercise the multi-worker path; the game's own `*_PlayingOverEightThreads_EndsOnTheHashOfOne` tests
    cover it instead. No decision record mentions the choice.
15. `IdleGameBenchTests` reads `idle.Scenarios()[0]`, `[1]` and `[2]` positionally, so a fourth scenario means
    renumbering three tests.
16. A second drawn scene for another screen would copy most of `IdleGameFrameLoad.Setup.cs`, whose pack list
    (`:54-62`) is fixed, so a mod's screens cannot be measured through `econ bench idle --only
    idle:game-frame`, only through a scene of the mod author's own.
17. `M7AcceptanceRecordTests.EpicKeys()` counts unticked checkbox lines in the epic's goal.md, so ticking a box
    in `work/m7-sample-game/goal.md` reddens the record test rather than closing a row.
18. `IdleGameParts.Names` matches a file against a part with a `using` prefix test, so a `using` of a nested
    namespace satisfies the row for its parent assembly; loose if a part ever becomes a prefix of another.
19. `PackFolderOf` writes under a per-pack subfolder of its bench folder in the temporary directory, leaving
    the old layout's files stranded in the parent folder on a machine that ran the previous bench.
20. The drawn scenario free-runs: over 10,240 measured frames the game advances about 20 ticks, so about 0.2
    per cent of frames pick up a new publication where a real 144 fps game at 20 ticks a second would be about
    14 per cent. It matches the engine's own drawn scenes and the measured maximum frame is still 8x inside
    budget, so the conclusion stands, but the reported 99th percentile is a redraw frame rather than a frame
    that took a new publication.
21. `native-aot` publishes this goal's new `src/Economicon.Cli` to `samples/IdleGame.Presentation` reference
    with ahead-of-time publishing on for the first time on this goal's pull request. Build-time analysis is
    clean here; publish-time warnings would only show on that job, and a failure there comes back as a task.

### Fixed here, without another review round

`samples/IdleGame/README.md` opened "It is three projects and four packs" and listed three, while
`samples/IdleGame.Soak` is the fourth. It now says four and carries a bullet for the soak. The table itself -
which is what the *Done when* item is about - was already correct and complete. `IdleGamePartsTests` and
`IdleGameModsNamedByNoGameOrEngineFileTests` after the edit: **46 of 46 green in 749 ms.**

### Noted and not acted on

`questions.md` A2's body names a documentation path and a test class. The owner layer of an assumption is its
heading; the technical body beside it is for agents, as every other `A` entry here has. No change.

## 2026-12-27 — T11: the soak plays a mod's packs

`samples/IdleGame.Soak` now takes `--mod <pack folder>`, repeatable, exactly as the game's own program does
(`samples/IdleGame.Run/IdleGameArguments.cs:74`), and `Program` hands the folders to the pack-folder parameter
`GameContent.Of` already declared. That parameter lost its `params`: every caller now names its folders, so
nobody can quietly leave the soak playing only the base game again, which is the defect this task fixes.

**What a mod whose pack carries code still needs.** A command line names folders; a module is a type, so a
pack that carries code needs its module registered through the `modules` parameter of `Program.Run` - a seam
no command line can express. The parameter is kept for that reason and is in use today: the soak's own tests
pass the probe module they plant a broken rule with. T4's decision record claimed that seam was how a
code-carrying game's modules would arrive and nothing ever handed it one; the claim is now true of the tests
and the doc comment on the parameter says so plainly instead of promising a command line that does not exist.

**Evidence.** `pwsh -NoProfile -File scripts/check.ps1`: **GREEN in 37.2s** (build ok, fast tests ok over 9 of
41 test projects, guard scan ok). `dotnet test tests/IdleGame.Soak.Tests`: **49 of 49 green in 3 s**, four of
them new - `SoakWithAModsPackTests.Run_GivenTheDataModsPack_PlaysADifferentGameFromTheSameSeedUnmodded_AndNeitherBreaksARule`,
`Run_GivenAPackFolderThatIsNotThere_IsRefusedWithThatFolder_AndPlaysNothing`,
`Run_GivenTheModOptionWithNothingAfterIt_SaysItNeedsAValue_AndPlaysNothing` and
`Parse_GivenTwoModPackFolders_LoadsThemInTheOrderTheLineNamedThem`, plus a `--mod` case on
`SoakArgumentsTests.Parse_GivenALineThatIsWrong_IsRefusedWithThePartThatWasWrong` and a no-mod default on
`Parse_GivenNoOptions_PlaysTheNightlySoak`. The slow pair that must not move -
`ShortSoakTests` and `NightlySoakJobTests` - ran alone: **7 of 7 green in 2 s**.

**Looked at, not only tested**, through the soak program itself (Release):

| Line | Report |
|------|--------|
| `--seeds 0 --ticks 500 --bots greedy` | 12 restarts, peak 464 coins, `broke: 0`, hash `7eea608b0be75b26` |
| the same `--mod samples/IdleGameMod/pack` | 70 restarts, peak 1,304 coins, `broke: 0`, hash `f1d2460f2009b346` |
| `--mod samples/NoSuchMod` | `--mod needs the folder of a pack that is there. Got: 'samples/NoSuchMod'.` + usage, **exit 2** |
| `--seeds 0 --mod` | `'--mod' needs a value.` + usage, **exit 2** |

The unmodded hash is the one this file already records for that seed at line 1573, so the no-mod run is the
run it always was; the modded one matches the hash the adversary measured when it patched the folder through
by hand, so the option carries the pack it says it does.

**Routine choices.** Chose refusing a missing pack folder in the argument reader over letting the load refuse
it: a mistyped mod is a line that was wrong, which is exit 2 and a message naming the folder, not a soak that
built no world (exit 1) - and the nightly reads the code. Chose a `--mod` option repeated per folder over one
comma-separated value, because the game's own program already reads mods that way and a pack folder may hold a
comma. The fixture's path to the data mod lives in `SoakWithAModsPackTests.IdleGameMod.cs`, following the
pattern every other fixture that names that pack uses, because no file but one named after a sample data pack
may name it (`SamplePackNamesTests.NoTestFileButTheSampleDataPacksOwn_NamesOne`, which caught this).

**No new "Notes for review".** The seven the check lists are T5's and T8's, already reasoned above.

**Follow-up noticed.** A soak that breaks a rule while playing a mod's pack leaves a failure bundle whose
fingerprint names that pack, but nothing on the replay side takes a pack folder, so playing such a bundle back
needs the mod installed where the game's own loader finds it. Nothing this goal does reaches that case: the
planted-failure work (T6) plays the base game. It joins the follow-ups under T8.

## 2026-12-27 - Adversary round 2: SHIP, every round 1 fix confirmed

Ran the `adversary` agent a second time over `goal/m7-acceptance` at `c5a7744c`, told it this was round 2 and
given round 1's findings and the commit round 1 reviewed (`d2f3cc04`). It confirmed round 1's fixes only and
swept nothing new, as the round 2 rule asks. It worked in a detached worktree of its own and changed nothing
here.

**Verdict: SHIP.** No findings. Its own fast gate in that worktree was `GREEN in 219.4s`; `IdleGame.Soak.Tests`
49/49 and its slow pair 2/2; the three readme and pack-name fixtures of `Economicon.Quality.Tests` 50/50.
`git diff d2f3cc04..HEAD -- .github/ quality/` is empty, and the diff adds no suppression, no `Ignore` or
`Explicit`, removes no `[Test]` and no assertion, and touches no CI, quality or budget file.

### The five reverting probes on T11

Each one was reverted and the named test went red, then put back and green:

| What was reverted | What went red |
|-------------------|---------------|
| `Program.cs:49` back to `GameContent.Of(built, [])` | `Run_GivenTheDataModsPack_PlaysADifferentGameFromTheSameSeedUnmodded_AndNeitherBreaksARule`: "the mod's pack changed nothing about the game the soak played" |
| `GameContent.Of(built)` with no folders at all | **build error** CS7036, the required `folders` parameter - the `params` really is gone, so no caller can quietly drop back to the base game |
| the `Directory.Exists` guard in `ReadAModsPackFolder` | `Run_GivenAPackFolderThatIsNotThere_IsRefusedWithThatFolder_AndPlaysNothing` (exit 1 where 2 is wanted) and `Parse_GivenAPackFolderThatIsNotThere_IsRefused` |
| the lone-trailing-option guard in `Parse` | `Run_GivenTheModOptionWithNothingAfterIt_SaysItNeedsAValue_AndPlaysNothing` and `Parse_GivenAnOptionWithNoValue_SaysItNeedsOne` |
| `Mods.Add(value)` to `Mods.Insert(0, value)` | `Parse_GivenTwoModPackFolders_LoadsThemInTheOrderTheLineNamedThem` |

It also found all four `GameContent.Of` call sites name their folders (`samples/IdleGame.Soak/Program.cs:49`,
`tests/IdleGame.Soak.Tests/SoakAllocationTests.cs:34`, `SoakFailureBundleTests.cs:145`, the declaration itself)
and reproduced every line of T11's evidence table exactly from the Release binary, including the unmodded
hash `7eea608b0be75b26` this file recorded at line 1573 before T11 and the modded `f1d2460f2009b346`, with the
report's shape (`firstSeed/lastSeed/ticks/broke/seeds[...]`) identical in both. Round 1's complaint that T4's
decision record promised a module seam nothing fed is answered: the doc comment on `Program.Run`'s `modules`
parameter now says a command line names folders only and that the soak's own tests are that seam's caller.

**Fix 2 and status.md confirmed** by reading: the readme opens "It is four projects and four packs" with four
bullets matching the four project folders and four packs on disk, the subsystem table that the *Done when* item
is about still passes its tests, and `status.md` holds exactly the three owner lines with no path, identifier,
id or test jargon in them.

### Round 2's own notes, all non-blocking, all follow-ups

None is reached by this goal's own use, so none earns a task. They join the list as 23 to 25.

23. The readme's "four projects" prose sentence is guarded by no test - the parts *table* is - so a fifth
    project would leave the count stale again, which is how round 1 found it wrong.
24. Soaking a mod pack that depends on a pack the headless soak does not load fails clearly but by a message a
    modder has to decode (`missing-dependency: pack 'idle.mod.screens' depends on pack 'idle.screens', which is
    not among the packs being loaded`, exit 1). Correct engine behaviour - a soak draws nothing, so it loads no
    screens pack - and the two-folder path itself works for two simulation packs.
25. `Parse_GivenTwoModPackFolders_LoadsThemInTheOrderTheLineNamedThem` tests the reader only; no test plays two
    loadable packs end to end, so the second folder's *load* order is unproven past the parse.

Its probes that held, for the record: the same `--mod` folder twice, and the game's own pack passed as a mod,
are both refused as a duplicate pack id with exit 1 and a clean message; a code-carrying mod with no pack
folder is refused as a folder that is not there with exit 2, which is the documented boundary; `--mod` with
`--reports` writes the report in the named folder; `--mod` pointing at a file is caught by the same guard; and
the `Mods` default never leaks a default array.

### The full gate, re-run as round 1 asked

`pwsh -NoProfile -File scripts/check.ps1 -Full` on this branch at `c5a7744c`: **GREEN in 1,039.3s.** The test
that came back red in round 1's pass - `EveryPageOfTheGuide_FollowedInOrderFromAnEmptyFolder_BuildsAndPlaysTheGameItDescribes`,
through the starter template's own allocation test - **passed here**, which supports round 1's reading that it
was machine load against the template's thin 50-tick warm-up and not this goal. The follow-up against the
engine stands. The check's "Notes for review" lists the same seven files and no new one; all seven are reasoned
in this file (lines 431 and 582, and the T5 and T8 entries).

### No disagreement

Round 2 raised nothing to disagree with. Round 1's one blocking finding was agreed and taken as T11; its
follow-ups 14 to 21 are recorded above and carried to the summary.
