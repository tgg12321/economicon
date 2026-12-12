# Exact replays of any run

## For the owner
**What changed for you:**
- Every run now leaves a recording that plays back exactly
- A changed recording names the first moment it went different
- Recordings from another version or other mods are refused

**Before you merge:**
- Three speed checks were already over budget before this work; nothing here touches them

## Details

### What was built

A run now writes a recording beside its other files, and a recording plays back on its own. Thirteen tasks,
all passing; `work/m2-replays/progress.md` holds the decision record for each.

- **The per-store hash interval (T1, T13).** `WorldBuilder` gained three settings and `ModuleBuilder.HashEvery`:
  a development run hashes every store every tick, a release run hashes each store every N ticks, and a store
  registered by any module (so by a mod) can name its own interval. The old `World.HashInterval` was the
  checkpoint trail's interval all along and is now `CheckpointInterval`, so the two are separate names.
  A store not written since its last hash is still not rehashed. Every bench and trail host that leaves the
  store access check out now leaves the per-store hash out with it, so the release cadence is the one the
  budgets are measured on.
- **The replay file (T2, T3, T9).** `Economicon.Persistence` records a replay as a world runs: the seed or a
  snapshot start, the ten world inputs that change state, the simulation version, the module list with
  versions, the command log's bytes exactly as `commands.ecmd` holds them, and the checkpoint hashes. Format
  version 1, head plus tagged chunks, so a later section (M3's content fingerprint) is addable; an unknown
  chunk kind is stepped over and an unknown *format* version is refused naming both. Documented in
  `docs/formats/replay-file.md`, listed by `econ help --json`, frozen in two goldens.
- **Reading is bounded (T4, T12).** Reading happens under limits the caller passes in, never constants
  (`ReplayReadLimits`). A truncated file, a corrupted section, bytes after the end, an over-limit section and
  all nine world inputs out of range are each refused with `ByteFormatException` naming where. Two CsCheck
  fuzz runs — one over the reader, one all the way through building the run — raise only documented refusals
  and never hang: 100,000 cases each in the slow tier, a sample in the fast tier.
- **Every run leaves one (T5).** `econ run` writes `replay.erpl` into the run folder through one call for any
  world a run plays, so a swept world's replay is written the same way (one per world). A run that fails — a
  failed claim or an engine error in a tick — still leaves its replay up to the failure. Recording allocates
  exactly 0 bytes a tick on the sim thread and the tick workers.
- **`econ replay` and the public call (T6, T7, T11).** `econ replay <replay>` rebuilds the world from the
  replay alone through the one entry point that takes a module catalog, feeds it the logged commands and
  checks every checkpoint: exit 0 when all are equal, 1 naming the first differing tick with both hashes, 2
  for a file it cannot use or a recording with nothing to compare, 3 for an engine error naming the tick and
  the system. `--json` reports the version, modules, seed, ticks, checkpoints compared, the first differing
  tick and the time taken. The public call takes `Func<NamespacedId, IModule?>`, can stop after a given tick
  and hand back the world, and can hash every store every tick — the shape `m2-diff-bisect` and
  `m2-invariants-bundles` were promised.
- **Refused when recorded on something else (T7).** Another simulation version, a missing module, an extra
  module, a module at another version, or a module the catalog lacks: refused before any tick with exit 2 and
  a message naming what differs with both values, from the CLI and from the public call alike. The regular and
  native builds of one commit share the version number, so they count as the same engine.
- **A mod reaches all of it (T8).** In-process tests with TestMod in the catalog, through the public API only:
  its scenario records and replays to equal checkpoints at 1 and 8 threads, its rejecting command is rejected
  the same way in the run and the playback with the rejection in both reports, its store's own hash interval
  is honoured, and its replay is refused when TestMod is missing or at another version.
  `git grep -in testmod -- src/` prints nothing: no engine file names it.
- **Budget and CI (T10).** `econ bench` has `engine:core-load-replay` (1,000 ticks of `core-load` on 8 worker
  threads, recorded then replayed in one process, both times, their ratio and bytes per tick in `--json`),
  with its first baseline for the owner's PC committed. CI's NativeAOT job records every shipped scenario with
  the regular build and replays each one with the native binary, failing if a replay is missing or exits
  non-zero.

### How to see it working

```
dotnet run --project src/Economicon.Cli -- run scenarios/turn-order.json --runs <folder>
dotnet run --project src/Economicon.Cli -- replay <folder>/<run>/replay.erpl --json
dotnet run --project src/Economicon.Cli -- replay <folder>/<run>/replay.erpl --threads 8 --json
dotnet run --project src/Economicon.Cli -- help --json          # the replay file among the formats
dotnet run --project src/Economicon.Cli -- info --json          # the simulation version a replay records
dotnet run -c Release --project src/Economicon.Cli -- bench engine --json
```

### The final adversary verdict

**Round 2: SHIP, no finding.** Round 1 (verdict FIX FIRST) found five things; four became tasks T11, T12 and
T13, all passing, and the fifth was recorded. Round 2 re-ran round 1's own probes at the branch head and every
one now refuses correctly, and it could not break any fix again: forcing the zero-checkpoint guard false fails
three tests, deleting the "every checkpoint compared" clause fails one, removing the nine world-input floors
fails ten, removing the new `ByteFormatException` catch fails two, and flipping the four bench hosts' cadence
back fails two. Its own fast gate in its worktree was green in 53.9 s with the same twelve notes and no new
one, and `git diff` over `benchmarks/`, `quality/`, `.github/`, `scripts/`, `.claude/`, `docs/agents/` and
`CLAUDE.md` since round 1 is empty: no check was weakened to get green.

**Disagreements:** none. One thing stays unproven rather than disputed — goal.md's Gates ask for the full
check in `../tradegame-game` built against this worktree, and building there is a write outside this repo,
which is blocked. The evidence that stands is that the game repo references only `Economicon.Core` and names
none of the renamed members, so the `World.HashInterval` → `CheckpointInterval` rename cannot reach it.

### Assumptions

None. `work/m2-replays/questions.md` is empty: nothing was parked and nothing fell outside goal.md's
*Agents decide*, so every choice is a decision record below.

### Decision records (progress.md)

- **T1** — how a store's hash interval is set: three `WorldBuilder` settings plus `ModuleBuilder.HashEvery`, a
  store not hashed this tick contributing its last hash, and the checkpoint trail renamed apart from it.
- **T2** — what identifies the engine version: a hand-raised `EngineInfo.SimulationVersion`, so the regular and
  native builds of one commit agree and a golden does not go stale on every commit.
- **T2** — the file's layout: head plus tagged chunks, `replay.erpl`, the command log's bytes embedded exactly.
- **T2** — the exit code for "recorded on something else": 2, for `m2-invariants-bundles` and
  `m3-schema-session-checks` to reuse.
- **T3** — which world inputs are recorded: the ten that change state or decide which commands are accepted.
- **T3** — how the log is embedded byte-identically: a wrapper, one chunk per `CommandLogWriter` write.
- **T3** — an unknown chunk kind is stepped over, not refused; an unknown format version is refused.
- **T3** — a replay does not store its tick count; it is derived, so a run checkpoints its closing tick.
- **T4** — the read limits chosen and the replay size they allow (about 3M ticks, now stated in the format doc).
- **T4** — the chunks are read in two passes over bytes already in memory.
- **T5** — one command log reaches both the replay and `commands.ecmd` by construction, not by two writers.
- **T5** — `econ sweep` keeps a replay per world, which the shared path already does with no sweep-specific code.
- **T6** — a caller supplies modules as `Func<NamespacedId, IModule?>`: one argument, nothing to implement.
- **T6** — what makes `econ replay` exit 1: a checkpoint walked past in silence is not a pass.
- **T6** — the CLI measures the playback's time, in whole milliseconds, so the golden is stable.
- **T7** — an "extra module" is compared against the caller's optional declared list.
- **T7** — `--json` carries the refusal on the output and the message on the error output in both modes.
- **T8** — a playback tallies its own rejections, bounded at 64, the same bound a run's report uses.
- **T8** — the test mod's floor is hashed every fourth tick.
- **T9** — a snapshot start travels as chunk kind 3, format version still 1.
- **T9** — the snapshot's chunks are 256 KiB and are read under a new `MaxSnapshotBytes` limit.
- **T9** — a snapshot start is parsed at read, with all untrusted-byte validation in one place.
- **T9** — a checkpoint before the snapshot's tick is refused at read.
- **T9** — the golden freezes the snapshot section described, not its raw bytes.
- **T9** — `econ replay` names the tick a replay starts from.
- **T10** — the replay scenario is measured against `engine:core-load-run-report`, so both numbers come from
  one pass; reading the file and building the world are setup, outside both measured times.
- **T10** — `nightly.yml` needs no change: the scenario is in `Scenarios()`, so the nightly pass has it.
- **T11** — a recording with nothing to compare exits 2, the same code as "recorded elsewhere".
- **T12** — a replay's world inputs are bounded above by a caller-passed ceiling, not a constant.
- **T12** — the damaged-file tests build their damage by patching bytes, as a disk does.
- **T13** — the release cadence changes no number here and no hash, now measured rather than assumed.

### Notes for review, with their reasons

Twelve notes, every one reasoned in progress.md; none is a failure.

- Four tests renamed — `Advance_WithAHashIntervalOfFour_...`, `Build_ByAHostThatNamedNoHashInterval_...`,
  `Build_WithAHashIntervalAndCapacity_...`, `Build_WithAHashIntervalUnderOne_...` — each for the setting it now
  names (`CheckpointInterval`), same assertions (T1).
- `.github/workflows/ci.yml : changed (CI)`: one step added to the `native-aot` job, the native replay of every
  shipped scenario. No step removed and none allowed to fail (T10).
- `src/Economicon.Core/PublicAPI.Unshipped.txt`: declares `EngineInfo.SimulationVersion` (T2).
- `src/Economicon.Sim/PublicAPI.Unshipped.txt`: declares `ModuleBuilder.HashEvery`, three `WorldBuilder`
  settings and three `World` properties, and removes the two `HashInterval` members (T1).
- `src/Economicon.Persistence/PublicAPI.Unshipped.txt`: declares the replay writer, reader, the playback call
  and the read limits (T3, T6, T12).
- `tests/Economicon.Cli.Tests/ReplayJson.verified.txt` and `ReplayRefusedJson.verified.txt`: the new verb's
  output and its refusal, pinned (T6, T7).
- `tests/Economicon.Persistence.Tests/Replay.Bytes.verified.txt` and `Replay.SnapshotBytes.verified.txt`: the
  file's byte form and its snapshot section, frozen (T3, T9).

`benchmarks/baselines.jsonl` gained exactly one line, the new scenario's first baseline for the owner's PC
(1,971,000 ns median); the writer re-sorted the file, which moved `presentation:input-frame` into place. No
existing baseline's numbers changed and no budget was loosened.

### Measurements

`engine:core-load-replay` on the owner's PC in Release (Ryzen 9 9950X3D, x64, 16 logical processors, under the
agent job's mask): median 1,953,100–2,008,500 ns against its 1,971,000 baseline (−0.9% to +1.9%), p99
2,215,300–2,233,700, max 2,480,300, **0 bytes allocated**, 0 hitches, 1,301 ticks played and 1,401 checkpoints
compared from a 29,550-byte replay. The paired run the nightly job uses, `--against HEAD~1`: **31 of 31 within
the 5% tolerance, exit 0**, every median ratio between 0.954 and 1.009.

Three scenarios are over budget on this machine and were before this goal: `engine:content-read` (324 ms
against 300 ms, content loading, no world), `engine:jobs-load-1-thread` (p99 6,918,600 ns against 6,900,000,
the scheduler, no world) and `engine:publish-load` (its view adds 625,600 ns over the 500,000 it may add). The
diff touches no content, scheduler, publish or view source, and the paired run above holds all three equal to
the commit before this work.

### Parked questions

None.

### Follow-ups (not tasks)

- The "every checkpoint compared" verdict lives only in `ReplayCommand`, not on `ReplayedRun`, so a non-CLI
  caller has to check it itself.
- `ReplayedRun.TheWorldOf` never sets the hash cadence or the store access check, so a playback always builds
  its world with both development switches on. The replay budget passes either way, but a game playing a
  recording back pays for both and the scenario would not see it.
- Flipping only `CoreLoadWorlds` and `CoreLoadTrail` back to hashing every store every tick fails no test (no
  test reads either host's cadence, and at a checkpoint every tick the trail bytes are identical). Inert today,
  but those two lines can come undone silently.
- The fast tier's share of the playback fuzz is thin for one damage class: with all nine input floors removed,
  only the 100,000-case slow run caught it.
- Both fuzz tests' count thresholds run on a random CsCheck seed (the pre-existing reader fuzz's pattern), so
  an unlucky seed could flake them.
- With `--json`, the three newly reachable "cannot play this back" refusals print a plain line on the error
  output and no JSON, the pre-existing shape for an unreadable file, while the "recorded elsewhere" refusal
  does answer in JSON.
- `engine:core-load-replay`'s `replayReadNanoseconds` and `worldBuiltNanoseconds` are setup outside the
  measured tick and are not budgeted; easy to misread in the JSON.
- The engine suite's scenario list and the slow baseline test's list are kept in step by hand; the test could
  record a zero baseline for every scenario the suite reports instead of naming them.
- `ReplayCommand` never passes a declared module list, so the "extra module" refusal is reachable only from the
  public call.
- The command log is still absent from `econ help --json`'s format list although its document exists; the
  replay is now in that list and the log could sit beside it.

### Checks

- `pwsh -NoProfile -File scripts/check.ps1 -Full` on the goal branch, with main merged in: build 33.1s, tests
  (all) 659.7s, guard scan 3.0s — **GREEN in 695.8s**, with the twelve notes above.
- CI on the branch head: **all five jobs green** (the three OS checks, the NativeAOT job with the native replay
  step, and the hash comparison job).
- Main was merged into the branch before the pull request (progress.md, *Merging main before the pull
  request*). The run before it had the pre-existing windows runner-timeout failure, whose fix was already on
  main and is now on this branch; one file conflicted, a test list, resolved to the union both sides need.
