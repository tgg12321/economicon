# Questions for the owner

## A1 (T2, 2026-12-16): A diff that found differences ends with the same code as a failed check

**Question.** Which exit code does `econ diff` give when it lists differences, and which does `econ bisect`
give when it finds a divergence? goal.md leaves both to the agents.

**Options.** A new code of their own (the CLI already has 4 for "nothing of that name"), or the existing
check-failure code 1 that the design doc gives for a check that did not pass.

**Chosen.** Code 1 for both. The design doc's CLI section fixes 0 ok, 1 check failure, 2 usage, 3 engine
error, and a diff that lists differences or a bisect that found a divergence is a check failure, not a tool
failure. Both stay documented in `econ help --json` with a test per code.

**Cost to change.** Small: one constant and the help golden, plus the exit-code tests.

## A2 (T2, 2026-12-16): The diff lists twenty differences a page by default

**Question.** What is the diff listing's default page size and largest page?

**Chosen.** The same limits the state query already uses in the CLI (default 20), so paging through a diff
behaves like paging through a store and no new number appears in the output.

**Cost to change.** One line, and the `--json` golden.

## A3 (T3, 2026-12-16): The desync demo is told what to plant by an order in the scenario file

**Question.** Scenario files carry no per-module settings today (only a module id and version), so the demo's
one setting with three values needs somewhere to live.

**Options.** A new scenario setting beside the existing ones (checkpoint interval, page size and the rest), a
scenario command queued for a tick, or a tunable set at start.

**Chosen.** A scenario command. The settings route cannot reach a module at all: `ScenarioSettings` is a
closed set of engine numbers and `ModuleCatalog` makes every module from an argument-less `Func<IModule>`
(`src/Economicon.Cli/ModuleCatalog.cs:27,46-53`), so carrying the demo's value there would mean a
demo-specific field in the engine's own settings block *and* a new construction contract for every module. A
tunable is hashed in the world's trail like any store, so setting it at tick 0 would make the trails differ
from the first checkpoint and the demo would no longer show a difference that starts at one tick. A command
costs nothing beyond the module, is what `turn-order` already does, is not world state itself, and is
replayed from the run's own command log. T2's earlier lean towards a setting was recorded before the catalog
was read.

**Cost to change.** Small: the payload and the one command line of each of the three files.

## A4 (T1, 2026-12-16): An added or removed entity is named once per store that differs over it

**Question.** When one saved world holds an entity the other does not, which stores list it? Only the entity
registry, only the components that hold it, or every store?

**Options.** (a) The registry alone: one line per entity, but a reader cannot see which parts of the entity
the other world is missing. (b) The registry plus every component that holds it: one line per store that
genuinely differs over that entity, so the registry says it exists and each component says what it carried.
(c) Every store, including those that never held it: lines about stores that do not differ.

**Chosen.** (b). The registry line comes from the two allocators' reuse counters, read by slot rather than by
table row because two worlds that parted ways put the same entity in different rows; each component that
holds the entity adds its own line. (c) was rejected because a store that never held the entity does not
differ, and a diff that lists it would be wrong about where the change is. One added entity carrying one
component therefore shows as two lines.

**To change it later:** small — the entity branch of the walk and the per-entity tests.

## A5 (T5, 2026-12-16): The search starts at each run's first tick, not at the checkpoint before the break

**Question.** The checkpoint trails bound the break to one interval. Should the per-tick comparison start at
that interval's first tick, or at tick zero of each run?

**Options.** (a) Start at the interval's first tick: fewer ticks compared, but the runs still have to be
simulated from their start to get there, so nothing is saved — the ticks before the interval are simulated
either way, just not compared. (b) Start at each run's first tick: the same simulation work, every tick of it
compared, so a difference that appears and heals again inside an earlier interval is still found and reported
at the tick it first appeared.

**Chosen.** (b). Comparing a tick costs one hash per store on two worlds that were going to be stepped anyway,
and it makes the answer the true first differing tick rather than the first differing tick inside the interval
the checkpoints pointed at. The report still says which interval the checkpoints narrowed it to, so a reader
can see both. A healed difference is exactly the kind of bug a bisect is for: the checkpoints would show
agreement at both ends and nothing in between.

**To change it later.** One comparison start in `RunDivergence.Between` and the tests that assert the ticks
each run was re-simulated; the reported interval would not change.

## A6 (T6, 2026-12-16): Both worlds at the splitting tick are written where you point, as two save files

**Question.** How does a caller get the two worlds as they stood at the first differing tick, when the
comparison owns them and disposes them with the playback?

**Options.** Return them from `RunDivergence.Between` (the caller would hold two worlds the playback has
already disposed); hand the caller a callback at the moment both stand at the tick (one seam, nothing
outlives the playback); write the files inside `RunDivergence` itself (the persistence layer would have to
know about folders, names and the CLI's options).

**Chosen.** An optional `Action<long, World, World>? atTheSplit` on `Between`, called once with the tick and
both worlds where the runs part ways and not at all where they agree. `econ bisect --snapshots <folder>`
passes a callback that writes `snapshot-first-tick<N>.esnap` and `snapshot-second-tick<N>.esnap` there, which
`econ diff` and `econ inspect` read like any other save. The folder is created before either recording is
read, so a path that cannot hold the worlds is answered as the usage error it is.

**To change it later.** The parameter is optional, so dropping or replacing it touches `RunDivergence`, the
declared public API, the three snapshot tests and the `--snapshots` option; nothing else calls it.

## A7 (T8, 2026-12-16): The bisect count is reported as a number the comparison counts, not a fixed 2

**Question.** The goal asks a bisect to report "how many re-simulations it started". Should that be a
constant the report states (a bisect always plays two runs), or a count the comparison keeps as it builds
each playback?

**Options.** A constant (nothing to keep, but the report would claim two even where the trails agree and no
run is played at all, and a second pass added later would go unreported until someone remembered the
constant); a count incremented where the playbacks are built (one small private helper, and the number is
always the number of playbacks that really happened).

**Chosen.** The count. `RunDivergence.Between` builds every playback through one private `ReSimulated`
helper that increments it, so the reported figure cannot drift from what the code does: where the trails
agree the report says 0 and where they part ways it says 2. The two falsification experiments below show a
third playback and a mis-counted one both fail the tests.

**To change it later.** It is one `int` property on `RunDivergence`, one line of `econ bisect` text, one JSON
field and its golden; the count tests assert it exactly, so they would be rewritten too.
