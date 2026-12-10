# Questions for the owner

## A1 (plan, 2026-12-09): Proof that needs your PC or the build server is recorded output, not a test
**Question:** Several *Done when* items cannot be proven by a test in the suite: the speed numbers and the
committed baseline on the owner's PC, the spike's measurements, `diag-load` against its stored baseline, the
gate in `../tradegame-game`, and CI green on the goal branch. What counts as proof?
**Options:** (a) Run the command and record its output, the machine and the CI run link in progress.md (T1,
T7, T8, T9, T10), as `m1-table-stores-hashing`, `m1-rng-ids` and `m1-fixed-math` did (their A1). (b) Tests
that reach into the sibling repo, call GitHub or assert a real time: they fail on CI runners and for anyone
without that checkout, and the epic says CI never judges a time on a shared runner.
**Chosen:** (a). The owner can repeat each step from goal.md, *How the owner will check it*.
**To change it later:** Nothing to redo.

## A2 (plan, 2026-12-09): Things are visited in ID order within each kind, and the kinds in one fixed order
**Question:** Design §4.3 says entity storage is "iterated in stable entity ID order". What order does a
query that spans several archetype tables give?
**Options:** (a) Ascending `EntityId` within each archetype table, and the tables in one fixed order derived
from component IDs alone (goal.md, *Decisions already made*). Each table stays a dense run a loop walks
straight through, and `m1-jobs` can cut it into fixed-size chunks. (b) One global ascending `EntityId` order
across all tables: every query over more than one archetype becomes a merge of the tables row by row, which
breaks the dense loop and the chunking, for an order no system in this goal needs.
**Chosen:** (a), as goal.md decides; recorded here because it fixes the visit order every game and mod system
will see. T1's decision record defines the table order and T3 proves it.
**To change it later:** A merged query could be added beside the per-table one without changing stored
state or hashes; systems written against the per-table order would have to be checked for relying on it.

## A3 (plan, 2026-12-09): The closing checks are spread over the steps, with no step of their own
**Question:** The last *Done when* item (the full check here and in the sibling game repo, the determinism
analyzers, CI's three OS jobs and the NativeAOT job) is a list of gates. The planning rules allow no task
that only re-runs gates, because `finish-goal` confirms the full check and CI once at the end. Where is it
proven?
**Options:** (a) Fold each part into the task that causes it: the three-machine CI into T7 (the pinned trail
value), the NativeAOT job into T9 (the scenario is how `econ` reaches the entity code), the sibling-repo
gate, the analyzers and the gate times into T10, the last task; `finish-goal` confirms the full check and
CI. (b) An eleventh task that re-runs every gate: a whole session for no new behavior.
**Chosen:** (a).
**To change it later:** Nothing to redo; the gates can be run again at any time.

## A4 (plan, 2026-12-09): The speed scenario gets its stored baseline once, in its finished shape
**Question:** T1 measures candidate table layouts on `entity-load`'s shape long before the scenario exists
in `EngineSuite` (T9). Is anything from the spike committed or given a baseline?
**Options:** (a) The spike's prototypes are throwaway code under git-ignored `tmp/`; only the decision
records with their numbers are committed. `engine:entity-load` enters `EngineSuite` in T9, on the real
world, schedule, command buffers and hashing, and its first baseline is recorded there. (b) Commit a first
scenario in T1 and record a baseline then: T9 would have to record it again on the finished shape, which is
re-recording an existing baseline (the owner's decision), and the first one measures code nobody keeps.
**Chosen:** (a). The NativeAOT job first reaches the entity code in T9; until then the trim and AOT analyzers
(`IsAotCompatible` in `quality/Economicon.props`, warnings as errors) hold `Economicon.Sim` to code that
build accepts.
**To change it later:** Nothing to redo; a baseline can be recorded at any commit.

## A5 (plan, 2026-12-09): Game and mod code cannot run in the moment things are added and removed
**Question:** goal.md says no system runs in `ApplyStructuralChanges` and registering one there fails the
world build. `m1-world-schedule` shipped that refusal for a module's system (`Schedule.cs`, tested by
`WorldBuilderSystemErrorTests`), but it lets a world part add an engine step in that phase
(`WorldPartBuilder.AddStep`). Is the shipped refusal the one goal.md asks for?
**Options:** (a) Yes: goal.md says the existing test covers the clause if `m1-world-schedule` already
refuses it, and to follow what that lane shipped. A module's or a mod's system is refused; a part's engine
step stays allowed. T4's decision record says where the world applies the buffers relative to such steps.
(b) Also refuse a part's step there: that removes a capability `m1-world-schedule` shipped and tested
(`WorldPartTests`), which this goal was not asked to change.
**Chosen:** (a).
**To change it later:** Refusing part steps in that phase later is one check in `Schedule.cs` and a rewrite
of the part test that uses it; where the buffers are applied would not move.

## A6 (T1, 2026-12-09): Each kind of thing is kept in ID order in memory, re-sorted once per step
**Question:** Which storage layout keeps every archetype table in ascending `EntityId` order when new
entities land on low reused slots, inside `entity-load`'s 1 ms median?
**Options:** (a) Every column kept sorted, with one batched in-place merge per table at
`ApplyStructuralChanges` and a `slot -> (table, row)` array: 249 to 612 µs a tick in the spike, 0 bytes,
lookup 5.5 to 9.1 ns. (b) Rows that never move plus a sorted index: 448 to 1,510 µs, because iteration and a
fixed byte form for the hash both go through the index. (c) The same as (a) without the array: as fast per
tick, but a lookup is 78 to 105 ns. Numbers, commands and sources: progress.md, T1.
**Chosen:** (a). Its cost grows with the size of a table that changed, not with how many entities changed:
at 1,000,000 entities a tick with any spawn or removal is 3 to 4 ms in the spike (hashing included), against
0.4 to 0.6 ms at this goal's 100,000.
**To change it later:** The layout is internal to the tables. The component, query and command buffer calls,
the visit order and the hashed bytes do not depend on it, so another layout (for example blocks with slack
for very large tables) replaces the table internals and their tests, not game or mod code.

## A7 (T2, 2026-12-09): Kinds of things are declared up front; a thing's data is whole numbers and IDs
**Question:** What do game and mod code write to give entities data: which types a component may be, how the
set of components an entity has is named, and how a value is reached?
**Options:** (a) A module registers each component under an ID (`AddComponent<T>`) and each set of
components entities may have (`AddArchetype`), both while the world is built; a value is read and written by
entity ID through the component (`Read`, `Write`). A component is a whole number, a `Fixed64`, an `EntityId`,
or a struct of those in declared order with no padding; anything else fails the load with a message saying
what to change. (b) Any unmanaged struct, and the set of components decided by each spawn call: less to
write, but a padded struct or a `double` would make two machines disagree with nothing to say why, tables
would appear mid-run, and a spawn would have to search for its table. Evidence and sources: progress.md, T2.
**Chosen:** (a). The query (T3) and the spawn and remove calls (T4) join this shape as they are built.
**To change it later:** Widening the list of types (nested structs, enums) breaks nobody. Letting a spawn
name its components without a registered archetype could be added beside `AddArchetype`. Renaming or
reshaping `Component<T>`, `Read` and `Write` would touch every system that uses them, so it is cheapest
before games are written against them.

## A8 (T3, 2026-12-09): Game code visits things one kind at a time, as plain lists of their data
**Question:** How does a system visit the entities that have a set of components?
**Options:** (a) A module registers a query for the set while the world is built (`AddQuery`); a `foreach`
over it gives each matching archetype table in turn as `EntityRows` (the IDs in ascending order), and
`component.Read(rows)` or `Write(rows)` gives that table's values as a span, which the system loops over
itself: 20 µs for 100,000 values. (b) A callback the engine calls once per entity: less to write, 99 µs,
and a delegate call per entity. (c) Reading each entity by ID: 426 µs. Numbers and sources: progress.md, T3.
**Chosen:** (a). It joins A7's shape. A table with no entity is skipped, and a query of no components
visits every entity.
**To change it later:** A per-entity form could be added on top of this one without changing it. Renaming
or reshaping `EntityQuery`, `EntityRows` or the span calls would touch every system that loops over
entities, so it is cheapest before games are written against them.

## A9 (T3, 2026-12-09): Asking for the data of a thing that is gone is an error that names it
**Question:** What does reading or writing a component by `EntityId` do when the entity is not alive (it
was removed, its slot was reused, or the ID is the default one)?
**Options:** (a) It fails with an error naming the entity. (b) A second call that answers "not alive"
without failing, as Unity's lookup has, for systems that keep IDs of entities that may have gone. (c) It
gives back an empty value: a silent wrong answer.
**Chosen:** (a), which is what T2 built. Nothing in this goal keeps an ID that may have gone (systems reach
entities through a query, which hands out only live ones), so (b) is a follow-up, to be added beside (a).
**To change it later:** Adding the reporting call changes no existing code.

## A10 (T4, 2026-12-09): Game code asks for a new thing and sets its data; its ID comes when the step applies it
**Question:** What do game and mod systems call to spawn and remove entities, and what do they hold for an
entity that does not exist yet?
**Options:** (a) `context.Spawn(archetype)` gives a `NewEntity` that only takes starting values
(`Set(component, value)`) and cannot be kept past the system's run; `context.Remove(id)`. The entity gets
its `EntityId` when the world applies the tick's changes, so a system cannot store the ID of an entity it
spawned in the same tick. (b) The same with a placeholder ID the engine patches into other components at
apply, as Unity does: needs the engine to know which fields hold IDs. (c) The real ID at once, as flecs
does: the IDs would then follow the order code recorded in, which stops being the same on every machine
once systems record from several threads. Sources: progress.md, T4.
**Chosen:** (a). It joins A7's and A8's shape. A system's new entities take their IDs after that system's
removals, so replacing entities reuses the slots just freed.
**To change it later:** (b) can be added on top without changing these calls. Moving to (c), or renaming
`Spawn`, `Remove`, `NewEntity` or `Set`, would touch every system that spawns or removes, so it is cheapest
before games are written against them.

## A11 (T4, 2026-12-09): Things are added and removed at the start of the engine's own moment in each step
**Question:** A part's engine step may run in `ApplyStructuralChanges` (A5). Does it run before or after
the spawns and removals are applied?
**Options:** (a) The world applies them where the phase begins, so a step there and every `Publish` system
see the changed world. (b) Where the phase ends: a step would see the unchanged world. (c) As a scheduled
engine system of its own: every existing world would gain a system in its run order and reports.
**Chosen:** (a). A command recorded after that point waits for the next tick as built; T5 decides whether
that stands.
**To change it later:** One place in `World.Advance` and one test; any part's step written to react to
the changed world would have to move.

## A12 (T4, 2026-12-09): The list of pending adds and removals grows when it fills; it never refuses one
**Question:** What does a full command buffer do?
**Options:** (a) It doubles; the host passes the starting size (`WorldBuilder.StartingEntityCommands`), so
a host that knows its churn keeps the growing out of play. (b) A hard limit that fails the tick naming the
system and the capacity.
**Chosen:** (a), as the tables and the allocator already do.
**To change it later:** A limit could be added as a second setting without changing any call.
## A13 (T5, 2026-12-09): Removing the same thing twice in one step removes it once
**Question:** What do two removals of one entity in one tick do, recorded by one system or by two?
**Options:** (a) The entity is removed once and the later removal is dropped, as flecs does; a new entity
that took its slot in between is not touched. (b) An error, as Unity's command buffer gives: two systems
with their own reasons to remove an entity cannot see each other's commands, so every game would need its
own "about to go" marker to avoid it. (c) A warning, as Bevy gives: noise for a normal situation.
Sources: progress.md, T5.
**Chosen:** (a).
**To change it later:** One check where the world applies the commands; systems written to rely on a
double removal being harmless would have to be found.

## A14 (T5, 2026-12-09): Removing a thing that is already gone fails at once, in the code that asked
**Question:** Where does removing an entity that is not alive (the default ID, never spawned, removed in an
earlier tick) fail, and what is left of the world?
**Options:** (a) At `context.Remove`, with an error naming the entity, the system and the tick, and the
faulty system on the stack; nothing has been applied, and the tick is not counted. (b) When the world
applies the tick's commands: no system on the stack, and the world would have to check the whole batch
before changing anything.
**Chosen:** (a). An entity alive when its removal is recorded is still alive when the world applies it,
except for A13's double removal, so nothing is missed.
**To change it later:** Moving the check is internal. Making it report instead of fail would change what
systems rely on.

## A15 (T5, 2026-12-09): Game code that runs after things are added and removed cannot add or remove any
**Question:** What does a spawn or removal recorded by a `Publish` system (or a part's step in the engine's
own phase) do?
**Options:** (a) It is refused with an error naming the system and the tick. Between two ticks nothing is
pending, so the hashes cover the whole world and a save has no half-made entities to store. (b) It is
applied in the next tick, as T4 first built it: state outside the hashes at every tick's end, and pending
commands in every save.
**Chosen:** (a). It replaces the last sentence of A11.
**To change it later:** Allowing it later breaks no existing system; it would need the pending commands
hashed and saved.

## A16 (T6, 2026-12-09): A kind of data's fingerprint covers which thing holds each value, not only the values
**Question:** Which bytes does an entity component hash and write, and how are padding bytes kept out?
**Options:** (a) Per archetype table that has the component: the row count, the entity IDs, then the values,
each hashed where it lies: 68 µs for three components of 100,000 entities. Padded types stay refused at
registration (A7). (b) Values only, with the IDs of each table as a store of their own: 51 µs, but a
component's bytes would not say whose each value is, and the world would have stores no module registered.
(c) (ID, value) records copied out: 292 to 331 µs. Writing values field by field to tolerate padding: three
to four times the cost. Numbers: progress.md, T6.
**Chosen:** (a), as version 1 of a form of its own beside the table store's.
**To change it later:** A new form is a new version number; every stored hash and every test constant of a
component changes with it. Nothing saves these bytes before M2.

## A17 (T6, 2026-12-09): Every world keeps its ID bookkeeping as a built-in store that no mod can replace
**Question:** Where is the `EntityIdAllocator`'s state in the hash trail, and in which bytes?
**Options:** (a) A store every world has, under the engine's ID `engine:entity-ids`: each slot's reuse
counter and the free slots in the order they will be handed out; 8 to 11 µs at 100,000 slots. A module's
store under that ID fails the load. (b) The allocator's arrays as they lie in memory: 20 µs, and two worlds
in the same state could differ. (c) Folded into each component's bytes: slots no entity uses belong to no
component.
**Chosen:** (a). Every world's trail, final state hash and bench report therefore list one store more, also
in worlds with no entities.
**To change it later:** Renaming the store or changing its bytes changes every world's final state hash and
the test constants that pin it; nothing else reads them yet.
## A18 (T7, 2026-12-09): Code that adds or removes a thing says up front it may change that kind of data
**Question:** What must a system have declared to spawn or remove an entity, and where does the refusal
happen when it did not?
**Options:** (a) It must name every kind of data the thing carries among the ones it may change, and the
refusal comes from the call that asks for the spawn or the removal, inside that code's own run, naming it.
The same set is already what a spawn or a removal makes stale for the world's fingerprint (A16), so there is
one list, not two. (b) A list of its own for the things a system adds and removes: more exact, but a second
kind of declaration for mod authors to fill in and two answers to "may this code change this data" for
threading to reconcile later. (c) Refuse it in the moment the world applies the changes: no code is running
then, so the message could not name the one at fault. Evidence: progress.md, T7.
**Chosen:** (a). Declaring the data only to read is not enough, and nothing of that step has been applied
when it fails. Checks run in development and in tests; the speed runs and the build players get have them
off, so this costs nothing in play.
**To change it later:** (b) could be added beside it; code written against (a) would keep working, and the
messages and their tests would change.

## A19 (T8, 2026-12-09): A log message says which thing it is about, for as long as the code says so
**Question:** How does code say which thing a log message is about, and what does a message about nothing in
particular say instead?
**Options:** (a) The code marks a stretch of its work as being about one thing (`context.LogAbout(entity)`),
and every message written in that stretch carries that thing; outside it the field is empty. The engine
clears it before the next piece of code runs, so no message can end up about the wrong thing, and a loop over
100,000 things that logs nothing pays nothing. (b) Every log call names the thing itself: the same cost, but
every message a mod author writes, and every one the build writes for them, grows a field they have to fill
in. (c) Code sets and clears the field by hand: one mistake and every later message is about the wrong thing.
Sizes and sources: progress.md, T8.
**Chosen:** (a), with the empty field for "about nothing in particular", which is what a message between two
steps already says about which code wrote it.
**To change it later:** (b) could be added beside it without changing (a). Renaming `LogAbout` or
`ForEntity`, or changing the empty field to something else, would touch every system that logs about a thing
and every test and tool that reads log lines.
