# Finding where two runs split

## For the owner
**What changed for you:**
- One command names when and where two runs stopped matching
- Another lists exactly what differs between two saved worlds, a page at a time
- A demo with a planted difference you can run yourself, start to finish

**Before you merge:**
- The Mac check never ran: its machine dropped the job twice. Re-run it on the pull request.

## Details

### What was built

`econ diff <a> <b>` compares two snapshots taken from the same modules, matching stores by `pack:name`
through each snapshot's ID table, and lists every difference by store, row or entity, field and both values.
A store present in only one snapshot is listed as such. The listing pages (default 20, a total, a `next`
index), has `--json`, and exits 0 when the snapshots are equal, 1 when they differ, 2 on a usage error and
3 on an engine error. The public call behind it is `SavedWorldStateDiff.Between` (two saved worlds or two
files) over `WorldStateDiff.Between` in the Sim tier.

`econ bisect <runA> <runB>` compares the two run folders' checkpoint hash trails, then re-simulates each run
once from its start to the end of the first differing checkpoint interval with every store hashed every tick,
and reports the first differing tick, the stores that differ there, the entity and field, the checkpoint
interval the trails narrowed it to, how many re-simulations it ran and how long it took. `--snapshots <dir>`
writes both worlds at the splitting tick as two save files that `econ diff` and `econ inspect` read like any
other save. Where the two trails have different lengths, the search is bounded at the last tick both runs
hashed and the report says so. The public call is `RunDivergence.Between`; a comparison that cannot be made
raises `RunsCannotBeComparedException`.

The desync demo is a synthetic engine module (`engine:desync-ledger`, `engine:desync-stock`) in the binary's
own catalog, with three shipped scenario files: one unplanted, one that moves a table field after tick 536
and one that moves a component field after tick 536. TestMod's stores appear in both verbs by `pack:name`.
`engine:snapshot-diff` is a bench scenario with a baseline, in the nightly suite.

### How to see it working

```
dotnet run --project src/Economicon.Cli -- run <scenario> --threads 1
dotnet run --project src/Economicon.Cli -- bisect <runA> <runB> --json --threads 1 --snapshots <dir>
dotnet run --project src/Economicon.Cli -- diff <the two snapshot files bisect wrote> --json
dotnet run --project src/Economicon.Cli -- help --json
```

Through the binary, the table plant exits 1 with "The two runs first part ways at tick 537, inside the
interval from 501 to 599 that 7 checkpoints every 100 ticks pointed at.", "Stores that differ there:
engine:desync-ledger" and the two snapshot paths; the component plant names `engine:desync-stock` and entity
`2#1`; two runs of the unplanted file print "The two runs do not part ways" and exit 0; the diff of the two
snapshots exits 1 with one difference,
`{"store":"engine:desync-ledger","row":2,"field":0,"first":1614,"second":1615}`.

### Adversarial review

Round 1 (commit b7798e43) returned FIX FIRST with three findings, which became tasks T9 (bound a comparison
of two runs whose trails do not line up over their shared range), T10 (report what a bisect took) and T11
(the guard that keeps a diff from dropping a store it cannot name). Round 2 (commit 71c59b18) returned
**SHIP** with no findings: it confirmed each of the three fixes by reverting it in its own worktree and
seeing exactly the expected tests fail, re-ran round 1's own CLI probe (now exits 1 at tick 150 naming
`engine:desync-ledger` in both argument orders), and checked the whole diff since round 1 for a weakened
check and found none. No disagreements were recorded in either round.

### Assumptions (reversible; questions.md has each in full)

- A1: a diff that lists differences and a bisect that finds a divergence both exit 1, the design doc's
  check-failure code, not a code of their own.
- A2: the diff lists twenty differences a page by default, the same limits the state query already uses.
- A3: the demo is told what to plant by an order in the scenario file, not by an engine setting or a tunable.
- A4: an added or removed entity is named once per store that differs over it, so one added entity carrying
  one component shows as two lines.
- A5: the search starts at each run's first tick, not at the checkpoint before the break, so the reported
  tick is the true first differing tick and a healed difference is still found.
- A6: both worlds at the splitting tick are written where you point, as two save files, through an optional
  callback on the public call.
- A7: the re-simulation count is a number the comparison counts (0 where the trails agree, 2 where they part
  ways), not a fixed 2.

### Decisions (progress.md has each with its evidence)

- T1: how two snapshots are compared - per store, by kind, over the ID tables rather than over bytes.
- T3: where the demo's one setting with three values is carried - a scenario command, not engine settings or
  a tunable.
- T4: what figure the diff budget holds - the worst comparison measured, with the budget at 1 s.
- T4: where the bench scenario sits in the suite.
- T5: how the two re-simulations are stepped - tick by tick with every store hashed, both worlds together.
- T7: one test for the whole demo chain rather than four, and the diff page asserted against bisect's own
  report rather than a second golden.
- T8: how large the `core-load` world in the count tests is.
- T9: compare to the last tick both runs hashed and report it as the bound, rather than refuse the
  comparison.
- The merge of `main` into this branch: five conflicts resolved as what both sides added; `main`'s
  file-format list kept and this branch's deleted, with the list moved to its own partial to stay inside the
  per-file line limit.

### Notes for review (not failures), with their reasons

- `src/Economicon.Sim/PublicAPI.Unshipped.txt`: declares the diff's Sim surface (`StateDifference`,
  `StateDifferenceSide`, `StateDifferences`, `WorldStateDiff`, `StateDifference.TextOf`) and the demo module,
  which the acceptance asks to be in the engine's catalog.
- `src/Economicon.Persistence/PublicAPI.Unshipped.txt`: declares `SavedWorldStateDiff.Between` (both
  overloads), the `RunDivergence` surface with `ReSimulations` and `atTheSplit`, and
  `RunsCannotBeComparedException`, the public calls the goal's acceptance asks for.
- `tests/Economicon.Cli.Tests/DiffJson.verified.txt`: new, the golden pinning `econ diff --json`, which the
  acceptance asks for. Checked by hand against the received file.
- `tests/Economicon.Cli.Tests/BisectJson.verified.txt`: new, then re-recorded twice for `"snapshots":null` and
  the `reSimulations` field, both of which the goal asks the report to carry. Each change checked by hand
  against the CLI output quoted in progress.md.
- `benchmarks/baselines.jsonl` gained one line: the first baseline of `engine:snapshot-diff` on this PC, which
  the acceptance asks for. Nothing existing was re-recorded.
- The pinned scenario lists in `EngineSuiteTests.cs` and `EngineSuiteRegistrationTests.cs` gained
  `engine:snapshot-diff`: the suite genuinely has a new scenario, and it genuinely may allocate.
Those are the four the full gate lists at the branch head. Three more appeared briefly while `main` was being
merged in (`Economicon.Session`'s declared API, the `Save.Bytes` golden and a renamed save-progress test); they
belong to `main`, not to this work, and the list no longer shows them now the merge is in.

### Parked questions

None. Every `A` entry above was decided in-session; no `Q` entry is waiting.

### Follow-ups (not tasks)

- `econ diff --max-bytes 2147483647` dies with an unhandled `ArgumentOutOfRangeException`; `econ inspect` on
  `main` does the same from the same bound, so it is pre-existing and wider than this goal.
- A missing input file exits 3 from `diff` and 2 from `bisect`; both are documented, but the asymmetry is a
  trip hazard for a script driving both.
- `econ bisect --snapshots <dir>` creates the folder before reading the replays, so a refused bisect leaves an
  empty folder.
- `econ bisect "" <run>` throws an unhandled `ArgumentException` instead of the usage error, and an I/O failure
  part way through writing a snapshot is unhandled.
- A divergence living only in entity-id reuse counters reports the store with `differences.total: 0` from the
  live-world path; the tick and store are right either way.
- `WorldStateDiff.Between` handles exactly the three store kinds the repo has and does nothing for a fourth;
  `SavedWorldStateDiff.Walk` pairs stores by ordinal ID, which M3's renamed stores will need to revisit; and
  `RunDivergence.Between` is hard-wired to two replays, so an N-peer check is a new call.
- The time a bisect reports is not guarded by a test that fails when it is dropped: the new test asserts only
  that it is not negative and the golden pins 0 on a standing clock. The live path is observably right (56 to
  61 ms through the CLI).
- A one-tick run bisected against a 600-tick one reports an empty interval (`from 1, to 0`) though the answer
  is right. Cosmetic.
- `TheTrailsRunOutAt` assumes a recording hashes its own last tick (`econ run` always does). A recorder that
  stopped without one would bound the search at the last checkpoint - narrower and safe, but it would miss a
  divergence after it.
- `DiffOptions` and `InspectOptions` parse the same five options separately; worth one parser if a third verb
  needs them.
- `engine:core-load-invariants` fails its "at most 10 % over `core-load-debug-run`" check on a busy PC
  (pre-existing, unrelated to this goal).

### The checks

- `pwsh -NoProfile -File scripts/check.ps1 -Full` at the merge commit: GREEN in 794.2s (build 37.8s, tests
  (all) 753.3s, guard scan 3.1s). The fast gate at the same commit: GREEN in 45.5s.
- The game repo's gate, built against this worktree with no file in that repo changed: GREEN in 10.6s.
- CI on the branch head (run 49825480791 at `9c37e012`, and the same picture one commit earlier in run
  49815270140): the Linux check, the Windows check, the NativeAOT job and all three multi-peer jobs green,
  including multi-peer on macOS. The macOS **check** job was cancelled twice, about fifteen minutes in, with
  no step and no log on either run, which is the hosted runner queue dropping it rather than a test failing;
  the same job takes 35 minutes and passes on `main` this morning. Its hash trail therefore never reached
  `compare-trails`, which failed only on "Expected 4 trail files, 3 arrived"; the three that arrived (Linux,
  Linux NativeAOT, Windows) are byte for byte the same. `gh run rerun` is outside the set an agent may run, so
  this needs one re-run by hand on the pull request, whose own run is a fresh attempt at the same job.

Eleven tasks, all passing: `econ diff` and the call behind it, the desync demo module and its three scenario
files, the bench scenario and its baseline, `econ bisect` with its edges and the worlds at the split, the whole
demo through the binary, the re-simulation count, a mod's stores in both verbs, and round 1's three fixes.
