# Progress

## Planned 10 tasks (plan, 2026-12-09)

`plan.json` holds the plan: the nine *Done when* items of goal.md as outcomes, copied verbatim, and 10 tasks
whose acceptance criteria trace back to them. `origin/main` at planning is `f706ea8`: `m1-world-schedule` and
`m1-table-stores-hashing` (the start gate) are on it; `m1-jobs`, `m1-entities`, `m1-acceptance` and
`m2-binary-format` are not.

**Why 10 and not goal.md's 8.** The order is *Approach*'s, step for step; two steps are split in two because
each holds more separately tested behavior than five acceptance criteria take:

- Item 2 (step 3) is T3 and T4: verdicts, rejection, duplicate IDs, unknown types, the log lines and the
  metric series; then systems calling actions directly, the three access checks (goal.md, *Risks*: M1's check
  may need an extension) and TestMod's command.
- Item 3 (step 4) is T5 and T6: the sim event mechanism itself; then the rejection event, outbound events and
  TestMod's event.

Ten is the skill's ceiling. From here only a *Done when* item that is not met earns a new task.

Order and why:

1. **T1** is *Approach* step 1 as a task of its own (goal.md, *Risks*, context size): the research and the
   decision record for the queue and event buffer layouts, and a throwaway prototype timed at 1,000 commands and
   10,000 events a tick, the early read on the provisional 1 ms. It also records the full gate's time before
   the goal changes anything.
2. **T2** is item 1 whole. It registers the least of actions and command types that lets a command change a
   store, because the ordering proof is "identical store values and hash trails" (questions.md, A3).
3. **T3**, **T4**: item 2, and TestMod's command and action (item 5's first clause).
4. **T5**, **T6**: item 3, and TestMod's event with the test-only reader (item 5's second clause).
5. **T7**: item 4, TestMod's tunable, item 5's `git grep`, and item 9's sibling-repo gate and analyzer
   clause for everything that does not wait.
6. **T8**, **T9**, **T10** are the [waits] items 6, 7 and 8, last and in that order. Each starts by merging
   `origin/main` and marks itself blocked with "waits on `<child>` reaching main" when its child is missing
   (goal.md, *Approach*, step 0); that is not an owner question. T9 follows T8 because entity IDs in payloads
   need the format. T10 follows both so its baseline is recorded once, on the final payload path
   (questions.md, A4), and carries the closing evidence of item 9.

Item 9 has no task of its own (questions.md, A5). Files the tasks will change that the guard lists as `open`:
`src/Economicon.Sim/PublicAPI.Unshipped.txt` (every task from T2 to T9: new public members), the CLI's JSON
report goldens and public API file and the baseline file for the owner's PC (T10: the new scenario and its
report fields). No task needs a process file or a package.

## T1: the spike (2026-12-09)

Nothing under `src/` changed. Research, two decision records, a timed prototype and the full gate's time
before the goal's first source change.

**The full gate before this goal:** `pwsh -NoProfile -File scripts/check.ps1 -Full` at `afba354` (the plan
commit, `origin/main` = `f706ea8` merged): `GREEN in 294.9s` (build 52.3 s, tests (all) 241.6 s, guard scan
1.0 s), on the owner's PC while other lanes were running.

### Decision: how the command queue is laid out (T1, 2026-12-09)
**Options:**
- **(a) A bucket per turn, holding a list per client.** 0 A.D. keeps
  `std::deque<std::map<u32, std::vector<SimulationCommand>>> m_QueuedCommands` ("index 0 is for
  m_CurrentTurn+1"): `AddCommand` drops a command for a turn already run with a warning, grows the deque with
  `resize` to reach a later turn (no upper limit), a turn applies its map in ascending client ID and each
  client's vector in arrival order, then `pop_front()`. Here: the order inside a client is arrival order, not a
  sequence number, so it depends on what was submitted when; storage per turn and per client is taken as it is
  needed, so it allocates, and bounding it would need a "ticks ahead" capacity goal.md does not have. goal.md
  already rejects a queue per player slot.
- **(b) A queue per client of one packet per frame.** OpenRA keeps
  `Dictionary<int, Queue<(int Frame, OrderPacket Orders)>> pendingOrders`, runs a frame only when every client
  has a packet, and walks the dictionary (no explicit sort by client) parsing each packet's orders at that
  moment (`orders.GetOrders(World)`). Its order names its kind by a string (`OrderString`), and an order that
  does not parse is logged and becomes `null`, never an exception. The layout has (a)'s problems plus a
  `Dictionary` walk the determinism rule forbids; what carries over is that queued orders stay unparsed until
  the frame that runs them, a kind is named by text, and bad bytes never throw.
- **(c) One bounded bag, sorted when a tick drains it.** murk-engine's `IngressQueue` is a
  `VecDeque<QueueEntry>` with a capacity (a full queue answers each further command with a `QueueFull`
  receipt), and `drain` sorts with `sort_unstable_by_key` on `(priority_class, source_id, source_seq,
  arrival_seq)`; a command past its tick gets a `Stale` receipt. Here ("B" below): submitting is an append, but
  refusing a duplicate (target tick, player slot, sequence) at submission needs a second index (a hash table
  with removal), every tick scans every queued command to find its own, and the read-back for snapshots has
  to sort.
- **(d) One bounded array kept in apply order as commands arrive**, sorted by (target tick, player slot,
  sequence): a binary search finds the place and finds a duplicate in the same step; the tick's commands are
  the front of the array; the read-back is a walk. Two forms: **A1** sorts the entries themselves (56 bytes,
  three of them references); **A2** leaves entries in fixed slots and sorts an `int[]` of slot numbers.

**Measurements** (the prototype below; median microseconds per tick, submit / `Advance` / both, three rounds
of the second run):

| Layout | submit | tick | both | B/tick |
|--------|--------|------|------|--------|
| A2 sorted slot numbers | 164-181 | 141-156 | 306-338 | 0 |
| A1 sorted entries | 414-430 | 154-164 | 571-598 | 0 |
| B sort on drain, with no duplicate check | 31-32 | 313-320 | 346-354 | 88 |
| A2, commands queued 8 ticks ahead instead of 2 | 183-193 | 154-164 | 341-363 | 0 |
| B, 8 ticks ahead | 31-33 | 315-332 | 348-368 | 88 |
| A2, submitted already in apply order | 121-129 | 149-157 | 275-284 | 0 |
| A2 behind 2,000 commands queued for a far tick | 289-300 | 156-163 | 449-470 | 0 |
| A2 behind 12,000 far commands | 945-987 | 175-192 | 1,127-1,202 | 0 |
| A1 behind 12,000 far commands | 11,225-15,768 | 169-219 | 11,390-16,008 | 0 |
| B behind 12,000 far commands | 27-32 | 251-322 | 283-360 | 88 |

Every layout reached the same state hash (`b467bd9fbfda5246`), so they apply in the same order.

**Sources:** opened in this session:
<https://raw.githubusercontent.com/0ad/0ad/master/source/simulation2/system/TurnManager.h>,
<https://raw.githubusercontent.com/0ad/0ad/master/source/simulation2/system/TurnManager.cpp>,
<https://raw.githubusercontent.com/OpenRA/OpenRA/bleed/OpenRA.Game/Network/OrderManager.cs>,
<https://raw.githubusercontent.com/OpenRA/OpenRA/bleed/OpenRA.Game/Network/Order.cs>,
<https://docs.rs/murk-engine/0.1.7/src/murk_engine/ingress.rs.html>, and the prototype's numbers. Photon
Quantum's commands page was tried and returned a bot check, so nothing here rests on it.

**Chosen: A2.** One invariant (the slot numbers are in apply order) gives the order whatever the submission
order, the duplicate refusal, the tick's commands and the snapshot read-back; every array is taken once from
the capacities passed in; nothing on it needs reflection or generics the AOT build minds. It costs the same as
B on the goal's load, with no per-tick scan of the whole queue, no second index and nothing to sort for a
read-back. A1 is the same idea and 2.5 times slower to submit, because a shift moves whole entries with their
references.

What T2 builds on:
- **Entries:** a struct per queued command (target tick, sequence, player slot, payload offset and length, the
  command type) in an array of the command capacity; a stack of free slot numbers; an `int[]` of the used slot
  numbers kept sorted. Submit: the refusals, the binary search (an exact hit is the duplicate), the payload
  copied in, the slot numbers after the place shifted one up. Apply: walk from the front while the target tick
  is the tick, hand each to the action, free the slot; then one shift down. Read-back: walk the slot numbers.
- **Payload bytes, the seam:** the queue takes a `ReadOnlySpan<byte>` at submit, hands the same bytes back at
  apply and in the read-back, and never looks inside them. They sit in one `byte[]` of the byte capacity,
  appended at its tail; when the tail cannot take a payload the capacity still can, the live payloads are
  copied in apply order into a second array of the same size and the two swap (173 swaps in 3,300 ticks in
  the prototype, each of at most the live bytes). The byte-capacity refusal counts live bytes. Turning bytes
  into an action's input is one function held by the command type's registration: written by hand in T2 to
  T7, replaced by the generated reader in T8, which also adds the typed submit that writes into the same
  bytes. Nothing else in the queue changes for T8.
- **The command type:** the entry holds the `NamespacedId` itself (copying it allocates nothing) and it is
  looked up among the registered command types when the command applies. A type no module registered is then
  queued and listed like any other and rejected at apply. The prototype's per-command lookup is inside its
  tick times above.

**Known boundary (follow-up, not a task):** a submit shifts the slot numbers of every queued command that
applies after the new one, 4 bytes each. A session submits for the latest tick, so that is at most the rest
of its own tick's batch whatever the lookahead (8 ticks ahead costs what 2 does). Submitting 1,000 commands a
tick in front of thousands queued for a far later tick is what costs: +0.11 ms behind 2,000, +0.8 ms behind
12,000. Nothing in this goal queues like that. If a use does, the two ways out are a gap kept in the slot
array where the last insert went, or layout B with a hash index for the duplicate refusal (questions.md, A6).

### Decision: how a tick's sim events are held (T1, 2026-12-09)
**Options:**
- **E1: one typed array per event type, appended in publish order.** Bevy's `Events<E>` is one resource per
  event type holding `events_a` and `events_b`, each a `Vec<EventInstance<E>>`; `send` pushes onto `events_b`
  and numbers the event from `event_count`; `update` swaps the two and clears the older; a reader keeps
  `last_event_count` and yields the older buffer then the newer. Its two buffers exist because an event there
  outlives a frame boundary, and its docs say an event not read in time is "dropped silently". Here an event
  lives one tick, so one buffer per type, cleared at the tick's end; systems run one after another on one
  thread, so append order already is design §4.7's order (publishing system's run order, then sequence) with
  no sort; a reader gets a `ReadOnlySpan<T>`; a full buffer fails the tick instead of dropping. Memory is the
  per-tick capacity times the payload size, per registered type.
- **E2: every type's events in one byte arena**, each record an 8-byte header (the offset of the next record
  of its type) and its payload padded to 8 bytes; a type is read by following its chain. One capacity bounds
  all types' memory together; reading is an enumerator over `ref readonly T` made from bytes, not a span.

**Measurements:** with 10,000 events published by two systems (5,000 of 16 bytes, 5,000 of 32 bytes) and read
by a third, plus the tick's 100 rejections: E1 141-156 us a tick, E2 170-182 us, both 0 B/tick, same state
hash. Events alone (no commands) on E1: 76-79 us a tick, about 7.7 ns an event published and read.

**Sources:** <https://docs.rs/bevy_ecs/0.13.1/src/bevy_ecs/event.rs.html> opened in this session (the page
was cut at about two thirds; the `Events`, `EventSequence`, `EventInstance`, `send` and `update` text above is
from the part read verbatim, the reader's fields from the tool's summary of the rest), and the prototype's
numbers.

**Chosen: E1.** Faster, and the simpler code by a wide margin: a typed array, a count, a span. It is also the
form outbound events want (T6): a type's buffer stays readable by the host after the tick while the count the
sim reads goes back to zero, with no copy. Its cost is memory per event type, which T5 settles with the
capacity it passes in and its default. The prototype checks the publishing thread on every publish
(`Environment.CurrentManagedThreadId` against the thread that built the buffer); that check is inside the
numbers above.

### The prototype and its numbers (T1, 2026-12-09)
Throwaway code under git-ignored `tmp/m2-commands-spike/` (questions.md, A2), written from the two records
above: a console program referencing `Economicon.Core` and `Economicon.Sim`, building a real `World`
(`ChecksStoreAccess = false`, a hash every tick, log lines to `Stream.Null`) from one module with a table
store of 1,024 rows and two `long` columns and five systems: an `ApplyCommands` system that drains the queue
(looks the type up in a `Dictionary<NamespacedId, int>`, reads a 12-byte payload of a row and an amount with
`BinaryPrimitives`, rejects a non-positive amount or an unknown type with one `JsonLinesLogger.Write` line and
one rejection event, otherwise adds to the row, and adds to two counters), two `Update` publishers of 5,000
events each, an `Update` reader after both that sums every event into the second column, and a `Publish`
system that clears the buffers. Each tick the host submits 1,000 commands for `World.Tick + 2` over 8 player
slots in a shuffled order (16 fixed permutations), 10 % of them rejected when they apply (1 in 10 of those
for an unregistered type), then calls `Advance`. 300 warm-up ticks, 3,000 measured; times from
`Stopwatch.GetTimestamp` around the submit loop and around `Advance`; bytes from
`GC.GetAllocatedBytesForCurrentThread` over the measured ticks. Queue capacity 16,384 commands and 262,144
payload bytes; event capacity 16,384 per type.

**Command:** `dotnet build tmp/m2-commands-spike/Spike.csproj -c Release`, then
`tmp/m2-commands-spike/bin/Release/net10.0/Spike.exe 3` (three rounds of every configuration).
**Machine:** the owner's PC: AMD Ryzen 9 9950X3D 16-core, Windows 11 Pro, .NET SDK 10.0.404, Release,
tiered compilation off, workstation non-concurrent GC. Other lanes were running: CPU load read 41 % before
the run and 68 % after it.

The chosen layouts (A2 + E1), microseconds per tick of submit plus `Advance`:

| Run | median | 99th percentile | maximum | B/tick | applied / rejected / events read (3,300 ticks) |
|-----|--------|-----------------|---------|--------|-----------------------------------------------|
| second run, round 1 | 338.2 | 1,026.5 | 4,285.7 | 0 | 2,968,200 / 329,800 / 33,329,800 |
| second run, round 2 | 334.9 | 6,139.3 | 23,791.5 | 0 | same |
| second run, round 3 | 305.8 | 724.4 | 9,781.7 | 0 | same |
| first run, round 1 (load 27 % after) | 216.7 | 364.7 | 2,308.6 | 0 | same |

The same world with no commands and no events: median 0.8 to 1.2 us, and a maximum of up to 2,021.5 us in
one round, in a tick that does nothing. The 99th percentiles and maxima above are therefore the busy
machine's, not the layouts': they moved by ten times between rounds of the same code while the medians moved
by a tenth.

**The early read on `command-load`:** the prototype adds 0.22 ms (quietest round) to 0.34 ms (busy rounds) to
the median tick, of which submitting is about half, against the provisional budget of 1 ms, at exactly 0
bytes a tick. Commands alone add 0.16 to 0.26 ms, events alone 0.05 to 0.08 ms. The budget can be met with
room to spare, so no question is parked and T10 is not blocked. It was measured while other lanes ran and
passed, so it stands (goal.md, *Performance*).

**Evidence:** `pwsh -NoProfile -File scripts/check.ps1`: GREEN, with `git status` showing only this goal's
work files changed.

**Looked at:** the prototype's own output (the table above): every configuration's state hash, its applied,
rejected and read counts (rejected is 10 % of the 3,298,000 submitted and applied) and its bytes per tick.
There is no `econ` verb or control API for commands yet (goal.md, *Out*), so that output is what there is to
look at.

**Follow-ups noticed:**
- The submit cost behind a deep far-tick backlog (above, and questions.md, A6).
- Layout B's `Span.Sort` with a struct comparer allocated 88 B a tick in the prototype; not chased, since B
  was not chosen.

## T2: commands and the per-tick queue (2026-12-09)

A host can now change a world: `World.Submit` queues a command, and the engine's command step, the first
system of every world, applies it in the tick it targets through the command type a module registered.

**What was built** (all in `Economicon.Sim`, declared in `PublicAPI.Unshipped.txt`):
- `Command`, a `readonly ref struct`: `Type` (`NamespacedId`), `PlayerSlot` (`int`), `TargetTick` (`long`),
  `Sequence` (`long`), `Payload` (`ReadOnlySpan<byte>`).
- `World.Submit(in Command)`, `World.QueuedCommandCount`, `World.GetQueuedCommand(int)` (the read-back, in
  apply order, payload over the queue's own bytes).
- `WorldBuilder.CommandCapacity` (default 4,096), `CommandPayloadByteCapacity` (65,536) and
  `CommandPayloadByteLimit` (1,024): questions.md, A9. A negative one is a `WorldLoadException`; zero is a
  world that takes no commands.
- `IAction<TInput>` (`Validate` returning `bool`, `Apply`), `ActionDeclaration<TInput>` (ID, action, `Reads`,
  `Writes`), `ModuleBuilder.AddAction` returning the `WorldAction<TInput>` the module names to
  `ModuleBuilder.AddCommandType(id, action, read)`, and `CommandPayloadReader<TInput>`.
- Internal: `CommandQueue` (T1's layout A2 as recorded: fixed slots, a free stack, slot numbers sorted by
  target tick, player slot, sequence; payloads appended to one `byte[]` and packed into a spare one when the
  tail runs out), `QueuedCommand`, `CommandStep`, `CommandType` and `CommandType<TInput>`.
- Refusals: `ArgumentException` for what is wrong with the command itself (a tick already run, a duplicate
  (target tick, player slot, sequence), a payload over the limit) and `InvalidOperationException` for the
  state it met (the queue full by count or by bytes, a tick running). Each message names the command type,
  player slot, sequence and target tick and the number it broke.

**The payload seam.** `CommandPayloadReader<TInput>`, a delegate `bool (ReadOnlySpan<byte>, out TInput)` held
by the command type's registration, is the only code that looks inside a payload; the queue copies bytes in
and hands the same bytes back. T8 replaces the hand-written readers with the generated one and adds the
typed submit; nothing in the queue changes.

### Decision: the public shape of a command and of the submit call (T2, 2026-12-09)
**Options:**
- **(a) A `readonly ref struct` with the payload as a `ReadOnlySpan<byte>`**, taken by `in`. One type serves
  the submit call and the read-back. Microsoft's reference says of a ref struct: "You can't use a `ref
  struct` as the element type of an array", "You can't declare a `ref struct` as the type of a field in a
  class or a non-`ref struct`", "You can't box a `ref struct`" and "You can't capture a `ref struct`
  variable in a lambda expression or a local function". Those are the properties wanted of a value whose
  payload points into bytes the queue repacks: nobody can keep one past the call that gave it.
- **(b) A plain struct with `ReadOnlyMemory<byte>`**: storable, so a caller can keep the read-back's memory
  over an array the queue later repacks; nothing stops it at compile time.
- **(c) Five arguments and no type**: goal.md asks for a command type, and the read-back needs one.
**Sources:** <https://learn.microsoft.com/en-us/dotnet/csharp/language-reference/builtin-types/ref-struct>
(opened in this session; the quotes above are the page's), and the allocation test below: submitting a
`Command` built on the stack and reading it back allocate 0 bytes.
**Chosen:** (a) (questions.md, A8).

### Decision: how the command step comes before every module system, and how its time is reported (T2, 2026-12-09)
**Options:**
- **(a) An engine step in the schedule, ordered by the schedule's own constraints.** `WorldBuilder` adds
  `engine:apply-commands` (module `engine:commands`) as `WorldPartBuilder.AddStep` adds a step (a
  `SystemRegistration` with `isEngineStep`), after every module has registered and before the parts are built,
  with a `Before` constraint on every module system of `ApplyCommands`. `SystemOrder` is untouched. A module
  system that declares itself before the step gets the existing cycle error naming both. The step is timed,
  profiled and named in log lines as any system is: `World.GetSystem(0)`, `GetSystemTime`, a profiler zone
  and an entry in the `systems` list of `econ bench --json`.
- **(b) A rule inside `SystemOrder`** ("engine steps of a phase first"): changes the one-order algorithm that
  `m1-world-schedule` proved, and would also move every part's step ahead of module systems.
- **(c) Apply commands inside `World.Advance`, outside the schedule**: no timing, zone or log name without a
  second mechanism, and goal.md says a step.
**Sources:** experiments in this session. The test
`Advance_WithModuleSystemsInApplyCommands_AppliesTheTicksCommandsBeforeAnyOfThemRuns` (two module systems
whose IDs sort before the step's and that name it nowhere both see the tick's command applied). `econ bench
engine --json` in Release on the owner's PC: the step's median is 100 ns in `engine:diag-load` and in
`engine:schedule-load` (the clock's resolution), with every scenario at 0 bytes. `dotnet run -c Release
--no-build --project src/Economicon.Cli -- bench engine --against fd72630` (the commit before this task; 12
pairs of runs, other lanes running): `7 scenarios: 7 passed, 0 failed`, every scenario 0 bytes;
`engine:schedule-load` ratio 1.009 (interval 0.961 to 1.096; base median 11,100 ns, this build 11,200 ns:
one more system among 201) and `engine:diag-load` ratio 1.003 (0.948 to 1.015; 77,800 ns and 78,000 ns). The
runs' maxima went over budget in both builds' passes alike while other lanes ran, which that mode reports
and does not judge.
**Chosen:** (a) (questions.md, A7).

### Decision: the least of actions and command types a command needs (T2, 2026-12-09)
**Options:** for the action, **an interface** `IAction<TInput>` with `Validate` and `Apply`, as `ISystem` is
for a system (a stateless object holding the stores its module handed it), against **two delegates**: the
two belong together and a mod writes one class. For tying a command type to its action, **the object
`AddAction` hands back** (`WorldAction<TInput>`, as `AddTableStore` hands back the store) against **the
action's ID**: with the object the input type is checked by the compiler and there is no lookup, no "no such
action" and no "wrong input type" load error to build; a mod that runs another module's action needs that
module's input type either way.
**Sources:** this repository (`ISystem`, `ModuleBuilder.AddTableStore`), and the allocation test below: one
interface call and one virtual call per command, generic over an unmanaged input, allocate 0 bytes.
**Chosen:** the interface and the handed-back object. `Validate` returns `bool` for now and a command that
is not applied (a type no module registered, a payload its reader refuses, an input its validation refuses)
changes nothing and leaves the queue: T3 turns each into a rejection with a reason (questions.md, A3).

**Evidence.** `pwsh -NoProfile -File scripts/check.ps1`: `GREEN in 45.9s` (build, fast tests, guard scan).
The slow tests of `tests/Economicon.Cli.Tests` in Release: 30 passed (`Economicon.Sim.Tests` and
`Economicon.Benchmarks.Tests` have none). Key tests, all in
`tests/Economicon.Sim.Tests`:
- Applied at the target tick and gone after it: `WorldCommandTests.Advance_WithACommandForTheTickTheWorldRunsNext_AppliesItAndTheCommandLeavesTheQueue`,
  `Advance_WithACommandForALaterTick_AppliesItInThatTickAndNotBefore`.
- Before every module system: `Advance_WithModuleSystemsInApplyCommands_AppliesTheTicksCommandsBeforeAnyOfThemRuns`.
- Order: `Advance_WithTheSameCommandsSubmittedForwardReversedAndInterleaved_AppliesThemInOneOrder` (eight
  commands over three ticks; values and hash trails identical, and the values are the hand-worked ones).
- Refusals, each compared with a twin world that was never asked (`WorldCommandRefusalTests`):
  `Submit_ForATickThatHasAlreadyRun_...`, `Submit_WithTheTargetTickPlayerSlotAndSequenceOfAQueuedCommand_...`,
  `Submit_WhenTheQueueHoldsItsCapacityOfCommands_...`, `Submit_WhenThePayloadDoesNotFitTheQueuesBytes_...`,
  `Submit_WithAPayloadOverTheLimitOfOneCommand_...`, `Submit_FromASystemWhileATickRuns_IsRefusedNamingTheSystem`.
- Read-back: `GetQueuedCommand_AfterATick_ListsTheCommandsOfLaterTicksInApplyOrderWithTheirPayloads`,
  `Submit_OfEveryCommandAnotherWorldListsAsQueued_GivesAFreshWorldTheSameTrail`,
  `Submit_WhenTheQueuedPayloadsHaveToBeMovedToMakeRoom_KeepsEveryPayloadWithItsCommand`.
- 0 bytes: `WorldAllocationTests.SubmitAndAdvance_WithTheCommandQueueFilledToCapacityAfterWarmUp_AllocateNothing`
  (access check on and off; 64 commands and 768 payload bytes, both full after every round, 16 commands a
  tick submitted in reverse apply order, 10,000 measured ticks).
- Red first: the first three tests failed against a queue no step drained (`Expected: 7 But was: 0`). The
  rest were run against the code with their behavior taken out (no sorted insert, no refusals, the world's
  two checks off, payload offsets not updated when packing) and 13 of them failed there.

**Looked at.** `dotnet run -c Release --project src/Economicon.Cli -- bench engine --json` on the owner's PC
(other lanes running): exit code 0, every scenario 0 bytes; `engine:diag-load` lists 11 systems and
`engine:schedule-load` 201, the first of each `{"system":"engine:apply-commands","phase":"ApplyCommands",
"medianNanoseconds":100,...}`. There is no `econ` verb for commands (goal.md, *Out*), so a submitted command
was looked at through `World.GetQueuedCommand` in the tests above. `econ diag --json --runs <scratch>`: exit
code 0, and the run's `trace.json` holds 10,110 zones, 10 of them `engine:apply-commands`, one a tick, the
first of each tick.

**Notes for review, and the tests this task rewrote.**
- `src/Economicon.Sim/PublicAPI.Unshipped.txt`: the public members listed above.
- `Build_WithNoSystems_SchedulesNone` renamed `Build_WithNoSystems_SchedulesOnlyTheEnginesCommandStep`: a
  world with no module systems now schedules the engine's step.
- Expectations changed because every world has one more system (questions.md, A7), with no assertion
  dropped: in `tests/Economicon.Sim.Tests`, `WorldScheduleTests` (5 tests), `WorldPartTests` (5),
  `WorldSystemTimeTests` (6), `WorldSystemTimesTests` (3), `WorldBuilderSystemErrorTests` (1),
  `WorldAllocationTests` (1); in `tests/Economicon.Cli.Tests`, `BenchSystemTimesTests` (2), `DiagLoadTests`
  (3), `DiagCommandTests` (1), `ScheduleLoadTests` (3), `TestModTests` (2), `NamesAlreadyInUseTests` (1) and
  the slow `EngineSuiteTests.Bench_TheEnginesSuite_RunsEveryTickOfScheduleLoad_...` (1). Each now expects
  `engine:apply-commands` first, one more system, zone or time, or fake-clock times three readings later.
- `src/Economicon.Cli`: `DiagModule.ZonesPerTick` and `EngineSuite.ScheduleLoadTicksRun` count the step's
  zone, so the ticks a pass ran are still counted right.

**Follow-ups noticed.**
- For T3: the command's player slot is not handed to the action; "how an action's input is passed" is T3's
  record. Two command types under one ID are not refused yet.
- For T4: the command step declares every action's stores as its own, so a store an action declares to
  write is marked written, and hashed again, on every tick whether or not a command applied; and an action
  that names a store no module registered fails the load naming the step, not the action.
- `DiagModule.ZonesPerTick` and `EngineSuite.ScheduleLoadTicksRun` count the engine's step with a literal
  `+ 1`; reading `World.SystemCount` instead would survive another engine step.
- A player slot or a sequence may be negative and is ordered as a number; numbering is
  `m2-play-sessions`' to define.
- `World.Submit` is not guarded against another thread calling it while a tick runs; the host's contract is
  "between two ticks".

## Merge of origin/main (2026-12-10)

`origin/main` merged at `17477a9`: `m1-world-schedule` follow-ups, `m1-table-stores-hashing`, `m1-entities`,
`m1-jobs`, `m2-binary-format`, `m2-field-images` and `m3-content-packs` arrived. Conflicts and how both
sides were kept:

- `World`: the constructor takes this lane's `CommandQueue` and main's entity tables and ID store; the world
  keeps both main's `ChunkSize`/job scheduler and this lane's `Submit`, `QueuedCommandCount` and
  `GetQueuedCommand`, and the `_running` guard sits beside main's `ContextAt` in `RunSystems`.
- `ModuleBuilder`: holds both `RegisteredCommands` (actions, command types) and main's `EntityTables`
  (components, archetypes, queries).
- `WorldBuilder`: the command settings and main's entity and chunk settings side by side; `Build` makes
  both, adds the command step before the parts as before, and passes both to the world. The module
  registration try/catch moved into `Register(module, builder)` because the merged `Build` went over the
  50-line method limit (MA0051).
- Tests: `WorldHost` takes both sides' settings (this lane's three appended after main's); `DiagCommandTests`
  keeps main's parallel-chunk zones and this lane's command-step zone offsets (`FirstStep`, `FirstSystem`).
  `WorldCommandTests` expected 3 hash-trail entries for 3 ticks; every world now also hashes its own store of
  entity IDs, so the trail is 3 ticks of 2 stores (`ThreeTicksOfTrail`). The command tests' own `Trail` and
  `Advance` copies were dropped for main's `Trail.EntriesOf` and `Trail.AdvanceTicks`.
- Two slow tests main added expected worlds without the command step, as T2 found for the older ones
  (questions.md, A7): `CoreLoadWorldsTests` now counts the step's zone in `ZonesATickOfAWorld`, and
  `EngineSuiteTests.BenchJson_TheEnginesSuite_CarriesEntityLoadsSystems...` expects `engine:apply-commands`
  first in `entity-load`'s systems and reads the update system's times at index 1. No assertion dropped.
- `EngineSuite.cs` auto-merged; its only change from this lane is still `ScheduleLoadTicksRun` counting the
  command step's zone. No scenario is looked up by position.

### Decision: player commands and main's entity command buffer keep separate names (merge, 2026-12-10)
**Options:** (a) keep both meanings of "command" under distinct names; (b) rename one side's public API.
Main's `EntityCommands` (spawns and removals recorded through `SystemContext.Spawn`/`Remove`, applied where
`ApplyStructuralChanges` begins) and this lane's `Command`/`CommandQueue` (player and session orders applied by
`engine:apply-commands`) are different mechanisms, and their public names do not collide (`Command`,
`World.Submit`, `WorldBuilder.Command*` against `WorldBuilder.StartingEntityCommands`, `Spawn`, `Remove`).
**Chosen:** (a). Inside `World` the two private fields that were both `_commands` are now `_commandQueue` and
`_entityCommands`, and the load error for a negative `StartingEntityCommands` says "entity command buffer".
Rule for later tasks: "command" alone means a player/session command; the spawn/remove buffer is always
"entity command(s)". `SystemContext`'s private `_commands` is main's entity buffer: name anything this goal adds
there differently.

### Notes for the next session: remaining tasks against what main now provides
- **T3/T5:** `JsonLinesLog` now has a per-tick line limit (`m1-jobs`) and `MetricSampler` publishes every
  `ticksPerSample` ticks; use those as shipped.
- **T4/T5:** systems may now split work across `SystemContext.Jobs` chunks. Main refuses recording entity
  commands from inside a chunk (`EntityCommands.RefuseRecordingTooLateOrInAChunk`, via
  `JobScheduler.RunsAChunkOnThisThread()`); calling an action or publishing a sim event from a chunk should be
  refused the same way (goal.md keeps publishing from job workers out). T5's "publishing from another thread
  fails" can reuse that check rather than comparing thread IDs.
- **T8 is no longer waiting:** `m2-binary-format` is on main. Its names: `[ByteFormat]` on a `partial struct`
  generates `Write(ByteWriter, in T)` and `Read(ref ByteReader)`; `ByteReader` is a `ref struct` over a
  `ReadOnlySpan<byte>`; `ByteWriter(int limit)` owns its own growing buffer (no constructor over a caller's
  span), so "a typed submit writes into the same queue bytes" means writing into a reused `ByteWriter` and
  copying, unless the queue holds the writer. Every refusal is a `ByteFormatException`, so "rejected with a
  reason, never an exception" means the command step catches `ByteFormatException` at the apply boundary.
  `NamespacedId` and `EntityId` have reader/writer calls of their own.
- **T9 is no longer waiting:** `m1-entities` is on main. Spawning and removing are `SystemContext.Spawn(Archetype)`
  (returns `NewEntity`) and `SystemContext.Remove(EntityId)`; liveness is `World.Entities.IsAlive(EntityId)`
  (`EntityIdAllocator`). The command step runs in `ApplyCommands`, before `ApplyStructuralChanges`, so an
  action's spawns apply in the same tick; recording after `ApplyStructuralChanges` began is refused by main,
  so an action called directly by a system in `Publish` cannot spawn — T9's tests should pick a phase before it.
- **T10:** goal.md item 8 waits on `m1-acceptance` "(`engine:core-load`, and with it `m1-jobs`' ...)".
  `m1-acceptance` is still not on main (its folder holds only goal.md), but `engine:core-load`
  (`src/Economicon.Cli/CoreLoad*.cs`, `EngineSuite.CoreLoadWorlds.cs`) and the log limit arrived with
  `m1-jobs`. The next session decides whether T10's wait is met by what main has; goal.md is unchanged.
- T1's measured timings and T2's step decision still hold: nothing in the merge changed `CommandQueue`.

### Merge hygiene (for every later session)
Three lanes merge into main in parallel. Put any new benchmark scenario in its own
`src/Economicon.Cli/EngineSuite.<Scenario>.cs` partial, as main does (`EngineSuite.CoreLoadWorlds.cs`,
`EngineSuite.JobsLoad.cs`, ...), and look scenarios up by name, never by position. Keep edits to shared lists
(the `EngineSuite` scenario list, the `PublicAPI.*.txt` files, `baselines.jsonl`, `.github/macos-gate.slnf`) to
appended lines.

**Gate review notes after the merge** (`pwsh -NoProfile -File scripts/check.ps1`):
- `tests : test removed or renamed: Build_WithNoSystems_SchedulesNone`: T2's rename to
  `Build_WithNoSystems_SchedulesOnlyTheEnginesCommandStep`, because every world now schedules the command step.
- `src/Economicon.Sim/PublicAPI.Unshipped.txt : changed`: T2's public command API, unioned with main's lines.
