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
