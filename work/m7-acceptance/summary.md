# Long runs and the full proof

## For the owner
**What changed for you:**
- Bots played 32 million steps with every rule on, no fault
- Every engine part is now shown to be used, and kept that way
- A plain list says what is ready and what is not

**Before you merge:**
- Two decisions are marked for you: the limit for time away, and an extra step taken
- A nightly run on the main line is red for two reasons older than this work

## Details

### What was built

Seven pieces of work, then four more the reviews and the measurements earned.

**The record (T1, T8).** `work/m7-acceptance/acceptance.md` answers every *Done when* item of the epic
`work/m7-sample-game/goal.md`: each with the test, report or command that proves it and the result of running
it, or `open` with the reason and what it waits on. Five of the seven epic rows are closed; two stay open (this
goal's own pull request, and design section 9's targets, which T9 and T10 measured and which this file carries
the numbers for). The record ends with six lines on what a game author still lacks. Eight tests
(`M7AcceptanceRecordTests`) hold it to reality: every row in the epic's order, every proof of a known kind,
every test method declared somewhere in `tests/`, every verb this `econ` has, every path in the repository,
every workflow job, and no row both claiming a result and being open.

**The subsystem table (T2).** `samples/IdleGame/README.md` names each engine subsystem of design section 3
against the file of the game, its packs or its mods that uses it, or the reason it is not used. Nine tests
(`IdleGamePartsTests`) fail when a public engine assembly is neither referenced by the sample nor excused in the
table, when the table names an assembly `src` no longer has, when a file it names does not exist, or when that
file's project does not actually reach the part the row claims.

**Four peers (T3).** `IdleGamePeers` runs four in-process peers of the idle game, each loading the packs for
itself and driven by one of the game's own bots through the player's commands alone. Over 1,000 ticks and 1,000
compared checkpoints all four end on one hash with no mismatch, and the same run with both example mods ends on
one hash that differs from the unmodded run's. A drift planted in one peer's store is caught and named with its
tick, peer and store, so the agreement is a result rather than a test that cannot fail.

**The soak (T4, T5, T11).** `samples/IdleGame.Soak` plays a named seed range for a named number of ticks with
every invariant checked every tick, reaching the engine only through its public API and allocating nothing per
tick. It reports per seed as JSON: the seed, bot, ticks played, restarts, commands refused, invariant checks,
peak coins and stock, and the final state hash. A seed that breaks a rule fails with the seed, tick and rule
named while every other seed of the range still runs. `.github/workflows/nightly.yml` runs it as four jobs of
four seeds, 1,000,000 ticks each; a test over the workflow fails when the jobs do not cover all sixteen seeds
exactly once. T11 added a repeatable `--mod <pack folder>`, so a mod's packs can be soaked the way the game's
own program already loads them.

**A useful failure (T6).** A planted break of one of the idle game's four invariants makes `econ run` fail at a
named tick and leave `failure.ebun` in the run folder with `report.json` naming the bundle and the rule, and one
command reproduces it. A test proves the shipped pack and an ordinary run of the game plant nothing. The soak's
own failure leaves the same bundle, so a red nightly seed hands back something that reproduces.

**Catching up and the frame (T7, T9, T10).** `econ bench idle` gained a catch-up scenario (a normal game eight
hours away, caught up through the game's own bounded slices) and a drawn scenario (`idle:game-frame`: the game's
real screens over 1,000 workshops at 2560x1440, through the public module and host API only, so a mod's or
another repo's screens reach it the same way).

### How to see it working

```
pwsh -NoProfile -File scripts/check.ps1 -Full

samples/IdleGame.Soak/bin/Release/net10.0/IdleGame.Soak.exe --seeds 0-3 --ticks 100000 --reports tmp/soak
samples/IdleGame.Soak/bin/Release/net10.0/IdleGame.Soak.exe --seeds 0 --ticks 500 --bots greedy --mod samples/IdleGameMod/pack

dotnet run --project src/Economicon.Cli -c Release -- bench idle --only idle:catch-up
dotnet run --project src/Economicon.Cli -c Release -- bench idle --only idle:game-frame
```

And the one command that reproduces a planted failure from its bundle: `econ replay` given the `failure.ebun`
the failed run left in its run folder, with `--pack samples/IdleGame/pack`. The exact line is in progress.md
under T6.

### The numbers measured on the quiet PC

| What | Result | Against |
|------|--------|---------|
| The million-tick soak, all 16 seeds, both bots | **73.9 s**, exit 0, `broke: 0`, 32,000,000 ticks and 32,000,000 invariant checks | passes |
| The large save, 100,000 workshops | inside its budget on all six passes, **0 bytes** on the tick thread and the workers, no hitch | design section 9 |
| Catching up eight hours away | judged median **1.2811 ms** a slice, 99th percentile 1.6387 ms, maximum 2.0525 ms, 0 bytes | 4.2x, 17x and 120x inside the budget A3 proposes |
| The whole eight-hour wait | **3.7 s** | 17.3 s allowed |
| The game's own frame at 2560x1440, 1,000 workshops | judged median **95.1 us**, 99th percentile **119.3 us**, worst of 10,240 frames **1.732 ms**, 0 hitches, **0 bytes** | 58x inside the 6.9 ms a frame has at 144 fps; 8x inside the 13.9 ms no frame may exceed |

The nightly soak was also proved on a `nightly-try/**` push: the green run 52019144445 (all four shards,
32,000,000 ticks) and the planted-break run 52018930854 (all four red within a minute, each naming seed, bot,
rule and tick).

### The review

**Round 1 (at `d2f3cc04`): FIX FIRST**, one blocking finding - the soak could only ever play the base game's
pack, with a pack-folder parameter no caller passed. Agreed and taken as **T11**, on the repository's ethos
that a feature a mod cannot reach is unfinished, even though no *Done when* item asked for it.

**Round 2 (at `c5a7744c`): SHIP**, no findings. Five reverting probes confirmed T11: reverting the folder
hand-off reddens the differing-hash test, removing the folders is now a build error rather than a quiet
regression (the `params` is gone and all four call sites name their folders), and both refusal guards and the
option's order each have a probe that goes red when reverted. It reproduced every line of T11's evidence from
the Release binary, including the unmodded hash `7eea608b0be75b26` recorded before T11, so the no-mod run is
the run it always was.

**No disagreements.** Nothing either round raised was rejected.

### Assumptions (questions.md), any of which you may reverse

- **A1 (T4):** "1,000,000 ticks over 16 seeds" taken as a million ticks *for each* seed, not a million shared.
  The weaker reading would be less per seed than the slow tests already play. Costs one number to change.
- **A2 (T2):** two subsystem tables held by one test - the sample's readme and the engine's own map page -
  rather than folding them into one, because they serve two readers. Costs a move of one table to change.
- **A3 (T7), `Owner review:`** - catching up on time away is limited per slice at 6 ms in the middle, 30 ms at
  the slow end and a quarter second at worst, which holds eight hours away under 17 seconds. Measured at 3.7
  seconds. Costs one line of three numbers to change.
- **A4 (T9), `Owner review:`** - one more step (T10) was added to build the thing that measures the game's own
  picture, rather than reporting the smoothness limit as never measured.

### Decision records (progress.md), one line each

- **T1:** a record of M7's own beside M3's, with their shared lookups moved into `AcceptanceRecord`.
- **T2:** a per-row *file* over a per-row assembly list, and a project's whole reference closure over its direct
  references for what "reaches" means.
- **T3:** bots play through a command sink rather than a world, a planted *command* over a planted module, and
  1,000 ticks over the 120 of the first draft, because at 120 the game had earned nothing.
- **T4:** the soak is a program of the sample's own, split by seed range on its command line, over a test
  fixture or an `econ` verb; measured at ~310,000 ticks a second, which makes a full nightly about 77 seconds of
  play. Plus: a seed *range* over a list, both bots by default, `Stream.Null` for the world's log, the *first*
  broken rule reported rather than all of them, and store-access checks left on.
- **T5:** four jobs of four seeds over sixteen or one, because the proof runs put a whole shard at 57 to 89
  seconds of which the build is most; and `--reports <folder>` over a shell redirect.
- **T6:** the break is reached by a planted command putting a coin *under* the floor; the soak gets its bundle
  by recording a replay only for the seed that fails; the bundle's hash trail carries the first broken row only.
- **T7:** a pass measures a *slice*, not a tick, because that is what a catch-up really runs and where a stop
  lands; the budget proposed from eight measured passes on the owner's PC.
- **T9:** the game's frame is measured from the drawn scenario in the `idle` bench suite rather than from the
  game's own program, because the bench verb is the one place in this repo that already measures a frame
  correctly.
- **T10:** a frame is said to have drawn the yard's own view, with frames whose views spread over two ticks
  counted in the report; and the game's own session over a bare one-player session, so the frames are a
  player's frames.
- **T11:** a missing pack folder is refused by the argument reader (exit 2, naming the folder) rather than by
  the loader (exit 1), and `--mod` is repeated per folder rather than comma-separated, because the game's own
  program already reads mods that way and a pack folder may hold a comma.

### Notes for review from the check (each already reasoned in progress.md)

- `.github/gate-cli.slnf`, `gate-rest.slnf`, `gate-values.slnf`, `macos-gate.slnf`: the four gate filters gained
  the soak's two new projects, so the gate builds and tests them (T4).
- `.github/workflows/nightly.yml`: the soak's four jobs, which T5's acceptance names as that task's file to
  change.
- `samples/IdleGame.Soak/PublicAPI.Shipped.txt`, `PublicAPI.Unshipped.txt`: the declared public API a new
  program in this repository must have, like every other program here.

Also changed with a reason: `benchmarks/baselines.jsonl` gained exactly two lines, the first baselines of
`idle:catch-up` (T9) and `idle:game-frame` (T10), each formed by `econ bench --record` from five quiet passes.
Nothing stored was re-recorded and no budget was loosened.

### Parked questions

None. No question is waiting on you to unblock work; the two `Owner review:` assumptions above are for you to
confirm or reverse at your leisure, not blockers.

### Follow-ups this goal found

Twenty-five, none of them a *Done when* item and none earning a task.

1. `compare-trails` can go red when the hosted queue cancels a sibling job; it could name the machine whose
   trail is missing instead of failing on a digest mismatch.
2. `AcceptanceRecordTests` keeps two gate tests the M7 record has no column for.
3. `samples/IdleGame/README.md` is linked from nowhere; the engine's map page would be the natural place.
4. Both random bots draw from their world's seed and tick, so peers 1 and 3 send identical commands; a bot keyed
   by player slot would give four different streams.
5. No `econ` verb drives a bot, so the four-peer run exists only as a test.
6. The greedy bot plays the same course on every seed (43,468 restarts, 217,331 peak stock everywhere); a bot
   drawing from its seed would spread that.
7. No `econ` verb drives the soak either; if a later goal wants the engine to soak any game, the seam is a bot
   the CLI can name.
8. The hosted runner warns `actions/checkout@v4` and `setup-dotnet@v4` onto Node 24; bumping both to `@v5` is a
   one-line change.
9. A red random-bot seed breaking at the end of a million ticks hands back about 38 MB, 56 per cent of the read
   limit; a soak past about two million ticks would need a thinner trail.
10. `econ replay` says the rule and tick in words but the module and source only in `--json`.
11. `CatchUp_OfEightHoursAwayInANormalGame_GivesTheSameHashAsPlayingThoseTicksLive` plays 1,152,000 checked
    ticks and is the longest test in `IdleGame.Tests`.
12. A slice's budget is in milliseconds and a tick's in microseconds, so two `econ bench idle` scenarios cannot
    be read against each other without dividing by 200.
13. **The nightly on `main` has two red jobs older than this goal and untouched by it:** `bench` fails one of 53
    scenarios (`engine:autosave-load`, median 5.9 to 6.0 ms against a 4.0 ms budget) on the hosted
    4-processor runner, and `presentation` fails two scenes on Windows and Linux because the hosted machines
    draw in software (run 51970097027). Neither is a `check` job, and both are judged on the owner's PC.
14. The soak always builds its worlds with one scheduler thread, so the nightly's 32,000,000 ticks never
    exercise the multi-worker path; the game's own eight-thread tests cover it. No decision record mentions it.
15. `IdleGameBenchTests` reads the scenarios positionally, so a fourth scenario means renumbering three tests.
16. A second drawn scene would copy most of `IdleGameFrameLoad.Setup.cs`, whose pack list is fixed, so a mod's
    screens cannot be measured through `econ bench idle --only idle:game-frame`.
17. `M7AcceptanceRecordTests.EpicKeys()` counts unticked boxes in the epic's goal.md, so ticking a box reddens
    the record test rather than closing a row.
18. `IdleGameParts.Names` matches a file to a part by a `using` prefix, so a `using` of a nested namespace
    satisfies the parent assembly's row.
19. `PackFolderOf` moved to a per-pack subfolder, leaving the old layout's files stranded in the parent folder
    on a machine that ran the previous bench.
20. The drawn scenario free-runs, so about 0.2 per cent of its frames pick up a new publication where a real
    144 fps game at 20 ticks a second would be about 14 per cent. The measured maximum is still 8x inside
    budget, so the conclusion stands.
21. `native-aot` publishes `src/Economicon.Cli` with a reference to `samples/IdleGame.Presentation` with
    ahead-of-time publishing on for the first time on this pull request. Build-time analysis is clean; a
    publish-time failure there would come back as a task.
22. A failure bundle written while playing a mod's pack names that pack in its fingerprint, but nothing on the
    replay side takes a pack folder, so such a bundle needs the mod installed where the game's loader finds it.
23. The readme's "four projects" prose sentence is guarded by no test (the parts table is), so a fifth project
    would leave the count stale again - which is how round 1 found it wrong.
24. Soaking a mod pack that depends on a pack the headless soak does not load fails clearly but by a message a
    modder has to decode. Correct engine behaviour; the two-folder path itself works for two simulation packs.
25. No test plays two loadable packs end to end, so the second folder's *load* order is unproven past the parse.

The round 1 full-gate pass also went red once on
`EveryPageOfTheGuide_FollowedInOrderFromAnEmptyFolder_BuildsAndPlaysTheGameItDescribes`, through the `econ new`
starter template's own allocation test, which warms up for 50 ticks where this goal's four-peer case needed
2,000 on a busy PC. It passed alone and passed in the green full gate below. Recorded as a follow-up against the
engine's starter template, not a task of this goal.

### `tradegame-game`

That repo's own `check.ps1 -Full` was run against this branch's engine, unchanged: **GREEN in 16.5s**, exit 0,
nothing in that repo changed and no commit made there. It really built this branch's engine (its
`Economicon.Core.dll` is byte for byte this worktree's). The diff supports it independently: this branch changes
nothing on either of the two seams that repo reaches the engine through.

### The check

`pwsh -NoProfile -File scripts/check.ps1 -Full` on `goal/m7-acceptance` at `c5a7744c`: **GREEN in 1,039.3s**
(build ok, every test including the slow tier ok, guard scan ok). The adversary's own fast gate in its worktree:
**GREEN in 219.4s**. This branch has no CI run of its own; a push to a branch without a pull request starts
nothing, and the pull request this summary opens runs the full check on all three systems before it may merge.
