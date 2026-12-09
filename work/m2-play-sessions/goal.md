# Every game played the multiplayer way: the transport interface, the loopback transport, the one-player session, the command log and scripted commands

- **Status:** approved
- **Size:** feature
- **Created:** 2026-12-09, drafted by Claude under the owner's delegation of 2026-12-09 (overnight push; he reviews decisions after the fact), from the approved epic's Breakdown (child 5). No choice here clears the owner's bar (workflow doc, *Stop for the owner*), so *Owner decides* holds only the guardrails
- **Parent:** m2-commands-persistence
- **Repo:** economicon

## For the owner
**Name:** Every game played the multiplayer way
**Summary:** Every world now runs the way a multiplayer game does, even with one player: each order goes through the same channel players will use, and every order is written down. Test worlds can give orders from several players, so a change that would break multiplayer shows up at once.
**You'll get:**
- Single-player always takes the same path as multiplayer
- Every order kept in a record, ready for exact replays later
- Test worlds that give orders from several players in the same step
- Mods' own orders scripted and recorded just like the engine's

## Why
Design principle 6 says every world runs inside a session, so single-player is a one-player session over a
loopback transport and the command path is used every time anyone plays or tests. Design §8 says that over
loopback a command applies on the next tick, and that peers send commands for tick T+k, which the host gathers
into a turn that every peer simulates. Design §4.7 says every run records its command log, single-player
included. Today nothing does this: `m2-run-reports` steps a world directly with `World.Advance`, and
`m2-commands-events` gives the world a command queue but nothing outside the sim to feed it. This child builds
the session layer on top: `ITransport` and the loopback transport in `Economicon.Net`, the session with turns
in `Economicon.Session`, the command log, and scripted commands in scenario files. It unblocks
`m2-multi-peer-checks` (several peers over the same transport and turns), `m2-saves` (the session's state),
`m2-replays` (the command log) and `m2-control-api` (submitting a command). The epic lets its transport task
start as soon as the empty `Economicon.Persistence`, `Economicon.Net` and `Economicon.Session` projects are on
`main`.

## Done when
Items and clauses marked **[waits]** need work that may not be on `main` when this goal starts. Their tasks
are planned after every task not marked [waits] (see *Approach*, step 0, for the blocking rule).
- [ ] **Transport and loopback.** A public `ITransport` in `Economicon.Net` sends and receives byte messages
      between numbered peers. A public loopback transport connects any number of peers in one process and has
      no thread of its own: a message is delivered when its receiver polls. Tests with 1, 2 and 4 peers show
      the following:
      - every message arrives exactly once, in the order its sender sent it, with identical bytes;
      - a message over the size limit passed in, or a send past the queue capacity passed in, is refused with
        an exception naming the limit, the peer and the size;
      - after warm-up, sending and receiving allocate exactly 0 bytes (checked with
        `Economicon.Testing`'s `Allocation.Measure`).

      There is no static mutable state, and two loopback transports in one process do not see each other's
      messages.
- [ ] **[waits] Turns and the one-player session.** Needs `m2-commands-events` on `main`, and with it
      `m2-binary-format` and `m1-table-stores-hashing`. A public session in `Economicon.Session` holds one world,
      player slots, and a turn delay k passed in by whoever builds it.
      - **Command path.** The session gives every command submitted to it its player slot, the next sequence
        number for that slot, and target tick T+k, where T is the last tick run. The command travels as bytes
        over the transport to the ordering peer. That peer gathers every command for a tick into that tick's
        turn and sends the turn back. The world applies a tick's turn through `m2-commands-events`' queue in
        the `ApplyCommands` phase. That queue applies the (player slot, sequence) order; the session does not
        reorder commands.
      - **Turn delay.** The one-player session over loopback uses k = 1: a test shows that a command submitted
        after tick 10 is applied in tick 11, not before. A test with k = 2 shows it applied in tick 12.
      - **Waiting on a turn.** A test holds back the loopback's turn for tick T. The session does not run tick
        T and reports that it is waiting on that turn. Once the turn is delivered, the session runs the tick
        and gives the same hash trail as a run without the hold.
      - **Reading messages.** Command and turn messages are read with `m2-binary-format`'s bounds-checked
        reader under a size limit. CsCheck fuzz cases of random and mutated messages raise only the format
        exception: never another exception and never a hang. The slow tier runs at least 100,000 cases and the
        fast tier a sample. CsCheck is already a listed test tool.
      - **State.** The session keeps its own state as plain values readable through its public API: the next
        sequence number for each slot and the last turn it gathered.
- [ ] **[waits] Every run inside a session.** Needs `m2-run-reports` and `m2-commands-events` on `main`.
      `econ run` and `econ sweep` run every world inside a one-player session over loopback. A `git grep` in the
      summary shows that outside tests, `World.Advance` is called only by the session and by `econ bench`'s own
      scenarios. A scenario with no scripted commands gives the same hash trail inside the session as the same
      world advanced directly. Every existing `m2-run-reports` test stays green. Only expected outputs may
      change, and only to add the fields this goal adds.
- [ ] **[waits] Scripted commands.** Needs `m2-run-reports` and `m2-commands-events` on `main`.
      - **Scenario format.** A scenario file can list commands. Each gives a player slot, the tick it is
        submitted after, its command type by `pack:name`, and its payload. The scenario format's version and
        documentation are updated, and `econ help --json` lists the new version.
      - **Refusals.** A scripted command is refused before any tick runs, with exit code 2 and a message naming
        the command's entry and the part that is wrong, when:
        - it names a command type the run's modules do not register;
        - its slot is outside the scenario's slot count;
        - its target tick (submit tick + k) is past the scenario's tick count;
        - its payload does not read as its type's payload.

        There is one test per reason.
      - **Rejected commands.** A command that the game's checks reject does not fail the run. `report.json`
        gives the commands submitted, applied and rejected for each player slot. It lists the rejected ones
        (tick, slot, sequence, type, reason) up to a default limit, with the total.
- [ ] **[waits] The command log.** Needs `m2-commands-events` and `m2-run-reports` on `main`. Every `econ run`,
      and every world of `econ sweep`, records its command log in that world's run folder.
      - **Contents.** The log holds every command of every turn in applied order, rejected ones included, with
        tick, slot, sequence, type and payload bytes. Its layout is documented, versioned and written through
        `m2-binary-format`.
      - **Read back.** A test reads the log back and gets exactly the commands the session gathered.
      - **Identical runs.** Running the same scenario twice gives byte-identical logs.
      - **Bounded memory.** The log's writer flushes as it goes. A test records 1,000,000 commands and shows
        that the bytes the writer buffers (as the writer reports them) never exceed a fixed bound that does not
        depend on the number of commands.
      - **Bad logs.** A truncated or corrupted log is refused with the format exception, never a crash.
- [ ] **[waits] The multi-slot scenario.** Needs `m2-run-reports` and `m2-commands-events` on `main`. The repo
      ships a synthetic multi-slot scenario file with no game meaning, run by the binary's catalog.
      - **Commands.** Its module and scripted commands come from 4 player slots, so `m2-multi-peer-checks` can
        spread them over 2 and 4 peers. It includes several commands from one slot in the same tick, commands
        from different slots in the same tick, and at least one command its validation rejects.
      - **Order matters.** Its commands do not commute, so its assertions pass only in (player slot, sequence)
        order. A test runs it with two same-tick commands' sequence numbers swapped, and one with their slots
        swapped. Each gets a different hash and a failed assertion.
      - **Run.** `econ run` on it exits 0.
      - **Allocation.** After warm-up, a session tick of this scenario with commands from every slot allocates
        exactly 0 bytes on the threads that run the tick. That covers submitting, sending over loopback,
        gathering the turn, delivering, applying and recording the log.
- [ ] **[waits] A mod can use it.** Needs `m2-commands-events` (TestMod's command type) and `m2-run-reports`
      (TestMod's scenario) on `main`. `testmods/TestMod`'s scenario file uses the public API alone to script
      TestMod's command from two player slots: one command is accepted, the other hits the case its validation
      rejects. A test runs it through the entry point in-process with TestMod in the catalog and shows:
      - exit code 0;
      - the assertion on the value the accepted command changed passes;
      - `report.json` lists the rejected command with TestMod's command type;
      - the command log holds both commands.

      No engine file names TestMod (`git grep` in the summary).
- [ ] **[waits] Benchmarks.** Needs `m1-acceptance` on `main` (`core-load`). `econ bench` has the scenario in
      *Performance*. On the owner's PC in Release it exits 0 within its budget, at exactly 0 bytes per tick on
      the threads that run the tick, with a newly committed baseline for that PC. The numbers are in
      progress.md.
- [ ] **Gates.** `pwsh scripts/check.ps1 -Full` is green here. It is green in `../tradegame-game` built against
      this worktree, with no file in that repo changed. CI on the goal branch is green: the three OS jobs, the
      NativeAOT job, and the hash comparison job once `m1-ci-hash-compare` is on `main`.

## Scope
**In:**
- `ITransport` and the loopback transport in `Economicon.Net`, with their declared public API.
- The session in `Economicon.Session`:
  - player slots and per-slot sequence numbers;
  - the turn delay k and the ordering peer gathering each tick's turn;
  - turns sent as bytes over the transport, and waiting on a turn;
  - the one-player session with k = 1;
  - bounds-checked, size-limited and fuzzed reading of command and turn messages.
- Moving `econ run` and `econ sweep` onto the session.
- Scripted commands in the scenario file, their refusals, and the command section of `report.json`.
- The command log: recording, its documented layout, its reader, and flushing as it goes.
- The synthetic multi-slot scenario module and file in the binary's catalog.
- TestMod's scripted command, and the bench scenario with its baseline on the owner's PC.
- Decision records for every choice under *Agents decide*.

**Out:**
- Multi-peer work belongs to `m2-multi-peer-checks`:
  - several peers in one process, with slots spread across them;
  - hash comparison between peers;
  - refusal of tier A worlds and of differing module lists;
  - refusing a peer's command for a slot that peer does not hold;
  - `econ run --peers`, the multi-peer CI job and `peers-load`.

  The transport and session built here must serve that work without a rewrite, but this goal runs one peer.
- Ordering commands by (player slot, sequence) inside a tick, command types, validation, rejection events, the
  world's command queue, sim and outbound events, and tunables (`m2-commands-events`).
- Saving and restoring the session's state and the commands received for later ticks (`m2-saves`). Here the
  state is only readable.
- The replay file, `econ replay` and the NativeAOT replay check (`m2-replays`), which embed or read this goal's
  command log.
- Thread-count checks of the multi-slot scenario. `m2-run-reports`' 1-and-8-thread run check covers every run,
  which now goes through the session; `m2-saves` and `m2-replays` check their own runs with 1 and 8 threads.
- Comparing command-driven trails across machines in CI (`m2-multi-peer-checks` runs every scenario on all
  three operating systems).
- Submitting commands over the control API (`m2-control-api`).
- Game speed and pause commands, which are a host concern for later.
- TCP, relay host, join-in-progress, resync and encryption (design §13: built when a game needs them).
- Any change to `tradegame-game`.

## Decisions already made
- **Every world runs inside a session, single-player included** (principle 6, epic *Decisions*), so `econ run`
  exercises the command path.
- **Lockstep turns** (design §8; epic *Decisions*, Claude 2026-12-09): each peer sends commands for tick T+k;
  peer 0 gathers them into the turn for that tick and sends it to every peer; no peer simulates a tick before
  its turn arrives. k is passed in by whoever builds the session. Over loopback in a one-player session a
  command applies on the next tick (k = 1).
- **A command is `{ CommandType, PlayerId, TargetTick, Sequence, payload }`** (design §4.7). Order within a tick
  is (player slot, sequence), and an invalid command is a deterministic no-op with a rejection event. The
  session assigns the sequence per slot. `m2-commands-events`' queue applies the order, and the session never
  reorders.
- **One loopback peer drives every scripted slot** (Claude, 2026-12-09): in `econ run` the local peer submits
  the commands of every slot the scenario scripts, so the multi-slot scenario runs without several peers.
  `m2-multi-peer-checks` spreads the slots across peers.
- **Loopback carries bytes** (Claude, 2026-12-09): commands and turns cross the loopback transport in the same
  byte form a network transport would carry, and the bounds-checked reader reads them. That way every
  single-player run exercises the path peers will use. Everything a peer sends is untrusted input (design §8).
- **Every run records its command log** (design §4.7). Replays are a snapshot or seed, plus the command log,
  plus checkpoint hashes (design §6); `m2-replays` builds them from this log.
- **Tiers** (epic): `Economicon.Session` is tier L because it decides command order; `Economicon.Net` sets no
  tier. The dependency rule is Core → Content → Sim → Persistence → Net → Session (design §3), and code goes
  only into projects the diagram names. The orchestrating session puts the empty projects on `main`; this goal
  does not create them.
- **No static mutable state; Core, Sim and Session read no wall clock; no background threads of their own**
  (design §5, principle 4). The loopback transport delivers on poll.
- **Engine numbers a game or mod would tune** are passed in by whoever builds the session or run: the turn
  delay k, the slot count, the message size limit, the queue capacity and the rejected-command list limit.
- **NativeAOT-safe**: no reflection, and JSON only through source-generated contexts (principle 8). **No new
  package** (epic, design §11).
- **Performance is measured on the owner's PC** in Release by `econ bench`; allocation tests are exact.
- **Implementation choices are researched** (workflow doc, *Decide with evidence*).

## Approach
0. **Blocking rule.**
   - The transport task needs only the empty projects. If `Economicon.Net` and `Economicon.Session` are not on
     `main`, the first task is blocked "waits on the empty M2 projects reaching main".
   - Every other task needs `m2-commands-events`, which brings `m2-binary-format` and
     `m1-table-stores-hashing` with it. Most also need `m2-run-reports`.
   - A task that needs another child's work merges `origin/main` first. If that work is not on `main` yet, the
     task is marked blocked with the reason "waits on `<child>` reaching main". This is not an owner question;
     the orchestrating session restarts the autopilot when the work lands.
   - Waiting work is planned last, in this order:
     1. turns and the session (`m2-commands-events`);
     2. every run inside a session, scripted commands, the command log, the multi-slot scenario and TestMod
        (`m2-run-reports`, `m2-commands-events`);
     3. the bench scenario (`m1-acceptance`).
1. The transport and loopback first. A short research spike on lockstep turn and transport shapes comes
   before them, citing sources opened in this goal, so the interface fits several peers, k > 1 and a later TCP
   transport.
2. The session with turns, k and waiting, over loopback, on a test-only module.
3. `econ run` and `econ sweep` moved onto the session, proven by an unchanged hash trail.
4. Scripted commands and their refusals; the command log and its writer.
5. The multi-slot scenario with its order test and its allocation test; TestMod.
6. [waits] The bench scenario and its baseline.

Rejected:
- A single-player shortcut that hands commands straight to the world. Principle 6 forbids it, and the
  multi-peer path would go untested.
- Passing command objects through the loopback. It is cheaper, but the reader every peer depends on would never
  run outside multi-peer checks.
- Building several peers here. That is `m2-multi-peer-checks`' work, and it would push this goal past its size.

## Performance
Measured on the owner's PC by `econ bench`, Release build, exactly 0 bytes per tick after warm-up on the threads
that run the tick.

| Child | Scenario | Budget | Where the number comes from |
|-------|----------|--------|-----------------------------|
| 5 `m2-play-sessions` | `core-load` in a one-player loopback session vs. stepped directly | adds ≤ 50 µs to the median tick; recording the command log adds 0 bytes per tick | provisional |

How it is measured: a bench scenario (its name is the agents' choice) runs `core-load` inside a one-player
session over loopback with the command log recording. It runs in the same bench run as plain `core-load`. Its
median tick minus plain `core-load`'s median tick must be at most 50 µs, and it has its own baseline. Waits on
`m1-acceptance`.

Provisional budgets follow the epic's rule. Measure early. A budget that is met stands. Agents may tighten one
but never loosen it. A budget that cannot be met is parked as a question with the measurements, and tasks that
do not depend on it go on. Speed measured while other lanes run is judged as measured: a pass stands, and a miss
is re-measured once the PC is quieter before it counts.

Parsing scripted commands happens once per run, outside the tick, and has no budget. Developer loop: no new
limit. Each fast test stays within the gate's 1 s; the large fuzz run and the 1,000,000-command log test go in
the slow tier. The summary states the full gate's time before and after.

## Moddability
There are no packs until M3 and no mod loader until M6. A mod is a C# assembly on the public API, put in the
module catalog by a test and run in-process; `testmods/TestMod` plays that part. What it reaches:
- **Commands:** a mod's command types, registered through `m2-commands-events`, are submitted to the session,
  gathered, sent, applied and logged exactly like the engine's, with no registration beyond the command type.
- **Scenarios:** a mod's scenario file scripts its own commands by `pack:name` from any player slot.
- **Reports:** a mod's rejected commands appear in `report.json` by their `pack:name` type.
- **Sessions:** the session and transport are public types, so a mod or game host builds a session through the
  same API `econ run` uses.
- Engine numbers a game or mod would tune (turn delay k, slot count, limits) are passed in, never constants.
- No hooks, callbacks or options are added for modders.

Proof: the *Done when* item "A mod can use it".

## Visibility
- Every run's command log is in its run folder, with a documented layout and a reader.
- `report.json` gives per-slot command counts and the rejected commands as bounded JSON with a total.
- `econ run --json`'s summary carries the command counts.
- The session's state (per-slot sequence numbers, the last gathered turn, the turn it is waiting on) is
  readable through its public API.

Agents run the multi-slot scenario and TestMod's scenario with `econ run`, and quote the command section of a
report in progress.md.

## Agents decide / owner decides
**Agents decide (record the choice in progress.md):**
- the shape of `ITransport` (default: byte messages between numbered peers, received by polling into a
  caller's buffer) and of the loopback transport;
- the default message size limit and queue capacity;
- the byte layout of command and turn messages;
- whether an empty turn is sent as a message (it must still gate the tick);
- how the session exposes "waiting on a turn";
- where in `Economicon.Session` the ordering peer lives;
- the command log's layout and file name, and whether empty turns are logged;
- the scenario field names for scripted commands;
- the payload's text form. Default: the text form `m2-commands-events` gives command payloads, if it gives one.
  Otherwise the payload's bytes in hex, documented as a stopgap with a follow-up;
- which project feeds scripted commands into the session within the dependency rule (default:
  `Economicon.Cli`, beside the scenario runner);
- `report.json`'s field names for the command section, and its list limit;
- the multi-slot module's stores, commands and name (synthetic, with no game meaning);
- the bench scenario's name;
- option names, internal naming and file layout.

**Owner decides (park in questions.md):**
- loosening any budget, provisional or not;
- re-recording an existing baseline;
- any package;
- anything that weakens a check;
- any departure from the design, including a project the design §3 diagram does not have.

## Risks and unknowns
- **Its inputs are still landing.** The command queue, its ordering, command types and rejection events come
  from `m2-commands-events`. The scenario file, run folder and report come from `m2-run-reports`. Neither is on
  `main` yet. Use the shapes that shipped, not the ones guessed here, and follow the blocking rule in
  *Approach*, step 0.
- **Every later networking piece reads the transport and turn shapes**: multi-peer checks, saves, the control
  API and a later TCP transport. Once those build on the shapes, they are costly to change. Before the
  interface is fixed, the spike checks it against several peers, k > 1 and a stream transport.
- **Bytes over loopback cost time** on every tick of every run, and the 50 µs budget covers that cost for
  `core-load`. Measure the empty-turn path early on a test-only world, before `core-load` lands.
- **Waiting on a turn** must never spin, and never block the sim thread in a way a host cannot see. The
  session reports the wait and returns.
- **The command log grows with the run.** Its writer flushes in bounded pieces, without allocating per tick or
  stalling a tick. Reuse `m2-run-reports`' flushing writer if it fits.
- **Scripted payloads in a text file** need a text form for each command type, with no reflection. If
  `m2-commands-events` gives none, the hex stopgap is readable only by tools and is listed as a follow-up.
- **Context size.** Plan the spike and its implementation as separate tasks.

## How the owner will check it
1. `pwsh scripts/check.ps1 -Full`: green.
2. `dotnet run --project src/Economicon.Cli -- run <the multi-slot scenario file, named in the summary> --json`:
   exit code 0. Open `runs/<id>/report.json` and see the commands per player slot and the rejected one. The
   command log is in the same folder.
3. `dotnet run -c Release --project src/Economicon.Cli -- bench <the suite named in the summary> --json`: exit
   code 0, with the session scenario listed with its number and baseline.
4. GitHub Actions on the goal branch: the three OS jobs, the NativeAOT job and (once on `main`) the hash
   comparison job, all green.
