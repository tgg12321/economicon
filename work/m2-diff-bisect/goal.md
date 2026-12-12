# Finding where two runs split: `econ diff` per store, entity and field, `econ bisect` from two run folders, the desync demo module and its three scenario files

- **Status:** approved
- **Size:** feature
- **Created:** 2026-12-12, drafted by Claude under the owner's approval of 2026-12-12 (he reviews decisions after the fact), from the approved epic's Breakdown (child 10). The epic names no choice for this child for the owner in advance, and no choice here clears the owner's bar (workflow doc, *Stop for the owner*), so *Owner decides* holds the guardrails only
- **Parent:** m2-commands-persistence
- **Repo:** economicon

## For the owner
**Name:** Finding where two runs split
**Summary:** When two runs that should match stop matching, one command finds the exact moment and the part of the world where they split. Another lists exactly which values differ between two saved worlds, a page at a time. A demo with a planted difference shows both working.
**You'll get:**
- One command naming the moment and place two runs split
- A list of exactly what differs between two saved worlds
- A demo with a planted difference you can run yourself
- Mods' data named in both, like the engine's own

## Why
Design §6 promises that a desync is found automatically: bisect compares checkpoint hashes to find the first
differing tick and store, and diff names what differs per store, entity and field with the store named by
`pack:name`. Design §9 gives `econ diff <a> <b>` and `econ bisect <runA> <runB>`. The epic's **Desync found
automatically** item asks for both on three shipped scenario files of a desync demo, with "given nothing else"
and a no-divergence case, all through the binary's entry point. Its **Mods** item asks that TestMod's stores
appear in diffs by `pack:name`.

Today `report.json` holds each run's hash trail (`m2-run-reports`) and `m2-snapshots` reads snapshots back with
every store's hash, but nothing compares two worlds or two runs. `m2-replays` (in progress) adds a replay to
every run folder and a public replay call that can stop after a given tick and hash every store every tick:
bisect re-simulates with it.

## Done when
Items and clauses marked **[waits]** need work that is not on `main` when this goal starts. Their tasks are
planned after every task not marked [waits] (see *Approach*, step 0, for the blocking rule). Everything else
this goal uses is on `main`: all of M1 (with `core-load`), `m2-binary-format`, `m2-commands-events`,
`m2-run-reports`, `m2-play-sessions` and `m2-snapshots`.
- [ ] **`econ diff`.** `econ diff <snapshotA> <snapshotB>` and a public call behind it compare two worlds
      snapshotted from the same modules, matching stores by `pack:name` through each snapshot's ID table.
      - **What it lists.** Each difference names the store by `pack:name`, the row or the entity, the field, and
        both values, printed the way the scenario report prints values. A store present in only one snapshot
        is listed as such. Equal snapshots list nothing and exit 0.
      - **Bounded.** The listing has a default page size passed in, a limit, the total and a way to ask for the
        next page; a test pages through a diff larger than one page.
      - **Exact.** Tests on small worlds change one table-store field, one entity component field, and add and
        remove an entity, and each diff lists exactly that change and nothing else.
      - `--json`, its exit codes and a test for every code it can give; listed in `econ help --json`. An
        unreadable snapshot is refused with `m2-snapshots`' bounded reader's error, naming where.
- [ ] **The desync demo.** A synthetic engine module in the binary's catalog, like `core-load`, with a table store
      and entities with a component, and one setting with three values: off; change one value in the table
      store at tick 537; change one entity component's value at tick 537. The repo ships three scenario files
      that differ only in that setting, with checkpoints every 100 ticks, so the change is not on a checkpoint.
      Each runs with `econ run` and exits 0. A test checks the three files differ only in that setting.
- [ ] **[waits: `m2-replays`] `econ bisect`.** `econ bisect <runA> <runB>` and a public call behind it, given two
      run folders (or two replay files) and nothing else:
      - **Compares the checkpoint trails** to find the first checkpoint that differs;
      - **re-simulates each run once**, through `m2-replays`' public replay call, from its start to no later
        than the end of that checkpoint interval, with every store hashed every tick, to find the first
        differing tick and the stores that differ there;
      - **diffs the two worlds at that tick** to name the entity and field;
      - reports, with `--json`: the first differing tick, the stores by `pack:name`, the entity and field when a
        component differs, the checkpoint interval it searched, and the number of ticks each run was
        re-simulated.
      - **The desync demo.** After `econ run` of the "off" file and of each other file, `econ bisect` of the two
        run folders reports tick 537 and the store, and for the component file the entity too.
      - **No divergence.** Two runs that do not differ report no divergence and exit 0. A divergence found exits
        with one documented code, and every code the verb can give has a test.
      - **Edges.** A divergence before the first checkpoint, one on a checkpoint tick, and one after the last
        checkpoint (seen only in the final hash) are each found, one test each. Two runs that cannot be
        compared (different checkpoint intervals, a replay refused by `m2-replays`' refusals) are refused
        naming why.
      - **Snapshots at the split.** Bisect can write the two worlds' snapshots at the first differing tick
        (an option; its name is the agents'), so they can be diffed with `econ diff`.
- [ ] **[waits: `m2-replays`] The whole demo through the binary's entry point.** One test runs, through the same
      entry point and module catalog as the `econ` binary: the three desync files; bisect of "off" against
      each other file (tick 537, the store, the entity for the component case); `econ diff` of the two
      snapshots at tick 537, listing exactly the changed field with the store named by `pack:name`; and
      bisect of two runs of the "off" file, reporting no divergence and exiting 0.
- [ ] **[waits: `m2-replays`] The bisect count.** For two 10,000-tick `core-load` runs with checkpoints every
      100 ticks that diverge at tick D, bisect re-simulates each run at most once and at most to D + 100 ticks,
      with no other re-simulation. The count is the same on every machine, so a test proves it from bisect's
      reported counts for D = 1, 99, 100, 101, 5,037 and 9,999 (slow tier), and a fast test proves it on a
      shorter run.
- [ ] **The diff budget.** `econ bench` has the diff scenario in *Performance*. On the owner's PC in Release it
      exits 0 within budget, with a newly committed baseline for that PC; the numbers are in progress.md. The
      scenario joins the nightly CI benchmark job.
- [ ] **A mod can use it.** Tests run in-process with TestMod in the module catalog, through the public API alone,
      and show:
      - a diff of two TestMod worlds that differ in one field of a TestMod store names it by its `pack:name`,
        row or entity and field;
      - [waits: `m2-replays`] bisect of two TestMod runs, one changed at a tick by a test-only module, reports
        that tick and the TestMod store.

      No engine file names TestMod (`git grep` in the summary).
- [ ] **Gates.** `pwsh scripts/check.ps1 -Full` is green here. It is green in `../tradegame-game` built against
      this worktree, with no file in that repo changed. CI on the goal branch is green: the three OS jobs, the
      NativeAOT job and the hash comparison job.

## Scope
**In:**
- The diff call and `econ diff`, bounded, with `--json` and exit codes.
- The desync demo module in the binary's catalog and its three scenario files.
- The bisect call and `econ bisect` [waits: `m2-replays`], with the snapshots at the split.
- The bisect count tests and the diff bench scenario, its baseline and its place in the nightly job.
- TestMod's stores in diffs and in bisect.
- Decision records for every choice under *Agents decide*.

**Out:**
- Replays, the public replay call and its refusals (`m2-replays`). This goal uses them as defined.
- Snapshots kept inside replays or during runs; bisect re-simulates (epic *Decisions* and *Rejected*).
- Bisect across machines or binaries for worlds with tier A systems. It works only on the same machine and
  binary, so M2's proof does not cover tier A (epic *Decisions*).
- Bisect of several peers' hashes (`m2-multi-peer-checks` names the tick and store itself).
- Diff of a saved world against a loaded one after pack changes (M3).
- State queries and `econ inspect` (`m2-queries-watches`).
- Any change to `tradegame-game`.

## Decisions already made
- **Bisect** (epic *Decisions*): compare the two checkpoint trails, then re-simulate each run once from its start
  to the end of the first differing checkpoint interval with every store hashed every tick, then diff the two
  worlds at the first differing tick to name the entity and field. Bisect time grows with the tick of failure;
  that is accepted.
- **Replays keep no snapshots besides the initial one** (epic).
- **Diff** (design §6): per store, entity and field, with the store named by `pack:name`.
- **Every output that lists things has a default limit, a total and a way to page** (design §9, epic).
- **The desync demo is a synthetic engine module in the binary's catalog** (epic): every check the owner runs by
  hand uses only the binary's catalog; every TestMod proof runs in-process.
- **CLI** (design §9): every verb has `--json` and exit codes 0 (ok), 1 (assertion or check failure), 2 (usage
  error), 3 (engine error). Two runs that do not differ exit 0 (epic).
- **Untrusted input:** snapshots and replays are read through their bounded readers (design §8).
- **Tiers and the dependency rule:** Core → Content → Sim → Persistence → Net → Session (design §3); code goes
  only into projects the diagram names.
- **No static mutable state** (design §5).
- **Engine numbers a game or mod would tune** (checkpoint interval, the default page size) are passed in (epic
  *Moddability*).
- **No new package.**
- **Performance is measured on the owner's PC** in Release by `econ bench`; M2's bench scenarios join the nightly
  CI benchmark job.
- **Implementation choices are researched** (workflow doc, *Decide with evidence*).

## Approach
0. **Blocking rule.**
   - The epic lets this child start diff once `m2-snapshots` is on `main` (it is); its bisect tasks wait on
     `m2-replays` (epic, *Parallel lanes*).
   - A bisect task needs the replay in every run folder and the public replay call. If `m2-replays` is not on
     `main`, the task is blocked "waits on `m2-replays` reaching main". It then merges `origin/main` and uses
     the replay call's public shape as `m2-replays`' progress.md records it.
   - A blocked task is not an owner question; the orchestrating session restarts the autopilot when the work
     lands. Waiting work is planned after every task that needs nothing new.
1. **Diff**: a short research spike (how established tools compare structured state and report it bounded),
   then the decision record, the call and its exactness tests.
2. **`econ diff`**: `--json`, paging, exit codes.
3. **The desync demo** module and its three scenario files.
4. **The diff budget** in `econ bench`, its baseline and the nightly job; TestMod in diffs.
5. **[waits] Bisect**: trails, the single re-simulation (both runs stepped together, stopping at the first tick
   whose store hashes differ, so the worlds are already at that tick to diff), the report, the edges, the
   snapshots at the split.
6. **[waits] The end-to-end desync test** through the binary's entry point.
7. **[waits] The bisect count tests**; TestMod in bisect.

About 8 tasks.

**Rejected:**
- **Re-simulating to the end of the interval, then again to the first differing tick.** That is a second
  re-simulation, which the count forbids.
- **Bisecting by halving with repeated re-simulations.** More re-simulation than the epic's one per run.
- **Keeping snapshots at checkpoints to start re-simulation nearer the split.** The epic rejects snapshots in
  replays.

## Performance
Measured on the owner's PC by `econ bench`, Release build, and by tests for the count.

| Child | Scenario | Budget | Where the number comes from |
|-------|----------|--------|-----------------------------|
| 10 `m2-diff-bisect` | `bisect` of two 10,000-tick `core-load` runs, checkpoints every 100 ticks, divergence at any tick D | re-simulates each run at most once and at most to D + 100 ticks (a count, the same on every machine), no other re-simulation; `diff` of two `autosave-load` snapshots ≤ 10 s | provisional (epic *Performance*) |

**How it is measured.**
- **The bisect count** is not a time: bisect reports how many ticks it re-simulated for each run and how many
  re-simulations it started, and the tests in *Done when* check both. Bisect's wall time is reported beside
  them, with no budget (bisect time grows with the tick of failure; epic *Decisions*).
- **Diff.** `econ bench` writes two `autosave-load` snapshots (about 36 MB each, with its 1,000,000-row grid
  store) that differ in a few fields, then times the diff call from the two files on disk to the finished first
  page of JSON and its total: reading, checking and decompressing both count. The time is ≤ 10 s.

**Provisional budgets** follow the epic's rule:
- measure early (the diff budget follows the first working diff);
- a budget that is met stands;
- agents may tighten one, never loosen it;
- one that cannot be met is parked as a question with the measurements, and tasks that do not depend on it go
  on.

Speed measured while other lanes run is judged as measured: a pass stands; a miss is re-measured once the PC is
quieter before it counts.

**Developer loop.** No new limit. Each fast test stays within the gate's 3 s; the 10,000-tick bisect counts and
full-size diffs go in the slow tier. The summary states the full gate's time before and after.

## Moddability
No packs until M3 and no mod loader until M6. A mod is a C# assembly on the public API, put in the module
catalog by a test and run in-process; `testmods/TestMod` plays that part. What it reaches:
- **Diff and bisect** reach a mod's stores and entities by `pack:name`, with no registration beyond the store
  itself (epic *Moddability*).
- **The diff and bisect calls** are public, so a game or a mod's tooling compares worlds and runs through the
  same API `econ` uses.
- The default page size and the checkpoint interval are passed in, never constants.
- No hooks, callbacks or options are added for modders.

Proof: the *Done when* item "A mod can use it".

## Visibility
- `econ diff --json` lists each difference with store by `pack:name`, row or entity, field and both values,
  with the total and the next page.
- `econ bisect --json` reports the first differing tick, the stores, the entity and field, the interval
  searched, the ticks re-simulated per run, the time taken, and the snapshots it wrote.
- `econ help --json` lists `diff` and `bisect` with their options and exit codes.
- `econ bench --json` reports the diff time.
- Every refusal (an unreadable snapshot, runs that cannot be compared) names what and why.

Agents run the desync demo, `econ bisect` and `econ diff` from the command line and quote the JSON in progress.md,
not only the tests.

## Agents decide / owner decides
**Agents decide (record the choice in progress.md):**
- how bisect steps the two re-simulations (together or one after the other), within "at most once each, to no
  later than the end of the interval";
- the exit code for a divergence found and for a diff that lists differences, from design §9's set, documented
  in `econ help --json`;
- the desync demo's store, entity and run length, and whether the tick 537 is itself a setting;
- where bisect writes its snapshots and report, and the option's name;
- diff's default page size, row order, and how values and missing stores are printed;
- whether diff walks only stores whose hashes differ;
- CLI option names, `--json` field names, internal naming and file layout.

**Owner decides (park in questions.md):**
- loosening any budget, provisional or not;
- re-recording an existing baseline;
- any package;
- anything that weakens a check;
- any departure from the design (for example keeping snapshots in replays), including a project the design §3
  diagram does not have.

## Owner files this goal may change
These are marked open in `quality/protected-paths.txt`. Each change is as narrow as the work needs, with a
one-line reason in progress.md.
- `src/**/PublicAPI.*.txt`: declare the diff and bisect calls and the desync demo module where it is public.
- `benchmarks/baselines.jsonl`: the first baseline of the diff scenario for the owner's PC only. Re-recording any
  existing baseline is the owner's.
- `.verified.*` golden files for `econ diff --json`, `econ bisect --json` and the `econ help --json` listing.
- `.github/workflows/nightly.yml`: the diff scenario in the nightly job. No existing step is removed or allowed
  to fail.

## Dependencies and blocked work
- **On `main` now:** all of M1 (with `core-load`), `m2-binary-format`, `m2-commands-events`, `m2-run-reports`
  (run folders, `report.json` with its hash trail, the verb dispatch), `m2-play-sessions` and `m2-snapshots`
  (the snapshot, its read-back form with every store's hash, the ID table, `autosave-load`).
- **Not on `main`:** `m2-replays` (branch `goal/m2-replays`: the replay in every run folder and the public replay
  call that stops after a tick and hashes every store every tick), for the bisect tasks only. Those tasks are
  blocked "waits on `m2-replays` reaching main".
- **Waiting on this goal:**
  - `m2-tooling-acceptance` (step 3 of the epic's owner check runs the desync files and bisect);
  - M3's checks that diff a saved snapshot against a loaded world by `pack:name`.

## Risks and unknowns
- **Stepping two replays together.** The count requires stopping at the first differing tick within a single
  re-simulation. If `m2-replays`' public call can only run to a tick given in advance, bisect needs it to step
  or to call back each tick; that is a small extension to its public API, made here with a reason, not a second
  re-simulation.
- **The diff budget.** Two 36 MB snapshots read, decompressed and compared within 10 s; comparing only stores
  whose hashes differ may make it easy. The numbers say.
- **Exactness of the demo.** The desync change must touch one value and nothing that depends on it in the same
  tick, or the diff lists more than "exactly the changed field". The module is built so nothing reads the
  changed value; a test checks the diff lists one field.
- **Tick numbering.** "Reports tick 537" must mean the tick whose systems made the change; the report states
  which convention it uses, and the test pins it.
- **Inputs still landing.** `m2-replays` is not on `main`; use its shapes only after it merges and follow the
  blocking rule in *Approach*, step 0.
- **Context size.** Plan diff, the demo, bisect, the end-to-end test and the counts as separate tasks.

## How the owner will check it
1. `pwsh scripts/check.ps1 -Full`: green.
2. `dotnet run --project src/Economicon.Cli -- run scenarios/<the desync "off" file, named in the summary> --json`
   and `-- run scenarios/<the desync "table store" file> --json`: exit code 0 each.
3. `dotnet run --project src/Economicon.Cli -- bisect runs/<off id> runs/<table store id> --json`: prints tick
   537 and the store; then `-- bisect runs/<off id> runs/<another off id> --json` after a second run of the
   "off" file: no divergence, exit code 0.
4. `dotnet run --project src/Economicon.Cli -- diff <the two snapshots bisect wrote> --json`: lists exactly the
   changed field, with the store's name.
5. `dotnet run -c Release --project src/Economicon.Cli -- bench <the suite named in the summary> --json`: exit
   code 0, with the diff scenario (10 s or under) and its baseline.
6. GitHub Actions on the goal branch: the three OS jobs, the NativeAOT job and the hash comparison, all green.
