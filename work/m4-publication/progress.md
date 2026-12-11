# Progress

## Planned 8 tasks (2026-12-11)

`work/m4-publication/plan.json` holds the goal's eight *Done when* items verbatim as its outcomes and eight
tasks over them, one task per item. Each task is a vertical slice that leaves the repo green: the hand-over,
then the float boundary, then publications over table stores, then subscriptions with previous values, then
the proofs that publishing changes nothing, then the mod, then entities, then the scenario and its budget.

**No task is blocked.** `origin/main` at `4ecb488` already carries every lane this goal waits on
(goal.md, *Waiting on other lanes*):

- `m1-table-stores-hashing`: `TableStore`, `IStateStore`, `SystemStoreAccess` with declared reads and writes,
  and `HashTrail` are all in `src/Economicon.Sim`. Items 3 to 5 are free to start.
- `m1-entities`: `EntityTables`, `ArchetypeTable`, `EntityQuery`, `EntityRows`, `Component<T>` and
  `EntityCommands` are there too, and `Component<T>.Read(EntityRows)` already gives one contiguous
  `ReadOnlySpan<T>` per archetype table in ascending entity ID order. Items 6 and 7 are free to start.
- `m1-acceptance`: `CoreLoadModule` is on `main` with `ScenarioEntities = 100_000`, four archetypes and
  1,000 spawns and removals a tick, and `EngineSuite.CoreLoad.cs` already runs it as `engine:core-load`. So
  `publish-load` (T8) publishes components of `core-load`'s own entities rather than building the shape
  itself; the decision record in T8 names which components.

So `blocked_by` is null on every task and the first session starts at T1.

**Where the risky parts sit** (goal.md, *Risks and unknowns*):

- Torn reads and memory ordering are T1, the first task: its 100,000 hand-over stress test is a fast test, so
  the three OS jobs (Windows x64, Linux x64, macOS ARM64) run it on every push from the first commit of the
  goal, and ARM64's weaker ordering is checked before anything is built on the scheme.
- The float boundary under ECON0100 is T2, the second task, as *Approach* step 2 asks. Read this session,
  `src/Economicon.Analyzers/FloatingPointInSource.cs` and `FloatingPointType.cs` say what the rule admits: an
  explicit conversion operator's own declaration passes and nothing else does, and `float` or `double` is
  caught wherever it is named, as an array element, a pointer target or a type argument, and in any struct
  that holds one. A type parameter is not, which is what makes a hand-over generic over the reader's own
  element type the shape to try first. If no shape fits, T2 parks the owner question and T3 to T8 go on with
  unconverted values.
- Copy cost at 100,000 rows with previous values is measured in T5, before entities land in T7, so the 0.5 ms
  budget is known to be reachable before the scenario is written (*Approach* step 3).
- Previous values when ticks are skipped and buffer growth are T4 and T7 respectively, each with the test the
  goal names.

**Files outside src and tests these tasks expect to touch**, each the agent's to change with a one-line
reason here when it happens (workflow doc, *Settings and test changes are yours, with a reason*):
`src/Economicon.Core/PublicAPI.Unshipped.txt` and `src/Economicon.Sim/PublicAPI.Unshipped.txt` (declared
public API), `Economicon.slnx` and a new `testmods/TestMod.Presentation/PublicAPI.*.txt` (T6), and
`benchmarks/baselines.jsonl` (T8's first baseline, a new scenario's line and no existing one re-recorded).
No task needs a process file.

Two planning assumptions are logged in `questions.md` (A1, A2).

## T1 (2026-12-11): the hand-over that never waits

`PublicationHandover<T>` and `PublishedRows<T>` in `src/Economicon.Sim` hand each finished publication from
the sim thread to one reader on another thread, through buffers the reader's side owns. The sim fills
`RowsToFill()` and calls `Publish(tick, rowCount)`; the reader calls `TryTake(out var publication)` and
`Release()`. `MinimumBufferCount` is 3 and a smaller count throws, naming the three buffers the scheme needs.
`SimWaits` and `ReaderWaits` are on the public API and are 0 by construction (see the decision record).

### Decision: how a finished publication crosses from the sim thread to a reader (T1, 2026-12-11)

**Options:**

- **A triple buffer swapped with one atomic exchange.** The sim fills one buffer, one field holds the newest
  finished publication with a bit saying nobody has taken it, and the reader holds one. A publish is one
  `Interlocked.Exchange` that puts the filled buffer's index in and takes back whatever was there; a take is
  one acquire read of that field and, only when it holds an untaken publication, one `Interlocked.Exchange`
  that puts the reader's own buffer back. Neither side has a lock, a loop or a retry, so neither can be
  delayed by the other: Rust's `triple_buffer` crate, which is the same algorithm (`back_info` packs a
  2-bit index and a dirty bit; `publish()` and `update()` are each a single `swap(..., AcqRel)`), calls it
  "bounded wait-free" and says "no deadlock, livelock, or thread scheduling induced slowdown is possible".
  Measured here (see below): 33.4 us median publish at `publish-load`'s size, both wait counts 0.
- **A sequence lock.** One shared payload and a counter the writer makes odd while it writes. The reader
  copies the rows out and re-reads the counter, and where the writer changed them in between it has nothing
  to do but read again: the kernel's own documentation says "If the sequence count has changed between the
  start and the end of the critical section, the reader must retry", and names "seqlock_t lockless readers
  starvation (too much retry loops)" as a thing callers work around. Item 1 counts a retry as a wait, so this
  cannot meet the goal whatever it measures - and at this payload size it does not even deliver: measured
  here, over the same 2,000 publications of 100,000 rows, the reader finished **0** reads while the sim was
  publishing and threw away **311,680,898**, because a 1.6 MB copy never fits between two writes of a writer
  that publishes continuously. Its writes also cost 148.5 us against the exchange scheme's 33.4 us, 4.4
  times as much, because reader and writer share the one payload rather than each owning a buffer.

**Sources:**

- https://github.com/dotnet/runtime/blob/main/docs/design/specs/Memory-model.md - the .NET memory model.
  "Full-fence operations have "full-fence semantics" - effects of reads and writes must be observable no
  later or no earlier than a full-fence operation" "according to their relative program order", and
  `System.Threading.Interlocked` methods are listed as full-fence operations. Volatile reads have acquire
  semantics: "no read or write that is later in the program order may be speculatively executed ahead of a
  volatile read." Of the hardware: "x64 is TSO, which is stronger" than release consistency, and other
  platforms "provide means to implement release consistency via fencing operations". The document does not
  name ARM64, so the ordering this scheme relies on is taken from the Interlocked and Volatile guarantees,
  which hold on every supported platform, and the stress test runs on macOS ARM64 in CI to check it there.
- https://docs.rs/triple_buffer/latest/triple_buffer/ and https://github.com/HadrienG2/triple-buffer - the
  same algorithm in Rust, its orderings (`swap` with `AcqRel` on both sides, `Relaxed` for the "is there
  anything new" look), its "bounded wait-free" claim, and its caveats: single producer, single consumer, and
  the consumer "only has access to the latest state, not the previous ones".
- https://www.kernel.org/doc/html/latest/locking/seqlock.html - the sequence lock: the reader's retry loop,
  what it must discard, and lockless-reader starvation. (Boehm's HPL-2012-68 on seqlocks and language memory
  models was unreachable from here: hpl.hp.com refused the connection and the ACM copy answered 403.)

**Measurements** (owner's PC, Ryzen 9 9950X3D, Windows 11, Release,
`PublicationHandoverScaleTests`, other lanes and the owner's machine busy as usual):

| What | Number |
|------|--------|
| Publish at `publish-load`'s size (100,000 rows of 16 bytes, 2,000 publications) | 33.4 us median, 39.2 us 99th, 164.9 us max |
| Takes the reader finished over those 2,000 publications | 1,663 |
| Wait counts over the run | 0 and 0 |
| 1,000,000 hand-overs of 8 rows, writer and reader on two threads | 127 ms for the run, about 127 ns a publication |
| Sequence lock, same payload and run | 148.5 us median write, 0 reads finished while the sim published, 311,680,898 thrown away |

The 33.4 us median is 6.7% of the 0.5 ms `publish-load` budget, with the copy of two 8-byte values per row
included, so the budget looks reachable before `m1-entities`' entity publication is written (Approach, step
3). The 164.9 us maximum is five times the median and is the busy PC, not the scheme: the scheme has no
contended path longer than one exchange.

**Chosen:** the triple buffer with one atomic exchange.

- **Memory ordering it relies on.** The sim's row, tick and row-count writes happen before its
  `Interlocked.Exchange`, which is a full fence, so they are observable no later than the index that points
  at them. The reader's look is a `Volatile.Read` (acquire), so nothing it reads out of the buffer can be
  read before it, and its own `Interlocked.Exchange` is a full fence, so the rows it read cannot be observed
  after the buffer goes back to the sim. Nothing relies on ordinary reads and writes being ordered, which is
  what makes it hold on ARM64 as on x64; CI's macOS ARM64 job runs the 100,000 hand-over stress test on every
  push.
- **Buffer count.** The minimum is 3: one the sim fills, one holding the newest finished publication, one the
  reader holds. Whoever builds the hand-over passes the count (epic, *Moddability*: buffer count and capacity
  are the game's or the mod's numbers). More than 3 is allowed and used: the sim keeps its free buffers in a
  queue of its own, so a buffer is filled again only after every other free one has been, which is how many
  publications back a reader could still be looking at. Fewer than 3 throws `ArgumentOutOfRangeException`
  naming the three.
- **The wait counts.** Item 1 counts any block, spin or retry as a wait. This scheme has none - a publish is
  one exchange over buffers that are already free, and a take is one read plus at most one exchange - so
  `SimWaits` and `ReaderWaits` are 0 for every run, and the tests assert it rather than trusting the claim.
  They are on the public API because the frame's budget (design 4.2, goal item 7) is stated in them and T8
  reports them as world metrics and `econ bench` fields.
- **One reader.** Each side keeps state no lock protects, so the hand-over is for one sim thread and one
  reader thread; a second view gets its own hand-over (T3 subscribes by ID). A reader that falls behind loses
  the publications it did not take, which is what design 4.2 asks for: the frame wants the newest, never a
  queue.
- **Not done:** cache padding between the exchanged field and each side's private state. The numbers above
  are with everything in one object and are 6.7% of the budget, so there is nothing to buy yet; `publish-load`
  (T8) measures the real thing and can pad then if the copy ever stops dominating.

### Evidence

- `pwsh -NoProfile -File scripts/check.ps1`: `GREEN in 50.8s` (build 36.3 s, fast tests 13.0 s, guard scan),
  and the hand-over's own 17 tests run six times over with no failure, after the first version of the
  100,000-publication test failed once on the count of takes it asserted. That assertion depended on how the
  machine scheduled the two threads; the sim now waits for the reader's first take before the run, so both
  threads certainly run over the rest of it (40,152 takes over the 100,000 publications in the last run,
  reported by the test) and the test asserts only what cannot depend on scheduling.
- Fast tests, 12 in `PublicationHandoverTests` and `PublicationHandoverThreadTests`:
  `Handover_OverAHundredThousandPublications_HandsEveryReaderAWholePublicationInTickOrder` (100,000
  publications, writer and reader on two threads, every row of every take checked against its tick, ticks
  never backwards, the take after the sim stopped gives its last publication, both wait counts 0),
  `Handover_WhileTheReaderHoldsOnePublicationForAThousandTicks_PublishesEveryTickAndKeepsItsRows`,
  `Publish_WhileTheReaderHoldsAPublicationForAThousandTicks_PublishesEveryTickAndLeavesItsRows` and
  `TryTake_AfterSeveralPublications_GivesTheNewestAndNoOlderOne` with 3 buffers and with 5, which is where
  the sim's queue of free buffers wraps,
  `TryTake_BeforeAnythingIsPublished_ReportsNothingYet` (false, no rows, tick `NothingPublished`),
  `TryTake_WithNothingPublishedSinceTheLastTake_ReportsNothingYet`,
  `Constructor_FewerBuffersThanTheSchemeNeeds_FailsNamingTheMinimum`,
  `PublishTakeAndRelease_AfterWarmUp_AllocateNothing` (0 bytes, `Allocation.Measure`).
- CI at the head of the branch (`8d81f29`): all five jobs green - Windows x64, Linux x64 and macOS ARM64,
  the NativeAOT job and the hash comparison. The macOS ARM64 job is the one that matters here: it runs the
  100,000 hand-over stress test on the weaker memory ordering, which is where a scheme that leans on ordinary
  reads and writes would fail (goal.md, Risks).
- Slow tests, 3 in `PublicationHandoverScaleTests`: the million-publication run, the `publish-load`-size
  measurement, and the sequence lock's own numbers on the same payload. They report times and assert only
  counts and order, so a busy PC cannot make them red (A1).
- Looked at, not only asserted: the Release run's reported lines, quoted in the table above. There is
  nothing of this in `econ` yet by design - the copy time, rows, bytes and the sim-side wait count become
  world metrics and `econ bench engine --json` fields in T8, and a world does not publish anything until T3.

### Notes for review

- `src/Economicon.Sim/PublicAPI.Unshipped.txt`: the 17 lines of `PublicationHandover<T>` and
  `PublishedRows<T>`, the hand-over item 1 asks for as a public type of `Economicon.Sim`.

### Follow-ups

- The reader's `PublishedRows<T>` span stays readable after `Release()`, which only the next `TryTake` makes
  the sim's again. Nothing in the repo reads a released span; a presentation-side wrapper that makes it
  impossible is `m4-game-host`'s to add if it wants one.
