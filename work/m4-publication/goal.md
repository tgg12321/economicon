# Published view data: the sim copies what open views subscribed to into presentation-owned buffers at the tick boundary, and the frame takes the newest finished copy without ever waiting

- **Status:** approved
- **Size:** feature
- **Created:** 2026-12-09, drafted by Claude under the owner's delegation of 2026-12-09 (overnight push; he reviews decisions after the fact), from the approved epic's Breakdown (item 7). The epic leaves this child no choice beyond its guardrails, so *Owner decides* holds only the guardrails and one question that is asked only if it arises (the float boundary)
- **Parent:** m4-platform-2d
- **Repo:** economicon

## For the owner
**Name:** The game hands the picture its data
**Summary:** The game copies only what an open screen asked for at the end of each step. The picture takes the newest finished copy and never waits, and the game never waits for the picture. Moving things also hand over where they were, so motion can look smooth.
**You'll get:**
- The picture never waits for the game, even when a step runs long
- 100,000 moving things handed over in half a millisecond or less
- Only data an open screen asked for is copied; nothing else costs time
- Mods hand their own data to their own screens the same way

## Why
Design §4.2 splits the sim from the frame: "The frame never waits for the sim. The sim runs on its own
threads and rendering runs at its own frame rate. At each tick boundary the sim publishes the data that open
views have subscribed to into presentation-owned buffers: a short, bounded copy, never the whole state.
Rendering and UI read only those buffers." Things that move between ticks "opt into interpolation by
publishing their previous value too". §4.7 adds that presentation never writes back. §5 allows floats in
tier L code only in the explicit conversion at the presentation boundary. On `main`, ECON0100
(`m1-determinism-analyzers`) enforces this strictly: floating point may appear in a tier L assembly only
inside the declaration of an explicit conversion operator, such as `Fixed64`'s explicit conversion to `double`
in `Economicon.Core`. Today `Economicon.Sim` has a `World`, a `ModuleBuilder`, systems and a
`SystemPhase.Publish` (`m1-world-schedule`), but nothing hands data out of a world to another thread.
`m4-game-host`, `m4-sample`, `m4-frame-bench` and every M5 screen read the sim only through what this child
builds. The hand-over must therefore be right before anything draws from it: no torn reads, no waiting on
either side and no effect on the world's hashes.

## Done when
Items 1 and 2 need only what is on `main` today. Items 3 to 5 need `m1-table-stores-hashing` on `main`.
Items 6 and 7 need `m1-entities` on `main` (see *Waiting on other lanes*). Item 8 closes the goal.

- [ ] **1. The hand-over never waits.** A public type in `Economicon.Sim` hands each finished publication
      from the sim thread to a reader on another thread, through buffers that belong to the reader's side.
      Whoever builds it passes in the number of buffers. That number must be at least what the chosen scheme
      needs, and a smaller one throws an exception naming the minimum, with a test.
      progress.md has a decision record (workflow doc, *Decide with evidence*). It compares at least two real
      schemes, for example a triple buffer swapped with one atomic exchange, and a sequence lock. It cites
      sources opened in this goal, gives measurements at `publish-load`'s size, and names the memory-ordering
      guarantees the chosen scheme relies on. A scheme whose reader or writer retries or spins counts those as
      waits, so it cannot meet this item.
      Tests run the writer and a reader on two threads over at least 100,000 hand-overs and show:
      - the reader never sees a half-written publication: every row of each test publication carries its
        tick, and every take checks all rows;
      - the ticks a reader takes never go backwards;
      - after the writer stops, the next take returns the last publication written;
      - while a reader holds one publication for 1,000 ticks, the writer publishes every tick without
        blocking, and the reader's next take returns the newest;
      - a reader that takes before anything is published gets a clear "nothing yet", never stale or empty data
        that looks like a tick.

      The public API gives a sim-side wait count and a reader-side wait count. Any block, spin or retry counts
      as a wait, and both counts stay 0 in every test. After warm-up, writing, taking and releasing allocate
      exactly 0 bytes (`Allocation.Measure` from `Economicon.Testing`). The stress test is a fast test, small
      enough for the gate, and runs in CI on Windows x64, Linux x64 and macOS ARM64 (ARM64's weaker memory
      ordering is the case that matters). A larger run is a slow test.
- [ ] **2. Floats only at the boundary, under the rule as it is on `main`.** The `Fixed64` and `long` values
      a publication copies are converted to floating point during `Publish`, on the sim thread, as part of
      the copy. Converting after the hand-over, on the reader's thread, does not count.
      The code may not add floating point to any tier L assembly beyond what ECON0100 already admits on
      `main`, which is an explicit conversion operator's own declaration. ECON0100 refuses a floating-point
      cast, field, array, local or parameter anywhere else in a tier L assembly. So the buffers and the code
      that writes converted values into them sit on the reader's side, in an assembly with no sim tier, and
      `Economicon.Sim` reaches that code without referencing a presentation assembly. In this goal the
      reader's side is the test project and `testmods/TestMod.Presentation`.
      The decision record covers:
      - the shape, with at least two options compared;
      - the floating-point form (`float` or `double`);
      - where `m4-game-host` will take the engine's own writer from.

      If `float` is chosen, the smallest explicit `Fixed64` conversion to it is added to `Economicon.Core`;
      `double` already has one.
      Every tier L assembly builds clean with no suppression, no change to any analyzer and no line in
      `quality/approved-exceptions.txt`. A test compiles a tier L snippet that does arithmetic on a converted
      value and shows ECON0100 refuses it.
      Fixed-input tests pin the converted values for 0, negative values, the largest and smallest values,
      the smallest step, and values that round. The decision record states the rounding.
      If no shape fits these limits without a new project, park the question (see *Owner decides*). Items 1
      and 3 to 7 go on, publishing `Fixed64` and `long` values unconverted until it is answered.
- [ ] **3. Publications and subscriptions by ID** *(needs `m1-table-stores-hashing` on main)*.
      **Registering.** A module registers a publication under a `NamespacedId` through `ModuleBuilder`, the
      same call for engine and mod code. The publication names the table store columns it copies and declares
      them as reads, through the declared-access check `m1-table-stores-hashing` shipped. The built `World`
      owns its publications; two worlds in one process share none, and nothing here is static. Tests show
      that:
      - registering two publications under one ID fails the world build with an error naming the ID and both
        modules;
      - a publication that reads a store it did not declare fails the way a system does;
      - subscribing to an ID no module registered fails with an error naming the ID.

      **Subscribing.** A view subscribes and unsubscribes by ID through the public API, from a thread other
      than the sim's, while the world advances. The change takes effect at the next `Publish`, and a
      two-thread test shows it.
      **The copy.** In `Publish`, the world copies each subscribed publication and nothing else. The public
      API gives a count per publication, and a test shows an unsubscribed publication copied 0 times over 100
      ticks and a subscribed one copied every tick.
- [ ] **4. Opt-in previous values, and publishing never changes the world** *(needs
      `m1-table-stores-hashing` on main)*.
      **Previous values.** A publication opts into interpolation when it is registered. It then also
      delivers each row's value from the previous tick, aligned row for row with the current value, and the
      tick of each. Tests show that:
      - a row that changed shows its old and new values;
      - a reader that skips ticks (takes tick 10 after tick 7) gets tick 9's values as the previous ones,
        never tick 7's;
      - the first publication after subscribing has previous equal to current;
      - a publication without the opt-in copies no previous values (a byte count shows it).

      The blend between previous and current at frame time is presentation code and is not built here (see
      *Scope*). The decision record states the format a blend reads.
      **No change to the world.** Over 100 ticks of a test world, the hash trail is identical with no
      subscriber, with every publication subscribed, and with a reader holding one buffer for 50 ticks. A
      publication has no way to write a store: either its API makes it impossible or the access check catches
      it. The decision record says which, and a test shows it. After warm-up, a tick with subscribed
      publications, previous values and a reader on another thread allocates exactly 0 bytes on the sim
      thread.
- [ ] **5. A mod can use it** *(needs `m1-table-stores-hashing` on main)*. `testmods/TestMod` (tier L)
      registers a publication of its own table store (`testmod:...`), with previous values, through the
      public API alone. `testmods/TestMod.Presentation` (no tier) subscribes to it by ID and reads it through
      the public API alone. A test shows it reading, on another thread, the values TestMod's system wrote.
      If `TestMod.Presentation` is not on `main` when the task runs, this goal creates it with only that
      reader: no render reference, declared public API files, no `EconomiconSimTier`, `IsAotCompatible`.
      progress.md says so, and `m4-render-core` adds its drawing to it later. No engine file names either mod.
- [ ] **6. Entity publication** *(needs `m1-entities` on main)*. A publication can copy components of the
      entities that have a given set of components. Each row carries its `EntityId`. Rows are in ascending
      `EntityId` order within each archetype, and archetypes are in `m1-entities`' recorded order. With
      previous values opted in, tests show that:
      - an entity that moved has its old and new values on one row;
      - an entity spawned this tick has previous equal to current;
      - an entity removed this tick is absent;
      - a reader that skips ticks gets the last tick's previous values for every entity it sees.

      A decision record says what happens when the entity count outgrows the reader's buffers: either they
      grow off the sim thread, or the copy fails with an error naming the publication and the counts. A test
      covers the chosen behaviour. In `publish-load`, the sim thread never allocates per tick after warm-up.
- [ ] **7. `publish-load` and its budget** *(needs `m1-entities` on main)*. `EngineSuite` has
      `engine:publish-load` from *Performance*, with a reader thread standing in for the frame and taking the
      newest publication continuously. On the owner's PC in Release, `econ bench engine` runs it within
      budget against a committed baseline for that PC: exactly 0 bytes per tick on the sim thread, and both
      wait counts 0 over the whole run. The numbers are in progress.md.
      `econ bench engine --json` reports, in report fields of its own:
      - the copy's median, 99th percentile and maximum time;
      - rows and bytes copied per tick;
      - the publications copied;
      - both wait counts.

      The per-tick copy time, rows and bytes copied, and the sim-side wait count are also world metrics
      (`MetricSampler`), so any world with publications shows them. Each existing scenario still meets its
      budget against its stored baseline, which is not re-recorded.
- [ ] **8. Gates.** `pwsh scripts/check.ps1 -Full` is green here. It is also green in `../tradegame-game` built
      against this worktree, with no file in that repo changed. CI on the goal branch is green: the three OS
      jobs, the NativeAOT job and the hash comparison. `Economicon.Sim` and every other headless project still
      reference no presentation assembly. The architecture test `m4-render-core` adds covers this if it is on
      `main`; otherwise this goal adds one, and whichever lands second merges the two. progress.md has a
      decision record showing where an outbound event channel (§4.7) would later sit beside the data without
      changing the publication's public API. No event channel is built.

## Scope
**In:**
- The hand-over between the sim thread and a reader thread: its buffer scheme, its wait counts and its
  decision record.
- The float conversion during the `Publish` copy, in the shape item 2 describes. This includes the
  reader-side writer for the test project and `TestMod.Presentation`, and the smallest explicit `Fixed64`
  conversion it needs.
- Registering publications by ID through `ModuleBuilder`, with declared reads; subscribing and
  unsubscribing by ID from another thread; copying only subscribed publications in `Publish`.
- Opt-in previous values for interpolation, for table stores and entities.
- Entity publication over `m1-entities`' archetype tables.
- Copy time, rows, bytes and wait counts as world metrics and `econ bench --json` fields; the
  `publish-load` scenario and its baseline.
- TestMod's publication, and the reader in `testmods/TestMod.Presentation` (created here if not yet on
  `main`).
- Decision records:
  - the buffer scheme and its memory ordering;
  - the float boundary's shape, form and rounding;
  - where the copy sits in `Publish` relative to hashing;
  - the interpolation format;
  - buffer growth;
  - how a publication is kept from writing;
  - room for outbound events.

**Out:**
- Drawing the published data, and a drawn check of it (`m4-sample` draws it); the frame loop that takes it
  (`m4-game-host`).
- The blend between previous and current values at frame time, and the fraction it uses. This is
  presentation code that needs the host's clock (`m4-game-host`).
- The game host, its threads and game speed (`m4-game-host`); the sim's worker pool (`m1-jobs`).
- Outbound sim events delivered to presentation (§4.7, M5). This goal only leaves room for them in a
  decision record.
- Views, a view registry, and screenshots by view ID (`m4-game-host`, `m4-control-screenshots`).
- `core-load` itself (`m1-acceptance`) and the heaviest tick (`m4-frame-bench`).
- Any change to ECON0100 or any other analyzer; any new project other than `TestMod.Presentation`; any new
  package; any change to `tradegame-game`.

## Decisions already made
- **The frame never waits for the sim, and the sim never waits for the frame** (§4.2, epic). The copy is
  short and bounded, and only what open views subscribed to is copied. Rendering reads only these buffers,
  never live state. A slow tick slows game time and drops no frame.
- **Publication types live in `Economicon.Sim`; the buffers belong to the presentation side** (epic,
  *Scope*). `Economicon.Sim` is tier L and headless: it references nothing in presentation and loads no
  graphics library.
- **The conversion to floats happens inside `Publish`** (§5, epic), within ECON0100 as it is on `main`.
  Nothing converted is hashed or fed back into the world. Presentation never writes back (§4.7).
- **Interpolation is opt-in**, by publishing previous values (§4.2).
- **IDs are `pack:name`.** Registration goes through the module builder, the same call for engine and mod
  code (§4.6). Engine numbers a game or mod would tune, such as buffer count and buffer capacity, are passed
  in by whoever builds the world or the reader (epic, *Moddability*).
- **No statics of our own.** Publications belong to a world, and many worlds in one process share nothing.
- **No new package.** The epic grants none to this child.
- **Code stays AOT-compatible** (principle 8): no reflection. `publish-load` in `EngineSuite` puts the copy
  and the hand-over in the NativeAOT job's published `econ`.
- **Implementation choices are researched** and recorded (workflow doc, *Decide with evidence*). Prior art is
  evidence for trade-offs, never copied.
- **The owner games on this PC.** New baselines may be recorded on a busy PC for now and re-recorded later in
  a quiet window. A budget measured while other lanes run or while he plays is judged as measured: a pass
  stands, and a miss is re-measured on a quieter PC before it counts. Across all epics, only one lane at a
  time records a baseline (epic, *Parallel lanes*).
- **Native Windows only** for builds, tests and measurements; Linux and macOS are checked in CI.

## Approach
1. Research the hand-over first; it needs no store. Measure at least two schemes, then write the hand-over
   type, with its two-thread tests before its code. Run it on all three CI systems early.
2. The float boundary next; it needs no store either, and the analyzers are on `main`. On day one, build the
   smallest shape item 2 describes against ECON0100 and see whether it is admitted. If no shape fits, park
   the question (see *Owner decides*) and go on with unconverted values.
3. Publications and subscriptions over table stores, then previous values with the world-hash and
   allocation checks, then TestMod. Measure the copy of a 100,000-row table store with previous values early
   and record the numbers in progress.md as evidence (no budget). That way a copy that cannot meet 0.5 ms is
   found before `m1-entities` lands.
4. Entity publication last, then `publish-load` with its baseline.
5. Gates.

Rejected:
- the frame reading live sim state under a lock (§4.2 forbids the frame waiting);
- copying the whole state every tick (§4.2: only what open views subscribed to);
- converting to floats after the hand-over, on the frame thread (the epic places the conversion inside
  `Publish`);
- a publication that runs as an ordinary module system with write access (presentation never writes back,
  and the copy must not touch the hash trail);
- floating point in `Economicon.Sim` beyond what ECON0100 admits (a weakened check).

## Performance
Measured on the owner's PC (Ryzen 9 9950X3D) by `econ bench engine`, Release build.

| Child | Scenario | Budget | Where the number comes from |
|-------|----------|--------|-----------------------------|
| 7 `m4-publication` | `publish-load`: publishing the positions (and previous positions) of `core-load`'s 100,000 entities at the tick boundary | sim side median ≤ 0.5 ms, 0 bytes per tick; the frame waits 0 times | provisional (copy cost); §4.2 |

- **Sim side** is the time of the `Publish` copy of the subscribed publications, measured as its own step
  rather than as the whole tick. **The frame waits 0 times** means both wait counts (item 1) are 0 over the
  run, with a reader thread standing in for the frame and taking the newest publication continuously.
- **`core-load`'s 100,000 entities.** If `m1-acceptance`'s `core-load` world is on `main` when the task
  runs, the scenario publishes two `Fixed64` component values (standing for a position) of each of its
  entities; the decision record says which components. Otherwise the scenario builds the same entity shape
  itself (100,000 entities in 4 archetypes, 1,000 spawns and 1,000 removals per tick, a position of two
  `Fixed64` values on each), and progress.md records that. Either way, this is not a wait.
- The budget is provisional, as the epic says. If it is met, it stands. If it cannot be met, it is parked
  as a question with the measurements, while tasks that do not depend on it go on. Agents may tighten it,
  never loosen it.
- Every existing scenario still meets its budget against its stored baseline. Developer loop: no new limit.
  Each fast test stays within the gate's 1 s, and the large stress run goes in the slow tier. The summary
  states the full gate's time before and after.

## Moddability
There is no mod loader until M6, so a C# mod is handed in in-process. Any sim module, a mod's included,
registers a publication of its own stores by ID through the same `ModuleBuilder` call the engine uses, under
the same declared-read check. A view in a presentation assembly, a mod's included, subscribes to it by ID. A
mod's publications are copied, counted and reported exactly like the engine's. Buffer count and capacity are
passed in by whoever builds the world or the reader, so they can move into content without a rewrite. No
hooks, callbacks or options are added for modders. Proof: item 5 (`TestMod` publishes, and
`TestMod.Presentation` reads it by ID).

## Agents decide / owner decides
**Agents decide (record the choice in progress.md):**
- the buffer scheme, its memory ordering, and the minimum and default buffer count;
- the float boundary's shape within item 2's limits, the floating-point form (`float` or `double`) and its
  rounding;
- the shape of a publication (columns, row layout, struct-of-arrays or not) and how it names what it copies;
- where the copy sits in `Publish` relative to hashing and metrics;
- how subscription requests cross threads;
- the interpolation format;
- buffer growth when entity counts rise;
- how a publication is kept from writing;
- how the wait counts are defined in the chosen scheme (any block, spin or retry counts);
- the reader thread in `publish-load`;
- metric and report field names, public type and member names, and exception types;
- internal naming and file layout, and which test project holds the two-thread tests.

**Owner decides (park in questions.md):**
- **Only if no shape within ECON0100 as it is on `main`, without a new project, puts the conversion inside
  `Publish`.** The options are:
  - widen the analyzer's boundary rule (a weakened check);
  - add a new untiered project for the float writer (a departure from the epic's project list);
  - convert on the frame thread after the hand-over (a departure from the epic).

  Park it with the analyzer's message and the options. The hand-over, subscriptions and copy go on without
  floats meanwhile.
- Loosening any budget; re-recording a baseline; any package; any owner-controlled file not granted below;
  anything that weakens a check; any departure from the design doc or the epic.

## Owner files this goal may change
None needs a grant. Declared public API files (`src/**/PublicAPI.*.txt`, including a `Fixed64` conversion
in `Economicon.Core`'s), settings and CI are changed when the work needs them, each with a one-line reason
in progress.md (workflow doc, *Settings and test changes are yours, with a reason*).

## Waiting on other lanes
The epic's *Parallel lanes* rule (owner, 2026-12-09) applies. The epic's lane note starts this child once
`m1-table-stores-hashing` is on `main`. Starting items 1 and 2 earlier departs from that note. It is a
scheduling choice under the 2026-12-09 delegation, recorded for the owner's review: neither item needs a
store, and nothing merges before what it depends on.
- **Items 1 and 2** need only `main` today. `m1-world-schedule` (`World`, `ModuleBuilder`,
  `SystemPhase.Publish`) and `m1-determinism-analyzers` are both merged, so the epic's wait of the float
  conversion on `m1-determinism-analyzers` is already met.
- **Items 3 to 5** need `m1-table-stores-hashing` (the store interface, table stores, declared reads and
  writes, the hash trail). Plan them after items 1 and 2. Each task merges `origin/main` first. If that child
  is not there, the task is marked blocked with "waits on `m1-table-stores-hashing` reaching main".
- **Items 6 and 7** need `m1-entities` (archetype tables, entity ID order, command buffers). Plan them last.
  Each task merges `origin/main` first. If that child is not there, the task is marked blocked with "waits on
  `m1-entities` reaching main".
- A blocked wait is not an owner question. Use the names those children shipped, not the ones this goal
  guesses.
- **Clearing a wait.** At orientation, a session merges `origin/main`. For each task whose `blocked_by`
  starts with "waits on", it clears `blocked_by` if the named work is now on `main`, then picks tasks as
  usual. The orchestrating session does the same merge and clearing on the goal branch, and pushes it,
  before it restarts the autopilot.
- **Health while waiting.** When the only tasks left wait on another lane, status.md says Health `slowed`,
  with a `**Now:**` line saying the work waits for another part of the engine to land. `stuck` is for waits
  on the owner.

## Risks and unknowns
- **Torn reads and memory ordering.** A hand-over that works on x64 can fail on ARM64's weaker ordering. The
  stress test runs on macOS ARM64 in CI from the first task, and the decision record names the ordering it
  relies on.
- **The float boundary under ECON0100.** On `main` the rule admits floating point in a tier L assembly only
  in an explicit conversion operator's declaration. A buffer of floats or a cast in `Economicon.Sim` is
  refused. The conversion must therefore be written by reader-side code that `Publish` reaches. Whether
  that holds within the zero-allocation rule and without a per-element call is found on day one (see
  *Owner decides*).
- **Copy cost at 100,000 entities with previous values** may not fit 0.5 ms while entities spawn and are
  removed every tick. The early table-store measurement (Approach, step 3) finds out before `m1-entities`
  lands.
- **Previous values when ticks are skipped.** The sim, not the reader, has to keep the last tick's values;
  otherwise a reader that skips ticks blends across the wrong span. Item 4's test covers it.
- **Buffer growth** when entity counts rise can allocate on the sim thread. Item 6's decision record and the
  0-byte check keep that off the sim thread.
- **Two lanes may create `testmods/TestMod.Presentation`**: this goal and `m4-render-core`. Whichever comes
  second merges the other's project and adds only its own part.
- **The owner's PC is busy.** A reader thread on a loaded PC can be descheduled for long stretches. The
  scheme must hold under any delay, and timing tests judge only counts and order, never wall time.

## How the owner will check it
1. `pwsh scripts/check.ps1 -Full`: green.
2. In a quiet window: `dotnet run -c Release --project src/Economicon.Cli -- bench engine --json`. Expect
   exit 0, with `engine:publish-load` listed: its copy time within budget, 0 bytes per tick, both wait
   counts 0, and its baseline.
3. Read in `work/m4-publication/progress.md`: the hand-over decision record with its measurements, the float
   boundary record, and the early copy-cost numbers.
4. GitHub Actions on the goal branch: the three OS jobs, the NativeAOT job and the hash comparison, all green.
