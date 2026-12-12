# Exact replays of any run: the replay file every run writes, the per-store hash interval, `econ replay` and its refusals, and the native build replaying the regular build's runs

- **Status:** approved
- **Size:** feature
- **Created:** 2026-12-11, drafted by Claude under the owner's approval of 2026-12-11 (he reviews decisions after the fact), from the approved epic's Breakdown (child 9). The epic names no choice for this child for the owner in advance, and no choice here clears the owner's bar (workflow doc, *Stop for the owner*), so *Owner decides* holds the guardrails only
- **Parent:** m2-commands-persistence
- **Repo:** economicon

## For the owner
**Name:** Exact replays of any run
**Summary:** Every run leaves a recording that plays back to exactly the same result, on any number of cores and in the build games ship as. A recording made with another engine version or other mods is refused, saying what differs.
**You'll get:**
- Any run played back exactly, step for step
- A changed recording points to the first moment it went different
- Recordings from another version or other mods refused, saying why
- Mods' orders recorded and played back like the engine's own

## Why
Design §6 says a replay is an initial snapshot (or seed), plus the command log, plus periodic checkpoint hashes,
and that it is valid only on the engine version and module list that recorded it. Design §9 gives `econ replay
<replay>` to re-run one and verify its checkpoint hashes. The epic's **Record and replay** item asks for both
on every sample scenario, with 1 and 8 threads and with the native build replaying the regular build's runs.
Today every run already plays inside a one-player session and writes its commands to `commands.ecmd`
(`m2-play-sessions`), and `report.json` holds the hash trail (`m2-run-reports`), but nothing ties them into
one file that can be played back, nothing plays one back, and nothing refuses a recording made on something
else. `docs/formats/command-log-file.md` already names the shape: "a snapshot or a seed, plus this log, plus
the checkpoint hashes".

This child unblocks `m2-diff-bisect`'s bisect (which re-simulates each run from its start), and
`m2-invariants-bundles`' failure bundles (a bundle holds the run's replay, and its "snapshot before the
failure" is a re-simulation from the replay's start).

## Done when
Items and clauses marked **[waits]** need work that is not on `main` when this goal starts. Their tasks are
planned after every task not marked [waits] (see *Approach*, step 0, for the blocking rule). Everything else
this goal uses is on `main`: all of M1, `m2-binary-format`, `m2-commands-events`, `m2-run-reports`,
`m2-play-sessions` and `Economicon.Persistence` with the command log.
- [ ] **The per-store hash interval.** In debug runs (the epic's meaning: on in Debug builds and in every test
      run, off in `econ bench`'s Release runs, the same switch as M1's store access check) every store is
      hashed every tick. Otherwise each store is hashed every N ticks, N passed in by whoever builds the world,
      and a store may be given its own interval when it is registered (design §6, "each store has a hash
      interval"). A store not written since its last hash is still not rehashed (M1).
      - **Checkpoints agree.** The checkpoint ticks a replay compares are hashed in debug and release runs
        alike. A test shows a debug run and a release-style run of the same scenario give equal hashes at every
        checkpoint tick.
      - **A store with its own interval.** A test shows it is hashed at its own interval and that a change to it
        is caught at its next hash. What it contributes to the world's hash on ticks it is not hashed is the
        agents' call, recorded.
      - Tests for each, and for an interval under 1 refused at build naming the store.
- [ ] **The replay file.** A public call in `Economicon.Persistence` writes a replay of a world as it runs.
      - **What it holds:** the seed and the world inputs a run is built from (the scenario's settings that
        change state, and its scripted commands as the log records them), the engine version, the module list
        with versions, the command log and the checkpoint hashes. It replays with nothing but itself and a
        module catalog: no scenario file is needed.
      - **Its format.** It has a format version, its layout is documented in `docs/formats/` beside the command
        log's, and `econ help --json` lists it among the file formats with its version. Its byte form is frozen
        in a golden file. A later section can be added under the format-version rules (M3 adds the content
        fingerprint beside the engine version and module list), with a test that a reader of this version
        refuses an unknown later version naming both.
      - **Written by every run.** For every sample scenario, `econ run` writes a replay into its run folder.
        The writer is the same call for any world a run plays, so a swept world's replay is written the same
        way; whether `econ sweep` keeps one per world is the agents' call. A run that fails (a failed claim, or
        an engine error in a tick) still leaves its replay up to the failure.
      - **Recording costs nothing per tick.** After warm-up, recording a replay allocates exactly 0 bytes on
        the sim thread and the tick workers, checked with `Economicon.Testing`'s `Allocation.Measure`.
- [ ] **Reading is bounded.** Reading a replay is bounds-checked and size-limited under limits passed in
      (design §8: replays are untrusted input). A truncated replay, one with a corrupted section and one with
      bytes after its end are each refused with `ByteFormatException` naming where, one test each. A CsCheck
      fuzz run of random and mutated replays (at least 100,000 cases in the slow tier, a sample in the fast
      tier) raises only that exception and never hangs.
- [ ] **`econ replay` and the public replay call.** `econ replay <replay>` rebuilds the world from the replay
      through the one entry point that takes a module catalog, feeds it the logged commands, and checks every
      checkpoint hash.
      - **Equal.** On the replay of every sample scenario it exits 0 with every checkpoint hash equal and the
        same final hash trail. This holds when the replay runs with a different worker-thread count than the
        recording, 1 and 8, in both directions.
      - **Different.** A replay with one command changed exits 1 and names the first checkpoint tick that
        differs, with both hashes.
      - **Engine error.** An engine error while replaying exits 3, naming the tick and the system.
      - **Visible.** `--json` gives the result: the replay's engine version, modules, seed, ticks, checkpoints
        compared, the first differing tick if any, and the time taken. A test covers every exit code the verb
        can give.
      - **For bisect and bundles.** The public replay call, used in-process, can stop after a given tick and
        hand back the world, and can hash every store every tick on the way. progress.md records its public
        shape as built, so `m2-diff-bisect` and `m2-invariants-bundles` use it as defined.
- [ ] **Refused when recorded on something else.** A replay recorded by a different engine version, a different
      module list (a module missing, an extra module, or a module at another version) or naming a module the
      catalog lacks is refused before any tick, with one documented non-zero exit code and a message naming
      what differs with both values. The same refusal comes from `econ replay` (message and `--json`) and from
      the public replay call. One test each. The regular and native builds of one commit count as the same
      engine version.
- [ ] **[waits] A replay that starts from a snapshot.** Needs `m2-snapshots` on `main`. A replay whose start is a
      snapshot rather than a seed: a world snapshotted at tick 300 and recorded to tick 600 replays from that
      snapshot to equal checkpoints, with 1 and 8 threads. A replay whose snapshot does not restore into the
      world its modules build is refused the way `m2-snapshots` refuses it.
- [ ] **The native build replays the regular build's runs.** CI's NativeAOT job runs every shipped sample
      scenario with the regular build, then replays each recording with the native build, and the replay
      exits 0. The job fails if a replay is missing or exits non-zero.
- [ ] **The replay budget.** `econ bench` has the replay scenario in *Performance*. On the owner's PC in Release
      it exits 0 within budget, with a newly committed baseline for that PC; the numbers are in progress.md. The
      scenario joins the nightly CI benchmark job.
- [ ] **A mod can use it.** Tests run in-process with TestMod in the module catalog, through the public API
      alone, and show:
      - TestMod's scenario is recorded and replayed to equal checkpoints, with 1 and 8 threads;
      - its command whose validation rejects one case is recorded, replayed and rejected the same way every
        time, with the rejection event in the report of both the run and the replay;
      - a replay recorded with TestMod is refused when TestMod is missing from the catalog, or present at
        another version, naming TestMod and its version.

      No engine file names TestMod (`git grep` in the summary).
- [ ] **Gates.** `pwsh scripts/check.ps1 -Full` is green here. It is green in `../tradegame-game` built against
      this worktree, with no file in that repo changed. CI on the goal branch is green: the three OS jobs, the
      NativeAOT job (with the replay check above) and the hash comparison job.

## Scope
**In:**
- The per-store hash interval: every tick in debug runs, every N ticks otherwise, N passed in.
- In `Economicon.Persistence`: the replay file's writer and its bounded, fuzzed reader; the public replay call;
  the refusals.
- The replay format's documentation, golden file and listing in `econ help --json`.
- `econ run` writing a replay into every run folder; the `econ replay` verb with `--json` and its exit codes.
- Replays that start from a snapshot [waits: `m2-snapshots`].
- The NativeAOT CI replay check.
- The replay bench scenario, its baseline and its place in the nightly job.
- TestMod's command recorded and replayed.
- Decision records for every choice under *Agents decide*.

**Out:**
- Snapshots kept at checkpoints inside a replay, incremental snapshots and rolling snapshots kept during runs.
  A replay keeps no snapshot besides its start; bisect and bundles re-simulate (epic *Out* and *Decisions*).
- `econ diff` and `econ bisect` (`m2-diff-bisect`).
- Failure bundles and `econ replay <bundle>` (`m2-invariants-bundles`). This goal gives them the replay and the
  public call they build on.
- The save file (`m2-saves`); snapshots themselves (`m2-snapshots`).
- A tunable set over the control API and replayed (`m2-control-api`). Setting a tunable is a command, so it is
  recorded like any other.
- Replays as several peers (`m2-multi-peer-checks`).
- The content fingerprint in the replay and refusal by content (`m3-schema-session-checks`).
- Replaying a recording on another operating system or CPU than the one that recorded it. Design §5 promises
  that only for the same platform; CI's three OS jobs and the hash comparison job are unchanged.
- Any change to `tradegame-game`.

## Decisions already made
- **Replay = initial snapshot or seed, plus command log, plus periodic checkpoint hashes; valid only on the
  engine version and module list that recorded it** (design §6, epic). A replay keeps no snapshot besides the
  initial one.
- **Hashing** (design §6): each store has a hash interval, every tick in debug, every N ticks in release; a
  store not written since its last hash is not rehashed.
- **Debug runs** mean what M1's access check means: on in Debug builds and in every test run whatever the build
  configuration, off in `econ bench`'s Release runs (epic).
- **How a run finds its modules** (epic): replay files name modules by ID and version; every verb runs through
  one entry point that takes a module catalog; a file naming a module the catalog lacks is refused, naming it
  and its version. Every TestMod proof runs in-process; every check the owner runs by hand uses only the
  binary's catalog.
- **CLI** (design §9): every verb has `--json` and exit codes 0 (ok), 1 (assertion or test failure), 2 (usage
  error), 3 (engine error).
- **Untrusted input**: replays are bounds-checked, size-limited and fuzzed (design §8).
- **Byte form**: `m2-binary-format`'s writer and reader, fixed-width little-endian; the command log's form
  (`docs/formats/command-log-file.md`) as it shipped.
- **Tiers and the dependency rule**: `Economicon.Persistence` and `Economicon.Session` are tier L; Core →
  Content → Sim → Persistence → Net → Session (design §3); code goes only into projects the diagram names.
  Persistence holds "snapshots, saves, replays, hash trail, versioning".
- **No static mutable state; Core, Content, Sim and Persistence read no wall clock and start no thread**
  (design §5). Replay time is measured by `econ bench` and the host.
- **Engine numbers a game or mod would tune** (the hash interval, the checkpoint interval, read limits) are
  passed in by whoever builds the world or the host (epic *Moddability*).
- **No new package.** CsCheck is already a listed test tool (design §11).
- **Performance is measured on the owner's PC** in Release by `econ bench`; allocation tests are exact. M2's
  bench scenarios join the nightly CI benchmark job.
- **Implementation choices are researched** (workflow doc, *Decide with evidence*).

## Approach
0. **Blocking rule.**
   - The epic starts this child once its dependencies are on `main`; it may start before `m2-snapshots` is
     merged because most of its work does not need it (epic, *Parallel lanes*): seed-start replays, which is
     what `econ run` records, need only what is on `main` now.
   - The snapshot-start task needs `m2-snapshots`. If it is not on `main`, the task is blocked "waits on
     `m2-snapshots` reaching main".
   - A task that needs other work merges `origin/main` first. A blocked task is not an owner question; the
     orchestrating session restarts the autopilot when the work lands.
   - Waiting work is planned after every task that needs nothing new.
1. **The hash interval**: debug every tick, N otherwise, a store's own interval; the checkpoint-agreement test.
2. **The replay format**: a short research spike (how established engines and libraries lay out replay or
   recording files, version them and identify the build that made them), then the decision record, the writer
   and the bounded, fuzzed reader, its documentation and golden file.
3. **`econ run` writes the replay**, failed runs included, at 0 bytes per tick.
4. **The public replay call and `econ replay`**: equal, different, engine error, 1 and 8 threads, `--json`.
5. **Refusals**: engine version, module list, missing module.
6. **The NativeAOT CI replay check.**
7. **The replay budget** in `econ bench`, its baseline and the nightly job; TestMod.
8. **[waits] Snapshot-start replays** (`m2-snapshots`).

About 8 tasks.

**Rejected:**
- **Snapshots kept at checkpoints inside the replay.** A format and memory cost the design does not ask for;
  bisect and bundles re-simulate (epic *Rejected*).
- **Replaying from `report.json` and the scenario file instead of one replay file.** A replay that needs a
  scenario file breaks when that file changes after the run, and a bundle has to carry one file it can trust.
- **Waiting for `m2-snapshots` before starting.** Only snapshot-start replays need it.

## Performance
Measured on the owner's PC by `econ bench`, Release build, exactly 0 bytes per tick after warm-up on the sim
thread and the tick workers, for recording and for replaying.

| Child | Scenario | Budget | Where the number comes from |
|-------|----------|--------|-----------------------------|
| 9 `m2-replays` | replaying a recorded `core-load` run of 1,000 ticks on 8 worker threads | replay time ≤ 1.1 × the recorded run's time; 0 bytes per tick on the sim thread and tick workers, recording and replaying | provisional (epic *Performance*) |

**How it is measured.** `econ bench` runs `core-load` for 1,000 ticks with a replay recorded, then replays it,
both on 8 worker threads in the same process, and reports both times and their ratio. Reading the replay file
and building the world are reported beside the ticks; whether they count in the replay time is recorded with
the numbers, and the recorded run's time counts its world build the same way, so the ratio compares like with
like.

**Provisional budgets** follow the epic's rule:
- measure early (the bench task follows the first working replay);
- a budget that is met stands;
- agents may tighten one, never loosen it;
- one that cannot be met is parked as a question with the measurements, and tasks that do not depend on it go
  on.

Speed measured while other lanes run is judged as measured: a pass stands; a miss is re-measured once the PC is
quieter before it counts.

**Developer loop.** No new limit. Each fast test stays within the gate's 3 s; the large fuzz runs and the
full-size replays go in the slow tier. The summary states the full gate's time before and after.

## Moddability
No packs until M3 and no mod loader until M6. A mod is a C# assembly on the public API, put in the module
catalog by a test and run in-process; `testmods/TestMod` plays that part. What it reaches:
- **Commands:** a mod's commands are recorded, replayed and validated exactly like the engine's, with no
  registration beyond the command type itself.
- **Stores:** a mod's stores are hashed at their interval and checked at every checkpoint like the engine's; a
  mod may give its store its own hash interval through the same registration the engine uses.
- **Refusal:** a replay names a mod's module by ID and version, so a missing or changed mod is refused by name.
- **The replay call** is public, so a game or a mod's tooling replays and verifies a run through the same API
  `econ` uses.
- Engine numbers a game or mod would tune (hash interval, checkpoint interval, read limits) are passed in, never
  constants.
- No hooks, callbacks or options are added for modders.

Proof: the *Done when* item "A mod can use it".

## Visibility
- `econ replay --json` reports the replay's engine version, module list, seed and ticks, every checkpoint
  compared, the first differing tick with both hashes, any refusal naming what differs, and the time taken.
- `econ run --json` and `report.json` name the replay file in the run folder.
- `econ help --json` lists the replay format and its version, and the `replay` verb with its exit codes.
- `econ bench --json` reports the recorded and replayed times, their ratio, and bytes per tick for both.
- Every refusal (a version, a module, a bad section) names what and where.

Agents run `econ run` and `econ replay` on the shipped scenarios and quote the JSON in progress.md, not only the
tests.

## Agents decide / owner decides
**Agents decide (record the choice in progress.md):**
- what identifies the engine version (for example the contract version, the assembly's version, the commit, or
  a mix), so that the regular and native builds of one commit agree and a different engine is refused; the
  choice weighs how often a committed replay golden would have to be re-recorded;
- the one exit code for "recorded on something else", from design §9's set and never 1 (which means the replay
  ran and differed); `m2-invariants-bundles` reuses it for bundles and `m3-schema-session-checks` for a module
  version, so it is documented in `econ help --json` and the format document;
- the replay's byte layout, file name and extension; whether it embeds the command log's bytes as they are or
  points at `commands.ecmd` in the same folder, within "replays with nothing but itself and a module catalog";
- whether the command log is read from one span or fed in pieces (the `m2-play-sessions` follow-up);
- whether a replay feeds its commands through the one-player session or straight into the world's queue, as
  long as the hashes are equal;
- how a store's own hash interval is set and what it contributes on ticks it is not hashed;
- whether `econ sweep` keeps a replay per world;
- the public replay call's shape, within *Done when*;
- read limits, `--json` field names, internal naming and file layout.

**Owner decides (park in questions.md):**
- loosening any budget, provisional or not;
- re-recording an existing baseline;
- any package;
- anything that weakens a check;
- any departure from the design (for example replays that keep snapshots inside them), including a project the
  design §3 diagram does not have.

## Owner files this goal may change
These are marked open in `quality/protected-paths.txt`. Each change is as narrow as the work needs, with a
one-line reason in progress.md.
- `src/**/PublicAPI.*.txt`: declare the replay writer, reader and replay call (`Economicon.Persistence`) and
  the hash-interval members added to `Economicon.Sim`.
- `benchmarks/baselines.jsonl`: the first baseline of the replay scenario for the owner's PC only.
  Re-recording any existing baseline is the owner's.
- `.verified.*` golden files for the replay's byte form, `econ replay --json` and the `econ help --json` listing.
- `.github/workflows/ci.yml` and `nightly.yml`: the NativeAOT replay check and the bench scenario in the nightly
  job. No existing step is removed or allowed to fail.

## Dependencies and blocked work
- **On `main` now:** all of M1 (with `core-load`), `m2-binary-format`, `m2-commands-events`, `m2-run-reports`
  (run folders, `report.json` with its hash trail) and `m2-play-sessions` (the one-player session and
  `commands.ecmd` in every run folder, its writer and reader in `Economicon.Persistence`).
- **Not on `main`:** `m2-snapshots` (branch `goal/m2-snapshots`: the world snapshot, restore and the saved
  form), for snapshot-start replays only. That task is blocked "waits on `m2-snapshots` reaching main".
- **Waiting on this goal:**
  - `m2-diff-bisect`'s bisect tasks;
  - `m2-invariants-bundles`' bundle tasks, blocked "waits on `m2-replays` and `m2-run-reports` reaching main";
    they put the bundle format beside the replay format, in the project this goal puts it in, and refuse a
    bundle the way this goal refuses a replay;
  - `m3-schema-session-checks`' replay tasks, which add the content fingerprint to the replay under this
    goal's format-version rules;
  - `m2-tooling-acceptance`.

## Risks and unknowns
- **What "engine version" means.** Only a contract version (0) exists today. Too fine (every commit) and every
  committed replay golden goes stale on each change; too coarse and a changed engine is never refused. The
  decision record weighs both.
- **The native build must agree with itself and the regular build.** The CI check is the proof; a difference
  shows up as a replay that exits 1 in the NativeAOT job, not as a skipped step.
- **Reading a whole log at once.** The command log reader reads from one span, so a long run's replay holds its
  whole log in memory (`m2-play-sessions` follow-up). Replays of the shipped scenarios are small; the choice is
  recorded with the size it allows.
- **Thread count must not leak into the replay.** Replays are checked with 1 and 8 threads in both directions;
  the worker count is a setting the replay records but does not require.
- **Hash interval and checkpoints are one number today** (`WorldBuilder.HashInterval`, set from the scenario's
  checkpoint interval). Separating debug hashing from the checkpoint trail must not change any committed hash
  trail; if it does, every golden and committed hash it moves is listed with the reason.
- **The 1.1 × budget is tight if replaying does work recording does not** (reading the file, checking hashes).
  The bench reports both parts so a miss shows where.
- **Inputs still landing.** `m2-snapshots` is not on `main`; use the shapes on its branch only after it merges
  and follow the blocking rule in *Approach*, step 0.
- **Context size.** Plan the research spike, the format, the verb, the refusals and the CI check as separate
  tasks.

## How the owner will check it
1. `pwsh scripts/check.ps1 -Full`: green.
2. `dotnet run --project src/Economicon.Cli -- run scenarios/turn-order.json --json`: exit code 0, naming the
   replay in `runs/<id>/`; then `-- replay runs/<id>/<replay file> --json`: exit code 0, every checkpoint equal.
3. `dotnet run -c Release --project src/Economicon.Cli -- bench <the suite named in the summary> --json`: exit
   code 0, with the replay scenario listed with its two times, their ratio (1.1 or under), its baseline and its
   bytes per tick (0).
4. GitHub Actions on the goal branch: the three OS jobs, the NativeAOT job with its replay check, and the hash
   comparison, all green.
