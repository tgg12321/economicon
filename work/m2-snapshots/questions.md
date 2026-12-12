# Questions for the owner

One question is parked, Q1, and it blocks no task: it is about the quick check's own time limit, not about
anything this goal builds. The one choice `goal.md` reserves for the owner (a different state layout, if
copying the stores at a tick boundary cannot meet the budget) was **not** parked: T1's measurement met the
budget with room.

## A1 (planning, 2026-12-10): The copy in memory and the compressed file are two layers, built in that order
**Question:** Does the snapshot exist as an in-memory copy of the stores before it is chunked and compressed,
or is it only ever bytes written straight through a compressor?
**Options:** One layer (copy and compress in one pass) is fewer parts and one less copy of 32 MB, but it puts
the compressor's choice, the chunk format and the background worker inside the same task as the store
read-back and the continuation check, and the compressor is not chosen until T6's benchmark. Two layers (a
snapshot object over pooled store-byte buffers, then a chunked compressed form written from it) match
`goal.md`'s *Approach* steps 3 to 5 and the epic's split of the boundary copy from the background work, let
T4 and T5 land green and tested before a compressor is picked, and keep the "same bytes as the hash" check on
bytes nothing has compressed.
**Chosen:** Two layers. T4 builds the snapshot in memory over reused buffers; T6 writes and reads it as
chunks; T7 moves the writing to the host's thread. The plan's task boundaries follow that split.
**To change it later:** T4's and T5's public shapes and their tests would be rewritten; the stores' read-back
(T3), the compressor choice (T6) and the worker interface (T7) would stand as they are.

## A2 (T4, 2026-12-11): A snapshot numbers the stores in the world's own store order
**Question:** Should the ID table's store section number a world's stores in the order its modules
registered them, as goal.md words it, or in the world's own store order?
**Options:** The order the modules registered them in is not kept anywhere: `WorldStores.Of` sorts the
stores by their ID at the world's build and keeps the array in that order
(src/Economicon.Sim/WorldStores.cs:60-90), which is also the order `HashTrail` lists them in
(src/Economicon.Sim/HashTrail.cs:60-80) and the order every store-by-store comparison between two runs
already uses. Keeping registration order as well would mean a second list on every world, and two worlds of
the same modules in another module order would then give the same stores different dense IDs, which is the
thing a dense ID table exists to stop. The world's own order gives one world one numbering whatever order
its modules registered, and matches the trail a loaded world is compared against.
**Chosen:** dense ID 0 to one less than the store count, in the world's own store order (ordinal ID order),
which `World.GetStore(int)` and the hash trail both walk. `WorldSnapshot.Ids`' `engine:stores` section and
`WorldSnapshot.GetStore(int)` are in that one order.
**To change it later:** the snapshot's store numbering and T6's byte form would move, and a world would have
to keep its registration order; nothing outside the snapshot reads these dense IDs yet.

## A3 (T6, 2026-12-11): Copies are packed quickly rather than as small as they could be
**Question:** Which compressor and which of its levels packs a snapshot, given that a copy is taken every
hundred ticks and the packing has to finish before the next one starts?
**Options:** Measured on the owner's PC in Release on a copy of `autosave-load`'s world (36,524,528 bytes),
`tmp/compress-bench/`: Brotli quality 1 writes 80.1% of the bytes in 67 ms; Brotli quality 4 writes 75.1% in
283 ms; Brotli quality 5 writes 55.3% in 1,020 ms; Brotli quality 11 writes 50.7% in 56 s; deflate's fastest
level writes 83.1% in 227 ms and its best 64.2% in 1,587 ms. A hundred ticks of that world is about 400 ms of
wall time, which is all the time a copy has before the next one is taken, so only Brotli quality 1 and
deflate's fastest level finish in time, and of those Brotli is three times faster for a smaller file.
**Chosen:** Brotli at quality 1, with a window of 4 MiB, one compressor a copy flushed at each chunk's end.
A copy of that world writes 29,251,025 bytes in 76 ms and allocates 32 bytes whatever the world's size.
**To change it later:** two constants in `SnapshotChunks` (the quality and the window). The byte form does
not move: it carries no compressor or level, so a copy written at another quality reads back through the same
reader. A file written before the change still reads, because Brotli reads any quality it wrote. What would
have to be redone is the numbers in progress.md and `autosave-load`'s baseline, since both the save's time
and its size would move.

## Q1 (T6, 2026-12-11): Should a quick check allow more than a second for one check while you play?
**Decision:** The quick check fails any single check that takes over a second. Raise that to three seconds?
**Why it matters:** The quick check runs after every step of every goal. While you have a game, a browser and
a virtual machine open, it fails for no reason, and the work stops until someone looks.
**Choices:**
- **Allow three seconds** (recommended): the same checks, judged against a limit your own machine can meet
  while you play. Three times the room, and anything genuinely slow is still caught.
- **Keep one second, move the slowest checks to the thorough check**: the quick check stays as quick as it is,
  but a few things are then only checked at the end of a goal and on the build service.
- **Leave it as it is**: nothing to decide now, and whoever hits it runs the check again and carries on. It
  costs a few minutes each time and can stop an unattended session.
**Recommendation:** The limit is there to keep the quick check quick, and it still would be: the slowest of
the 1,645 checks takes a third of a second. One second only ever fails because your machine is busy.
**Question:** Should `$FastTestLimitSeconds` in `scripts/check.ps1:22` be raised from 1.0 s, and to what?
**Context:** The limit makes `check.ps1` red when any fast test's reported duration is over 1.0 s
(scripts/check.ps1:102-107). Three different fast tests have tripped it in this session, on a PC where
`steamwebhelper`, `qemu-system-x86_64`, `chrome` and a game were resident (the condition
docs/agents/workflow.md calls the normal one: "The owner games on this PC while agents work... a check that
only holds on an idle PC is wrong"):
- `Advance_AfterARestoreMidRun_GivesTheSameHashTrailAsTheRunItWasTakenFrom(8,8)` at 1.2 s - T5's, and the one
  real case: two worlds of 10,000 sim events a tick over thirty ticks each. Fixed in T6 by taking the fast
  span to ten ticks, where it measures 117 ms at worst.
- `Section_WrittenTwiceInOneProcess_HoldsTheSameLines` (tests/Economicon.Cli.Tests/CoreLoadTrailTests.cs:62)
  at 1.0 s, one run in eight. Identical on `main`.
- `ClearAndReadFrame_FrameAfterFrame_AllocatesNothing` at 1.0 s, in the run the stop gate took.
- `MeasureEveryThread_OfAJobWhoseWorkersAllocate_AnswersTheirBytesAndNoneOfItsOwn` at **5.2 s** and
  `Advance_OfTheCoreLoadWorldAfterWarmUp_AllocatesNothingOnTheTickThreadOrAnyWorker(8)` at 1.1 s, in a later
  stop-gate run. The first measures 5 times its limit, not a hair over it.

A full fast run measured right after, with the same programs resident, put **every one of 1,645 fast tests
under 342 ms**, and only five over 270 ms (`Advance_OfTheCoreLoadWorldAfterWarmUp_...` among them, at
283 ms). So these are not marginal tests: any test can read over a second when the machine spikes, and which
one does is chance. That is what makes it the limit's question and not each test's.

**What the spikes are.** While the stop gate was reading 5.2 s, this machine had **63 `dotnet` processes
holding 7.8 GB of its 31 GB, every one of them a minute old**: not leftovers of mine, but builds and test
runs of the other goals' worktrees (`economicon--m2-play-sessions` and `economicon--m4-render-core` appear in
their command lines), five of them `Economicon.Quality.Tests`, whose own tests each run a whole nested gate.
So the load that makes the limit fail is not only the owner playing a game - it is **the project's own
parallel agent sessions**, which is the normal way this repo is worked. A limit that a second concurrent
session can break is a limit every goal will keep tripping over.
**Options:**
- **Raise `$FastTestLimitSeconds` to 3.0** (recommended). The slowest fast test is 342 ms, so a 3 s limit is
  still nine times the real worst and would still catch a test that has become genuinely slow, while a spike
  of three times a test's own time no longer makes the gate red. One line of `scripts/check.ps1`.
- **Keep 1.0 s and move whatever trips it to `[Category("Slow")]`.** Rejected as the first answer: the two
  that tripped are an allocation test and a trail-agreement test, both of which the performance and test
  rules want in the fast tier precisely because they are exact and quick, and the measurement says the
  problem is not their own time. It is also unbounded work: any of the 1,645 can be next.
- **Leave it.** The gate is green on most runs, and a red one names its own cause. The cost is a stopped
  unattended session each time (this one), and an agent that cannot tell this flake from a real failure
  without re-running.
**What it did at the end of T7.** The strongest reading yet, and the reason this is the limit's question and
not any test's: the session's stop gate came back red with **nine** fast tests over the second at once, in
five different projects (a restore run, three job-pool cases, a log-writing case, a profiler case, an
allocation-measuring case, a window case and a tick-timing case that read **6.1 s**), with the build itself
taking 64 s against 8 s and the guard scan 12.8 s against 2.4 s in the green run two minutes earlier.
Nothing of the repo had changed between them. The machine at that moment: **64 `dotnet` processes holding
6.5 GB, the newest 58 seconds old**, none of them this session's. The next run of the same check, unchanged,
was `GREEN in 44.6s`. A limit nine unrelated checks break together is measuring the PC, not the code.

**Answer:** Option 1 (owner, 2026-12-11): raised to 3 s; the orchestrator changes scripts/check.ps1 on main.

## A4 (T7, 2026-12-11): A copy asked for while the last one is still being packed is turned down
**Question:** What happens when a snapshot is asked for while the previous one is still being compressed and
written: wait, skip or refuse?
**Options:** .NET's own bounded producer-consumer queue offers exactly four behaviours for a full queue
(`System.Threading.Channels.BoundedChannelFullMode`, read 2026-12-11): `Wait` ("Waits for space to be
available in order to complete the write operation"), `DropNewest`, `DropOldest` and `DropWrite` ("Drops the
item being written"). `Wait` is out: the sim thread would be waiting on a disk inside a tick, which is the
one thing goal.md's *Non-goals* and the epic forbid. `DropOldest` is out too: the oldest copy is the one
already half written to the stream, and its bytes cannot be taken back. That leaves dropping the new copy,
and the only choice left is whether the asker is told. Telling it costs nothing and a host that is not told
cannot report an autosave that did not happen.
**Chosen:** the newest is dropped and the asker is told: `SnapshotWriter.TrySave` answers false, copies
nothing, writes nothing and counts the refusal in `SavesRefused`. Nothing is allocated and nothing waits,
which a test measures (`TrySave_WhileEveryPooledCopyIsStillBeingWritten_AllocatesNothingAndDoesNotWaitForTheSave`).
How many copies may be in flight at once is the pool size the host passes, so a host that would rather queue
a save than lose one passes two or more; with one copy, one save is written at a time.
**To change it later:** `TrySave`'s answer and the counter would stay; a host that wanted to wait instead
would be given a separate call that blocks, and nothing of the byte form, the copy or the pool would move.

## A5 (T8, 2026-12-11): A copy writes no line to the world's log; the run's report carries it
**Question:** Should every snapshot also write a line to the world's log, which goal.md leaves to the agents?
**Options:** A line a save would cost the writing thread a string and the log's own buffer, which is the one
place this goal promises a flat number of bytes a save (32 bytes, whatever the world's size), and the
benchmark's own world writes its log to nowhere so the line would be measured and never read. Against that,
the report already carries every save: its tick, what the tick cost with the copy in it, what the background
took, the bytes it was and became, and the bytes it allocated, which is more than a log line would say and in
a form a program can read. A real game host that wants a line writes one where it asks for the save.
**Chosen:** no line. `SnapshotWriter` logs nothing and the scenario logs nothing; `econ bench --json` reports
every save, and `SnapshotWriter`'s counters (`SavesWritten`, `SavesRefused`, `Progress`) are what a host
reads while a save is being written.
**To change it later:** one line where a save is handed over or written, and the benchmark's own byte-per-save
number would move; nothing of the byte form, the pool or the report would.

## A6 (T10, 2026-12-11): The shipped scenario runs the world and claims its grid; saves stay in the benchmark
**Question:** The shipped `autosave-load` scenario file is meant to leave a report "with the autosave numbers
in it". Scenario file format 1 has no setting for taking saves and report format 1 has no section for them,
so what does the shipped file's report carry?
**Options:** (a) Extend both formats: a `settings.autosaveEveryTicks` in the scenario file and a `saves`
section in `report.json`. Format 1 refuses a file holding a field it does not have
(`docs/formats/scenario-file.md`, *What is refused*, reason 4), so this is a new format version of two
shipped formats, their readers, their goldens and their docs - a goal of its own, and goal.md's own *Done
when* item for this task asks only that "`econ run` on it exits 0 and later children run it like any other".
(b) Ship the world and let the report carry the world's own numbers, with claims about the grid so the report
shows the state the snapshot work added. The save numbers already have a reader: `econ bench --json` reports
every save of the `autosave-load` suite scenario (T8), which is where goal.md's *Report* item puts them.
**Chosen:** (b). `scenarios/autosave-load.json` names `engine:core-load` and `engine:autosave-load`, runs 200
ticks on 8 threads with a checkpoint every tick, and claims four of the grid's cells, so `report.json` carries
both modules, a hash trail of a state that holds the 32 MB grid, and four claims about the grid's own values,
all held. Measured: `econ run scenarios/autosave-load.json --json` exits 0, `pass` true, 4 of 4 claims held.
**To change it later:** the file gains a settings field and the report a section, both behind a format
version bump; the file's modules, its claims and the catalog entry would stay as they are.

## A7 (T12, 2026-12-11): A kind of thing with nothing on it is turned down when the world loads
**Question:** `ModuleBuilder.AddArchetype()` with an empty component set is legal and a mod reaches it in one
line, but an entity of such an archetype has a row in no store: does the engine refuse the world, or record
those rows in the snapshot and restore them?
**Options:** Refuse at registration (`EntityTables.AddArchetype`) is where every other impossible archetype
is caught (a duplicate component, another world's component), adds nothing to the snapshot, and fails the
load through `WorldLoadException` naming the module and the fix (one marker component, a `byte` column is
1 byte a row). Recording the rows needs a new engine store for the one component-less table - byte form,
golden, read-back refusals, fuzzing, a hash-trail and ID-table entry - for rows that carry no value;
deriving them at restore (the live IDs of the allocator less every row the component stores restored) needs
no new bytes but adds an O(slots) pass to every restore and would turn a crafted snapshot whose allocator
and component rows disagree into a world with extra bare entities rather than a refusal.
**Chosen:** Refuse at registration. The refused input carries no information - an entity with no component
has nothing but its ID - and the fix is one component. See the decision record in progress.md (T12) for the
probe's measured numbers.
**To change it later:** no snapshot bytes depend on it, so the refusal can be dropped and the rows recorded
or derived later without a format change; what rests on it is one check and three tests.

## Q2 (finish-goal, 2026-12-11): Should the no-pause rule for copies be judged only while measuring?
**Decision:** The copy run fails if anything else in the same program pauses to tidy memory. Judge that only
while measuring?
**Why it matters:** The copy run is also used inside the checks, where another check's memory pause fails it.
The build service went red that way on one machine, and your own PC can do the same while you play.
**Choices:**
- **Judge it only while measuring** (recommended): the rule stays exact where nothing but the copies is
  running, and the check that shares a program with a thousand others only reports what it saw.
- **Let a shared program switch the rule off**: the copy run is told it is sharing and stops judging pauses,
  the way the limit on a single check already steps aside when checks run inside checks.
- **Leave it as it is**: nothing to change, but any run of the checks can go red for a memory pause that has
  nothing to do with copies, and nobody can tell that from a real one without reading the log.
**Recommendation:** While measuring is where the number means anything: on a quiet pass the copies cause no
pause at all. Judging it inside the checks only reports what every other check in the program did.
**Question:** `AutosaveLoad` counts its collections as deltas of `GC.CollectionCount(0..2)` and
`GC.GetTotalPauseDuration()` (`src/Economicon.Cli/AutosaveLoad.cs:315-329`), and `Faults()` fails the
scenario on any generation-2 collection in that window (`AutosaveLoad.cs:188`). Those counters are
process-wide. Should the zero-generation-2 budget be judged only where the process is the bench, should the
host be able to say the process is shared (as `check.ps1`'s nested run already drops the 1 s fast-test
limit), or should it stay as it is?
**Context:** `tests/Economicon.Cli.Tests/BenchAutosaveLoadReportTests.cs:128` runs a small `autosave-load`
pass inside the NUnit host and asserts `collectionsOfGeneration2` is zero, so a collection any other test in
that host causes fails the pass and reddens the gate. CI run 48758789038 (`6397dec`) is that: on
macos-latest the **outer** full run of the same test passed and only the **nested** `check.ps1` inside
`PublicApiGateTests` - a second test host and a build on the same loaded runner - saw
`collectionsOfGeneration2` = 1. The same test was green on macOS earlier the same day (48744756199), and
windows-latest, ubuntu-latest and native-aot were green on `6397dec`.
**Evidence (the adversary's probe, round 2).** The committed pass, unchanged, measured while one unrelated
thread in the same process allocates: exit code 1, `gen0 41 gen1 41 gen2 41`, and in the JSON
`"failures":["test:autosave-load: the measured ticks saw 41 garbage collections of generation 2, where the
budget allows none."]`, while `"allocatedBytes":0` and `"savesRefused":0`. The allocation number is
thread-scoped and stayed honest; the collection counts and `collectionPauseNanoseconds` are not. On a quiet
Release pass of the real bench suite, `engine:autosave-load` reports **0 collections of any generation and
0 ns paused**, so the budget is met where it is measured.
**Options:**
- **Judge the budget only where the process is the bench** (recommended): `Faults()` keeps failing on a
  generation-2 collection under `econ bench`, where the baseline and the budgets live and the process runs
  nothing else, and the fast-tier test asserts the counts are *reported* (present, non-negative) rather than
  zero. The in-process test keeps catching a missing or malformed report; the budget keeps being judged where
  the number means something.
- **Let the host say the process is shared.** `AutosaveLoad` takes a flag, as `check.ps1` already passes its
  nested run one to drop the 1 s fast-test limit, and does not fail on collections when it is set. Keeps one
  assertion wording in the test, but adds a way for a real regression to go unjudged if a caller sets the
  flag by mistake.
- **Leave it.** Every run of the gate anywhere can go red for a collection outside the autosave path, and an
  agent cannot tell that from a real regression without opening the step log. It has cost one CI job already.
**Why this is the owner's:** either of the first two changes what a check fails on, and the workflow puts
loosening a check or a budget with the owner whatever the reason.
**Answer:** Option 1, the recommended one (owner, 2026-12-11): judge the zero-generation-2 budget only where the process is the bench; the in-process test asserts the counts are reported.
