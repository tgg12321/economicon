# M2 commands, persistence and tooling: worlds you can save, replay, compare and drive from outside

- **Status:** approved
- **Size:** epic
- **Created:** 2026-12-09, drafted by Claude under the owner's delegation of 2026-12-09 (overnight push; he reviews decisions after the fact)
- **Repo:** economicon

## For the owner
**Name:** Save, replay and inspect any world
**Summary:** Every change to a world now arrives as a recorded order, so games can be saved, loaded and replayed exactly. Tools find where two runs stopped matching, and Claude can step, inspect and picture a running world without a screen.
**You'll get:**
- Saves that keep loading after updates, and exact replays
- The exact moment two runs stopped matching, found automatically
- Every sample also checked as a multiplayer game on one PC
- Claude runs, inspects and pictures a world on its own
**Parts:**
- `m2-binary-format`: A safe file format for saved data
- `m2-field-images`: Pictures of map-like data
- `m2-run-reports`: Runs that leave a full report
- `m2-commands-events`: Orders that change the world
- `m2-play-sessions`: Every game played the multiplayer way
- `m2-multi-peer-checks`: Multiplayer checks on one PC
- `m2-snapshots`: Copies of the world without a stall
- `m2-saves`: Saves that load after updates
- `m2-replays`: Exact replays of any run
- `m2-diff-bisect`: Finding where two runs split
- `m2-invariants-bundles`: Broken rules caught and packaged
- `m2-queries-watches`: Looking inside a world
- `m2-control-api`: Claude drives a running world
- `m2-tooling-acceptance`: The full proof on every system

## Why
M1 gives a world that ticks the same way on every machine and with any number of threads, and hashes its
state. Nothing can yet change that world from outside, keep it, or explain it: there are no commands, no
saves, no replays, and no way to find where two runs part. Design §13 defines M2 as exactly that layer, and
principle 10 asks for these debugging tools before the features that need them. Principle 6 asks that from
M2 every sample scenario also runs as several in-process peers, so a change that would block multiplayer
fails here. Principle 7 and design §9 ask that Claude can run, query and see a world without a human; M2
delivers the headless half (queries, field images, watches, the control API). M3 (content), M4 (rendering)
and every game build on these pieces.

## Done when
- [ ] All fourteen child goals are merged and CI on `main` is green: Windows x64, Linux x64, macOS ARM64, the
      NativeAOT job, the cross-machine hash comparison and the new multi-peer job. `econ bench` on the M1
      and M2 suites exits 0 on the owner's PC, and every scenario in *Performance* has a stored baseline for
      that PC.
- [ ] **Record and replay.** For every sample scenario (see *Scope*), `econ run` writes a replay into its run
      folder, and `econ replay` on it exits 0 with every checkpoint hash equal and the same final hash trail.
      This holds when the replay runs with a different worker-thread count than the recording (1 and 8) and,
      in CI, when the NativeAOT build replays what the regular build recorded. A replay with one command
      changed exits 1 and names the first checkpoint tick that differs. A replay recorded by a different
      engine version or module list is refused with a documented non-zero exit code and a message naming
      what differs.
- [ ] **Continuing a loaded world.** For the multi-slot scenario (scripted commands from more than one player
      slot) and for TestMod's scenario, a world loaded from a snapshot and from a save taken at tick 300, run
      to tick 600 with the same scripted commands, gives the same hash trail for ticks 301 to 600 as the
      uninterrupted run, with 1 and with 8 worker threads. One case takes the save while commands for tick 301
      or later have already been received. A test lists the world state that lives outside stores and shows
      each piece survives the round trip: the tick, the entity ID allocator (free slots and reuse counters),
      the random root, the commands queued for later ticks, the session's per-slot sequence numbers and
      turn, and each store's written-since-last-hash mark. Command buffers and the sim event queue are empty
      at a tick boundary; the snapshot checks that instead of saving them. Tunable values live in a store.
- [ ] **Desync found automatically.** The repo ships three scenario files that differ only in one setting of
      the desync demo (a synthetic engine module in the `econ` binary, like `core-load`): off; change one
      value in one table store at tick 537; change one entity component's value at tick 537 (checkpoints
      every 100 ticks, so the change is not on a checkpoint). After `econ run` of the first and of each of the
      others, `econ bisect <runA> <runB> --json`, given nothing else, reports tick 537 and the store (and, for
      the component, the entity). `econ diff` of the two snapshots at tick 537 lists exactly the changed
      field, with the store named by `pack:name`. Two runs that do not differ make `bisect` report no
      divergence and exit 0. A test runs all of this through the same entry point as the binary.
- [ ] **Many peers.** Every sample scenario runs as 2 and as 4 in-process peers over the loopback transport,
      each peer submitting the scenario's commands for its own player slot for tick T+2, with peer 0 ordering
      each turn and sending it to every peer. At every checkpoint all peers' hashes are equal, and the
      scenario's assertions pass. CI runs this on all three operating systems on every push. A test that
      alters one peer's world makes the check fail with the tick and store named. Starting a multi-peer
      session with a world that has a tier A system is refused with an error naming that system; a peer whose
      module list differs is refused with the module and both versions named.
- [ ] **Autosave.** `autosave-load` (see *Performance*) runs 1,000 ticks on 8 worker threads with an autosave
      every 100 ticks. The snapshot copy is counted in the tick it is taken in. No tick, autosave ticks
      included, is over 13.9 ms; ticks without a save keep `core-load`'s median and 99th-percentile budgets
      (all provisional, see *Performance*). The sim thread and the tick workers allocate exactly zero bytes on
      every tick, autosave ticks included. Compression and writing run on a background worker the host hands
      in, never on the tick workers, and report progress. The background work's managed allocation per save
      is reported and does not grow with world size; the garbage collections during the 1,000 ticks (count
      and total pause) are reported, and none is a full (generation 2) collection. Each of the 10 saves loads
      back to a world whose state hash equals the run's hash at the tick it was taken. `econ bench --json`
      reports these numbers on the owner's PC.
- [ ] **Saves.** A save holds the snapshot, the metadata of design §6 (engine version, module list with
      versions, an empty pack list until M3, the ID table, the format version) and the commands already
      received for later ticks (design §4.7, "save = snapshot + log since"). A test-only module that registers
      the same stores in a different order gives a world whose dense IDs differ; a save loads into it through
      the ID table with every store's hash unchanged. A save with a store at version 1 loads under version 2
      through that store's migration. A save that needs a module the running program lacks is refused with
      the exact list of missing modules and versions; a save from a newer format version is refused naming
      both versions. Truncated, oversized and fuzzed save files are refused with a clear error, never a crash
      or an unbounded allocation. Loading runs on the background worker and reports progress.
- [ ] **Claude at the controls.** A test (a test run, so debug checks are on, as M1's access check) drives
      `econ serve` over its local API as an agent would: start a sample scenario with a per-run token; step 1
      tick; run to tick 100; query a table store and an entity as JSON (default page, total, next page); get
      a field image of a grid store as a PNG whose pixels match the store's values under the documented
      colour mapping; watch one entity's field and see its next change logged with tick and system; set a
      tunable and submit a command and see both take effect on the next tick; take a snapshot and query it
      with `econ inspect`, getting the same JSON as the live query at that tick. A request without the token
      is refused. The API listens only on loopback or a named pipe limited to the current user, and nothing
      listens unless a host starts it.
- [ ] **Mods.** `testmods/TestMod` (public API only) registers a command type whose validation rejects one
      case, a sim event that a system of another module reads, a tunable, an invariant, a table store with a
      version 1 to 2 migration, a grid store and a sample scenario. Tests, run in-process with TestMod in the
      module catalog, show: its command is recorded, replayed, and rejected the same way every time, with the
      rejection event in the report; the event is read in the same tick; its tunable is set over the control
      API and replayed; its invariant's failure writes a failure bundle that `econ replay` reproduces at the
      same tick; a save holding its version 1 store loads under version 2; a save made with it is refused when
      it is missing, naming TestMod and its version; its stores appear in `diff`, queries and field images by
      `pack:name`; its scenario passes as several peers. No engine file names the mod.
- [ ] **Visibility.** `econ run`, `sweep`, `replay`, `diff`, `bisect`, `inspect` and `serve` each have
      `--json` output and the exit codes of design §9 (0 ok, 1 assertion or check failure, 2 usage error,
      3 engine error), with a test for every code each verb can return. `econ help --json` lists every verb
      with its options and exit codes, and a test checks the list against the verbs the binary has. Each run
      writes `runs/<id>/` with `report.json` (pass or fail, each assertion, each system's tick time as median,
      99th percentile and maximum attributed to its module, a metrics summary, the hash trail, errors with
      tick and system), `log.jsonl`, and `trace.json` when asked. With hitch capture on, a test tick made
      slower than the run's hitch budget appears in `report.json` with its profiler zones, and the writer
      flushes as it goes so its memory does not grow with the run. Every output that lists things (queries,
      diffs, sweeps, bundle logs) has a default limit, a total and a way to page; a test shows a query of a
      1,000,000-row store returns one default page and the total. Any failed run (a failed assertion or
      invariant, an overflow, an engine error in a tick) writes a failure bundle, and `econ replay <bundle>`
      reproduces the failure with that one command.
- [ ] `pwsh scripts/check.ps1 -Full` passes in `tradegame-game` built against `main`, with no file in that
      repo changed.

## Scope
**In** (the M2 row of design §13, plus the two design §9 items earlier approved goals placed in M2):
- Actions (one validated path for every state change) and commands with validation: an invalid command is a
  deterministic no-op with a rejection event; order within a tick is (player slot, sequence) (design §4.7).
- Sim events read later in the same tick in a fixed order, and outbound events at `Publish` (design §4.7).
- Tunables as design §9 describes them, as far as the control API's "set tunable" needs: typed, ranged,
  registered by modules, changed only by a command, their values held in a store. Their defaults come from
  code until packs exist (M3).
- The loopback session: single-player as a one-player session; several peers in one process with one peer
  ordering turns; the session-start refusals of design §8 that M2 can check (tier A systems, module list).
  Code goes into `Economicon.Net` (the transport interface, the loopback transport, the control API's
  listener) and `Economicon.Session`.
- The command log every run records.
- Our own bounds-checked binary reader and writer and the source generator for binary writers (design §6,
  §8), used by command payloads, saves, replays and bundles.
- Snapshots with the ID table (design §4.3) and the world state outside stores, copied at a tick boundary and
  compressed and written on a background worker; the background worker the host hands in, with progress
  reporting (design §4.2); saves with metadata, a format version and per-store migrations; refusal with an
  exact list when a module a save needs is missing; the per-store hash interval of design §6 (every tick in
  debug, every N ticks in release; M1 hashes at an interval passed in, every tick by default). Code goes into
  `Economicon.Persistence`.
- Replays (initial snapshot or seed, plus command log, plus checkpoint hashes), diff and bisect.
- Invariants registered by modules and checked every N ticks in debug and test runs; M1's overflow failures
  reported as invariant failures there (design §5).
- `econ run`, `sweep`, `replay`, `diff`, `bisect`, `inspect`, `serve`; `report.json`; run folders;
  failure bundles.
- `econ help --json` (placed in M2 by the approved `m0-build-guarantees` goal) and hitch capture in dev and
  test runs (placed in M2 by `m1-measurement`, `m0-diagnostics` and the approved M1 epic), both design §9
  items that feed the run report.
- State queries (stores, entities, metric series) from a snapshot or a live world, field images (a CPU
  rasterizer to PNG, no window or GPU), watches, and the headless control API with `econ serve` as its
  first host.
- A grid shape for table stores (an optional width × height at registration), which field images need.
- **Sample scenarios:** M2 has no sample game (M7). Its sample scenarios are synthetic scenario files with no
  game meaning, like M1's `core-load`: at least `core-load`, `autosave-load`, one scenario with scripted
  commands from more than one player slot, the three desync demo files, and TestMod's scenario. "Every
  sample scenario" means every scenario file the engine repo ships.

**Out:**
- M3: packs, defs, the content database, the content fingerprint, def queries, hot reload, the rules layer,
  tunable defaults in packs, and loading a save with a changed module or pack list beyond the ID-table remap
  and the refusal above (M3's acceptance owns "a save loads after a mod is added"; the rule for giving a newly
  added module's stores, entities and systems their state is decided there). Until M3 the fingerprint fields
  of saves and replays hold the module list with versions, and the pack list is empty.
- M4 and later: screenshots, the UI tree and UI input in the control API; a game's windowed program started
  with `--control` (the control API is a library a host starts; `econ serve` is the only host in M2);
  publishing view data to presentation; game speed and pause commands (a host concern, with the host loop).
- Network multiplayer: TCP transport, relay host, join-in-progress, resync, encryption (built when a game
  needs them, design §13).
- Loading a save while dropping orphaned content (each game's decision, design §6).
- Incremental snapshots, snapshots kept at checkpoints inside replays, and rolling snapshots kept during runs:
  each snapshot copies every store in full; bisect and bundles re-simulate instead (see *Decisions*).
- The mod loader and mod SDK (M6). A mod is still handed to the CLI's entry point in-process, as in M1.
- Running systems in parallel with each other; systems that run every N ticks.
- Any change to `tradegame-game` beyond keeping its gate green.

## Decisions already made
- **One mutation path** (principle 5): the console, tests, peers, the control API and mods all submit
  commands; AI systems call the same action code directly and are never logged (design §4.7).
- **A command is a serializable struct `{ CommandType, PlayerId, TargetTick, Sequence, payload }`**; order in
  a tick is (player slot, sequence); an invalid command is a deterministic no-op plus a rejection event
  (design §4.7). Over loopback in a one-player session a command applies on the next tick (design §8).
- **Every world runs inside a session**, single-player included, so `econ run` exercises the command path
  (principle 6). A world with tier A systems is refused for a multi-peer session (principle 6, design §8).
- **Turns in a multi-peer session** (Claude, 2026-12-09, from design §8's "the host orders them and
  broadcasts the turn"): peer 0 acts as the host; each peer sends commands for tick T+k; the host orders them
  into the turn for that tick and sends it to every peer; no peer simulates a tick before its turn arrives.
  k is passed in by whoever builds the session; the multi-peer check runs with k = 2, so the input-delay path
  is exercised, not only the next-tick path.
- **Snapshots**: blittable store blocks are copied as they are; everything else goes through our own
  source-generated binary writers; chunked and compressed with .NET's built-in compression, Brotli or
  Deflate picked by benchmark in M2; the same bytes M1 hashes; copied at a tick boundary, compressed and
  written off the sim thread (design §6). Each snapshot copies every store in full. No reflection-based
  serializer (principle 8).
- **Background work** (Claude, 2026-12-09): compression, writing and loading run on a worker thread the host
  hands in (`econ` creates it), never on the M1 tick pool, so a save never takes workers from a tick. The
  worker reports progress (done and total) that the host and `--json` output can read (design §4.2).
- **Saves outlive updates through migration functions per format version; replays are valid only on the
  engine version and module list that recorded them** (design §6). A save holds the commands already
  received for later ticks (design §4.7).
- **Every snapshot carries the ID table** mapping dense integer IDs back to `pack:name`; a load remaps through
  it; a load that needs something no longer present is refused with a list of exactly what is missing
  (design §4.3, §6).
- **Replay = initial snapshot or seed, plus command log, plus periodic checkpoint hashes**; diff shows content
  by `pack:name`; bisect finds the first tick and first store that differ (design §6). **Bisect** (Claude,
  2026-12-09) compares the two checkpoint trails, then re-simulates each run once from its start to the end
  of the first differing checkpoint interval with every store hashed every tick, and diffs the two worlds at
  the first differing tick to name the entity and field. Replays keep no snapshots besides the initial one.
- **Failure bundles** (Claude, 2026-12-09): "the snapshot before the failure" is made when the bundle is
  written, by re-simulating a fresh world from the run's start to the tick before the failure; runs keep no
  rolling snapshots, so a run that does not fail pays nothing. The log is flushed on failure (M0 follow-up).
- **How a run finds its modules before the mod loader** (Claude, 2026-12-09): scenario, replay, save and
  bundle files name modules by ID and version. The CLI's verbs run through one entry point that takes a
  module catalog (module ID to the code that registers it). The `econ` binary's catalog holds the engine's
  own synthetic modules (`core-load`, `autosave-load`, the multi-slot scenario, the desync demo). Tests call
  the same entry point in-process with a catalog that adds `testmods/TestMod` and test-only modules, so every
  TestMod proof runs in-process and every check the owner runs by hand uses only the binary's catalog. A file
  naming a module the catalog lacks is refused, naming it and its version. M6's mod loader becomes one more
  source for the catalog.
- **Debug runs** mean what M1's access check means (`m1-table-stores-hashing`): on in Debug builds and in every
  test run whatever the build configuration, off in `econ bench`'s Release runs. Watches and invariant checks
  run only in debug runs; every budget is measured with them off unless its row says otherwise.
- **Scenario assertions** in M2 check hashes and store or entity values named by one selector (`pack:name`,
  row or entity, field); `m2-queries-watches` extends that selector into the query form, so there is one way to
  name state.
- **Tiers** (Claude, 2026-12-09): `Economicon.Persistence` and `Economicon.Session` are tier L (they decide
  state bytes, hashes and command order); `Economicon.Net` sets no tier (transports and listeners only).
- **The control API**: JSON-RPC over loopback or a named pipe only, off by default, a per-run token
  (design §9). Built on System.Text.Json; no outside library. Its socket and named-pipe listener lives in
  `Economicon.Net`; request parsing and the methods live in `Economicon.Session` and run on the host's thread
  between ticks; the token is made by the host. A project outside the design §3 diagram is an owner decision.
- **Field images** come from a small CPU rasterizer, with no window or GPU (design §9). The PNG encoder is our
  own, on .NET's built-in compression; its CRC-32 is written by hand (about 20 lines, checked against the PNG
  specification's sample values) unless the project it lives in already references `System.IO.Hashing`.
- **CLI**: every verb has `--json` and exit codes 0, 1, 2, 3 (design §9); every query has a compact default,
  a limit, totals and paging (design §9, *Bounded output*).
- **Run artifacts**: `runs/<id>/` with `report.json`, `log.jsonl`, optional `trace.json` and snapshots; a
  failure bundle is a replay, the snapshot before the failure, the last log lines and the hash trail,
  reproducible with one command (design §9). `report.json` attributes each system's time to its module
  (design §9 *Profiling*; packs come in M3).
- **Byte form**: `m1-table-stores-hashing` fixes the store byte form and makes it little-endian; snapshots
  reuse it as it is, and `m2-binary-format` writes little-endian too.
- **Dependency rule**: Core → Content → Sim → Persistence → Net → Session, and nothing headless references
  presentation (design §3). Code goes only into projects the diagram names.
- **No static mutable state; Core and Sim read no wall clock; background threads come from the host**, since
  `Task.Run`, `Parallel.*` and wall clocks are banned in sim assemblies (design §5).
- **No new packages.** Compression, JSON, named pipes and sockets are part of .NET; `System.IO.Hashing` is
  granted to `m1-table-stores-hashing` only. CsCheck is already a listed test tool (design §11).
- **Saves, replays, bundles, control API requests and anything a peer sends are untrusted input**:
  bounds-checked readers, size limits, fuzz tests (design §8).
- **Goal names** follow the `new-goal` skill (no milestone codes); M1's children keep theirs.
- **Performance is measured on the owner's PC** in Release by `econ bench`; allocation tests are exact;
  developer-loop time is judged in minutes, not seconds. M2's bench scenarios join the nightly CI benchmark
  job as each child adds them.
- **Implementation choices are researched** and recorded (workflow doc, *Decide with evidence*).

## Approach
Formats first, then runs, then the command path, then keeping state, then the tools that use kept state, then
the proof.
1. The binary format and the field-image encoder need almost nothing from M1, so they start while M1 merges.
2. Runs and reports come next, so every later child can prove itself with `econ run` and read `report.json`.
3. Commands and events, then the one-player session (the command path every run uses, and the log), then the
   multi-peer checks.
4. Snapshots, then saves; replays need commands, sessions and snapshots.
5. Diff, bisect, invariants and bundles build on replays and snapshots.
6. Queries and watches, then the control API that exposes them, then the full-size proof.
Rejected: one "persistence" goal (M0's first goal grew from 9 tasks to 24) and one snapshots-and-saves child
(about 12 tasks); building the CLI verbs last (every child would prove itself with throwaway harnesses);
snapshots before commands (replays need both, and the session decides what the command log holds); periodic
snapshots inside replays (a format and memory cost the design does not ask for; bisect re-simulates).

## Performance
Every number is measured on the owner's PC in a Release build by `econ bench`. Design §9 gives the frame
budget (6.9 ms), the hitch line (13.9 ms) as frame targets, zero allocation per tick in steady state ("a
garbage collection is a hitch"), and "a sweep of 32 worlds is a normal workload" (design §4.5). Its tick
budgets are per scenario, and it gives no M2 tick or file budget, so every number below is provisional, set
by Claude under the owner's delegation of 2026-12-09 on the same terms as M1: each child measures its
scenario early; a provisional budget that is met stands; one that cannot be met is parked as a question with
the measurements, and the tasks that do not depend on it go on. A child may tighten a provisional number,
never loosen one. Every per-tick path below allocates exactly zero bytes after warm-up on the sim thread and
the tick workers, autosave ticks included.

| Child | Scenario | Budget | Where the number comes from |
|-------|----------|--------|-----------------------------|
| 1 `m2-binary-format` | `serialize-load`: write and read back 1,000 command-sized records (32-byte payload) | median ≤ 100 µs; 0 bytes per record | provisional |
| 2 `m2-field-images` | a 2,048 × 2,048 grid to a PNG file | ≤ 1 s | provisional |
| 3 `m2-run-reports` | `core-load` under `econ run` with the report recording and hitch capture on | per-tick numbers within the M1 regression budget of `core-load` under `econ bench` | M1 budget |
| 3 `m2-run-reports` | `sweep-load`: `econ sweep` of 32 `core-load` worlds, seeds 1 to 32, 100 ticks, one pool of 8 workers | total time ≤ 1.1 × the sum of each world run alone on the same pool; each world's trail equals its solo trail | provisional (design §4.5 sets the 32; the owner deferred a many-worlds target to M2 on 2026-12-06) |
| 4 `m2-commands-events` | `command-load`: `core-load` plus 1,000 commands per tick (10 % rejected) and 10,000 sim events published and read | adds ≤ 1 ms to the median tick | provisional |
| 5 `m2-play-sessions` | `core-load` in a one-player loopback session vs. stepped directly | adds ≤ 50 µs to the median tick; recording the command log adds 0 bytes per tick | provisional |
| 6 `m2-multi-peer-checks` | `peers-load`: `core-load` as 4 in-process peers, k = 2, one pool of 8 workers, 100 ticks | total time ≤ 1.1 × four solo worlds on the same pool | provisional |
| 7 `m2-snapshots` | `autosave-load` (below) | every tick ≤ 13.9 ms, autosave ticks included; ticks without a save: median ≤ 4 ms, 99th percentile ≤ 6.9 ms; 0 bytes per tick on the sim thread and tick workers; background allocation per save reported and not growing with world size; garbage collections reported, no generation 2 collection | provisional: `core-load`'s M1 provisional budget (median ≤ 4, 99th percentile ≤ 6.9, maximum ≤ 13.9 ms) |
| 8 `m2-saves` | loading one `autosave-load` save (read, decompress, check, remap, restore) | ≤ 2 s | provisional |
| 9 `m2-replays` | replaying a recorded `core-load` run of 1,000 ticks | replay time ≤ 1.1 × the recorded run's time | provisional |
| 10 `m2-diff-bisect` | `bisect` of two 10,000-tick `core-load` runs, checkpoints every 100 ticks, divergence at any tick D | re-simulates each run at most once and at most to D + 100 ticks (a count, the same on every machine), no other re-simulation; `diff` of two `autosave-load` snapshots ≤ 10 s | provisional |
| 11 `m2-invariants-bundles` | `core-load` with 10 invariants checked every tick in a debug run | adds ≤ 10 % to the median tick; checks off add one flag check per tick | provisional |
| 12 `m2-queries-watches` | a default-page query of a 1,000,000-row × 4-column store (`hash-load`'s shape) live, and of `autosave-load`'s large store from a snapshot; `core-load` with watches off and one watch on | query ≤ 100 ms; watches off add one flag check per system; one watch adds ≤ 5 % to the median tick | provisional |
| 13 `m2-control-api` | `core-load` under `econ serve` with no client connected; one `step` request round trip excluding the tick | tick numbers within the M1 regression budget; round trip ≤ 5 ms | provisional |
| 14 `m2-tooling-acceptance` | every row above at full size | as each row | this table |

**`autosave-load`** (shape provisional): `core-load` on 8 worker threads, plus one table store of 1,000,000
rows × 4 columns of 8 bytes registered as a 1,000 × 1,000 grid; an autosave every 100 ticks; 1,000 measured
ticks. The large store is filled at setup and not written during the measured ticks, like design §6's large
slow-changing grids, so M1's rule does not rehash it. That choice matters: if it were written every tick,
M1's `hash-load` budget (median ≤ 6.9 ms for exactly that store) alone would break the 99th-percentile line
before any copy. As it is, the snapshot copy of all its 32 MB plus `core-load`'s state has only the slack
between `core-load`'s tick time and 13.9 ms; `m2-snapshots` measures that copy as its first task.

Developer-loop time: no new limit. Each fast test stays at most 1 s; multi-peer and full-size runs go in the
slow tier. CI may run smaller world sizes than the owner's PC; equality is what CI proves, not speed. Each
child's summary states the full gate's time before and after.

## Moddability
There are no packs until M3 and no mod loader until M6, so a mod is still a C# assembly that sees only the
public API, put in the module catalog by a test and run in-process; `testmods/TestMod` plays that part. What
it reaches:
- **Commands and actions:** a mod registers its own command types (`pack:name`), their payloads (through the
  same binary generator), their validation, and actions its own systems call.
- **Events:** a mod publishes and reads sim events by type ID, so modules react to each other without
  referencing each other.
- **Tunables:** a mod registers typed, ranged tunables; setting one is a command, so replays stay faithful.
- **Invariants:** a mod registers invariants; their failures produce failure bundles like the engine's.
- **Persistence:** a mod's stores are saved, restored, hashed and diffed like any other, carry their own
  version, and register their own migrations. A save that needs a missing module is refused by name. Loading
  a save after a module is added is M3's.
- **Scenarios:** a scenario file is data naming its modules by ID; a mod ships its own scenarios, run by
  `econ run`, `sweep` and the multi-peer check once its module is in the catalog.
- **Tools:** queries, field images, watches, diff and bisect reach a mod's stores by `pack:name`, with no
  registration beyond the store itself (and its grid shape, for images).
- Engine numbers a game or mod would tune (checkpoint interval, hash interval, autosave interval, invariant
  check interval, turn delay k, hitch budget, ring sizes, default page size) are passed in by whoever builds
  the world or session, so they can move into content in M3 without a rewrite.
- No hooks, callbacks or options are added for modders. Not in M2: a mod removing or replacing another
  module's command type or migration (the design does not describe it).
Proof: the **Mods** item in *Done when*, and one such item in every child.

## Agents decide / owner decides
**Agents decide (record the choice in progress.md):** every implementation choice the design leaves open,
with a decision record: the integer encoding (byte order is little-endian, above), the generator's shape,
Brotli or Deflate (by benchmark, as design §6 says), chunk sizes, the scenario file format, the module
catalog's form, run folder IDs, the report's exact field names, the replay and bundle file layouts, how
watches detect changes, the field image's colour mapping (a documented data ramp with the value range in the
JSON; not a game look), the JSON-RPC method names, the named-pipe and loopback access settings, the token's
form, CLI option names, which project in the design §3 diagram hosts the scenario runner, the module catalog
and the rasterizer within the dependency rule, default intervals and page sizes.
**Owner decides (park in questions.md):** loosening any budget, provisional or not; any new package; anything
that weakens a check; re-recording a baseline; any departure from the design, including a new project the
design §3 diagram does not have; any design decision with a significant trade-off that is costly to change
later (workflow doc, *Stop for the owner*). Named in advance:
- If `autosave-load` cannot meet its budget by copying stores at the tick boundary, and the fix needs a
  different state layout (for example copy-on-write stores, double-buffered state or incremental snapshots,
  which cost memory or change how every store is written), that is his choice, brought with measurements.
- If the control API or the rasterizer cannot live in a diagram project within the dependency rule and the
  tier rules, a new project is his choice.

## Risks and unknowns
- **M1 is still landing.** World, stores, hashing, entities and jobs are being built in parallel now, and M2
  builds on their final shapes. Children merge `origin/main` before each task that needs M1 work and follow
  the blocking rule under *Parallel lanes*.
- **World state outside stores.** M1's entity ID allocator exposes no way to read back or restore its state
  (`m1-rng-ids` summary). `m2-snapshots` adds that to the public API if `m1-entities` has not, and lists every
  other piece of state outside stores; the continuation check is what catches a missed one.
- **The snapshot copy on a large world** may not fit in a tick: copying a 32 MB store plus 100,000 entities
  at the boundary is the unknown. `m2-snapshots` measures the copy as its first task.
- **Garbage collection from background work.** A collection pauses every thread, so background allocation
  can cause a hitch that a sim-thread allocation count misses. `m2-snapshots` pools its buffers and reports
  collections during `autosave-load`.
- **A second source generator** in `Economicon.Analyzers` (after M1's log-call generator): it must be
  incremental, AOT-safe and readable. Spike first in `m2-binary-format`.
- **The control API is a local server.** Loopback-only binding, named-pipe access limited to the current user
  on each OS, the token and request size limits need research and tests; fuzz the request parser.
- **Bisect on tier A worlds** works only on the machine and binary that recorded both runs (design §5); the
  engine's samples are all tier L, so M2's proof does not cover tier A and says so.
- **Bisect and bundle time grow with the tick of the failure**, since both re-simulate from the start. That
  is accepted for M2; a long game may later want stored snapshots, which is a format decision for the owner.
- **CI time**: every sample scenario × 2 and 4 peers × 3 operating systems. Keep CI sizes small.
- **Fourteen children and at most five lanes**, shared with M1's remaining lanes; M2 lanes start only as
  slots free (see *Parallel lanes*).
- **Agent rules** (`.claude/rules/*.md`) may need lines for commands, saves and the control API. Agents cannot
  edit them; the owner updates them as children land.

## How the owner will check it
1. `pwsh scripts/check.ps1 -Full` in `economicon`, then in `tradegame-game`: both green.
2. `dotnet run --project src/Economicon.Cli -- run <the multi-slot scenario> --json`: exit code 0 and a
   `runs/<id>/report.json`; then `-- replay runs/<id>/<replay file> --json`: exit code 0.
3. `-- run` the desync demo's "off" scenario file and its "table store" file (both named in `m2-diff-bisect`'s
   summary), then `-- bisect <first run folder> <second run folder> --json`: it prints tick 537 and the
   store. The runs are made fresh, so they match the engine version in use.
4. `-- run` the `autosave-load` scenario with the option that keeps a snapshot in the run folder (named in
   `m2-queries-watches`' summary), then `-- inspect <that snapshot> <the large store> --image out.png`: open
   the picture.
5. `dotnet run -c Release --project src/Economicon.Cli -- bench <the M2 suite> --json`: exit code 0, every
   *Performance* scenario listed with its numbers and baseline.
6. GitHub Actions on `main`: the three OS jobs, the NativeAOT job, the hash comparison and the multi-peer job
   are green.
7. Read each child's `summary.md`: numbers, assumptions, follow-ups.

## Breakdown
Each child is a feature goal sized for 6 to 8 tasks. "Needs on main" lists the M1 children whose work must
be merged before the tasks that use it; "Depends on" lists the M2 children that must be merged before this
child merges. Empty `Economicon.Persistence` (tier L), `Economicon.Net` (no tier) and `Economicon.Session`
(tier L) projects, each with its test project, are put on `main` before any M2 lane starts (see *Parallel
lanes*).
1. `m2-binary-format` (feature): our own bounds-checked binary reader and writer in `Economicon.Core`
   (little-endian, one integer encoding, size limits, clear errors on truncated or oversized input), CsCheck
   fuzz tests, a generator spike, then the source generator in `Economicon.Analyzers` that writes binary
   writers and readers for marked structs, golden byte files, `serialize-load`, and a TestMod struct written
   through the generator. Proves no exit criterion alone; command payloads, saves, replays and bundles need it.
   Needs on main: `m1-determinism-analyzers` (the generator tasks); reader and writer need nothing new. Depends
   on —.
2. `m2-field-images` (feature): a CPU rasterizer from a plain 2D array of `long` or `Fixed64` to an image with a
   documented colour mapping and reported value range; our own PNG encoder (deflate from .NET, CRC-32 by
   hand); golden PNG tests; the field-image budget; then an optional width × height on table store
   registration (a public API addition to M1's stores), a grid table store to an image, and TestMod's grid
   store. Proves part of **Claude at the controls**. Needs on main: `m1-table-stores-hashing` (the grid-shape
   and grid-store tasks). Depends on —.
3. `m2-run-reports` (feature): the module catalog and the CLI entry point that takes it; the scenario file
   (modules by ID and version, seed, ticks, settings, assertions by selector; scripted commands are added by
   `m2-play-sessions`) with refusal of unknown modules; `econ run` writing `runs/<id>/` with `report.json` (each
   system's time attributed to its module), `log.jsonl` and optional `trace.json`, exit codes and bounded
   output; hitch capture with a writer that flushes as it goes (M0 follow-up); `econ help --json`; `econ
   sweep` with an aggregated report and `sweep-load`; TestMod's scenario run in-process. Proves part of
   **Visibility**. Needs on main: `m1-world-schedule`, `m1-table-stores-hashing` (hash trail); `m1-jobs` (the
   sweep tasks); `m1-acceptance` (`core-load` as a scenario file, `sweep-load`). Depends on —.
4. `m2-commands-events` (feature): actions; command types registered by modules with payloads through the binary
   generator; the world's queue of commands by target tick; validation and rejection events; ordering by
   (player slot, sequence); sim events in a fixed order; outbound events at `Publish`; tunables held in a
   store and changed only by command; `command-load`; TestMod's command, event and tunable. Proves no exit
   criterion alone. Needs on main: `m1-world-schedule`, `m1-table-stores-hashing`; `m1-entities` (commands
   and actions that spawn or target entities); `m1-acceptance` (`command-load`). Depends on `m2-binary-format`.
5. `m2-play-sessions` (feature): in `Economicon.Net` the transport interface and the loopback transport; in
   `Economicon.Session` the one-player session with next-tick application, every `econ run` world running
   inside it; the command log every run records; scripted commands per player slot in the scenario file;
   the multi-slot synthetic scenario; the session budget; TestMod's command scripted in its scenario. Proves
   part of **Record and replay** (with `m2-replays`). Needs on main: `m1-world-schedule`,
   `m1-table-stores-hashing`; `m1-acceptance` (the budget task). Depends on `m2-commands-events`, `m2-run-reports`.
6. `m2-multi-peer-checks` (feature): N peers in one process over loopback with peer 0 ordering turns for tick
   T+k; hash comparison at every checkpoint with the tick and store named on a mismatch; refusal of tier A
   worlds and of differing module lists; `econ run --peers N`; the CI job running every shipped scenario
   file as 2 and 4 peers on all three operating systems; `peers-load`; TestMod's scenario as several peers
   in-process. Proves **Many peers**. Needs on main: `m1-table-stores-hashing`, `m1-jobs`; `m1-acceptance`
   (`peers-load`). Depends on `m2-play-sessions`.
7. `m2-snapshots` (feature): in `Economicon.Persistence`, a first task measuring the boundary copy on
   `autosave-load`'s stores; the snapshot of every store and entity table in M1's byte form, with the ID
   table and the world state outside stores (allocator read-back and restore, random root, tick, the world's
   command queue, written marks); the Brotli or Deflate benchmark and chunked compression; the background
   worker the host hands in, with progress reporting; restore and the continuation check without a session;
   `autosave-load` with its allocation and collection report; TestMod's stores in snapshots. Proves
   **Autosave** and part of **Continuing a loaded world**. Needs on main: `m1-table-stores-hashing`,
   `m1-entities`; `m1-jobs` and `m1-acceptance` (the `autosave-load` task). Depends on `m2-binary-format`,
   `m2-commands-events` (the command-queue task only).
8. `m2-saves` (feature): the save file (snapshot, metadata, format version, the commands received for later
   ticks and the session's per-slot sequence numbers and turn); remapping through the ID table on load,
   proven with a test-only module that registers its stores in another order; per-store versions and
   migrations (TestMod's version 1 to 2); refusal listing missing modules and of a newer format version;
   loading on the background worker with progress; fuzzed, size-limited loading; the load budget; the
   continuation check with commands, from a save. Proves **Saves** and the rest of **Continuing a loaded
   world**. Needs on main: all of M1. Depends on `m2-snapshots`, `m2-play-sessions` (the session-state and
   continuation tasks).
9. `m2-replays` (feature): the replay file (initial snapshot or seed, engine version, module list, command log,
   checkpoint hashes), recorded by every `econ run`; the per-store hash interval (every tick in debug, every
   N in release); `econ replay` verifying checkpoints, exiting 1 at the first differing checkpoint and
   refusing a different engine version or module list; replays with 1 and 8 threads; the CI check that the
   NativeAOT build replays the regular build's recording; the replay budget; TestMod's command replayed.
   Proves **Record and replay**. Needs on main: all of M1. Depends on `m2-play-sessions`, `m2-snapshots`,
   `m2-binary-format`.
10. `m2-diff-bisect` (feature): `econ diff` per store, entity and field with `pack:name` and paging; `econ
   bisect` from two run folders or replays (checkpoint trails, then one re-simulation per run, then a diff at
   the first differing tick); the desync demo module in the binary's catalog and its three scenario files;
   the no-divergence case; the bisect count and diff budget; TestMod's stores in diffs. Proves **Desync found
   automatically**. Needs on main: all of M1. Depends on `m2-replays` (bisect); the `diff` tasks need only
   `m2-snapshots`.
11. `m2-invariants-bundles` (feature): invariants registered by modules, checked every N ticks in debug runs;
   M1's overflow failures reported as invariant failures; failed invariants, failed assertions and engine
   errors in a tick write a failure bundle (replay, the snapshot before the failure re-simulated at bundle
   time, last log lines flushed on failure, hash trail); `econ replay <bundle>` reproduces the failure; the
   invariant budget; TestMod's invariant. Proves the bundle part of **Visibility**. Needs on main:
   `m1-world-schedule` (registration and checks); `m1-acceptance` (the budget task). Depends on `m2-replays`,
   `m2-run-reports` (the bundle tasks).
12. `m2-queries-watches` (feature): the query form (extending the scenario assertion selector); state queries on
   stores, entities and metric series from a live world, as bounded JSON with totals and paging; the same
   from a snapshot and `econ inspect`, with the run option that keeps a snapshot in the run folder; `econ
   inspect --image` for a grid store; watches in debug runs logging each change of a chosen entity or field
   with tick and system; the query and watch budgets; TestMod's stores in queries and images. Proves the
   query part of **Visibility**. Needs on main: `m1-table-stores-hashing` (live store queries and the
   1,000,000-row query budget), `m1-entities`; `m1-acceptance` (the watch budget). Depends on `m2-snapshots`
   (snapshot queries, `inspect`, the snapshot query budget), `m2-field-images` (`--image`), `m2-run-reports`
   (`inspect` as a verb and the selector).
13. `m2-control-api` (feature): the listener in `Economicon.Net` (loopback socket and a named pipe limited to the
   current user on each OS); JSON-RPC parsing in `Economicon.Session` (size-limited, fuzzed) with the token
   checked on every request; `econ serve` as the first host, making the token and the background worker;
   methods step, run to tick, query, watch, field image, snapshot, set tunable, submit command; the serve
   budget; TestMod's tunable set over the API. Proves **Claude at the controls**. Needs on main: all of M1.
   Depends on `m2-commands-events`, `m2-play-sessions`, `m2-run-reports`, `m2-snapshots`, `m2-queries-watches`,
   `m2-field-images`.
14. `m2-tooling-acceptance` (feature): runs every *Done when* proof at full size on the owner's PC and in CI,
   records the M2 suite's baselines, checks the TestMod items end to end, checks `econ help --json` against
   every verb, and keeps `tradegame-game` green. Proves the first and last *Done when* items and **Mods**.
   Needs on main: all of M1. Depends on all of the above.

### Parallel lanes
Up to five autopilots run at once in total (owner, 2026-12-09), each in its own worktree; M1's remaining
lanes keep their slots, and M2 lanes take free slots in the order below. Merging to `main` follows the
dependencies above, but a child may **start** before they are merged when most of its work does not need
them:
- **First, before any M2 lane:** the orchestrating session puts empty `Economicon.Persistence` (tier L),
  `Economicon.Net` (no tier) and `Economicon.Session` (tier L) projects, each with its test project and
  following the dependency rule, on `main`, as was done for `Economicon.Sim` in M1. No child creates them.
- **Start before M1 is fully merged:** `m2-binary-format` (reader, writer, limits and fuzz tests first; the
  generator tasks wait on `m1-determinism-analyzers`) and `m2-field-images` (rasterizer and encoder over plain
  arrays first; the grid-shape and grid-store tasks wait on `m1-table-stores-hashing`).
- **Start once `m1-world-schedule` and `m1-table-stores-hashing` are on main:** `m2-run-reports` (the sweep tasks
  wait on `m1-jobs`; the `core-load` scenario file and `sweep-load` on `m1-acceptance`) and `m2-commands-events`
  (entity tasks wait on `m1-entities`, payload tasks on `m2-binary-format`, `command-load` on `m1-acceptance`).
- **Start once `m1-entities` is on main:** `m2-snapshots` (the command-queue task waits on `m2-commands-events`;
  the `autosave-load` task on `m1-jobs` and `m1-acceptance`) and `m2-queries-watches` (live queries and watches
  first; snapshot queries, `inspect` and the snapshot query budget wait on `m2-snapshots`; `--image` on
  `m2-field-images`; `inspect` as a verb on `m2-run-reports`; the watch budget on `m1-acceptance`).
- `m2-invariants-bundles` may start its invariant and overflow tasks once `m1-world-schedule` is on main; its
  bundle tasks wait on `m2-replays` and `m2-run-reports`, its budget on `m1-acceptance`. It takes a lane only when
  no child above can use it.
- `m2-play-sessions` may start its transport task once the empty projects are on main; its other tasks wait on
  `m2-commands-events` and `m2-run-reports`, its budget on `m1-acceptance`.
- `m2-saves` starts once `m2-snapshots` is on main; its session-state and continuation tasks wait on
  `m2-play-sessions`.
- `m2-multi-peer-checks`, `m2-replays` and `m2-control-api` start when the children they depend on are on main;
  `m2-diff-bisect` may start its `diff` tasks once `m2-snapshots` is on main, and its bisect tasks wait on
  `m2-replays`. `m2-tooling-acceptance` starts once everything else is.

A task that needs another child's work merges `origin/main` first. If that work is not on `main` yet, the
task is marked blocked with the reason "waits on `<child>` reaching main" (not an owner question); the
orchestrating session restarts the autopilot when it lands. No child's dependencies lead back to itself, so
no two lanes wait on each other. Speed budgets measured while other lanes run are judged as measured: a pass
stands; a miss is re-measured once the PC is quieter before it counts.
