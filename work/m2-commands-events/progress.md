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

## T3 — Validation at apply time and rejection (2026-12-10)

Validation now answers with a verdict instead of a boolean, every refusal carries an ID of its own pack, and
every refused command leaves one log line and a count on the world's metrics. The rejection *event* is still
T6's (questions.md, A3).

### Decision: how an action's input is passed and how its verdict is returned (T3, 2026-12-10)
**Options:**
- **(a) The input alone, `in TInput`, and a verdict struct back.** `IAction<TInput>.Validate(in SystemContext,
  in TInput) -> ActionVerdict`, a `readonly struct` holding one `NamespacedId`: `ActionVerdict.Accepted` is
  the default value, `ActionVerdict.RejectedBecause(reason)` carries the reason, `IsAccepted` is "no reason".
  A system that calls the action directly (T4) is handed the same verdict, and nothing about a command is in
  the signature, so the same call is the command's and the system's. Measured below: 0 bytes a command.
- **(b) A bare `NamespacedId` back, the default meaning accepted.** Two fewer members, but
  `return default;` then means "accepted" by accident as readily as on purpose, and the name of the thing a
  mod author returns says nothing.
- **(c) The acting player slot beside the input** (`Validate(in context, int playerSlot, in input)`), or a
  wrapper struct carrying both. Nothing this goal builds validates by who acted: slot numbering is
  `m2-play-sessions`' to define (goal.md, *Out*), and goal.md item 2 asks that a system calling the action
  "with the same input" get the same verdict, which a second parameter would make a system invent a value for.
  The code-quality rule forbids a parameter no caller needs.
- **(d) An exception from `Validate`.** Untrusted input must never throw (goal.md, *Decisions already made*),
  and an exception on the tick path allocates.
**Sources:** this repository (`ISystem.Run(in SystemContext)` and `IAction`'s shape from T2),
<https://learn.microsoft.com/en-us/dotnet/csharp/language-reference/builtin-types/struct> (opened in this
session: a `readonly struct` passed and returned by value allocates nothing), and the allocation test below,
which measures 16 rejected commands a tick over 10,000 ticks at exactly 0 bytes.
**Chosen:** (a). Follow-up: when a game's action needs to know who acted, the acting player slot is added
then, as (c) describes, with the "no player" value `m2-play-sessions` defines.

### Decision: the form of a rejection reason and the engine's own reason IDs (T3, 2026-12-10)
**Options:**
- **(a) A `NamespacedId`, `pack:name`, held by the action and by `CommandRejections`.** Goal.md asks for
  `pack:name`; a mod's reason (`testmod:too-poor`) and the engine's sit in one space with no registry, a host
  compares reasons without reading text, and the ID's `ToString` hands back the text it was read from, so a
  log line costs nothing. The engine's two, as `const string` on the public static class
  `CommandRejections`: `engine:no-such-command-type` (no module registered the command's type) and
  `engine:unreadable-payload` (the type's reader refused the bytes). Each world reads them into IDs once at
  build, because `Economicon.Sim` may hold no static state a world could reach (SimStaticStateTests).
- **(b) An `enum` of reasons.** A closed set a mod cannot add to, which the moddability rule forbids.
- **(c) A string message.** Nothing can be compared or counted, and building one on the tick path allocates.
- **(d) A dense integer registered per reason.** A registry, and a number that means nothing outside the run
  that assigned it: what is written out carries the string ID (the moddability rule).
**Sources:** this repository (`NamespacedId`, which keeps the text it was read from and compares ordinally;
`MetricSampler.CreateSeries`, which holds a pack's series names to the same rule), `.claude/rules/moddability.md`,
and the allocation test below.
**Chosen:** (a).

### Decision: the names of the engine's command metric series (T3, 2026-12-10)
**Options:**
- **(a) `engine:commands.applied` and `engine:commands.rejected`, two `Counter<long>` on a meter named
  `engine`.** The sampler holds every series name to the `pack:name` rule, and `.` inside a name is what the
  engine's other load series already use (`diag:system0.series0`), so the pack reads as the owner of the
  group and the name as the measure. A counter's sample is what the ticks it covers added, which is exactly
  "per tick" (MetricSampler), so the step records each tick's two totals once, not once per command.
- **(b) One series with a tag for accepted or rejected.** `MetricSampler` throws on a tagged measurement on
  purpose ("a series is one instrument: folding tagged values into it would hide them").
- **(c) Gauges holding the latest tick's counts.** A gauge's sample is the last value recorded in or before
  the sample, so a sampler of every tenth tick would report one tick of ten and hide the rest.
**Sources:** this repository (`src/Economicon.Core/MetricSampler.cs`, its `CreateSeries` name rule and its
counter/gauge sampling; `src/Economicon.Cli/DiagLoad.cs` for the existing series names), and `econ diag --json`
below.
**Chosen:** (a).

**Evidence.** `pwsh -NoProfile -File scripts/check.ps1`: `GREEN in 27.7s` (build, fast tests, guard scan).
Key tests, in `tests/Economicon.Sim.Tests`:
- Shared IDs (`CommandRegistrationTests`): `Build_WithTwoActionsOfTheSameId_FailsNamingThatIdAndBothModules`,
  `Build_WithTwoCommandTypesOfTheSameId_FailsNamingThatIdAndBothModules`, and
  `Build_WithAnActionAndACommandTypeOfTheSameId_IsBuilt` (the two kinds are counted apart, as every module
  writes them: `a:post` runs `a:post`).
- Validation at apply time (`WorldCommandRejectionTests`):
  `Advance_WithACommandTheEarlierCommandOfItsTickRefuses_RejectsItWhateverTheSubmissionOrder` (both
  submission orders; the second command's action refuses a row the first one wrote), with
  `Advance_WithACommandNoEarlierCommandOfItsTickRefuses_AppliesIt` as its other half.
- A rejection changes no store: `Advance_WithACommandItsActionRefuses_LeavesTheTrailOfAWorldThatNeverReceivedIt`
  (the refused command's apply step would have written the row it names, so an ignored verdict would show in
  the hashes) and `Advance_WithACommandOfAnAmountItsActionRefuses_ChangesNoStore`.
- The engine's own reasons: `Advance_WithACommandOfATypeNoModuleRegistered_RejectsItForTheEnginesOwnReason`
  (no exception; the trail equals a twin world's) and
  `Advance_WithACommandWhosePayloadItsTypeCannotRead_RejectsItForTheEnginesOwnReason`.
- Visible: `Advance_WithARejectedCommand_WritesOneLineNamingTheTickTheStepAndTheCommand` and
  `Advance_WithCommandsAppliedAndRejected_SamplesHowManyOfEachTheTickHad` (3 ticks of a world given 4
  commands: applied 2, 0, 0 and rejected 1, 0, 1).
- 0 bytes: `WorldAllocationTests.Advance_WithEveryTicksCommandsRejectedAfterWarmUp_AllocatesNothing` (16
  commands a tick, every one refused, 10,000 measured ticks after 100 of warm-up, 161,600 log lines written and none dropped).
- Red first: the two shared-ID tests failed against a build that took both registrations
  (`Expected: <Economicon.Sim.WorldLoadException> But was: null`). The rest were run against the code with
  their behavior taken out and all of them failed there: with the line and the count gone, 7 of the 9
  rejection tests failed; with `WorldAction.Run` applying whatever the verdict, 4 failed (the two order
  cases and the two no-store cases); with the line's command type built by interpolation instead of the ID's
  own text, the allocation test read `6,400,000` bytes instead of 0.

**Looked at.** `dotnet run --project src/Economicon.Cli -- diag --json --runs tmp/t3-look`: exit code 0, and
the run's `metrics.json` lists 102 series, the last two
`{"name":"engine:commands.applied",...}` and `{"name":"engine:commands.rejected",...}`, both 0 at every tick
(the diag load takes no command). A real rejection line, as the log writes it:
`{"world":1,"tick":1,"system":"engine:apply-commands","entity":"","level":"info","category":"engine:commands","message":"Rejected command 'a:post' from player slot 3 with sequence 4: a:amount-not-positive"}`
— the tick, the step that applied it, the type, the player slot, the sequence and the reason. There is still
no `econ` verb for commands (goal.md, *Out*).

**Notes for review, and the tests this task rewrote.**
- `src/Economicon.Sim/PublicAPI.Unshipped.txt`: `ActionVerdict`, `CommandRejections` and the new shape of
  `IAction<TInput>.Validate`; the boolean `Validate` line is gone because the member it named no longer
  exists.
- Every world now registers the engine's two command series, so a world needs a metric sampler of its own
  (questions.md, A10). Six tests built two worlds from one `WorldHost` for convenience and now take a host
  each, with no assertion changed: `ArchetypeTableTests` (1), `EntityCommandTests` (2), `EntityQueryTests`
  (1), `WorldOwnThingsTests` (1), `WorldStoreTests` (1).
- Expectations changed because every world has two more metric series, with no assertion dropped: in
  `tests/Economicon.Cli.Tests`, `NamesAlreadyInUseTests` (1), `DiagCommandTests` (1), `DiagLoadTests` (1) and
  the slow `CoreLoadWorldsTests` (2: `MetricSeriesOfAWorld` 100 to 102, and the no-diagnostics variant, whose
  worlds now hold the engine's two series each although they make no diagnostics call of their own). `DiagWorld.EngineSeries` names the two
  in one place, and the two tests that read the load's last series now take it by offset from the end rather
  than as the last of the report.
- `tests/Economicon.Sim.Tests/PostingAction.cs`: its validation returns a verdict with the reason
  `a:amount-not-positive` instead of a boolean, because the task changes that behavior.

**Follow-ups noticed.**
- The acting player slot still does not reach an action (the decision record above); add it when an action
  validates by who acted, with the "no player" value `m2-play-sessions` defines.
- `CommandStep` declares every action's stores as its own (T2's follow-up, still open): a store an action
  declares to write is marked written, and hashed again, on every tick whether or not a command applied.
- A rejection line is written at `Information`. If `command-load`'s 100 rejections a tick prove noisy for a
  host that wants only its own lines, the level is the one knob to turn; `m1-jobs`' per-tick limit already
  bounds it (goal.md item 8, T10).
- `RegisteredCommands.RefuseAnIdTwoRegistrationsHave` builds one array of the command types to check them;
  `WorldStores` does the same for stores. If a third kind needs it, the sort-and-scan is worth sharing.

## T4 — Systems call actions, the access checks on actions, and the mod's own command (2026-12-10)

A system now runs an action through the same call the command step makes, and the world's store check holds
an action to its own declarations whoever ran it. `testmods/TestMod` has a command of its own, with an action
its own system runs directly.

### Decision: how a system reaches and runs an action (T4, 2026-12-10)
**Options:**
- **(a) `WorldAction<TInput>.Run(in SystemContext, in TInput)`, made public.** The object `AddAction` hands
  back is what a module already gives its systems (as it gives them a `TableStore`), and the command step
  runs an action through the very same method, so a command and a system's call cannot drift apart: there is
  one body to keep correct. The input type is the compiler's business, as T2's record decided for command
  types, and the verdict comes back by value.
- **(b) A call on the context, `context.Run(action, in input)`.** The system would still have to hold the
  action object, so it adds a generic method to a struct every system copies into its chunks for nothing;
  and a context is a value a chunk keeps, which would read as though a chunk may run actions.
- **(c) By ID, `context.Run(new NamespacedId("a:post"), in input)`.** A lookup per call on the tick path, a
  "no such action" and a "wrong input type" error to build and test, and no compile-time input type. T2
  rejected the same shape for tying a command type to its action.
**Sources:** this repository (`ISystem.Run(in SystemContext)`, `ModuleBuilder.AddTableStore`, T2's and T3's
records), and the allocation test below: a tick that applies 16 commands and runs an action from a system
allocates 0 bytes with the check on and with it off.
**Chosen:** (a). A context no world gave out (`default`) has no check in it, and running an action with one
fails with a message naming the action rather than a null reference.

### Decision: how M1's access check holds an action to its own declarations (T4, 2026-12-10)
**Question:** `SystemStoreAccess` grants a store what the system now running declared. An action runs inside
a system — the engine's command step, which declares every action's stores because it runs them all, or a
module's own system. What is each action held to, at what cost per store access?
**Options:**
- **(a) Narrow the grants while an action runs.** Around the action's run the system's grants are taken back
  and the action's own are granted: its reads and writes to read while it validates, its writes to write
  once the validation accepted. A store access still costs the one comparison it cost before (the store's
  own `declared` field), and nothing is allocated; a call costs one field write per store the system and the
  action declared, and nothing at all when the check is off. Whether the system declared the action's writes
  is one scan of the system's own write list, at the call and not per access.
- **(b) A check object per action, each store holding a list of who may touch it.** A store access would
  then search a list instead of comparing one field, which is the cost per access the goal rules out, and
  every store would grow a list per action that names it.
- **(c) Leave it to the world build: the step declares the union, so nothing is checked per action.** What
  goal.md asks for could not be reported at all — an action would reach every other action's stores through
  the step it runs in, and a validation could write.
**Sources:** this repository (`SystemStoreAccess`, `IWorldStore.DeclaredAs`, `DeclaredAccess` from
`m1-table-stores-hashing`), the allocation test below (0 bytes with the check on and off), and
`econ bench engine --against d8d7dff` on the owner's PC in Release (other lanes running): `16 scenarios: 16
passed, 0 failed`, every scenario 0 bytes, every ratio's interval holding 1.0 — `engine:core-load-8-worlds-
capture-off` 0.998 (base median 19,652,900 ns, this build 19,612,400 ns), `engine:schedule-load` 0.984
(12,500 ns and 12,300 ns), `engine:entity-load` 1.012 (251,900 ns and 255,000 ns). The widest, `engine:field-
image` at 1.092 (interval 0.966 to 1.359), touches nothing this task changed and moved with the machine's
load.
**Chosen:** (a), in a class of its own (`ActionStoreAccess`) because `SystemStoreAccess` went over the 400-line
file limit with it inside. Three refusals come with it, each with a test: an action run with no system of its
world running, one run from inside another action (the grants are one deep, not a stack), and one run from
inside a chunk of a parallel call (chunks run in no fixed order, so what the actions changed would differ
between runs — the rule `m1-jobs` already holds spawns and removals to). An action that reads a store it did
not declare is refused like one that writes it, because what an action reads decides where its step may run
among the tick's systems.

**Evidence.** `pwsh -NoProfile -File scripts/check.ps1`: `GREEN in 38.3s` (build, fast tests, guard scan).
Key tests:
- A system's call against a command, in `tests/Economicon.Sim.Tests/WorldActionCallTests`:
  `Run_CalledByASystemWithAnInputTheActionAccepts_LeavesTheTrailOfAWorldGivenTheSameCommand` and
  `..._WithAnInputTheActionRefuses_LeavesTheTrailOfAWorldGivenNoCommand` (three ticks each, trails compared
  entry by entry, the reason read off the system's own verdict), and
  `Run_CalledByASystem_QueuesNothingWritesNoLineAndCountsInNeitherCommandSeries` (accepted and refused).
- The checks, in `WorldActionAccessTests`: `Advance_WhenAnActionsValidationWritesAStore_...`,
  `Advance_WhenAnActionWritesAStoreItDidNotDeclare_...`, `Advance_WhenAnActionReadsAStoreItDidNotDeclare_...`,
  `Run_CalledByASystemThatDidNotDeclareTheActionsWrite_FailsNamingTheSystemTheActionAndTheStore`,
  `Run_CalledFromInsideAChunk_...` (1 thread and 8), `Run_CalledByAnActionThatIsApplying_FailsNamingBothActions`,
  `Run_CalledBetweenTwoTicks_...`, and `Build_WithAnActionThatDeclaresAStoreNoModuleRegistered_...`.
  `ActingModule` registers a second action that declares both its stores and does nothing, so the step's own
  declarations are wider than the action under test: without the narrowing the tests pass for the wrong reason.
- The mod's own, in `tests/Economicon.Cli.Tests/DispatchTests`:
  `World_GivenTheModsCommand_DispatchesInTheTickItTargets`,
  `World_GivenTheModsCommandOverItsLimit_ChangesNoStoreAndReportsTheModsOwnReason`,
  `World_GivenTheSameCommandsTwice_ReachesTheSameTrailAndTheSameReasons`, and
  `Run_CalledByTheModsOwnSystem_DispatchesWithoutACommandUntilItsLaneIsFull`.
- 0 bytes: `WorldAllocationTests.Advance_WithCommandsAppliedAndASystemRunningAnActionAfterWarmUp_AllocatesNothing`
  (16 commands a tick and one direct call, 10,000 measured ticks, the check on and off).
- Red first, and each new behavior proven by taking it out again: the nested-action test overflowed the stack
  against the code without the refusal; with the three refusals' conditions made unreachable, exactly the
  chunk, no-system and undeclared-write tests failed; with the system's grants left standing while an action
  runs, the undeclared read and write tests failed; with an action's writes granted before its validation
  ran, the validation test failed; with the actions resolved after the systems, the load-error test failed;
  and with the mod's validation never refusing, three of its four tests failed.

**Looked at.** `dotnet run --project src/Economicon.Cli -- diag --json --runs tmp/t4-look`: exit code 0, and
the run's `metrics.json` still lists its 102 series, the last two the engine's command counts — the store
check's change costs the engine's own load nothing it reports. The mod's command and its own system's call
were looked at through the world's public reads (the store's value, `QueuedCommandCount` and the log's lines)
in `DispatchTests`, which is what a query or the control API will read; there is still no `econ` verb for
commands (goal.md, *Out*). The speed and allocation numbers are in the decision record above.

**Notes for review, and the tests this task rewrote.**
- `src/Economicon.Sim/PublicAPI.Unshipped.txt`: one line, `WorldAction<TInput>.Run`.
- `tests/Economicon.Sim.Tests/PostingsModule.cs`: its systems factory is handed the posting action beside the
  ledger, because a test's system now runs that action; its three callers pass `(_, _)` or `(ledger, _)`. No
  assertion changed.
- `WorldCommandRejectionTests`: its private `SamplesOf` moved to `Commands.SamplesOf`, shared with the new
  fixture, with the two series names as constants there. No assertion changed.

**Follow-ups noticed.**
- An action cannot run another action (questions.md, A12). Lifting it means a stack of grants instead of one
  level.
- `WorldAction.Run` asks the job scheduler whether this thread runs a chunk, once per command on the tick
  path: `Array.IndexOf` over the worker threads plus a walk of the open calls. If `command-load` (T10) proves
  it measurable at 1,000 commands a tick, the engine's command step can skip that check, because the step
  never runs inside a chunk.
- `CommandStep` still declares every action's stores as its own (T2's follow-up, still open), so a store an
  action declares to write is marked written, and hashed again, on every tick whether or not a command
  applied.
- The acting player slot still does not reach an action (T3's follow-up, still open).
- TestMod's dispatch payload already goes through the engine's byte format (questions.md, A11); T8 has the
  engine's own test command types and the fuzz test left to move.

## T5 — Sim events: registered by ID, published through the context, read in a fixed order (2026-12-10)

A module's systems and actions can now tell the rest of the world what happened, within the tick: a module
registers an event type by `pack:name` with its payload struct, any other module reaches the same type by
that ID, and a system publishes through the context it runs in. The systems after it in the tick's run order
read what it published, in publish order. Events live one tick: the queue is empty at every boundary, nothing
of it is world state, and nothing is ever dropped to make room.

**What was built** (all in `Economicon.Sim`, declared in `PublicAPI.Unshipped.txt`):
- `WorldEvent<T>` (`T : unmanaged`): `Id`, `Publish(in SystemContext, in T)` and `PublishedThisTick`
  (a `ReadOnlySpan<T>` of the tick's events so far, in publish order).
- `ModuleBuilder.AddEventType<T>(id)` registers the type and hands it back; `GetEventType<T>(id)` hands back
  the type another module registers, so two packs react to each other knowing nothing but the ID and the
  payload. Either may register first.
- `WorldBuilder.EventCapacity` (default 8,192) and `World.EventQueueIsEmpty`.
- Internal: `WorldEvents` (the world's buffers, the thread its systems run on, the refusals) and
  `IEventBuffer` (what `WorldEvents` needs of a type whatever its payload).
- `Economicon.Core`: `JobScheduler.HoldsACallOnThisThread()`, the half of `RunsAChunkOnThisThread` that does
  not look through the workers (the measurement below).
- The engine's third metric series in every world, `engine:events.published`, the tick's total over every
  type, recorded once a tick at the close of the tick.

### Decision: the event buffer as built (T5, 2026-12-10)
**Options:** T1 chose E1 (a typed array per event type, appended in publish order) over E2 (one byte arena
with a chain per type), measured at 141-156 us against 170-182 us a tick for 10,000 events, both at 0 bytes.
This task built E1 and settled the two things T1 left open:
- **Who the buffer belongs to.** **(a) The buffer is the public handle**: `WorldEvent<T>` holds the payload
  array, the count and nothing else, so a registration hands back the very object a publish appends to and a
  read spans — one type, one indirection, and the handle a module keeps is the thing. **(b) A public handle
  over an internal buffer** (as `Component<T>` is over `EntityTables`): one more type and one more hop per
  publish, which buys nothing here because a buffer has no table to look a row up in.
- **How a type is found by ID.** **(a) Made on first mention, in a list the world walks at registration**: a
  `GetEventType` before the `AddEventType` makes the buffer and marks nobody as its owner; the load then
  refuses a type no module registered. A world's types are a handful and registration is not the tick path,
  so a list walk is right and no dictionary is held (which the determinism rule would make unordered).
  **(b) A handle filled in at the end of the build**: a mutable field on every public handle and a second
  phase nothing else in the builder has.
**Sources:** T1's record and its measurements (above), this repository (`ModuleBuilder.AddComponent` and
`Component<T>` for (b)'s shape, `RegisteredCommands` for the list-walk registration), and this task's own
measurements: `WorldAllocationTests.Advance_PublishingAndReadingTenThousandEventsATickAfterWarmUp_AllocatesNothing`
(0 bytes) and the timing below (51.7 us a tick for 10,000 published and read).
**Chosen:** (a) and (a).

### Decision: how an event payload struct is constrained (T5, 2026-12-10)
**Options:**
- **(a) `where T : unmanaged`, the compiler's own constraint.** Microsoft's reference defines an unmanaged
  type as one of the built-in numeric types, "Any `enum` type", "Any `pointer` type", "A `tuple` whose
  members are all of an unmanaged type" or "Any user-defined `struct` type that contains fields of unmanaged
  types only"; a reference type is not among them, and the page's managed example "is managed because it has
  the fields of the `object` type, which is managed". A field of a nested struct must itself be an unmanaged
  type, so no reference can hide at any depth. The constraint "enforces that the type must be a `struct`" and
  rules pointers out itself ("a non-pointer, non-nullable unmanaged type"). It costs nothing at run time and
  the same constraint is already on `IAction<TInput>` and `ModuleBuilder.AddComponent`. Checked by the
  compiler: a payload struct with an `object` field was tried in this session and the build refused it
  (`CS8377`), so a mod cannot ship one.
- **(b) The check a component's type gets** (`ComponentLayout.WhyNotHeld`, by reflection at registration):
  it also refuses padding, a non-sequential layout and an `enum`, because a component's bytes are hashed and
  saved as they lie. An event is not world state (not hashed, not saved, gone at the tick's end), so those
  refusals would turn away payloads that are perfectly safe — an `enum`, a `bool`, a struct with a gap — for
  a guarantee nothing needs.
- **(c) `where T : struct` and a run-time `RuntimeHelpers.IsReferenceOrContainsReferences<T>()`**: the same
  answer as (a), later, as an exception a mod author meets at run time instead of a build error.
**Sources:** <https://learn.microsoft.com/en-us/dotnet/csharp/language-reference/builtin-types/unmanaged-types>
and <https://learn.microsoft.com/en-us/dotnet/csharp/language-reference/keywords/where-generic-type-constraint>
(opened in this session; the quotes above are those pages'), this repository
(`src/Economicon.Sim/ComponentLayout.cs`, `IAction<TInput>`), and the build experiment above.
**Chosen:** (a). Goal.md asks only that an event carry no managed reference, and that is exactly what the
constraint says, at no cost and before the code runs.

### Decision: how a system declares the events it reads (T5, 2026-12-10)
**Options:**
- **(a) It does not; it orders itself after the publisher with the constraints the schedule already has.**
  A reader holds the type (from `AddEventType` or `GetEventType`) and reads a span; where it runs among the
  tick's systems is said with `SystemDeclaration.Before`/`After`, which `m1-world-schedule` already resolves
  into one order. Nothing new to declare, nothing new to validate, and a reader that names no constraint
  reads whatever ran before it, which is what design section 4.7 describes.
- **(b) The event types a system reads are part of its declaration, and the schedule orders a reader after
  every publisher of that type.** Bevy puts the type in the system's signature (`EventReader<'w, 's, E>` is a
  `SystemParam`), and what that buys there is concurrency, not order: "systems with `EventReader<T>` param can
  be executed concurrently (but not concurrently with `EventWriter<T>` systems for the same event type)", and
  its own docs warn that "If no ordering is applied between writing and reading systems, there is a risk of a
  race condition" — so the user still orders them. Deriving the order here would also be ambiguous with two
  publishers in different phases, and would quietly contradict a module's own `Before` constraint.
- **(c) Declared for an access check, as a system's stores are.** A store is checked because it is world
  state that two systems could race for; an event buffer is not state, and a reader of a type nobody
  published gets an empty span rather than a wrong answer. Flecs, which does declare the events an observer
  reacts to (`.events = { EcsOnSet }` in C, `.event(flecs::OnSet)` in C++), uses the declaration to pick
  which observers an operation invokes, not to check access, and its order among observers of one event is
  undefined.
**Sources:** <https://docs.rs/bevy_ecs/0.13.1/src/bevy_ecs/event.rs.html> and
<https://www.flecs.dev/flecs/ObserversManual.html> (both opened in this session; the quotes are those pages',
and the Bevy page was cut at about two thirds), and this repository (`SystemOrder`, `SystemStoreAccess`).
**Chosen:** (a). Also taken from the two: Bevy's buffers "will grow indefinitely if update is never called"
and an event not read in time is "dropped silently" — goal.md asks for the opposite of both, and the
per-tick capacity with its refusal is what gives it.

### Decision: how section 4.7's read order is produced without allocating (T5, 2026-12-10)
**Options:**
- **(a) Append order is the order.** The systems of a tick run one after another on one thread, so appending
  to a type's array puts the events in exactly "publishing system's run order, then sequence within that
  system"; a reader takes `ReadOnlySpan<T>` over the first `count` of them. No key is stored, nothing is
  sorted, and a system that runs before a publisher reads a span of length 0 for free. The engine's command
  step is the first system of every world, so an action's events order ahead of every module system's, which
  is what goal.md asks, with no code of its own.
- **(b) Each event carries (publishing system's order, sequence) and a read sorts by it.** The same order at
  a sort a tick, with a comparer on the tick path; the entity command buffer needs this because a tick's
  spawns and removals are recorded in no fixed order and applied together, and a sim event is read where it
  was published. T1's measurement of layout B (a sort on drain) also showed `Span.Sort` with a struct
  comparer allocating 88 B a tick.
- **(c) One queue for every type with a header chain** (T1's E2): the order comes out of the chain, measured
  slower, and a read is an enumerator over bytes rather than a span.
**Sources:** T1's record and its numbers, this repository (`EntityCommands.KeyOf` for (b) as the engine
already does it where it is needed; `World.RunSystems`, which runs a phase's systems in order on the calling
thread), and this task's tests
(`Advance_WithASystemAfterAPublisher_ReadsWhatThePublisherPublishedInPublishOrder`,
`Advance_WithTwoPublishingModulesHandedInEitherOrder_ReadsTheirEventsInOneOrder`,
`Advance_WithAnActionPublishingWhileItApplies_OrdersItsEventsAsTheEnginesCommandStep`) and its 0-byte
measurement.
**Chosen:** (a). What keeps it honest is that nothing else may publish: a publish from another thread or from
inside a chunk is refused, so append order is a run's order and not a race's.

### Decision: how many events of a type a tick may publish by default (T5, 2026-12-10)
**Options:**
- **(a) 8,192 of each type, a setting of `WorldBuilder`.** The engine is budgeted for 10,000 sim events a
  tick (goal.md, *Performance*), which T1's prototype split over two types of 5,000; 8,192 holds either of
  those with room to spare, and costs 128 KB a type at a 16-byte payload, so a world of ten event types pays
  1.3 MB and a sweep of 32 such worlds 42 MB.
- **(b) T1's prototype figure, 16,384.** Covers the budgeted 10,000 even when one type carries every one of
  them, at 256 KB a type: 2.6 MB for ten types and 82 MB for a sweep of 32, for room nothing yet uses.
- **(c) A capacity named per event type at registration.** The right answer for a world with one busy type
  and fifty quiet ones, and an argument every registration has to have an opinion about before any world is
  busy; the code-quality rule says to add it when a caller needs it.
**Sources:** goal.md's *Performance* table, T1's prototype (two publishers of 5,000), `WorldBuilder`'s
existing defaults and their reasoning (questions.md, A9), and the timing below.
**Chosen:** (a). A game or a mod whose one type carries ten thousand a tick passes its own number, and (c) is
where that goes if naming one per world stops being enough.

### The publish path's cost, and the one thing taken off it (T5, 2026-12-10)
A publish has to refuse a thread that is not the one running the system, and a chunk of a parallel call the
system's own thread is running (goal.md keeps publishing from job workers out of this child). The first form
asked `JobScheduler.RunsAChunkOnThisThread()` on every publish, as `SystemContext.Spawn` does once per spawn.
Measured on the owner's PC in Release with a throwaway program under git-ignored `tmp/t5-timing/`
(questions.md, A2: a real `World`, `ChecksStoreAccess = false`, a 16-thread scheduler, two publishers of
5,000 events and a reader after both, 300 warm-up ticks then 3,000 measured, `Stopwatch.GetTimestamp` around
`Advance`, bytes from `GC.GetAllocatedBytesForCurrentThread`; other lanes were running):

| The publish check | median us a tick | p99 | max | B/tick |
|-------------------|------------------|-----|-----|--------|
| `RunsAChunkOnThisThread()` on every publish | 356.1 / 356.3 / 359.0 | 388-585 | 436-709 | 0 |
| the thread mark only (not exact: misses a chunk on the system's own thread) | 16.6 / 16.3 | 18.5-19.1 | 23.5-29.6 | 0 |
| the thread mark, then `HoldsACallOnThisThread()` | 51.7 / 51.7 / 51.8 | 54.6-55.3 | 77.9-140.1 | 0 |
| the same world with no events | 0.2 | 0.2 | 0.2-13.6 | 0 |

So the whole chunk question cost 34 ns a publish, 340 us of a tick of ten thousand — a third of the 1 ms the
scenario is budgeted for, spent on a question the thread mark had already half answered.
`RunsAChunkOnThisThread` is "a worker thread, or a thread holding a call"; the world's publishing mark
already refuses every worker, because a worker is never the thread a system runs on, so all that is left to
ask is the second half. `JobScheduler.HoldsACallOnThisThread()` is that half, and with it the goal's whole
event load is 51.7 us a tick at 0 bytes, about 2.6 ns an event published and read. The refusal's own message
still asks the whole question, in the path that is about to throw, so a worker publishing from inside a chunk
is told it published from inside a chunk rather than from another thread.

The world marks the thread once per `Advance` rather than once per system: at 201 systems a tick, a
`Environment.CurrentManagedThreadId` read per system would be about as much as an empty tick costs in total.
The mark comes off in a `finally` around the tick, so a world whose system threw is nobody's system either.

**What a world with no event type pays.** Every world now closes its tick on the event buffers and records
the tick's total, so the engine's own loads pay for a mechanism they do not use.
`dotnet run -c Release --project src/Economicon.Cli -- bench engine --against f965c36` (the commit before
this task) on the owner's PC, five other lanes running: `16 scenarios: 16 passed, 0 failed`, every scenario
at 0 bytes. The ratios it reported: `engine:jobs-load-8-threads` 1.029 (interval 0.931 to 1.113; base median
877,300 ns, this build 902,800 ns), `engine:pack-order` 0.995 (0.832 to 1.163; 20,836,900 and 20,722,500 ns),
`engine:rng-draws` 1.013 (0.966 to 1.052; 2,131,500 and 2,158,900 ns), `engine:serialize-load` 0.995 (0.844
to 1.102; 19,700 and 19,600 ns) and `engine:schedule-load` 1.055 (1.016 to 1.131; 12,800 and 13,500 ns); the
other eleven passed with nothing to report. Every scenario's maxima went over its own budget in both builds'
runs alike while the other lanes ran, which that mode reports and does not judge.

`engine:schedule-load`'s interval does not hold 1.0, so its +700 ns a tick over 201 systems was chased: the
one call a tick that could cost that much is `Counter<long>.Add`, which goes through a listener. Measured
with the timing program above on a 201-system world of its own, recording the total every tick against
skipping the record when the tick published none (which samples the same 0, because a counter's pending value
goes back to 0 at every sample): 6.1 / 6.2 / 6.3 us a tick against 6.2 / 6.0 / 6.2, at 0 bytes both ways. The
call is not measurable, so nothing was changed for it (the performance rule: optimize only with a measurement
showing the need), and `schedule-load`'s reading is the busy machine's, as T4's `engine:field-image` reading
of 1.092 was on a change that did not touch it.

**Evidence.** `pwsh -NoProfile -File scripts/check.ps1`: `GREEN in 17.2s` (build, fast tests, guard scan).
Key tests, in `tests/Economicon.Sim.Tests`:
- The mechanism (`WorldEventTests`): `Advance_WithASystemAfterAPublisher_ReadsWhatThePublisherPublishedInPublishOrder`,
  `Advance_WithASystemBeforeAPublisher_ReadsNoneOfThatTicksEventsFromIt`,
  `Advance_AfterATickWithEvents_StartsTheNextTickWithNoneOfTheEarlierTicks`,
  `EventQueueIsEmpty_AtEveryTickBoundaryOfAWorldThatPublishes_IsTrue`,
  `Advance_WithTwoPublishingModulesHandedInEitherOrder_ReadsTheirEventsInOneOrder` (two worlds, the modules
  handed in and reversed), `Advance_WithAnActionPublishingWhileItApplies_OrdersItsEventsAsTheEnginesCommandStep`
  and `Advance_WithTicksOfKnownEvents_SamplesHowManyEachTickPublished` (3 ticks of 2 events each).
- Registration (`WorldEventRegistrationTests`): `Build_WithTwoModulesRegisteringOneEventTypeId_FailsNamingThatIdAndBothModules`,
  `Build_WithAnEventTypeNoModuleRegistered_FailsNamingTheTypeAndTheModuleThatReadsIt`,
  `Build_WithAModuleNamingAnEventTypeWithAnotherPayload_FailsNamingTheTypeAndThePayload` and
  `Build_WithAModuleNamingATypeAnotherModuleRegisters_GivesBothTheSameEventType`.
- The refusals (`WorldEventRefusalTests`): `Publish_FromAnotherThreadThanTheOneRunningTheSystem_FailsSayingSo`,
  `Publish_FromInsideAChunk_FailsSayingToPublishOnTheSystemsOwnThread` (1 thread and 8),
  `Publish_BetweenTwoTicks_...`, `Publish_AfterATickOneOfTheWorldsSystemsFailed_...`,
  `Publish_WithAContextNoWorldGaveOut_...`,
  `Publish_PastThePerTickCapacity_FailsTheTickNamingTheTypeTheSystemAndTheLimit` and
  `Build_WithANegativeEventCapacity_FailsNamingTheNumber`.
- 0 bytes: `WorldAllocationTests.Advance_PublishingAndReadingTenThousandEventsATickAfterWarmUp_AllocatesNothing`
  (10,000 events published and read a tick, 100 warm-up ticks then 100 measured — fewer ticks than the other
  measurements take, because the path runs twenty million times here and the fast tier allows a second).
- Red first, and each new behavior proven by taking it out again: with the tick never clearing its events, 5
  of the 19 failed (the next-tick, boundary, before-a-publisher, order and metric tests); with
  `PublishedThisTick` handing back the whole array instead of the published part, the same 5; with the
  publish refusal gone, exactly the 5 refusal tests; with a full buffer dropping the event instead of
  failing, exactly the capacity test; with a type nobody registered taken and a second registration allowed,
  exactly those 2; with the payload mismatch allowed, exactly that 1; and with
  `HoldsACallOnThisThread` never true, exactly the two chunk cases, which is what proves that the thread
  mark alone does not catch a chunk the system's own thread runs.

**Looked at.** `dotnet run --project src/Economicon.Cli -- diag --json --runs tmp/t5-look`: exit code 0, and
the run's `metrics.json` lists 103 series, the last three the engine's own — `engine:commands.applied`,
`engine:commands.rejected` and `engine:events.published` — the new one 0 at every tick, because the
diagnostics load publishes no event. The event path's own numbers come from the timing program above (its
read total, 24,995,000, is the sum of all 10,000 payloads of each tick, so every event published was read).
There is still no `econ` verb that publishes a sim event (goal.md, *Out*); T6 gives the host the tick's
outbound events, which is where a verb will read them.

**Notes for review, and the tests this task rewrote.**
- `src/Economicon.Sim/PublicAPI.Unshipped.txt`: the nine lines of `WorldEvent<T>`, the two `ModuleBuilder`
  calls, `World.EventQueueIsEmpty` and `WorldBuilder.EventCapacity`.
- Every world now registers a third engine metric series, so expectations of how many a world has changed
  with no assertion dropped: `tests/Economicon.Cli.Tests/DiagWorld.cs` names it in the one place the others
  are named (`EngineSeries`, now three, which `NamesAlreadyInUseTests`, `DiagCommandTests` and `DiagLoadTests`
  read), and the slow `CoreLoadWorldsTests.EngineMetricSeriesOfAWorld` went from 2 to 3.
- `src/Economicon.Core/Jobs/JobScheduler.cs`: `HoldsACallOnThisThread()`, added for the measurement above.

**Follow-ups noticed.**
- A world built with `EventCapacity` 0 refuses every publish with "published more than 0 events", which
  reads oddly for a world built to take none; it is the same shape as a command queue of capacity 0 and
  nothing yet builds one.
- Publishing from a job worker inside a system is out of this child (goal.md, *Out*). When a system needs it,
  the per-chunk buffer and the merge in chunk order go where the refusal is now.
- A type's capacity is the world's, not the type's (the decision record above): a world with one busy event
  type and many quiet ones pays for the busy one everywhere.
- `WorldEvents.Find` walks the world's event types by ID at registration, as `WorldStores` and
  `RegisteredCommands` walk theirs; T4's follow-up about sharing that sort-and-scan now has a third caller.

## T6 — The rejection event, outbound events, and the mod's own event (2026-12-10)

**What changed.** A rejected command now leaves a sim event beside the line it writes. The engine registers
one event type for every world, `engine:command-rejected`, before any module registers anything, and marks it
outbound; its payload (`CommandRejected`) carries the command type, player slot, target tick, sequence and
reason, the two IDs as their 64-bit keys (A16). The command step publishes one per refusal, so a pack reads it
by that ID alone in the tick the command targeted — ApplyCommands runs before every other phase, so a system
of `Update` sees the whole tick's refusals — and a system's own call of an action still gets its verdict back
and leaves no event.

A module marks an event type outbound with `ModuleBuilder.AddOutboundEventType<T>`, and the host reads that
tick's events from `WorldEvent<T>.OutboundLastTick` once `Advance` has returned. An outbound type holds two
buffers and swaps them when the tick closes (A17): the published count goes back to 0, so the sim's event
queue is still empty at every tick boundary, the host's events are not copied, and they stay put while the
next tick publishes into the other buffer — presentation reads what the sim published, never what the sim is
publishing. The engine's rejection type takes the world's command capacity rather than its event capacity
(A18), because a tick cannot refuse more commands than its queue holds, so no run of refused orders can fail
a tick on the event capacity.

`testmods/TestMod` registers its own outbound event type, `testmod:dispatched`, through the public API alone:
the dispatch action publishes one whenever crates go down a lane, whether a command or the mod's own system
ran it. A test-only module outside TestMod (`tests/Economicon.Cli.Tests/CrateWatchModule.cs`) names only that
ID and reads the mod's events in the tick they were published, and names `engine:command-rejected` the same
way to read a refused dispatch as a host does.

### Decision: how outbound events survive the tick that published them (T6, 2026-12-10)
**Options:** (a) Two buffers a type, swapped at the tick's close: 0 bytes a tick (measured, below), the host's
events untouched while the next tick runs, one extra array per outbound type. Bevy's ECS holds its events the
same way — `Events<E>` "is implemented using a variation of a double buffer strategy" and `update` "Swaps the
event buffers and clears the oldest event buffer" — but keeps them for two updates and then "they will be
dropped silently", where this engine keeps a tick's events for that tick alone and never drops one (a publish
past the capacity fails the tick, T5). (b) One buffer with the count kept for the host: no second array, and
the host's events are overwritten under it as the next tick publishes, which the frame-never-waits rule
forbids. (c) Copy the tick's events into the host's own buffer at the close: the same promise as (a), plus a
copy of up to 10,000 payloads a tick.
**Sources:** docs.rs/bevy_ecs/0.14.2/bevy_ecs/event/struct.Events.html, opened in this session (the quotes
above are that page's). `docs.rs/bevy_ecs/latest/.../struct.Events.html` is gone (404) and the `latest`
module index no longer describes buffered events at all, so the version-pinned page is the one cited. The
0-byte figure is this session's own measurement (`AdvanceAndReadTheOutboundEvents_...`, below).
**Chosen:** (a), for types a module marks outbound only. A type the sim keeps to itself pays no second array,
and the swap is two reference writes however many events the tick published.

**Evidence.** `pwsh -NoProfile -File scripts/check.ps1`: `GREEN in 20.6s` (build, fast tests, guard scan).
Key tests:
- The rejection event (`tests/Economicon.Sim.Tests/WorldRejectionEventTests.cs`):
  `Advance_WithARejectedCommand_PublishesItToASystemOfUpdateInTheTickItTargeted` (all five fields, three
  ticks, read only in the tick the command targeted),
  `Advance_WithACommandOfATypeNoModuleRegistered_PublishesTheEnginesOwnReason`,
  `Advance_WithASystemCallingAnActionThatRefusesItsInput_PublishesNoRejection` (the caller's verdict is the
  refusal and nothing was published), `Advance_AfterATickWithARejection_StartsTheNextTickWithNone` and
  `Advance_WithARejectedCommand_PublishesItBeforeEverySystemOfApplyCommands`.
- Outbound events (`WorldOutboundEventTests`):
  `Advance_WithAModulesOutboundEventType_GivesTheHostTheTicksEventsInPublishOrder`,
  `Advance_AfterATickThatPublishedNone_GivesTheHostNoneOfTheTickBeforeIt`,
  `Advance_WithAnEventTypeNoModuleMarkedOutbound_GivesTheHostNone`,
  `Advance_WithARejectedCommand_GivesTheHostTheRejection`,
  `OutboundLastTick_WhileTheNextTickPublishes_StillHoldsTheTickBeforeIt` (read from inside the next tick,
  which is the only place a test can see the host's buffer mid-tick),
  `Advance_WithAHostThatReadsTheOutboundEvents_LeavesTheTrailOfOneThatIgnoresThem` (every trail entry of two
  worlds, one host reading each tick's events and one never looking) and
  `EventQueueIsEmpty_WithTheLastTicksOutboundEventsStillReadable_IsTrue`.
- Registration (`WorldEventRegistrationTests`):
  `Build_WithAModuleRegisteringTheEnginesRejectionType_FailsNamingThatIdAndBothModules` — a pack cannot take
  the engine's type over and decide what every refusal of the world looks like.
- The mod (`tests/Economicon.Cli.Tests/DispatchTests.cs`):
  `World_GivenTheModsCommand_PublishesTheModsEventToAnotherPackInTheSameTick` (the watching pack's whole
  sequence over two ticks: the command's dispatch at the tick it targeted, then the mod's own system's),
  `World_AfterATickOfTheModsDispatches_GivesTheHostThatTicksEvents` and
  `World_GivenTheModsCommandOverItsLimit_GivesTheHostARejectionCarryingTheModsOwnReason` (the mod's
  `testmod:lane-full` key, and two runs giving the same event).
- 0 bytes: `WorldAllocationTests.AdvanceAndReadTheOutboundEvents_WithEveryTicksCommandsRejectedAfterWarmUp_AllocateNothing`
  — 1,000 ticks, each rejecting 16 commands and publishing 8 signals of an outbound type, with the host
  reading both after every Advance: 0 bytes, 181 ms on its own. (The existing
  `Advance_WithEveryTicksCommandsRejectedAfterWarmUp_AllocatesNothing` runs 10,000 such ticks and stays at
  0 bytes with the publish added, 359 ms.) Three gate runs in a row reported fast tests over a second — a
  different handful each time, mostly render and file-scanning tests this change does not touch — while the PC
  ran a game, a 4 GB Java process and a QEMU VM; measured alone, every allocation test of the fixture is
  13–359 ms and the whole fixture 1 s. The new test was cut from 10,000 ticks to 1,000 so that it has room to
  spare on a busy machine.
- Red first, and each new behavior proven by taking it out again: with the publish gone from the command step,
  exactly the 5 tests that read a rejection failed (the 6th, which asserts a system's own call publishes
  none, passed, as it must); with the engine's type not marked outbound, exactly
  `Advance_WithARejectedCommand_GivesTheHostTheRejection`; with one buffer for both (the host handed the array
  the next tick publishes into), exactly `OutboundLastTick_WhileTheNextTickPublishes_StillHoldsTheTickBeforeIt`,
  which is what proves the second buffer earns its memory.

**Looked at.** A host program of its own (git-ignored `tmp/t6-host`), a world of TestMod plus a pack that
names the mod's event type and the engine's rejection type by ID and nothing else, given one dispatch the mod
accepts at tick 0 and one over the lane's limit at tick 1:

```
tick 0: eventQueueIsEmpty=True
  dispatched lane 1 crates 3
  dispatched lane 0 crates 1
tick 1: eventQueueIsEmpty=True
  dispatched lane 0 crates 1
  rejected 'testmod:dispatch' slot 0 tick 1 sequence 0: testmod:lane-full
```

That is goal.md item 3 end to end: the host takes each tick's outbound events in the order the tick's systems
read them, the refused dispatch sends no crates and hands over the mod's own reason, and the sim's event queue
is empty at both boundaries. `dotnet run --project src/Economicon.Cli -- diag --json --runs tmp/t6-look`: exit
code 0, and the run's `metrics.json` still lists 103 series with the same three engine ones — this change adds
no series, because a rejection event is counted in `engine:events.published` with every other sim event. There
is still no `econ` verb that submits a command (goal.md, *Out*), so the host program is where this path is
looked at.

**Notes for review, and the reasons for them.**
- `src/Economicon.Sim/PublicAPI.Unshipped.txt`: the 22 lines of `CommandRejected` (a public record struct
  brings its own equality, deconstruction and `ToString`), `ModuleBuilder.AddOutboundEventType`,
  `WorldEvent<T>.OutboundLastTick` and `CommandRejections.EventType`.
- No test was removed, renamed or skipped by this task, and no analyzer setting or package changed.

**Follow-ups noticed.**
- `engine:command-rejected` takes 2 × 4,096 × 40 bytes (328 KB) a world at the default command capacity, even
  in a world whose host never submits a command. A host that wants it smaller passes a smaller
  `CommandCapacity` today; sizing the buffers by the commands a tick may apply, rather than by the whole
  queue, is where this goes if a sweep of many worlds ever feels it.
- The capacity message a publish past the limit throws names `WorldBuilder.EventCapacity`, which is not what
  the engine's own type is sized by (A18). The case is unreachable for that type by construction, so the text
  was left alone rather than made conditional.
- A host cannot ask a world which of its event types are outbound: it reads the types its own modules hold.
  Presentation taking them generically is M5 (goal.md, *Out*), and that is where the question belongs.
- `WorldEvent<T>.OutboundLastTick` is empty for a type nobody marked outbound rather than refusing the read.
  The module that registered the type knows which it is; a world-level list (above) would make the refusal
  worth having.

## T7 — Tunables in an engine store, changed only by the set-tunable command (2026-12-10)

**What changed.** A module registers a tunable through `ModuleBuilder.AddTunable<T>(id, minimum, maximum,
default)` with `T` of `long` or `Fixed64`, and hands the `Tunable<T>` it gets back to the systems that read
it. The values of a world live in one engine table store, `engine:tunables`, one row per tunable in ordinal
ID order, one column of `long` (a `Fixed64` tunable's row is its `Fixed64.Raw`). A system reads a value under
a declared read of that store; nothing else in a world may write it, so a system or an action of a module
that declares the write fails the load naming it. The one thing that changes a value is a command of the
engine's own type, `engine:set-tunable`, whose payload (`SetTunable`) carries the tunable's 64-bit ID key,
the value's type and the value's bits; the engine's set-tunable action validates it where every action's
validation runs, and refuses an unknown key, a value of the other type and a value outside the range with a
reason of its own. A host reads every tunable off the world with `World.TunableCount` and
`World.GetTunable(i)`.

`testmods/TestMod` registers `testmod:crates-a-tick` through the public API alone, how many crates its own
system sends down its lane each tick, with the range (0 to 3) and the default (1) it names in its own code.

### Decision: the tunables store's row order and layout (T7, 2026-12-10)
**Options:**
(a) One row per tunable in ordinal ID order, one column of `long`, a `Fixed64` tunable's row holding its
`Fixed64.Raw`. The row a tunable has follows from its ID alone, so two worlds of the same packs hold the same
row and hash the same whatever order their hosts handed the modules in, and adding or removing a pack moves
only the rows its own IDs sort among. 8 bytes a tunable.
(b) Rows in registration order. `ModuleOrder` is already deterministic (dependency order, ties by module
ID), so this is stable for one fixed set of modules — but a pack added or removed shifts the rows of every
tunable that registered after it, which moves the hash of tunables nothing touched and makes a value a save
carries mean another tunable when the pack list changes. Measured: with module `a:tunables` registering
`b:rate` and `b:share` and module `z:claims` registering `a:share`, registration order is `b:rate, b:share,
a:share` and ID order is `a:share, b:rate, b:share` — the two differ, which is what
`GetTunable_OfTunablesTwoModulesRegistered_ListsThemInTheirOwnIdOrder` holds the engine to.
(c) One column per value type, each as long as the row count, a tunable using the column of its type. No bit
cast to read a value, but 16 bytes a tunable with half of each column always zero, and those zeros in the
store's hash and in every snapshot.
**Sources:** Quake III's cvars are the closest prior art and settle neither question: they are held in a
chained hash table keyed by name (`static cvar_t* hashTable[FILE_HASH_SIZE]`, `Cvar_FindVar` walking
`var->hashNext` and comparing with `Q_stricmp`) over a fixed `cvar_t cvar_indexes[MAX_CVARS]`, they are
untyped (a string with a `float` and an `int` read off it) and they declare no minimum or maximum at all —
there is no `Cvar_CheckRange` in that tree, and `Cvar_ValidateString` only rejects `\`, `"` and `;`
(raw.githubusercontent.com/id-Software/Quake-III-Arena/master/code/qcommon/cvar.c and
.../qcommon/qcommon.h, both opened in this session). A hash table is not available here in any case: this
engine's state may not be produced by iterating one (the determinism rule), and the values have to be a store
so they are hashed in the trail. The engine's own precedent is (a): `WorldStores.Of` sorts a world's stores
by ordinal ID "whatever order the modules registered them in", and `EntityTables` orders its tables by their
components' IDs. The allocation measurement is this session's own:
`AdvanceWithASetTunableCommandEveryTickAfterWarmUp_AllocatesNothing` — 10,000 ticks, 16 sets a tick, the
queue full: **0 bytes**, 144 ms. Reading a row is a span index and writing one is a span write, so (a) and
(c) both allocate nothing; the difference between them is the 8 bytes and the zeros in the hash.
**Chosen:** (a). It is the only one of the three whose rows do not move when the pack list changes, which is
what saves, snapshots and replays need of it, it is what every other ordered thing in this engine already
does, and it is the smallest of the three. The cost is one `Unsafe.BitCast` on each read and write of a
`Fixed64` tunable, which is free: both types are 8 bytes and the cast is a reinterpretation.

### Decision: how the set-tunable payload names its tunable and carries its value's type (T7, 2026-12-10)
**Options:**
(a) The 64-bit key of the tunable's ID (`NamespacedId.Key`: FNV-1a then Moremur, the same number in every
process and on every machine), the value's type as one byte, and the value's 8 bytes: 17 bytes, found on the
tick path by `Array.BinarySearch` over a sorted `ulong[]`. Measured: **0 bytes** over 10,000 ticks of 16 sets
(the allocation test above).
(b) The ID's text in the payload, read back into a `NamespacedId`. Measured in this session:
reading `"b:rate"` back out of its bytes and into a `NamespacedId` allocates **960,000 bytes over 10,000
reads — 96 bytes a command** (the string, its pack and its name), against **0** for the key. At the 1,000
commands a tick the engine is budgeted for that is 96 KB a tick of garbage, which the zero-allocation rule
forbids outright.
(c) A dense index assigned at the world's load. One byte or two and no search, but goal.md rules it out
(*Decisions already made*: "A payload names a tunable or type by its stable ID, never by a dense index (dense
IDs differ between module orders, and saves remap them)").
**Sources:** Space Engineers' modding API documents exactly this trade-off for its hashed string IDs:
`MyStringHash` "Generates string hashes deterministically and crashes on collisions", "Can be safely used in
network but never serialize to disk!", and its remarks say "IDs are computed as hash from string so there is
a risk of collisions. Use only when MyStringId is not sufficient (eg. sending over network)" and, on why it
crashes early, "This way we know about any collision early and not from rare and random crash reports"
(keensoftwarehouse.github.io/SpaceEngineersModAPI/api/VRage.Utils.MyStringHash.html, opened in this session).
The 96-bytes-a-command figure is this session's own measurement, run with `Allocation.Measure` and then
deleted. T6 already settled on the same key for the rejection event's command type and reason (A16).
**Chosen:** (a), with the collision check that source argues for: `WorldTunables.Build` refuses at the load
two tunables of a world whose IDs share a 64-bit key, naming both and asking for one to be renamed. Two IDs
with one key would be one tunable to every command and every replay, and 64 bits over the handful of
tunables a world has makes it vanishingly unlikely — but a desync nobody can place is the worst failure this
engine has, and the check is a comparison of neighbours in an array that is already sorted. Like the
big-endian refusal in `WorldBuilder`, no test can reach it: the keys come from the IDs, so a test cannot
fabricate a collision. The type byte earns its place because both types are 8 bytes: without it a value
meant as a rate would apply as a count, and `SetTunable.TryRead` refuses a byte that is neither type at all
(that is an unreadable payload, not a wrong type).

### Decision: a world whose packs registered no tunable has no tunables store (T7, 2026-12-10)
**Options:**
(a) The store only in a world that has at least one tunable. A world pays for the feature its content uses
and nothing more, its hash trail is as wide as its content, and the engine's set-tunable command type is
still registered in every world (so a module cannot claim that ID) but declares the write only where there
is a store to write; in a world with no tunables every set is refused for `engine:no-such-tunable`.
`World.GetStore(Tunables.Store)` then throws on such a world, which is what it already does for every store
a world's packs did not bring.
(b) The store in every world, 0 rows when no pack registered a tunable, as every world holds its own store of
its entity IDs. One more store in the trail of every world, whose hash is a constant that says nothing.
Measured: it widened the hash trail of every world in the repo, breaking **35 existing expectations** across
`Economicon.Sim.Tests` and `Economicon.Cli.Tests`, several of them recorded cross-machine state hashes
(`NoEntities.FinalStateHashOfAWorldWithNoOtherStore`, `EntityLoadTests.HashOfTheChurnedWorld`,
`EngineTrail`'s fold) that would have had to be re-recorded.
**Sources:** no external source; the measurement above is this session's own (the gate run that followed the
first implementation).
**Chosen:** (a). A tunable is content, like a ledger or a component, and a world holds a store for the
content its packs brought: the entity ID store is different because it is the world's own bookkeeping and
means something in every world. The 35 re-recorded expectations are evidence of the cost, not the reason — had
(b) been the better shape it would have been worth them, as it was when `m1-entities` added the entity ID
store to every world.

**Evidence.** `pwsh -NoProfile -File scripts/check.ps1`: `GREEN in 32.4s` (build, fast tests, guard scan).
Key tests:
- Registration and the store (`tests/Economicon.Sim.Tests/WorldTunableTests.cs`):
  `GetTunable_OfAWorldsTunables_ListsEachWithItsIdTypeRangeAndCurrentValue`,
  `GetTunable_OfTunablesTwoModulesRegistered_ListsThemInTheirOwnIdOrder` (the row order, against
  registration order), `Build_WithTheModulesHandedInEitherOrder_HashesTheTunablesStoreTheSame`,
  `Value_OfATunableNoCommandHasSet_IsTheDefaultItsModuleNamed`,
  `Build_WithADefaultOutsideItsRange_FailsNamingTheTunable`,
  `Build_WithATunableOfATypeNoStoreHolds_FailsNamingTheTunableAndTheType`,
  `Build_WithTwoModulesRegisteringOneTunableId_FailsNamingItAndBothModules`,
  `Build_WithASystemDeclaringAWriteToTheTunablesStore_FailsNamingTheSystem`,
  `Build_WithAnActionDeclaringAWriteToTheTunablesStore_FailsNamingTheAction` and
  `Value_ReadByASystemThatDidNotDeclareTheTunablesStore_IsRefused`.
- The command (`WorldSetTunableTests`): `Advance_WithASetTunableCommand_IsWhatTheSystemsOfTheTargetTickRead`,
  `Advance_WithASetOfAFixed64Tunable_IsWhatTheWorldReadsBack`,
  `Advance_WithASetTunableCommand_MovesTheTunablesStoresHashAndNoOthers` (the only store whose hash differs
  from a twin world that was given no command is `engine:tunables`),
  `Advance_WithASetTheEngineRefuses_ChangesNothingAndCarriesTheEnginesOwnReason` (five cases: an unknown
  key, a `Fixed64` value for a whole tunable, over the maximum, under the minimum, and no type at all),
  `Advance_WithASetWhoseBytesAreNotOne_RejectsItForTheEnginesUnreadablePayload`,
  `Advance_WithTwoSetsOfOneTunableInOneTick_LeavesTheLaterOneInApplyOrder` (both submission orders) and
  `Build_WithAModuleRegisteringTheEnginesSetTunableType_FailsNamingThatIdAndBothModules`.
- The mod (`tests/Economicon.Cli.Tests/DispatchTests.cs`):
  `World_GivenASetOfTheModsTunable_ChangesWhatItsOwnSystemSendsInTheTargetTick`,
  `GetTunable_OfAWorldOfTheMod_ListsTheModsTunableWithItsRangeAndValue` and
  `World_GivenASetOfTheModsTunableOutsideItsRange_ChangesNothingAndReportsTheEnginesReason`.
- 0 bytes: `WorldAllocationTests.AdvanceWithASetTunableCommandEveryTickAfterWarmUp_AllocatesNothing` —
  10,000 ticks, 16 sets a tick with the queue full: 0 bytes, 144 ms.
- Red first, and each new behavior proven by taking it out again. The first implementation kept the rows in
  registration order with no defaults written and no load refusals: exactly the 6 tests that read the row
  order, the defaults and the two refusals failed, each on its own assertion (`Expected: a:share But was:
  b:rate`; `Value = 2` against `Value = 0`; `Expected: <WorldLoadException> But was: null`). With the type
  and range checks taken out of `WorldTunables.VerdictOn`, exactly the 4 refusal cases that depend on them
  failed and the unknown-key case still passed. With the apply made a no-op, exactly the 5 tests that read a
  value back failed. With the mod's system capped at one crate a tick, exactly
  `World_GivenASetOfTheModsTunable_ChangesWhatItsOwnSystemSendsInTheTargetTick` failed.
- The static-state guard caught a real one: passing `SetTunable.TryRead` as a `CommandPayloadReader<>` made
  Roslyn cache the delegate in a static field of `Economicon.Sim` (`<0>__TryRead`), which
  `SimStaticStateTests.EconomiconSim_HoldsNoStaticStateAWorldCouldReachOrChange` failed on. The engine's own
  command type (`SetTunableCommandType`) now reads its payload itself and takes no delegate. A mod is free to
  use the delegate seam: TestMod does, and its assembly is its own.

**The greps item 5 and item 9 ask for.**

```
$ git grep -n -i -E 'testmod' -- src/
(no match)
$ git grep -n -E 'pragma warning|SuppressMessage|UnconditionalSuppressMessage' -- src/Economicon.Sim testmods/TestMod
(no match)
```

Both `src/Economicon.Sim/Economicon.Sim.csproj` and `testmods/TestMod/TestMod.csproj` set
`<EconomiconSimTier>L</EconomiconSimTier>`, so both build under the six determinism analyzers, and neither
holds a suppression of any kind.

**The sibling repo's full gate.** In `../tradegame-game`, built against this worktree
(`$env:EngineRoot` set to it, confirmed by `dotnet msbuild src/Game/Game.csproj -getProperty:EngineRoot`
printing this worktree's path):

```
[ok  ] build             8.7s
[ok  ] tests (all)       2.6s
[ok  ] guard scan        0.2s
GREEN in 11.6s
```

`git -C ../tradegame-game status --porcelain` is empty: no file of that repo changed. That repo references
`Economicon.Core` only, so what its gate proves of this task is that the shared build and quality settings
and `Economicon.Core`'s declared API still hold for a game repo.

**Looked at.** A host program of its own (git-ignored `tmp/t7-host`), a world of TestMod alone, given a set
of the mod's tunable for tick 1 that its range allows and one for tick 2 that it does not:

```
tunables as the mod registered them:
  testmod:crates-a-tick type Whole range 0..3 value 1
tick 0: the mod's lane went 0 -> 1 crates; tunables store hash unchanged
tick 1: the mod's lane went 1 -> 4 crates; tunables store hash moved
tick 2: the mod's lane went 4 -> 7 crates; tunables store hash unchanged
tunables after three ticks:
  testmod:crates-a-tick type Whole range 0..3 value 3
{"world":1,"tick":2,"system":"engine:apply-commands","entity":"","level":"info",
 "category":"engine:commands","message":"Rejected command 'engine:set-tunable' from player slot 0 with
 sequence 0: engine:tunable-out-of-range"}
```

That is goal.md item 4 end to end: the mod's tunable is on the world with the type, range and value a host or
an agent reads; the set applies in the tick it targets, before the mod's own system runs in `Update`, and
moves that store's hash and nothing else; the set outside the mod's range changes nothing and leaves one line
naming the engine's reason, with the tick and the step that refused it.
`dotnet run --project src/Economicon.Cli -- diag --json --runs tmp/t7-look`: exit code 0, and the run's
`metrics.json` still lists 103 series with the same three engine ones. This task adds no metric series:
tunables are state, read off the store and off `World.GetTunable`, not a per-tick count. There is still no
`econ` verb that submits a command or lists tunables (goal.md, *Out*: queries of tunables are
`m2-queries-watches`), so the host program is where this path is looked at.

**Notes for review, and the reasons for them.**
- `src/Economicon.Sim/PublicAPI.Unshipped.txt`: 61 appended lines — `Tunables` and its six IDs,
  `TunableValueType`, `Tunable<T>`, `TunableSetting`, `SetTunable` (two public record structs bring their own
  equality, deconstruction and `ToString`), `ModuleBuilder.AddTunable<T>`, `World.TunableCount` and
  `World.GetTunable`.
- No test was removed, renamed or skipped by this task, and no analyzer setting or package changed.

**Follow-ups noticed.**
- `SetTunable.Of(id, 5)` does not compile: the `long` and `Fixed64` overloads are both one conversion away
  from an `int` literal. `Of(id, 5L)` and `Of(id, Fixed64.One)` are unambiguous, and the error names both
  overloads, so a module author is told what to write — but a single generic `Of<T>` would read better once
  T8 puts the payload on the binary format.
- `World.GetTunable` lists a `Fixed64` tunable's range and value as `Fixed64.Raw` numbers, because one
  non-generic read has to give both types in one shape. A reader turns them back with `Fixed64.FromRaw`.
  Whatever `m2-queries-watches` exposes should format them as the type says.
- The tunables store takes 8 bytes a tunable and nothing else; a world with hundreds of tunables still hashes
  the whole column every hash tick. If that ever shows up, `TableStore`'s own written-since-its-last-hash
  flag is what already keeps it off the hash of a tick nothing set.
- Nothing in the engine reads a tunable itself yet: the engine's own numbers (the queue capacities, the event
  capacity, the payload limit) are still constructor arguments of `WorldBuilder`, as the epic's *Moddability*
  says they should be until M3 moves them into content. Making them tunables would mean a value that changes
  mid-run, which those capacities cannot.

## 2026-12-10 — T8: command payloads through the binary format

`origin/main` merged first (`m2-binary-format` is there, with `m1-jobs` and `m3-defs-binding`): the fast
check was green on the merge before any change of this task.

**What changed.** Every command payload is now written and read by the engine's one binary format, and a host
that holds the action's input can submit without bytes of its own.

- **The seam T2 left.** `CommandPayloadReader<TInput>` was
  `delegate bool (ReadOnlySpan<byte> payload, out TInput input)` — each command type's own hand-written
  reader, which checked a length and pulled members out with `BinaryPrimitives`. It is now
  `delegate TInput (ref ByteReader reader)`, the shape `[ByteFormat]` generates into a marked struct, so a
  module registers its struct's generated `Read` itself. `CommandType<TInput>` calls it inside one `try`,
  follows it with `ByteReader.ExpectEnd()` and turns `ByteFormatException` into the rejection for
  `engine:unreadable-payload`. That `catch` is the only one in the file and the only place payload bytes
  become a value (decision A22).
- **A typed submit.** `World.Submit<TInput>(type, playerSlot, targetTick, sequence, in input, write)` takes
  the struct's generated `Write` as a `CommandPayloadWriter<TInput>`, writes into one `ByteWriter` the world
  keeps (limit: the world's per-command payload byte limit) and hands those bytes to the queue, which copies
  them as it copies any (decision A23). The untyped `Submit(in Command)` is unchanged: sessions, command
  logs, saves and peers still hand bytes in.
- **Every command type built before this task is on that format.** `SetTunable` (the engine's), `Posting` and
  the new `NamedPosting` (the test modules'), and `Dispatch` (TestMod's) — `Dispatch` and `Posting` through
  generated code, `SetTunable` and `NamedPosting` through the format's own calls, because the generator takes
  only the kinds with a fixed size and those two hold an enum and an ID's text. `SetTunable.TryRead`,
  `SetTunable.ToBytes`, `Posting.TryRead`, `Posting.ToBytes`, `Dispatch.TryRead` and `Dispatch.ToBytes` are
  gone.
- **`SetTunableCommandType` is gone too.** It existed because passing `SetTunable.TryRead` as a delegate made
  Roslyn cache it in a static field of `Economicon.Sim` (T7's note). `WorldTunables.ReadSet`, an instance
  method of the world's tunables, carries the same call with no static to cache, so the engine's command type
  is now a `CommandType<SetTunable>` like any other and the class and its file went away.
  `SimStaticStateTests.EconomiconSim_HoldsNoStaticStateAWorldCouldReachOrChange` still passes.
- **`World.cs` was split.** Adding the overload took it to 437 lines, over the guard's 400. The command
  surface (`QueuedCommandCount`, `GetQueuedCommand`, both `Submit`s) moved to `World.Commands.cs` as a
  partial; `World.cs` is 336 lines.
- **Two test actions now check their input.** The fuzz test found that `PostingAction` and
  `EmptyRowPostingAction` reached `ledger[input.Row]` for whatever row the payload held: with fuzzed bytes
  that is an index out of range, which would fail the tick. Both now reject a row the ledger does not have
  for `a:no-such-row`. Nothing in the engine changed for it — an action validating its own input is what the
  design asks of every action.
- **`Posting` gained a flag** (`bool Negated`, default false), which the action honours by subtracting
  instead of adding. It is what makes "a value no writer produces" provable through the *generated* reader:
  the format refuses a bool byte that is neither 0 nor 1, and no other member of any payload here has a byte
  form that can be wrong.

**Evidence.** `pwsh -NoProfile -File scripts/check.ps1`: `GREEN in 18.7s` (build, fast tests, guard scan).
Key tests:
- The four refusals, one test each (`tests/Economicon.Sim.Tests/CommandPayloadTests.cs`):
  `Advance_WithAPayloadCutShortOfItsLastByte_RejectsItAndChangesNothing`,
  `Advance_WithAPayloadThatHasAByteAfterTheValue_RejectsItAndChangesNothing` (what `ExpectEnd` adds),
  `Advance_WithAPayloadWhoseFlagByteIsNeitherZeroNorOne_RejectsItAndChangesNothing` (an out-of-range value
  through the generated reader) and `Advance_WithAPayloadWhoseAccountIsNotAnId_RejectsItAndChangesNothing`
  (the ID rule). Beside them: `Advance_WithAPayloadWhoseAccountIsCutShortOfItsText_RejectsItAndChangesNothing`,
  `Advance_WithANamedPostingOfTheAccountTheModuleKeeps_PostsItsAmount` (the ID reaches the action whole),
  `Advance_WithANamedPostingOfAnotherAccount_RejectsItForTheActionsOwnReason` (the action's own reason, not
  unreadable bytes) and `Advance_WithANegatedPosting_TakesTheAmountOutOfTheRow`.
  In `WorldSetTunableTests`: `Advance_WithASetWhoseTypeByteNamesNoType_RejectsItForTheEnginesUnreadablePayload`.
- The typed submit (`WorldCommandRefusalTests`):
  `Submit_WithATypedPayloadOverTheLimitOfOneCommand_IsRefusedNamingTheLimit`. The two refusals whose
  messages quote a payload's size now derive it from `Posting.ByteCount` (12 bytes to 13, the flag), so they
  cannot drift again.
- The mod (`tests/Economicon.Cli.Tests/DispatchTests.cs`):
  `World_GivenBytesThatAreNotOneOfTheModsDispatches_ChangesNothingAndReportsTheEnginesReason`, two cases (cut
  short, a byte after it) — the mod's own marked struct refusing bad bytes through the public API alone, with
  no check written in the mod.
- The fuzz run (`tests/Economicon.Sim.Tests/CommandPayloadFuzzTests.cs`): a case submits one command of each
  of the world's five command types (`a:post`, `a:post-to-an-empty-row`, `a:post-to-an-account`, `b:emit`,
  `engine:set-tunable`) with the same payload bytes to two worlds built alike, advances both and refuses the
  case if more were rejected than submitted, if the tick left a command queued, if the two worlds rejected
  different commands, or if they reached different state. Inputs: one in four bytes of no meaning, the rest a
  whole payload of one of the six shapes with a bit flipped, its end cut off, bytes added, bytes lost, or
  nothing. 200 cases in the fast tier (1,000 commands, 112 applied), 50,000 in the slow one (250,000
  commands, 25,218 applied). Fast tier 0.2 s, slow tier 1.0 s.
- 0 bytes: `SubmitTypedAndAdvance_WithTheCommandQueueFilledToCapacityAfterWarmUp_AllocateNothing` (10,000
  ticks, 16 typed submits a tick with the queue full: 0 bytes) and
  `AdvanceWithASetTunableCommandEveryTickAfterWarmUp_AllocatesNothing`, now a case each for the typed and the
  bytes submit. The three that were already there (the bytes submit, a system calling an action beside the
  commands, every command rejected) still read 0.
- Red first, and each new mechanism proven by taking it out again. With `reader.ExpectEnd()` removed, exactly
  `Advance_WithAPayloadThatHasAByteAfterTheValue_RejectsItAndChangesNothing` failed. With `SetTunable.Read`'s
  type-byte check removed, exactly `Advance_WithASetWhoseTypeByteNamesNoType_...` failed (the existing
  `TunableValueType.None` case still passed: a byte naming a declared value is a set of the wrong type, not
  unreadable bytes). With the `catch (ByteFormatException)` narrowed so it does not fire, exactly the 9 tests
  that submit bytes no reader accepts failed, and nothing else.

**What a refused payload costs.** The format refuses by throwing, so the rejection path for bad bytes
allocates one exception. Measured on the owner's PC with `Allocation.Measure` (1,000 commands each, a world
of TestMod alone, git-ignored `tmp/t8-host`):

| payload | bytes a command |
|---------|-----------------|
| whole | 0 |
| cut short | 1,304 |
| bytes of no meaning | 1,288 |

Bounded, and the same whatever the bytes claim, which is what the goal's "unbounded allocation" was about
(decision A24). The budget that must hold at exactly 0 is a tick of valid commands with a tenth refused by an
action's validation, which is what the allocation tests measure and what `engine:command-load` (T10) submits.

**The greps item 6 asks for.** No decoding of payload bytes remains outside the format:

```
$ git grep -n -E "BinaryPrimitives|BitConverter\.(To|Try)|MemoryMarshal\.(Read|Cast)" -- "*Posting*" \
    "*Dispatch*" "*SetTunable*" "*CommandType*" "*CommandQueue*" "*Command.cs" "*CommandStep*"
(no match, exit 1)
$ git grep -n "ReadOnlySpan<byte> payload" -- src testmods tests
src/Economicon.Sim/Command.cs:23:    public Command(NamespacedId type, int playerSlot, long targetTick, long sequence, ReadOnlySpan<byte> payload)
src/Economicon.Sim/CommandQueue.cs:180:    private int Keep(ReadOnlySpan<byte> payload)
src/Economicon.Sim/CommandType.cs:22:    internal abstract ActionVerdict Apply(in SystemContext context, ReadOnlySpan<byte> payload);
src/Economicon.Sim/CommandType{TInput}.cs:20:    internal override ActionVerdict Apply(in SystemContext context, ReadOnlySpan<byte> payload) =>
src/Economicon.Sim/CommandType{TInput}.cs:28:    private bool TryRead(ReadOnlySpan<byte> payload, out TInput input)
```

`Command` carries the bytes, `CommandQueue.Keep` copies them, and `CommandType<TInput>.TryRead` is the one
place they become a value — through `ByteReader` and nothing else. The `BinaryPrimitives` and
`MemoryMarshal` calls left in `Economicon.Sim` are the byte forms of the *stores* (`TableStore`,
`Component`, `EntityIdStore`, `HashTrail`), which this goal does not touch.

**Looked at.** A host program of its own (git-ignored `tmp/t8-host`), a world of TestMod alone: one typed
submit of the mod's own struct for tick 1, then for tick 2 the same dispatch as whole bytes and four payloads
a peer could send.

```
tick 2 sequence 0: whole (12 bytes 000000000300000000000000)
tick 2 sequence 1: cut short (11 bytes 0000000003000000000000)
tick 2 sequence 2: a byte added (13 bytes 00000000030000000000000000)
tick 2 sequence 3: bytes of no meaning (3 bytes 090909)
tick 2 sequence 4: a type no module registered (12 bytes 000000000300000000000000)

tick 0: the mod's lane went 0 -> 1 crates
tick 1: the mod's lane went 1 -> 4 crates
tick 2: the mod's lane went 4 -> 8 crates
{"world":1,"tick":2,"system":"engine:apply-commands",...,"message":"Rejected command 'testmod:dispatch' from
 player slot 0 with sequence 1: engine:unreadable-payload"}
{"world":1,"tick":2,"system":"engine:apply-commands",...,"message":"Rejected command 'testmod:dispatch' from
 player slot 0 with sequence 2: engine:unreadable-payload"}
{"world":1,"tick":2,"system":"engine:apply-commands",...,"message":"Rejected command 'testmod:dispatch' from
 player slot 0 with sequence 3: engine:unreadable-payload"}
{"world":1,"tick":2,"system":"engine:apply-commands",...,"message":"Rejected command 'testmod:nobodys' from
 player slot 0 with sequence 4: engine:no-such-command-type"}
```

That is goal.md item 6 end to end: the typed submit applies in the tick it targets; each of the three
payloads the format refuses leaves one line naming the tick, the step and `engine:unreadable-payload` and
changes nothing; an unknown type keeps its own reason; no tick failed.
`dotnet run --project src/Economicon.Cli -- diag --json --runs tmp/t8-look`: exit code 0. There is still no
`econ` verb that submits a command (goal.md, *Out*), so the host program is where this path is looked at.

**Notes for review, and the reasons for them.**
- `src/Economicon.Sim/PublicAPI.Unshipped.txt`: three lines gone (`CommandPayloadReader.Invoke`'s old shape,
  `SetTunable.TryRead`, `SetTunable.ToBytes`) and six added (`CommandPayloadWriter` and its `Invoke`, the
  reader's new `Invoke`, `SetTunable.Write`, `SetTunable.Read`, `World.Submit<TInput>`).
- `tests/Economicon.Sim.Tests/Economicon.Sim.Tests.csproj`: a `PackageReference` to CsCheck, the fuzz tool
  design section 11 already lists and `quality/Packages.props` already versions, for the apply-path fuzz run.
- No test was removed or skipped. Two were renamed or rewritten because this task changed what they assert:
  the two payload-size refusals in `WorldCommandRefusalTests` now derive their numbers from
  `Posting.ByteCount` rather than quoting 12.

**Follow-ups noticed.**
- A `NamespacedId` in a payload reads as text and so allocates (`NamedPosting` measures it by being the one
  payload that does it). Nothing on a hot path names anything that way — `SetTunable` carries a key — but
  nothing stops a mod from doing it either. If `m2-play-sessions` or `m2-control-api` wants an ID in a
  payload on the tick path, the pattern to offer is the one `SetTunable` uses: an ID's key, resolved by the
  host before it submits.
- `SetTunable.Of(id, 5)` still does not compile (T7's follow-up): the `long` and `Fixed64` overloads are both
  one conversion from an `int` literal. The format does not change that.
- A payload the format refuses costs about a kilobyte (above). If a hostile peer ever has to be cheap to
  refuse, that is `m2-multi-peer-checks`' concern and would need a reading mode of the format that answers
  instead of throwing.
- `ByteWriter` grows its buffer to what it is written, so the world's payload writer settles at the largest
  payload a host has submitted and never shrinks. With the per-command limit as its ceiling that is bounded
  by a number the host chose.

**One red gate run, re-measured.** A gate run while other lanes built failed
`ClearAndReadFrame_FrameAfterFrame_AllocatesNothing` on the fast tier's one-second wall clock (its build step
took 40.8 s against 11.6 s on a quiet PC). That test came in with the merge of `main` from
`m4-render-core`, is a software-GPU test in `Economicon.Render.Tests` (which references only
`Economicon.Render` and `Economicon.Testing`, nothing this task touches), and `main` already records the same
rule tripping under load. Re-measured once the PC was quieter: 30, 34 and 28 ms over three runs, and
`check.ps1` `GREEN in 25.4s`. Judged as the workflow doc says — a miss under load is re-measured before it
counts.

## 2026-12-10 — T9: entities in commands and events, the not-alive rejection, actions that spawn and remove

`origin/main` was already merged (T8's merge brought `m1-entities`, `m1-jobs`, `m2-binary-format` and
`m3-defs-binding`); `git rev-list --left-right --count origin/main...HEAD` was `0 31` at the start and the
fast check was green before any change.

**What changed.**
- **A command type can say which entity it acts on.** `ModuleBuilder.AddCommandType` takes one more,
  optional, argument: `CommandEntityTarget<TInput>? target`, a `delegate EntityId (in TInput input)` that
  points at the entity ID inside the type's own input (a module hands in
  `static (in Carting input) => input.Cart`). `CommandType<TInput>.Apply` reads the payload, and for a type
  that has a target asks `EntityIdAllocator.IsAlive`: an entity that is not alive is rejected for
  `engine:no-such-entity` before the action's validation runs, so nothing reaches the entity by its ID.
  The decision and the two rejected alternatives are in questions.md, A25.
- **`CommandRejections.NoSuchEntity`** (`engine:no-such-entity`) is the engine's reason for it, read into an
  ID once per world in `RegisteredCommands` as the other two are, so a rejection on the tick path builds no
  text. `CommandType<TInput>` now keeps the two engine verdicts ready-made rather than the reason IDs.
- **The world's allocator is made before its modules register.** `WorldBuilder.Build` moved
  `new EntityIdStore(new EntityIdAllocator(MaximumLiveEntityIds))` above `new RegisteredCommands(...)` and
  hands the allocator to it, because a command type is given the allocator when it is registered. Nothing
  else about the order changed: the tables are still made before the modules run and the store still joins
  `WorldStores` after them.
- **Nothing was needed for actions that spawn and remove.** `m1-entities`' command buffer takes a spawn or a
  removal from whatever system is running and refuses one recorded at or after `ApplyStructuralChanges`; the
  engine's command step runs in `ApplyCommands`, before that phase, and an action runs inside it with the
  action's own declarations granted. So an action that calls `context.Remove`/`context.Spawn` works the same
  whether a command or a system ran it, and its changes land where every other spawn and removal of the tick
  does. The two tests below hold that; no engine file changed for it.
- **Nothing was needed for entity IDs in payloads or events either.** `m2-binary-format`'s generator already
  takes an `EntityId` member (`ByteFormatSource`), and a sim event payload is any unmanaged struct. The test
  module's `Carting` (payload) and `CartLoaded` (event) carry one, with a test each.
- **A test module of carts** (`tests/Economicon.Sim.Tests`): `CartsModule` registers one component
  (`a:tons`), an archetype, a query, a sim event type (`a:cart-loaded`), and two actions with a command type
  each — `a:load-a-cart` (writes the named cart's load and publishes the event) and `a:replace-a-cart`
  (removes the named cart and spawns another in its place) — both through the public calls a mod uses, both
  naming their entity through the new argument. `Yard` holds what the tests share.

### Decision: how a command type declares the entity it targets (T9, 2026-12-10)
**Options:** (a) a delegate handed in at registration, as the payload reader and writer already are: the
engine does the liveness check once for every type and names its own reason. (b) each action checking in its
own validation: no engine change, but the same check in every pack and mod, with a pack's reason where the
goal asks for the engine's, so a host cannot tell a dead entity from a pack's own refusal. (c) a fixed place
in the payload struct the engine reads: no delegate, but it dictates the shape of every such struct, and the
binary format makes no promise about member order.
**Sources:** the shipped code this had to fit, read in this session — `src/Economicon.Sim/EntityCommands.cs`
(the buffer's refusal when a system records too late or from a chunk),
`src/Economicon.Core/EntityIdAllocator.cs:118-132` (`IsAlive`: the default ID and every removed one are not
alive), `src/Economicon.Analyzers/ByteFormatSource.cs:40` (the generator's `EntityId` member) and
`src/Economicon.Sim/SystemStoreAccess.cs` (an action is held to its own declarations while it runs).
Measurement: `Advance_WithCommandsThatNameSpawnAndRemoveEntitiesAfterWarmUp_AllocatesNothing`, 0 bytes over
2,000 ticks of three commands each (a load, a replacement and one rejected for a dead entity).
**Chosen:** (a). It is the shape the registration already has for reading and writing a payload, it costs a
type that names no entity one null comparison, and the engine's reason is the same for every pack — which is
what `m2-play-sessions`' command logs and `m2-replays` will carry.

**Evidence.** `pwsh -NoProfile -File scripts/check.ps1`: `GREEN in 28.4s` (build 16.6 s, fast tests 8.4 s,
guard scan 3.3 s). Key tests, all in `tests/Economicon.Sim.Tests`:
- `WorldEntityCommandTests.Advance_WithACommandNamingALiveEntity_LoadsThatEntityAndNoOther` — an entity ID in
  a payload reaches the action as the entity it named (the payload half of goal item 7's first clause).
- `..._PublishesAnEventNamingThatCart` — a sim event carries the ID to a system of another module in the tick
  the command applied (the event half).
- `..._WithACommandNamingAnEntityNeverSpawned_RejectsItAndChangesNoStore`, `...ARemovedEntity...`,
  `...AStaleIdWhoseSlotWasReused...` — one per case, each comparing the whole hash trail with a twin world
  that never received the command. The red run of the first failed with
  `ArgumentException` out of `Advance` (`EntityTables.ThrowHasNoRow` through `Component<long>.Write`), which
  is the bug: an untrusted payload failing a tick instead of being rejected.
- `..._WithACommandWhoseActionReplacesACart_ChangesTheCartsWhereTheTickAppliesTheChanges` and
  `..._WithASystemThatRunsTheReplacingActionItself_ChangesTheCartsTheSameWay` — one test per caller, each
  showing a `PostUpdate` system still seeing the old cart and a `Publish` system of the same tick seeing the
  replacement.
- `..._WithTheSameCommandsHoweverTheyWereSubmitted_SpawnsTheSameIdsAndLeavesTheSameTrail`, three cases over
  the same four commands (forward `0,1,2,3` — which is the same order twice, so two runs — then `3,2,1,0`
  and `2,0,3,1`): the same carts holding the same loads, by entity ID, and the same hash trail.
- `WorldAllocationTests.Advance_WithCommandsThatNameSpawnAndRemoveEntitiesAfterWarmUp_AllocatesNothing` — 0
  bytes over 2,000 ticks after 100 of warm-up, with a load, a replacement and a rejected stale order in every
  tick.

**Looked at.** `dotnet run --project src/Economicon.Cli -- diag --json --runs tmp/t9-look`: exit code 0, and
the run's `metrics.json` still lists 103 series, the last three the engine's own
(`engine:commands.applied`, `engine:commands.rejected`, `engine:events.published`) — this task adds no series.
There is still no `econ` verb for commands (goal.md, *Out*), so the world's own public reads were used, as a
query or the control API will: a yard of three carts read as `0#1 holds 5 | 1#1 holds 11 | 2#1 holds 23`; the
queued replacement read back as `a:replace-a-cart slot 0 tick 0 sequence 0 payload
00000000010000001F00000000000000` (slot 0, reuse 1, 31 tons — the entity ID in the payload's own bytes);
after the tick, `0#3 holds 31 | 1#1 holds 11 | 2#1 holds 23`, the replacement holding the freed slot with the
next reuse counter; and the stale `0#1` named by a command of tick 1 left the carts untouched and this line:
`{"world":1,"tick":1,"system":"engine:apply-commands","entity":"","level":"info","category":"engine:commands","message":"Rejected command 'a:load-a-cart' from player slot 0 with sequence 0: engine:no-such-entity"}`
— the tick, the step, the type, the slot, the sequence and the reason. The metric samples of those two ticks:
applied `1,0`, rejected `1,1`.

**Notes for review.**
- `src/Economicon.Sim/PublicAPI.Unshipped.txt`: three lines — `CommandEntityTarget<TInput>` and its `Invoke`,
  `CommandRejections.NoSuchEntity`, and the new shape of `AddCommandType` (one optional argument; the old
  line is gone because the member it named now has four parameters).
- No test was removed, skipped or renamed by this task; the `Build_WithNoSystems_SchedulesNone` note is T2's,
  already explained above.

**Follow-ups noticed.**
- A system that calls an action directly with an entity that is not alive still fails the tick, from
  `m1-entities`' own refusals (`Component<T>.Write` and `EntityCommands.Remove` throw). That is a system's
  own mistake rather than untrusted input, which is why it is left as m1 shipped it; a host's command for the
  same entity is rejected. If a pack ever wants the same verdict for its own call, the shape to offer is a
  liveness check on the context, not a second rejection path.
- `CommandPayloadFuzzTests` fuzzes the command types of a postings world; the carts module's two types are
  not in it, so random bytes are not thrown at a payload holding an entity ID. The format refuses a negative
  slot and the engine rejects an ID that is not alive, so the path is covered by reasoning and by the three
  case tests, not by the fuzz run. Worth adding when `m2-play-sessions` fuzzes a world with entities.
- `Yard.LoadType` and `Yard.ReplaceType` exist because `new NamespacedId(text)` allocates 72 bytes (measured
  while bisecting the allocation test: a submit that built its type ID per call allocated 72 bytes a submit).
  A host on the tick path reads the IDs of the types it submits once, as the engine does.
- TestMod's command (T4) names no entity. The new argument is on the same public call TestMod already makes,
  and the carts module proves it from outside the engine; a mod naming an entity in its own command would be
  one more line there if a later child wants the proof inside TestMod.

## 2026-12-10 — T10: blocked, waiting on `m1-acceptance`; the log limit on rejection lines proved meanwhile

**Why it is blocked.** T10's first and fourth acceptance items need `engine:core-load`: the scenario
`engine:command-load` is `core-load` plus the commands and events, and its budget is `command-load`'s median
minus `core-load`'s median *from the same run*. That scenario is `m1-acceptance`'s (its goal.md, *Done when*,
item 1 and *Scope*: "the `engine:core-load` bench scenario with its baseline for the owner's PC"), and
`m1-acceptance` has not reached `main`: `git ls-tree origin/main work/m1-acceptance/` lists `goal.md` alone
(no plan.json), `git grep "engine:core-load" origin/main -- src/` finds nothing, the suite's scenario list
(`origin/main:src/Economicon.Cli/EngineSuite.cs`, `Scenarios()`) has no such scenario, and
`origin/main:benchmarks/baselines.jsonl` holds no entry for it. What is on `main` is the `CoreLoad` module and
the three `engine:core-load-8-worlds-*` diagnostics variants from `m1-jobs`, which measure eight full-size
worlds on a shared pool — not the single-world median this budget is read against.

So T10 is marked `blocked_by: "waits on `m1-acceptance` reaching main"` in plan.json, which goal.md's
*Approach* step 0 and T10's own first acceptance item both call for, explicitly not an owner question. Every
other task of this goal passes, so the goal now waits: the orchestrating session restarts the autopilot once
`m1-acceptance` is on `main`.

`origin/main` was not merged in this session. The merge in *Approach* step 0 is there so a task can see
whether what it waits on has landed; that was read off `origin/main` directly (above) after
`git fetch origin`, and merging 52 commits of other lanes into a branch whose only remaining task cannot be
worked would add churn and risk to a branch that is green. T8's merge is still the goal's last; `finish-goal`
merges again before the full gate.

**What was done anyway.** T10's third acceptance item needs nothing from `m1-acceptance` — only `m1-jobs`'
per-tick log limit, which is on `main` — so it is done now and the restarted session has only the bench work
left. New test, `tests/Economicon.Sim.Tests/WorldCommandRejectionTests.cs`:
`Advance_WithMoreRejectedCommandsThanItsLogAllowsALine_CountsTheLinesOverTheLimitInsteadOfWritingThem` — a
world whose log allows 2 lines a tick is given 5 commands that its action refuses in one tick, and leaves 2
rejection lines written, 3 counted as dropped, the log's own warning line naming the limit and the count, and
`engine:commands.rejected` at 5 for that tick. No production code changed: the rejection line goes through
`JsonLinesLogger` like any other tick-path line (`src/Economicon.Sim/CommandStep.cs:145`), so
`JsonLinesLog.AdmitLine` holds it to the limit and `CloseTick` writes the tally
(`src/Economicon.Core/JsonLinesLog.cs:260-290`); this goal adds no limit of its own.

The bugs it catches: an engine step that wrote its rejection lines past a tick's limit (a `command-load` tick
with 100 refusals would flood the log, goal.md *Risks*), one that dropped them silently without the log's
count, and one that capped the refusals themselves rather than the lines — the metric assertion fails in that
last case. It was checked for being discriminating rather than vacuous: with its line limit raised to the 5
commands of the tick (nothing then dropped) it fails, and back at 2 it passes.

**Evidence.** `pwsh -NoProfile -File scripts/check.ps1`: `GREEN in 20.4s` (build 8.3 s, fast tests 8.6 s,
guard scan 3.4 s). The new test runs in 62 ms, in the fast tier.

**Looked at.** The test reads the written lines back as an agent would read a run's log: two
`Rejected command 'a:post' from player slot 0 with sequence 0: a:amount-not-positive` lines and then
`Lines dropped over the limit of 2 a tick: 3` at level `warn`. There is still no `econ` verb for commands
(goal.md, *Out*), and T9 already looked at a rejection line through `econ diag --json`; this task adds no
state, series or CLI output.

**Notes for review.** This task added none; the two the check still lists are T2's and T9's, explained above.

**What is left in T10, for the session that picks it up.** Its first, second, fourth and fifth acceptance
items: the `engine:command-load` scenario with its synthetic commands and events and its allocation test;
the `--json` report fields for commands applied and rejected and events published and read, with their tests;
the Release run on the owner's PC with `command-load` minus `core-load` under 1 ms at 0 bytes a tick and the
first baseline for that PC; and the closing evidence (the game repo's full gate against this worktree, the
gate's time beside T1's, the two `git grep` outputs and the follow-ups).

## 2026-12-10 — T10: `engine:command-load`, its report fields, its budget and its first baseline

`m1-acceptance` is on `main` (merged into this branch at `88ab4ef`, unblocked at `642425d`), so the four
acceptance items the earlier session left are done: the scenario, the report fields, the Release measurement
with the baseline, and the closing evidence. The third item (rejection lines past the log's per-tick limit)
was done on 2026-12-10 in the entry above.

**The scenario.** `engine:command-load` runs straight after `engine:core-load` in a pass of the suite
(`EngineSuite.Scenarios()`), because what it promises is the difference between the two medians of one run.
It is core-load's world — 100,000 entities in four archetypes, ten visit systems, a 65,536-row field store,
1,000 spawns and removals a tick, every store hashed every tick, on the suite's eight worker threads — with
`CommandLoadModule` beside it, and the same 300 warm-up and 1,001 measured ticks, so the pair differs by the
commands and events alone.

**Its synthetic commands and events** (`src/Economicon.Sim/CommandLoadModule.cs`; goal.md, *Agents decide*,
"the `command-load` world's commands and events (synthetic, no game meaning)"):
- **A thousand commands a tick, a tenth refused.** One command type and action, `engine:command-load-order`,
  over the payload `CommandLoadOrder { int Row, long Amount }` (12 bytes, through `m2-binary-format`'s
  generator). The host submits sequences 0 to 999 for the tick about to run; `CommandLoadModule.OrderOf`
  makes every tenth one an order of nothing, which the action refuses for
  `engine:command-load-amount-not-positive`. So 900 apply and 100 are refused, each refusal costing the tick
  a rejection event and a line through the world's log. The action also refuses a row the load does not have
  (`engine:command-load-no-such-row`), because the row comes from an untrusted payload.
- **Ten thousand sim events a tick, published and read.** `engine:command-load-publish` publishes 10,000
  events of `engine:command-load-event` in `Update`; `engine:command-load-read`, constrained after it, reads
  every one of them and folds them into a one-row store, and reads the tick's `engine:command-rejected`
  events beside them, which is how the rejections are counted.
- **The capacities are exactly a tick's load**, all passed in by whoever builds the world: a command queue of
  1,000 commands and 12,000 payload bytes, an event capacity of 10,000, and a log limit of 200 lines a tick
  (twice what a tick writes, as `diag-load`'s is, so every line is written and the limit is still checked on
  each one). The queue is therefore full at every tick and the zero bytes below are measured with it full.

**The report's four fields** (`--json`, under `counts`, each a field of its own):
`commandsApplied`, `commandsRejected`, `simEventsPublished`, `simEventsRead`. They count the measured ticks
alone — the scenario's tick calls `CommandLoadModule.StartCounting()` on the first measured tick, after the
warm-up ticks have done the same work. The clean Release pass below reports 900,900 applied and 100,100
rejected (1,001 ticks x 900 and x 100; rejected is exactly a tenth of the 1,001,000 submitted) and 10,010,000
published and read. Beside them the scenario reports `produced orders 586620900, events 79849995000`: the sum
the applied orders left in the store and the number the reading system folded the events into, the one line a
reader can compare between two machines without running a test, as `hash-load`'s last hash is.

### Decision: how `command-load` says it may add a millisecond to `core-load`'s median (T10, 2026-12-10)
**Options:**
- **(a) An absolute time on `AddedCostLimit`.** The suite already has the pair mechanism this needs
  (`src/Economicon.Core/AddedCostLimit.cs`, `src/Economicon.Cli/AddedCost.cs`,
  `ScenarioJudgement.ReadItsAddedCost`): a scenario names another scenario measured earlier in the same pass,
  the report carries the difference in all three times, and the median is judged. What it could not say was an
  absolute allowance — only a share of the other median (`PercentOfItsMedian`, the owner's "a fifth of the
  no-diagnostics median" for the eight-world variants). One more constructor and one more property add the
  time form: 48 lines in Core, two declared public API lines, and the judgement's verdict becomes one
  comparison against `AllowedMedianNanoseconds` instead of a 128-bit percent product.
- **(b) The millisecond as a percent of core-load's median.** No engine change at all: 1 ms is 48.6 % of the
  2.0569 ms core-load's committed baseline holds for this PC. Rejected: a percent is a different number of
  milliseconds on every machine, so a PC half as fast would be allowed 2 ms where the epic allows 1, which
  *loosens* a provisional budget — and the budget is a promise about the frame (144 fps is 6.9 ms whatever the
  machine), not about core-load.
- **(c) A fixed `Budget.Median` of core-load's measured median plus a millisecond.** Rejected: core-load's
  median is not known before the pass runs, so the number would be a baseline reading written into the suite
  and would go stale on the owner's own PC, let alone another.
**Sources:** the shipped mechanism, read in this session — `src/Economicon.Core/AddedCostLimit.cs`,
`src/Economicon.Cli/AddedCost.cs:37-60`, `src/Economicon.Cli/ScenarioJudgement.cs:124-150` (the verdict and
its two failure messages), and `benchmarks/baselines.jsonl` (core-load's 2,056,900 ns median for this PC).
Measurement: the six Release passes below, whose added medians are 173.0 to 366.5 us against the 1,000,000 ns
allowance.
**Chosen:** (a). The equivalence that let the verdict collapse into one comparison was checked by hand: for a
share, `floor(other x percent / 100)` fails at the same nanosecond as `cost x 100 > other x percent`, because
a cost equal to the floor is inside the product and a cost one nanosecond past it is outside. Three tests in
`BenchAddedCostTests` hold the new form (an allowance met, one broken, and one whose scenario did not run
before it); the three that were there hold the share form unchanged.

**The budget and the first baseline.** The exact command, run four times to record the baseline and four
times to read it back, in a Release build on the owner's PC (AMD Ryzen 9 9950X3D, x64, windows, 16 logical
processors):

```
dotnet run -c Release --project src/Economicon.Cli --no-build -- bench engine --json [--record]
```

The five recording runs, each a whole pass of the suite (`--record`; a baseline is the median of five runs):

| run | core-load median | command-load median | it adds | bytes | command-load's worst tick |
|-----|------------------|---------------------|---------|-------|---------------------------|
| 1 | 2.0014 ms | 2.2713 ms | 269.9 us | 0 | 2.7069 ms |
| 2 | 1.9958 ms | 2.2585 ms | 262.7 us | 0 | 3.2851 ms |
| 3 | 2.0397 ms | 2.2580 ms | 218.3 us | 0 | 2.7332 ms |
| 4 | 1.9915 ms | 2.2852 ms | 293.7 us | 0 | 4.1503 ms |
| 5 | 2.0822 ms | 2.2552 ms | 173.0 us | 0 | 2.7001 ms |

Runs 1 to 3 were clean passes of the whole suite apart from command-load's own "the baseline for this machine
is missing", which is what a recording run is; the owner's games took enough of the PC by runs 4 and 5 that
one and then nine other scenarios missed their budgets. The baseline the five runs stored, the one line added
to `benchmarks/baselines.jsonl` and the only change to that file:

```
{"scenario":"engine:command-load","cpu":"AMD Ryzen 9 9950X3D 16-Core Processor","architecture":"x64","os":"windows","logicalProcessors":16,"medianNanoseconds":2258500,"percentile99Nanoseconds":2552700,"maximumNanoseconds":2733200}
```

Then four passes read against it (no `--record`). The first missed: command-load's worst tick was 23.6345 ms
against the 14.9 ms its budget allows, one hitch, while `engine:jobs-load-1-thread` missed its own 99th
percentile in the same pass and the PC was running the owner's games (`steamwebhelper`, `javaw`,
`qemu-system-x86_64`, a game client). A miss measured while other work runs is measured again before it
counts (goal.md, *Performance*), so it was: the next three passes each had command-load pass outright, with no
hitch, and the last of them was the whole suite green at exit code 0:

| pass | median | 99th percentile | worst tick | bytes | hitches | it adds to core-load's median |
|------|--------|-----------------|------------|-------|---------|-------------------------------|
| loaded | 2.3962 ms | 6.8559 ms | 23.6348 ms | 0 | 1 | 366.5 us |
| again | 2.3038 ms | 2.5590 ms | 2.6585 ms | 0 | 0 | 283.8 us |
| again | 2.2507 ms | 2.5200 ms | 2.6914 ms | 0 | 0 | 213.7 us |
| suite green, exit 0 | 2.2733 ms | 2.5315 ms | 2.7131 ms | 0 | 0 | 269.3 us |

So the budget is met with room: the epic allows the median 1 ms over core-load's and the measurements are
173.0 to 366.5 us, the widest of them under four tenths of it, and every pass allocated exactly 0 bytes over
the tick thread and the eight pool threads together. The green pass also reports the difference in the other
two times, which nothing judges: +291.6 us at the 99th percentile and +331.1 us at the worst tick. Against
its own fresh baseline that pass read +0.7 % at the median and -0.8 % at the 99th percentile.

The scenario's own three times are core-load's budget plus that millisecond (5 ms, 7.9 ms, 14.9 ms), because
the epic gives command-load no budget of its own beyond what it may add. Nothing was loosened: the maximum is
the only number any pass broke, and it broke only while the owner's games ran, which is how core-load's own
13.9 ms maximum was judged before it (progress.md, T2 of m1-acceptance's lane).

**The gates.** `pwsh -NoProfile -File scripts/check.ps1 -Full` here, on the owner's PC with his games
running:

```
[ok  ] build            25.4s
[ok  ] tests (all)     419.4s
[ok  ] guard scan        4.8s
GREEN in 449.6s
```

Beside T1's reading before the goal's first source change (`GREEN in 294.9s`: build 52.3 s, tests 241.6 s,
guard scan 1.0 s), the full gate grew by 155 s, almost all of it in the tests: this goal added the queue,
the actions, the events, the tunables, the fuzz run and now two full-size world passes of 1,301 ticks each
(`core-load` had one before; `command-load` adds the pair). The build itself came out faster than T1's
reading, which says more about what else the PC was doing in each run than about the code.

In `../tradegame-game`, built against this worktree (`EngineRoot` set to it, confirmed by
`dotnet msbuild src/Game/Game.csproj -getProperty:EngineRoot` printing this worktree's path, and that
property is what its `ProjectReference` to `Economicon.Core` is resolved through):

```
[ok  ] build             5.8s
[ok  ] tests (all)       2.1s
[ok  ] guard scan        0.2s
GREEN in 8.1s
```

`git -C ../tradegame-game status --porcelain` is empty: no file of that repo changed.

**The two `git grep` outputs for the summary.** No engine file names the mod, and neither the simulation
assembly nor the mod holds a suppression of any kind:

```
$ git grep -n "TestMod" -- src/
(no output)
$ git grep -nE "pragma warning disable|SuppressMessage" -- src/Economicon.Sim testmods/TestMod
(no output)
```

**Looked at.** The `--json` report of the green Release pass, which is what the owner's own check 2 runs
(goal.md, *How the owner will check it*): `engine:command-load` listed with its three times, its baseline,
its difference from `core-load`, its four counts and the state its ticks left, all quoted above. There is
still no `econ` verb for commands (goal.md, *Out*), so the scenario's own report is the agent-visible
surface, and the earlier tasks looked at the log lines and the metric series through `econ diag --json`.

**Notes for review.** Two, both the declared public API:
- `src/Economicon.Core/PublicAPI.Unshipped.txt`: two lines — the constructor that takes a time and the
  `AtMostOnItsMedian` property, the allowance form this scenario's budget needs (the decision record above).
- `src/Economicon.Sim/PublicAPI.Unshipped.txt`: the `command-load` module with its IDs, counts and
  per-tick numbers, and its payload and event structs, public for the same reason `CoreLoadModule` is: a
  host builds a world from it and the suite's scenario is the host.
The third note the check lists (`Build_WithNoSystems_SchedulesNone`) is T2's, explained in that entry.

**Follow-ups noticed.**
- `econ bench` has no way to run one scenario, so re-measuring a single miss costs a whole pass of the suite
  (30 to 40 s in Release here, and the pass fails on whatever else the machine's load touched). A `--only
  <scenario>` option, or a verb that takes the names to run, would make the re-measure the workflow asks for
  cheap. It would need the pair rule: a scenario with an allowance has to be run with the scenario it names.
- `CommandPayloadFuzzTests` fuzzes a postings world's command types, not `command-load`'s; random bytes are
  not thrown at a `CommandLoadOrder`. The format refuses bytes that are not an order and the action refuses
  a row the load does not have (one test each), so the path is covered by cases rather than by the fuzz run,
  as T9 left the carts module. Worth one list in that fuzz test when a later child widens it.
- `AddedCostLimit.PercentOfItsMedian` is not checked for being positive, which it never was. With the
  verdict now taken against `AllowedMedianNanoseconds`, a negative percent would round towards zero where
  the old 128-bit product rounded down, so the two forms could differ by one nanosecond for an allowance
  that is nonsense anyway. Worth a guard in the constructor if anything ever passes one.

## 2026-12-10 — Adversary round 1: FIX FIRST

The `adversary` agent reviewed the whole goal at `2d15031` in its own worktree. Its own
`pwsh scripts/check.ps1 -Full` there was **green in 338.4s** (build 27.0s, tests 307.1s, guard scan 4.3s) with
the three review notes already reasoned below. **Verdict: FIX FIRST**, two findings.

### Finding 1 (bug, becomes task T11): a failed tick leaves its tick half-finished

`World.Advance`'s `finally` (`src/Economicon.Sim/World.cs:233-245`) calls only `_events.NoPublishing()`;
`_events.CloseTick()` and `Tick = tick + 1` sit inside `RunTick`, and `CommandStep` calls
`_queue.RemoveFirst` only after its apply loop (`src/Economicon.Sim/CommandStep.cs:132`). So a tick that throws
leaves two things behind:

- the failed tick's events stay in their buffers across the tick boundary, so goal.md item 3's clause "a public
  check that the event queue is empty is true at every tick boundary" is **false**, and every later tick of that
  world fails on the same capacity even when it stays well inside it. The adversary's probe:
  capacity 3, one `Update` system publishing 4 events — `Advance` throws as specified, then
  `world.EventQueueIsEmpty` is `False`. With capacity 4 and a reader: tick 0 publishes 3 and reads 3, the
  over-capacity tick fails, and the *next* tick publishing 3 fails too with
  `published more than 4 events ... in tick 1` — advice the tick cannot act on, it published 3 of 4.
- a tick whose action apply step throws keeps its already-applied commands queued, and the next `Advance`
  applies them again. Probe: three commands of amount 1, the apply step throwing on the second — after the
  failed tick `queued 3, row 1`; after the next `Advance` `queued 0, row 4` for three commands of amount 1, so
  the first applied twice.

This is the goal's own path, not an unreached case: the repo already treats a failed tick as a state you go on
from (`Submit_BetweenTicksAfterASystemThrew_IsTaken`,
`Publish_AfterATickOneOfTheWorldsSystemsFailed_...`), and the capacity failure is behaviour this goal specifies
and tests (`Publish_PastThePerTickCapacity_FailsTheTickNamingTheTypeTheSystemAndTheLimit`). Agreed and added to
plan.json as **T11**, with the probes above as its acceptance. T11 may instead make a world whose tick threw
refuse every later `Advance`, if that proves the better shape; what it may not do is leave today's silent
corruption.

### Finding 2 (owner text, fixed in this session): A24 said the wrong side pays

A24's heading told the owner that bytes that are not an order cost "about a kilobyte each, and only to whoever
sends them". Submitting reads nothing (`World.Submit` only queues the bytes, `World.Commands.cs:60-85`); the
payload is read where the command applies (`CommandType{TInput}.cs:60-75`), which is where the
`ByteFormatException` is thrown and caught. The cost therefore falls on **every machine that runs the world** —
the local sim, and in lockstep every peer — and on the sender not at all. The adversary measured 1,296 bytes per
malformed command on the apply path (41,472,464 bytes over 2,000 ticks x 16 truncated payloads, matching A24's
own 1,304) and ~2.4 us each: a tick of 100 truncated payloads took 0.354 ms against 0.111 ms for 100 an action
refuses (Debug). A24's heading and `**Chosen:**` now say who pays and what a thousand such orders in a step
would cost, so the owner can weigh reversing it. The mechanism itself stands: the alternative is a non-throwing
read mode in `m2-binary-format`'s shipped code, outside this goal's size.

### Findings recorded as follow-ups, not tasks

Each is true and each is outside what this goal's own use reaches (workflow doc, *Keep the goal the size it was
approved at*):

- A part's `WorldPartBuilder.AddStep` step in `ApplyCommands` is not ordered after the engine's command step:
  `CommandStep.For` builds its `Before` list from module systems only (`CommandStep.cs:81-88`,
  `WorldBuilder.cs:186-189`). No part adds a step to that phase today; a child that does would have to add the
  constraint by hand.
- No public enumeration of a world's command types, actions or event types (only `TunableCount`/`GetTunable`);
  `m2-control-api` will need one when it lists what a world accepts.
- `CommandRejected` names the refused command type by `NamespacedId.Key` alone, and command types have no
  load-time refusal for two IDs sharing a 64-bit key, which tunables do
  (`WorldTunables.RefuseAKeyTwoTunablesShare`). Two colliding command-type IDs would read as one in the
  rejection event.
- `Economicon.Sim`'s `PublicAPI.Unshipped.txt` pins the `command-load` constants' values, so changing the
  scenario's size is a two-file edit.
- Timing-limited tests not this goal's (`EngineSources_NameTheStandInModNowhere`,
  `NoFileTheEngineShips_NamesATestPack`, `MeasureEveryThread_OfAJobWhoseWorkersAllocate...`) tripped their 1 s
  limits while the adversary's own full gate and Release benches ran; each passes in ~100 ms alone. This goal
  grew `Economicon.Sim.Tests` to ~590 tests and the full gate by 155 s, which plausibly contributes under load.

### Probes that held

Worth keeping as evidence for the owner's Details: `bench engine --json` in Release reproduced the committed
baseline (`engine:command-load` median 2.2532 ms, adds 247,500 ns of its 1,000,000 ns allowance, **0 bytes**,
900,900 applied / 100,100 rejected / 10,010,000 published and read). At **four times the size** (4,000 commands
and 40,000 events a tick, rebuilt in Release) it adds **839,900 ns**, still inside the allowance, still 0 bytes,
max/median 1.25 — 4x the work for 3.4x the added cost. Mutation testing killed every mutant tried: ordering by
(sequence, slot) -> 3 tests; dropping the command step's `Before` constraint -> 2; unsorted tunable rows -> 2;
ignoring the target tick -> 19; not clearing the typed submit's writer -> 20+; neutered tunable wrong-type check
-> 2; neutered not-alive check -> 3. Negative player slots (-2..2) and negative sequences (-1..2), 80 commands
over 4 ticks submitted scrambled, reach the same `FinalStateHash` as the same commands in apply order. A world
built with every capacity and limit at 0 builds, ticks and refuses every submit naming the capacity. Payload
aliasing holds through a `PackThePayloads` swap. `git grep -n "TestMod" -- src/` is empty, no suppression in
`Economicon.Sim` or TestMod, and no process file changed on the branch. `econ diag --json` carries
`engine:commands.applied`, `engine:commands.rejected` and `engine:events.published` among its series and the
`engine:apply-commands` zone in `trace.json`. No budget was loosened and no baseline re-recorded: the only
`benchmarks/baselines.jsonl` change is the new `engine:command-load` line.

### Gates at this round

- The full gate in the adversary's worktree at `2d15031`: green in 338.4s.
- The full gate run here at the same time: **red** on `HashTrail_WrittenByTwoProcesses_IsTheSameBytes`, a
  `TimeoutException` after 30 s on `econ hash-trail engine` — two full gates and Release benches on the PC at
  once. Re-measured on a quiet PC (below).
- CI on `2d15031` (run 48586999451): `native-aot` and `check (ubuntu-latest)` green;
  `check (macos-latest)` never started ("The job was not acquired by Runner of type hosted even after multiple
  attempts", hosted-capacity), which left `compare-trails` without its four trails;
  `check (windows-latest)` red on `Of_ACommitWithTheCacheFolderReachedThroughALink_BuildsAnEconThatMeasures`,
  where `engine:content-read` threw `IOException` on
  `economicon-bench-content-read\defs` "being used by another process". That scenario's fixed temp folder is
  `src/Economicon.Cli/ContentReadLoad.cs:38`, from `main` (`e9ec03a`) and untouched on this branch, and the same
  job was green on this branch at `1ed9140`: a pre-existing clash between concurrent bench processes, not this
  goal's. `gh run rerun` needs the owner, so T11's push starts a fresh run; if Windows repeats it, the shared
  temp folder is a follow-up for `main`, not this goal.
- Re-measured here on a quiet PC at the same commit: `pwsh scripts/check.ps1 -Full` **GREEN in 359.2s**
  (build 24.7s, tests (all) 330.8s, guard scan 3.7s), same three notes. The earlier red stands as a
  contention miss, not a failure (workflow doc, *Performance*: a miss measured while other lanes run is
  re-measured on a quieter PC before it counts).

## 2026-12-10 — T11: a failed tick leaves nothing of itself behind the tick boundary

Adversary round 1's finding 1, fixed. `World.Advance`'s `finally` now drops the failed tick's per-tick state,
and `CommandStep.Run` removes the commands it consumed in a `finally` of its own.

### Decision: what a world does with a tick that threw (T11, 2026-12-10)
**Options:** (a) **Reset the tick's per-tick state where the tick would have closed**, and run the tick again
on the next `Advance`: the events it published are dropped without being handed to the host, the commands it
applied leave the queue (the one the action threw on stays at the front, so the tick that runs again applies
it), and what its systems recorded is dropped. The tick number does not move, so the commands targeting that
tick still apply when it runs again. (b) **Refuse every later `Advance`** on a world whose tick threw. One
state to reason about, but it contradicts this task's own acceptance (items 2 and 3 require the next
`Advance` to run), it would leave the failed tick's commands queued forever behind a target tick that can
never come (`CommandStep.Run` breaks on the first command whose target tick is not the tick being run), and
the repo already treats a failed tick as a state a host goes on from
(`Submit_BetweenTicksAfterASystemThrew_IsTaken`, `Publish_AfterATickOneOfTheWorldsSystemsFailed_...`).
**Sources:** No source: the question is this engine's own. The evidence is the experiment, run in this
session as the adversary's probes were. Before the change, a world of event capacity 3 whose system publishes
4 left `EventQueueIsEmpty` false at the boundary, and with capacity 4 the tick after a failed one failed on
`published more than 4 events ... in tick 1` having published 3; three commands of amount 1 with an action
throwing on the second left the row at 4 after the next `Advance` where once-each is 3; and a tick that threw
with a spawn recorded spawned it twice (`LiveCount` 2 for one spawn). After it: empty queue, the next tick
reads its 3 events, the row is 3 with the queue empty, and one spawn. Measured at **0 bytes** for the drop
(below) and the same hash trail in two runs of the same failure.
**Chosen:** (a). It is what the acceptance asks for, it is three fields set where a tick ends, and it leaves
the one thing it cannot undo - what the failed tick already wrote to the stores - to `m2-snapshots`, which is
the goal that owns rolling state back. The comment in `World.Advance` says so, so nobody reads the reset as a
rollback.

**What changed.** `World.Advance`'s `finally` asks whether the tick closed (`Tick == tick`: `RunTick`'s last
statement is `Tick = tick + 1`, and nothing after it can throw) and, when it did not, calls
`WorldEvents.DropTheFailedTicksEvents` (every buffer's count to 0, without the swap that hands an outbound
type's events to the host) and `EntityCommands.DropTheFailedTicksRecords` (the command count to 0 and
`EntityTables.DropStaged`, so a world whose ticks keep failing does not grow every table's staging).
`CommandStep.Run` wraps its apply loop in `try`/`finally` and records the counts and `RemoveFirst` there.

**Evidence.** `pwsh scripts/check.ps1` **GREEN in 17.7s** (build 6.2s, fast tests 8.0s, guard scan 3.5s),
no new note. New tests, each red before the change for the reason above:
`WorldFailedTickTests.Advance_OfATickThatPublishedPastTheEventCapacity_LeavesTheEventQueueEmpty`,
`Advance_AfterATickThatFailedOnTheEventCapacity_RunsTheTickAgainAndReadsItsEvents`,
`OutboundLastTick_AfterATickThatFailedOnTheEventCapacity_HoldsTheLastWholeTicksEvents`,
`Advance_AfterATickWhoseActionThrew_AppliesEachOfTheTicksCommandsOnce` (against a reference world whose
action never throws), `HashTrail_OfTwoWorldsWhoseTickFailedTheSameWay_IsTheSame`,
`Advance_AfterATickThatFailedWithASpawnRecorded_SpawnsItOnce`, and
`WorldAllocationTests.Advance_OfATickThatThrows_DropsWhatItLeftWithoutAllocating`. The two tests the
acceptance names stay green (`Submit_BetweenTicksAfterASystemThrew_IsTaken`,
`Publish_AfterATickOneOfTheWorldsSystemsFailed_FailsSayingNoSystemOfItsWorldIsRunning`), as does
`Publish_PastThePerTickCapacity_FailsTheTickNamingTheTypeTheSystemAndTheLimit`.

**The allocation measurement, and what it can and cannot say.** A throw allocates (the exception and its
stack trace), and no test can take that off an exact byte count. So the measurement is a difference: the same
world, the same system, the same throw on the same line, failing 500 ticks with 8 events to drop and then 500
with none - `withEventsToDrop - withNothingToDrop` is **0 bytes**. That isolates the bytes of the events
dropped; the walk over the world's event types is the walk every tick that closes already makes, held at 0 by
`Advance_PublishingAndReadingTenThousandEventsATickAfterWarmUp_AllocatesNothing`. The commands a failed tick
applied leave the queue through the same `RemoveFirst` every passing tick calls (0 bytes in
`SubmitAndAdvance_WithTheCommandQueueFilledToCapacityAfterWarmUp_AllocateNothing`), and the records drop is
two counts set to 0.

**Looked at.** `dotnet run -c Release --project src/Economicon.Cli -- bench engine --json`, which is the
owner's own check 2 and the only agent-visible surface for the command path (there is still no `econ` verb
for commands; goal.md, *Out*). First pass: **20 passed, 0 failed**, `engine:command-load` median
1,957,900 ns (-13.3 % against its 2,258,500 ns baseline), **0 bytes**, 900,900 applied / 100,100 rejected /
10,010,000 published and read, and `finalStateHash` **0xE0A5DD73B730D50C** - the same hash, the same counts
and the same 0 bytes as T10 recorded, so the step's `try`/`finally` changed neither what it does nor what it
costs. A second pass minutes later came back noisy (17 passed, 3 failed; `engine:core-load` p99 +1070 %,
`engine:command-load` still passing at median 2,112,000 ns, 0 bytes and the same hash), and a `check.ps1` run
in between was red on four timing-limited tests of other goals (1.1 to 1.6 s against their 1 s limits) with
the build itself taking 21 s against 6 s. `javaw` (4 GB) and `qemu-system-x86_64` were running: the owner's
machine, as the workflow doc says to expect. Re-run quiet, `check.ps1` was green in 17.7 s and the misses did
not come back, so they are contention, not failures.

**Follow-up noticed.** The drop reaches what a tick *recorded*, not what its batch had already done. A tick
whose spawns go past the world's maximum live IDs throws inside `EntityCommands.Apply`
(`EntityIdAllocator.Allocate`, `src/Economicon.Sim/EntityCommands.cs:139-157`) after that loop has already
taken some IDs back and handed others out, and the loop stops partway: the records and the staged rows are
dropped at the boundary, but those IDs stay taken back and handed out, and the tables never took the batch.
Not T11's to fix - it is the same rollback question as a failed tick's writes, which is `m2-snapshots`', and
the bound is a load-time number a host picks - but worth one line when that child looks at the entity side.

## 2026-12-10 — Adversary round 2: SHIP

Round 2 re-checked round 1's two findings and its five recorded follow-ups, and nothing else (finish-goal:
"Round 2 only re-checks round 1's findings"). The `adversary` agent worked in its own worktree at `9f025b4`
(since removed; the goal branch untouched). **Verdict: SHIP, no findings.**

**Finding 1 (T11) holds.** Round 1's four probes, re-written without this repo's test helpers, now give the
fixed answers: capacity 3 with a system publishing 4 leaves `EventQueueIsEmpty` **true** at the boundary;
capacity 4 with counts 3 / 5 / 3 reads `[3, 3]` and reaches tick 2, so the tick after a failed one no longer
fails on a capacity it stayed inside; three commands of amount 1 with the action throwing on the second leave
`row 3, queued 0` after the next `Advance` (was `row 4`); a failed tick that recorded a spawn leaves one live
entity (was two). New probes for the rest of a tick's per-tick state were clean: an exactly-at-capacity publish
in the tick after a capacity failure (`read [4, 4]`); three failures in a row then success (empty queue at every
boundary, only the successful attempt's events read, same hash in two runs); the host's outbound read after a
failed tick holds the last whole tick's values, never a mix; a payload byte capacity sized to exactly four
payloads is fully free again after a partial tick; command metrics across a mid-step and an after-step throw
give 3 applied for 3 commands in tick 0's one sample; a set-tunable applied by a tick that then threw leaves the
value set once and two such worlds agree bit for bit; 500 failing ticks each recording 3 spawns allocate **0
bytes** above the same ticks with nothing to drop, so the drop does not let staging grow. Four mutations of the
fix were all killed by the committed tests (removing the event drop → 3 failures; removing the entity-record
drop → 1; moving `_queue.RemoveFirst` back out of `CommandStep.Run`'s `finally` → 1; letting the failed tick's
events reach the host → 1). Pristine suite 599/599 green.

**Finding 2 (A24's owner text) holds.** A24 now says the cost falls on every machine that runs the world and
nothing on the sender, which is what the code does. Re-measured at this head: 16 truncated payloads a tick over
500 ticks cost 10,368,000 bytes against **0** for whole payloads — **1,296 bytes** per unreadable payload,
matching A24's quoted figure.

**The five round-1 follow-ups stay follow-ups.** The adversary agreed each is outside this goal's own use and
none blocks a *Done when* item: only two part steps exist in the whole repo and neither is in `ApplyCommands`;
the type enumeration is `m2-control-api`'s need; the 64-bit key collision needs two engineered IDs nothing in
the repo reaches; the `PublicAPI` pinning is a two-file edit with no behaviour; and the timing-limited tests
reproduced as contention (1.6 s under load, 55 ms alone).

### Follow-ups round 2 added (none is a task)

- A command the failed attempt **rejected** is consumed with the rest and its rejection event is dropped with
  the tick, so no system and no host reads it, while `engine:commands.rejected` counts it and the log keeps its
  line. Deterministic and visible to an agent; the same class as the store writes and the entity IDs below, so
  it belongs with `m2-snapshots`' rollback question, not here.
- A system's store writes of a failed attempt stay and happen again when the tick runs over (a tunables world
  whose rate was set to 5 for tick 0 tallied 10 across the failure and the rerun). A26 says exactly this; both
  worlds agreed bit for bit. Stated so the owner's merge note is not a surprise.
- A world whose action throws deterministically retries that same command on every `Advance` for ever (A26
  option (a) keeps it at the queue front). What a host does with a world whose tick keeps failing is
  `m2-play-sessions`' to decide.
- Dropping the `if (Tick == tick)` guard in `World.Advance`'s `finally` leaves all 599 tests green, but it is an
  equivalent mutant (after `CloseTick` and `ArchetypeTable.Merge` both counts are already 0), so it is not a
  test gap.
- The world log's per-tick line budget is keyed on the log's `Tick`, so a failed attempt's rejection lines spend
  the retried tick's budget. That is `m1-jobs`' limit used as shipped, which this goal says it uses.
- `econ bench engine` was not re-run at this head (round 1 reproduced the baseline and held at four times the
  size); T11 added three field resets on the failure path, measured at 0 bytes.

### Gates at this round

- `pwsh -NoProfile -File scripts/check.ps1 -Full` here at `9f025b4`: **GREEN in 364.6s** (build 16.8s, tests
  (all) 340.6s, guard scan 7.1s), with the three review notes reasoned below.
- The fast gate the Stop hook ran while the full gate was in its test phase went red on
  `MeasureEveryThread_OfAJobWhoseWorkersAllocate_AnswersTheirBytesAndNoneOfItsOwn` (1.1 s against the 1 s fast
  rule), and the adversary's own fast gate went red on `NoFileTheEngineShips_NamesATestPack` and
  `EngineSources_NameTheStandInModNowhere` (1.6 s each, 55 ms for the pair run alone). Three test passes were on
  the PC at once, one of them another lane's (`economicon--m2-run-reports`). Judged as contention and
  re-measured green, as the workflow doc's *Performance* rule says.
- CI run 48598256672 on `9f025b4`: `check (ubuntu-latest)`, `check (windows-latest)` and `native-aot` green;
  `check (macos-latest)` **cancelled with no step run** after 15 minutes in the hosted queue (the same
  hosted-capacity cancellation as round 1), which left `compare-trails` one trail short and so red. The three
  trails that did arrive are byte-identical (sha256 `D7589B6F…`, 458,945 bytes each: linux-x64, linux-x64-aot,
  windows-x64). `gh run rerun` needs the owner, so the finish commit's push starts a fresh run.

### Notes for review at finish, with their reasons

The `check.ps1 -Full` output carries exactly three notes:

- `test removed or renamed: Build_WithNoSystems_SchedulesNone` — T2 renamed it to
  `Build_WithNoModuleSystems_SchedulesOnlyTheEngineSStep`, because every world now carries the engine's command
  step and "schedules none" is no longer what the world does.
- `src/Economicon.Core/PublicAPI.Unshipped.txt : changed` — the declared public API, which this goal adds to
  (the log level for rejection lines and the metric series names).
- `src/Economicon.Sim/PublicAPI.Unshipped.txt : changed` — the same, for everything this goal makes public:
  the command, the submit call, actions, rejection reasons, sim and outbound events, and tunables.

### CI at finish

A fresh run on the head the finish commit was written from (`8d0e64c`, run 48603233107) is **green in every
job**: `check (ubuntu-latest)`, `check (windows-latest)`, `check (macos-latest)`, `native-aot` and
`compare-trails`. The macOS job was acquired this time, so the fourth trail arrived and the comparison passed —
which settles goal.md item 9 and confirms the two earlier cancellations as hosted-queue capacity, not this
goal's.
