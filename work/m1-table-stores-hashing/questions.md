# Questions for the owner

## A1 (plan, 2026-12-09): Proof that needs your PC or the build server is recorded output, not a test
**Question:** Several *Done when* items cannot be proven by a test in the suite: the speed numbers and the
committed baseline on the owner's PC, the byte-form measurements, the gate in `../tradegame-game`, and CI
green on the goal branch. What counts as proof?
**Options:** (a) Run the command and record its output, the machine and the CI run link in progress.md (T1,
T3, T4, T8, T9), as `m1-rng-ids` and `m1-fixed-math` did (their A1). (b) Tests that reach into the sibling
repo, call GitHub or assert a real time: they fail on CI runners and for anyone without that checkout, and
the epic says CI never judges a time on a shared runner.
**Chosen:** (a). The owner can repeat each step from goal.md, *How the owner will check it*.
**To change it later:** Nothing to redo.

## A2 (plan, 2026-12-09): The speed scenario gets its stored baseline once it has its finished shape
**Question:** goal.md's *Approach* puts a first version of `hash-load` in `EngineSuite` during the spike (T1),
so the NativeAOT job reaches the hashing code. The scenario only reaches the shape *Performance* defines in
T4 (a table store written and hashed, plus an unwritten store). When is its baseline recorded?
**Options:** (a) Only in T4, on the final shape. Between T1 and T4, `econ bench engine` on the owner's PC
reports `hash-load` as having no baseline on this branch; tests that run the whole suite give it a baseline
in their own temporary file, as they do for the other scenarios. (b) Record one in T1 and again in T4: the
second is re-recording an existing baseline, which goal.md leaves to the owner, and the first measures a
shape nobody keeps.
**Chosen:** (a). The byte-form option prototypes T1 measures are throwaway code under git-ignored
`tmp/t1/` and are not committed; only the first `hash-load` and its package wiring are. If a check turns out
to need a committed baseline for every engine scenario before T4, T1 parks that as a question instead of
recording.
**To change it later:** Nothing to redo; a baseline can be recorded at any commit.

## A3 (plan, 2026-12-09): The closing checks are spread over the steps, with no step of their own
**Question:** Item 8 of *Done when* (the full check here and in the sibling game repo, CI, the NativeAOT
proof, the determinism analyzers) is a list of gates. The planning rules allow no task that only re-runs
gates, because `finish-goal` confirms the full check and CI once at the end. Where is item 8 proven?
**Options:** (a) Fold each part into the task that causes it: the NativeAOT proof into T1, the three-machine
CI into T1 and T3, the sibling-repo gate, the gate times and the analyzer clause into T9, the last task;
`finish-goal` confirms the full check and CI. (b) A tenth task that re-runs every gate, as `m1-rng-ids` had
(its T18): a whole session for no new behavior.
**Chosen:** (a).
**To change it later:** Nothing to redo; the gates can be run again at any time.

## A4 (plan, 2026-12-09): Steps that need the world and schedule work start out marked as waiting
**Question:** T5 to T9 need `m1-world-schedule` on `main`, and at planning time that branch holds only its
goal. goal.md has each such task merge `origin/main` and mark itself blocked if the work is not there. Should
the plan mark them now?
**Options:** (a) Set `blocked_by` to "waits on `m1-world-schedule` reaching main" at planning: it is true
today, the autopilot skips them without spending a session to find out, and goal.md's *Clearing a wait* rule
clears it at orientation once the work is on `main`. (b) Leave them unblocked: the first session to reach T5
merges, finds nothing and marks it, at the cost of that session.
**Chosen:** (a). This is a wait on another lane, not on the owner: status stays `on-track` while T1 to T4
are workable and becomes `slowed`, not `stuck`, if only waiting tasks are left.
**To change it later:** Nothing to redo; `blocked_by` is cleared by the next session's orientation.

## A5 (T1, 2026-12-09): World data is fingerprinted as it sits in memory, with no copy made first
**Question:** Which bytes does a table store write and hash: design §6's form (a header, then each
column's block as it is in memory) or an encoded form?
**Options:** Measured on `hash-load`'s shape on the owner's PC (progress.md, T1, the decision record):
(a) design §6's form fed to the hash in place, median 1.56 to 1.74 ms a tick; (b) the same bytes copied to
one buffer first, 3.91 to 4.39 ms; (c) every value encoded little-endian one by one, 5.13 to 6.08 ms;
(d) the same row by row, 6.54 to 7.57 ms; (e) varints, 7.35 to 7.78 ms. The budget is 6.9 ms. (a), (b) and
(c) give the same bytes and the same hash on a little-endian machine.
**Chosen:** (a), the design's form, so nothing was parked. The header holds a form version, the column
count, the row count and one type code per column, padded to a multiple of 8; the store's ID is not in
the bytes; a big-endian machine fails loudly instead of writing other bytes; the hash is xxHash3 with
seed 0.
**To change it later:** Every recorded hash, every fixed constant in the tests and, from M2 on, every
save and replay changes with the form. The version field in the header is what makes a later form
possible without misreading this one.

## A6 (T1, 2026-12-09): Table columns hold whole numbers or fixed-point numbers, nothing else yet
**Question:** Which element types may a table column have? goal.md asks for a fixed list holding at
least `long` and `Fixed64`.
**Options:** (a) exactly `long` and `Fixed64`, the two the repo uses: both are 8 bytes with no padding
and the same bytes on every supported machine. (b) Also `int`, `EntityId` and other IDs now: nothing in
this goal uses them, and each needs its own rule for padding its block.
**Chosen:** (a). Any other type throws when the table is created, naming the type and the store (T2).
**To change it later:** Adding a type adds a type code and changes no existing table's bytes or hash.

## A7 (T1, 2026-12-09): A store counts as changed whenever a caller is handed a column to write to
**Question:** How does a store know it was written since its last hash, so an unwritten store is not
hashed again?
**Options:** (a) each call that hands out write access to a column marks the store, and read calls hand
out read-only access and mark nothing: one flag per column handed out. (b) A set call per value: a check
per value in the hot loop. (c) Only the world's declared writes: a store used outside a world would never
be hashed again. (d) Always hash and compare: the cost the skip is there to avoid.
**Chosen:** (a), with the world's declared writes added on top in T6. Outside a world, a caller must take
the write span again after asking for the hash; a write through a span taken before the hash is not seen.
Inside a world that case is T6's to prevent or catch.
**To change it later:** The table store's write calls and T4's tests; no bytes or hashes change.

## A8 (T2, 2026-12-09): A table's columns are listed by type and reached by their number
**Question:** How does a caller declare a table's columns and get at one: by number with the element
type named at the call, through a typed handle per column, or through one pair of calls per element type?
**Options:** Measured (progress.md, T2, the decision record): (a) `Read<T>(column)` and
`Write<T>(column)` with the type checked exactly, 0.50 ns per column handed out; (b) typed handles, 0.49
ns, one more public type and still a run-time check; (c) calls per type, 0.26 ns, two more public members
for every type added later. A whole tick is the same in all three, at 0 bytes.
**Chosen:** (a). A table is made with `new TableStore(id, rowCount, typeof(long), typeof(Fixed64))`;
a wrong column number or a wrong type throws, naming the store.
**To change it later:** The callers of `Read` and `Write` (`hash-load`, TestMod and, later, game code)
would be rewritten; no bytes or hashes change. Typed handles can be added on top without removing this.

## A9 (T3, 2026-12-09): A store hands its data to whatever is collecting it, with no size asked first
**Question:** Through which call does a store give its fixed byte form to a snapshot, a test or a tool?
**Options:** Measured on `hash-load`'s shape (progress.md, T3, the decision record), all at 0 bytes and
within noise of each other (1.3 to 1.5 ms for 32 MB): (a) `WriteBytes(IBufferWriter<byte>)`, .NET's
contract for buffered writing and what its serializers write to; works with a writer that hands out
little at a time and with a form of any size. (b) A byte count and a `Span<byte>` to fill: a second
member, and the whole form in one buffer of at most 2 GB. (c) A `Stream`: an I/O type on a store.
**Chosen:** (a), with `Hash()` beside it on the store interface. The hash is computed over the columns
where they are, not through the writer, and a test holds the two to the same bytes.
**To change it later:** The two interface members and their callers (the tests now; the trail, `hash-load`
and M2's snapshots later). No bytes or hashes change.

## A10 (T3, 2026-12-09): On a machine that orders bytes the other way, a table refuses to be created
**Question:** Where does the engine fail on a big-endian host, so it never writes other bytes?
**Options:** (a) When a table is made: no table exists that could write or hash other bytes, the failure
comes at world build and not in a tick, and the tick pays nothing. (b) Each time the form is written or
hashed: the same message, later, in the middle of a run.
**Chosen:** (a). The exception names the store and the reason. It has no test: no machine the tests run
on is big-endian (every supported target is little-endian), and a seam to fake it would need a way into
internals the repo does not give tests.
**To change it later:** Move one check; nothing else changes.

## A11 (T4, 2026-12-09): A speed test can report its own counts, each as a number under its own name
**Question:** Where in `econ bench --json` does the unwritten store's hash count go, and how does a
scenario hand it over?
**Options:** (progress.md, T4, the decision record) (a) `BenchmarkScenario.Counts`, a dictionary of name
to whole number, carried per scenario as `"counts": {"unwrittenStoreHashCount": 0}`; written by the
generated serializer, and a scenario's name cannot shadow a field of the report. (b) The counts flattened
onto the scenario's object, as Google Benchmark's user counters are: needs boxed or pre-built JSON values
and a check against the report's own field names. (c) One fixed field for this one scenario: nothing a
mod's scenario could use.
**Chosen:** (a). The text report prints `counted <name> <number>`; a scenario that counts nothing has
`"counts": null`.
**To change it later:** `BenchmarkScenario.Counts` (unshipped public API), `ScenarioReport`, the two JSON
report tests and anything that reads `counts` from a report. No hash, baseline or budget changes.

## A12 (T4, 2026-12-09): The big-table speed limit is set at about twice what your PC measured
**Question:** What budget does `engine:hash-load` get, given a provisional median of 6.9 ms?
**Options:** Five Release runs on the owner's PC with other lanes running measured medians of 1.583 to
1.738 ms, 99th percentiles to 1.900 ms and a slowest tick of 1.968 ms, at 0 bytes. (a) The rule
`fixed-math` and `rng-draws` use: median 1.9x the slowest median (3.3 ms), 99th percentile 2.5x the worst
(4.8 ms), slowest tick the frame (6.9 ms). (b) Keep 6.9 / 6.9 / 13.8 ms: four times the measured cost, so
a copy before the hash (3.9 to 4.4 ms, measured in T1) would pass unnoticed.
**Chosen:** (a). Tightened, never loosened. The first baseline (1,675,700 / 1,817,300 / 1,844,600 ns, the
median of five recorded runs) is committed; it was recorded on a busy PC, which the epic allows for a
first baseline.
**To change it later:** Tightening further is a constant and its test. Loosening it, or re-recording the
baseline in a quiet window, is the owner's.

## A13 (T4, 2026-12-09): Every kind of world data counts how often it was really fingerprinted
**Question:** Is the hash count a member of the store interface or of the table store only?
**Options:** (a) `IStateStore.HashCount`: the skip is the design's rule for every store, and the trail
(T7) and the reports hold stores through the interface, so entity storage (`m1-entities`) shows the same
proof. (b) `TableStore.HashCount` only: one member fewer on the interface, and a caller holding a store by
its interface cannot see whether the skip worked.
**Chosen:** (a). A new table starts as written, so its first hash request hashes it and counts 1.
**To change it later:** One interface member and its implementations; no bytes or hashes change.

## A14 (T5, 2026-12-09): A pack asks for a table by name and the world makes it and keeps it
**Question:** Through which call does a module's table store reach the world, and who creates it?
**Options:** (progress.md, T5, the decision record) (a) `ModuleBuilder.AddTableStore(id, rowCount,
columnTypes)` makes the table for the world being built and returns it: two worlds from the same module
objects cannot share a store, and one world-wide list catches two stores under one ID. (b)
`AddStore(IStateStore)`, the module making the store: a module that keeps one in a field shares it between
worlds unnoticed. (c) A part of the module's own (`AddPart`): no member added to `World`, but no other
module's stores are visible to it, so a shared ID is not caught and the world owns nothing.
**Chosen:** (a), with `World.GetStore(id)` giving a store back by its ID as an `IStateStore`. Two stores
under one ID fail the world's load, naming the ID and both modules.
**To change it later:** The callers of `AddTableStore` (the tests now; TestMod and game modules later) and
two unshipped public members. No bytes or hashes change.

## A15 (T6, 2026-12-09): A step lists the data it reads and the data it changes; changing covers reading
**Question:** How does a system declare the stores it reads and writes, and does a write imply a read?
**Options:** (progress.md, T6, the first decision record) (a) two lists of store IDs on
`SystemDeclaration`, `Reads` and `Writes`, beside `After` and `Before`; an ID no module registered fails
the world's load, naming the system, its module and the store. (b) Worked out from the system's parameter
types, as Bevy does: needs reflection or a generator, and `Run(in SystemContext)` has one fixed shape.
(c) Attributes on the system's fields, as Unity's jobs have: reflection again. (d) No declaration, access
asked for at each use: nothing is known before a system runs, so no mark from declared writes. For the
levels: read, write and read-write (flecs) or read and write-that-may-read (Unity).
**Chosen:** (a), with two levels: a store named in `Writes` may be read too.
**To change it later:** Every `SystemDeclaration` that names stores (the tests now; TestMod and game
modules later) and four unshipped public members. A write-only level can be added without changing these.

## A16 (T6, 2026-12-09): Every world checks its steps' data use unless whoever builds it turns that off
**Question:** How is the access check on in Debug builds and every test run and off in `econ bench`'s
Release runs, given that tests and `econ bench` run the same Release-compiled `Economicon.Sim`?
**Options:** (progress.md, T6, the second decision record) (a) `WorldBuilder.ChecksStoreAccess`, on unless
the host says off; `EngineSuite` builds its worlds with it off. Off, a store access costs one comparison
with nothing. (b) A compile switch in `Economicon.Sim`: ruled out by goal.md. (c) A process-wide switch
set for test projects: static state the sim would read, off wherever nobody set it, and one process could
not hold a checking world beside one that does not. (d) A property every host must state: forgetting is a
build error, but a host that states "off" in a test gets no check, and every existing host changes.
**Chosen:** (a). A host that forgets pays a little speed; no host loses the check by forgetting. `econ
bench` measures only Release builds, so the worlds it measures never check; `World.ChecksStoreAccess`
says which a world is.
**To change it later:** One builder property, one world property and `EngineSuite`'s constant.

## A17 (T6, 2026-12-09): World data changes only inside a step that said it would; anyone may look
**Question:** Is a write that reaches a store outside the run of the system granted it made impossible, or
caught, and what may a host do with a world's store between two ticks?
**Options:** (progress.md, T6, the third decision record) (a) Both, by route: a span cannot outlive the
system's run (the compiler refuses a span in a field, a lambda, an array, a box or across an await);
asking a store for write access outside a granted run (another system, a host between ticks) throws in a
checking world; and the stores a system declared to write are marked written when its run ends, so
nothing it did during the run leaves an old hash. A host may read between ticks. (b) Check every value
written: a check per element in the hot loop, and no column as a span. (c) Hash every store at every
hash tick: gives up the skip the design asks for. (d) Hand out a copy and commit it when the run ends: a
32 MB copy per tick on `hash-load`'s shape.
**Chosen:** (a). A module fills its stores while it registers, before the world owns them; after that a
write comes from a system. With the check off the store's own write call still marks it; only a host that
takes a write span and uses it after a later hash is unseen, and the same code throws under the check.
Unsafe code that keeps a raw pointer is outside both.
**To change it later:** Letting a host write between ticks is one condition in `SystemStoreAccess` and one
test.

## A18 (T7, 2026-12-09): The fingerprint record is read one entry at a time, oldest step first
**Question:** How does the world keep every store's hash at every hash tick, and how is it read in one
fixed order?
**Options:** Measured (progress.md, T7, the first decision record), time to record one hash tick of 32
stores and the memory for 256 hash ticks: (a) one tick number per hash tick and one hash per store, 13
ns and 68 KB; (b) an array of whole entries, 276 ns and 393 KB; (c) a ring per store, 28 ns and 131 KB;
(d) a map keyed by tick, which allocates and has no order.
**Chosen:** (a), read through `World.HashTrail`: a count and an entry (tick, store ID, hash) by index.
The oldest hash tick held comes first; within a tick the stores are in ordinal ID order, whatever order
their modules registered them in.
**To change it later:** `HashTrail`'s inside changes freely; changing the read or the order changes its
callers (the tests now; the report fields, TestMod and M2's tools later). No hash changes.

## A19 (T7, 2026-12-09): A world keeps its latest 256 fingerprinted steps unless its builder says otherwise
**Question:** What is the trail's capacity when the host names none?
**Options:** (progress.md, T7, the first decision record) (a) 32 hash ticks, what GGRS keeps for a live
peer: less than the 100 ticks this goal's own comparison of two worlds runs. (b) 256: 2 KB a store. (c)
4,096: 32 KB a store, 8 MB for a world of 256 stores, for each of many worlds in one process.
**Chosen:** (b). `WorldBuilder.HashTickCapacity` is the host's number; fewer than 1, or more than one
array can hold for the world's stores, fails the world's load.
**To change it later:** One constant and its test.

## A20 (T7, 2026-12-09): Fingerprints taken every few steps start at step 0 and are taken as a step ends
**Question:** With a hash interval above 1, which ticks are hash ticks, and when in a tick are the
hashes taken?
**Options:** (progress.md, T7, the second decision record) Which ticks: (a) the tick's number is a
multiple of the interval, tick 0 first (0 A.D. decides from the turn number too); (b) a count since the
last hash (GGRS): more state for a save to hold; (c) after every N ticks run: the first tick goes
unhashed. When: (a) at the close of the tick, after the last system; (b) an engine system in the
`Publish` phase, which a module's own `Publish` system could run after.
**Chosen:** (a) and (a). An entry carries the number of the tick that just ran.
**To change it later:** One condition in `World.Advance` and the interval test; recorded trails of runs
with an interval above 1 would hold other ticks. No hash changes.

## A21 (T8, 2026-12-09): A world's overall fingerprint is made from its data's fingerprints, in name order
**Question:** How are the store hashes of the latest hash tick combined into the final state hash?
**Options:** (progress.md, T8, the first decision record) (a) xxHash3, seed 0, over the hashes as eight
little-endian bytes each, in the trail's order: one call over a run the trail already holds, 0 bytes, and
any xxHash3 tool reaches the same number from the trail's entries. (b) A sum or exclusive-or: the same
number when two stores hold each other's values, which a test here shows (a) tells apart. (c) The store
IDs hashed in with the hashes, as a Git tree hashes names with child hashes: a renamed store changes the
number, but the IDs have to be encoded on every call or kept as bytes. (d) One hash stream over every
store's bytes, as 0 A.D. hashes its whole state: hashes unwritten stores again, which the goal rules out.
**Chosen:** (a), given by `World.FinalStateHash()`. Which stores a world has is the module list's job to
say, not this number's: two worlds with different store IDs and the same store hashes give the same
number, and their trails name the stores.
**To change it later:** One method in `HashTrail` and its tests; every recorded final state hash changes,
no store hash and no trail entry does.

## A22 (T8, 2026-12-09): Reports list each piece of world data with its fingerprint, in name order
**Question:** What are the names and shape of the report fields for a world's hashes?
**Options:** (progress.md, T8, the second decision record) (a) `finalStateHash`, a string, and
`storeHashes`, an array of `{"store": "<pack:name>", "hash": "0x..."}` in the trail's order, as `systems`
is an array in run order. (b) `storeHashes` as an object keyed by store ID: a lookup without a search,
but RFC 8259 calls an object's members unordered, and the order is what the final hash is combined in.
(c) Both under one `stateHashes` object: one more level for a reader and nothing gained.
**Chosen:** (a). Both fields are `null` for a scenario that runs no world; a world with no stores gives
the hash of no bytes and an empty array. The text report gives one line: the final state hash and how
many stores. A scenario hands them over through `BenchmarkScenario.StateHashes`, filled by
`WorldStateHashes.Of(world)`, the same for the engine's scenarios and a mod's.
**To change it later:** `ScenarioReport`, `StoreHashReport` and three tests; readers of the JSON change.

## A23 (T8, 2026-12-09): A world gives no overall fingerprint until it has fingerprinted its data once
**Question:** What does `World.FinalStateHash()` give before the world has closed a hash tick?
**Options:** (a) Fail with `InvalidOperationException` saying the world has closed no hash tick. (b) Hash
the stores there and then: a hash taken between ticks that no trail entry backs, and a second place that
hashes. (c) Return 0: a number that looks like a hash and compares equal between any two new worlds.
**Chosen:** (a). Tick 0 is always a hash tick, so one `Advance` is enough. Between hash ticks the number
stays the latest hash tick's.
**To change it later:** One condition and one test.

## A24 (T9, 2026-12-09): The test mod keeps its own world data in a part separate from its workshop
**Question:** Where in TestMod do the table store and its system live, and how does TestMod bring a system
that writes a store it did not declare?
**Options:** (a) A second module, `StockroomModule`, with no dependency, whose one system is registered
without its declared write when the module is built with `declaresItsWrite: false`. A test builds a world
from it alone, and the workshop's existing tests (exact zone, line and metric counts of an `econ diag` run)
are untouched. (b) The store and system added to `WorkshopModule`: every `econ diag` run with the mod gains
a system and a store, so seven existing tests' expectations would be rewritten for no gain. (c) A second,
separate module holding the undeclared writer: a module cannot reach a store another module registered, so
it could not write the stockroom at all.
**Chosen:** (a). The undeclared writer is the same system with the declaration left out, which is exactly
the mistake a mod makes; the switch is a constructor argument of test-only code under `testmods/`.
**To change it later:** One file in TestMod and one test file; nothing in the engine.
