# Orders that change the world

## For the owner
**What changed for you:**
- Outside changes to a world now arrive as orders it checks first
- A refused order changes nothing and leaves a note saying why
- Mods can message each other and offer settings only orders change

**Before you merge:**
- Twenty-six decisions are listed below, each one you can reverse
- The speed numbers come from your PC; run the speed check again if you want to see them

## Details

### What was built

Every outside change to a world now goes through one path. A host submits a **command**
(`{ CommandType, PlayerId, TargetTick, Sequence, payload }`) between ticks; the engine's own step applies it in
the tick it targets, before every module system of `ApplyCommands`, in (player slot, sequence) order whatever
order it arrived in. The command runs an **action**: a module registers the action with its validation, its
apply step and the stores it reads and writes, and validation runs when the command applies, against the state
at that moment. A command that fails validation changes no store and produces a **rejection event** carrying the
command type, player slot, sequence, target tick and reason (`pack:name`); an unknown command type gets an
engine reason instead of an exception. A system can call the same action directly for the same verdict and the
same state change, with no queue entry and no rejection event. Only a host's own mistakes throw at submission
(a past tick, a duplicate (slot, sequence), a full queue, an oversized payload, a submit from inside a tick).

**Sim events** let modules react to each other: a module registers a type by `pack:name`, publishes through its
context, and systems later in the same tick read that type in design §4.7's order (publishing system's run
order, then sequence). Events live one tick, so the event queue is empty at every tick boundary; publishing past
the per-tick capacity fails the tick naming the type, the system and the limit, never a silent drop. Types a
module marks **outbound** are handed to the host after `Advance` and are not world state. **Tunables** are
typed (`long` or `Fixed64`), ranged, registered by modules, held in an engine table store so they are hashed and
will be kept by snapshots, and changed only by the engine's set-tunable command. Command payloads are written
and read by `m2-binary-format`'s generated code, so bytes that are not a valid order are a rejection, never an
exception. Commands and events can carry an `EntityId`, and a command naming an entity that is not alive is
rejected. `testmods/TestMod` proves all of it from outside the engine through the public API alone.

**How to see it working:**

- `pwsh -NoProfile -File scripts/check.ps1 -Full` — the whole gate, including the fuzz run of the apply path.
- `dotnet run -c Release --project src/Economicon.Cli -- bench engine --json` — `engine:command-load` with its
  median, its baseline, its bytes, and report fields of its own for the commands applied and rejected and the
  sim events published and read.
- `dotnet run --project src/Economicon.Cli -- diag --json --runs tmp/look` — `engine:commands.applied`,
  `engine:commands.rejected` and `engine:events.published` among the metric series, and the
  `engine:apply-commands` zone in `trace.json`.
- `git grep -n "TestMod" -- src/` and
  `git grep -nE "pragma warning disable|SuppressMessage" -- src/Economicon.Sim testmods/TestMod` — both empty:
  no engine file names the mod, and neither the simulation assembly nor the mod suppresses anything.

### Speed

`engine:command-load` (`core-load` plus 1,000 commands a tick with 10 % rejected and 10,000 sim events published
and read) adds **213.7 to 366.5 us** to `core-load`'s median across four Release passes on the owner's PC,
against the 1,000 us the epic allows, at **exactly 0 bytes** over the tick thread and the eight pool threads.
The first pass's one hitch came while the owner's games ran and was re-measured away, as the goal's
*Performance* rule says. The adversary reproduced the committed baseline and found the scenario still inside
its allowance at four times the size (4,000 commands and 40,000 events a tick: +839,900 ns, 0 bytes).

The full gate grew from `GREEN in 294.9s` before this goal's first source change to **GREEN in 364.6s** at the
head, almost all of it tests: the queue, the actions, the events, the tunables, the fuzz run and two full-size
world passes of 1,301 ticks each. `../tradegame-game` built against this worktree: `GREEN in 8.1s`, with no file
of that repo changed.

### Adversary verdict

**Round 1: FIX FIRST**, two findings. One was a real bug — a tick that threw left its events in their buffers
and its applied commands in the queue, so the event queue was not empty at the boundary and the next `Advance`
applied those commands again. It became task T11 and is fixed: the failed tick's per-tick state is dropped where
the tick would have closed, and the tick runs again on the next `Advance`. The other was owner text: assumption
A24 said the sender pays for bytes that are not a valid order, when in fact every machine running the world
pays and the sender pays nothing; A24 now says so, with the measured cost.

**Round 2: SHIP**, no findings. Round 1's four probes all give the fixed answers, nine new probes of the rest of
a tick's per-tick state were clean, and four mutations of the fix were each killed by the committed tests (599
tests green). **No disagreements**: every finding of both rounds was agreed with and either fixed or recorded as
a follow-up.

### Assumptions (reverse any of them)

- **A1:** Proof that needs the owner's PC or the build server is recorded output, not a test.
- **A2:** The early speed trial is throwaway code; only its numbers are kept.
- **A3:** A refused order shows first as a log line and a count; its message comes two steps later.
- **A4:** The big speed test is recorded once, after orders reach their final form.
- **A5:** The closing checks are spread over the steps, with no step of their own.
- **A6:** Orders are kept in order as they arrive; thousands held far ahead would slow new ones.
- **A7:** Every world gets one engine step that applies orders, listed among its systems.
- **A8:** An order is handed over as borrowed bytes; the world keeps its own copy.
- **A9:** A world holds up to 4,096 waiting orders unless whoever builds it says otherwise.
- **A10:** Each world keeps its own count of refused orders, so each needs its own collector.
- **A11:** The mod's order carries its numbers in the engine's own form from the start.
- **A12:** One order at a time: an order's own code cannot start another.
- **A13:** A mod reads another mod's messages by naming the kind, never its code.
- **A14:** A step may publish 8,192 messages of a kind unless whoever builds the world says otherwise.
- **A15:** The engine asks a narrower question on the message path, after measuring the wide one.
- **A16:** A refusal message names the order and the reason by a number that is the same everywhere.
- **A17:** The host reads a step's messages from a second buffer the engine swaps in, never the live one.
- **A18:** The engine's refusal messages have room for every order a world can hold waiting.
- **A19:** Settings a mod offers are listed in the order of their own names, not the order mods load.
- **A20:** An order that changes a setting names it by a number that is the same everywhere.
- **A21:** A world whose mods offer no settings holds no store for them.
- **A22:** An order's contents are read by the same code that writes them, generated by the build.
- **A23:** An order built in code is sent without copying its contents to a new place first.
- **A24:** Bytes that are not an order cost about a kilobyte on every machine that runs them.
- **A25:** An order that acts on one thing says where in its contents that thing is named.
- **A26:** A step that fails is run again from the start, with nothing of it left waiting.

### Decision records (progress.md)

- How the command queue is laid out (T1).
- How a tick's sim events are held (T1).
- The public shape of a command and of the submit call (T2).
- How the command step comes before every module system, and how its time is reported (T2).
- The least of actions and command types a command needs (T2).
- Player commands and `main`'s entity command buffer keep separate names (merge).
- How an action's input is passed and how its verdict is returned (T3).
- The form of a rejection reason and the engine's own reason IDs (T3).
- The names of the engine's command metric series (T3).
- How a system reaches and runs an action (T4).
- How M1's access check holds an action to its own declarations (T4).
- The event buffer as built (T5).
- How an event payload struct is constrained (T5).
- How a system declares the events it reads (T5).
- How §4.7's read order is produced without allocating (T5).
- How many events of a type a tick may publish by default (T5).
- How outbound events survive the tick that published them (T6).
- The tunables store's row order and layout (T7).
- How the set-tunable payload names its tunable and carries its value's type (T7).
- A world whose packs registered no tunable has no tunables store (T7).
- How a command type declares the entity it targets (T9).
- How `command-load` says it may add a millisecond to `core-load`'s median (T10).
- What a world does with a tick that threw (T11).

### Notes for review, with their reasons

`check.ps1 -Full` ends with exactly three notes, none of them a failure:

- `test removed or renamed: Build_WithNoSystems_SchedulesNone` — renamed in T2 to
  `Build_WithNoModuleSystems_SchedulesOnlyTheEngineSStep`, because every world now carries the engine's command
  step and "schedules none" is no longer what the world does.
- `src/Economicon.Core/PublicAPI.Unshipped.txt : changed` — the declared public API, for the log level of
  rejection lines and the metric series names.
- `src/Economicon.Sim/PublicAPI.Unshipped.txt : changed` — the same, for the command, the submit call, actions,
  rejection reasons, sim and outbound events and tunables.

No test was removed, skipped or loosened; no analyzer was suppressed in `Economicon.Sim` or TestMod; no budget
was loosened and no baseline re-recorded (the only `benchmarks/baselines.jsonl` change is the new
`engine:command-load` line); no process file was touched. T8 added a `PackageReference` to CsCheck in
`tests/Economicon.Sim.Tests`, which goal.md names as an already-listed test tool with its version already in
`quality/Packages.props`.

### Parked questions

None. All 26 entries in questions.md are assumptions with answers.

### Follow-ups (none is a task)

- A tick that failed is *consistent*, not *undone*: its store writes stay and happen again when the tick runs
  over, its entity IDs taken inside a partly applied batch stay taken, and a command it rejected is consumed
  with its rejection event dropped. All of it is deterministic and the same on every machine; real rollback is
  `m2-snapshots`' question.
- A world whose action throws deterministically retries that command on every `Advance` for ever. What a host
  does with a world whose tick keeps failing is `m2-play-sessions`' to decide.
- The acting player slot does not reach an action; add it when an action validates by who acted.
- The command step declares every action's stores as its own, so a store an action may write is hashed again
  every tick whether a command applied or not.
- A part's own step in `ApplyCommands` is not ordered after the engine's command step; no part adds one today.
- A world cannot be asked which command types, actions or event types it holds (only its tunables);
  `m2-control-api` will want that list.
- A rejection event names the command type by its 64-bit key alone, and two command type IDs sharing a key are
  not refused at load, which tunables are.
- A `NamespacedId` in a payload reads as text and allocates; the pattern to offer a host on the tick path is
  the key, as set-tunable uses.
- `SetTunable.Of(id, 5)` does not compile (both overloads are one conversion from an `int` literal); a generic
  `Of<T>` would read better now the payload is on the binary format.
- `econ bench` cannot run one scenario, so re-measuring a single miss costs a whole pass of the suite.
- The fuzz run covers a postings world's command types, not those of the carts module or `command-load`.
- A world's event capacity is the world's, not per type, so one busy type sizes the buffers everywhere; the
  engine's rejection buffers are sized for the whole queue (328 KB at the default capacity).
- `Economicon.Sim`'s `PublicAPI.Unshipped.txt` pins the `command-load` constants, so changing the scenario's
  size is a two-file edit.
- `engine:content-read`'s fixed temp folder (from `main`) clashes when two bench processes run at once; it
  failed one Windows check on this branch and is `main`'s to fix.
- Publishing sim events from a job worker inside a system is out of this goal; when a system needs it, the
  per-chunk buffer and the merge in chunk order go where the refusal is now.

### The gates

```
[ok  ] build            16.8s
[ok  ] tests (all)     340.6s
[ok  ] guard scan        7.1s
GREEN in 364.6s
```
