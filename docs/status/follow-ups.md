# Known follow-ups, ranked

_Maintained by the orchestrator. Last updated 2026-12-17._

Collected from the engine audit of 2026-12-13, the follow-up sections of every `summary.md` on `main`, and
the owner questions still open. Ranked by risk to the engine's correctness first, then by what unblocks the
trading game's port onto the engine, then by CI reliability and speed headroom. "Tracked" names the goal
(a folder under `work/`, or a child named in an epic's Breakdown) that will close it; "untracked" means no
goal owns it yet. Items already fixed on `main` are left out. Where things stand: [readiness.md](readiness.md).

## Engine correctness
1. **A failed tick leaves a half-changed world** that can be retried and snapshotted; writes stay and run
   again, IDs taken stay taken, a command that always throws retries forever, and a spawn past the entity cap
   frees IDs without rolling back (audit 2; `m2-commands-events`, `m1-entities`, `m2-snapshots`). Wrong
   state can be saved and replayed. Tracked: `m2-faulted-world` (approved 2026-12-14: a failed world stops
   until restored from a save). The spawn-past-the-cap rollback is not in its scope; untracked.
2. **Saves must check how stores relate**, not each alone, and crafted snapshot bytes (wrong row counts,
   free lists, archetype grouping) can restore an inconsistent world (audit 4; `m2-snapshots`). Saves are
   untrusted input. Tracked: `m2-saves`.
3. **Empty, default or colliding IDs are accepted at registration** (random streams, table stores, systems,
   parts, command types) (`m1-rng-ids`, `m1-table-stores-hashing`, `m1-world-schedule`,
   `m2-commands-events`). Two mods could silently share state or random draws. Untracked.
4. **Determinism holes the build does not catch**: turning `InvariantGlobalization` off; `Keys.CopyTo`
   without a sort; some culture calls (`m1-determinism-analyzers`). Each can make machines disagree with a
   clean build. Untracked. (A copied `RandomSource` is now ECON0106; `Fixed64.GetHashCode` folds its own bits.)
5. **Replay's "every checkpoint compared" verdict lives only in the CLI**, and playback always runs with the
   development switches on (`m2-replays`). A game replaying through the public call can miss a mismatch.
   Untracked; `m2-diff-bisect` will call the public replay.
6. **Overflow-checked arithmetic is not switched on for lockstep code** (`m1-fixed-math`); an overflow wraps
   instead of failing. Owner's call (cost measured in that summary). Untracked.
7. **A mod cannot repair a base def's broken reference** by redeclaring it; the whole load faults
    (`m3-defs-database`). Untracked.
8. **Frames never overlap the graphics card**, and the heavy-frame timing test fails under the full gate's
    load (audit 5; `m4-render-core`). Tracked: `m4-frame-pacing` (new).
9. **Unbounded inputs**: a scenario order's payload, generated readers with no length limit, mod manifest
    dependency lists, log lines per tick, huge sweep ranges (`m2-play-sessions`, `m2-binary-format`,
    `m3-pack-dependency-versions`, `m2-run-reports`). Mod data could exhaust memory. Untracked.
10. **Duplicate JSON keys pass** in scenario files and escaped pack member names; a path outside a pack
    reports "not found" instead of its real error; zip packs are not thread-safe (`m2-run-reports`,
    `m3-content-packs`). Untracked.

## Unblocking the trading game's port
11. **No public floating-point ("tier A") store path**; double tables are refused, and the planet code needs
    them (audit 6). Blocks the planet port. Untracked.
12. **Snapshot paging**: the owner chose independent chunks and snapshot form 2 on 2026-12-14 (audit 3).
    Tracked: `m2-queries-watches`.
13. **A world built from content**: worlds do not yet get the defs database. Tracked: `m3-world-content`.
14. **Cross-module access is half-defined**: a mod cannot read another module's component by ID; components
    cannot hold bool, enum or nested structs (`m1-entities`, `m1-table-stores-hashing`). First friction for
    real content. Untracked; `m3-world-content` is closest.
15. **No program uses the engine end to end** (audit 7). Tracked: `example-consumer` (new).
16. **The CLI cannot check a pack's defs** (`econ content validate` says "not checked") and there is no mod
    loader (`m3-defs-binding`, `m3-defs-database`). Tracked: milestone 6 (no goal yet).
17. **Costs at the trading game's size**: hashing every store each tick (6.8 ms at a million entities), the
    publication copy, def lookups at 320,000 defs (`m1-entities`, `m4-publication`, `m3-defs-database`).
    Untracked; re-measure at its scale.
18. **The trading game's CI lives in the game repo** (owner, 2026-12-17, `m2-tooling-acceptance` Q2):
    `tgg12321/tradegame-game` `.github/workflows/check.yml` runs the game's own full gate
    (`pwsh scripts/check.ps1 -Full`) on every push and pull request against the engine commit pinned in the
    game's `engine-version.txt`, with the engine checked out as the sibling folder `economicon` the game walks
    up for; a nightly run (06:17 UTC) and a manual run do the same against engine `main`, so a coming break
    shows up before the pin moves. No engine workflow checks out the game, and the engine needed no secret or
    visibility change. Proved by `gh run view`: green 50120562519 (push, 1m2s) and the controlled red
    50120863564 (a deliberately failing game test; the `Full gate` step exits 1), with green 50121157457 on
    the game's `main` once the job's own branch merged. The game still takes package versions from that engine checkout
    (`m0-build-guarantees`), which is what the job proves works. Tracked: `m3-acceptance` for the engine side
    of a version bump.

## CI reliability
19. **Known flaky tests** (`ScratchFolderTests`, a failed-tick allocation test, a publication race, fuzz
    thresholds on a random seed, two fuzz tests timed on the wall clock). Each red run costs a lane time.
    Untracked.
20. **Benchmarks share fixed temp folders** and the temp folder is never cleaned; two checks at once wipe
    each other (`m3-content-packs`, `m2-commands-events`). Untracked.
21. **The stored speed baselines are not a protected file**, so an agent could re-record one quietly
    (`m1-measurement`). Owner file. Untracked.
22. **The shipped build is barely benchmarked**: `econ bench` never runs from it, it is proven on Linux only,
    and two maths budgets miss in it (`m1-measurement`, `m2-binary-format`, `build-modes`). Untracked.
23. **macOS holds the drawing tests out of the gate** (`m4-gpu-spike`). Tracked: `m4-sample-ci`.

## Speed headroom and ergonomics
24. **Budgets at or past their limit on the owner's PC** (content read 324 of 300 ms, publish 626 of 500 µs,
    sprites median about 3.5 to 3.9 of 4 ms, the slowest `core-load` tick on a busy PC), and `econ bench`
    cannot say the PC was busy. Tracked for frames by `m4-frame-bench`; untracked for the sim.
25. **`econ bench` cannot run one scenario alone**, so every re-measure runs the whole suite. Untracked.
26. **A snapshot's command-queue copy allocates 108 KB** on the sim thread when the queue grows
    (`m2-snapshots`). Untracked.
27. **Nothing in a world is visible from the CLI yet** (stores, entities, command types). Tracked:
    `m2-queries-watches`, `m2-control-api`.

## Owner decisions open
34. `m3-defs-binding` Q1: may generated code for a mod's own def types skip two determinism checks? A "no"
    breaks a mod's own def types.
35. Two agent rule files describe the past (determinism rules as review-only; "until `econ bench`
    exists") (`m1-determinism-analyzers`, `m1-measurement`). Owner files; agents read them every session.
36. Older test-time-limit questions (`m1-ci-hash-compare`, `m4-platform-input`, `m4-publication`) were
    settled by fixes on `main` but are not marked answered in their files.
37. The engine is large for what has been exercised end to end (audit 8): new machinery should show a current
    consumer need. Guidance, not a task.
38. **Speed readings depend on what ran before them**: settled by `speed-test-isolation` (2026-12-26). A suite
    run now measures every scenario in a child econ of its own, one at a time, and no baseline had to be
    recorded again: a row measured alone keeps the identity the committed rows are stored under. What the
    measurement on the owner's PC showed is that on a quiet machine the ordering effect is not there to find -
    the readings that looked like it track what else ran on the PC, and they appear either way - and that the
    isolation costs about a sixth of the suite's wall time. Left: whether to record the stored numbers again,
    most of which the engine has since outrun (`work/speed-test-isolation/questions.md`, Q4), and whether the
    sixth of wall time is worth keeping now that the effect it buys protection from is unproven on a quiet PC.
