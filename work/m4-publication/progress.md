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
  throws; a presentation-side guard is `m4-game-host`'s if it wants one. **Corrected in T9:** two writers in
  this repo do throw by design (`PublishLoadPlaceWriter`'s count overload and `FloorView`'s two refusals),
  and the row count left behind poisoned every later tick of that publication. T9 fixes it; the part-written
  buffer itself is never handed over, because the tick fails before `Publish`.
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

## T7 (2026-12-11): the entities a query matches, with each one's own previous values

`PublicationDeclaration.Components` names the entity components a publication copies: the set an entity has
to have to be copied at all, and the value each of its rows carries from each of them. `RegisteredPublication`
split along that seam into `RegisteredTablePublication` (what T3 to T6 built) and
`RegisteredEntityPublication`, and `IPublicationWriter<T>` gained the one member the row's own identity needs,
`Write(ReadOnlySpan<EntityId>, Span<T>)`. The rows are in ascending entity order within each archetype table
and the tables in the one order the world visits them in, which is `m1-entities`' own order
(`EntityQuery`), and each row carries its `EntityId` in the reader's own row type.

**The values of the tick before follow the entity, not the row.** A spawn or a removal moves every row after
it, so copying the last publication's rows by position would hand a frame another entity's place to blend
from. The copy instead works out, for each of this tick's rows, where that entity was in the publication
before it (`RegisteredEntityPublication.WhereEachRowWasBefore`), and the hand-over gathers the previous
values through that. Both lists are in ascending entity order within a table and the tables come in one
order, so it is one walk over each - no lookup, no search and nothing allocated. An entity that was not there
before blends from its own value, so a frame does not slide a new thing in from somewhere it never was; a
reused slot counts as new, because an `EntityId` carries its reuse counter and sorts after the dead one.

This moved where the previous values are written: the hand-over now fills the second half of the buffer it is
about to hand over, from the publication before it, instead of filling the next buffer's second half after
the exchange. One copy a tick either way, and it is what lets the gather happen at all - the rows it gathers
from are only known once this tick's rows are.

### Decision: what happens when the entities outgrow the reader's buffers (T7, 2026-12-11)

**Options:**

- **The copy fails, naming the publication and both counts** (chosen). The reader's side passes in how many
  rows its buffers hold (`PublicationHandover<T>`), and a copy that would need more is refused before a row
  is written, so nothing half-copied is handed over and the tick fails with a message a host can act on.
  Measured here, this is the only option that keeps the two rules the goal is built on: making and touching
  the buffers at `publish-load`'s size costs **2,777.2 us median, 6,219.6 us max** (table below) against a
  whole tick's budget of 500 us, so a grow cannot happen inside a tick at all; and doing it on the sim thread
  would allocate there, which `PublicationAllocationTests` holds at exactly 0 bytes.
- **They grow off the sim thread.** The sim would record the capacity it wanted, the reader would notice,
  build bigger buffers on its own thread and resubscribe, and the publication would be copied again from
  whichever tick that landed on. It fits the rules - the allocation is the reader's - but the frame draws
  nothing new for however long the reader takes (2.8 ms measured above, which is 18 frames at 144 fps), the
  reader has to poll for a number it did not ask for, and the publication's first copy after the grow has no
  previous values to blend from (`StartsAfresh`), so everything it draws jumps. All of that for a case the
  reader can avoid by passing in the capacity it means to keep.
- **Clamp to the capacity and copy the first rows that fit.** Rejected outright: the frame would draw part
  of the world and nothing would say so.

**Sources** (opened this session):

- https://docs.godotengine.org/en/stable/classes/class_multimesh.html - the same shape in an engine that
  does this: `instance_count` is "Number of instances that will get drawn. This clears and (re)sizes the
  buffers", and the way to vary how many are drawn without resizing is `visible_instance_count`, where
  "Changing this does not change the sizes of the buffers". So the presentation side sizes its buffers, a
  resize throws the data away, and what varies per frame is how much of them is used - which is what a row
  count under a fixed capacity is here.
- https://docs.unity.com/en-us/engine/6000.0/script-reference/unityengine/graphicsbuffer/ctor and
  .../computebuffer/ctor - the count and the stride are constructor arguments ("Number of elements in the
  buffer", "Size of one element in the buffer"), and the only lifetime call either page gives is
  "Use GraphicsBuffer.Release to release the buffer when no longer needed": neither page states whether a
  count can change, and neither offers a resize. Cited for what they do say, not for immutability.
- The repo's own rules, which is what settles it: the performance rule's "Nothing allocates per tick or per
  frame in steady state", and goal item 6's 0 bytes a tick on the sim thread.

**Chosen:** the copy fails, naming the publication, the entities it has and the rows the reader keeps.
`Advance_WithMoreEntitiesThanTheReadersBuffersHold_FailsNamingThePublicationAndTheCounts` pins the message
and that nothing was handed over. A host that does not know its entity count in advance passes in the bound
it does know, which is what `MaximumLiveEntityIds` already is for a world.

**What a publication may copy, and what it refuses.** One span of values a component, so a published
component holds one `Fixed64` or one count and nothing else: a component of several fields (`core-load`'s
extent, the herd's place) would be several strided columns and the declaration does not say which of them a
row holds, so it is refused at world build naming the component and its fields. That is the boundary the
workflow doc asks for rather than completeness, and it is the same pair of value kinds a publication of table
store columns copies.

**One list, not two.** The components a publication names are both the set an entity has to have and the
values its rows carry. A publication that wanted to filter on a component it does not copy would need a
second list; nothing in the repo does, and the one list has no cross-list refusal to get wrong (follow-up
below).

### Measurements (owner's PC, Ryzen 9 9950X3D, Windows 11, Release, `PublicationScaleTests`)

The reader's row now carries its entity, so it is 24 bytes where T2, T4 and T5 measured 12: those entries'
numbers stand as recorded, at the row they say. The table-store copy is re-measured here at the wider row for
comparison with the entity one beside it.

| Copy of 100,000 rows of 24 bytes, after warm-up | Median | 99th | Max |
|------|------|------|------|
| A world's table store, three columns, previous values (1,900 ticks) | 176.0 us | 187.7 us | 213.5 us |
| `core-load`'s 100,000 entities in four archetypes, one `Fixed64` component, previous values, 1,000 spawns and 1,000 removals a tick (250 ticks) | 347.8 us | 508.9 us | 615.8 us |
| The first tick of that entity run, reported apart (warm-up) | 7,586.5 us | | |
| Making 3 buffers of 100,000 rows with room for the tick before's, and touching every row (5 runs) | 2,777.2 us | | 6,219.6 us |

347.8 us is 70% of the 0.5 ms the budget is stated at, with the churn, the gather of each entity's previous
value and the entity of every row included. Two things are worth knowing before T8 sets the baseline: the row
measured here carries a count no entity publication of places needs, so `publish-load`'s own row is 16 bytes
rather than 24, and the number above is one component where the scenario publishes two. T8 measures the real
shape.

### Evidence

- `pwsh -NoProfile -File scripts/check.ps1`: `GREEN in 20.6s` (build 7.1 s, fast tests 11.5 s, guard scan),
  after one red run whose only failures were five unrelated tests at 1.0 to 1.5 s each (the worker pool, the
  logger, the pack sections, the CLI's own run) on a machine busy with the owner's load: the limit Q1 is
  parked about, not a finding about this task.
- Fast tests, 11 in `WorldEntityPublicationTests`:
  `Advance_WithAViewSubscribedToTheCaravans_HandsItEachEntityInArchetypeThenEntityOrder` (the carts are
  spawned first and so have the lower entity IDs, and the wagons still come first, because their table is
  the one the world visits first; every row carries its own entity and its own value),
  `Advance_WithAPublicationOfEveryComponent_CopiesOnlyTheArchetypeThatHasThemAll`,
  `Publish_OfASecondTick_HandsEveryEntityItsOwnValueFromTheTickBefore`,
  `Publish_OfATickThatSpawned_HandsTheNewEntityItsOwnValuesAsThePreviousOnes` (spawned onto a row before the
  two already there, so every row moves: the two blend from where they were and the new one from where it
  is),
  `Publish_OfATickThatRemoved_LeavesTheRemovedEntityOut` (and the row it had is the last cart's now, which
  blends from where that cart was),
  `TryTake_OfATickAfterSkippedTicks_GivesEveryEntityTheLastTicksValuesAsThePreviousOnes` (tick 9's values
  after taking tick 7 and then tick 10),
  `Advance_WithMoreEntitiesThanTheReadersBuffersHold_FailsNamingThePublicationAndTheCounts`,
  `Advance_WhenAPublicationCopiesAComponentItDidNotDeclare_FailsNamingThePublicationAndTheComponent`,
  `Build_WithAPublicationOfAComponentNoModuleRegistered_FailsNamingThePublicationAndTheComponent`,
  `Build_WithAPublicationOfAComponentOfSeveralValues_FailsNamingTheComponentAndItsFields`,
  `Build_WithAPublicationOfBothStoreColumnsAndComponents_FailsNamingThePublication`.
  The two previous-value tests were checked against a mutation: with the gather replaced by row-for-row
  alignment, the spawn and removal tests both go red, so they are the ones carrying that behaviour.
- Fast test, 1 added to `PublicationAllocationTests`:
  `Advance_OfCoreLoadsEntitiesWithAPublicationOfThem_AllocatesNothingOnTheSimThread` - 0 bytes under
  `Allocation.Measure` over 500 measured ticks after 100 of warm-up, on a world of `core-load`'s own entity
  shape (four archetypes, 16 removed and 16 spawned a tick) with a publication of its level subscribed with
  previous values and a reader thread taking throughout, all 600 ticks copied and both wait counts 0. This
  is goal item 6's "the sim thread never allocates per tick after warm-up" at the fast tier's size;
  `publish-load` holds the full size to the same zero in T8.
- Slow tests, 2 added to `PublicationScaleTests` (the measurements above), now 6 in the fixture.
- Looked at, not only asserted: the two measurements' own reported lines, quoted in the table. And
  `dotnet run -c Release --project src/Economicon.Cli -- run scenarios/turn-order.json --json` gives exit 0
  and `"pass":true` with the same 6 ticks, 1 system, 10 commands submitted and 1 rejected as before, so a
  world whose modules registered no publication is untouched by any of this. Nothing of a publication is in
  `econ` yet by design: no engine module registers one, and T8 is what puts the copy's time, its rows and
  bytes and the wait counts in front of the CLI as world metrics and `econ bench engine --json` fields.

### Notes for review

- `src/Economicon.Sim/PublicAPI.Unshipped.txt`: three lines added -
  `IPublicationWriter<T>.Write(ReadOnlySpan<EntityId>, Span<T>)`, which is how a row carries the entity it is
  of, and `PublicationDeclaration.Components`, which is how a module names the components it publishes - and
  two removed: `Publication.Publish(long)` is no longer abstract and `Publication<T>` no longer overrides it,
  because the publish that carries the previous rows' places is internal to the assembly that calls it.
- `testmods/TestMod.Presentation/PublicAPI.Unshipped.txt`: one line, `FloorView`'s implementation of that new
  interface member. The mod's floor is a store of cells and no row of it is of an entity, so it refuses the
  call, as it already refuses the fractional one.
- `tests` - two tests rewritten, both because this task changes the behaviour they pinned:
  `Publish_WithNoColumnCopiedSinceTheLastOne_IsRefused` is now
  `..._HandsOverAPublicationOfNoRows`, because a publication of entities whose entities have all been removed
  has no rows either, so no rows is a publication and not a mistake - the reader is handed the tick with
  nothing in it, never an older tick's rows; and
  `Copy_AColumnOfADifferentLengthFromTheFirst_IsRefusedNamingBothCounts` is now
  `Publish_WithAColumnOfADifferentLengthFromTheFirst_...`, because a column now grows an archetype table at a
  time, so "every column covers the same rows" can only be checked once they all have been copied. Both still
  name both counts.
- The three others the check lists are T2's and T6's, with their reasons in those entries.

### Follow-ups

- A publication cannot filter on a component it does not copy (the one list above). A second declared list
  would give that, and `EntityQuery` already takes any set of components; nothing in the repo wants it yet.
- A published component holds one `Fixed64` or one count. A component of several fields would need either a
  field number in the declaration or a strided copy; `core-load`'s extent and the herd's place are both of
  that shape, so a game that wants to publish one will ask for it.
- `PublishedPlace`, the test project's reader row, is now 24 bytes: an entity, two places and a count, with
  padding. A row of an entity and two places is 16. Nothing is wrong, but a reader's row is worth laying out
  for the copy, and `publish-load` (T8) should declare its own rather than reuse this one.
- `RegisteredEntityPublication` keeps this tick's entities and the publication before's and swaps the two,
  which is two arrays of the reader's capacity per subscription. A hand-over of more than three buffers keeps
  publications further back than one tick, and a reader blending from one of those would want its own
  previous values; nothing does, and design section 4.2 asks only for the newest.

## T8 (2026-12-11): publish-load, its budget, and the copy's numbers in front of the CLI

`engine:publish-load` is in `EngineSuite`, with `engine:publish-load-no-view` beside it: the same world of
100,000 entities over the same ticks, one with a view subscribed and a reader thread taking continuously and
one with nobody watching. The copy's own time, the rows and bytes it hands over and the sim side's wait count
are world metrics on every world with publications (`World.PublicationCopyNanosecondSeries` and the three
names beside it), and `econ bench engine --json` carries them, with both wait counts, in a `publications`
field of its own.

### Decision: what world `publish-load` publishes, and which values (T8, 2026-12-11)

**Options:**

- **A world of the scenario's own at `core-load`'s entity shape, publishing a place of two `Fixed64` values**
  (chosen). `PublishLoadModule` registers 100,000 entities in four archetypes, each carrying `east` and
  `north`, a system that moves both every tick, 1,000 removals and 1,000 spawns a tick, and the publication
  of both values with the tick before's beside them. That is exactly the shape goal.md's *Performance* names
  ("a position of two `Fixed64` values on each"), so the 0.5 ms budget is measured on the payload it was
  stated for.
- **`core-load`'s own world, publishing its `level`.** goal.md prefers this ("If `m1-acceptance`'s
  `core-load` world is on `main` ... the scenario publishes two `Fixed64` component values (standing for a
  position) of each of its entities"), and `core-load` is on `main`. But it cannot give two: read this
  session, `CoreLoad`'s constructor registers `level` (one `Fixed64`, on all four archetypes), `extent`
  (`CoreLoadExtent`, two fields, which a publication refuses - T7's record) and `weight` (one `long`, on two
  archetypes). So the only component on every one of its 100,000 entities is one `Fixed64`, and a
  publication naming `level` and `weight` covers the 50,000 entities of two archetypes, not 100,000.
  Publishing `level` alone would measure half the payload the budget is stated on; T7 already measured that
  case at 347.8 us median, so it would prove nothing new. Adding a second `Fixed64` to `CoreLoad` would
  change `core-load`'s own world and void its committed baseline, which the goal forbids.
- **Naming `level` twice in one publication.** It would copy two columns of 100,000 `Fixed64` values and so
  cost what the real shape costs, but a row's two values would be the same number dressed as a place.
  Rejected: a scenario that reports a payload it does not have is not evidence.

**Sources:** the repo itself, read this session - `src/Economicon.Sim/CoreLoad.cs:44-55` (the three
components and the four archetypes), `WorldPublications.cs:118-131` (a published component is one `Fixed64`
or one count, and a component of several fields is refused), and goal.md *Performance*, whose own fallback
names this shape ("Otherwise the scenario builds the same entity shape itself (100,000 entities in 4
archetypes, 1,000 spawns and 1,000 removals per tick, a position of two `Fixed64` values on each), and
progress.md records that"). The condition goal.md puts on that fallback is `core-load` not being on `main`;
the reason it exists - that nothing else supplies two fixed-point values an entity - holds anyway, which is
what this record says for the owner.

**Chosen:** the scenario's own world, which is the fallback goal.md already describes. The reader's row is
`PublishLoadPlace` in `Economicon.Cli`: an `EntityId` and two `float`s, 16 bytes, which is the row T7's
follow-up asked `publish-load` to declare rather than reuse the 24-byte test one.

### Decision: how the copy's 0.5 ms is enforced (T8, 2026-12-11)

**Options:**

- **A pair of passes and an added-cost allowance** (chosen). The watched pass's median may add at most
  500 us over the unwatched one's (`AddedCostLimit`, the mechanism `command-load` states the epic's
  millisecond with). The two are the same world over the same ticks and differ in the subscription and the
  reader thread alone, so the difference is the copy and the hand-over and nothing else - which is what
  goal.md *Performance* asks for ("the time of the `Publish` copy of the subscribed publications, measured
  as its own step rather than as the whole tick"). Both medians are measured in one pass on one machine, so
  the allowance holds or fails whatever the machine's speed.
- **A 0.5 ms budget on the whole tick.** One scenario and no new baseline, and strictly stronger than the
  goal's number, so it would be a tightening and not a loosening. Rejected on the measurements below: the
  world's move and churn cost 103 us of median between them and the tick's own median is 615 to 683 us, so
  a 0.5 ms whole-tick budget would fail on work the goal never budgeted and would hide whether the copy
  itself was inside 0.5 ms.
- **A new limit kind: a budget on one named system of the scenario's world.** The copy is a system
  (`engine:publish`), and its three times are already reported per system, so this would judge the number
  directly. Rejected for now: it is a new public shape on `BenchmarkScenario` and in `ScenarioJudgement`
  for one scenario, where an allowance between two passes is a mechanism the suite already has and the owner
  has already seen (`command-load`). Noted as a follow-up.

**Sources:** `src/Economicon.Cli/ScenarioJudgement.cs:124-175` (how an added-cost allowance is read and
failed) and `EngineSuite.CoreLoadBudgets.cs:100-106` (`command-load`'s own use of it, the owner's reviewed
precedent), both read this session; and the measurements below, which are this session's own runs.

**Chosen:** the pair. The copy's own median, 99th percentile and maximum are reported beside it from the
world's metric series, so the owner reads the direct number as well as the judged difference.

### Decision: where an outbound sim event channel would sit (T8, 2026-12-11)

Design section 4.7 names outbound events as "what presentation, logs and metrics receive at `Publish`", and
section 4.2 puts the data copy at the same boundary. No channel is built here; this is where one goes.

**Where it sits.** `WorldEvents` keeps one buffer per event type and clears them when the tick closes, and
read this session, `World.RunTick` (`World.cs:293-311`) runs the Publish phase - and so `PublishStep` -
*before* `_events.CloseTick()`. So the tick's outbound events are still queued at the moment the copy runs:
the step already stands at the one point where both the data and the events of the tick are available.

**What it reuses unchanged.** `PublishStep` walks `WorldPublications.All` and asks each
`RegisteredPublication` to copy; T7 split that into `RegisteredTablePublication` and
`RegisteredEntityPublication`. A channel is a third sibling, `RegisteredEventPublication`, copying the
tick's events of one type into the same `Publication<T>` and the same `PublicationHandover<T>` the data
uses - one event a row, the row count the events of the tick, previous values off. Every member of
`Publication`, `Publication<T>`, `PublicationHandover<T>`, `World.Subscribe`, `World.Unsubscribe` and
`World.CopyCountOf` keeps its meaning, the wait counts and the capacity refusal are the ones already tested,
and the copy's time, rows, bytes and waits already count it (the metrics are over `All`).

**What it would add, and nothing it would change.** One optional list on `PublicationDeclaration`
(`Events`, beside `Columns` and `Components`, refused together with them as those two already refuse each
other), and one more `Write` overload on `IPublicationWriter<T>` for a span of one event type - additive in
exactly the way T7 added `Write(ReadOnlySpan<EntityId>, Span<T>)`. No existing member changes, so no reader
written against this goal's surface would have to be rewritten to keep reading data.

### Measurements (owner's PC, Ryzen 9 9950X3D, Windows 11 x64, 16 logical processors, Release)

`econ bench engine`, 1,001 measured ticks after 300 warm-up, beside the owner's own load (a QEMU virtual
machine, Steam and Docker), which is how a number measured on a busy PC is judged (goal.md, *Decisions
already made*). The five `--record` runs that made the baselines:

| Run | The tick with a view (ns) | The tick with none (ns) | What the view added (ns) | The copy itself, median (ns) |
|-----|-----|-----|-----|-----|
| 1 | 683,100 | 260,200 | 422,900 | 358,800 |
| 2 | 676,000 | 286,700 | 389,300 | 379,600 |
| 3 | 615,200 | 255,900 | 359,300 | 353,600 |
| 4 | 592,600 | 250,800 | 341,800 | 325,000 |
| 5 | 626,700 | 252,600 | 374,100 | 359,500 |

**The budget.** The copy may add 500,000 ns to the median; the five runs added 341,800 to 422,900 ns, so the
widest is 85 % of it. The copy's own median off the world's metric series was 325,000 to 379,500 ns, 65 to
76 % of the same 500,000 ns. Both numbers are inside the budget on every run, on a PC that was not quiet.

**The committed baselines** (`benchmarks/baselines.jsonl`, two lines added and no existing line touched),
the median of those five runs each:

| Scenario | Median | 99th | Max |
|------|------|------|------|
| `engine:publish-load` | 626,700 ns | 747,800 ns | 880,200 ns |
| `engine:publish-load-no-view` | 255,900 ns | 376,400 ns | 495,900 ns |

**The judged run** that follows those five, `econ bench engine --json` against the baselines just
committed: **26 scenarios, 26 passed, 0 failed**, so every scenario the suite already had still meets its
budget and its stored baseline, and neither of those baselines was re-recorded. `engine:publish-load` came
in at a median of 630,300 ns, adding **360,500 ns** over `engine:publish-load-no-view`'s 269,800 ns against
the 500,000 ns it may add, and allocating **0 bytes**.

**What the world itself reports** in that judged run, from its own metric series: a copy median of
**355,000 ns**, a 99th percentile of 369,400 ns and a maximum of 396,500 ns; **100,000 rows** and
**3,200,000 bytes** a tick (100,000 rows of 16 bytes, twice over, because the place of the tick before
travels beside this tick's); **1** publication copied; **sim waits 0** and **reader waits 0**. The reader
thread took **1,301** publications, which is every tick of the pass, warm-up included. The pass nobody
watches reports the same four series with 0 rows, 0 bytes, 0 publications and a copy median of 0 ns, which
is the walk over one publication that has no subscriber.

**What the rest of the tick costs**, which is why the budget is read as a difference and not as a whole-tick
limit: the move takes 63,900 to 70,200 ns of median and the churn 37,300 to 46,500 ns, and
`engine:publish` - the copy - takes 200 ns in the pass nobody watches, which is the walk over one
publication that has no subscriber.

**Publishing still changes nothing.** Both passes end on the same final state hash,
`0xB927F6CD922FC1C5`, over the same 1,401 ticks: the one with a subscriber, previous values and a reader on
another thread leaves the world exactly where the one with no subscriber does. That is goal item 4's rule at
full size, beside the hash-trail tests T5 pinned it with.

### Evidence

- `pwsh -NoProfile -File scripts/check.ps1`: `GREEN in 21.4s` (build 7.1 s, fast tests 12.2 s, guard scan),
  after one red run whose only failure was an unrelated passing test, `Run_TimesTheMeasuredTicks_...`, at
  1.0 s on a machine busy with the owner's load: the limit Q1 is parked about, not a finding about this task.
- `pwsh -NoProfile -File scripts/check.ps1 -Full`: `GREEN in 363.4s` (Release build 10.4 s, all tests
  350.8 s, guard scan 2.2 s), which is goal item 8's first line. One red run before it, whose only failure
  was `Bench_TheEnginesSuite_RunsEveryTickOfDiagLoad_AndReportsItWithNoByteAllocated`: that test records a
  zero baseline for every scenario of the suite, so the two new ones had to be added to its list - the
  legitimate kind of test change, because this task adds those scenarios (the tests rule, *Never weaken a
  test to get green*).
- `tradegame-game` on `main` at `89dfc51`, `git status --porcelain` empty before the run, with the
  environment variable `EngineRoot` set to this worktree's path with its trailing slash and the working
  directory in that repo: `pwsh -NoProfile -File scripts/check.ps1 -Full` gave `GREEN in 7.9s` (build 4.4 s,
  all tests 3.3 s, guard scan 0.1 s), exit 0, and `git status --porcelain` printed nothing afterwards - no
  file in that repo changed. Goal item 8's second line.
- `econ bench engine --json` in Release on the owner's PC: **26 scenarios, 26 passed**, the numbers above.
- Fast tests, 7 in `WorldPublicationMetricTests` (`tests/Economicon.Sim.Tests`): the four series a world with
  publications samples, each pinned to a number the test owns rather than to the machine - the clock the host
  hands the world steps by a fixed amount per reading, so the copy's time is exactly that step in
  nanoseconds. `Advance_WithAViewSubscribed_SamplesTheRowsAndTheBytesTheCopyHandedOver`,
  `..._SamplesWhatTheCopyTook`, `..._SamplesASimSideWaitCountOfZero`,
  `Advance_WithNoViewSubscribed_SamplesNoRowsAndNoBytesButStillTheTimeOfTheStep`,
  `Advance_AfterAViewUnsubscribed_SamplesNoRowsAndNoBytesAgain` (the bug it catches: leaving the last copied
  tick's rows standing as the world's latest numbers after a view goes away),
  `Advance_WithAPublicationOfPreviousValues_SamplesTheBytesOfBothHalves`, and
  `Metrics_OfAWorldWhoseModulesRegisteredNoPublication_HaveNoCopySeries` (a world with nothing to publish
  gains no series, which is what "any world with publications" means).
- Fast tests, 4 in `PublishLoadTests` (`tests/Economicon.Sim.Tests`), the scenario's world at the fast tier's
  size: `Advance_OfAFilledWorld_PublishesEveryEntitysPlace`,
  `Advance_OfASecondTick_HandsEveryEntityThePlaceItHadTheTickBefore`,
  `Advance_OfAHundredTicks_KeepsTheWorldAtTheSizeItChurnsAt` (the churn removes as many as it spawns and the
  copy ran on every tick), `Module_OfASizeThatDoesNotSpreadOverItsArchetypes_IsRefused`.
- Fast tests, 4 in `EngineSuitePublishLoadTests` (`tests/Economicon.Cli.Tests`):
  `Scenarios_TheEnginesSuite_HoldThePublicationPairAtCoreLoadsEntityShape` (the sizes, the allowance, and
  that neither pass may allocate), `Publications_BeforeAPassHasRun_AreNoTicksAndNoPublications`,
  `Write_AColumnOfCounts_IsRefusedBecauseThePlacesAreFixedPoint`,
  `Write_AColumnOfPlaces_ConvertsEachToTheFloatingPointARowHolds`.
- Slow test, 1 added to `EngineSuitePublishLoadTests`:
  `BenchJson_ThePublicationPair_CarriesTheCopysTimesItsRowsAndBytesAndBothWaitCounts` - a real pass of both
  scenarios through the verb, asserting the `publications` field's three times, 100,000 rows,
  3,200,000 bytes, one publication copied, both wait counts 0, 0 bytes allocated, a positive reader take
  count and 100,000 entities left alive, and that the unwatched pass copied nothing.
- Looked at, not only asserted: the text report's own line for the watched pass -
  "publications 1, copy median 364200 ns, 99th percentile 401800 ns, maximum 429000 ns, rows 100000,
  bytes 3200000, sim waits 0, reader waits 0" - and its systems line, where `engine:publish` is the slowest
  system of the tick at 364,500 ns while the same world unwatched spends 200 ns there. The two passes'
  final state hashes printed the same 16 digits, which is publishing changing nothing at full size. And
  `dotnet run -c Release --project src/Economicon.Cli -- run scenarios/turn-order.json --json` still gives
  exit 0 and `"pass":true`, so a world whose modules registered no publication is untouched.

### Notes for review

- `benchmarks/baselines.jsonl`: two lines added, `engine:publish-load` and `engine:publish-load-no-view`,
  each the median of five `--record` runs on the owner's PC. No existing line was touched - the verb records
  only a scenario whose one failure is its missing baseline (`BenchCommand`), and the diff is two added
  lines and nothing else.
- `src/Economicon.Sim/PublicAPI.Unshipped.txt`: 27 lines added - the four metric series names on `World`, so
  a host or a mod can find the copy's numbers on a world's sampler by name rather than by guessing a string,
  and `PublishLoadModule`'s own surface, which is a scenario world a host builds exactly as it builds
  `CoreLoadModule`'s.
- `src/Economicon.Core/PublicAPI.Unshipped.txt`: 10 lines added - `ScenarioPublications` and
  `BenchmarkScenario.Publications`, which is how a scenario of the engine's, a game's or a mod's says what
  its world's publications cost, beside the `Systems` and `StateHashes` it already says.
- `tests` - two scenario lists in `EngineSuiteTests` extended by the two new names (`WorldScenarios` and
  the list in `Scenarios_TheOthers_CountNothing`), because the pair runs a world and counts numbers of its
  own. No test's expectation was weakened; both lists are exhaustive by construction.
- The notes the check lists from T2, T6 and T7 have their reasons in those entries.

### Follow-ups

- A budget on one named system of a scenario's world would judge the copy's own median directly, where the
  pair judges the difference between two medians. The decision record above weighs it; nothing else in the
  suite wants it yet.
- Nothing in `econ run` loads a module that registers a publication, so a world's four publication series
  can only be seen through `econ bench`. A scenario file naming `engine:publish-load` and a line in
  `ModuleCatalog.OfTheEngine` would show them through `econ run --json` too, for a world with no subscriber;
  a world with one needs the frame loop `m4-game-host` builds. T6 left the same gap for the mod's floor.
- `PublishLoad`'s move is single-threaded, where `core-load`'s visits are chunked. The scenario measures the
  copy and not the visit, so the tick around it is deliberately light; a scenario that wanted the copy
  beside a full parallel tick would run `core-load`'s world with a publication of its `level` beside it,
  which `PublicationAllocationTests` already does at the fast tier's size.
- `engine:publish-load-no-view` exists to be the pair's other half and has a baseline of its own. If the
  suite ever gains a limit on a named system's time, that scenario and its baseline could go.

## Adversary round 1 (2026-12-11)

**Verdict: FIX FIRST.** The adversary ran `scripts/check.ps1 -Full` green in its own detached worktree at
`3cde303` (507.9 s on a busy PC), ran `econ bench engine --json` in Release (26 scenarios, 26 passed, no
baseline moved more than +-0.7%, `engine:publish-load` copy median 356.7 us, 0 bytes, both wait counts 0, the
watched and unwatched passes ending on the same hash `0xB927F6CD922FC1C5`), probed the copy at 100,000,
400,000 and 800,000 entities with `Allocation.Measure` at 0 bytes at every size, read the hand-over's memory
ordering line by line, and mutated six behaviours - every mutation was caught by the existing suite.

**Findings**

1. **A tick whose copy threw leaves the publication's per-tick state behind, and the world then never
   publishes again** (`src/Economicon.Sim/Publication{T}.cs:331-355`, `RegisteredPublication.Copy`). `RowsFor`
   advances `_copied[column]` before the reader's writer runs, and `StartTheNextTick` is only reached after a
   successful `Publish`. `World.Advance`'s own contract is the opposite: after a failed tick "the next Advance
   runs the tick over on a world whose per-tick state is empty". So one exception out of a reader's writer
   poisons the publication for the rest of the run: every later tick appends to the stale column counts and
   fails with a misleading capacity error, even once the writer is fine again. The goal ships writers that
   throw by design (`PublishLoadPlaceWriter`'s count overload, `FloorView`'s two refusals), so a mod that
   declares a column kind its writer does not handle lands here, and so does any writer bug. T2's follow-up
   named this case but claimed nothing in the repo has a writer that throws, which is not accurate.
   **Taken as a task (T9).** It breaks an engine contract the goal's own use reaches, and the fix is to reset
   the per-tick state at the start of the copy rather than after the publish.

2. **CI is red at the head commit** (run 48856488462: `check (windows-latest)` and `compare-trails` failed;
   ubuntu, macOS and native-aot green). The Windows failure is `Dispose_RemovesTheCopy` in
   `tests/Economicon.Quality.Tests/RepoCopyTests.cs`, a file this goal does not touch, timing out on
   `git add --all` after 60 s on the hosted runner; `compare-trails` then had 3 of 4 trails (the three that
   arrived are byte-identical). `main`'s own run 48738296171 failed the same way on a different quality test,
   so this is a pre-existing hosted-runner flake and not this goal's code. **Not a task:** the branch is
   pushed again with T9's work, and the next finish session judges CI on its own head commit.

**Non-blocking notes recorded here, not taken as tasks** (workflow doc, *Keep the goal the size it was
approved at*): the wait counts are compile-time `0`, so no test would notice a spin added later (the
wait-freedom itself was traced path by path and holds); a table publication that outgrows the reader's
buffers fails mid-tick without naming the publication, where the entity path names it, and a table store's
row count is known at build time so `World.Subscribe` could refuse it instead; the four publication metric
series are only reachable through `econ bench engine` (already a T8 follow-up); subscribing one
`Publication<T>` to two IDs or two worlds is not refused and fails later from the hand-over; a
`PublishedRows<T>` span stays readable after `Release()`; and the copy's cost past publish-load's size is
3.9 ns a row at 100,000 but 7.2 ns a row at 800,000, so a world four times the size would need re-measuring.
The full gate measured 729.6 s in this worktree (busy PC) against the 363.4 s recorded under T8; the gate's
time is not a budget and both runs were green.

## T9 (2026-12-11): every tick's copy starts from a clean slate

The adversary's first finding, fixed: a tick whose copy threw left the publication's per-tick state behind,
and every later tick of that publication then failed with a capacity error naming rows no tick ever had.

**What changed.** `Publication<T>`'s per-tick state (how many rows each column covers, how many columns the
tick used and how many entity ids it named) is now cleared where the world starts a tick's copy
(`RegisteredPublication.Copy`, before the first column and before the access check is entered) instead of
only at the end of a successful `Publish`. `Publication.StartTheTick` is the one internal call that does it;
`Subscribed` no longer clears it, because the copy that takes a subscription up clears it anyway. `Publish`
still clears at the end as well, and that is deliberate rather than left over: `Copy` and `Publish` are
public, so a caller that drives one publication by hand has no other way to say a tick is over. The comment
on each call says which case it is for.

**Why it was wrong.** `World.Advance`'s own contract is that a failed tick leaves the world's per-tick state
empty and the next `Advance` runs the tick over (`src/Economicon.Sim/World.cs:258-275`). The copy was the one
part of the tick that did not honour it, and the goal ships two writers that throw by design
(`PublishLoadPlaceWriter`'s count overload, `FloorView`'s two refusals), so a mod whose writer does not
handle a column kind it declared landed here, as did any writer bug.

**Evidence.**

- `pwsh -NoProfile -File scripts/check.ps1`: `GREEN in 24.5s` (build 10.8 s, fast tests 11.5 s, guard scan
  2.2 s). No note added by this change; the six notes listed are T2's, T6's and T8's, with their reasons in
  those entries.
- Three fast tests, each red before the fix and green after it (checked by commenting the one new call out
  and running them):
  - `WorldPublicationTests.Advance_AfterATickWhoseWriterThrew_StillPublishesTheNextTick` - the adversary's
    probe: a writer that refuses its first column fails the first `Advance` with its own exception, and the
    second `Advance` hands over all three rows of the tick with the tick's own east, north and people values.
    Without the fix the second `Advance` threw "A publication of 6 rows does not fit buffers of 3 rows".
  - `WorldEntityPublicationTests.Advance_AfterATickWhoseWriterThrew_StillPublishesEveryEntityTheNextTick` -
    the same on the entity path, where the copy also builds up the entity of every row: the writer refuses
    the second call (the entities of the carts' table are copied first), so a column is left part-copied.
    Without the fix the next tick failed for naming 3 entities and copying 6 rows.
  - `WorldPublicationTests.Advance_AfterATickWhosePublicationDidNotFitTheReader_FailsAgainWithTheRowsItReallyHas`
    - a copy that genuinely does not fit says so with the real counts on every tick (5 rows into buffers of
    3), and nothing is handed over. The bug it catches is a fix that counted a column's rows before checking
    they fit, which would double the counts in the message tick after tick.
- `tests/Economicon.Sim.Tests/RefusingPlaceWriter.cs` is new: a reader's writer that refuses one named call
  of a tick's copy and converts every other, beside `StoreWritingPlaceWriter`, which is the same idea for a
  writer that writes a store.
- All 74 publication tests of `tests/Economicon.Sim.Tests` pass, `PublicationAllocationTests` included, so
  the sim thread still allocates 0 bytes a tick with publications, previous values and a reader on another
  thread.
- Looked at, not only asserted: `dotnet run -c Release --project src/Economicon.Cli -- bench engine --json`
  on the owner's PC, exit 0, every scenario passing. `engine:publish-load`: 100,000 rows and 3,200,000 bytes
  a tick, 1 publication copied, sim waits 0, reader waits 0, 0 bytes allocated, 100,000 entities alive,
  1,301 reader takes, copy median 367,000 ns (99th 539,800 ns, maximum 907,600 ns) and the pair's added cost
  median 409,700 ns against the 500,000 ns the scenario allows. The copy's own median is +0.6 % against
  T8's 364,200 ns; the scenario's whole-tick median is +5.7 % against its baseline on a PC that was busy
  with the gate and a test run, which the verb reports and does not fail on. Both passes still end on the
  same state hash.

**Decisions.** No mechanism was chosen here: the fix moves one call, and the shape of the hand-over and the
copy is T1's and T7's. The one judgement is keeping the clear at the end of `Publish` as well as at the start
of the copy, for the public `Copy`/`Publish` pair a host may drive itself; the alternative was to drop it and
leave an outside caller no way to end a tick, which would make the public API a trap.

### Follow-ups

- The entity publication's own per-tick lists (`_ids`, `_archetypes` and their counts in
  `RegisteredEntityPublication`) are rebuilt by every copy and swapped only after a hand-over, so a failed
  tick leaves them consistent; nothing to fix there, but a test naming that invariant does not exist.
- T2's follow-up about a part-written buffer is corrected in place in that entry.

## Adversary round 2 (2026-12-11)

**Verdict: FIX FIRST.** Round 2 re-checked round 1's two findings only, at `a9ffc88`. It ran
`dotnet test tests/Economicon.Sim.Tests` (611 passed, 0 failed, 0 skipped; 74 of 74 publication tests, the
allocation tests included), mutated T9's fix both ways to show each of its two clears is tested, and wrote
nine probes in its own worktree. It did not repeat the full gate, which this session ran green here
(395.9 s).

**Round 1's findings, re-checked**

1. **Partly settled.** T9's fix to `Publication<T>`'s per-tick state is right and no mutation of it survived:
   the clear at the start of `RegisteredPublication.Copy` and the clear at the end of `Publication<T>.Publish`
   are each covered by tests that go red without it. Probes confirmed a failed tick leaves previous values,
   `Unsubscribe`, a fresh subscriber, a re-subscribed `Publication<T>`, the declared-access check and the
   entity publication's `_ids`/`_archetypes` all consistent. But the same bug class is still live one layer
   down, in the hand-over - see the new finding below.
2. **Settled.** The round 1 flake verdict stands. `Dispose_RemovesTheCopy` is in
   `tests/Economicon.Quality.Tests/RepoCopyTests.cs`, which this goal does not touch, and it fails by timing
   out while shelling `git add --all` in a repo copy; `main`'s own run 48738296171 failed the same way, and
   in run 48856488462 only `check (windows-latest)` and the dependent `compare-trails` were red while ubuntu,
   macOS and native-aot were green - a pattern no change inside `Economicon.Sim` produces.

**New finding: a tick that fails wedges the world when more than one publication is subscribed**
(`src/Economicon.Sim/PublicationHandover{T}.cs:189-193` with `src/Economicon.Sim/PublishStep.cs:84-88`).

`PublishStep.Run` copies and hands over the subscribed publications one at a time, and `World.Advance` re-runs
the *same tick number* after a failure. A publication that was already handed over on the failed tick has
advanced its hand-over's `_published` watermark, so on the retried tick its own `Publish` throws
`"Tick N is not after tick N"`. From then on every `Advance` throws from the *good* publication, and the
message names neither the real cause nor the real publication. So T9's third acceptance item (a later tick
that does not fit still fails with the real counts) holds only for a world with one subscribed publication.
Two probes, both red at `a9ffc88`:

- `P6`: two publications subscribed, one with buffers too small for its rows. The first `Advance` fails with
  the capacity error goal item 6 chose; the second fails with `Tick 0 is not after tick 0` instead.
- `P1`: two publications subscribed, the second one's reader's writer refusing its first column (T9's own
  `RefusingPlaceWriter`). The first `Advance` throws the writer's exception; the second throws
  `ArgumentOutOfRangeException` from `PublicationHandover<T>.Publish`, through `RegisteredTablePublication.Hand`.

Goal item 3 supports several publications in a world, item 6 makes the capacity refusal the chosen behaviour,
and item 5 puts a mod's publication (whose writer may throw) beside the engine's, so the case is reachable:
one tick's failure in any publication bricks the world for the rest of the run.

The adversary's suggested shape, recorded for whoever fixes it: make the tick's hand-over all-or-nothing -
run every publication's copy pass first and the hand-over pass only after it, moving the
`RowsEveryColumnCovers()` consistency check into the copy pass so `Hand` itself cannot fail; or have
`RegisteredPublication` remember the tick it last handed over and skip a repeat of the same tick number.
Relaxing the watermark to `tick < _published` alone is not enough: the already-handed-over publication's
`_lastTick`/`_lastBuffer`/`_hasPublishedSinceSubscribing` would make the retried tick's previous values its
own, so a moving row would sit still for one blend span. Whoever moves `PublishStep.Run`'s ordering must
re-check that the four publication metrics are still summed after the hand-over pass.

**This was the second round, so no task was added** (finish-goal skill, *One round per session, two rounds at
most*). The finding goes to the owner in summary.md and the goal's status is **needs owner**. The engine's own
use today subscribes one publication per world, which is why every test and `publish-load` pass.

**Non-blocking notes round 2 recorded.** T9's double clear is coherent and both calls are justified
(`Publication.Publish(long)` and `Publication.Copy(int, ...)` are both public, as the comment says).
`_rowsPublished` is deliberately not cleared by `StartTheTick`, and `RowsLastCopied`/`BytesLastCopied` are
written only after a successful hand-over while `Advance` throws before the tick's metric close, so no stale
metric escapes. Round 1's own non-blocking notes were re-read and still judged non-blocking. The entity
publication's per-tick lists survive a failed tick consistently, but no test names that invariant.

**Gates re-run at round 2** (because T9 changed engine code after T8 measured it): this worktree
`pwsh -NoProfile -File scripts/check.ps1 -Full` gave `GREEN in 395.9s` (build 28.5 s, all tests 365.0 s,
guard scan 2.4 s) with the same six notes T2, T6 and T8 explain; and `tradegame-game` on `main` at `89dfc51`,
`git status --porcelain` empty before and after, `EngineRoot` pointing at this worktree, gave `GREEN in 9.7s`,
exit 0, with no file in that repo changed. Goal item 8's first two lines, re-proven at the head.

## CI at the branch head (2026-12-11)

Run 48866394489 on `477ee22`: `check (windows-latest)`, `check (macos-latest)` and `native-aot` **green**
(so round 1's Windows `RepoCopyTests` flake did not recur), `check (ubuntu-latest)` **red**, and
`compare-trails` red as a consequence - its step reported three trails instead of four, the three that
arrived byte-identical, because the red job uploads none.

**The ubuntu failure is this goal's own test, and it is racy.** Inside
`PublicApiGateTests.Check_WithAPublicApiChangeAndTheDeclaredApiUntouched_IsRedNamingTheSymbolUntilItIsReverted`
(which runs a nested fast gate), that nested run went red on
`WorldSubscriptionTests.SubscribeAndUnsubscribe_FromTheReadersThreadWhileTheWorldAdvances_StartAndStopTheCopy`
(`tests/Economicon.Sim.Tests/WorldSubscriptionTests.cs:140`):

```
Assert.That(firstAfterResubscribing, Is.GreaterThanOrEqualTo(away.To))
  Expected: greater than or equal to 3123
  But was: 2370
```

**Why.** The quiet stretch asserts `away.Took <= 1`, so taking **nothing** during it is allowed. When the
reader takes nothing, the publication the hand-over was still holding from before the `Unsubscribe` (a tick at
or before `away.From`) is never taken, and the first `TryTake` after re-subscribing returns that one rather
than a fresh copy. The hand-over is behaving correctly - it holds the newest publication until a reader takes
it, and re-subscribing does not throw one away - so this is the test's assertion being too strong, not a bug
in the hand-over. On the hosted ubuntu runner the reader thread was descheduled for the whole stretch (the
world went from tick 2370 to 3123, 753 ticks, where the stretch asks for 50), which is exactly the case
goal.md *Risks* names: "A reader thread on a loaded PC can be descheduled for long stretches... timing tests
judge only counts and order, never wall time."

**What the fix would be** (recorded, not done here): have the test drain the hand-over once after
`Unsubscribe` and before re-subscribing - or assert `firstAfterResubscribing >= away.To` only when
`away.Took == 1`, and otherwise assert that the one it took is the publication from before the gap. Either
keeps what the test is for (a subscription taken up at the next copy) without depending on the reader thread
being scheduled during the gap. The two other threads-and-ticks assertions in the same test (`away.Took <= 1`,
`away.Newest <= away.From`) are already load-proof.

**No task was added.** This was the second adversary round, so the finish-goal skill allows none; the failure
goes to the owner in summary.md with the goal's status **needs owner**, beside round 2's finding. It is not a
weakened check: nothing was skipped, loosened or suppressed, and the local full gate is green
(`GREEN in 395.9s`), as are three of CI's four jobs.

## Fixes after the final review (2026-12-11)

Both problems above were fixed on this branch after the review, by the orchestrator's instruction (the
owner's standing instruction is to fix technical problems with the recommended option). No new task was
added to plan.json; this section is the record.

**The racy subscription test** (`34d891e`, `test: drain the hand-over before subscribing again`). The
helper behind `SubscribeAndUnsubscribe_FromTheReadersThreadWhileTheWorldAdvances_StartAndStopTheCopy` now
takes once more after the quiet stretch, which is the drain a reader held off for all of it still makes, so
the publication the hand-over kept from before `Unsubscribe` can no longer be the first one taken after
subscribing again. Every assertion is unchanged and at full strength: `away.Took <= 1` and
`away.Newest <= away.From` now also cover the drained take, and `firstAfterResubscribing >= away.To` stays.
Red first: with the drain held off and the reader yielding through the stretch, the test failed the way CI
did (`Expected: greater than or equal to 323, But was: 158`); with the drain it passes.

**The wedge after a failed tick** (`e0a5bda`, `fix: hand a tick's publications over all or nothing`).
`PublishStep.Run` now makes two passes: every subscribed publication is copied first, and only when all
copies succeeded does a second pass hand them over and sum the four metrics. `RegisteredPublication.Copy(long)`
became `Copy()` and `HandOver(long)`, and the columns-cover-the-same-rows check moved into the copy pass as
`Publication.CheckTheCopy()`, so the hand-over itself cannot refuse after another publication was handed over.
A failed tick therefore hands nothing over, and the retried tick number is still above every watermark. Three
tests in `WorldPublicationTests`, each red at `34d891e` with `Tick 0 is not after tick 0` (or the
`ArgumentOutOfRangeException` from the hand-over) on the retry:

- `Advance_AfterATickWhoseSecondPublicationDidNotFitItsReader_FailsWithTheRealCauseUntilItFits`: the retry
  fails with the capacity refusal again, and once the reader's buffers fit, both readers take tick 0.
- `Advance_AfterATickWhoseSecondPublicationsWriterThrew_HandsEveryPublicationTheTickOver`: after the writer's
  throw, both readers take the same later tick with the right values.
- `Advance_AfterATickWhoseSecondPublicationsColumnsCoverDifferentRows_FailsWithTheRealCause`: pins the moved
  consistency check, the third way a copy can be refused.

"places:other-view" sorts before "places:view" in the ordinal order `PublishStep` runs, so in each test the
good publication's copy comes first, which is the order that wedged. All new members are internal: no public
API file, baseline or budget changed. `PublicationAllocationTests` (0 bytes a tick) passes unchanged.

**Gates.** Fast gate `GREEN in 17.2s` with the same six notes as before; the publication filter
(`FullyQualifiedName~Publication` in `Economicon.Sim.Tests`) 77 passed, 74 before the fix;
`pwsh -NoProfile -File scripts/check.ps1 -Full` `GREEN in 256.2s` (build 14.5 s, all tests 239.4 s, guard scan
2.3 s) with the same six notes.

**`publish-load` after the fix** (`dotnet run -c Release --project src/Economicon.Cli -- bench engine --json`,
Ryzen 9 9950X3D, Windows 11 x64, a busy machine): `engine:publish-load` adds **345,300 ns** of median tick
time over `engine:publish-load-no-view` against the 500,000 ns allowed, allocates **0 bytes** a tick, copies
100,000 rows and 3,200,000 bytes, sim waits 0 and reader waits 0, and ends on the same final state hash
`0xB927F6CD922FC1C5`. Its median, 598,800 ns, is under the stored 626,700 ns. That run printed 25 scenarios
as failed for "the baseline for this machine is missing": this session ran outside the agent job, so the
machine key read 32 logical processors where every stored baseline was recorded inside it at 16. That is the
environment, not a regression, and nothing was re-recorded.

**CI on `a017bc5`** (runs 48872937558 and 48872946344, push and pull request for one commit): ubuntu and
native-aot green in both; macOS and Windows green in one each. The two red jobs were timeouts in
`PublicApiGateTests`' nested gate (Windows: `git add --all was stopped after 00:01:00`, round 1's runner
flake; macOS: the nested gate stopped after 5 minutes in a 1,449 s test run), and `compare-trails` red only for
the missing fourth trail, the three that arrived byte-identical. No publication or subscription test failed.
Re-running the red jobs is a `gh` command outside the agent's set, so it is left to the owner.
