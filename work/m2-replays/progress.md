# Progress

## 2026-12-12 — Planned 10 tasks

Planned from `goal.md` (approved, feature, parent `m2-commands-persistence`). The ten *Done when* items are
copied verbatim into `plan.json`'s `outcomes`; every task's acceptance criteria trace back to one of them.

**Why 10 tasks and not 8.** goal.md's *Approach* sketches eight steps and its *Risks and unknowns* asks for the
research spike, the format, the verb, the refusals and the CI check as separate tasks for context size. Three
*Approach* steps carry more checkable behaviour than one 30–45 minute session can hold:

- step 2 (the format) splits into the spike plus the engine-version and exit-code decisions (T2), the writer,
  reader, document, golden and listing (T3), and the bounded, fuzzed reader with its three refusals (T4), which
  is a whole *Done when* item of its own;
- step 7 (the budget and TestMod) splits into the three TestMod proofs (T8) and the bench scenario with its
  baseline and the nightly job (T10);
- the NativeAOT CI replay check (step 6) is small on its own and needs the same verb and run-folder replay as
  the bench scenario, so it rides with T10 rather than taking a session to add one workflow step.

That keeps every task at five acceptance criteria or fewer, each a vertical slice that leaves the repo green.

**`m2-snapshots` is on `main`, so nothing in this goal is blocked.** goal.md was written while it was still on
its branch and marks the snapshot-start item **[waits]**. Checked this session:
`git log --oneline main -1 -- src/Economicon.Persistence/WorldSnapshot.cs` gives `a1c8481 feat: write a snapshot
as compressed chunks and read it back`, and `git merge-base --is-ancestor a1c8481 main` succeeds; no
`goal/m2-snapshots` branch remains locally or on origin, and `work/m2-snapshots/plan.json` has all 12 tasks
passing. T9 is therefore planned as an ordinary task with `blocked_by: null`, still ordered late because it
builds on the format (T3) and the replay call (T6), per *Approach* step 0's "waiting work is planned after
every task that needs nothing new".

**Risks placed early.** The two risks that could change the shape of everything else sit in T1 and T2: the
hash-interval split (today `WorldBuilder.HashInterval` is one number, set from the scenario's checkpoint
interval and read at `World.Tick.cs:75`, so separating debug hashing from the checkpoint trail must move no
committed hash trail — T1's last criterion lists anything it does move) and what identifies the engine version,
which decides how often a committed replay golden goes stale. Thread-count leakage is proved in T6 (1 and 8 in
both directions) and again in T8 for a mod; the tight 1.1 × budget is measured in T10, which reports both parts
so a miss shows where.

**Owner files the plan expects to change**, each narrow and with a one-line reason here when it happens:
`PublicAPI.Unshipped.txt` in `Economicon.Sim` (T1), `Economicon.Core` (T2) and `Economicon.Persistence`
(T3, T6); `.verified.*` goldens for `econ info --json` (T2), the replay byte form and the `econ help --json`
format listing (T3, T7, T9), `econ run --json` and `report.json` (T5) and `econ replay --json` (T6);
`benchmarks/baselines.jsonl` for the replay scenario's first baseline on the owner's PC, and `ci.yml` /
`nightly.yml` for the native replay check and the nightly bench (T10). No process file is touched.

No question is parked: every choice this goal leaves open is listed under *Agents decide*, and each one is the
first acceptance criterion of the task that makes it (T1, T2, T4, T5, T6, T9).

## 2026-12-12 — T1 the checkpoint trail, the per-store interval, and the debug switch

`WorldBuilder.HashInterval` was one number doing two jobs: it chose which ticks the hash trail records *and*
how often a store's hash is taken. T1 splits it into three settings and a per-store override:

- `WorldBuilder.CheckpointInterval` (the old name's job, renamed, default 1): which ticks
  `World.HashTrail` records. A checkpoint hashes **every** store, whatever its own interval.
- `WorldBuilder.StoreHashInterval` (new, default 1): how often a store with no interval of its own is hashed
  *between* checkpoints.
- `WorldBuilder.HashesEveryStoreEveryTick` (new, default **true**, the `ChecksStoreAccess` pattern): forces
  every store's effective interval to 1, so every test and development run has every store's hash of every
  tick. A host turns it off for the runs players get and the runs a budget is measured on.
- `ModuleBuilder.HashEvery(IStateStore store, int ticks)` (new): a module asks for one store's own interval,
  for a store whose rows are many and whose writes are rare.

`World.Tick.cs` now records the trail on a checkpoint tick and otherwise calls `HashTheStoresDueAt(tick)`
(`World.Hashes.cs`), which walks `int[] _storeHashIntervals` — one entry per store, in the world's store
order, resolved once at build by `WorldBuilder.Refusals.cs:HashIntervalsOf` — and hashes the stores whose
interval divides the tick. Nothing is looked up and nothing is allocated on that path. New internal
`HashIntervalRegistration` carries (store, ticks, asking module) so a load error names both; new internal
`WorldStores.OrderOf(NamespacedId)` gives the place a store is held at (`Find` now uses it).

The old `HashInterval` name was removed rather than kept as an alias, so the compiler surfaced all ~35 call
sites; `src/Economicon.Cli` (`AutosaveLoad`, `CoreLoadTrail`, `EngineSuite.CommandLoad`,
`EngineSuite.CoreLoad`, `ScenarioRun`) and every test host were renamed. `EngineSuite.CoreLoadHashInterval`
became `CoreLoadCheckpointInterval`. No CLI JSON field carried the interval, so no JSON name changed.

**Evidence.** `pwsh -NoProfile -File scripts/check.ps1` → `GREEN in 22.9s` (build 7.6s, tests (fast) 13.1s,
guard scan 2.1s). New fixture `tests/Economicon.Sim.Tests/WorldStoreHashesTests.cs`, 16 tests, 84 ms, one per
criterion:

- criterion 2: `Advance_OfARunThatHashesEveryStoreEveryTick_HashesAStoreAtEveryTickThoughTheCheckpointsAreFarApart`,
  `Advance_OfARunWithAStoreHashIntervalOfThree_HashesAStoreEveryThirdTick`,
  `Advance_OfAStoreRegisteredWithAnIntervalOfItsOwn_HashesItAtThatIntervalAndTheRestAtTheWorlds`,
  `Advance_OfAStoreWrittenBetweenTwoOfItsOwnHashes_CatchesTheWriteAtItsNextHash`,
  `Advance_OfARunThatHashesEveryStoreEveryTick_HashesAStoreWithAnIntervalOfItsOwnEveryTickToo`;
- criterion 3: `Advance_WithAStoreNoSystemWritesWhileTheOthersAreWritten_HashesItOnceAndNoMore`;
- criterion 4: `Advance_OfARunThatHashesEveryStoreEveryTickAndOneThatDoesNot_RecordsTheSameHashesAtEveryCheckpoint`
  (both worlds built in one process, trails compared with `Trail.FirstDifference`, which gives `-1`);
- criterion 5: `Build_WithAStoreHashIntervalUnderOne_FailsNamingTheInterval(0,-3)`,
  `Build_WithAStoreAskedToBeHashedEveryFewerThanOneTicks_FailsNamingTheStore(0,-3)`, plus
  `Build_WithAnIntervalAskedForAStoreNoModuleRegistered_FailsNamingTheStore` and
  `Build_WithTwoIntervalsAskedForOneStore_FailsNamingTheStore`;
- the per-tick budget: `Advance_BetweenTwoCheckpoints_AllocatesNothing` (`Allocation.Measure`, 8 warm-up and
  64 measured ticks of a world with a store interval of 2 and an own interval of 3) → **0 bytes**.

**No committed golden moved** (criterion 5's "none expected"): `grep -rli hashinterval --include=*.verified.*`
finds nothing, and none of the 12 `.verified.*` files records a hash trail or a store interval.

**Looked at it through the CLI**, not only the tests. Two scratch copies of `scenarios/core-load.json` in
`tmp/t1/`, one with `checkpointInterval` 1 and one with 4, both 20 ticks:
`dotnet run --project src/Economicon.Cli -- run <scenario> --runs tmp/t1/runs --json` → both `"pass": true`,
20 ticks, 13 systems. Their `report.json` files: the every-tick run's `hashTrail` has 20 entries (ticks 0–19),
the 4-tick run has 6 at ticks 0, 4, 8, 12, 16, 19 (the last is the run's closing hash), and **the hashes are
equal at every shared tick** (tick 0 is `a9ab57c90cda3651` in both). That is criterion 4 end to end, with the
debug default pre-hashing the stores in between. The scratch folder was removed afterwards.

### Decision: how a store's hash interval is set, and how the checkpoint trail stays separate (T1, 2026-12-12)
**Options:**
- *One number, as today.* `HashInterval` keeps both jobs and a store's interval multiplies it. Rejected: a
  store whose interval does not divide the checkpoint interval would have the trail record a hash taken
  several ticks earlier, so the number two runs are compared by would depend on the cadence — the opposite of
  what a replay needs. Requiring every store interval to divide the checkpoint interval would fix that but
  makes a module's registration depend on a setting its host chooses, which a mod cannot see.
- *Three settings plus a per-store override (chosen).* The checkpoint hashes every store, so what the trail
  records never depends on an interval; between checkpoints the intervals decide only how much of a tick the
  rarely written stores cost. A debug switch defaulting to on keeps every test comparing per-tick hashes.
  Costs three settings on the builder instead of one, and a `int[]` of one entry per store on the world.
**Sources:** read this session — `src/Economicon.Sim/World.Tick.cs` close-of-tick block (the hash step runs
after the last system, design section 4.4); `src/Economicon.Core/TableStore.cs:184-213`, where `Hash()`
returns the hash it has when `_writtenSinceItsLastHash` is false and `HashCount` counts only real rehashes, so
hashing a store *early* is free and never changes what a later checkpoint records (design section 6);
`src/Economicon.Sim/SystemStoreAccess.cs:115-119`, where `Revoke` marks every store a system *declared* it
writes, which is why a store's own interval, not its write pattern, is what saves work; the existing
`ChecksStoreAccess` setting in `WorldBuilder.cs` as the pattern for a default-on development switch.
**Chosen:** the three settings plus `ModuleBuilder.HashEvery`. A module (so, a mod) names the interval of the
store it registered, next to the registration, in ticks and with no knowledge of the host's cadence; the host
names the two world-wide numbers and the switch. A module's mistake (an interval under 1, two intervals for
one store, an interval for a store nobody registered) is refused at build on **every** run, debug or not, so a
development run never hides a fault a player's run would hit.

**Reasons for the five "Notes for review" lines this change adds.**

- `Advance_WithAHashIntervalOfFour_RecordsOnlyEveryFourthTickAndHashesWhatWasWrittenInBetween` →
  `Advance_WithACheckpointIntervalOfFour_...`: renamed for the setting it now names, same assertions.
- `Build_ByAHostThatNamedNoHashInterval_GivesAWorldThatHashesEveryTick` →
  `Build_ByAHostThatNamedNoCheckpointInterval_GivesAWorldThatRecordsEveryTick`: same.
- `Build_WithAHashIntervalAndCapacity_GivesAWorldThatSaysBoth` → `Build_WithACheckpointIntervalAndCapacity_...`:
  same.
- `Build_WithAHashIntervalUnderOne_FailsNamingTheInterval` → `Build_WithACheckpointIntervalUnderOne_...`: same;
  the sibling refusal for the new setting is a new test in the new fixture.
- `src/Economicon.Sim/PublicAPI.Unshipped.txt : changed (the declared public API)`: the task adds
  `ModuleBuilder.HashEvery`, three `WorldBuilder` settings and three `World` properties, and removes
  `World.HashInterval` and `WorldBuilder.HashInterval`, which the file must declare.

**Three test setup changes, each because the debug default now pre-hashes stores**, not because an expectation
was weakened. Each of these tests asserts on `HashCount` or on a per-store written mark between checkpoints,
which is exactly what hashing every store every tick removes; all three now build their world release-style
(`hashesEveryStoreEveryTick: false`) with the same interval they had, and their expected values are unchanged:
`WorldHashTrailTests.Advance_WithACheckpointIntervalOfFour_...`,
`WorldSnapshotReadsTests` (line 108) and `WorldSnapshotTests.GetStore_OfEverySnapshottedStore_HoldsTheWrittenMarkTheWorldsStoreHas`
(via `SnapshotHost`, which gained the two new parameters).

**Follow-ups** (not tasks; nothing in this goal's *Done when* needs them):

- A snapshot carries each store's written-since-its-last-hash mark, so the hashing cadence changes a snapshot's
  bytes. Harmless today (a snapshot is compared with one from the same cadence), but T9's snapshot-start
  replay should write its cadence down beside the snapshot, or the mark should be left out of the bytes.
- `SystemStoreAccess.Revoke` marks every *declared* write, so a store a system declares but rarely writes is
  marked written every tick it runs in. A store's own interval is therefore the only lever on its hashing
  cost; marking only real writes would let the engine skip more, and is a change to the access checks, not to
  hashing.
- `HashTheStoresDueAt` walks every store to test one modulus each. At a few dozen stores that is nothing (the
  allocation test's 64 ticks show no cost), but a world with thousands of stores would want the stores grouped
  by interval at build.

## 2026-12-12 — T2: the replay format spike, the engine version, and the refusal's exit code

**What changed.** `EngineInfo.SimulationVersion` (a `public const int`, 1) is the number a replay records and
is refused on when it differs. `econ info` reports it: `--json` gains `"simulationVersion":1` after
`contractVersion`, and the human output gains a line saying a recorded run plays back only on a build of this
version. The three records below settle what T3 and T4 build; no replay code exists yet.

**Evidence.** `scripts/check.ps1`: `GREEN in 34.1s` (build 16.7s, fast tests 15.3s, guard scan 2.1s). Tests:
`EngineInfoTests.SimulationVersion_IsTheNumberThisBuildRecordsInEveryReplay` pins the number so a raise is a
deliberate edit to the test as well; `InfoCommandTests` (7 of 7) covers the `--json` golden and the human line;
the changed slow process test `EconProcessTests` (`InfoJson_...`, `Info_...`, 2 of 2, 292 ms) proves the
published build prints the same JSON. Looked at through the CLI, not only tests:
`dotnet run --project src/Economicon.Cli -- info --json` printed
`{"engine":"Economicon","contractVersion":0,"simulationVersion":1,"assemblies":[...],"jobThreads":15}`, and
`-- info` printed `Simulation version: 1 (a recorded run plays back only on a build of this version)`.

### Decision: what identifies the engine version a replay was recorded on (T2, 2026-12-12)

**Options:**
- *A number raised by hand when results can move* (`EngineInfo.SimulationVersion`). 0 A.D. does this: its
  replay head carries `engine_serialization_version`, a hand-maintained constant, not a build id. StarCraft II
  does the same in effect: the replay header's version struct carries `baseBuild`, and parsers switch on
  `baseBuild` alone — the patch-level `revision` does not select a decoder. Goes stale only when a change could
  really move a hash, so a committed replay golden survives ordinary commits, and JIT and NativeAOT builds of
  one commit record the same number because nothing in the build stamps it.
- *The build's own identity* (commit SHA via `SourceRevisionId`, or an informational version). Exact, needs no
  discipline, and is what Factorio effectively compares: a replay plays only on the version that made it, and
  the refusal names both versions. But every commit would change `info --json`, the committed replay golden and
  every scenario golden that quotes it, i.e. a re-record per commit, which the owner has to approve; and a
  build from a source archive has no SHA.
- *A fingerprint of the simulation assemblies* (module MVIDs, or a hash of the IL). Also exact and automatic,
  but moves on any edit to a sim assembly and on an SDK bump, so it is the second option's staleness with
  worse diagnosis, and reading `ManifestModule.ModuleVersionId` under NativeAOT is not a guaranteed surface.

**Sources:** 0 A.D. `ps/Replay.cpp` and `ps/Replay.h` (<https://sources.debian.org/data/main/0/0ad/0.28.0-3/source/ps/Replay.cpp>,
`.../ps/Replay.h>`): `CReplayLogger::StartGame` writes `engine_serialization_version` =
`PS_SERIALIZATION_VERSION` and a `mods` array of pathname+version into the first line's JSON; a missing `mods`
property is a hard stop, a mod-list mismatch only logs "Incompatible replay mods detected" and plays on, and
the serialization version is written but never compared on load. StarCraft II replay header: `icza/s2prot`
docs and the `s2protocol` crate's header struct and tests — major, minor, revision, build, **baseBuild** plus
a fixed signature, with `baseBuild` selecting the protocol. Factorio replay compatibility: forum threads
including staff answers — a replay runs only on its creating version, the message names both, and migration is
not planned.

**Chosen:** the hand-raised number. Determinism is the reason the number exists, and the number names exactly
the thing determinism cares about (can the same seed, content and commands give a different hash), which no
build id knows. The cost of the discipline is bounded: a forgotten raise does not corrupt anything, because
the replay still plays and its checkpoint hashes differ, which names the first tick that moved — strictly more
diagnostic than a refusal. The upside is the one the committed goldens need: `info --json` and the replay
golden change only when behaviour changes. The constant's comment says what raises it and what does not.
Unlike 0 A.D., this engine *compares* the recorded number and refuses before the first tick: the goal asks for
a refusal, and a silent warning is the failure mode 0 A.D. ships (its mod mismatch warns and plays).

### Decision: the replay file's layout, name and how its command log is read (T2, 2026-12-12)

**Options:**
- *A head of fixed sections, then one length-prefixed command-log section and one hash section, lengths written
  at close.* Simplest to read. But the lengths are unknown while the run is going, so either the whole log is
  buffered in memory or the writer seeks back at close — and a run that crashes leaves a file whose lengths say
  zero. The goal wants a failed run to leave its replay up to the failure, so this is out.
- *A head written once, then a tail of tagged chunks to the end of the file* (chunk = kind byte, u32 byte
  length, bytes), with command chunks carrying stretches of command-log bytes and checkpoint chunks carrying
  (tick, hash) entries, in the order the run produced them. This is what both pieces of prior art do: 0 A.D.
  writes `turn`/`cmd`/`hash` records line by line as the game runs, and this repo's own
  `CommandLogFormat` ends the file at the end of its last record, treating a cut record as a
  `ByteFormatException` and never as an end. Streams through the existing 64 KiB `ByteWriter` with no
  per-tick allocation and no seek; a killed run leaves a valid prefix, and a half-written chunk is refused.
  Interleaving also means a long run keeps *every* checkpoint: the world's hash trail is a ring buffer, so a
  tail written only at close would have dropped the early ones.
- *Point at `commands.ecmd` beside the replay instead of embedding it.* Costs nothing to write and no bytes are
  copied. But the replay stops being one file: m2-invariants-bundles wants a bundle to carry a run, and a
  replay that loses its sibling is not refused, it is unreadable for a different reason. 0 A.D. puts everything
  but the metadata in the one `commands.txt`.

**Sources:** 0 A.D. `ps/Replay.cpp` (above): one text file, `start` + attributes JSON, then `turn`, `cmd`,
`hash`/`hash-quick`, `end`, appended as the game runs. In this repo: `src/Economicon.Persistence/CommandLogFormat.cs`
(header once, then a record a command to the end of the file; a cut record is an exception),
`src/Economicon.Persistence/SnapshotChunks.cs` (an existing chunked form: lengths, hash, bytes, Brotli q1
window 22), `src/Economicon.Persistence/CommandLogWriter.cs` (`Stream` + a 64 KiB `ByteWriter`,
`DefaultBufferByteCapacity = 64 * 1024`), `src/Economicon.Core/ByteLimits.cs` (DefaultTextBytes 4 KiB,
DefaultBlockBytes 4 MiB, DefaultCount 65,536). Measurement from this session: a `turn-order` run
(`econ run scenarios/turn-order.json`, 6 ticks, 10 commands submitted, 9 applied) writes a 421-byte
`commands.ecmd`, so a record with its payload averages about 42 bytes against the 32-byte record header.

**Chosen:** head plus tagged-chunk tail, with the command log's bytes embedded exactly as `CommandLogWriter`
writes them. Section order in the head is identity first, so a refusal needs only the first few dozen bytes:
the four bytes `ERPL`, a u8 format version, the recorded `SimulationVersion`, then the module list (each
`pack:name` with its `ModuleVersion`), then the world inputs the run was built from (seed and the settings that
change state, checkpoint and store intervals among them). The file is `replay.erpl` in the run folder, beside
`report.json` and `commands.ecmd`, and joins `econ help --json`'s format list in T3.

On reading, the command chunks are concatenated into **one span** and handed to `CommandLogReader` unchanged —
it is a `ref struct` over a single `ReadOnlySpan<byte>`, so one span costs no new reader and keeps the
embedded bytes byte-identical to a standalone log. That bounds a replay's run length by the limit the host
passes for the section (T4 sets the limits; `ByteLimits.DefaultBlockBytes`, 4 MiB, is too small here at about
100,000 commands). At a 64 MiB section limit the file holds roughly 1.5 million commands at the measured 42
bytes each — about two hours of a 60-tick/s run submitting four commands a tick — and refuses anything longer
with a clear message rather than reading it half-way. Feeding the log in pieces would lift that ceiling, and is
the change to make if a run ever needs it: the chunk tail already stores the log in pieces, so only the reader
would change, not the format.

### Decision: the exit code for "recorded on something else" (T2, 2026-12-12)

**Options:** `2` (`ExitCode.UsageError`) — the in-repo precedent is `RunCommand` exiting 2 when a scenario file
names a module the catalog lacks (`src/Economicon.Cli/RunCommand.cs:32-36`): a well-formed file the engine
cannot run is the caller's input problem, not an engine fault. `3` (`ExitCode.EngineError`) — reads as "the
engine broke", which is wrong for a file that is exactly as recorded, and would collide with a genuine engine
fault during playback. `4` (`NothingOfThatName`) — reserved for an unknown verb or name, not a mismatch. `1` is
excluded by goal.md and is needed for "the replay ran and its hashes differed".

**Chosen: 2.** A replay recorded on another simulation version, or on a different module list, exits 2, and
`--json` carries the structured refusal (what was recorded, what this build is) so the ambiguity with a bad
command line costs nothing to a caller reading JSON. 1 stays "it played and differed", 3 stays an engine fault
during playback. `m2-invariants-bundles` and `m3-schema-session-checks` reuse this code.

**Notes for review added by this change.**

- `src/Economicon.Core/PublicAPI.Unshipped.txt : changed (the declared public API)`: the task adds the public
  constant `EngineInfo.SimulationVersion`, which the file must declare.

The two `info --json` expectations (`InfoCommandTests`' in-source golden and `EconProcessTests`' process-level
one) gained the new field because the task adds it to that output; no expectation was weakened.

**Follow-ups** (not tasks):

- The command log is not in `econ help --json`'s format list (`src/Economicon.Cli/Verbs.cs`) although
  `docs/formats/command-log-file.md` exists. T3 adds the replay to that list and can add the log beside it.
- 0 A.D. records each mod's version in the replay head and only *warns* on a mismatch. This goal refuses on a
  module-list mismatch (T5). If a game ever wants "play it anyway", that is a flag on `econ replay`, not a
  change to the format.

## 2026-12-12 — T3: a replay written and read back, with its document, golden and listing

**What changed.** `Economicon.Persistence` records and reads a replay as one file:

- `ReplayWriter` (`Record(in Command)`, `Checkpoint(long tick, ulong hash)`, `Flush`, `Dispose`) writes the
  head and then the tagged-chunk tail T2 settled, embedding the command log byte-for-byte as
  `CommandLogWriter` writes it. `ReplayWriter.Format` names the layout version.
- `Replay.ReadFrom(Stream)` reads it back: `Version`, `SimulationVersion`, `Modules`, `WorldInputs`,
  `CommandLog` (one span for `CommandLogReader`) and `Checkpoints`.
- `ReplayWorldInputs` (ten `required init` members, `Of(WorldBuilder)`), `ReplayModule`, `ReplayCheckpoint`
  carry the parts; `ReplayFormat` (internal) holds the layout, the magic `ERPL`, version 1 and the chunk kinds.
- `docs/formats/replay-file.md` documents the layout beside the command log's, and `econ help --json` now
  lists `replay.erpl` v1 and `commands.ecmd` v1 with their documents (`CommandLogWriter.Format` was exposed
  for the second, so `CommandLogFormat` stays internal).

**Evidence.** `pwsh -NoProfile -File scripts/check.ps1` → `GREEN in 38.0s` (build 21.4s, tests (fast) 14.3s,
guard scan 2.3s). Tests: `ReplayTests` 5/5 —
`ReadFrom_OfTheReplayOfARun_GivesBackEveryPartAsItWasRecorded` (acceptance 2: version, simulation version,
module list, every world input, four commands as text, checkpoint ticks 0 and 2 with non-zero hashes),
`ReadFrom_OfTheReplayOfARun_CarriesTheSameBytesAsTheRunsOwnCommandLog`,
`ReadFrom_OfAReplayOfALaterFormatVersion_IsRefusedNamingBothVersions` (acceptance 5),
`ReadFrom_OfAReplayWithASectionThisBuildDoesNotKnow_ReadsEveryPartItDoesKnow` (acceptance 4: an unknown chunk
kind spliced before the command log is stepped over), `Record_OfARun_WritesTheBytesOfTheGoldenFile`
(`Replay.Bytes.verified.txt`, 287 bytes, decoded by hand against the document before it was accepted).
`ReplayWriterCostTests` 1/1 — `Record_OfATicksCommandsAndItsCheckpointAfterWarmUp_AllocatesNothing`: 1,100
measured ticks of four commands and a checkpoint each over a counting stream, **0 bytes allocated**.
`HelpCommandTests` 26/26.

**Looked at, not only tested.** `dotnet run --project src/Economicon.Cli -- help --json` lists five formats in
ordinal order: `commands.ecmd` 1 → `docs/formats/command-log-file.md`, `replay.erpl` 1 →
`docs/formats/replay-file.md`, `report.json` 1, `scenario file` 2, `sweep report.json` 1. That is acceptance 3
seen from outside the tests.

### Decision: which world inputs a replay records (T3, 2026-12-12)

**Options:** *every `WorldBuilder` setting* — simplest rule, but it writes host wiring (the module instances,
the scheduler), observation-only settings (`TimedTickCapacity`) and development checks into a file meant to
pin results, so a run recorded with timings on would refuse to play on a build without them. *Only the seed* —
the smallest head, but a world built with a different `MaximumLiveEntityIds` or `CommandPayloadByteLimit`
reaches different state or refuses different commands, so the replay would diverge with no explanation.
*The settings that change state* — the ten in `ReplayWorldInputs`.

**Sources (this repo, this session):** `src/Economicon.Sim/WorldBuilder.cs:189,203` (which settings reach the
world's stores versus its host), `src/Economicon.Sim/EntityIdAllocator.cs:309` (growth is capped by
`MaximumLiveEntityIds`, so the maximum changes allocation), `src/Economicon.Sim/EntityIdStore.cs:184-196` (the
hash covers the slot arrays, whose size follows `StartingEntityRows`), `World.Submit`'s capacity bounds
(`CommandCapacity`, `CommandPayloadByteCapacity`, `CommandPayloadByteLimit` decide which commands are
accepted at all), `src/Economicon.Persistence/CommandLogFormat.cs` (the log records the payload limit it was
written with, so the two must agree).

**Chosen:** the ten settings that change state or decide which commands are accepted: seed, chunk size,
maximum live entity IDs, starting entity rows, starting entity commands, checkpoint interval, command
capacity, command payload byte capacity, command payload byte limit, event capacity. `TimedTickCapacity`, the
module *instances* and the scheduler stay out: they change what a run reports, not what it computes.
`ReplayWorldInputs.Of(WorldBuilder)` takes them from the builder rather than the world, because `World`
exposes neither the module list nor five of the settings — so recording needs no new public API in
`Economicon.Sim`.

### Decision: how the command log is embedded byte-identically (T3, 2026-12-12)

**Options:** *`CommandLogWriter` straight onto the replay stream* — byte-identical, but its 64 KiB buffer
flushes wherever it likes, so a checkpoint written in between would land inside the log's bytes.
*Re-encode each command into the replay's own record form* — no wrapper, but two encoders to keep in step and
the embedded bytes stop being a command log, so `CommandLogReader` could not read them. *A `Stream` wrapper
that turns each write into one chunk.*

**Sources (this repo, this session):** `src/Economicon.Persistence/CommandLogWriter.cs` (writes through a
`ByteWriter` and flushes whole writes to the stream it was given), `src/Economicon.Persistence/CommandLogReader.cs`
(a `ref struct` over one `ReadOnlySpan<byte>`), the golden decode above (the log's chunks concatenate to
exactly the 155 bytes a standalone `commands.ecmd` of the same run holds — asserted by
`ReadFrom_OfTheReplayOfARun_CarriesTheSameBytesAsTheRunsOwnCommandLog`).

**Chosen:** the wrapper (`ReplayWriter.CommandChunks`). Each `CommandLogWriter` write becomes exactly one
`u8 kind` + `u32 length` + bytes chunk (an empty write writes nothing), so checkpoints interleave freely, the
log's bytes stay exactly what a standalone log holds, and the length gives the reader its bounds check for
free. One chunk per checkpoint, written straight to the stream from a reused 21-byte `ByteWriter`, so a run
that crashes leaves whole checkpoints and no half-written one.

### Decision: an unknown chunk kind is stepped over, not refused (T3, 2026-12-12)

**Options:** *refuse* — a replay a build cannot fully understand never plays, which is the safe reading for
state-bearing sections. *step over* — acceptance 4 asks that the layout leave a later section addable, and
every chunk carries its length, so a reader knows exactly how far to skip.

**Sources (this repo, this session):** `src/Economicon.Persistence/SnapshotChunks.cs` (the existing chunked
form, lengths first), `docs/formats/command-log-file.md` (the format-version rule: a new section that older
readers can ignore does not raise the version).

**Chosen:** step over, documented in `docs/formats/replay-file.md` under "A later section". Anything that
*must* be understood to play a replay correctly raises the format version instead, and the version check
refuses it before any chunk is read — so the skip only ever drops sections a reader is allowed to ignore.
Nothing a replay needs for playback (inputs, modules, engine version) lives in a chunk.

### Decision: a replay does not store its tick count (T3, 2026-12-12)

**Options:** *a tick count in the head* — one number, but the head is written before the run starts, so it
would have to be patched at the end, and a crashed run would leave it wrong (0 A.D. appends `end` at the
close and lives without a count). *derive it* — the last checkpoint's tick, with no patching and nothing wrong
after a crash.

**Sources (this repo, this session):** `src/Economicon.Persistence/CommandLogFormat.cs` (the log stores no
record count for the same reason), 0 A.D.'s `ps/Replay.cpp` as read in T2 (no turn count; the file ends where
the run ended).

**Chosen:** derive it. A run therefore has to checkpoint its closing tick for the replay to say how long it
was — T5 records a checkpoint at the end of a run, a failed run's included.

**Notes for review added by this change.**

- `src/Economicon.Persistence/PublicAPI.Unshipped.txt : changed (the declared public API)`: acceptance 1
  requires the new recording API (`ReplayWriter`, `Replay`, `ReplayWorldInputs`, `ReplayModule`,
  `ReplayCheckpoint`, and `CommandLogWriter.Format` for the help listing) declared in this file.
- `tests/Economicon.Persistence.Tests/Replay.Bytes.verified.txt : changed (golden files)`: acceptance 4's new
  golden, freezing the replay's byte form; it was decoded by hand against `docs/formats/replay-file.md` before
  it was accepted, not copied from a failing run.

`SnapshotHost` gained a `Builder(...)` method and a payload-byte limit so a test can hand a `WorldBuilder` to
`ReplayWorldInputs.Of`; no existing expectation changed.

**Follow-ups** (not tasks):

- `Replay.ReadFrom` copies the whole stream into memory before reading it, with no limit of its own. T4 is
  where the limits come in (a section limit the host passes, 4 MiB being too small for the command log).
- `ReplayWriter` takes the command type list from its caller. T5 will have the run hand it the same list it
  gives `CommandLogWriter`; nothing yet checks the two agree.

## 2026-12-12 — T4: the replay reader bounded and fuzzed

`Replay.ReadFrom(Stream, ReplayReadLimits)` is now the only way to read a replay: the limits are the
caller's, never constants of this build. `ReplayReadLimits` carries three, with the defaults a game gets —
`MaxReplayBytes` 64 MiB, `MaxModules` 256, `MaxChunkBytes` 4 MiB (`ByteLimits.DefaultBlockBytes`). The
whole-file limit is weighed while the stream is copied in, so a file far over it is never held. Chunks are
read in two passes (a counting pass over a copy of the `ByteReader`, then a filling pass), so the command-log
array and the checkpoint array are each made once at the size the file's own bytes come to.
`docs/formats/replay-file.md` gained the limits table and the bytes-after-the-last-chunk rule.

**Evidence.** `pwsh -NoProfile -File scripts/check.ps1` → `GREEN in 36.3s` (build 21.7s, fast tests 12.5s,
guard scan 2.1s). `dotnet test tests/Economicon.Persistence.Tests --filter "FullyQualifiedName~Replay"` →
`Passed! - Failed: 0, Passed: 15, Skipped: 0, Total: 15, Duration: 621 ms`.

Tests, one per refusal (`BadReplayTests`):
`ReadFrom_OfAReplayLargerThanTheCallersLimit_IsRefusedNamingTheLimitAndTheFile`,
`ReadFrom_OfAReplayWithinTheCallersLimit_ReadsIt`,
`ReadFrom_OfAReplayNamingMoreModulesThanTheCallersLimit_IsRefusedNamingTheLimitAndTheModules`,
`ReadFrom_OfAReplayWithASectionLargerThanTheCallersLimit_IsRefusedNamingTheLimitAndTheSection`,
`ReadFrom_OfAReplayCutShort_IsRefusedNamingWhereItStops`,
`ReadFrom_OfAReplayWhoseSectionSaysItIsLongerThanItIs_IsRefusedNamingThatSection`,
`ReadFrom_OfAReplayWithBytesAfterItsLastSection_IsRefusedNamingWhereTheyStart`.
Fuzzing (`ReplayFuzzTests`): `ReadingARandomOrDamagedReplay_RefusesItAsABadReplayAndNothingElse` (2,000 cases,
fast tier) and `ReadingManyRandomOrDamagedReplays_RefusesEachAsABadReplayAndNothingElse` (100,000 cases,
`[Category("Slow")]`) → `Passed! - Failed: 0, Passed: 2, Total: 2, Duration: 526 ms`. Each case is counted as
read or refused and the test asserts the two come to the number of cases, so all 102,000 are accounted for
and none hung; the generator mixes random byte arrays with `MessageDamage` mutations of six precomputed
replay shapes, and builds no `World`, so a case costs no writer buffers.

**Looked at it, not only the tests.** `econ replay` arrives in T6, so the reader has no verb yet; instead a
throwaway fixture wrote a real replay to a file and printed what each damaged copy gives (removed again
before the commit). A replay of 4 commands and 2 checkpoints is 331 bytes and reads back as `sim version 1,
2 modules, 170 log bytes, 2 checkpoints`; the refusals it printed:

```
over the whole-file limit:      at 330 in the replay:   it holds more bytes than this caller's limit of 330 bytes.
over the module limit:          at 9 in modules (Count): count 2 is over the limit of 1.
over the chunk limit:           at 110 in chunk (Block): length 26 is over the limit of 4.
cut short:                      at 183 in chunk (Block): needs 144 bytes after its length, 140 left.
a section longer than the file:  at 110 in chunk (Block): needs 331 bytes after its length, 217 left.
bytes after the last section:   at 332 in chunk (Block): needs 4 bytes, 2 left.
```

Every one names a byte and a section, which is what acceptance asks of them.

### Decision: which read limits a replay needs, and how large (T4, 2026-12-12)

**Options:** *one limit per section a replay has* (whole file, modules, chunk, command log, checkpoints) —
complete-looking, but the command log and the checkpoint list are both read out of the file's own bytes, so
each is already bounded by the whole-file limit; the two extra numbers would be knobs with nothing to do, and
the code-quality rule forbids a parameter no caller needs. *the three a replay could make a reader hold
beyond its own size* — the file, the module array (a count read before the bytes it names) and one chunk (a
length read before its bytes). `Economicon.Content.ContentLimits` is the repo's precedent for both the shape
(a record whose defaults a caller may replace) and this reasoning: it bounds the file, the unpacked bytes and
the entry count, not every field of an entry.

**Sources (this repo, this session):** `src/Economicon.Content/ContentLimits.cs` and
`ContentPack.CopyThrough` (a byte limit weighed after every chunk of the copy, which is where
`Replay.WholeOf` comes from), `src/Economicon.Core/ByteLimits.cs` (4 MiB a block, 64 KiB text, 65,536 a
count), `src/Economicon.Persistence/CommandLogWriter.cs` (`DefaultBufferByteCapacity` 64 KiB, the largest
command-log chunk a writer can produce).

**Chosen:** the three. The numbers and what they allow:

- `MaxReplayBytes` 64 MiB, the same as one content file of a pack. A run of 1,000,000 ticks with a command
  every other tick and a checkpoint every 60 ticks comes to roughly 16.3 MB, so the limit is about four times
  the longest run this engine plausibly records, and small enough that a replay can never exhaust a PC.
- `MaxModules` 256. A head is written within its own 64 KiB, which holds 455 modules named at the longest an
  ID may be; a heavily modded game loads a few hundred.
- `MaxChunkBytes` 4 MiB. The largest chunk a writer produces is one write of the command log's 64 KiB buffer,
  two orders of magnitude under the limit.

**To change it later:** the defaults are one line each and break nothing; adding a fourth limit is a new
property on the record, which is not a breaking change either.

### Decision: how the chunks are read into arrays (T4, 2026-12-12)

**Options:** *a `List<byte>` and a `List<ReplayCheckpoint>` grown as the chunks are read, then copied* (what
T3 wrote) — one pass, but peak memory is roughly five times the file: the `MemoryStream`, a list doubling as
it grows and the final copy. *two passes, the first only counting* — a copy of the `ByteReader` steps over
every chunk under the same limits, which gives the exact byte count and checkpoint count, and then each array
is allocated once at its final size; peak memory is the file plus one copy of its command log.

**Sources (this repo, this session):** measured on the fixture above — a 331-byte replay of 4 commands and 2
checkpoints reads back 170 log bytes and 2 checkpoints, which both passes agree on; `ByteReader` is a
`ref struct` read by value, so the counting pass cannot disturb the reading one.

**Chosen:** two passes. A replay is read once, off a disk, so a second pass over bytes already in memory
costs nothing worth measuring, and a 64 MiB replay now peaks near 2× rather than 5×.

**Reverses a T3 follow-up.** T3 expected "a section limit the host passes, 4 MiB being too small for the
command log". There is no command-log limit: the log is assembled from chunks that are each under
`MaxChunkBytes`, and its total is bounded by `MaxReplayBytes`, so 4 MiB a chunk is right and a log limit is
not needed.

**Notes for review added by this change.**

- `src/Economicon.Persistence/PublicAPI.Unshipped.txt : changed (the declared public API)`: acceptance 1
  requires limits passed in by the caller, so `ReplayReadLimits` is public and `Replay.ReadFrom` now takes
  it; the one-argument overload is gone (nothing outside the tests called it).

**Follow-ups** (not tasks):

- `ReplayReadLimits` is not validated: a caller passing a negative or zero `MaxReplayBytes` gets a refusal of
  every non-empty replay rather than an argument error. Nothing in the engine passes one; worth a guard when
  a host other than `econ` sets them.
- A chunk of a known kind whose own bytes are malformed (a checkpoint chunk of 3 bytes) is refused by
  `CheckpointIn` in the second pass, not the counting one, so the arrays are allocated before that refusal.
  Harmless at these sizes.

## 2026-12-12 — T5: every run leaves a replay, a failed run's included, at 0 bytes a tick

`econ run` now writes `replay.erpl` into every run folder, beside `commands.ecmd`. The one call every world
of a run goes through is `PlayedWorld.Of`: it opens both files, builds the `ReplayWriter` over the replay
file with the command-log file as the writer's copy stream, and hands the session the replay's own
`CommandLogWriter`, so the session records once and both files get the same bytes. `ScenarioRun` keeps the
`WorldBuilder` it builds the world from (`TheWorldBuilderOf`, then `builder.Build()`), because
`ReplayWorldInputs.Of` reads the inputs off the builder, and names the run's modules from the `IModule[]` the
catalog loaded, in the order the scenario named them. `ScenarioRun.Hashes`' `TrailedTheHashOf` writes each
hash into the replay as well as the report, so the checkpoints of the two files are the same list, the run's
last tick included — which is the tick a failed run stopped on.

`report.json`'s `run` object and `econ run --json` both name the file now (`"replay": "replay.erpl"`), and
`docs/formats/report-file.md` lists it in the folder's table and its example. The report's `formatVersion`
stays 1: a new string in `run` that an old reader ignores is the kind of addition the format says does not
raise the version.

**Evidence.** `scripts/check.ps1` GREEN in 24.4s (build 6.6s, fast tests 15.4s, guard scan 2.3s). New fixture
`RunReplayTests`, 9 tests, all passing, the two `Slow` cases run by filter as well:
`Run_OnAScenarioTheEngineShips_LeavesAReplayOfTheWorldItBuiltAndTheTicksItPlayed` over `diag-load`,
`turn-order`, `autosave-load` and `core-load` (modules and versions, seed, checkpoint interval, last
checkpoint tick, and the replay's command log equal to `commands.ecmd` byte for byte),
`Run_OnTheShippedTurnOrderScenario_HoldsTheOrdersItAppliedInTheReplaysCommandLog` (acceptance 5: the replay
read back through `Replay.ReadFrom` and its log through `CommandLogReader`),
`Run_WithJson_NamesTheReplayItLeft_AsTheReportDoes`,
`Run_OfAScenarioWhoseClaimDoesNotHold_StillLeavesTheReplayOfEveryTickItPlayed` (exit 1),
`Run_OfAModuleWhoseSystemThrows_StillLeavesTheReplayUpToTheFailedTick` (exit 3, last checkpoint the tick
before the failing one) and `Sweep_OfAWorldPerSeed_LeavesAReplayInEveryWorldsFolder`.

Acceptance 3 is proved in `TurnOrderAllocationTests`, which already measures a tick of the multi-slot
scenario on the calling thread and every worker (`Allocation.MeasureEveryThread` with `WorkerBytes`): its
scenario hashes every tick, so every measured tick records a command from all four slots *and* a checkpoint
into the replay. Still 0 bytes on the calling thread and 0 on the others, and the test now reads the replay
back and asserts a checkpoint for every tick the run ran (250), so the recording cannot have been skipped. A
near-duplicate fixture would have measured the same path, so the existing one was extended instead.

**What I looked at** (`econ run scenarios/turn-order.json --runs tmp/t5-look --json`):

```json
{"scenario":"engine:turn-order","pass":true,"runId":"20261212-101340-a68a1f","folder":"...\\tmp\\t5-look\\20261212-101340-a68a1f","report":"report.json","replay":"replay.erpl","seed":1,"ticksRun":6,"ticks":6,"systems":1,"assertions":{"total":6,"failed":0,"listed":[]},"errors":{"total":0,"listed":[]},"commands":{"submitted":10,"applied":9,"rejected":1}}
```

The folder held `commands.ecmd` 421 bytes, `log.jsonl`, `replay.erpl` 647 bytes and `report.json`. Reading
`replay.erpl` by the documented byte form: format 1, simulation version 1, modules `engine:turn-order
1.0.0`, seed 1, inputs `(1024, 1, 1, 1, 1, 4096, 65536, 1024, 8192)`, six checkpoints
`(0, 3af03805abae5359) … (5, db328d2d95c105c5)` — the same six entries, in the same order, as the report's
`hashTrail` — and the command-log chunks joined equal to all 421 bytes of `commands.ecmd`.

### Decision: how one command log reaches both the replay and `commands.ecmd` (T5, 2026-12-12)

**Question:** a `PlaySession` records into exactly one `CommandLogWriter`, but the run needs the same log
bytes in `commands.ecmd` and inside `replay.erpl`. Which writer does the session get?

**Options:**

- *The CLI records into both*: give the session the log file's writer and call `ReplayWriter.Record` beside
  it from the CLI's own command loop. Two code paths that must stay in step for the files to agree; the
  determinism rule's record-then-replay equality would rest on a duplicated loop. Rejected.
- *A second log inside `PlaySession`*: an extension point nothing else needs, and the code-quality rule's
  "no speculative extension points". Rejected.
- *A fan-out `Stream` in the CLI*: expose the replay's chunk stream and wrap it with the log file in a
  `Stream` that writes to both. Byte-identical, but ~40 lines of `Stream` boilerplate in the CLI, and the
  replay would no longer count what it recorded.
- *Chosen: the replay keeps owning the one log and mirrors its bytes.* `ReplayWriter` takes a
  `Stream? commandLogCopy`, exposes its `CommandLogWriter` as `CommandLog` for the session to record
  through, and its `CommandChunks` stream writes each buffer the log flushes to the replay (framed as a
  chunk) and the same bytes unframed to the copy.

**Sources (this repo, this session):** `CommandLogWriter` flushes its 64 KiB buffer as one `Write`, so one
buffer is one chunk and one unframed write — `tests/Economicon.Persistence.Tests/ReplayTests.cs` already
proved the replay's chunks joined equal a standalone log's bytes, and `RunReplayTests` now proves it for the
files `econ run` leaves (421 bytes, equal). Measured: `TurnOrderAllocationTests` still reports 0 bytes on
every thread with the mirror in place, so the extra `Write` allocates nothing.

**Chosen because** it is ~5 lines of new logic, byte identity is true by construction rather than by two
loops agreeing, and the frozen golden byte form of a replay does not change. `ReplayWriter.Record` became
redundant and was deleted.

**To change it later:** the parameter is one argument at the call site; a host that wants the log in the
replay alone passes null, which is what every Persistence test does.

### Decision: `econ sweep` keeps a replay per world (T5, 2026-12-12)

**Question:** acceptance 4 — does a sweep leave one replay per world, or one for the sweep?

**Options:** *one per world* — a sweep already gives each seed its own `RunFolder` (`SweepRun.cs:128`) and
calls the same `ScenarioRun.Start`, so each world's replay lands in its own folder with that world's
`commands.ecmd` and `report.json`; a sweep of 100 seeds leaves 100 replays, each the size of its run. *one
for the sweep* — would need a replay that holds many worlds, which the file format does not have (one head,
one seed) and which design section 6 does not describe; a replay is one run.

**Chosen:** one per world, which is what the shared path already does: no sweep-specific code at all. The
behaviour is pinned by `Sweep_OfAWorldPerSeed_LeavesAReplayInEveryWorldsFolder`, which runs three seeds and
reads each folder's replay back through the public reader. The cost is a file per world, which is the same
cost the sweep already pays for its command log and its report.

**Notes for review added by this change.**

- `src/Economicon.Persistence/PublicAPI.Unshipped.txt : changed (the declared public API)`: the decision
  above gives `ReplayWriter` its `commandLogCopy` parameter and its `CommandLog` property and drops the now
  redundant `Record(in Command)`.

Acceptance 1 says "with their goldens updated": neither `econ run --json` nor `report.json` has a
`.verified.*` golden — the CLI tests assert their fields and the run folder's file list in source, so the
lists in `RunsFolder`, `RunReportTests` and `HitchCaptureTests` gained `replay.erpl` instead.

**Follow-ups** (not tasks):

- `PlayedWorld.Of` opens the log file before the replay, so a folder that somehow holds a `replay.erpl`
  already leaves the `commands.ecmd` it had just created behind. Only reachable if something outside the run
  wrote into its folder between the two calls; run IDs are never reused.
- A run whose world cannot be built leaves neither file, as before. Nothing names the replay in `log.jsonl`;
  `report.json` is the only place a reader learns the name.

## 2026-12-12 — T6: replay a recording, through the public call and `econ replay`

**What changed.** A recording now plays back, from the replay file alone, two ways.

*The public call* (`src/Economicon.Persistence/ReplayedRun.cs`, with `ReplayWorldHost` and
`ReplayDifference`). Its shape, as built, is what `m2-diff-bisect` and `m2-invariants-bundles` use:

- `ReplayedRun.Of(Replay replay, Func<NamespacedId, IModule?> modules, ReplayWorldHost host)` rebuilds the
  world the replay recorded, ready at tick 0. **Modules come in as a delegate**, not as a catalog type: the
  caller is asked for the module of an ID and answers it or null, so Persistence knows nothing of the CLI's
  `ModuleCatalog`, a mod's own list, or a test's single module. A replay names its modules by ID *and*
  version; the playback refuses one the caller cannot answer for, or answers with a different version, with
  `InvalidOperationException` naming the module and the version wanted. `ReplayWorldHost` carries the five
  services a world needs from its host (`TimeProvider`, `JsonLinesLog`, `MetricSampler`, `Profiler`,
  `JobScheduler`); every other world input — seed, capacities, the hash and checkpoint intervals — comes off
  the replay, never from the caller, which is what makes the playback a function of the file.
- **It stops where it is told.** `PlayTo(long tick)` advances to that tick and no further, and may be called
  again to go on; `PlayToTheEnd()` runs to the last tick the replay recorded. **The world stays reachable**
  the whole time as the `World` property, so a caller can inspect, query or hash it between two `PlayTo`
  calls — that is the seam a bisect walks and an invariant bundle reads.
- **It hashes every store at every tick the recording hashed**, by the recording's own rule: at a tick the
  replay's checkpoint interval lands on it takes `World.FinalStateHash()`, in between
  `World.StateHashNow()`, and compares with the checkpoint of that tick. `CheckpointsCompared`,
  `FirstDifference` (tick, recorded hash, played hash) and `LastPlayedHash` are the result; the playback does
  not stop at a difference, so a caller sees the whole trail and the first divergence.

*The verb* `econ replay <replay> [--json] [--threads <count>]`
(`src/Economicon.Cli/ReplayCommand.cs`, `ReplayOptions.cs`, `ReplaySummary.cs`, `ReplayedModule.cs`), wired
into the verb table and given `ModuleCatalog.New(NamespacedId)` as its module source. It leaves no run
folder: a playback is an answer, not a recording of its own. Exit 0 every checkpoint compared and equal,
1 a hash differs or a checkpoint is at no tick this world hashes, 2 a command line, path or module list it
cannot take, 3 a system threw while playing back.

**Evidence.**

- `GREEN in 31.6s` — build 17.4s, tests (fast) 11.9s, guard scan 2.3s.
- `tests/Economicon.Persistence.Tests/ReplayedRunTests.cs` (8) and `ReplayedRunCostTests.cs`: a replay plays
  back to equal hashes, `PlayTo` stops where told and resumes, a changed command is caught at the first
  checkpoint that differs, a missing or differently versioned module is refused by name, and a tick of
  playback allocates 0 bytes.
- `tests/Economicon.Cli.Tests/ReplayCommandTests.cs` (16, two of them `[Category("Slow")]`):
  `Replay_OfAShippedScenariosRecording_MatchesEveryCheckpoint` over all four shipped scenarios asserts
  exit 0, nothing on error, and that the playback's checkpoint count, compared count and final hash equal
  the run's own report hash trail;
  `Replay_OnAnotherThreadCountThanTheRecordings_MatchesEveryCheckpoint` records at 1 and plays back at 8 and
  the other way round; `Replay_OfAReplayWithOneCommandChanged_SaysTheFirstTickThatDiffers` (and its `--json`
  twin) exits 1 naming the tick and both hashes; `…WhoseSystemThrowsWhilePlayedBack_NamesTheTickAndTheSystem`
  exits 3; the four exit-2 tests cover a bad command line, a path that is no file, a folder, bytes that are
  no replay, and a module this binary has not.
- **Looked at by hand** (visibility rule): the turn-order scenario run with `econ run … --json`, then its
  run folder's replay file played back with `econ replay … --json`:

```
{"scenario":"engine:turn-order","pass":true,"runId":"20261212-111935-c5e6b6","folder":"…","report":"report.json","replay":"replay.erpl","seed":1,"ticksRun":6,"ticks":6,"systems":1,"assertions":{"total":6,"failed":0,"listed":[]},"errors":{"total":0,"listed":[]},"commands":{"submitted":10,"applied":9,"rejected":1}}

{"pass":true,"formatVersion":1,"simulationVersion":1,"modules":[{"id":"engine:turn-order","version":"1.0.0"}],"seed":1,"ticks":6,"checkpoints":6,"checkpointsCompared":6,"firstDifferingTick":null,"recordedHash":null,"playedHash":null,"finalHash":"db328d2d95c105c5","milliseconds":13}
```

  The run's report hash trail ends `(5, db328d2d95c105c5)`, the same final hash the playback reports. The
  same file with `--threads 8` printed `Played the replay back: 6 of 6 checkpoints over 6 ticks. Pass.` and
  `Final hash db328d2d95c105c5`, exit 0; a replay file that is not there printed
  `Cannot read 'nope.erpl': Could not find file '…'`, exit 2; `econ help` lists the verb with its two
  options and all four exit codes.

### Decision: how a caller supplies the modules a replay names (T6, 2026-12-12)

**Question:** Persistence has to make the modules a replay names, but the engine's tier order puts the
module catalogs above it (`ModuleCatalog` is the CLI's, a game's or a mod's is its own). What does the
public call take?

**Options:**

- *An interface, `IModuleSource`*: a named seam, but one implementation exists (the CLI's catalog) and the
  code-quality rule asks for a delegate until there are two real callers. It would also put a Persistence
  interface in every caller's type list for one method.
- *A `ReplayModule[]`-to-`IModule[]` array the caller pre-builds*: the caller would have to match the
  replay's modules itself, which is the version check the playback has to do anyway, in every caller.
- *Chosen: `Func<NamespacedId, IModule?>`.* One argument, nothing to implement: the CLI passes
  `catalog.New`, a test passes a lambda over one module, a mod passes its own list's lookup. The version
  check and its message stay in one place, inside the playback, so every caller refuses the same replays.

**Sources (this repo, this session):** the tier table in `docs/design/2026-12-04-engine-design.md` §4 —
Persistence sits below Session and the CLI, so it cannot name their types; `.claude/rules/code-quality.md`
("Prefer concrete `sealed` types; use a delegate for a single seam"); `WorldBuilder.Module` already takes
modules as instances, so a delegate that makes one fits the existing build path with no adapter.

**To change it later:** an interface could wrap the delegate without touching the playback; the argument
type is one line at four call sites.

### Decision: what makes `econ replay` exit 1 (T6, 2026-12-12)

**Question:** is a differing hash the only failure, or does an uncompared checkpoint fail too?

**Options:** *a difference alone* — simple, but `Replay.ReadFrom` does not require a replay's checkpoints to
be at ticks a world of those inputs hashes (`ReplayReadLimits` bounds their count, not their ticks), so a
replay whose checkpoints sit on ticks the playback never compares would exit 0 having compared nothing.
*A difference or an uncompared checkpoint* — `pass` is `FirstDifference is null && CheckpointsCompared ==
replay.Checkpoints.Count`, so every checkpoint the file holds must have been compared and matched.

**Chosen:** the second. A playback that walks past a checkpoint in silence is not a replay that played back,
and a tampered file is exactly what the verb exists to catch. The text answer names how many checkpoints
were left uncompared; the JSON carries `checkpoints` and `checkpointsCompared` side by side so a tool can
tell the two failures apart.

### Decision: who measures how long a playback took (T6, 2026-12-12)

**Question:** acceptance 5 wants the time taken in `econ replay --json`, but Persistence is a simulation-tier
assembly that may not read a clock.

**Options:** *the playback reports it* — would need a wall clock inside a `<EconomiconSimTier>` assembly,
which `.claude/rules/determinism.md` bans and `quality/BannedSymbols.Sim.txt` makes a build error. *the CLI
measures it* — the verb takes `TimeProvider.GetTimestamp()` either side of `PlayToTheEnd()` and reports whole
milliseconds.

**Chosen:** the CLI measures it, as `long milliseconds`. Whole milliseconds also make the field stable in the
golden: the tests' `FakeClock` ticks a microsecond per read, so the pinned JSON reads `0` while a real
playback of the same scenario reads `13`.

**Notes for review added by this change.**

- `src/Economicon.Persistence/PublicAPI.Unshipped.txt : changed (the declared public API)`: T6's whole point
  is a public replay call — `ReplayedRun` with `Of`, `PlayTo`, `PlayToTheEnd`, `World`, `Ticks`,
  `CheckpointsCompared`, `FirstDifference` and `LastPlayedHash`, plus `ReplayWorldHost` and
  `ReplayDifference`. `LastPlayedHash` is on it because the hash trail ends at the last checkpoint compared
  and only the playback knows it: recomputing a final hash in the CLI would use the wrong rule at a tick the
  checkpoint interval lands on.
- `tests/Economicon.Cli.Tests/ReplayJson.verified.txt : changed (golden files)`: a new golden, pinning
  `econ replay --json` field for field over the replay of the shipped `turn-order` scenario (acceptance 5).

**Follow-ups** (not tasks):

- The verb reads the replay with a default `ReplayReadLimits`. Nothing on the command line raises them, so a
  replay recorded past a default limit cannot be played back without a rebuild; no scenario in the repo
  comes near one.
- A playback's own hash trail is not printed, only its last hash and the first difference. `econ hash-trail`
  reads a run folder's report; a trail straight off a playback is what `m2-diff-bisect` will want.

## 2026-12-12 — T7: a replay recorded on another engine version or module list is refused

**What changed.** A playback now checks what recorded the replay before it builds a world, so no tick of a
replay that can mean nothing on this build ever runs.

*The refusal* (`src/Economicon.Persistence/ReplayRecordedElsewhereException.cs`). One exception type for
"recorded on something this playback is not", an `InvalidOperationException` so a caller that already
catches a replay it cannot play keeps working. Its message names what differs with both values — *"The
replay was recorded on a different engine version: it records 2, and the playback has 1."* — and the same
three parts hang off it apart (`What`, `Recorded`, `Here`) so a tool branches on them without reading
English.

*The check* (`src/Economicon.Persistence/ReplayedRun.cs`). `Of` gained a fourth, optional parameter,
`IReadOnlyList<ReplayModule>? playing = null`, and refuses before `TheWorldOf` is called:

- the replay's simulation version against `EngineInfo.SimulationVersion` (a compile-time constant nothing in
  the build stamps, so the regular and native builds of one commit are the same engine version);
- where `playing` is given, every module the replay names has to be in it at the same version, and every
  module in `playing` has to be one the replay names. Ids and versions are compared, not order: the world is
  built from the list the replay records;
- `TheModulesOf` refuses the same way, with the same type, for a module the delegate cannot answer for or
  answers at another version. T6's progress entry already claimed this; the code only does it now.

*The verb* (`src/Economicon.Cli/ReplayCommand.cs`, `ReplayRefusal.cs`, `EconJsonContext.cs`, `Verbs.cs`).
`econ replay` catches the refusal, writes `Cannot play '<the file>' back: <message>` to the error output in
both modes, and with `--json` puts the refusal on the output as one line opening with `"pass":false`. Exit 2,
the code T2 recorded. The verb's exit-2 text in the table now says so, which is what `econ help --json`
prints. `PlayItBack` was split (`TheRefusalOf`, `PlayToTheEnd`) to stay inside the method-length rule.

*The document* (`docs/formats/replay-file.md`): a new *Playing one back* section listing the four cases, the
exception, exit code 2 and what `--json` carries.

**Evidence.**

- `GREEN in 44.6s` — build 16.4s, tests (fast) 23.8s, guard scan 4.4s. (The run before it was red on
  `NoTestFileButTheSampleDataPacksOwn_NamesOne` taking 3.3s against a 3s fast-test budget — an unrelated
  content test, timing out on a busy machine; green on the next run and every run since.)
- `tests/Economicon.Persistence.Tests/ReplayRecordedElsewhereTests.cs` (8, `Passed! Failed: 0, Passed: 112`
  for the project): a replay of another engine version is refused naming both versions;
  `Of_AReplayRecordedByAnotherEngineVersion_ComparesTheVersionTheEngineDeclares` (acceptance 4); it is
  refused **before it asks for a module** (the module delegate is counted and never called); a module the
  caller has not, a module at another version, a module missing from a declared `playing` list and a module
  in `playing` the replay does not name are each refused naming the module and both values; and a playback
  on exactly the modules the replay names still plays every checkpoint.
- `tests/Economicon.Cli.Tests` (`Passed! Failed: 0, Passed: 47` for the replay and help tests):
  `Replay_OfAReplayRecordedByAnotherEngineVersion_SaysBothVersionsAndExitsTwo` (exit 2, the file, both
  versions, nothing on the output), `Replay_WithJsonOfAReplayRecordedByAnotherEngineVersion_SaysWhatDiffersFieldForField`
  (against the new golden), `Replay_OfAReplayRecordedByAModuleThisBinaryHasNot_SaysWhichModuleAndThatItHasNone`,
  `Help_WithJson_SaysReplayExitsTwoOnAReplayRecordedElsewhere` (acceptance 3).
- **Looked at by hand** (visibility rule): the turn-order scenario recorded with `econ run`
  (*Ran 'engine:turn-order': 6 of 6 ticks of 1 systems, seed 1. Pass.*), its replay copied into a scratch
  folder with 9 written over the simulation version, then played back three ways:

```
$ econ replay tmp/t7/elsewhere.erpl
Cannot play 'tmp/t7/elsewhere.erpl' back: The replay was recorded on a different engine version: it records 9, and the playback has 1.
exit=2

$ econ replay tmp/t7/elsewhere.erpl --json
{"pass":false,"what":"engine version","recorded":"9","here":"1","message":"The replay was recorded on a different engine version: it records 9, and the playback has 1."}
exit=2
```

  The untouched replay in the run folder still played: *Played the replay back: 6 of 6 checkpoints over 6
  ticks. Pass.*, final hash `db328d2d95c105c5`, exit 0. `econ help --json` prints exit 2 of `replay` as *"a
  usage error: an unknown option, a replay this build cannot read, or one recorded on another engine version
  or another module list, which means nothing here"*.

### Decision: what an "extra module" is compared against (T7, 2026-12-12)

**Question:** acceptance 1 wants a replay refused for *an extra module*, but `ReplayedRun` builds the world
from the replay's **own** module list and takes its modules as `Func<NamespacedId, IModule?>`
(`src/Economicon.Persistence/ReplayedRun.cs`, T6's decision). A delegate cannot be enumerated, so a module
the playback has and the replay does not name can never reach the world, and nothing in the engine could
notice one.

**Options:** *compare against the host's whole catalog* — `econ replay` would hand over the engine
catalog's five modules (`src/Economicon.Cli/ModuleCatalog.cs`: `diag:load`, `engine:schedule-load`,
`engine:core-load`, `engine:autosave-load`, `engine:turn-order`) while a turn-order replay names one, so
**every** replay the CLI can play would be refused; the check would be wrong for the one caller the goal
has. *drop the case* — leaves an acceptance item unmet and gives a lockstep host no way to say "this is the
module set I am playing on", which is the check a replay wants before it accepts one (the design doc's
section 6 pairs a replay with the module list that recorded it). *an optional declared list* — a fourth
parameter, `IReadOnlyList<ReplayModule>? playing = null`: null leaves the replay's own list standing (what
`econ replay` passes, so the CLI is unchanged), and a caller that knows the set it is playing on gets the
exact comparison, both ways.

**Sources:** `src/Economicon.Persistence/ReplayedRun.cs`, `src/Economicon.Cli/ModuleCatalog.cs` and
`src/Economicon.Cli/ReplayCommand.cs`, read this session; `work/m2-replays/goal.md` acceptance 1; T6's
decision record above on how a caller supplies the modules a replay names.

**Chosen:** the optional declared list. It is the only option where the refusal is right for both callers,
it costs the CLI nothing, and the three cases the CLI *can* reach (engine version, a module it has not, a
module at another version) are refused on both paths. To change it later: the parameter is optional, so
requiring the list would be a breaking change to one public method and its callers.

### Decision: what `econ replay --json` says of a replay it refuses (T7, 2026-12-12)

**Question:** every other error of the verb goes to the error output as a line of English and leaves the
output empty, with `--json` or without. A refusal is the one error an agent is meant to act on, and
`.claude/rules/visibility.md` wants whatever a feature adds readable as JSON.

**Options:** *the message alone, output empty* — consistent with the verb's other errors
(`src/Economicon.Cli/RunCommand.cs`), but a tool running `--json` gets nothing to parse and has to read
English to tell a refusal from a crash. *a JSON refusal on the output* — one line,
`{"pass":false,"what":...,"recorded":...,"here":...,"message":...}`, pinned by
`tests/Economicon.Cli.Tests/ReplayRefusedJson.verified.txt`; it opens with `pass`, the field
`ReplaySummary` opens with, so a tool reads whether the playback held from the same field whichever answer
it got, and the message still goes to the error output for a person.

**Sources:** `src/Economicon.Cli/RunCommand.cs`, `src/Economicon.Cli/ReplaySummary.cs` and
`src/Economicon.Cli/ReplayCommand.cs`, read this session.

**Chosen:** the JSON refusal on the output, and the message on the error output in both modes. To change it
later: one golden file and one `catch`.

**Notes for review added by this change.**

- `src/Economicon.Persistence/PublicAPI.Unshipped.txt : changed (the declared public API)`: the refusal is
  public API — `ReplayRecordedElsewhereException` with `What`, `Recorded` and `Here`, and `ReplayedRun.Of`'s
  fourth optional parameter.
- `tests/Economicon.Cli.Tests/ReplayRefusedJson.verified.txt : changed (golden files)`: a new golden pinning
  what `econ replay --json` says of a refused replay, field for field (acceptance 2).
- Two tests of this branch's own earlier tasks changed, neither of which the guard scan lists (both were
  added on this branch, not on `main`): `ReplayedRunTests.Of_AReplayNamingAModuleTheCallerHasNot_RefusesNamingTheModule`
  was deleted because NUnit's `Assert.Throws<InvalidOperationException>` demands an exact type and the type
  thrown is now the derived one — the new test file covers the same case and also asserts the module's
  recorded version; and the CLI's `Replay_OfAReplayRecordedByAModuleThisBinaryHasNot_SaysWhichModuleAndWhatItHas`
  was renamed to `...AndThatItHasNone`, because the message now names what the playback has instead of that
  module rather than listing the whole catalog.

**Follow-ups** (not tasks):

- A refusal for a module at another version, and for a module the replay does not name, is tested on the
  public call only. The CLI could reach the version case with a catalog holding a module at another version;
  the engine's own catalog cannot, so it would need a test module written for it.
- `econ replay` passes no `playing` list, so the CLI never reaches the extra-module case. A lockstep host is
  the first caller that will want it.

## T8 - A mod reaches recording and replay through the public API alone (2026-12-12)

TestMod now records and replays through the public API only, and a playback reports what it refused.

**What changed.** `ReplayedRun` tallies what each tick's world refused, read inside the tick loop before the
next tick forgets it: `Rejected` counts them all and `Rejections` keeps the first `RejectionsKept` (64), the
same shape a run's report has. `econ replay --json` gained `rejected`, `rejectedLimit` and `rejectedCommands`
with the field names `RunReport` already uses, so one tool compares a run's refusals with its playback's field
for field. `FloorModule` (the test mod) now asks for its floor to be hashed every fourth tick through
`ModuleBuilder.HashEvery`, the same registration the engine's own stores use.

**Evidence.** Fast check `GREEN in 39.0s`.

- `tests/Economicon.Cli.Tests/TestModReplayTests.cs` - 7 of 7 passed, 299 ms. Acceptance 1: the mod's
  recording replays to equal checkpoints over the thread matrix (1, 8) x (1, 8) in
  `Replay_OfTheModsRecording_OnEitherThreadCount_MatchesEveryCheckpoint`. Acceptance 2:
  `Replay_OfTheModsRecording_RefusesTheSameOrderForTheModsOwnReason` reads the run's `rejectedCommands` from
  the run report and asserts the playback's summary holds the same one. Acceptance 3:
  `Replay_OfTheModsRecording_WithoutTheModInTheCatalog_SaysItHasNoneOfThatModule` and
  `Replay_OfAReplayRecordedByAnotherVersionOfTheMod_SaysBothVersionsOfIt`.
- `tests/Economicon.Cli.Tests/FloorHashIntervalTests.cs` - 3 of 3 passed, 43 ms. Acceptance 4: the floor is
  hashed at the interval the mod asked for (3 hashes over nine ticks), is hashed at a checkpoint its own
  interval does not fall on (in the hash trail at tick 3), and a world at the mod's interval records the same
  checkpoints as one that hashes every store every tick. Red before `HashEvery` was registered: 9 hashes
  instead of 3, 4 instead of 2.
- `tests/Economicon.Persistence.Tests/ReplayedRunTests.cs` - 9 of 9 passed, 145 ms, including
  `PlayToTheEnd_OfTheReplayOfARunThatRefusedACommand_RefusesItAgainAtTheSameTick` (the refusal comes back at
  the same tick, with the module's own reason, and is no difference because the recording holds it too) and
  `PlayToTheEnd_OfAReplayThatRefusesMoreThanAPlaybackKeeps_CountsThemAllAndKeepsTheFirstOnes` (68 refusals:
  `Rejected` counts all 68, `Rejections` stays at 64 - without the bound the tally would run off its array).
- `tests/Economicon.Persistence.Tests/ReplayedRunCostTests.cs` - passed, 116 ms: a playback's tick still
  allocates zero bytes on the sim thread and the tick workers with the tally in it.
- Acceptance 5: `git grep -in testmod -- src/` prints nothing and exits 1 - no engine file names TestMod.

**Looked at.** `econ run` over the turn-order scenario into a scratch runs folder ("Ran 'engine:turn-order':
6 of 6 ticks of 1 systems, seed 1. Pass."), then `econ replay --json` over the replay file it wrote, which
printed `"rejected":1,"rejectedLimit":64,"rejectedCommands":[{"tick":4,"slot":2,"sequence":1,
"type":"engine:turn-order-mark","reason":"engine:turn-order-no-such-mark"}]` - the same refusal, field for
field, as the run's own report. The scratch folder was removed afterwards.

### Decision: where a playback's refusals are read (T8, 2026-12-12)

**Question:** `World` forgets a tick's refusals at the start of the next tick
(`RejectedCommands.ForgetTheLastTicks()`), so a caller that wants them has to read them while the tick is
still the current one.

**Options:** *the host steps the playback* - the CLI calls `PlayTo(tick)` in a loop and tallies after each
tick; no new public surface, but it makes `PlayToTheEnd()` unusable for anyone who wants refusals, and every
host (CLI, lockstep, a game's replay viewer) would write the same loop. *the playback tallies its own* -
`ReplayedRun.Advance` reads `World.RejectedCommandCount` right after `World.Advance()`, before `Compare`;
`PlayToTheEnd()` keeps working and every host gets the same numbers. Reusing `CommandTally` was not
possible: it indexes per-slot arrays and a playback does not know the recording's slot count until it reads
the log.

**Sources:** `src/Economicon.Sim/RejectedCommands.cs`, `src/Economicon.Sim/World.cs`,
`src/Economicon.Cli/CommandTally.cs` and `src/Economicon.Cli/RunReport.cs`, read this session; the
zero-allocation test above measured the tally's cost on the tick path (0 bytes).

**Chosen:** the playback tallies its own, bounded at `RejectionsKept = 64` - the same bound
`CommandTally.DefaultRejectedLimit` puts on a run's report, so a run and its playback print the same number
of refusals, and the count keeps growing past it as a run's does. To change it later: one constant and the
`rejectedLimit` field of the summary, which the golden pins.

### Decision: how often the test mod's floor is hashed (T8, 2026-12-12)

**Question:** acceptance 4 wants a store a mod registers with its own hash interval. The floor is the mod's
largest state and every cell of it is written every tick, so what interval is right for it?

**Options:** *every tick* (no `HashEvery` call) - the default, and what every store did before; it hashes the
whole grid 144 times a second for a run that only needs to know a divergence happened. *every fourth tick* -
a quarter of the hashing, and a divergence is still found within four ticks; checkpoints hash every store
whatever the interval says, so a divergence at a checkpoint is still found exactly.

**Sources:** `src/Economicon.Sim/ModuleBuilder.cs` lines 123-141 (`HashEvery`), `src/Economicon.Sim/World.cs`
and `tests/Economicon.Sim.Tests/WorldStoreHashesTests.cs`, read this session; the third test above measured
the consequence - the two worlds record byte-identical checkpoints.

**Chosen:** every fourth tick. It is a test mod, so the number only has to be a number the engine honours and
a test can see; nothing of the engine's own behaviour depends on it, and `HashesEveryStoreEveryTick` (the
debug switch, on by default) means no existing world or golden changes.

**Notes for review added by this change.**

- `src/Economicon.Persistence/PublicAPI.Unshipped.txt : changed (the declared public API)`: a playback's
  refusals are public API - `ReplayedRun.Rejected`, `ReplayedRun.Rejections` and the `RejectionsKept` bound.
- `tests/Economicon.Cli.Tests/ReplayJson.verified.txt : changed (golden files)`: re-recorded because the
  `econ replay --json` summary gained the three refusal fields (acceptance 2).

**Follow-ups** (not tasks):

- `Rejections` is a span over the playback's own buffer, so a caller that wants to keep the list past the
  playback has to copy it. No caller does today.
- The mod's floor hash interval is exercised through the public `WorldBuilder` in the CLI test project
  because `WorldHost` is internal to `Economicon.Sim.Tests`. A shared test host in `Economicon.Testing`
  would remove the duplicated world setup in `FloorHashIntervalTests` and `FloorPictureTests`.
- The fast check went red once at the end of this task on a loaded machine:
  `MeasureEveryThread_InAHostThatCollectsInTheBackground_RefusesNamingTheSettingAndRunsNothing` took 4.2s
  against the 3s limit. The test only asserts a refusal and runs nothing, so what was measured is its
  project's start-up, which that project's first test carries; the same check was green in 21.7s right after
  (and in 39.0s before). Nothing on this branch touches that project. If it flakes again, the fix is in how
  that project starts, not in the limit.

## T9 - Replay a recording whose start is a snapshot, not a seed (2026-12-12)

A replay can now begin at a world snapshot instead of a seed, and plays back from it to equal checkpoints.

**What changed.** `ReplayWriter` takes an optional `WorldSnapshot start`; when one is given it writes the
world as chunk kind 3, in 256 KiB stretches, through the same `WorldSnapshot.WriteTo` a save uses, so one byte
form serves a save and a replay. `Replay.ReadFrom` joins those stretches back into a `SavedWorld` and exposes
it as `Replay.Snapshot` (null for a seed start), under a new read limit `MaxSnapshotBytes` (150 MB
uncompressed). `ReplayedRun` restores the snapshot into the world it built before it reads a command, so
playback begins at the snapshot's tick. A file whose first checkpoint is before its snapshot's tick is refused
at read time, naming both ticks - without that a playback would compare nothing and read as a pass. The format
version stays 1: a reader built before this goal steps over kind 3 and plays the ticks it holds.
`econ replay` now says which tick a replay starts from, in the text line and as `startsAtTick` in `--json`,
and counts the ticks it compared from there.
**Evidence.** Fast check `GREEN in 40.2s` (build 18.9s, fast tests 18.5s, guard scan 2.7s).

- `tests/Economicon.Persistence.Tests/ReplayedRunTests.cs` - 14 of 14 passed, 185 ms. Acceptance 2:
  `PlayToTheEnd_OfAReplayThatStartsFromASnapshot_RestoresItAndMatchesEveryCheckpoint`, a world snapshotted at
  tick 300 and recorded to tick 600, recorded on 1 thread and played back on 8 and recorded on 8 and played
  back on 1, every checkpoint equal and no differing tick. Acceptance 3:
  `Of_AReplayWhoseSnapshotHasAStoreTheModulesDoNotBuild_IsRefusedNamingTheStore` - the refusal names
  `World.Stores`, the same refusal `m2-snapshots` gives a save that does not fit the world its modules build.
  `Of_AReplayStartedFromItsSeed_HasNoSnapshotAndRunsFromTickZero` holds the seed start unchanged.
- `tests/Economicon.Persistence.Tests/ReplayTests.cs` - 14 of 14 passed, 124 ms. Acceptance 1:
  `Record_OfARunStartedFromASnapshot_WritesTheSectionsOfTheGoldenFile` pins the sections in
  `Replay.SnapshotBytes.verified.txt` - an 80-byte head, the snapshot section (form version 1, one 425-byte
  world chunk with its hash, the end marker with its hash), then the run's command log stretches and
  checkpoints in the order they were written.
  `ReadFrom_OfAReplayWhoseCheckpointIsBeforeItsSnapshot_IsRefusedNamingBothTicks` is the new read-time
  refusal; red before it, the file was accepted and the playback reported a pass having compared nothing.
- `tests/Economicon.Persistence.Tests` whole project - 119 of 119 passed, 18 s.
- `tests/Economicon.Cli.Tests/ReplayCommandTests.cs` -
  `Replay_WithJsonOfAReplayStartedFromASnapshot_SaysWhichTickItStartsFrom` and
  `Replay_OfAReplayStartedFromASnapshot_CountsTheTicksItRecordedAndNamesTheSnapshotsTick`, 2 of 2 passed,
  199 ms. Red before the change: the first threw on a missing `startsAtTick`, the second read "over 6 ticks"
  for a recording that holds 3. The whole project reported 1183 of 1184 at that point, the one failure being
  `ReplayJson.verified.txt` waiting on the new field; it was re-recorded and the fast check is green.

**Looked at.** The snapshot-start replay the CLI test records (a diagnostic world snapshotted at tick 3,
recorded to tick 6), written to a scratch file and played back by the built `econ` binary against the real
module catalog. `econ replay --json` printed
`"seed":1,"startsAtTick":3,"ticks":6,"checkpoints":3,"checkpointsCompared":3,"firstDifferingTick":null,`
`"finalHash":"e4f564b215f1ab88"` with `"pass":true`, and the text line read `Played the replay back from a
snapshot of tick 3: 3 of 3 checkpoints over 3 ticks. Pass.`, exit code 0 both times - the snapshot restored,
every checkpoint it holds compared, and the tick count is the three ticks the recording actually holds. The
scratch file was removed afterwards.
### Decision: how a snapshot start travels in a replay file (T9, 2026-12-12)

**Question:** a replay whose start is a world snapshot has to carry that snapshot. The format is at version 1
and `econ replay` in the wild reads version 1 files, so where does the snapshot go, and does the version move?

**Options:** *a new chunk kind* - the head keeps its shape and the snapshot arrives as chunk kind 3, a stretch
at a time, the way the command log already arrives as kind 1; T3's decision record ("an unknown chunk kind is
stepped over, not refused") means a version-1 reader built before this goal reads such a file and plays the
ticks it holds, and `docs/formats/replay-file.md` already named a snapshot start as the kind it expected next.
*a second head field and a bump to version 2* - the snapshot's length beside the seed; it reads in one piece
with no chunk walk, but every reader and every golden moves, and a file written today would be refused by a
reader shipped yesterday for a section it could have ignored.

**Sources:** `docs/formats/replay-file.md` and this goal's T3 decision record (both read this session);
`src/Economicon.Persistence/Replay.cs` `ChunksIn`, which already steps over a kind it does not know.

**Chosen:** chunk kind 3, format version still 1. The format was designed for exactly this and the step-over
rule is tested, so adding the largest section a replay will ever carry costs no version. To change it later:
the kind constant and the golden.

### Decision: what size the snapshot's chunks are, and under what limits they are read (T9, 2026-12-12)

**Question:** `WorldSnapshot.WriteTo` takes the chunk size to cut the world into, and a reader needs a bound
on what it will accept. Who chooses the size, and what are the bounds?

**Options:** *the caller chooses* - a `chunkSize` parameter on `ReplayWriter`; every host can tune it, but the
golden moves with whatever the host picked and there is no caller that wants a different number. *the format
fixes it* - `ReplayFormat.SnapshotChunkSizeBytes = 256 KiB`, the size the CLI's autosave already writes a world
at (`src/Economicon.Cli/EngineSuite.AutosaveLoad.cs`), so a world's bytes in a replay and in a save are cut the
same way and the golden is stable.

**Sources:** `src/Economicon.Cli/EngineSuite.AutosaveLoad.cs` lines 60-65 (`ChunkSizeBytes: 256 * 1024`,
`MaxChunkBytes: 256 * 1024`, `MaxUncompressedBytes: 150_000_000`), `src/Economicon.Persistence/SnapshotChunks.cs`
and `src/Economicon.Persistence/ReplayReadLimits.cs`, read this session; the `m2-snapshots` A3 record's
measurement of a 36.5 MB world snapshot.

**Chosen:** the format fixes 256 KiB, and the reader gains one limit, `MaxSnapshotBytes` (150 MB uncompressed,
the autosave's own bound and about four times the largest world this engine has snapshotted). The snapshot's
inner chunks are read under the existing `MaxChunkBytes` (4 MiB), and the whole file still under
`MaxReplayBytes` (64 MiB). To change it later: two constants, and the golden's byte counts.

### Decision: where a snapshot start is turned back into a world (T9, 2026-12-12)

**Question:** the snapshot arrives as untrusted bytes. Does `Replay.ReadFrom` parse it, or does the playback
parse it when it restores?

**Options:** *parse at read* - `Replay.ReadFrom` joins the chunks and hands back `Replay.Snapshot`, a
`SavedWorld`; every refusal for a malformed file comes out of the one call a host already wraps, and a host can
read a replay to see what it starts from without building a world. *parse at restore* - keep the raw bytes and
let `ReplayedRun` read them; nothing is parsed that is not used, but a file's refusals then come out of two
different calls and `econ replay --json` could not say what tick a replay starts at before playing it.

**Sources:** `src/Economicon.Persistence/Replay.cs`, `src/Economicon.Persistence/SavedWorld.cs` and
`src/Economicon.Cli/ReplayCommand.cs`, read this session.

**Chosen:** parse at read. All untrusted-byte validation for a replay is in one place, which is what T4's
bounded reader set out to do, and the summary can report the start tick.

### Decision: a checkpoint before the snapshot's tick is refused (T9, 2026-12-12)

**Question:** a file can hold a snapshot of tick 300 and a checkpoint for tick 10. The playback starts at 300
and never reaches 10, so nothing is compared, nothing differs, and `FirstDifference` is null - which the CLI
reads as a pass.

**Options:** *refuse at read* - a file whose first checkpoint is before its snapshot's tick is a
`ByteFormatException` naming both ticks; one comparison at read time, and a pass always means hashes were
compared. *let the playback report it* - the playback would end with `CheckpointsCompared` below
`Checkpoints.Count`, which `econ replay` already fails on; no new refusal, but the file is accepted as
well-formed when it cannot be.

**Sources:** `src/Economicon.Persistence/ReplayedRun.cs` `Compare`, `src/Economicon.Cli/ReplayCommand.cs`
`Answer` (the `pass` expression), read this session.

**Chosen:** refuse at read, checking the first checkpoint only. The first checkpoint is the one that makes a
pass vacuous; a later out-of-order checkpoint still leaves checkpoints uncompared, which the CLI reports as a
failure. To change it later: one method in `Replay`.

### Decision: what the golden freezes of a snapshot section (T9, 2026-12-12)

**Question:** acceptance 1 wants the snapshot's byte form in the golden, but the section's payload is Brotli
output, which is the compressor's choice and can move with a runtime update.

**Options:** *the bytes as written* - a hex dump of the whole file; it freezes everything, and a .NET update
that changes Brotli's output breaks a test that was never about compression. *the sections, described* - the
head's length, the snapshot form's version, each snapshot chunk's uncompressed byte count and its `StateHash`,
the end marker's hash, and the run's chunks by kind, tick and hash, stepping over the compressed payloads.
`m2-snapshots` established that a chunk's hash is taken over the uncompressed bytes, so it is independent of
the compressor.

**Sources:** `src/Economicon.Persistence/SnapshotChunks.cs` (the hash is `StateHash.Of(uncompressed)`) and the
`m2-snapshots` A3 record ("The byte form does not move: it carries no compressor or level"), read this session.

**Chosen:** the sections, described, in `Replay.SnapshotBytes.verified.txt`. Every number in it is the
format's, not the compressor's, so the golden fails when the layout changes and not when a runtime updates.

### Decision: `econ replay` says which tick a replay starts from (T9, 2026-12-12)

**Question:** a playback of a snapshot-start replay ends at tick 600 having compared 300 ticks of hashes. The
report said "over 600 ticks", and nothing in it distinguished a recording that starts mid-run from one that
starts at tick 0.

**Options:** *leave the line alone* - the acceptance criteria name only library behaviour; but the tick count
is then larger than the recording holds and larger than any hash was checked over, and an agent reading
`--json` cannot tell the two kinds of replay apart, which the visibility rule forbids.
*count from the start and name it* - `ReplaySummary.StartsAtTick` in the JSON (null for a seed start) and
"from a snapshot of tick N" in the text, with the tick count taken from the snapshot on.

**Sources:** `.claude/rules/visibility.md` ("New capability is reachable from the CLI or the control API, with
`--json` output"), `src/Economicon.Cli/ReplayCommand.cs` and `src/Economicon.Cli/ReplaySummary.cs`, read this
session; the second test below measured the wrong count before the change.

**Chosen:** count from the start and name it. To change it later: one field of the summary, which the golden
pins, and one line of the report.
**Acceptance 4, answered.** No `econ run` path records a snapshot start today: the one production recorder,
`src/Economicon.Cli/PlayedWorld.cs` line 62, builds its `ReplayWriter` without a snapshot, so every replay the
CLI writes starts from its seed at tick 0. A snapshot section is read under `MaxSnapshotBytes`
(150,000,000 bytes once uncompressed) for the whole snapshot and `MaxChunkBytes` (4 MiB) for each of its
stretches, inside `MaxReplayBytes` (64 MiB) for the file; `src/Economicon.Cli/ReplayCommand.cs` line 49 reads
with the defaults.

**Notes for review added by this change.**

- `src/Economicon.Persistence/PublicAPI.Unshipped.txt : changed (the declared public API)`: a snapshot start is
  public API - the `ReplayWriter` constructor's optional `start`, `Replay.Snapshot` and
  `ReplayReadLimits.MaxSnapshotBytes`.
- `tests/Economicon.Persistence.Tests/Replay.SnapshotBytes.verified.txt : added (golden files)`: the new
  golden for acceptance 1, the sections of a snapshot-start file.
- `tests/Economicon.Cli.Tests/ReplayJson.verified.txt : changed (golden files)`: re-recorded because the
  `econ replay --json` summary gained `startsAtTick`, which is null for the seed-start replay it pins.

**Follow-ups** (not tasks):

- Nothing in the engine writes a snapshot-start replay yet. The capability is public API and the tests record
  one through it, but no `econ` verb does; a verb that starts a recording from a save would be its own goal.
- `Replay.Snapshot` holds the whole world's bytes in memory for as long as the replay object lives. A playback
  restores it once and never needs it again; a reader that wanted to stream it would need the raw bytes kept
  instead, which this goal's reader deliberately does not do.
- The fast check flaked once in T8 on a loaded machine (a 4.2s start-up against the 3s limit in
  `Economicon.Session.Tests`). It did not recur in this task.

## T10 - The replay budget in `econ bench`, its baseline, and a native replay of every shipped run (2026-12-12)

`econ bench engine` gained `engine:core-load-replay`
(`src/Economicon.Cli/EngineSuite.ReplayLoad.cs`). It plays back the very recording the existing
`engine:core-load-run-report` scenario writes: that scenario runs the shipped `core-load.json` for
100 fill + 300 warm-up + 1,001 measured = 1,401 ticks on 8 worker threads with a replay recorded, and the new
scenario reads that file, rebuilds the world through `ReplayedRun.Of` and replays the same 1,301 warm-up and
measured ticks on the same 8 threads in the same process. Its `MedianLimit` is the run-report scenario at
110 %, so the ratio is judged against the recorded run measured in the same pass, and `BytesAllowedPerTick`
is 0 with `MayAllocate` false, so a byte on the sim thread or on a tick worker fails it. `--json` reports both
medians, the ratio and the limit under `medianLimit`, `allocatedBytes` for each, and the replay's own
`replayBytes`, `replayReadNanoseconds`, `worldBuiltNanoseconds`, `ticksPlayed` and `checkpointsCompared`
counts. `ScenarioRun.FlushTheReplay()` is new: a caller that plays a run back before the run ends asks for the
flush, because finishing the run closes its report.

**The numbers.** Owner's PC: AMD Ryzen 9 9950X3D 16-Core, x64, Windows, 16 logical processors, Release build,
the agent job pinned to processors 16-31 (mask 0xFFFF0000) while the owner played a game on the other half.

| pass | recorded run median | replay median | ratio (limit 1.10) | replay p99 | replay max | hitches | bytes/tick | final hash |
|------|--------------------|---------------|--------------------|------------|------------|---------|------------|------------|
| 2 | 1,973,400 ns | 1,995,500 ns | 1.011 | 2,320,000 ns | 2,959,200 ns | 0 | 0 | 0x6CF0D71E08FB928E |
| 3 | 1,974,900 ns | 1,971,000 ns | 0.998 | 2,136,000 ns | 2,353,400 ns | 0 | 0 | 0x6CF0D71E08FB928E |
| 4 | 1,940,800 ns | 1,936,700 ns | 0.998 | 2,073,800 ns | 2,354,900 ns | 0 | 0 | 0x6CF0D71E08FB928E |
| 6 | 2,009,400 ns | 1,997,700 ns | 0.994 | 2,183,000 ns | 2,517,500 ns | 0 | 0 | 0x6CF0D71E08FB928E |
| 7 | 1,963,600 ns | 1,960,800 ns | 0.999 | 2,116,500 ns | 2,217,800 ns | 0 | 0 | 0x6CF0D71E08FB928E |

The replay's final state hash equals the recorded run's in every pass, and so does every store hash, which is
what makes the time comparison meaningful: the same 1,301 ticks of the same world. Beside the ticks, the
replay file is 29,550 bytes for 1,401 ticks of checkpoints and commands, reading it took 12.2-13.1 ms and
building the world from it 7.8-8.0 ms.

Two further passes were thrown away rather than used: pass 1 and pass 5 both showed 8-9 hitches and a p99
of 12-13 ms across the whole second half of the suite, with three or four unrelated scenarios failing the
same way. `Get-Counter '\Processor(_Total)\% Processor Time'` read 35-50 % busy with a game and a launcher at
the top of the process list, so those two passes measured the machine, not the code. The recorder agrees: it
stores a run as part of a baseline only when the run is within its own budget and allocated nothing
(`BaselineJudgement.OnlyTheBaselineIsMissing`), so neither pass contributed a run.

**Reading the file and building the world are outside the measured time, for both scenarios.** Both happen in
the scenario's `Start`, which `econ bench` calls before it ticks, so neither the read nor the world build is
inside any tick sample. The recorded run's world build is in its own `Start` the same way, so the ratio
compares ticking against ticking. The three counts above report the read and the build beside the ticks, so
nothing is hidden: were they counted in, the replay would need 1,301 ticks to absorb ~21 ms, which is a
further 16 ns a tick.

**Evidence.**

- Fast check: `GREEN in 28.5s` (build 7.6 s, fast tests 18.2 s, guard scan 2.7 s), notes for review only.
- `Scenarios_TheReplayScenario_PlaysBackTheRecordedRunsTicksAtATenthOverIt`: the scenario's ticks, budget,
  thread count, zero byte allowance and its `MedianLimit` of the run-report scenario at 110 %.
- `BenchJson_TheReplayScenario_PlaysEveryRecordedTickAtNoAllocationAndReadsAgainstTheRun` (slow): a real
  `econ bench engine --json` pass over the three scenarios; 1,301 ticks played, 1,401 checkpoints compared, a
  non-empty final hash, a replay file with bytes in it, both nanosecond counts present, 0 bytes allocated, the
  median limit naming the run-report scenario, exit 0. Passed in 1 m 57 s.
- `econ` CLI, looked at by hand: the five Release `econ bench engine --json --record` passes above, and the new
  CI step's own shell loop run locally against all four shipped scenario files - `autosave-load` (4,365 byte
  replay, 200 of 200 checkpoints compared), `core-load` (4,329 bytes, 200 of 200), `diag-load` (164 bytes, 2 of
  2, its checkpoint interval being 100) and `turn-order` (647 bytes, 6 of 6), each `econ replay --threads 2
  --json` exiting 0 with no first difference.

### Decision: which run the replay scenario is measured against (T10, 2026-12-12)

**Question:** the budget is a ratio against "the recorded run", so the scenario needs a recorded run whose
time means the same thing as the replay's. Where does it come from?

**Options:** *record inside the replay scenario* - one scenario runs the world, then replays it, and reports
two times. It is self-contained, but `econ bench` measures one tick loop per scenario: the recording's ticks
would have to be timed by hand inside `Start`, outside the sampler that produces the median, p99, maximum,
hitch count and allocation figures, so the two numbers would be measured by different machinery and the
comparison would not be like with like. *reuse `engine:core-load-run-report`* - that scenario already runs
the shipped `core-load.json` with a replay being recorded, timed by the sampler; `MedianLimit` already exists
for exactly this ("a percent of another scenario's median measured earlier in the same pass") and is how
`engine:publish-load` is judged against `engine:publish-load-no-view`.

**Sources:** `src/Economicon.Cli/BenchmarkScenario.cs` and `src/Economicon.Cli/MedianLimit.cs` (the limit is
resolved against a scenario measured earlier in the same pass), `src/Economicon.Cli/EngineSuite.RunReport.cs`
(the run-report scenario already records a replay over the shipped file), read this session; and the five
passes above, where the two medians land within 1.1 % of each other both ways.

**Chosen:** reuse `engine:core-load-run-report`, declared through `MedianLimit`. Both numbers then come from
the same sampler in the same pass on the same machine under the same load, which is what "at most 1.1 times
the recorded run" has to mean to be a budget rather than a reading of the weather. It also means the replay
plays back the exact bytes that pass wrote, so the hashes can be compared as well as the times - hence
`ScenarioRun.FlushTheReplay()`.

### Decision: whether the nightly benchmark job needs a change (T10, 2026-12-12)

**Question:** the scenario has to join the nightly benchmark job; `nightly.yml` may be changed narrowly, but
no step may be removed.

**Options:** *add a step or an argument* - name the scenario in the workflow; but `econ bench` has no
per-scenario filter, so there is nothing to name, and a second invocation would run the whole suite twice.
*change nothing* - the nightly job runs `econ bench engine --against "$AGAINST" --json`, and the suite is the
unit: a scenario returned by `EngineSuite.Scenarios()` is in that pass.

**Sources:** `.github/workflows/nightly.yml` (the `bench` job's command) and `src/Economicon.Cli/BenchOptions.cs`
(the options are `--json`, `--record`, `--baselines` and `--against`; no filter), read this session.

**Chosen:** change nothing in `nightly.yml`. The scenario is in `Scenarios()`, so it is in the nightly pass
already, and the workflow keeps every step it had.

**Notes for review added by this change.**

- `benchmarks/baselines.jsonl` (the guard scan does not list it; the reason is here because the goal asks for
  one): the replay scenario's first baseline for the
  owner's PC - the median of five clean runs, 1,971,000 ns median, 2,136,000 ns p99, 2,354,900 ns maximum. No
  existing baseline's numbers changed; the writer re-sorted the file by scenario name, which moved the
  `presentation:input-frame` line into place (it had been appended out of order).
- `.github/workflows/ci.yml : changed (CI)`: one step added to the `native-aot` job, which
  records every shipped scenario with the regular build and replays each recording with the native binary. No
  step removed and none allowed to fail.
- `tests/Economicon.Cli.Tests/EngineSuiteTests.cs`: `Scenarios_TheOthers_CountNothing` lists the scenarios that
  report no counts; the new scenario reports five, so it moved to that test's list of scenarios that count.

**Follow-ups** (not tasks):

- The replay scenario's budget is the run-report scenario's (4 ms median, 6.9 ms p99, 13.9 ms maximum), so a
  pass on a busy machine fails it on the p99 and maximum like any other core-load scenario. That is the suite's
  existing behaviour on a loaded PC, not something this scenario adds.
- `econ bench` has no way to run one scenario, so proving a single scenario costs a full suite pass of about
  90 seconds. A filter would make a tight loop on one budget cheaper.

## 2026-12-12 — Finishing: two slow-tier tests the goal's own additions had left behind

The first full gate of the finish session was red on two tests the fast check never runs, both stale lists
rather than broken behaviour:

- `Economicon.Quality.Tests.EconProcessTests.UnknownVerb_ExitsTwo_...` spells the usage message's verb list out
  as a literal, and `replay` (T6) was never added to it. **Reason for the test change:** the verb list grew by
  the verb this goal adds; the test now expects `..., info, replay, rules, run, sweep`. The same message is
  checked against `Verbs.Names` in `DiagCommandTests`, which is why nothing caught it earlier.
- `Economicon.Cli.Tests.EngineSuiteTests.Bench_TheEnginesSuite_RunsEveryTickOfDiagLoad_AndReportsItWithNoByteAllocated`
  records a zero baseline on the fake test machine for every scenario of the engine suite, and T10's
  `engine:core-load-replay` had none. A missing baseline is a deliberate failure
  (`ScenarioJudgement.WhatTheBaselineSays`), so the suite exited 1 on that one scenario while its own budget
  and its zero-byte rule both held. **Reason for the test change:** one more
  `baselines.Record(TestBench.Machine, CoreLoadReplay, ...)` line, the same zero-against-a-standing-clock
  baseline the other thirty scenarios get. No budget and no real baseline moved.

Both are the task's own behaviour change reaching a test that spells the old shape out, which the tests rule
allows; neither loosens anything.

**Follow-up** (not a task):

- The engine suite's scenario list and that test's baseline list have to be kept in step by hand, and nothing
  fails until the slow tier runs. The test could record a zero baseline for every scenario the suite reports
  instead of naming them, which would make the next scenario free.

## Adversary round 1 (2026-12-12) — verdict FIX FIRST

The adversary ran the full gate itself in its own detached worktree at `0b294ad`: build 36.2s, tests (all)
572.0s, guard scan 4.4s, **GREEN in 612.7s**, with the same 12 notes, every one with a reason. It found five
things.

**Finding 1 (bug, `src/Economicon.Cli/ReplayCommand.cs:156`) → task T11.** A replay holding no checkpoints
replays as a pass: "0 of 0 checkpoints over 0 ticks. Pass.", `"pass":true`,
`"finalHash":"0000000000000000"`, exit 0. The only guard is
`played.CheckpointsCompared == replay.Checkpoints.Count`, vacuously true at 0. Reachable from this goal's own
use: a run whose first tick throws leaves a replay with no checkpoints, which goal.md asks for, and a
truncated file does the same. Evidence: `econ run scenarios/turn-order.json` wrote a 647-byte replay with 6
checkpoints; `head -c 156` of it replayed as a pass at `--threads 1`.

**Finding 2 (bug, `src/Economicon.Cli/ReplayCommand.cs:88`, `src/Economicon.Persistence/Replay.cs:194-206`)
→ task T12.** A damaged replay that gets past `Replay.ReadFrom` crashes with an unhandled exception and a
stack trace (exit 127) instead of the refusal the format doc promises. Three files at head: truncated to its
90-byte head (`ByteFormatException` from `CommandLogReader..ctor`), one flipped byte in the command-log chunk
(`ByteFormatException` at byte 13), and `MaximumLiveEntityIds` overwritten with -1
(`ArgumentOutOfRangeException` from `EntityIdAllocator..ctor`). `ChunkSize = 0` *is* handled (exit 2, named
message), which is the shape the other three should take. `Replay.InputsIn` reads the nine world inputs with
no range check, and `ReplayFuzzTests` fuzzes `Replay.ReadFrom` only, which is why none of this was caught.

**Finding 4 (untested, same line as finding 1) → folded into task T11.** Deleting
`&& played.CheckpointsCompared == replay.Checkpoints.Count` leaves `Economicon.Cli.Tests` fully green (fast
1056 passed, slow 130 passed in 12m48s). The adversary's control mutation (`World.Restore.cs:67`,
`store.Hash()` → `_ = store;`) *was* caught, so the suite is not blind in general. Same expression and same
probe as finding 1, so one task covers both.

**Finding 5 (goal, `src/Economicon.Cli/EngineSuite.cs:39`) → task T13.** goal.md's first *Done when* item
says the per-store hash is "off in `econ bench`'s Release runs, the same switch as M1's store access check".
`HashesEveryStoreEveryTick` is set nowhere outside its declaration and `= true` default, while
`ChecksStoreAccess = false` is set in seven bench and trail hosts. So every `econ bench` Release run measures
the debug cadence and the release cadence is measured nowhere. Agreed: this is a *Done when* item not met, not
a reading of the clause. Its effect on today's numbers should be nil, because every bench world uses
`checkpointInterval: 1`; T13 proves that rather than assuming it.

**Finding 3 (goal, goal.md Gates) — recorded, not a task.** Two parts. (a) CI on the branch head is red:
run `48988321890` on `0b294ad` has `native-aot`, `check (windows-latest)` and `check (macos-latest)` green,
and `check (ubuntu-latest)` red on
`HashTrail_WrittenByTwoProcesses_IsTheSameBytes: System.TimeoutException : ... econ.dll hash-trail engine ...
was stopped after 00:00:30`, with `compare-trails` red only because the linux trail artifact never arrived.
This is the pre-existing runner-timeout family, not this goal's: main's last five runs all fail
(`48968817228`, `48952030135`, `48950345481`, `48945247634`, `48920359056`), the goal touches nothing on the
`hash-trail` path, and locally `econ hash-trail engine` with `ECONOMICON_CI_ENTITIES=10000` takes 5.49s /
6.66s / 7.72s against a 30s timeout. `gh run rerun` is outside the allowed command set, so this session could
not re-run the jobs to confirm: the owner re-runs them, or the flake is his to take up as its own goal.
(b) nothing in `work/m2-replays/` records the `../tradegame-game` clause ever being run. Building there is a
write outside this repo, which is blocked, so it cannot be verified from this worktree either. The adversary's
grep is the evidence that stands: that repo references only `Economicon.Core` and uses none of the renamed
members, so the `World.HashInterval` → `CheckpointInterval` rename should not reach it.

**Follow-ups** (not tasks, from the adversary's notes)

- `econ bench engine` exits 1 on this machine on pre-existing M1 scenarios: `publish-load` median 1,061,100 ns
  against a 626,700 baseline (+69%, repeated at +60%), and `autosave-load` / `diag-load` maxima 2–3× budget.
  The diff touches no publish, autosave or view source, and `--against <merge-base>` was killed at the
  background limit, so it is unattributed. The new `engine:core-load-replay` scenario passes comfortably
  (median 1,681,500 / 1,672,900 ns against a 1,971,000 baseline, −15%; p99 ~1.8 ms, max ~2.1 ms; 0 allocated
  bytes; 0 hitches).
- `ReplayCommand` never passes `playing`, so the "extra module" refusal is reachable only from the public
  call, never from the CLI.
- `ReplayedRun.TheWorldOf` never sets the hash cadence, so a playback always hashes every store every tick.
  Nothing in this goal needs otherwise; a bisect goal would have to change it.
- The engine suite's scenario list and the slow test's baseline list are kept in step by hand (the follow-up
  already logged under the finishing section above).
- The ~3M-tick cap that `MaxReplayBytes` puts on a recording is now stated in `docs/formats/replay-file.md`
  (fixed in this session, the one note worth a minute).
- `benchmarks/baselines.jsonl` gained exactly one line, the new scenario, and `presentation:input-frame` moved
  for sort order only: no baseline re-recorded, no budget loosened.

## 2026-12-12 — T11: a replay with no checkpoint is refused, not called a pass

`econ replay` on a recording that holds no checkpoint printed "0 of 0 checkpoints over 0 ticks. Pass." with
`"pass":true` and exit 0 (adversary round 1, finding 1): the only guard was
`played.CheckpointsCompared == replay.Checkpoints.Count`, which is vacuously true at zero. Two real files read
as that recording — the replay a run that failed in its first tick leaves, and a replay cut off at the end of
its command log, which is a whole replay to the reader.

**What changed:** `ReplayCommand.Answer` names that case (`nothingToCompare`), takes it out of the pass
expression and answers `ExitCode.UsageError`; `Say` writes "The recording holds no checkpoint, so there is
nothing in it to compare a playback with." The `--json` summary is unchanged in shape and now opens
`"pass":false`. `docs/formats/replay-file.md` records the refusal beside the other exit-code rules.

**Evidence:** `pwsh -NoProfile -File scripts/check.ps1` → `GREEN in 89.3s` (build 40.1s, fast tests 37.3s,
guard scan 11.8s), with the same twelve notes for review as before this task and no new one.
New tests in `tests/Economicon.Cli.Tests/ReplayCommandTests.cs`:
`Replay_OfARecordingThatHoldsNoCheckpoint_SaysThereIsNothingToCompareAndDoesNotPass` (a run of the throwing
module that breaks on tick 0, so the run leaves a replay of no ticks),
`Replay_WithJsonOfARecordingThatHoldsNoCheckpoint_SaysItDidNotPass`,
`Replay_OfARecordingCutOffAtItsCommandLog_SaysThereIsNothingToCompareAndDoesNotPass` (the first 156 bytes of a
turn-order recording, with an arrange-time assertion that those bytes still read back as a replay holding no
checkpoint, so a format change fails loudly instead of testing nothing) and
`Replay_OfARecordingWithACheckpointAtNoTickTheWorldHashes_CountsItAndDoesNotPass`.

Acceptance 4 (the false-pass rule is covered) was checked by making the mutation: with
`&& played.CheckpointsCompared == replay.Checkpoints.Count` deleted from the pass expression,
`Replay_OfARecordingWithACheckpointAtNoTickTheWorldHashes_CountsItAndDoesNotPass` fails (1 failed, 23 passed);
the clause was restored and the project is green again (24 passed).

**Looked at through the CLI:** recorded `scenarios/turn-order.json`, cut its 647-byte replay to its first 156
bytes and replayed both. The whole recording: "6 of 6 checkpoints over 6 ticks. Pass." / "Final hash
db328d2d95c105c5", exit 0. The cut one: "0 of 0 checkpoints over 0 ticks. Fail." / "The recording holds no
checkpoint, so there is nothing in it to compare a playback with.", exit 2, and `--json` opening
`{"pass":false,...,"checkpoints":0,"checkpointsCompared":0,...}`.

### Decision: which exit code a recording with nothing to compare leaves (T11, 2026-12-12)
**Options:** (a) exit 1, the code a playback that ran and differed leaves: the smallest change, since the
verb already answers 1 whenever the pass expression is false, but it tells a tool the replay ran and
disagreed, which is exactly what did not happen. (b) exit 2, the code the verb already answers for a replay
that is wrong with the build or unreadable (`docs/formats/replay-file.md`, "the replay handed to the verb is
wrong with the build, as an unreadable file is"), and the code `Replay.ReadFrom` already produces through
`RefuseCheckpointsTheSnapshotHasPassed` for the neighbouring case of a replay whose checkpoints could never
be compared.
**Sources:** the goal's own wording for the "recorded on something else" code — the one non-zero code agents
choose, "never 1, which means the replay ran and differed" — and `docs/formats/replay-file.md:118-136`, read
this session; the precedent in `src/Economicon.Persistence/Replay.cs` (`RefuseCheckpointsTheSnapshotHasPassed`).
**Chosen:** (b), exit 2. The same reasoning the goal gives for the "recorded elsewhere" code applies here: a
recording with nothing in it to compare is a fault of the file handed to the verb, not a difference the
playback found. The full `--json` summary is still written (not the refusal line that
`ReplayRecordedElsewhereException` produces), because every field in it — zero checkpoints, zero compared —
is what a tool needs to see why, and it keeps one JSON shape for everything a playback answers.

**Follow-up:** the "every checkpoint has to have been compared" rule lives only in `ReplayCommand`. The public
`ReplayedRun` reports `FirstDifference` and `CheckpointsCompared` and leaves the verdict to its caller, so the
next caller (a diff or bisect verb, a game) has to repeat the rule. Worth moving onto `ReplayedRun` as a
single `Passed` when there is a second caller; today adding it would be public surface with one user.

## T12 — Refuse a damaged replay that gets past the reader (2026-12-12)

The adversary's round-1 finding 2: three damaged files left `econ replay` with exit 127 and a stack trace
instead of the documented refusal. All three now exit 2 with a message naming what was wrong, and the fuzz
reaches the run, not only the reader. Three cycles:

**1. The reader validates the nine world inputs** (`e65530a`). `Replay.InputsIn` read the nine numbers a world
is built from and handed them to `WorldBuilder`, so a flipped byte reached a constructor: `MaximumLiveEntityIds`
of -1 came out of `EntityIdAllocator..ctor` as `ArgumentOutOfRangeException`. Each input now goes through
`WorldInputIn`, which refuses it with `ByteFormatException` naming the input, its allowed range and the value
found, at the byte it was read at. Floors mirror `WorldBuilder`'s own rules (chunk size, maximum live entity
IDs and checkpoint interval at least 1, the other six at least 0). Tests: eleven cases in `BadReplayTests`
(`ReadFrom_OfAReplayWhoseWorldInputIsTooSmall_RefusesIt` over all nine inputs, one for a value larger than any
world, one for a caller's own lower limit), with `Replays.SetWorldInput` patching the bytes.

**2. The verb catches what the reader cannot see** (`e95afed`). A replay reader does not read inside a chunk,
so a command log or snapshot start that is not what it says is first read where the run is built.
`ReplayCommand.PlayItBack` caught three exception types and not `ByteFormatException`; it now does, printing
the same `Cannot play '<path>' back: <what was wrong>` line and exit 2. Tests:
`Replay_OfARecordingCutOffBeforeItsCommandLog_...`, `Replay_OfARecordingWhoseCommandLogIsDamaged_...` and
`Replay_OfARecordingWithRoomForNoEntities_...` in `ReplayCommandTests`. The first two failed with the
adversary's unhandled exception before the catch arm existed (2 failed of 6, from
`CommandLogReader..ctor` through `ReplayedRun.TheCommandsOf`); the third passed from cycle 1 on, since the
reader now refuses that number.

**3. The fuzz goes through the run, not only the reader** (`6b8875d`).
`PlayingBackADamagedRecording_RefusesItWithAMessageAndNothingElse` (fast, 2,000 cases, 158 ms) and
`PlayingBackManyDamagedRecordings_...` (slow, 100,000 cases, ~1 s) damage a recording of a real run — a run
from tick 0 and one that starts from a snapshot — and feed every case that reads back through
`ReplayedRun.Of`. Anything but the four refusals `ReplayedRun.Of` documents (`ByteFormatException`,
`WorldLoadException`, `ReplayRecordedElsewhereException`, `InvalidOperationException` for a module this build
has not) fails the sample, and each refusal must carry a non-empty message. The three counts (refused by the
reader, refused while the run is built, played back) are asserted separately so no path can go untested; of
2,000 cases, measured 2026-12-12: **1,343 refused by the reader, 77 refused while the run is built, 580
played back**.

**Evidence:** `pwsh -NoProfile -File scripts/check.ps1` → **GREEN in 71.2s** (build 31.0s, fast tests 30.0s,
guard scan 10.1s). The "Notes for review" lines are all from earlier tasks; this change added none. Slow test
run separately: `PlayingBackManyDamagedRecordings_RefusesEachWithAMessageAndNothingElse` passed in 1 s.
`dotnet test tests/Economicon.Cli.Tests --filter "~ReplayCommandTests"` → 27 passed;
`tests/Economicon.Persistence.Tests --filter "~ReplayFuzzTests"` → 4 passed.

**Looked at through the CLI:** recorded `scenarios/turn-order.json` (647-byte replay, 90-byte head), then
replayed three damaged copies of it — the adversary's exact three files:

- cut to its 90-byte head → `Cannot play 'head-only.erpl' back: At byte 0, reading the opening bytes
  (RawBytes): needs 4 bytes, 0 left.`, exit 2
- first byte of the command log's `ECMD` flipped → `Cannot play 'damaged-log.erpl' back: A command log starts
  with the bytes '45434D44', and this one starts with '44434D44'.`, exit 2
- maximum live entity IDs overwritten with -1 → `Cannot read 'no-entities.erpl': At byte 58, reading the
  replay's maximum live entity IDs: a world is built with a maximum live entity IDs of 1 to 16777216, found
  -1.`, exit 2

The whole recording still replays: `--json` opens `{"pass":true,...,"checkpoints":6,"checkpointsCompared":6}`,
exit 0.

**Notes for review, reason:** `src/Economicon.Persistence/PublicAPI.Unshipped.txt` gains
`ReplayReadLimits.MaxWorldInput` — the new caller-supplied ceiling the validation needs (see the decision
below).

### Decision: how a replay's world inputs are bounded above (T12, 2026-12-12)
**Options:** (a) a floor only, mirroring `WorldBuilder`'s rules: enough to turn the adversary's -1 into a
refusal, but `EventCapacity`, `CommandCapacity`, `CommandPayloadByteCapacity` and `StartingEntityRows` are
allocated eagerly in `WorldBuilder.Build`, so a flipped high byte asks for gigabytes and comes out as
`OutOfMemoryException` — not a refusal, and flaky in the run-building fuzz. (b) a fixed ceiling in the
reader: no new public surface, but it is the engine guessing how big a caller's worlds are. (c) a ceiling the
caller passes, as every other replay bound already is: `ReplayReadLimits.MaxWorldInput`, default 16,777,216.
**Sources:** `src/Economicon.Sim/WorldBuilder.cs` (`RefuseSettingsNoWorldCanHave` and the eager array
allocations in `Build`), `src/Economicon.Persistence/ReplayReadLimits.cs` (every other bound on a replay is
the caller's), and the measured fuzz distribution above, read and run this session.
**Chosen:** (c). It keeps the one rule the format already has — a replay is read inside bounds the caller
set — and the default is derived, not guessed: 16 MiB per input is about 64 MiB of arrays at worst, 167 times
the largest scenario this repo ships. The playback fuzz passes `ByteLimits.DefaultCount` (65,536), the limit a
game playing recordings of tens of entities would pass, which is why a damaged number is refused by the reader
there instead of allocating for a world the recording never had.

### Decision: how the damaged-file tests build their damage (T12, 2026-12-12)
**Options:** (a) write a replay from bad world inputs, through the writer: reads naturally, but it tests the
writer's validation as much as the reader's, and a writer that starts refusing bad inputs would silently stop
testing the reader. (b) patch the bytes of a real recording (`Replays.SetWorldInput`, the CLI's
`WithRoomForNoEntities`, `WithADamagedCommandLog`).
**Sources:** the adversary's own three files, which were byte patches of a recording; the chunk layout in
`src/Economicon.Persistence/CommandLogFormat.cs` and the head's order in `Replay.InputsIn`, read this session.
**Chosen:** (b). It is the damage that actually happens to a file on a disk, it is independent of anything the
writer does, and the CLI's helpers find their offsets from the file (`IndexOf("ECMD"u8)`), so a layout change
moves them rather than breaking them silently.

**Follow-up:** `WorldBuilder.RefuseSettingsNoWorldCanHave` still does not check `MaximumLiveEntityIds < 1`;
that value reaches `new EntityIdAllocator(...)` and comes out as `ArgumentOutOfRangeException` rather than the
`WorldLoadException` its neighbours raise. Nothing in the repo reaches it now that the replay path is guarded,
so it is a follow-up, not a task.

## T13: the per-store hash off in the runs a budget is measured on (2026-12-12)

`HashesEveryStoreEveryTick` was set nowhere outside its declaration, so every world `econ bench` built hashed
every store on every tick - the cadence a development run has, not the one a release run has (adversary round
1, finding 5; goal.md's first *Done when* item). Every host that leaves the store access check out now leaves
this out with it: the suite's own const beside `ChecksStoreAccess` (`EngineSuite.cs`), used by the six worlds
it builds (`diag-load`, `schedule-load`, `entity-load`, `publish-load`, `core-load`, `command-load`), and the
three hosts that build a world of their own: `CoreLoadWorlds`, `AutosaveLoad` and `CoreLoadTrail`.

**The cadence changes no number and no hash here, and now that is measured rather than assumed.** Every world
these hosts build checkpoints every tick (`CoreLoadHashesEveryTick = 1`, a literal 1 in `AutosaveLoad` and
`CoreLoadTrail`, the default 1 elsewhere), and `World.Tick` only consults the per-store intervals on a tick no
checkpoint falls on (`World.Tick.cs:77`): `tick % CheckpointInterval == 0` records every store, else
`HashTheStoresDueAt(tick)`. So the interval array the switch fills is never read, and a checkpoint hashes
every store whatever its interval. What the switch does change is what the release cadence *would* cost once a
scenario checkpoints less often than every tick - which is the point of measuring the release path.

**Evidence.**

- Fast check: `GREEN in 33.1s` (build 10.9 s, fast tests 19.2 s, guard scan 3.0 s). No new note for review:
  the twelve notes listed are T1-T12's, already reasoned above.
- `Scenarios_ThatRunAWorld_BuildItNotToHashEveryStoreEveryTick` (EngineSuiteTests): both suite worlds a
  started scenario builds say they do not hash every store every tick, and say nothing before they start. Two
  new `EngineSuite` properties carry it, beside the `*ChecksStoreAccess` pair the store access clause uses.
- `AutosaveLoad_TheWorldItBuilds_DoesNotHashEveryStoreEveryTick` (BenchWorldHashCadenceTests): the one host
  outside the suite whose world a fast test can reach, at the writer tests' size, with its checkpoint interval
  asserted at 1 beside the cadence, so the clause's reasoning is in the test and not only in a comment.
  Red before the fix (`Expected: False, But was: True` on both tests), green after.
- Release `econ bench engine --json`, this machine (AMD Ryzen 9 9950X3D, x64, windows, 16 logical processors,
  the agent job's mask `16-31`), 28 of 31 scenarios within budget, exit 1. `engine:core-load-replay` passes:
  median 2,008,500 ns against its baseline of 1,971,000 (+1.9 %), p99 2,215,300 (+3.7 %), max 2,375,900, 0
  bytes allocated, 1,301 ticks played and 1,401 checkpoints compared - the same two counts T10 recorded, from
  a 29,550 byte replay. The three that failed are the ones already recorded as unattributed above and are
  nothing this change touches: `engine:content-read` (median 324 ms against a 300 ms budget, content loading,
  no world), `engine:jobs-load-1-thread` (p99 6,918,600 ns against 6,900,000, the scheduler, no world) and
  `engine:publish-load` (its view adds 625,600 ns over the 500,000 it may add; the same failure as the
  1,061,100 ns median recorded above, now 1,001,600). `Get-Counter '\Processor(_Total)\% Processor Time'` read
  23-24 % busy with a game and two Chrome processes at the top of the list, which is the owner's PC as these
  rules describe it.
- Release `econ bench engine --against HEAD~1 --json`, the paired test the nightly job uses: **31 of 31 within
  the 5 % tolerance, 0 failed, exit 0**, 12 pairs a scenario, base `b3f449d` built from source, seed
  1806819707. Every median ratio lands between 0.954 and 1.009 - `engine:core-load-replay` 0.994 with an
  interval of [0.964, 1.013], `engine:autosave-load` 1.009 [0.970, 1.034], `engine:core-load` 0.986,
  `engine:publish-load` 0.986, `engine:diag-load` 0.998, `engine:schedule-load` 1.000. Nothing allocated a
  byte it was not allowed. That is the measurement behind the claim: at a checkpoint every tick, the switch
  costs and saves nothing.
- The hash trail is unaffected, by its fingerprints: `econ hash-trail engine --out ... --json` writes
  `engine:core-load` as 768 lines fingerprinted `54dfc6b39af92ff1`, the same count and the same fingerprint
  work/m2-play-sessions/progress.md recorded for the trail before this change, and the other five sections are
  untouched by it. `EngineTrailTests` and `HashTrailCommandTests` are green in the fast check.
- `econ` CLI, looked at by hand: the two Release bench passes above and the `hash-trail` write, read as JSON.

No baseline was re-recorded and no budget loosened. Nothing needed either: the three scenarios over budget are
pre-existing and the paired run holds them equal to the build before this one.

**Follow-up (already listed above, now with a second reason to do it):** `ReplayedRun.TheWorldOf` never sets
the hash cadence or the store access check, so `engine:core-load-replay`'s playback world still builds with
both on. The scenario passes its budget either way - the playback also checkpoints every tick - but a game
playing a recording back pays for both, and the scenario would not see it.

## Adversary round 2 (2026-12-12) — verdict SHIP

Round 2 re-checked round 1's five findings only, in its own detached worktree at `8314619`. Its own fast gate
there: build 24.2s, fast tests 25.9s, guard scan 3.8s, **GREEN in 53.9s**, with the same twelve notes round 1
saw and no new one. **No finding.** All five are fixed, and it could not break any of them again.

- **Finding 1 (zero-checkpoint replay called a pass) — fixed.** The 156-byte cut of a `turn-order` recording
  now answers "0 of 0 checkpoints over 0 ticks. Fail." / "The recording holds no checkpoint, so there is
  nothing in it to compare a playback with.", exit 2, `"pass":false` in `--json`. Forcing
  `nothingToCompare` to `false` fails three tests (24 passed, 3 failed), so the throwing-run case is really
  tested.
- **Finding 4 (the false-pass mutation survived) — fixed.** Deleting
  `&& played.CheckpointsCompared == replay.Checkpoints.Count` now fails
  `Replay_OfARecordingWithACheckpointAtNoTickTheWorldHashes_CountsItAndDoesNotPass` (26 passed, 1 failed).
- **Finding 2 (a damaged replay past the reader crashed) — fixed as a rule.** The three files round 1 built,
  rebuilt byte for byte, each exit 2 with a named message, as do an empty file, 300 random bytes, a missing
  path and a directory path. Removing the floors from `WorldInputIn` fails all nine
  `ReadFrom_OfAReplayWhoseWorldInputNoWorldCanHave_...` cases plus the playback fuzz (12 passed, 10 failed), so
  every one of the nine inputs is bounded, not just the three the probes hit; removing the new
  `catch (ByteFormatException)` arm fails two tests. The playback fuzz really goes through `ReplayedRun.Of`
  over two recordings, 100,000 cases in 860 ms. All nine inputs at the 16,777,216 ceiling replay cleanly with
  the same final hash, so the bound holds at its own boundary.
- **Finding 5 (`HashesEveryStoreEveryTick` set nowhere) — fixed.** Every host that sets `ChecksStoreAccess`
  now sets the cadence with it, 1:1, in `EngineSuite`, `AutosaveLoad`, `CoreLoadTrail` and `CoreLoadWorlds`;
  flipping all four back fails two tests. Release `econ bench engine --json` on this machine:
  `engine:core-load-replay` passes at 1,953,100 ns median against its 1,971,000 baseline (-0.9%), p99
  2,233,700, max 2,480,300, 0 allocated bytes, 0 hitches. `git diff 0b294ad..HEAD` over `benchmarks/`,
  `quality/`, `.github/`, `scripts/`, `.claude/`, `docs/agents/` and `CLAUDE.md` is empty: no baseline
  re-recorded, no budget loosened, no test deleted, skipped or suppressed to get green.
- **Finding 3 (Gates) — reasoning stands, and part (a) resolved itself.** CI run `49006680498` on the pushed
  head `15160e2` is success on all five jobs, including `check (ubuntu-latest)` and `compare-trails`: the
  `hash-trail` runner timeout round 1 saw is gone (main merged a CI child-process timeout change at 17:11
  today). Part (b) is unchanged: `../tradegame-game` references only `Economicon.Core` and names none of the
  renamed members, so the clause stays inferred from the reference graph, never run, because building outside
  the repo is blocked.

**Follow-ups from round 2's notes** (none blocks; none is a task):

- Flipping only `CoreLoadWorlds.cs:223` and `CoreLoadTrail.cs:133` back to hashing every tick fails no test:
  no test reads either host's cadence, and at `checkpointInterval: 1` the trail bytes are identical either way.
  Behaviourally inert today, but those two lines can come undone silently.
- The fast tier's 2,000-case playback fuzz passed with all nine input floors removed; only the 100,000-case
  slow one caught it, so the fast tier's share of "refused while the run is built" cases is thin for that
  damage class.
- Both fuzz tests' count thresholds run on a random CsCheck seed (the pre-existing reader fuzz's pattern), so
  an unlucky seed could flake `refusedBuilding > cases/100`.
- With `--json`, the three newly reachable `Cannot play ... back` refusals print a plain stderr line and no
  JSON (the pre-existing shape for an unreadable file), while `ReplayRecordedElsewhereException` does answer
  in JSON.
- `engine:core-load-replay`'s `replayReadNanoseconds` and `worldBuiltNanoseconds` are setup outside the
  measured tick and are not budgeted; easy to misread in the JSON.
- The branch does not contain main's CI-timeout change, so the green run above could still be load-dependent
  until main is merged in.
- Round 2's own Release `econ bench engine` ran while the full gate had the machine, so eight pre-existing
  scenarios came in over budget there. Noise, not a regression: T13's `--against HEAD~1` run (31/31 within 5%)
  on a quiet machine is the evidence on record, and `engine:core-load-replay` passed in both.

## Merging main before the pull request (2026-12-12)

Round 2 said SHIP on `8314619`, whose CI run `49006680498` was green on all five jobs. The two docs commits
that followed (`15160e2`, `12025ad`) changed nothing but goal files, and their run `49010452547` came back
`failure`: `check (windows-latest)` red at `[FAIL] tests (all) 1,568.3s` with four `Economicon.Quality.Tests`
child processes timing out at `tests/Economicon.Quality.Tests/Command.cs:29` — the nested `check.ps1` stopped
after 5 min in `Check_WithAPublicApiChangeAndTheDeclaredApiUntouched_IsRedNamingTheSymbolUntilItIsReverted`,
and `dotnet build` of a fixture stopped after 60 s in three `Build_...` tests. `compare-trails` then failed only
because the windows trail artifact never arrived.

That is the pre-existing runner-timeout family, not this goal: the identical source was green on windows forty
minutes earlier, and main already carries the fix (`9254db7 test: scale child-process timeouts on CI runners`).
`gh run rerun` is outside the set agents may call, so the remedy is the one round 2 itself recommended:
`git merge origin/main` (`e2ae1f5`), which brings the timeout scaling in and makes the branch mergeable.

Main had advanced by the whole `m4-render-core` goal (115 files, +10,467/-1,053). One file conflicted,
`tests/Economicon.Cli.Tests/EngineSuiteTests.cs`: the scenario-name list, resolved as the union in the order
the merged `EngineSuite.cs` produces (`SpritesLoad` last, `CoreLoadReplay` after `CoreLoadRunReport`); and a
second hunk where this branch's new `Scenarios_ThatRunAWorld_BuildItNotToHashEveryStoreEveryTick` met main's
move of `Bench_ASuiteNothingBelongsTo_NamesBothSuitesTheVerbRuns` to `BenchSuitesTests.cs` — the new test kept,
the moved one dropped (it lives in its new home with main's longer suites list).

The gate on the merge is green; its numbers and the branch head's CI run are in summary.md under Checks.
