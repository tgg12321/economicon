# Orders that change the world: actions, commands with validation and rejection events, sim and outbound events, and tunables held in a store

- **Status:** approved
- **Size:** feature
- **Created:** 2026-12-09, drafted by Claude under the owner's delegation of 2026-12-09 (overnight push; he reviews decisions after the fact), from the approved epic's Breakdown (child 4). The epic reserves no choice for this child beyond its guardrails, and no choice here clears the owner's bar (workflow doc, *Stop for the owner*), so *Owner decides* holds only the guardrails
- **Parent:** m2-commands-persistence
- **Repo:** economicon

## For the owner
**Name:** Orders that change the world
**Summary:** Every outside change to a world now arrives as an order the world checks first. A bad order changes nothing and leaves a note saying why, the same on every machine. Mods can also send each other messages and offer settings that change only by order.
**You'll get:**
- Orders checked the same way on every machine; bad ones change nothing
- A note for every refused order, saying why
- Settings mods can offer, changed only by an order so replays stay exact
- A thousand orders per step for at most one extra millisecond

## Why
Today nothing can change a world from outside. `World` (on `main` from `m1-world-schedule`) runs its schedule
and nothing else; state changes only inside its systems. Design §4.7 and principle 5 ask for one mutation path:
an **action** is a validated state change whose validation lives inside the sim and is the same whoever acts; a
**command** is an action arriving from outside (a player, the console, a peer, a test, later the control API), a
serializable struct `{ CommandType, PlayerId, TargetTick, Sequence, payload }`, applied in (player slot,
sequence) order, and an invalid command is a deterministic no-op plus a rejection event. AI systems call the same
action code directly and are never logged. **Sim events** let modules and mods react to each other without
referencing each other, read later in the same tick in a fixed order; **outbound events** are what presentation,
logs and metrics receive at `Publish`. Design §9 makes **tunables** typed, ranged, registered by modules and
changed only by commands, so replays stay faithful. This child is the root of the epic's command chain
(*Approach*, step 3): `m2-play-sessions` runs every world inside a session that feeds this queue and records its
log; `m2-snapshots` and `m2-saves` keep the commands queued for later ticks; `m2-replays` replays them;
`m2-control-api` submits commands and sets tunables through what this child builds.

## Done when
Items and clauses marked **[waits]** need work that may not be on `main` when this goal starts; their tasks are
planned after every task not marked [waits] (see *Approach*, step 0, for the blocking rule). Items 1 to 5 need
`m1-world-schedule` (on `main`) and `m1-table-stores-hashing` (this child's start gate).

- [ ] **1. Commands and the per-tick queue.** A public command type in `Economicon.Sim` carries design §4.7's
      fields (command type as a `NamespacedId`, player slot, target tick, sequence, payload). Commands enter a
      world only through one public submit call, made by the host between ticks; it takes the payload as bytes
      (as sessions, command logs and saves will hand commands in). A command whose target tick is T applies
      during tick T's `ApplyCommands` phase, in an engine step (added as `WorldPartBuilder.AddStep` adds engine
      steps) that runs before every module system of that phase; a command whose target tick is `World.Tick`
      applies on the next `Advance`. Within a tick, commands apply in (player slot, sequence) order whatever
      order they were submitted in: a test submits the same commands for several target ticks forward, reversed
      and interleaved, and gets identical store values and hash trails. Refused at submission with an exception
      naming the values, and with no state change (one test each): a target tick already run; a second command
      with the same (target tick, player slot, sequence); the queue's command capacity or payload byte capacity
      reached (both passed in by whoever builds the world); a payload over the per-command size limit (passed
      in); a submit call made while a tick runs (from a system), naming the system (systems call actions
      directly). A public read lists every command queued for later ticks in apply order with its payload bytes;
      a fresh world built from the same inputs and given that list reaches the same hash trail as the original
      (what `m2-snapshots` keeps). After its tick, a command leaves the queue. After warm-up, submitting and
      applying allocate exactly 0 bytes with the queue filled to capacity (`Allocation.Measure` from
      `Economicon.Testing`).
- [ ] **2. Actions, command types, validation and rejection.** Through `ModuleBuilder` (the same call for engine
      and mod code), a module registers an action (`pack:name`) with its validation, its apply step and its
      declared store reads and writes, and a command type (`pack:name`) that runs an action. Registering two
      actions or two command types under one ID fails the world build naming the ID and both modules, with a
      test. Validation runs when the command applies, against the state at that moment (after the tick's
      earlier commands), never at submission, and returns accept or a rejection reason named by `pack:name`. A
      rejected command changes no store (a test compares the hash trail with a world that never received it)
      and produces a rejection event carrying the command type, player slot, sequence, target tick and reason. A
      command of a type no module registered is rejected with an engine reason, never an exception. A system
      that calls the same action directly with the same input gets the same verdict and the same state change
      (a test compares the two worlds' trails); its call is not queued and makes no rejection event (the reason
      is returned to the system). In debug runs (as M1's access check defines them): validation that writes a
      store fails naming the action and the store; an apply step that writes a store its action did not
      declare fails naming the action and the store; a system calling an action whose writes the system did
      not declare fails naming the system, the action and the store. One test each. **Agents can see it:** each
      rejection writes one line through `World.Log` with the tick, the engine step that applied it, the command
      type, player slot, sequence and reason; the engine registers metric series for commands applied and
      commands rejected per tick on `World.Metrics`, published the way the world publishes its other metrics.
      A test checks the lines and series for ticks with known commands (metrics published every tick in the
      test); writing them allocates exactly 0 bytes after warm-up.
- [ ] **3. Sim events and outbound events.** A module registers event types by `pack:name` with a payload
      struct; a duplicate ID fails the world build naming it and both modules. A system, or an action's apply
      step, publishes through the context it runs in; systems later in the run order of the same tick read a
      type's events in design §4.7's order (publishing system's run order, then sequence within that system;
      events an action publishes while applying a command order as the engine's command step). Tests show: two
      publishers registered by modules in either order give the same read order; a system ordered before a
      publisher sees none of that tick's events from it; the next tick starts with no events, and a public check
      that the event queue is empty is true at every tick boundary (what `m2-snapshots` checks instead of saving
      it); reading an unregistered type fails naming it; publishing from a thread other than the one running the
      system fails with a message saying so. The rejection event is a sim event of an engine type, read by a
      system in `Update` in the tick the command targeted. Publishing past the per-tick event capacity (passed
      in) fails the tick with an error naming the event type, the system and the limit, never a silent drop.
      Event types a module marks outbound, the rejection type among them, are handed to the host at `Publish`:
      after `Advance` returns, a public read gives that tick's outbound events in the same order, valid until
      the next `Advance`; they are not world state (not hashed, not kept by snapshots). The sim never reads
      anything back from the host: a test shows a host that reads them and one that ignores them get identical
      hash trails. The engine registers a metric series for sim events published per tick, checked like item
      2's. After warm-up, publishing and reading 10,000 events in a tick allocate exactly 0 bytes.
- [ ] **4. Tunables.** A module registers a tunable by `pack:name` with its type (`long` or `Fixed64`), minimum,
      maximum and a default from code (packs bring defaults in M3). A default outside its range, or a duplicate
      ID, fails the world build naming the tunable (and both modules for a duplicate). Values live in an engine
      table store, so they are hashed in the trail and kept by later snapshots: in a test world whose own
      systems write no store, setting a tunable changes that store's hash at that tick and no other store's.
      Values change only through the engine's set-tunable command; an unknown tunable, a value of the wrong
      type and a value out of range are each rejected with their own reason (one test each); two sets of one
      tunable in one tick leave the later one in (player slot, sequence) order. A system that declares a write
      to the tunables store fails the world build naming the system, with a test. Systems read a value through
      the public API under a declared read; a value set for tick T is what systems read in tick T. A public
      read lists every tunable with its ID, type, range and current value (what queries and the control API
      will expose). Applying a set-tunable command allocates exactly 0 bytes after warm-up.
- [ ] **5. A mod can use it.** `testmods/TestMod`, through the public API alone, registers: a command type whose
      validation rejects one case with a `testmod:` reason, running an action that TestMod's own system also
      calls directly; a sim event that a system of a test-only module (outside TestMod) reads by its type ID in
      the same tick; and a tunable its system reads. Tests of TestMod's code show its command applies; its
      rejected case gives a rejection event with its reason, identical in two runs; the other module reads its
      event in the tick it is published; setting its tunable by command changes what its system does in the
      target tick. No engine file names the mod (`git grep` output in the summary).
- [ ] **6. [waits] Payloads through the binary format.** Needs `m2-binary-format` on `main` (the epic's
      *Depends on*: this child does not merge before it). A command type registers a payload struct marked for
      `m2-binary-format`'s generator; a typed submit writes it with the generated writer, and applying reads it
      with the generated bounds-checked reader. Every command type built before this item (set-tunable,
      TestMod's, the test commands) moves onto that format: marked structs through generated code, and members
      the generator does not take (a `NamespacedId`) through that format's own reader and writer calls; no
      other decoding of payload bytes remains (`git grep` output in progress.md). A payload that does not read
      back (truncated, extra bytes, an out-of-range value, an ID that breaks the ID rule) is rejected with a
      reason, never an exception or an unbounded allocation: a CsCheck fuzz test submits random payload bytes
      to every command type in a test world and gets only rejections or valid applies, and the same results in
      two runs. TestMod's command payload is a marked struct of its own. Submitting and applying still allocate
      exactly 0 bytes.
- [ ] **7. [waits] Entities.** Needs `m1-entities` on `main` (and, for entity IDs in command payloads, item 6). A
      command payload and a sim event can carry an `EntityId`. A command targeting an entity that is not alive
      (never allocated, removed, or a stale ID whose slot was reused) is rejected with an engine reason, with a
      test per case. An action can spawn and remove entities through `m1-entities`' command buffers, applied at
      `ApplyStructuralChanges` of the same tick, whether a command or a system called it; the spawned IDs are
      the same in two runs and for every submission order of the same commands.
- [ ] **8. [waits] `command-load`.** Needs `m1-acceptance` on `main` (`engine:core-load`, and with it `m1-jobs`'
      tick-path log limit). `econ bench engine` has the `engine:command-load` scenario from *Performance*. On the
      owner's PC in Release it meets its budget at exactly 0 bytes per tick on the sim thread and the tick
      workers, against a newly committed baseline for that PC; `econ bench engine --json` reports, in report
      fields of their own, the commands applied and rejected and the sim events published and read in the
      measured ticks (rejected is 10 % of submitted). A test shows rejection lines past the world log's per-tick
      limit are counted, not written, through `m1-jobs`' limit (this child adds no limit of its own). The
      numbers, and `core-load`'s median from the same run, are in progress.md.
- [ ] **9. Gates.** `pwsh scripts/check.ps1 -Full` is green here. It is green in `../tradegame-game` built
      against this worktree, with no file in that repo changed. CI on the goal branch is green: the three OS
      jobs, the NativeAOT job and the cross-machine hash comparison. `Economicon.Sim` and TestMod build clean
      under the determinism analyzers with no suppression.

## Scope
**In:**
- The command type, the world's submit call and per-tick queue with its capacities, ordering by (player slot,
  sequence), the read-back of queued commands, and the submission refusals.
- Actions and command types registered through `ModuleBuilder`, validation at apply time, rejection reasons by
  `pack:name`, the rejection event, systems calling actions directly, and access checks on actions.
- Sim events (registration, publish, read in design §4.7's order, per-tick capacity, empty at every tick
  boundary) and outbound events handed to the host at `Publish`.
- Rejection log lines through the world's log, and the engine's command and event metric series.
- Tunables: registration, the engine tunables store, the set-tunable command, reads, the public list.
- [waits] Command payloads through `m2-binary-format` and the fuzz test of the apply path.
- [waits] Entity IDs in payloads and events, the not-alive rejection, spawning and removing from actions.
- [waits] The `engine:command-load` bench scenario and its baseline for the owner's PC.
- TestMod's command, action, event, tunable and payload struct; the test-only module that reads its event.
- Decision records for every choice under *Agents decide*.

**Out:**
- The session, the loopback transport, next-tick application through a session, per-slot sequence numbering, the
  command log every run records, and scripted commands in scenario files (`m2-play-sessions`). Here tests and
  hosts submit to the world directly.
- Multi-peer turns and input delay (`m2-multi-peer-checks`).
- Keeping the queue in snapshots and saves (`m2-snapshots`, `m2-saves`); this child gives them the read-back and
  the empty-queue check.
- Replays (`m2-replays`); setting tunables and submitting commands over the control API (`m2-control-api`);
  queries of tunables and events (`m2-queries-watches`); `econ` verbs for commands.
- The tick-path log limit and the metrics publishing interval (`m1-jobs`); this child uses them as shipped.
- Tunable defaults in packs and def-based command or event types (M3). Game speed and pause commands (a host
  concern, epic *Out*). The in-game console and tunables panel (M5). Outbound events delivered to presentation
  (M5, per `m4-platform-2d`).
- Publishing sim events from job workers inside a system (`m1-jobs`); a follow-up when a system needs it.
- Events or commands that carry managed references; systems that run every N ticks.
- A mod removing or replacing another module's command type, action, event type or tunable (the design does not
  describe it).
- Any change to `tradegame-game`.

## Decisions already made
- **One mutation path** (principle 5, design §4.7): the console, tests, peers, the control API and mods submit
  commands; AI systems call the same action code directly and are never logged. Validation is the same whoever
  acts.
- **A command is `{ CommandType, PlayerId, TargetTick, Sequence, payload }`**; order in a tick is (player slot,
  sequence); an invalid command is a deterministic no-op plus a rejection event (design §4.7).
- **Validation runs at apply time** (Claude, 2026-12-09): against the state when the command applies, so every
  peer decides the same way whatever arrived when. Untrusted input (an unknown type, a bad payload, a dead
  entity, a failed precondition) becomes a rejection, never an exception; only a host's own mistakes (a past
  tick, a duplicate (slot, sequence), a full queue, an oversized payload, a submit from inside a tick) throw at
  submission.
- **The queue holds payloads as bytes**, the form sessions, command logs, saves and peers hand in; the typed
  submit of item 6 writes through the generated writer into the same bytes.
- **Sim events** are read later in the same tick in (publishing system's run order, sequence) order (design
  §4.7) and live for one tick, so the event queue is empty at every tick boundary (epic, *Done when*).
- **Outbound events** are handed to the host at `Publish`; presentation never writes back (design §4.7).
- **Tunables** are typed, ranged, registered by modules, changed only by a command; their values live in a store;
  defaults come from code until packs exist (design §9, epic *Scope*). A payload names a tunable or type by its
  stable ID, never by a dense index (dense IDs differ between module orders, and saves remap them).
- **Payloads use `m2-binary-format`** (epic, *Breakdown*); payloads are untrusted input: bounds-checked reading,
  size limits, fuzz tests (design §8).
- **Where code lives:** `Economicon.Sim` (design §3: "Commands, ... Events"), tier L, under the six determinism
  analyzers. No `Dictionary` or `HashSet` iteration for ordering; no static mutable state; no wall clock.
- **Engine numbers a game or mod would tune** (queue command and byte capacities, payload size limit, per-tick
  event capacity) are passed in by whoever builds the world, so they can move into content in M3 (epic,
  *Moddability*).
- **Debug runs** mean what M1's access check means: Debug builds and every test run; off in `econ bench`'s
  Release runs. Every budget is measured with them off.
- **No new packages.** CsCheck is already a listed test tool (design §11).
- **Performance is measured on the owner's PC** in Release by `econ bench`; allocation tests are exact.
- **Implementation choices are researched** and recorded (workflow doc, *Decide with evidence*).

## Approach
0. This child starts once `m1-table-stores-hashing` is on `main` (`m1-world-schedule` already is). Every task
   merges `origin/main` first; if a child it needs is missing, the task is marked blocked with the reason
   "waits on `<child>` reaching main" (not an owner question), and the orchestrating session restarts the
   autopilot when it lands. Waiting work, planned last: payloads (item 6) on `m2-binary-format`; entities
   (item 7) on `m1-entities` (and item 6 for entity IDs in payloads); `command-load` (item 8) on
   `m1-acceptance`. Use the names those children shipped, not the ones guessed here.
1. A short spike: research how deterministic lockstep engines hold per-tick commands and events (at least two
   real options, sources opened in this goal), and time a prototype queue with 1,000 commands and 10,000 events
   a tick on a small world, recorded in progress.md as an early read on `command-load`'s budget.
2. The queue, ordering and submission refusals (item 1), with payload bytes behind one seam so item 6 replaces
   only that seam.
3. Actions, command types, validation, rejection, access checks, log lines and metric series (item 2), with
   TestMod's command and action.
4. Sim events and outbound events (item 3), with TestMod's event and the test-only reader.
5. Tunables (item 4), with TestMod's tunable and the `git grep` check (item 5).
6. [waits] Payloads (item 6).
7. [waits] Entities (item 7).
8. [waits] `command-load` (item 8).

Planned at 8 tasks. Rejected: validating at submission (a command's verdict would depend on when it arrived,
which differs between peers); one queue per player slot merged at apply time (more structures to keep in
snapshots for the same order); events that carry over to the next tick (the epic's snapshot checks that the queue
is empty at a boundary instead of saving it); a rejection log limit of this child's own (`m1-jobs` owns tick-path
log limits).

## Performance
Measured on the owner's PC in a Release build by `econ bench`. From the epic's *Performance* table:

| Child | Scenario | Budget | Where the number comes from |
|-------|----------|--------|-----------------------------|
| 4 `m2-commands-events` | `command-load`: `core-load` plus 1,000 commands per tick (10 % rejected) and 10,000 sim events published and read | adds ≤ 1 ms to the median tick | provisional |

"Adds" is `command-load`'s median minus `core-load`'s median measured in the same `econ bench` run. Every per-tick
path here allocates exactly zero bytes after warm-up on the sim thread and the tick workers (epic). The budget is
provisional, set by Claude under the owner's delegation of 2026-12-09: the spike measures it early; a budget that
is met stands; one that cannot be met is parked as a question with the measurements, and the tasks that do not
depend on it go on. This child may tighten it, never loosen it. Speed measured while other lanes run is judged as
measured: a pass stands; a miss is re-measured once the PC is quieter before it counts. Developer loop: no new
limit; each fast test stays within 1 s (the fuzz test runs its full size in the slow tier). The summary states the
full gate's time before and after.

## Moddability
No packs until M3 and no mod loader until M6, so a mod is a C# assembly using only the public API, put in a world
by a test; `testmods/TestMod` plays that part. A mod registers, through the same `ModuleBuilder` calls as engine
code: its own command types and actions (`pack:name`) with their validation and rejection reasons, its payload
structs through the same generator, actions its own systems call directly, sim event types it publishes and that
other modules read by type ID, outbound event types, and typed, ranged tunables whose values sit in the engine's
store and change only by command, so replays stay faithful. Every engine number a game or mod would tune is passed
in by whoever builds the world. No hooks, callbacks or options are added for modders beyond these registrations.
Proof: items 5 and 6.

## Agents decide / owner decides
**Agents decide (record the choice in progress.md):** the queue's data layout (by the spike's research and
timing); how payload bytes are held before item 6; the public type and member names (command, action, event,
tunable, submit, reads); how an action's input is passed and how its verdict is returned; the rejection reasons'
form and the engine's reason IDs; how the engine command step is placed before every module system of
`ApplyCommands` and how its time is reported; how event payload structs are constrained; how a system declares
the events it reads, if at all; how a payload names a tunable or command type (a stable ID, read without
allocating on the tick path); how a command type declares the entity it targets; the tunables store's row order
and layout; the engine's metric series names; default capacities and limits; exception types and messages; the
`command-load` world's commands and events (synthetic, no game meaning); internal naming and file layout.
**Owner decides (park in questions.md):** loosening any budget, provisional or not; re-recording a baseline; any
package; anything that weakens a check; any process file; any departure from the design, including a project the
design §3 diagram does not have.

## Risks and unknowns
- **Shapes still landing.** `m1-table-stores-hashing` (stores, the access check), `m1-jobs` (the log limit and
  metrics publishing), `m1-entities` (command buffers) and `m2-binary-format` (the generator) are on branches;
  follow what they ship. Keeping payloads behind one seam keeps item 6 to one task.
- **IDs in payloads.** `m2-binary-format`'s generator takes only fixed-size members, and a `NamespacedId` holds
  text, so reading one allocates; the set-tunable payload must name its tunable in a stable form that applies
  without allocating (item 4's allocation test catches it).
- **Zero allocation with queued payloads.** Commands can target ticks well ahead (the session's k, saves holding
  later commands), so the queue's storage is preallocated and bounded by capacities passed in; the spike checks the
  layout against 1,000 commands a tick.
- **Rejection volume on the tick path.** 100 rejections a tick in `command-load` would flood the log;
  `m1-jobs`' per-tick log limit and the metric series keep it bounded and visible.
- **Access checks across actions.** An action called from a command and from a system must be checked against the
  right declarations each time; M1's check may need a small extension, made test-first.
- **These orders are part of every result.** The ordering rule, the queue's read-back and the rejection event's
  fields enter command logs, saves and replays from `m2-play-sessions` on, and are costly to change after; they are
  fixed here by tests.
- **Context size.** The spike and the queue implementation are separate tasks.

## How the owner will check it
1. `pwsh scripts/check.ps1 -Full`: green.
2. `dotnet run -c Release --project src/Economicon.Cli -- bench engine --json`: exit code 0, `engine:command-load`
   listed with its numbers, baseline and the applied, rejected and event counts.
3. Read `work/m2-commands-events/progress.md`: the queue decision record, the spike's numbers and the
   `command-load` measurement beside `core-load`'s.
4. GitHub Actions on the goal branch: the three OS jobs, the NativeAOT job and the hash comparison, all green.
