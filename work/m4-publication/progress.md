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

## T2 (2026-12-11): the float boundary, outside tier L

`IPublicationWriter<T>` and `Publication<T>` in `src/Economicon.Sim` put the conversion to the numbers a
frame draws from inside the sim's copy without naming a float anywhere in `Economicon.Sim`. The sim copies
each column of a tick (`Publication<T>.Copy`) and hands the rows over (`Publication<T>.Publish`); the
conversion itself is done by the reader's own `IPublicationWriter<T>`, which in this goal is
`PublishedPlaceWriter` in `tests/Economicon.Sim.Tests` (T6 adds `TestMod.Presentation`'s). `Economicon.Core`
gained `explicit operator float(Fixed64)`.

### Decision: how the conversion to floating point sits inside the copy (T2, 2026-12-11)

**Options:**

- **A reader-side writer the sim calls once per column** (chosen). An interface in `Economicon.Sim`
  (`IPublicationWriter<T>.Write(int column, ReadOnlySpan<Fixed64> values, Span<T> rows)`, and the same for a
  column of `long`), implemented in an assembly with no sim tier. The sim is generic over the reader's row
  type and over nothing else, so no float is named in tier L and ECON0100 has nothing to report: the rule
  reads a type parameter as holding no floating point
  (`src/Economicon.Analyzers/FloatingPointType.cs`, `ReadsFieldsOf`), while a `float` field, array, cast,
  local or parameter anywhere in a tier L assembly is refused. One call per column, so nothing is a call per
  row. Measured here at `publish-load`'s size: **102.2 us median** copy of 100,000 rows from two `Fixed64`
  columns and one count, 123.9 us 99th, both wait counts 0.
- **A reader-side conversion the sim calls once per row**, through a struct type parameter so the call can be
  inlined rather than dispatched (`TFrom.From(east, north, people)` with `where TFrom : struct, I...`). The
  same ECON0100 position, and it passes over the rows once instead of once per column. Measured here on the
  same payload and the same run shape: **384.3 us median**, 3.8 times the per-column shape, which is 77% of
  the 0.5 ms budget before previous values or entities are added. Rejected on that number.
- **Converting after the hand-over, on the reader's thread.** Rejected by the goal: item 2 says converting
  after the hand-over does not count, and the epic places the conversion inside `Publish`.
- **A delegate per column instead of an interface.** Same cost as the chosen shape, but a publication would
  hold one delegate per column and per value kind rather than one object, and the code-quality rule prefers a
  delegate for a *single* seam; this seam has two value kinds.

No shape needed a new project, a change to any analyzer or a line in `quality/approved-exceptions.txt`, so
the owner question item 2 holds in reserve was not reached.

**The floating-point form: `float`.** Half the bytes of a `double` in the reader's buffers, which is what the
copy's cost is made of at 100,000 rows, and the form a GPU takes, so a double would only be converted again
before anything is drawn. The row type belongs to the reader, so a game that needs more precision declares a
row of doubles and writes `(double)` in its own writer: `Economicon.Core` now carries both conversions and
the engine forces neither. What `float` costs is precision above 2^24: a whole number larger than that
arrives rounded, so a game whose world is wider than 16 million units publishes a camera-relative or scaled
value. That is the reader's choice, in the reader's writer.

**The rounding: nearest, an exact half to the even float, in one rounding.**
`Fixed64.Raw / (float)RawOne` converts the raw count to a float once and then divides by 2^32, which is
exact (a power of two, and the result's magnitude is at most 2^31, far inside the normal range). A cast
through the existing conversion to a `double` would round twice and so sometimes the wrong way, which is why
this conversion is its own operator and not a chain: `Fixed64.FromRaw((1L << 62) + (3L << 38) - 1)` is one
step under the halfway point between two floats, so the nearest float is the one below, 1073741952; rounded
to a double first it lands exactly on the halfway point - a double's step there is 2^10 raw steps - and the
tie then goes to the even neighbour above, 1073742080.
`ToFloat_AValueJustUnderAFloatTie_RoundsOnceAndNotThroughADouble` pins both numbers.

**Where `m4-game-host` takes the engine's own writer from:** `src/Economicon.Render`, which is on `main`,
sets no `EconomiconSimTier` and is already the presentation side (it holds the shaders and the GPU types). A
row type and an `IPublicationWriter<T>` for it live there with the drawing that reads them; nothing in this
goal needs them, so none is built here. `Economicon.Sim` does not and will not reference it: the interface it
calls is its own.

**Sources** (opened this session):

- https://learn.microsoft.com/en-us/dotnet/csharp/language-reference/language-specification/types - the C#
  specification, 8.3.7 Floating-point types: "The `float` and `double` types are represented using the
  32-bit single-precision and 64-bit double-precision IEC 60559 formats", and "The result of a floating-point
  operation is rounded to the nearest representable value in the destination format." It names no
  tie-breaking rule for `float` or `double` (it does for `decimal`, in 8.3.8), so ties to even is not
  something the language promises: the tests pin it instead, and the fingerprint row below checks it on all
  three CI systems.
- https://learn.microsoft.com/en-us/dotnet/csharp/language-reference/language-specification/conversions - the
  same specification, 10.2.3 Implicit numeric conversions: `long` to `float` "may cause a loss of precision,
  but will never cause a loss of magnitude", with no rounding mode given; 10.3.2 Explicit numeric
  conversions: "For a conversion from `double` to `float`, the `double` value is rounded to the nearest
  `float` value."
- https://docs.oracle.com/cd/E19957-01/806-3568/ncg_goldberg.html - Goldberg, "What Every Computer Scientist
  Should Know About Floating-Point Arithmetic" (Computing Surveys, March 1991), which names the hazard this
  conversion avoids: of rounding a product to single-extended and then to single, "Rounding to single
  precision would give 12. But that answer is not correct, because rounding the product to single precision
  should give 13. The error is due to double rounding." On ties it says "One way of obtaining this 50%
  behavior to require that the rounded result have its least significant digit be even. Thus 12.5 rounds to
  12 rather than 13 because 2 is even", and gives Reiser and Knuth's reason: under round up "computations can
  gradually drift upward, whereas when using round to even the theorem says this cannot happen".
- `src/Economicon.Analyzers/FloatingPointInSource.cs` and `FloatingPointType.cs`, read this session: the
  boundary ECON0100 admits is `IsConversionOutForDisplay`, an explicit conversion operator whose target type
  is floating point, and its body; everything else in a tier L assembly is reported, and a type parameter is
  not read as floating point, which is what makes the generic shape above fit.

**Measurements** (owner's PC, Ryzen 9 9950X3D, Windows 11, Release, `PublicationScaleTests`, other lanes and
the owner's machine busy as usual):

| Shape | Copy of 100,000 rows (12 bytes, two `Fixed64` columns and one count), 2,000 publications |
|-------|------|
| One call per column (chosen) | 102.2 us median, 123.9 us 99th, 1957.1 us max, 2,000 takes, waits 0 and 0 |
| One call per row | 384.3 us median, 399.5 us 99th, 1493.6 us max, 2,000 takes, waits 0 and 0 |

102.2 us is 20% of the 0.5 ms `publish-load` budget with the conversion included, against T1's 33.4 us for a
hand-over of the same row count with no conversion. Each maximum is five to twenty times its median and is
the busy PC, not the copy. Previous values (T4) roughly double the rows, which would put the copy near 40%
of the budget; T5 measures the real thing over a table store.

### Evidence

- `pwsh -NoProfile -File scripts/check.ps1`: `GREEN in 43.1s` (build 29.2 s, fast tests 12.4 s, guard scan).
- Fast tests, 9 in `PublicationTests`: `Publish_AFixed64Column_HandsTheReaderTheValuesInItsOwnNumbers`,
  `Publish_ALongColumn_...`, `Publish_EveryColumnOfARow_FillsEachRowFromAllOfThem`,
  `Publish_OfASecondTick_CopiesEveryColumnAgainIntoTheBufferItNowFills`,
  `Copy_ConvertsOnTheThreadThatCopies_AndNeverOnTheReaders` (the writer's recorded thread is the copying
  thread, and a take on another thread changes nothing it recorded: nothing is converted after the
  hand-over), `Publish_WithNoColumnCopiedSinceTheLastOne_IsRefused`,
  `Copy_AColumnOfADifferentLengthFromTheFirst_IsRefusedNamingBothCounts`,
  `Copy_MoreRowsThanTheReadersBuffersHold_IsRefusedNamingTheCapacity`,
  `CopyAndPublish_AfterWarmUp_AllocateNothing` (0 bytes, `Allocation.Measure`).
- Fixed inputs, 9 in `Fixed64DisplayTests`: 0, one, minus one, a half, the smallest step, the lowest and
  highest values, a value one step over a float and both exact halves either side of one with the tie going
  down and up, in both signs, and the double-rounding case above.
- `Fixed64FingerprintTests` has a `to float` row, `0x0CD5_9AB0_B9BF_5229`, folded over the same million
  generated inputs as every other operation. It is a slow test, so CI runs it on Windows x64, Linux x64 and
  macOS ARM64: the conversion and its ties are the same bits on all three or that row turns red on the odd
  one out.
- `FloatingPointInTierLAnalyzerTests.Over_ArithmeticOnAValueConvertedOutForDisplay_IsReported`: a tier L
  snippet that converts a `Fixed64` and multiplies the result is refused by ECON0100, which is the rule this
  whole shape is built around. Every tier L assembly builds clean, with no suppression, no analyzer change
  and no new line in `quality/approved-exceptions.txt`.
- Looked at, not only asserted: the Release run's reported lines for both shapes, quoted in the table above.
  There is still nothing of this in `econ` by design - a world publishes nothing until T3, and the copy time,
  rows, bytes and wait counts become world metrics and `econ bench engine --json` fields in T8.
- CI at the head of the branch (`3326ee0`): all five jobs green - Windows x64, Linux x64 and macOS ARM64,
  the NativeAOT job and the hash comparison. macOS ARM64 is the one that matters for this task: it folds the
  new `to float` fingerprint row over the same million inputs on a different architecture and reaches the
  same constant, so the conversion and its ties to even are the same bits there as here.

### Notes for review

- `src/Economicon.Core/PublicAPI.Unshipped.txt`: one line for `explicit operator float(Fixed64)`, the
  conversion goal item 2 asks for when `float` is the form chosen.
- `src/Economicon.Sim/PublicAPI.Unshipped.txt`: the 8 lines of `IPublicationWriter<T>` and
  `Publication<T>`, the reader-side seam and the sim-side copy this task adds, plus the lines the merge of
  `origin/main` brought with `m2-play-sessions`.
- `tests` - test renamed:
  `NoFloatingPointInFixedMathTests.FixedMathSources_NameFloatingPointOnlyWhereFixed64ConvertsOutForDisplay`
  is now `..._NameFloatingPointOnlyWhereFixed64ConvertsOut`, and its allowlist holds both conversions out
  rather than one. The task adds a second conversion of exactly the kind the test exists to allow; every
  other float in those sources still fails it.

### Follow-ups

- The per-column copy writes the row array once per column, so a row of three fields is three strided passes
  over it. A row of one field per hand-over (struct of arrays) would be one contiguous pass each, and the
  measurement above does not say which wins at larger rows. `publish-load` (T8) measures the real shape and
  can try it then; at 20% of the budget there is nothing to buy yet.
- `Publication<T>.Copy` sets the publication's row count before the writer runs, so a writer that throws
  leaves a part-written buffer that the next `Publish` would hand over. Nothing in the repo has a writer that
  throws; a presentation-side guard is `m4-game-host`'s if it wants one.
- The fast gate's "no fast test over 1 s" rule goes red on this PC under the owner's own load, in a different
  set of unrelated tests each run: seen this session at about 60% of 32 logical processors busy (a virtual
  machine, Steam and Docker), where the build itself went from 10 s to 107 s and tests of the worker pool,
  the logger, the sweep and the screenshot check came in at 1.0 to 1.5 s. Three runs in a quieter minute were
  green at 28.5 s, 34.7 s and again green. Nothing here is a finding about those tests, and none was touched;
  a red gate whose only failures are times just over 1 s in tests the session did not change is machine load,
  and the thing to do is run it again rather than mark anything slow. The limit is a constant in
  `scripts/check.ps1:22`, a process file, so whether it should scale with the machine is the owner's: parked
  as Q1. It blocks no task.

## T3 (2026-12-11): publications and subscriptions by ID

A module registers a publication under a `NamespacedId` through `ModuleBuilder.AddPublication`, naming the
table store columns it copies (`PublishedColumn`) and the stores it reads, the same call for engine and mod
code. The built world owns them (`WorldPublications`, in ordinal ID order, found by binary search), a view
subscribes to one by ID from its own thread (`World.Subscribe`), and the engine's own step `engine:publish`
copies the subscribed ones in `SystemPhase.Publish` and nothing else. `World.CopyCountOf` says how often
each was copied, and `World.PublicationCount`/`World.GetPublication` list them.

### Decision: where the copy sits in Publish, and how a publication is reached (T3, 2026-12-11)

**Options:**

- **An engine step of the Publish phase, ordered after every other system of that phase** (chosen). The step
  is a `SystemRegistration` like the command step's (`src/Economicon.Sim/CommandStep.cs:97`), so it is
  timed, profiled and named in log lines as any system is, and the schedule orders it by its own `After`
  constraints rather than by anything special to it. A world whose modules registered no publication does
  not get the step at all, so its schedule is the one it had.
- **A step of its own ordered before the module systems of Publish.** Rejected: design section 4.4 makes
  Publish the phase where "what the frame, the log and the metrics read is published", so a module system
  that prepares a presentation value in Publish has to run before the copy, not after it. Measured as a
  behaviour, not an opinion: `PlacesModule` corrects a column in a Publish-phase system, and
  `Advance_WithAViewSubscribed_HandsItTheColumnsTheTickLeft` reads the corrected value. With the step's
  `After` list emptied the same test reports `Expected: 101.0f But was: 100.0f`.
- **A call the host makes between two ticks, outside the schedule.** Rejected: the copy would not be in the
  tick's own time, its zone or its sample, the host would have to make it (design section 4.2 puts it at the
  tick boundary, not in the host), and a tick that failed would still publish.

**Relative to hashing:** the copy runs before `HashTrail.Record` and before `Metrics.EndTick`, which both sit
at the close of the tick (`src/Economicon.Sim/World.cs:300`). That order costs nothing and buys two things: a
copy reads the stores exactly as the tick's last system left them, and whatever the copy records (T8's copy
time, rows and bytes) lands in the tick's own metric sample. It cannot change a hash either way - a
publication only reads, so no store is marked written and none is hashed again - which T5 proves over 100
ticks.

**How a publication is kept from writing (the answer item 4 asks for, recorded here because the shape was
settled here):** its API makes it impossible. A publication is reached only as a `Publication` (the row type
belongs to the reader), whose whole surface is `Copy` of a span of values and `Publish`; it is handed no
store, no `SystemContext` and no world. The declared-read check is the second line: the step itself declares
nothing, and each publication's own declared reads are granted around its copy
(`SystemStoreAccess.EnterPublication`), so a column of any store it did not declare is refused exactly as a
system's undeclared read is.

**How subscription requests cross threads:** one reference field per publication. The reader writes it with
`Volatile.Write` (release), and the copy reads it with a plain `Volatile.Read` and, only when it holds
something, takes it with one `Interlocked.Exchange` (a full fence, so the `Publication` the reader built is
observable before the sim uses it). Neither side blocks, spins or retries, so neither wait count can move.
The change takes effect at the next copy, which is what goal item 3 asks for; T4 adds unsubscribing and the
two-thread test that shows it while the world advances.

**Sources** (opened this session): `src/Economicon.Sim/CommandStep.cs`, `SystemStoreAccess.cs`,
`WorldStores.cs` and `World.cs` on this branch - the shapes this followed are the engine's own: an engine
step with before/after constraints, an action's narrowed grants inside the system that runs it
(`EnterAction`), and a world's stores held in ID order and found by binary search.

### Evidence

- `pwsh -NoProfile -File scripts/check.ps1`: `GREEN in 32.1s` (build 18.2 s, fast tests 12.1 s, guard scan).
- Fast tests, 10 in `WorldPublicationTests`:
  `Advance_WithAViewSubscribed_HandsItTheColumnsTheTickLeft` (every column of every row, in the reader's own
  numbers, as the tick's last system left them),
  `Publications_OfAWorld_AreTheOnesItsModulesRegistered` (two modules, ordinal ID order),
  `CopyCountOf_OverAHundredTicks_CountsTheSubscribedPublicationAndNotTheOther` (100 copied, 0 copied),
  `Subscribe_ToAnIdNoModuleRegistered_FailsNamingTheId`,
  `Build_WithTwoPublicationsUnderOneId_FailsNamingTheIdAndBothModules`,
  `Advance_WhenAPublicationCopiesAStoreItDidNotDeclare_FailsNamingThePublicationAndTheStore`
  (a `StoreAccessException`, the same kind a system's undeclared read raises),
  `Advance_OfTwoWorldsOneModuleBuilt_CopiesOnlyThePublicationOfTheWorldSubscribedTo` (one module object,
  two worlds, nothing shared),
  `Build_WithAPublicationOfAStoreNoModuleRegistered_FailsNamingThePublicationAndTheStore`,
  `Build_WithAPublicationOfAColumnTheStoreDoesNotHave_FailsNamingTheColumnAndTheCount`,
  `Build_WithAPublicationThatCopiesNoColumn_FailsNamingThePublication`.
- Looked at, not only asserted: `dotnet run --project src/Economicon.Cli -- run scenarios/turn-order.json
  --json` gives exit 0, `"pass":true` and `"systems":1`, and the run's report names
  `engine:apply-commands` and the scenario's own systems and no `engine:publish`. That is the other half of
  the step's decision: a world whose modules registered no publication runs the schedule it ran before this
  task. Nothing of a publication shows in `econ` yet because no engine module registers one; T8 adds
  `publish-load`, the world metrics and the `econ bench engine --json` fields, and T6 the mod's.

### Notes for review

- `src/Economicon.Sim/PublicAPI.Unshipped.txt`: the lines of `PublicationDeclaration`, `PublishedColumn`,
  `Publication`, `ModuleBuilder.AddPublication` and the four `World` members this task adds, and three
  `Publication<T>` lines restated as overrides now that it derives from `Publication`.

### Follow-ups

- `World.cs` and `WorldBuilder.cs` were each over the guard's 400-line limit once this task's members were
  in, so each was split along a seam it already had: `World.Publications.cs` and `World.Hashes.cs` beside
  `World.Commands.cs`, and `WorldBuilder.Refusals.cs` (every `Refuse...` member) beside `WorldBuilder.cs`.
  No behaviour moved. `Build()` was over the 50-line method limit for the same reason and gave up two
  methods, `Scheduled` and `RefuseWhatTheModulesGotWrong`.
- A publication of a world's columns is not yet in any state query: no engine module registers one, so there
  would be nothing to print. T8's metrics are where this lands; if a host wants the list before then,
  `World.PublicationCount` and `World.GetPublication` are on the public API for it.
- A second subscription to one publication replaces the first, because the hand-over is for one reader
  (T1). Nothing in the repo subscribes twice; a view registry that refuses it is `m4-game-host`'s.

## T4 (2026-12-11): subscribing across threads, and the values of the tick before

`World.Unsubscribe` joins `World.Subscribe`, both called from the reader's own thread while the world
advances, and both taken up at the next copy. A module opts a publication into interpolation with
`PublicationDeclaration.PreviousValues`; a reader of one keeps room for both halves
(`new PublicationHandover<T>(buffers, rows, previousValues: true)`) and takes them as
`PublishedRows<T>.Previous` and `PublishedRows<T>.PreviousTick` beside `Rows` and `Tick`.

### Decision: what a publication hands over for a frame to blend from (T4, 2026-12-11)

**Options:**

- **The two states of the row, in the one buffer the exchange hands over** (chosen). Each buffer holds twice
  the rows: the tick's own values in the first half, the tick before's in the second, row for row, with the
  tick of each (`Tick`, `PreviousTick`). One exchange hands both halves over together, so a reader cannot
  see a current row of one tick beside a previous row of another. This is what the engines that do this hold:
  Godot's physics interpolation "keep[s] track of both the current position of the object, and the previous
  position", and Defold's example "Keeps a two-sample fixed-state buffer" whose slots are the "previous fixed
  physics sample" and the "current fixed physics sample". The blend the frame then does is theirs to write
  (goal.md, *Scope*): Godot's own formula is `x_interpolated = x_prev + ((x_curr - x_prev) * 0.2)` with the
  fraction "handily calculated for you by Godot", and Defold's is `local alpha = self.render_accumulator /
  fixed_dt`, "alpha=0 -> previous sample, alpha=1 -> current sample". Measured here: the second half costs
  one copy of the rows per tick, about 20 us at `publish-load`'s size (table below).
- **The reader's row holds both, written by its own writer.** The row type would carry `East`,
  `PreviousEast` and so on, and the sim would call the reader's writer twice per column, once with this
  tick's values and once with the last tick's. Rejected: the sim would have to keep the last tick's
  *converted* rows to call the writer with, which it cannot - the conversion is the reader's and the sim
  holds `Fixed64` - so it would have to keep the last tick's raw columns instead and convert every value
  twice, once as current and once a tick later as previous. Twice the conversion against one copy of
  already-converted rows, and a row type twice as wide for every reader whether it blends or not.
- **The reader keeps the last publication itself.** No previous values on the sim side at all: the reader
  holds on to what it took last and blends from that. Rejected by goal.md (*Risks*) and by what the frame
  would get: a reader that skips ticks would blend across every tick it missed, not across one, because the
  hand-over keeps only the newest publication and never a queue (T1). The sim keeps them for exactly this
  reason, and `TryTake_OfTickTenAfterTickSeven_GivesTickNinesValuesAsThePreviousOnes` pins it.

**Sources** (opened this session):

- https://docs.godotengine.org/en/stable/tutorials/physics/interpolation/physics_interpolation_introduction.html
  - the two states, the fraction, and the cost of the whole idea: "we are not estimating the position of the
  object now, we are estimating the position of the object in the past", "To be exact, we are estimating the
  position of the object 1 tick into the past."
- https://defold.com/examples/physics/interpolation/ - the same two-sample buffer in an engine that writes it
  out: "shifts values (`current` data becomes `previous` data)" each fixed step, and the alpha above.
- https://docs.unity3d.com/Manual/rigidbody-interpolation.html (served now from
  https://docs.unity.com/en-us/engine/current/manual/physics-section/physics-overview/rigidbody/rigidbody-interpolation)
  - the same delay, stated as a trade-off a game opts into per object: "Use the pose of the Rigidbody from
  the previous two physics updates", "interpolation delays the Rigidbody's pose by one physics update",
  "Interpolation is more accurate than extrapolation, but it has a time lag of one physics update." Which is
  why this is opt-in per publication here too (design section 4.2), not a thing every publication pays for.
- https://github.com/bevyengine/bevy/issues/1259 - the same shape proposed for Bevy as a
  `PhysicalTransform { current, previous }` the physics step writes and rendering reads, so the physics
  result does not depend on the frame rate.

**Where the copy of the previous values happens:** at the end of `Publish`, after the exchange, out of the
buffer just handed over and into the second half of the buffer the sim will fill next - one copy of the rows
per tick, not two. Which buffer that is, is only known once the exchange has given it back, which is why the
copy is after it rather than before. Nothing writes a handed-over buffer until it comes back to the sim
through its own free queue, so reading it needs no ordering beyond the exchange that is already there. The
first publication of a subscription has no earlier tick, so its previous values are its own current ones and
a blend over it does not move (`PreviousTick == Tick`).

**A reader keeps room for exactly what it subscribes to.** `World.Subscribe` refuses a reader whose
hand-over carries previous values where the publication publishes none, or the other way about, naming the
publication and which side wants them. Otherwise a reader of a publication that opts in would read an empty
`Previous` and silently blend nothing, which is the kind of failure design section 4.2's budget is stated to
avoid. `Subscribe_WithAReaderThatKeepsNoPreviousValues_FailsNamingTheId` pins it.

**How subscription requests cross threads, now that there are two of them** (the other half of T3's record):
one reference field per publication holds the ask. The reader writes the publication to subscribe it
(`Volatile.Write`, release) or the publication's own marker object to unsubscribe it, and the copy reads the
field plainly and, only when it holds something, takes it with one `Interlocked.Exchange` (a full fence). One
field, so whichever ask the reader made last is the one the next copy takes up, however fast it subscribed
and unsubscribed; neither side blocks, spins or retries, so neither wait count can move. A subscription the
copy takes up also tells the reader's publication so (`Publication.Subscribed()`), which forgets the previous
values: what the hand-over published before belongs to ticks this subscription was not copied on, and
blending from them would move a row across every tick it was away for.

**Measurements** (owner's PC, Ryzen 9 9950X3D, Windows 11, Release, `PublicationScaleTests`, the machine 53
to 62% busy on 32 logical processors - another lane, a virtual machine and Steam - so each absolute number is
well above T2's 102.2 us for the same copy in a quieter minute; the pair in each run is what the decision
stands on):

| Copy of 100,000 rows (12 bytes, two `Fixed64` columns and one count), 2,000 publications | Run 1 | Run 2 |
|------|------|------|
| One call per column, no previous values | 187.1 us median | 144.0 us median |
| One call per column, with previous values | 207.0 us median | 167.5 us median |
| What the previous values cost | 19.9 us | 23.5 us |

So the second half costs about 20 us at `publish-load`'s size, which is the one copy of 1.2 MB it is, and the
copy with previous values is about a quarter of the 0.5 ms budget. T5 measures it over a real table store.

### Evidence

- `pwsh -NoProfile -File scripts/check.ps1`: `GREEN in 72.3s` (build 32.3 s, fast tests 36.5 s, guard scan),
  after two red runs whose only failures were unrelated worker-pool and job tests at 1.0 to 1.3 s each, on a
  machine reading 60 to 64% busy: the load Q1 is parked about, not a finding about this task.
- Fast tests, 5 in `PublicationPreviousValuesTests`:
  `Publish_OfASecondTick_HandsTheReaderBothTicksValuesRowForRow` (a row that moved carries its old and new
  value and a row that did not carries the same twice, with both ticks),
  `Publish_OfTheFirstTick_HandsTheReaderItsOwnValuesAsThePreviousOnes`,
  `TryTake_OfTickTenAfterTickSeven_GivesTickNinesValuesAsThePreviousOnes` (tick 9's values, never tick 7's),
  `Publish_WithoutThePreviousValuesOptIn_HandsOverOnlyTheCurrentRowsBytes` (36 bytes against 72 for the same
  three rows, and `PreviousTick` of "nothing published"),
  `CopyAndPublish_WithPreviousValuesAfterWarmUp_AllocateNothing` (0 bytes, `Allocation.Measure`).
- Fast tests, 5 in `WorldSubscriptionTests`:
  `SubscribeAndUnsubscribe_FromTheReadersThreadWhileTheWorldAdvances_StartAndStopTheCopy` (the sim thread
  advances the world throughout; the reader subscribes, takes three publications, unsubscribes, takes at most
  the one copy already underway and nothing over the next 50 ticks, then subscribes again and is handed a
  publication of a later tick, with both wait counts 0),
  `Advance_TwiceWithAViewSubscribedToAMovingPublication_HandsItTheTickBeforesColumnsToo`,
  `Unsubscribe_BetweenTwoTicks_StopsTheCopyFromTheNextTickOn` (3 copies over 6 ticks),
  `Subscribe_AfterUnsubscribing_HandsTheFirstPublicationItsOwnValuesAsThePreviousOnes`,
  `Subscribe_WithAReaderThatKeepsNoPreviousValues_FailsNamingTheId`.
  The two-thread test was run six times over after it was written: it asserts counts and order only, and the
  stretch it watches is measured from a tick it reads itself rather than one the caller read, because between
  two statements of the caller a thread at the agent job's priority can be held off for longer than the
  stretch itself. That is what made its first version fail once.
- Slow tests, 4 in `PublicationScaleTests`, now including
  `Copy_AtPublishLoadsSizeWithPreviousValues_CostsWhatTheDecisionRecordSaysItDoes`, which reports the numbers
  above and asserts only that neither side waited.
- Looked at, not only asserted: the two-thread test's own reported lines in a Release run - "subscribed to
  tick 4780, then asked to stop at tick 6372", "away until tick 6423, subscribed again at tick 6425". The
  world ran 51 ticks with nothing copied after the ask, and the first publication after the reader asked
  again is of tick 6425, two ticks later: the change takes effect at the next copy and not at some later one.
  And `dotnet run -c Release --project src/Economicon.Cli -- run scenarios/turn-order.json --json` gives exit
  0 and `"pass":true` with the same 6 ticks and 1 system as before, so a world whose modules registered no
  publication is untouched by any of this. Nothing of a publication is in `econ` yet by design: no engine
  module registers one until T8, which adds the world metrics and the `econ bench engine --json` fields.

### Notes for review

- `src/Economicon.Sim/PublicAPI.Unshipped.txt`: six lines - `PublicationDeclaration.PreviousValues`,
  `PublicationHandover<T>.PreviousValues`, `PublishedRows<T>.Previous` and `.PreviousTick`, and
  `World.Unsubscribe` - and two changed signatures, the hand-over's constructor (which takes the opt-in, by
  default off) and `PublishedRows<T>`'s (which carries the previous rows and their tick). The opt-in and the
  unsubscribing goal item 4 asks for.

### Follow-ups

- `Previous` has the row count of the publication before it, which is the same as the current one for a table
  store of a fixed row count. Where the two differ - which is entity publications, T7 - the rows past the
  shorter count have no partner, and what a blend should do with an entity that has only one of the two is
  T7's to decide with the buffer-growth record.
- A reader that subscribes one `Publication` to two IDs would have both copied into the one hand-over.
  Nothing in the repo does, and T3 already noted the same for subscribing twice to one ID; a view registry
  that refuses both is `m4-game-host`'s.

## T5 (2026-12-11): publishing changes neither the world nor the sim thread's bytes

Three proofs and one measurement, over what T1 to T4 built. The world's hash trail is the same whether
anyone is watching, which is what a lockstep game compares between two machines; a publication cannot write
a store; and a tick that copies two publications, keeps one's previous values and hands both to a reader on
another thread allocates nothing on the sim thread.

**How a publication is kept from writing (the answer goal item 4 asks for).** Its API makes it impossible,
as T3's record said when the shape was settled: a publication is reached only as a `Publication`, whose whole
surface is `Copy` of a span of values and `Publish`, and it is handed no store, no `SystemContext` and no
world. `PublicationDeclaration` has `Reads` and no list of writes. The world's check on declared access is
the second line, and this task pins it: `SystemStoreAccess.Writing` now has the branch its `Reading` already
had, so a write while a publication's copy is running is refused naming the publication, its module and the
store, instead of naming the engine's publish step - which declares no store and would read as the culprit.
`Advance_WhenAPublicationsWriterWritesAStore_FailsNamingThePublicationAndTheStore` smuggles the store into
the reader's writer (the only way to get one into a publication at all, `StoreWritingPlaceWriter`) and shows
the refusal, with no publication handed over and the tick failed.

**How the copy's own cost is measured.** The world already times every system of every tick
(`World.GetSystemTime`, `WorldSystemTimes.Of`), and the copy is a system: `engine:publish`, which runs after
every other system of the Publish phase. So the number is read off the world through its public API rather
than from a stopwatch around `Advance`, which would carry the tick's other systems and its hash with it.
`WorldHost` gained a `realClock` switch for it (its clock stands still by default so tests own every
reading); without it every system time is 0.

### Measurements: the copy of a 100,000-row table store with previous values

Evidence for the shape, not a budget (goal.md, Performance: the budget is `publish-load`'s, which T8 records
against a committed baseline). Owner's PC, Ryzen 9 9950X3D, Windows 11, Release,
`PublicationScaleTests.Advance_OfAHundredThousandRowStoreWithPreviousValues_CostsWhatTheDecisionRecordSaysItDoes`.
The scenario: a world whose table store has 100,000 rows of two `Fixed64` columns and one count, a system
writing every row of all three every tick, a second system correcting one column in the Publish phase, the
store hashed every tick, and a publication of all three columns with previous values subscribed by a reader
on another thread that takes and releases continuously. 2,000 ticks; the first 100 are warm-up, where a
buffer or a page of the store is touched for the first time.

| Copy of 100,000 rows, after warm-up (1,900 ticks) | Run 1 | Run 2 | Run 3 |
|------|------|------|------|
| Median | 116.5 us | 122.9 us | 122.0 us |
| 99th percentile | 217.0 us | 193.3 us | 198.4 us |
| Maximum | 2,141.2 us | 254.4 us | 215.0 us |
| The first tick (warm-up, reported apart) | 6,393.5 us | 4,433.4 us | 4,483.3 us |

The machine read 33 to 60% busy on 32 logical processors during run 1 (another lane, a virtual machine and
Steam) and quieter during runs 2 and 3, which is where the maximum differs: at the agent job's below-normal
priority the sim thread is descheduled mid-copy (goal.md, *Risks*). The median is what the 0.5 ms budget is
stated on and it is about a quarter of it, with a real store, a real tick and the previous values included -
in line with T4's 20 us for the previous values over T2's 102.2 us for the current ones. The first tick costs
40 times the median: 7.2 MB of buffers and 1.2 MB of store touched for the first time. T8 measures after
warm-up, as every budget in this repo is.

### Evidence

- `pwsh -NoProfile -File scripts/check.ps1`: `GREEN in 20.3s` (build 6.9 s, fast tests 11.6 s, guard scan),
  after a red run whose only failures were three unrelated tests at 1.3 to 2.6 s - the render fence, the job
  allocation reading and core-load's allocation - with the build itself at 52.7 s against its usual 7 to 18 s:
  the load Q1 is parked about, not a finding about this task.
- Fast test, 1 in `PublicationHashTrailTests`:
  `Advance_WhateverIsSubscribedOrHeld_LeavesTheSameHashTrail`. Three worlds of the same two modules over 100
  ticks: one nobody watches, one whose two publications (one with previous values) are both subscribed and
  taken every tick, and one whose reader takes a publication and holds its buffer for 50 ticks while the sim
  publishes into the rest. All three leave byte-identical trails of 200 entries, and the copy counts show the
  comparison was not vacuous: 0 and 0 for the world nobody watches, 100 and 100 for each of the others.
- Fast test, 1 in `PublicationAllocationTests`:
  `Advance_WithPublicationsSubscribedAndAReaderOnAnotherThread_AllocatesNothingOnTheSimThread` - 0 bytes
  under `Allocation.Measure` over 2,000 measured ticks after 100 of warm-up, with both publications copied on
  every one of the 2,100 ticks, a reader thread taking throughout, and all four wait counts 0.
- Fast test, 1 added to `WorldPublicationTests`:
  `Advance_WhenAPublicationsWriterWritesAStore_FailsNamingThePublicationAndTheStore`.
- Slow test, 1 added to `PublicationScaleTests` (the measurement above), now 4 in the fixture.
- Looked at, not only asserted: the measurement's own reported lines, quoted above, which is where the first
  tick and the maximum after warm-up came from and why they are reported apart. And
  `dotnet run -c Release --project src/Economicon.Cli -- run scenarios/turn-order.json --json` gives exit 0
  and `"pass":true` with the same 6 ticks, 1 system, 10 commands submitted and 1 rejected as before: a world
  whose modules registered no publication is untouched. Nothing of a publication is in `econ` yet by design -
  no engine module registers one until T8, which adds the world metrics and the `econ bench engine --json`
  fields.

### Notes for review

- None of this task's own. The three the check lists are T2's, with their reasons in T2's entry.

### Follow-ups

- `Trail.EntriesOf` and `WorldTrail.Of` are two test helpers that read a world's hash trail into an array,
  both already on `main` before this goal. This task used `Trail`, the one the hash-trail fixtures use; one
  of the two should go.
- `PlacesModule.Table` is the store of the world the module object last registered with, which is what a
  test that has to reach a store from outside a system needs. Nothing hands one module object to two worlds
  and then reads it; the two-world test does not.
- The maximum copy after warm-up reached 2.1 ms in a run on a 33 to 60% busy PC, against 215 to 254 us in
  quieter ones. Nothing to fix here - the budget is on the median and the goal says a timing test judges
  counts and order only - but T8's baseline wants a quiet window.

## T6 (2026-12-11): a mod publishes its own store and reads it from its own presentation half

The whole way through for a mod, with no engine file naming it. `testmods/TestMod` (tier L) registers a
publication of its floor store under `testmod:floor-warmth`, with the tick before's values, through
`ModuleBuilder.AddPublication` - the same call the engine's own modules make - and the new
`testmods/TestMod.Presentation` subscribes to that ID and reads each cell's warmth as a `float` on a thread
of its own.

**The project was created here.** `testmods/TestMod.Presentation` was not on `main`. It holds the reader and
nothing else: no render reference, declared public API files (`PublicAPI.Shipped.txt` and
`PublicAPI.Unshipped.txt`, the analyzer that checks them), no `EconomiconSimTier`, and `IsAotCompatible`,
which `quality/Economicon.props` already sets for every project. It is in `Economicon.slnx` and in the macOS
gate's solution filter. `m4-render-core` adds its drawing to it later.

**Where the publication is registered.** In `FloorModule` itself, beside the store and the system that
writes it: the module that owns the state is the one that says what may be watched, which is what an engine
module does too. Only `FloorPictureTests` builds a world of that module, so nothing else gains the engine's
publish step.

**The reader's shape.** One public type, `FloorView`, which is the hand-over, the conversion and the
subscription in one: it owns a `PublicationHandover<FloorCell>` with room for the previous values, is its own
`IPublicationWriter<FloorCell>`, and `Subscribe(World)` hands its `Publication<FloorCell>` to the world and
keeps nothing of it - presentation reads the buffers it was handed and never live sim state. Its row,
`FloorCell`, is a sequential struct of one `float`. The `Fixed64` half of the writer is refused with a
message naming the column, because the mod's floor publishes whole numbers only; a test pins the refusal.
This is the shape `m4-game-host` will take the engine's own writer from (T2's record).

**The architecture test, as A2 said it would be.** `PresentationArchitectureTests` now lists its presentation
projects by folder rather than by assembly name, so `testmods/TestMod.Presentation` joins
`Economicon.Platform` and `Economicon.Render` under all three of its rules (no sim tier stamp, no SDL type in
the declared public API, no static field of its own), and `testmods/TestMod` joins the headless projects that
may reach none of them - which is what pins that the mod's simulation half reaches nothing of its
presentation half. `PresentationAssembly.DeclaredPublicApi` takes a project folder instead of an assembly
name, because the mod's is not under `src/`. No second test: item 8's rule already had one (questions.md,
A2). The engine still names no mod - `EngineSourcesNameNoModTests` searches every file under `src/` for
"testmod" in any casing, so it covers the new mod half as it covers the old one.

### Evidence

- `pwsh -NoProfile -File scripts/check.ps1`: `GREEN in 23.4s` (build 9.3 s, fast tests 12.2 s, guard scan).
- Fast tests, 3 in `TestModPublicationTests` (`tests/Economicon.Cli.Tests`, where the mod's other tests live):
  `FloorView_OnItsOwnThread_ReadsTheWarmthTheModsSystemWroteAndTheTickBefores` (a watcher thread of the mod's
  own takes until it holds a publication of tick 1 or later while the test's thread advances the world; the
  warmth it read equals the mod's own public arithmetic for that tick, the previous values equal the tick
  before's, the read happened on another thread, and both wait counts are 0),
  `Subscribe_AViewOfTheModsFloor_IsTheOnlyPublicationTheWorldHas`,
  `Write_AColumnOfFixed64Values_IsRefusedBecauseTheModsFloorPublishesWholeNumbers`.
- Fast tests, 16 in `PresentationArchitectureTests`, up from 12: one headless project more (`TestMod`) and
  one presentation project more (`TestMod.Presentation`) over its three rules.
- Looked at, not only asserted: the test's own reported lines - "The mod's own thread 33 read tick 1 beside
  tick 0", "the stove's cell at 26 and 13 before it, while the world advanced on thread 28". The stove's cell
  gains 13 a tick, so 26 beside 13 is the warmth of two ticks beside one tick's: the two halves of the
  hand-over are of different ticks and the conversion to `float` came out exact. And
  `dotnet run -c Release --project src/Economicon.Cli -- run scenarios/turn-order.json --json` gives exit 0
  and `"pass":true` with the same 6 ticks, 1 system and 10 commands as before. Nothing of a publication is in
  `econ` yet by design: no engine module registers one, and no scenario loads the mod's floor module, so T8
  is what puts publications in front of the CLI (the world metrics and the `econ bench engine --json`
  fields).

### Notes for review

- `.github/macos-gate.slnf`: the new project added to the filter, because `GateSolutionTests` holds the
  filter to every project of the solution but the three that need a GPU device.
- `testmods/TestMod.Presentation/PublicAPI.Shipped.txt` and `PublicAPI.Unshipped.txt`: the new project's
  declared public API - `FloorCell` with its one field and `FloorView` with its constructor, its hand-over,
  `Subscribe` and the two halves of its writer. Nine lines, which is the whole reader.
- The three others the check lists are T2's, with their reasons in T2's entry.

### Follow-ups

- `FloorView` is the mod's reader and its writer in one type. A game host that reads several publications
  would want the writer apart from the view; `m4-game-host` is where that shape is settled.
- Nothing in `econ` loads `FloorModule`, so the mod's floor and its publication can only be seen from a test.
  A scenario of the mod's own that loads it would let `econ inspect` show the store; `m2-field-images` left
  the same gap for the floor's picture.
