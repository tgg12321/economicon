# Random numbers and IDs that are the same on every machine: counter-based random streams, `pack:name` IDs and the per-world entity ID allocator

- **Status:** approved
- **Size:** feature
- **Created:** 2026-12-08 by Claude from the approved epic's Breakdown, approved under the owner's delegation of children that follow the epic (2026-12-05, reconfirmed 2026-12-08: "work through the rest of m1 and we will reconvene"). The epic reserves no choice for this child beyond its guardrails, and no choice here clears the owner's bar (workflow doc, *Stop for the owner*), so *Owner decides* holds only the guardrails
- **Parent:** m1-core-sim-runtime
- **Repo:** economicon

## For the owner
**Name:** Repeatable random numbers and names
**Summary:** Gives the engine random numbers that come out the same on every PC and with any number of cores, so the same start always plays out the same way. It also sets one naming rule for the parts the engine and mods add, and numbers the things that come and go in a world.
**You'll get:**
- Random numbers identical on Windows, Linux and Mac, checked automatically
- The same random results however many cores share the work
- A million random numbers within the time of one frame
- Mods name their parts the engine's way and get their own random numbers

## Why
Tier L code has no random numbers today: `System.Random` is banned in simulation assemblies, and rightly, since
its algorithm is not promised across .NET versions and a shared generator gives different results when threads
take turns differently. Design §4.5 gives the answer: no shared generator; each draw comes from a stream derived
from (world seed, system ID, entity or chunk ID, tick), so a draw is the same whichever thread makes it and in
whatever order. The same pieces need IDs: systems, modules and every name a pack brings are `pack:name` (design
§2 principle 3, §4.4, §4.6), and a `World` owns an entity ID allocator (design §4.1, principle 4) whose IDs
later children store, sort and iterate by (design §4.3, §4.4). The world, the schedule, the entity tables and
the jobs (children 5 to 8) all stand on these.

## Done when
- [ ] **Namespaced IDs.** A public type in `Economicon.Core` holds a `pack:name` ID. Creating one from text
      accepts exactly the IDs the rule in *Agents decide* allows and rejects every other with an exception whose
      message quotes the text and names the reason; a test per reason (empty pack, empty name, no colon, more
      than one colon, a character the rule forbids, over the length limit). It exposes its pack and its name.
      Equality and order are ordinal, and a test shows the same order and equality under the invariant,
      `en-US` and `tr-TR` cultures. Each ID has a 64-bit key that is the same in every process and on every
      machine (never `string.GetHashCode`). `ToString()` prints `pack:name`, and parsing that text gives an equal
      ID. The engine's existing `pack:name` checks (bench scenario names, metric names) use the same rule, and
      every existing name in the repo passes it.
- [ ] **Entity IDs.** A public entity ID type and a public allocator in `Economicon.Core`, one allocator per
      world, no static state. Tests show: the same sequence of allocate and remove calls gives the same IDs on
      two allocators and in two runs; a removed ID reads as not alive; over at least 1,000,000 remove-and-allocate
      cycles that reuse storage, no removed ID ever reads as alive again; the default value is never allocated
      and reads as not alive; IDs have one total order, which later storage iterates in. Where the chosen layout
      has a limit (live IDs, reuses of one slot), passing it throws an exception naming the limit, and a test
      reaches it. After warm-up, allocating and removing allocate exactly 0 bytes (checked with the
      `Economicon.Testing` helper). `ToString()` prints one fixed, culture-invariant form that parses back to an
      equal ID.
- [ ] **Random streams.** A public stream type in `Economicon.Core` is derived from (world seed, system ID,
      entity ID or chunk index, tick); its n-th draw is a pure function of those and n. Tests show: the same
      10,000 keys drawn in order, in reverse and from 8 threads at once give identical values; changing any one
      part of the key by one (seed, system ID, entity ID, chunk index, tick) changes the draws; an entity stream
      and a chunk stream with the same number give different draws. Creating a stream and drawing allocate
      exactly 0 bytes.
- [ ] **Draws.** A stream gives: 64 random bits; a `long` in a range `[min, max)`; a `Fixed64` in `[0, 1)`, one
      of the 2³² steps of 2⁻³² in that range. Range draws have no modulo bias: the decision record names the
      method and its source, and a test reaches the step of that method that removes the bias (the redraw, for
      a rejection method) and checks the result is in range and repeatable. Tests at the edges: a range of one value returns it; `[long.MinValue,
      long.MaxValue)` works; `min >= max` throws naming the draw.
- [ ] **Random quality.** Fixed-input tests, each a chi-squared over at least 1,000,000 draws into 256 equal
      buckets, stay below the 99.9th percentile of their distribution for: one stream's successive draws; the
      first draw of 1,000,000 neighbouring entity IDs; of 1,000,000 neighbouring ticks; of 1,000,000
      neighbouring seeds; and the `[0, 1)` draw. The decision record for the algorithm cites its published
      statistical test results from a source opened in this goal.
- [ ] **Same bits everywhere.** A test folds into one fingerprint, compared with a constant in the test: at
      least 1,000,000 draws over generated keys (edges included: seed 0 and maximum, tick 0 and `long.MaxValue`,
      entity and chunk edges), every draw kind, the 64-bit keys of a fixed list of IDs, and the IDs an allocator
      hands out for a fixed sequence of allocate and remove calls. CI runs it on Windows x64, Linux x64 and macOS
      ARM64, all green with the same constant. progress.md shows the test turning red when one bit of the
      random function's output is changed. No `float`, `double`, `decimal`, `System.Math` or `System.Random`
      call is in the random streams, IDs or allocator (`git grep` in the summary shows it).
- [ ] **Benchmarks.** `econ bench` has the scenarios in *Performance*; on the owner's PC in Release each exits 0
      within its budget at exactly 0 bytes, and each has a committed baseline for that PC. The numbers are in
      progress.md.
- [ ] **A mod can use it.** `testmods/TestMod` creates IDs in its own pack, draws from a stream keyed by its own
      system ID and uses an entity ID allocator, through the public API alone. A test of TestMod's code checks
      one result of each, and that its stream's draws differ from an engine system's stream with the same seed,
      entity and tick. TestMod adds its own bench scenario that draws from its streams, reported by
      `econ bench` with its own baseline.
- [ ] **Gates.** `pwsh scripts/check.ps1 -Full` is green here. It is green in `../tradegame-game` built against
      this worktree, with no file in that repo changed. CI on the goal branch is green: the three OS jobs and
      the NativeAOT job.

## Scope
**In:**
- The namespaced ID type: the rule, parsing and validation, pack and name, ordinal equality and order, the
  64-bit key, `ToString`, its declared public API; the existing bench scenario and metric name checks moved onto
  the same rule.
- The entity ID type and the per-world allocator, with its declared public API.
- The world seed, the random stream type and its three draw kinds, with their declared public API.
- The quality tests, the cross-machine fingerprint test, the allocation tests.
- The `econ bench` scenarios in *Performance* and their baselines for the owner's PC.
- TestMod's use of all three and its scenario.
- Decision records for: the random algorithm (with its sources and measured speed), how a stream is keyed (how
  the system ID's key, the entity or chunk, the tick and the draw index enter it), the range method, the ID
  rule, the 64-bit key of an ID, the entity ID layout and the allocator's reuse order.

**Out:**
- The `World` that owns the seed and the allocator, and `SystemContext` handing a system its streams
  (`m1-world-schedule`). Here they are standalone types a world will hold.
- Hashing or snapshotting the allocator's state (`m1-table-stores-hashing` brings the store interface; the
  allocator keeps its state in plain values and arrays so that child can).
- Entity storage, components, command buffers, and reserving entity IDs from parallel jobs before a command
  buffer is applied (`m1-entities`).
- Per-chunk streams inside the job scheduler (`m1-jobs`; this goal makes a chunk stream, that one uses it).
- Dense integer IDs for content and the table that maps them back to `pack:name` (M3 content, M2 snapshots).
- Registries that detect two parts registered under the same ID (each child that registers things checks its
  own).
- Draws as `float` or `double` (tier A; nothing in M1 is tier A), and draws from distributions (normal,
  weighted choice, shuffles) beyond the three kinds, unless this goal's own scenarios or TestMod need one.
- An `econ` verb that prints draws or IDs. Nothing here holds world state yet; world state becomes inspectable
  with M2's `inspect`.
- Any change to `tradegame-game`.

## Decisions already made
- **Counter-based, no shared generator** (design §4.5): a draw is computed from (world seed, system ID, entity
  or chunk ID, tick) and the draw's index within that stream. No stream state is shared between threads or
  stored in the world.
- **IDs are `pack:name`** (design §2 principle 3, §4.4, §4.6). Order between IDs is ordinal; the schedule
  breaks ties by ID with it (design §4.4).
- **Namespaced IDs are for registration and load.** State refers to things by integer IDs, never by object
  references (design §4.3), so an entity ID is a plain value; the namespaced ID may hold its text.
- **A world owns its random root and its entity ID allocator** (design §4.1, principle 4). No static mutable
  state; lookup tables, if any, are read-only and fixed in source.
- **Tier L, integer-only** (design §5). Overflow throws, never wraps.
- **Where the types live:** `Economicon.Core`, the foundation project for RNG and IDs (design §3).
  `Economicon.Sim` is created by `m1-world-schedule` (epic, Scope).
- **What this goal assumes from `m1-fixed-math`** (approved, being built, not merged when this was written):
  only what its goal.md promises: a public `Fixed64` struct in `Economicon.Core`, Q32.32, with `Zero`, `One`,
  comparisons and access to its raw bits. If what it ships has no way to make a `Fixed64` from raw bits, add
  the smallest one this goal needs (covered by the grant below) and record it in progress.md. Use the names it
  shipped, not the ones guessed here.
- **No new package** (design §11). We build these ourselves.
- **Implementation choices are researched** (workflow doc, *Decide with evidence*). Prior art is evidence
  for trade-offs, never copied.

## Approach
0. This branch was made from `main` before `m1-fixed-math` merged. The first session merges `main` into it
   once `m1-fixed-math` is on `main`; until then, only tasks that do not need `Fixed64` are worked.
1. Measure first: a spike times at least two real counter-based candidates on the `rng-draws` shape (a fresh
   stream per draw, the worst case) and runs the neighbouring-key quality tests on each, before the public
   surface is built. A function that is too slow or correlates neighbours is found on day one.
2. The namespaced ID next, because a stream is keyed by a system's ID.
3. Streams and draws, each draw kind with its tests before its code. The fingerprint test lands with the first
   draw and grows with each piece, so CI checks the three machines from the start.
4. The entity ID type and allocator, its layout chosen by measuring the `entity-ids` scenario.
5. TestMod and the scenarios' baselines last.

Rejected: a stateful generator per system or entity, advanced and kept in world state (state to save and hash
for every stream, and a shared-state hazard under threads, which design §4.5 rules out); `System.Random`
(banned in tier L, and its algorithm is not promised across .NET versions); a generator package (design §11).

## Performance
Measured on the owner's PC (Ryzen 9 9950X3D) by `econ bench`, Release build, one thread, exactly 0 bytes per
tick after warm-up.

| Scenario (one tick) | Budget | Where the number comes from |
|---------------------|--------|-----------------------------|
| `rng-draws`: 1,000,000 draws, one stream per entity: 1,000,000 entity IDs, one system ID, one tick, one 64-bit draw from each entity's stream, folded into a sum so none is skipped | median ≤ 6.9 ms | epic, provisional (owner, 2026-12-06) |
| `entity-ids`: 1,000 allocations and 1,000 removals in an allocator holding 100,000 live IDs | median ≤ 100 µs | provisional, set under the owner's delegation without a measurement (one tenth of the epic's `entity-load` median, which includes the same spawns and removals); agents tighten it from the spike |

Provisional budgets follow the epic's rule: agents may tighten one from their measurements, never loosen it. One
that cannot be met is parked as a question with the measurements, and tasks that do not depend on it go on.
Parsing a namespaced ID happens at registration and load, never per tick, so it has no budget; the tick path
uses its precomputed 64-bit key. Developer loop: no new limit; each fast test stays within the gate's 1 s (the
million-draw quality runs and the fingerprint go in the slow tier if they need to). The summary states the full
gate's time before and after.

## Moddability
No content until M3, no mod loader until M6. A C# mod reaches exactly what the engine's own code reaches: the
namespaced ID, the entity ID and allocator, and the random streams are public types in `Economicon.Core`. A mod
names its parts in its own pack (`testmod:...`) under the same rule as the engine. A mod's system keys its
streams by its own ID, so under one seed its draws differ from every engine system's, and adding a mod does
not change the draws of any existing system. A mod holds entity IDs as plain values. A mod adds its own bench
scenario with its own budget and baseline. Nothing here is a number a game or mod would tune; the world seed is
handed in by whoever builds the world. No hooks, callbacks or options for modders. Proof: the *Done when* item
"A mod can use it".

## Agents decide / owner decides
**Agents decide (record the choice in progress.md):** the random algorithm (a keyed counter-based function
chosen by the spike's speed and quality numbers); how the key parts and the draw index are combined; how entity
and chunk streams are kept apart; the seed's type; the range method; the namespaced ID's character rule and
length limit (default: lowercase ASCII letters, digits, `_`, `-` and `.` on each side of one colon, at most 128
characters; strict on purpose, because loosening it later breaks no existing name while tightening it would);
how an ID's 64-bit key is computed; the entity ID's layout (for example a slot index with a reuse counter, or a
counter that is never reused) and the allocator's reuse order, chosen by measurement with `m1-entities`' lookup
from ID to row in mind; internal naming, namespaces and file layout; public member names; exception types
(default: `ArgumentException` for a bad ID, `ArgumentOutOfRangeException` for a bad range,
`InvalidOperationException` for a passed limit); the `ToString` form of an entity ID; how the fingerprint and
quality inputs are generated; whether the scenarios report extra numbers.
**Owner decides (park in questions.md):** loosening any budget; re-recording a baseline; any package; any
owner-controlled file not granted below; anything that weakens a check; any departure from the design doc.

## Owner files this goal may change
- `src/**/PublicAPI.*.txt`: declare the namespaced ID, the entity ID and allocator, the seed and the random
  stream, any raw-bits constructor `Fixed64` needs, and any new public member the scenarios need

## Risks and unknowns
- **The `Fixed64` it needs is not on `main` yet.** This branch starts without it; see *Approach*, step 0. If
  `m1-fixed-math` ships a different surface than its goal describes, follow what shipped.
- **Neighbouring keys.** A weak mix makes the first draws of entity 5 and entity 6, or of tick 9 and tick 10,
  correlated even when each stream alone looks random. The spike runs the neighbouring-key tests on every
  candidate before one is chosen.
- **Speed of a fresh stream per draw.** `rng-draws` derives a stream for every draw, which is the core-load
  shape; 6.9 ms for 1,000,000 is about 7 ns per stream and draw. The spike measures it first.
- **A fixed-input statistical test can fail by chance** (about 1 in 1,000 per test). If one does, the decision
  record shows the failure and a larger sample; the input is never changed until it passes.
- **The ID's 64-bit key and the random function are part of every result.** Changing either later changes every
  draw of every world, and with M2 every saved replay. Both are settled in this goal and frozen by the
  fingerprint.
- **The entity ID layout is read by later children** (storage, jobs, M2 snapshots); costly to change once they
  build on it. Measure it here.
- **`System.Math` is banned in tier L.** A 64×64→128-bit multiply some candidates need sits on it; `UInt128`
  multiply may avoid it. A way past the ban is `quality/approved-exceptions.txt`, which only the owner can
  change. Check early.
- **Context size.** Plan each research spike and its implementation as separate tasks.

## How the owner will check it
1. `pwsh scripts/check.ps1 -Full`: green.
2. `dotnet run -c Release --project src/Economicon.Cli -- bench <suite> --json` (the summary names the suite):
   exit 0, `rng-draws`, `entity-ids` and TestMod's scenario listed with their numbers and baselines.
3. Read in `work/m1-rng-ids/progress.md`: the spike's speed and quality numbers per candidate, the decision
   records, and the fingerprint turning red on a one-bit change.
4. GitHub Actions on the goal branch: the three OS jobs and the NativeAOT job, all green.
