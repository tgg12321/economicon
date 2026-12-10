# Questions for the owner

## A1 (plan, 2026-12-09): Proof that needs your PC or the build server is recorded output, not a test
**Question:** Several *Done when* items cannot be proven by a test in the suite: the spike's timings, the
`command-load` numbers and its committed baseline on the owner's PC, the gate in `../tradegame-game`, the
`git grep` outputs, and CI green on the goal branch. What counts as proof?
**Options:** (a) Run the command and record its output, the machine and the CI run link in progress.md (T1,
T7, T8, T10), as `m1-table-stores-hashing` did (its A1). (b) Tests that reach into the sibling repo, call
GitHub or assert a real time: they fail on CI runners and for anyone without that checkout, and the epic says
CI never judges a time on a shared runner.
**Chosen:** (a). The owner can repeat each step from goal.md, *How the owner will check it*.
**To change it later:** Nothing to redo.

## A2 (plan, 2026-12-09): The early speed trial is throwaway code; only its numbers are kept
**Question:** goal.md's *Approach* step 1 times a prototype queue before the real one exists. Is the prototype
committed?
**Options:** (a) Keep it under git-ignored `tmp/` and commit only the decision record and the numbers
(`m1-table-stores-hashing`, A2, did the same with its byte-form prototypes). (b) Commit it under `src/` or a
benchmark project: code nothing uses once T2 builds the real queue, which the code-quality rule forbids, and a
scenario whose baseline would have to be re-recorded when the real one replaces it.
**Chosen:** (a). T1 changes nothing under `src/`; `engine:command-load` and its one baseline come in T10.
**To change it later:** Nothing to redo; the prototype can be rewritten from the record.

## A3 (plan, 2026-12-09): A refused order shows first as a log line and a count; its message comes two steps later
**Question:** Item 1's ordering proof needs commands that change a store, and item 2's rejection needs a
rejection event, which is a sim event of item 3. *Approach* orders the work queue, actions, events. Where do
the overlapping pieces go?
**Options:** (a) T2 registers the least of an action and a command type that lets a command write a store;
T3 makes a rejection visible through the log line and the metric series item 2 already asks for; T6 adds the
rejection event once T5 has built sim events. Nothing is built twice. (b) Events before actions: item 3 says
an action's events order as the engine's command step, so events would then wait on actions for that clause,
and the order departs from *Approach*. (c) A stand-in rejection record in T3 that T6 replaces: throwaway code.
**Chosen:** (a). Every clause of items 1 to 3 still has a criterion; only the task that proves it moves.
**To change it later:** Nothing to redo; plan order only.

## A4 (plan, 2026-12-09): The big speed test is recorded once, after orders reach their final form
**Question:** Item 8 waits only on `m1-acceptance`. Should T10 also wait for T8 (payloads) and T9 (entities)?
**Options:** (a) T10 depends on T9, which depends on T8. `command-load`'s first baseline is then recorded on
the payload path that ships. `m1-acceptance`'s `core-load` uses `m1-entities` and `m1-jobs`, so it cannot reach
`main` before `m1-entities` does, and the wait on T9 costs nothing; the wait on T8 is real only if
`m2-binary-format` lands after `m1-acceptance`, and the epic already says this child does not merge before
`m2-binary-format`. (b) T10 depends on T7 alone: if it ran before T8, T8 would change the decoding of every
measured command under a committed baseline, and re-recording a baseline is the owner's.
**Chosen:** (a).
**To change it later:** Append a task that measures earlier without recording a baseline; nothing to redo.

## A5 (plan, 2026-12-09): The closing checks are spread over the steps, with no step of their own
**Question:** Item 9 (the full check here and in the sibling game repo, CI, the analyzers with no suppression)
has no task. Where is it proven?
**Options:** (a) T7 proves the sibling-repo gate and the no-suppression clause for everything that does not
wait, T10 proves them again after the waiting work, and `finish-goal` confirms the full check and CI once at
the end (the skill forbids a task that only re-runs gates). (b) A gate-only task: a fresh session that builds
nothing.
**Chosen:** (a). If the waiting children land in an order that leaves T10 blocked for long, T7's proof covers
items 1 to 5 as they stand.
**To change it later:** Nothing to redo.

## A6 (T1, 2026-12-09): Orders are kept in order as they arrive; thousands held far ahead would slow new ones
**Question:** The queue keeps its commands sorted by (target tick, player slot, sequence) as they are
submitted. What does a submit cost when many queued commands apply after the new one?
**Options:** (a) Keep the sorted array of slot numbers (progress.md, T1): a submit shifts 4 bytes per queued
command that applies after it. Measured: nothing extra for a session's own submissions whatever its lookahead;
+0.11 ms per 1,000 submits behind 2,000 commands queued for a far later tick, +0.8 ms behind 12,000. (b) An
unordered bag sorted when a tick drains it, with a hash index to refuse duplicates: a flat submit cost, but a
scan of the whole queue every tick, a second index, and a sort for every snapshot read-back. (c) A gap kept
in the sorted array where the last insert went: flat for clustered submissions, about 40 more lines.
**Chosen:** (a). Nothing this goal builds queues thousands of commands for a far tick and then keeps
submitting near ones in front of them, and (a) is the least code with one invariant.
**To change it later:** Replace the queue's index (one internal class); the submit call, the order, the
read-back and every test stay as they are.

## A7 (T2, 2026-12-09): Every world gets one engine step that applies orders, listed among its systems
**Question:** goal.md puts the applying of commands in an engine step that runs before every module system of
`ApplyCommands`. Does every world have that step, and does it show among the world's systems?
**Options:** (a) Every world has it, as the first entry of its schedule: `World.SystemCount`, `GetSystem`, the
per-system times, the profiler's zones and the `systems` list of `econ bench --json` and `econ diag` all
include `engine:apply-commands`. A command for a type no module registered then meets the same step in every
world, and the step's time is reported with no new mechanism. Cost: 34 existing tests and two constants in the
CLI counted only a module's systems and now count one more (progress.md, T2). (b) Only worlds whose modules
registered a command type have it: a world without one could never reject a command, and T7 gives every
world the engine's own set-tunable type anyway. (c) Apply commands inside `World.Advance` with no schedule
entry: nothing else changes, but goal.md says a step, the rejection line (T3) names the step that applied
the command, and an action's events (T5) order as that step.
**Chosen:** (a). It is what goal.md describes, and it makes the step visible to agents for free.
**To change it later:** Move the apply loop out of the schedule and take the step back out of those tests'
expectations; the queue, `World.Submit` and the read-back stay as they are.

## A8 (T2, 2026-12-09): An order is handed over as borrowed bytes; the world keeps its own copy
**Question:** What is the public command type, given its payload is bytes and the tick path may not allocate?
**Options:** (a) `Command`, a `readonly ref struct` of the five fields with the payload as a
`ReadOnlySpan<byte>`: one type for `World.Submit` and for the read-back (`World.GetQueuedCommand`), nothing
allocated either way, and the compiler stops anyone from holding on to a payload that points into the queue
(a ref struct cannot be an array element, a field of a class or a captured variable). A session or a log keeps
commands in a form of its own. (b) A plain struct with `ReadOnlyMemory<byte>`: storable in lists, but the
read-back would hand out memory over an array the queue repacks, and a caller could keep it. (c) No type, five
arguments: goal.md asks for a command type, and the read-back would need one anyway.
**Chosen:** (a).
**To change it later:** Add a storable form beside it (a new type and an overload); nothing queued changes.

## A9 (T2, 2026-12-09): A world holds up to 4,096 waiting orders unless whoever builds it says otherwise
**Question:** What are the default command capacity, payload byte capacity and per-command payload limit?
**Options:** (a) 4,096 commands, 65,536 payload bytes, 1,024 bytes a command: four ticks of the 1,000
commands a tick the engine is budgeted for at 16 bytes each, for about 0.4 MB a world (60 bytes a slot, two
`int` arrays, two byte arrays), small enough for a sweep of 32 worlds. (b) The spike's 16,384 commands and
262,144 bytes: 1.6 MB a world for room nothing yet uses. (c) No default (required settings): every host and
test that builds a world would have to choose numbers it has no view on.
**Chosen:** (a). All three are settings of `WorldBuilder`, so a game or a session passes its own.
**To change it later:** Three constants in `WorldBuilder`; nothing is saved that depends on them.

## A10 (T3, 2026-12-10): Each world keeps its own count of refused orders, so each needs its own collector
**Question:** The engine registers two metric series of fixed name in every world (commands applied and
commands rejected). A sampler refuses a second series of a name it already holds, so two worlds handed one
sampler cannot both register them. Is that right, or should the names carry the world?
**Options:** (a) One sampler a world, which is already what the engine's own eight-world host does
(`src/Economicon.Cli/CoreLoadWorlds.cs` makes a sampler per world) and what any module registering a counter
already needs, since a module's series names are fixed too. The series are then named once and mean the same
thing in every world's report. (b) Names carrying the world number: a series name that differs per run and per
world, which no report could compare, and which breaks the `pack:name` rule the sampler holds names to.
(c) Sharing one pair of instruments between the worlds of a sampler: two worlds' counts folded into one
number, which hides both.
**Chosen:** (a). Six tests built two worlds from one `WorldHost` for convenience and now take a host each; no
assertion changed.
**To change it later:** Nothing a world saves depends on it; it is where a host makes its sampler.

## A11 (T4, 2026-12-10): The mod's order carries its numbers in the engine's own form from the start
**Question:** The stand-in mod's command needs its payload bytes read back. Item 6's task (T8) moves every
payload onto `m2-binary-format`'s generated readers and writers, which is already on main. Does the mod's
payload wait for that task or use it now?
**Options:** (a) Mark the mod's payload struct for the generator now and read it with the engine's own
reader, with a length check first so fixed-size members cannot fail. (b) Hand-rolled little-endian reads, as
the engine's own test payload still has them: that pulls `System.Memory` into what the mod references, which
a test checks and which would have to be allowed, and T8 would rewrite it anyway.
**Chosen:** (a). The mod references exactly the assemblies it did before, and T8 has only the engine's own
test command types and its fuzz test left to move.
**To change it later:** Nothing to redo; it is where T8 is going.

## A12 (T4, 2026-12-10): One order at a time: an order's own code cannot start another
**Question:** The world's store check narrows to the action that is running, one level deep. What happens
when an action's apply step runs another action?
**Options:** (a) Refuse it, naming both actions: the world's check would otherwise hold the inner action's
run to the outer one's declarations, and then hand the outer one back the wrong grants. Nothing in the goal
or the design runs an action from an action, and a system that needs two actions runs them one after
another. (b) Keep a stack of grants: about 30 more lines and a depth to bound, for a case nothing reaches.
(c) Allow it unchecked: the quiet corruption of the check in (a), which is the mistake the check exists to
catch.
**Chosen:** (a), with a test. Two other refusals came with it under the same rule: an action run with no
system of its world running, and one run from inside a chunk of a parallel call.
**To change it later:** Replace the one level with a stack in `ActionStoreAccess`; the public call, the
declarations and every test stay as they are.

## A13 (T5, 2026-12-10): A mod reads another mod's messages by naming the kind, never its code
**Question:** A module publishes a sim event type; another module reads it by type ID (goal.md item 5), and
the two may register in either order. What is the public shape of that, given a reader needs the payload type
at compile time to read a span of it?
**Options:** (a) Two calls on `ModuleBuilder`: `AddEventType<T>(id)` registers the type and
`GetEventType<T>(id)` hands back the one some other module registers. Either order works, because the buffer
is made by whichever call names the type first and the load then refuses a type no module registered and an
ID two modules registered. (b) One call that registers on first use: a typo in a reader's ID would then
quietly make a second type nothing publishes, instead of failing the load. (c) A read by ID at run time
(`World.GetEventType(id)` or a lookup per read): a system is made while its module registers, so it would
have no handle then; and a lookup on the tick path is what T2 and T4 already rejected for command types and
actions.
**Chosen:** (a). A reader names the ID and the payload struct and nothing else of the publishing pack; the
payload struct may come from a shared assembly or from the publisher's own.
**To change it later:** Both calls go through one internal method, so a third way in is an overload; nothing
a world saves depends on it (events are not state).

## A14 (T5, 2026-12-10): A step may publish 8,192 messages of a kind unless whoever builds the world says otherwise
**Question:** What is the default per-tick event capacity, given the engine takes the memory for it once per
event type?
**Options:** (a) 8,192 of each type: the 10,000 sim events a tick the engine is budgeted for, split over two
or more types as the early trial shaped them, at 128 KB a type for a 16-byte payload, so a sweep of 32 worlds
of ten types pays 42 MB. (b) 16,384, the early trial's own figure: holds 10,000 of a single type, at twice
the memory for room nothing yet uses. (c) A capacity named per type at registration: right for a world with
one busy type and many quiet ones, and a number every registration would have to have an opinion about
before any world is busy.
**Chosen:** (a), as a `WorldBuilder` setting, so a game or a session passes its own.
**To change it later:** One constant; nothing saved depends on it. (c) is where a per-type number goes if one
number a world stops being enough.

## A15 (T5, 2026-12-10): The engine asks a narrower question on the message path, after measuring the wide one
**Question:** A publish must be refused from any thread but the one running the system, and from inside a
chunk of a parallel call. The engine already had one call that answers both ("is this thread a worker, or
does it hold a call?"), which spawns and removals use once each. Does the publish path use it?
**Options:** (a) Mark the thread the world's systems are running on and compare against it, then ask the
scheduler only whether this thread holds a call. Measured on the owner's PC in Release: 51.7 us a tick for
10,000 events published and read, at 0 bytes. (b) Ask the existing call on every publish: the same refusals,
measured at 356 us a tick — 34 ns a publish, a third of the whole 1 ms the scenario is budgeted for, for a
question the thread mark had already half answered (a worker is never the thread a system runs on). (c) The
thread mark alone: 16.6 us a tick, and not exact — it misses a chunk the system's own thread is running,
which is the case that would make a tick's events come in a different order from run to run.
**Chosen:** (a), with a new internal `JobScheduler.HoldsACallOnThisThread()`. The refusal's own message still
asks the wide question, where it is about to throw anyway, so a worker is told it published from inside a
chunk rather than from another thread.
**To change it later:** One condition in the publish path and one method in the scheduler; every refusal and
every test stays as it is.

## A16 (T6, 2026-12-10): A refusal message names the order and the reason by a number that is the same everywhere
**Question:** The rejection event carries the command type and the reason (goal.md item 2), and an event's
payload holds no reference (T5's constraint, A13), while a `NamespacedId` holds its text. How does the event
name the two?
**Options:** (a) The ID's 64-bit key (`NamespacedId.Key`, FNV-1a over the whole text, the same number in
every process and on every machine): a reader matches it against the key of an ID it names itself
(`rejection.ReasonKey == myReason.Key`), the publish copies two numbers and the whole payload is 40 bytes.
(b) The ID's text inline, as a fixed 128-character buffer each: a payload of 264 bytes, copied on every
publish, for text a reader would compare rather than print — and the log line beside the event already
carries the text (T3). (c) The dense index of the registered command type: meaningless outside the run that
assigned it, which goal.md rules out for anything written down, and no index exists for a reason at all,
because any pack may name one.
**Chosen:** (a). The log line stays the place text is read; the event is what code matches on.
**To change it later:** The payload struct and the one publish in the engine's command step. An event is not
state, so no save, replay or hash holds it; a host reading the key would have to be rewritten.

## A17 (T6, 2026-12-10): The host reads a step's messages from a second buffer the engine swaps in, never the live one
**Question:** A tick's outbound events must still be readable by the host after `Advance` returns, while the
sim's own event queue is empty at every tick boundary (goal.md item 3). How are they kept?
**Options:** (a) Two buffers a type, swapped when the tick closes: the tick's events become the ones the host
reads, the buffer it was reading takes the next tick's, and the published count goes back to 0, so the queue
is empty at the boundary and the host's events are not copied (two reference writes a tick, 0 bytes measured).
They also stay put while the next tick runs, which is what presentation needs: it reads what the sim
published, never what the sim is publishing. Bevy's ECS keeps its events the same way - its `Events<E>` "is
implemented using a variation of a double buffer strategy" and `update` "Swaps the event buffers and clears
the oldest event buffer" (docs.rs/bevy_ecs/0.14.2 `event::Events`) - though it keeps them for two updates and
then drops them silently, where this engine keeps a tick's for exactly that tick and never drops one.
(b) One buffer, with the count kept for the host: the values survive until the next publish overwrites them,
so a host that reads before calling Advance again is served, and presentation reading while the sim ticks is
not. (c) Copy the tick's events into a buffer of the host's when the tick closes: the same promise as (a) and
a copy of up to 10,000 payloads a tick for it.
**Chosen:** (a), for types a module marks outbound only, so a type the sim keeps to itself pays no second
buffer.
**To change it later:** Two fields and the clearing call in the event buffer; nothing saved depends on it.

## A18 (T6, 2026-12-10): The engine's refusal messages have room for every order a world can hold waiting
**Question:** The engine's rejection type is registered for every world. What is its per-tick capacity, given
publishing past a capacity fails the tick (A14) and a tick refuses commands that came from a peer, a save or
a mod?
**Options:** (a) The world's command capacity (4,096 by default, A9): a tick publishes one event per refused
command and cannot refuse more commands than its queue holds, so no run of refused orders can ever fail a
tick. The two buffers cost 328 KB a world at the default. (b) The world's event capacity (8,192 by default,
A14): 655 KB a world, and a host that builds a queue larger than that capacity gets a failed tick out of
untrusted input, which goal.md's *Decisions already made* rules out. (c) A capacity of its own, passed in:
one more number every host would have to have an opinion about, and the exact bound is already known.
**Chosen:** (a). The engine registers the type before any module, so a pack reads it by its ID alone and a
pack that tries to register it fails the load as any duplicate does.
**To change it later:** One argument at the world's build.

## A19 (T7, 2026-12-10): Settings a mod offers are listed in the order of their own names, not the order mods load
**Question:** In what order do the rows of the engine's tunables store sit?
**Options:** (a) ordinal ID order, so the row a tunable has follows from its name alone and adding or
removing a pack moves only the rows its own names sort among; (b) registration order, which is stable for one
fixed set of mods but shifts every row after a pack that is added or removed, moving the saved state of
settings nothing touched. The record in progress.md has the measurement.
**Chosen:** (a), which is what every other ordered thing in this engine already does.
**To change it later:** One sort at the world's build, and every save and replay written before the change
would name the wrong setting.

## A20 (T7, 2026-12-10): An order that changes a setting names it by a number that is the same everywhere
**Question:** How does the payload of a set-tunable command name its tunable and say which type its value is?
**Options:** (a) the 64-bit key of the tunable's ID with a one-byte type code: 0 bytes on the tick path,
measured; (b) the ID's text, which costs 96 bytes of garbage per order, measured; (c) a number assigned at
load, which goal.md rules out. The record in progress.md has both measurements and the source for the
collision check that comes with (a).
**Chosen:** (a), and a world refuses at load two settings whose names share a key.
**To change it later:** The payload's 17 bytes are in command logs, saves and replays from the next child on,
so changing it means a format version there.

## A21 (T7, 2026-12-10): A world whose mods offer no settings holds no store for them
**Question:** Does every world hold the tunables store, or only one whose packs registered a tunable?
**Options:** (a) only a world that has at least one, so a world pays for the feature its content uses and its
state is as wide as its content; (b) every world, 0 rows when there are none, as every world holds its own
store of its entity IDs — which widened the recorded state of every world in the repo, 35 expectations.
**Chosen:** (a). A setting is content, like a ledger; the entity ID store is the world's own bookkeeping and
means something in every world.
**To change it later:** One `if` at the world's build, and the recorded state of every world would move.

## A22 (T8, 2026-12-10): An order's contents are read by the same code that writes them, generated by the build
**Question:** T2 read a payload through a reader each command type handed in, which took the bytes and
answered yes or no. The binary format on `main` generates a `Write(ByteWriter, in T)` and a
`Read(ref ByteReader)` into a marked struct, and the reader refuses by throwing. What replaces the seam?
**Options:** (a) The payload reader's shape becomes the generated reader's exactly
(`delegate TInput CommandPayloadReader<TInput>(ref ByteReader)`), so a module hands in its struct's generated
`Read` as a method group and nothing hand-written sits between bytes and action; the engine calls it inside
one `try`, follows it with `ExpectEnd` and turns the format's exception into the rejection for
`engine:unreadable-payload`. (b) Keep the yes-or-no reader and have each struct wrap the generated reader in
its own `try`: the same `try` written again in every module and every mod, and the engine could not add the
bytes-left-over check for everyone. (c) A second seam beside the old one: two ways to read a payload, which
the code-quality rule forbids.
**Chosen:** (a). The one `catch` is at the boundary untrusted bytes cross and nowhere else; `ExpectEnd` then
refuses bytes after the value for every command type at once, which no struct's own reader was doing.
**To change it later:** The delegate's shape is declared public API, so every module's registration and every
mod's would move with it.

## A23 (T8, 2026-12-10): An order built in code is sent without copying its contents to a new place first
**Question:** With a writer generated into every payload struct, how does a host submit a command when it has
the action's input in hand rather than bytes off a wire, at no bytes allocated?
**Options:** (a) `World.Submit<TInput>(type, slot, tick, sequence, in input, write)`: the host hands in the
struct's generated `Write`, the world writes it into one writer it keeps and the queue copies those bytes in.
One new overload and one delegate; the unknown-type rule is untouched, because a type no module registered
still reaches the world as bytes and is still rejected rather than refused. (b) Store a writer per command
type at registration and look the type up at submit: a nicer call, but `AddCommandType` grows a parameter,
the step's sorted lookup has to move somewhere the world can reach it, and a typed submit of an unknown type
would have to throw where the design says reject. (c) Hand the world's writer out and let the host write into
it before submitting: three lines at every call site and a `Clear` the host must remember.
**Chosen:** (a). Measured at 0 bytes over 10,000 ticks of 16 typed submits a tick with the queue full.
**To change it later:** (b) could be added beside it without moving (a); the overload is declared public API.

## A24 (T8, 2026-12-10): Bytes that are not an order cost about a kilobyte on every machine that runs them
**Question:** The format refuses by throwing, so a payload that does not read back costs one exception on the
tick path. Is that within the goal's "never an exception or an unbounded allocation"?
**Options:** (a) Catch the format's exception at the apply boundary and accept its cost: measured 1,304 bytes
for a payload cut short and 1,288 for bytes of no meaning, over 1,000 commands each, against 0 for a whole
one — bounded, and the same whatever the bytes say, which is what "unbounded" was about. Nothing leaves the
tick as an exception. (b) A reading mode that answers instead of throwing: a second way to read every value of
the format, in another goal's shipped code, against its own "every refusal is one exception".
**Chosen:** (a). The budget that has to hold at 0 bytes is a tick of *valid* commands, a tenth of them
refused by an action's validation; that is what the allocation tests measure and what `engine:command-load`
(T10) must keep submitting. Nothing is read when an order is handed in, so the cost falls where the order runs: every machine
running that world pays about a kilobyte and two and a half millionths of a second for each set of bytes
that is not an order, and whoever sent them pays nothing. A machine fed a thousand such orders in one step
would pay about a megabyte and two and a half thousandths of a second for that step.
**To change it later:** Nothing in this goal; a non-throwing read would be a change to the format itself.

## A25 (T9, 2026-12-10): An order that acts on one thing says where in its contents that thing is named
**Question:** An order's contents can name one of the world's things, and the thing may be gone by the time
the order applies. Where is the check that it is still there, and how does an order type say which thing it
acts on?
**Options:** (a) The type hands in, beside its reader, a one-line pointer to the ID inside its own contents
(`CommandEntityTarget<TInput>`); the engine asks the world whether that thing is alive and refuses the order
with a reason of its own before any pack's code runs. One optional argument on the registration a pack
already makes, nothing to write per pack, and the refusal reads the same for every type. (b) Every pack
checks for itself in its own validation: no engine change, but the same check written again in every pack and
every mod, each with a reason of its own, so a host cannot tell "that thing is gone" from a refusal of the
pack's own making — and the goal asks for the engine's reason. (c) The contents' struct carries the thing's
ID in a fixed place the engine reads: no pointer to hand in, but it dictates what every such struct looks
like and the binary format would have to guarantee the place, which it does not.
**Chosen:** (a). Measured at 0 bytes over 2,000 ticks of orders that name, make and take away things, with
one refused order a tick; the check is one comparison for a type that names nothing.
**To change it later:** The argument is declared public API, so every registration of an order type that
names a thing would move with it; the engine's reason is in command logs, saves and replays from the next
child on.

## A26 (T11, 2026-12-10): A step that fails is run again from the start, with nothing of it left waiting
**Question:** A step can fail partway through: a mod's own code throws, or the step asks the world for more
than it was built to hold. What does the world do with what that step had already started?
**Options:** (a) Everything the failed step had only started is dropped where the step would have ended -
what it told the rest of the step, the orders it had already carried out, the things it had asked to be made
or taken away - so the next step starts the failed one over on a world holding none of it; what the failed
step had already written down stays written. (b) The world refuses to run another step at all once one has
failed, which is simpler to be sure about but makes a single bad step from one mod end the game, and would
leave the orders waiting in the queue forever. (c) Leave it as it was: the failed step's leftovers stay, so
the next step fails on the same limit even when it stays well inside it, and the orders it had carried out
are carried out a second time.
**Chosen:** (a). The world was already built to be gone on with after a failed step (a player's orders are
taken between steps, and what the game shows still reads the last whole step), and (b) would throw that away.
Measured: a step that fails and the step that runs it again cost nothing in memory, and the numbers the
engine reports are the same in two runs of the same failure.
**To change it later:** Little: the drop is in one place, where a step ends. Taking a failed step's writing
back as well needs the saved-state work of the next child, which is where undoing a step belongs.
