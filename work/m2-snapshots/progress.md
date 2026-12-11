# Progress

## Planned 10 tasks, 2026-12-10

Planned from `goal.md` (approved), `CLAUDE.md`, `docs/agents/workflow.md`, design sections 4.1, 4.3, 4.7 and 6,
and the code the goal touches (`IStateStore`, `IWorldStore`, `TableStore`, `ByteForm`, `EntityIdStore`,
`EntityIdAllocator`, `WorldStores`, `World`, `World.Commands`, `ByteWriter`/`ByteReader`,
`Economicon.Content`, `src/Economicon.Cli`'s `EngineSuite`, `benchmarks/baselines.jsonl`).

**Why 10 and not 6 to 8.** `goal.md` has 10 *Done when* items (it estimates "about 8 tasks"). Its *Risks and
unknowns* asks in so many words for the measurement, the two types, the compression spike and each
implementation to be separate tasks, for context size. Three items are too large for one session each and are
split: reading every store's byte form back (T3) from the snapshot that uses it (T4); the snapshot (T4) from
restore and the continuation check (T5). The mod proof (T9) and the scenario file (T10) stay separate because
the first is the moddability gate for the whole goal and the second waits on another lane. No task is only a
test, a doc record or a gate re-run.

**The dependency state at planning time** (`git fetch` in this session):
- `origin/main` is at `f7ad2dc`, which already carries the empty `Economicon.Persistence` project (tier L,
  referencing `Economicon.Core` and `Economicon.Sim`, so it reaches `Economicon.Content` transitively) and its
  test project. **Every "[waits] ... needs the empty `Economicon.Persistence` project on `main`" clause of
  goal.md is therefore already satisfied**; T4 to T9 are not blocked.
- `m2-run-reports` is **not** on `main` (no scenario-file work in its history). T10 is the only task that
  waits; its first acceptance criterion carries the wait, which is not an owner question (goal.md, *Approach*,
  step 0).
- `Economicon.Content` is on `main`, as are all of M1, `m2-binary-format` (`ByteWriter`, `ByteReader`,
  `ByteFormatException`, `[ByteFormat]` and the generator, `ByteLimits`) and `m2-commands-events`
  (`World.QueuedCommandCount`, `World.GetQueuedCommand`, `World.EventQueueIsEmpty`, tunables in an engine
  table store).

**Numbers the plan was sized against.** `benchmarks/baselines.jsonl` has `engine:core-load` at a 2.06 ms
median and a 2.42 ms maximum on the owner's PC, so the slack to 13.9 ms is about 11.5 ms for a copy of
`core-load`'s stores plus the 32 MB large grid table. `TableStore.WriteBytes` already writes a header and then
each column as a blittable block (`ByteForm` aligns blocks to 8 bytes), so a direct block copy is available to
T1 as its second way of copying.

**Task order.** T1 (the measurement, the goal's named unknown) and T2 (the two types, which need no world and
unblock `m3-defs-database` T7 and T8) first. T2 has no dependency, so it can run before or beside T1. Then the
vertical slices in the order *Approach* gives: read-back (T3), snapshot (T4), restore and continuation (T5),
compression (T6), the background worker (T7), `autosave-load` in `econ bench` (T8), the mod proof and the two
gates (T9), the scenario file (T10, waiting).

**Owner files these tasks may change** (all marked `open` in `quality/protected-paths.txt`, each with its
one-line reason in this file when it happens): `src/**/PublicAPI.Unshipped.txt` (T2, T3, T4, T6, T7),
`benchmarks/baselines.jsonl` (T8, the first `autosave-load` baseline only) and `.verified.*` goldens (T2, and
T3 if a store's byte form must change to be read back). No task needs a process file.

**The "Gates" outcome** is confirmed by `finish-goal` (the full check and CI once, at the end); T9 carries the
local full gate and the `../tradegame-game` gate, since no task may exist only to re-run gates.

## T1: the boundary copy, measured, 2026-12-11

Throwaway code only: a console program in the gitignored `tmp/boundary-copy/` (eight files, in no project of
`Economicon.slnx`), built and run `-c Release`. Nothing was added to `src/`, no baseline was committed, and the
diff of this task is this progress entry, `plan.json` and `status.md` alone.

**The world it measured.** `core-load` at its own size (100,000 entities in four archetypes, ten visit systems,
a 65,536-row field store, 1,000 removals and 1,000 spawns a tick, every store hashed every tick) on a
`JobScheduler` of 8 threads, plus a second module registering one table store of 1,000,000 rows by four
8-byte columns as a 1,000 x 1,000 grid, filled once at setup and never written again, and one tunable (a world
whose modules register none has no tunables store at all - `WorldTunables.Build`, src/Economicon.Sim/WorldTunables.cs:144).
Copies were taken between ticks, each right after `World.Advance()` returned, which is where an autosave's copy
sits. The stores were listed through `World.HashTrail` (the only public way to list every store of a world
today) and copied through `IStateStore.WriteBytes`.

**Machine:** the owner's PC, AMD Ryzen 9 9950X3D (16 cores, 32 GB), Windows 11, Release, x64. Not idle: a
qemu VM, Steam and two games were resident while this ran.

**Bytes copied** (one snapshot of this world, 8 stores, 36,524,528 B = 34.8 MiB):

| Store kind | Store | Bytes |
|---|---|---|
| the large grid table | `engine:autosave-grid` | 32,000,024 |
| `core-load`'s stores | `engine:core-load-level` | 1,600,048 |
| | `engine:core-load-extent` | 1,200,032 |
| | `engine:core-load-weight` | 800,032 |
| | `engine:core-load-field` | 524,312 |
| | `engine:core-load-total` | 32 |
| | **together** | **4,124,456** |
| the entity ID store | `engine:entity-ids` | 400,016 |
| the tunables store | `engine:tunables` | 32 |

**Times**, three consecutive runs of 20 warm-up and 200 measured copies each (600 measured copies per way):

| What | Median (ms) | 99th (ms) | Max (ms) | Over 13.9 ms |
|---|---|---|---|---|
| tick, no copy | 2.240 / 2.232 / 2.261 | 2.631 / 2.716 / 2.714 | 2.957 / 2.731 / 2.764 | 0 of 600 |
| way 1 copy alone | 1.485 / 1.510 / 1.500 | 1.899 / 1.835 / 1.872 | 2.118 / 1.901 / 1.949 | 0 of 600 |
| way 2 copy alone | 1.479 / 1.560 / 1.587 | 1.790 / 1.945 / 2.237 | 1.867 / 1.998 / 2.492 | 0 of 600 |
| tick + way 1 copy | 3.815 / 3.898 / 3.864 | 4.605 / 4.962 / 4.527 | 4.792 / 5.011 / 4.548 | 0 of 600 |
| tick + way 2 copy | 3.984 / 3.905 / 3.932 | 5.023 / 4.465 / 4.490 | 5.180 / 4.480 / 5.099 | 0 of 600 |

**Allocated on the copying thread** (`Economicon.Testing`'s `Allocation.Measure`, 5 warm-up and 50 measured
copies, the process built with `ConcurrentGarbageCollection` off as that measurement requires): way 1 **0 B**
over 50 copies; way 2 10,000 B over 50 copies (200 B a copy: one small writer object per store that is not
block-copied, which pooling those writers would remove).

**`core-load`'s tick on this PC and the slack.** The committed baseline for `engine:core-load` on this exact CPU
(benchmarks/baselines.jsonl) is a median of 2.0569 ms, a 99th percentile of 2.2535 ms and a maximum of
2.4241 ms, so the slack to 13.9 ms is **11.48 ms** against its maximum and 11.84 ms against its median. This
spike's own tick, which is that world plus the unwritten 32 MB store, measured 2.232 to 2.261 ms median and at
most 2.957 ms, which agrees with the baseline. The copy needs 1.5 ms of the 11.48 ms.

**Does the budget hold?** Yes, with room: the worst tick with the copy in it over 600 autosave-shaped copies was
5.01 ms against a budget of 13.9 ms, and the copy's own worst was 2.12 ms against 11.48 ms of slack. The
owner's question under *Owner decides* (a different state layout) is **not** parked: copying the stores at the
tick boundary meets the budget, so T3 to T9 go on as planned. Two earlier runs, taken while the PC was busier,
had the **tick itself** spike to 11.09 ms with no copy at all and the copy to 29 ms; the tick-only spikes show
that noise is the machine and not the copy, and the three runs above were taken quieter, as *Performance*'s
"re-measured once the PC is quieter" rule allows.

### Decision: how the boundary copy is made (T1, 2026-12-11)
**Options:**
- **Way 1, each store's `WriteBytes` into a pooled growable `IBufferWriter<byte>`, one writer per store, reused
  between copies.** Measured 1.485 to 1.510 ms median, at most 2.12 ms over 600 copies, and **0 bytes**
  allocated on the copying thread. Uses only the seam every store already has
  (`IStateStore.WriteBytes`, src/Economicon.Sim/IStateStore.cs:21), so a mod's store and the engine's are
  copied by the same code with no registration, and the bytes are by construction the bytes M1 hashes
  (`TableStore.WriteBytes` and `HashOfTheForm` walk the same header and blocks,
  src/Economicon.Sim/TableStore.cs:176 and :212; the same in `Component`, src/Economicon.Sim/Component.cs:69,
  and `EntityIdStore`, src/Economicon.Sim/EntityIdStore.cs:53).
- **Way 2, one arena for the whole world's bytes, with a table store's columns block-copied straight out of its
  arrays** (`MemoryMarshal.AsBytes(table.Read<T>(column))` into the slice, the immutable header taken once at
  setup). Measured 1.479 to 1.587 ms median, at most 2.49 ms: **no faster than way 1**, inside run-to-run
  noise. It allocated 200 B a copy as written, and it needs a store to publish its column count and column
  types, which `TableStore` does not (src/Economicon.Sim/PublicAPI.Unshipped.txt:9-16): the spike had to name
  the three tables it knew by ID, which is not a thing the engine could do for a mod's store.
**Sources:** the experiment above (`tmp/boundary-copy`, 600 measured copies a way, three runs, Release, the
owner's PC) and, read in this session, the store byte forms it rests on: src/Economicon.Sim/TableStore.cs:11-30
(the form: version, column count, row count, type codes, zero padding to 8, then each column as it is in
memory), src/Economicon.Sim/Component.cs:69-85, src/Economicon.Sim/EntityIdStore.cs:53-66,
src/Economicon.Sim/WorldTunables.cs:135-183, src/Economicon.Testing/Allocation.cs:39-90. For the
contract way 1's pooled writer has to honour, "System.Buffers - .NET"
(https://learn.microsoft.com/en-us/dotnet/standard/io/buffers), read in this session: "GetSpan and
GetMemory return a buffer with at least the requested amount of memory. Don't assume exact buffer sizes",
"A new buffer must be requested after calling Advance to continue writing more data", and "There's no
guarantee that successive calls will return the same buffer or the same-sized buffer" - so a pooled writer
may hand out its whole remaining buffer and the stores' `writer.Write(block)` calls stay correct whatever
it returns. The page says nothing about pooling a writer's own buffer; the 0-byte measurement above is the
evidence for that.
**Chosen:** way 1. It is as fast as the block copy, allocates nothing, and is the only one of the two that
works for a store the engine does not know the layout of, which the moddability rule requires. T4 takes the
snapshot through `IStateStore.WriteBytes` into one pooled writer per store.

**What the later tasks are sized against.** From the bytes above:
- **Chunk size** (T6): the largest single store's byte form is 32,000,024 B, so a chunk must be far smaller than
  a store for "no single buffer holds a whole large store compressed" to mean anything. The size is passed in,
  with 1 MiB (1,048,576 B) as the number T6 benchmarks first: 31 chunks of the grid store, and a compressed
  scratch buffer of about a chunk. Every store's byte form is a multiple of 8 B, so a chunk boundary never
  splits a value when the chunk size is too.
- **Buffer pool size** (T7): one buffer per store at that store's byte size, 36,524,528 B for a snapshot of this
  world; with the rule that a snapshot may be taken while the previous one is still being written, two sets,
  about 73 MB. The pool holds whole-store buffers, so each is in the large-object heap and none is copied
  again; that is what T7's "0 bytes on the sim thread" rests on.
- **Read limits** (T6): the limits are passed in, sized from this snapshot: a per-chunk decompressed limit of
  the chunk size the snapshot states, and a whole-snapshot limit a host sets (the default T6 tests against is
  four times this world's 36.6 MB, 150,000,000 B), so a corrupt chunk length cannot make the reader take the
  memory before it refuses.

**Follow-ups noticed** (not tasks: T3 and T4 reach them as part of what they already do):
- There is no public way to list every store of a world; the spike went through `World.HashTrail`, which needs a
  closed hash tick. T4 needs one that does not.
- `TableStore` does not publish its column count or column types, so nothing outside it can read its bytes back
  into the right columns. T3 has to add that (it is the read-back task).
- A world whose modules register no tunable has no tunables store, so T5's "a store the snapshot has and the
  world does not" refusal must not assume the tunables store is always there.

## T2: the content-reference type and the ID table, 2026-12-11

Two public types in `Economicon.Content` (`ContentRef`, `IdTable` with `IdTableSection` and `IdTableBuilder`),
the two changes in `Economicon.Sim` that let a reference sit in the state a world keeps, and 50 tests. Nothing
here needs a world, a snapshot or `Economicon.Persistence`, so `m3-defs-database` T7 and T8 can take these
types as soon as they reach `main`.

**Evidence.** `pwsh -NoProfile -File scripts/check.ps1`: `GREEN in 36.1s` (build, fast tests, guard scan).
The tests, all green: `ContentRefTests` (11), `ContentRefGoldenTests` (1), `ContentRefInStateTests` (5, in
`Economicon.Sim.Tests`), `IdTableTests` (13), `IdTableBytesTests` (18), `IdTableFuzzTests` (2, the fast tier
at 43 ms and the slow tier at 1 s). The slow fuzz tier reported
`100000 cases, 14570 read whole; the most allocated was 9264 B, on 698 bytes of input`.

Two earlier gate runs were red on between two and six **other** fixtures' fast tests (8-worker job tests, the
`econ` SDL test, the hash-trail tests), a different set each run, while a qemu VM, Steam, two games and a
browser were resident; the third run, quieter, was green, and no run ever failed a test of this task. Judged
as *Performance*'s "re-measured once the PC is quieter" rule allows.

**What I looked at, not only the tests.** A throwaway host in the gitignored `tmp/idtable-look/`, built
against `Economicon.Content` **through the public API alone** (no `InternalsVisibleTo`), builds a table of
four stores and two content entries, writes its bytes, reads them back and prints it as JSON: 195 bytes, 2
sections (`engine:content` with 2 entries, `engine:stores` with 4), each entry's dense ID, its `pack:name`,
the reference of that dense ID (`content 0` to `content 3`) and that the name is found again from the
reference's dense ID (true for all six), and the no-content reference printing as `no content`. That is the
shape `econ inspect` will print for a snapshot's table (`m2-queries-watches`), and it is how an agent sees a
table today.

### The public shape as built, for `m3-defs-database` T7 and T8

    // Economicon.Content - [ByteFormat], LayoutKind.Sequential, eight bytes
    public readonly partial struct ContentRef : IEquatable<ContentRef>
        public const int NoContent = -1;
        public static ContentRef None { get; }                 // == default
        public static ContentRef Of(int denseId);              // ArgumentOutOfRangeException when negative
        public int DenseId { get; }                            // NoContent when it points at nothing
        public bool HasContent { get; }
        public static void Write(ByteWriter writer, in ContentRef value);  // written by the build
        public static ContentRef Read(ref ByteReader reader);              // written by the build
        Equals, GetHashCode, ToString ("content 42" or "no content"), == and !=

    public sealed class IdTable
        public static NamespacedId StoreSection { get; }       // engine:stores
        public static NamespacedId ContentSection { get; }     // engine:content
        public int SectionCount { get; }
        public IdTableSection SectionAt(int index);            // ascending by section ID
        public bool TryGetSection(NamespacedId id, out IdTableSection? section);
        public void WriteBytes(ByteWriter writer);
        public static IdTable Read(ref ByteReader reader, int maxSections, int maxEntriesPerSection);

    public sealed class IdTableSection
        public NamespacedId Id { get; }
        public int Count { get; }
        public int DenseIdAt(int entry);                       // ascending by dense ID
        public NamespacedId NameAt(int entry);                 // in the same order
        public bool TryGetName(int denseId, out NamespacedId name);
        public bool TryGetDenseId(NamespacedId name, out int denseId);

    public sealed class IdTableBuilder
        public IdTableBuilder Add(NamespacedId section, int denseId, NamespacedId name);  // chains
        public IdTable Build();

What `m3-defs-database` does with it: `builder.Add(IdTable.ContentSection, def.Slot, def.Id)` for every loaded
def, and a reference field binds to `ContentRef.Of(target.Slot)`. The content section is empty until it does:
a table this goal's code builds has only `engine:stores`, and `TryGetSection(IdTable.ContentSection, ...)` is
false. Printing the section in dense-ID order, bounded, is `SectionAt`, `DenseIdAt` and `NameAt`.
`m2-snapshots` fills `engine:stores` (T4) and owns no other section yet; a section is named by a
`NamespacedId`, so a later goal adds one without touching this type.

### Decision: the content-reference type's width, its name and its "no content" value (T2, 2026-12-11)
**Options:**
- **Eight bytes (one 64-bit number), named `ContentRef`, with the no-content value as the default.** A table
  store column holds `long` or `Fixed64` only, both eight bytes, and the store's byte form is "each column's
  values as they are in memory" with every block eight-aligned (src/Economicon.Sim/TableStore.cs:11-30 and
  :270-294; `ByteForm.ZerosAfter` pads to 8). An eight-byte reference becomes a column type exactly as
  `Fixed64` is, by one type code, and every byte-form invariant T3's read-back and T6's chunking rest on
  ("every store's byte form is a multiple of 8 B, so a chunk boundary never splits a value", T1 above) is
  untouched.
- **Four bytes (one 32-bit number).** Half the bytes in state, and `ComponentLayout` already holds four-byte
  fields (src/Economicon.Sim/ComponentLayout.cs:71-86). But a four-byte **column** would be the first whose
  block is not a multiple of eight: a column of three references ends 12 bytes in, so the next column's block
  would start unaligned and the form would need per-block padding, a change to the byte form of every table,
  which is `m1-table-stores-hashing`'s and not this goal's. Keeping the type four bytes *and* out of table
  columns would leave "it can sit in a table store column" (goal.md, *Done when*) unmet.
- **No "no content" value at all.** A game would reserve a def for "nothing". Rejected: a new table column
  and a new component start as zero bytes, and under a plain dense ID those zeros name the def at dense ID 0.
  The precedent in this engine is the other way: the default entity ID is "one no allocator can ever hand
  out" (src/Economicon.Core/EntityId.cs:26-31).

**Sources:** read in this session: src/Economicon.Sim/TableStore.cs:11-30 and :255-294 (the column types, the
form, and the eight-byte block alignment); src/Economicon.Sim/ComponentLayout.cs:24-86 (which types a
component holds, and why the list is fixed - the build games ship as keeps only the registered type's
fields); src/Economicon.Core/EntityId.cs:7-33 (the default value made unreachable on purpose);
src/Economicon.Analyzers/ByteFormatSource.cs:28-40 and :134-150 (the generator's kinds have a fixed size and
are written through `ByteWriter` calls, and `ByteWriter` lives in `Economicon.Core`, **below**
`Economicon.Content`, so a content reference can never be a kind of the format; a marked struct inside
another is written through its own generated `Write`, and the generated reader sets every member in an object
initializer, so the member it sets must be settable); src/Economicon.Core/ByteWriter.cs and
src/Economicon.Core/ByteReader.cs (the calls the generated code makes); work/m3-defs-database/goal.md:136-139
and :264-266 ("M2 owns both types ... this goal never defines its own version of either", and "the dense ID
is the slot", so a dense ID starts at 0 and 0 cannot mean nothing). The task's acceptance names
`m3-defs-database`'s A4 and A5 among the sources; that goal has **no questions.md yet**, only goal.md, so
what stands in for them is its own *Decisions already made* above, and A5's "one dense-ID space over every
def" is work/m2-snapshots/goal.md's wording of it.

**Chosen:** eight bytes, named `ContentRef`, holding **the dense ID plus one**, with the no-content value as
the default and `DenseId` giving `NoContent` (-1) for it. The shift is what makes the zero bytes of a new
column or a new component mean no content rather than the first def, while leaving `m3-defs-database` free to
keep "the dense ID is the slot". It also makes every one of the eight bytes' values a reference: a number
outside a dense ID's range (negative, or past `int.MaxValue` plus one) reads back as no content, so bytes from
a save or a peer can never be read as a def slot that is not there, which the generated reader cannot check
for itself. `ContentRef` is itself marked for the byte format, so a marked struct may hold one; its one
member is private, because what a caller means is the dense ID and not the number held. The form is frozen in
tests/Economicon.Content.Tests/ContentRef.Bytes.verified.txt.

### Decision: the ID table's sections, its builder and its byte layout (T2, 2026-12-11)
**Options:**
- **A section named by a `NamespacedId`, with `engine:stores` and `engine:content` as the two the engine
  uses.** Any goal can add a section without changing the type, which is what the moddability rule asks of a
  set anything might add to (.claude/rules/moddability.md, "No closed sets of content"), and it is the same
  `pack:name` identity everything else in the engine is named by.
- **A fixed set of sections (an enum, or two named members on the table).** Smaller, and two sections are all
  that is known to be needed. Rejected: `m3-save-pack-changes` remaps through this table and `m2-saves` may
  number more than the stores; an enum would have to be edited by each, and an enum over a set that grows is
  what the moddability rule bans outright.
- **Entries written in the order they were added.** Fewer parts. Rejected: two tables with the same mapping
  would then have different bytes depending on the order a caller built them in, and `m3-defs-database` needs
  "the same packs give an equal table in two runs" (work/m3-defs-database/goal.md:94-99). Sorting at build,
  sections by their ID and entries by their dense ID, gives one table one byte form, and lets the reader's
  "strictly ascending" check refuse a repeated section or a repeated dense ID by the order alone, so neither
  needs a second check.
- **Refusing a clash at `Build()` rather than at `Add`.** Rejected: at `Add` the message can name what the
  entry being added clashed with, and the caller's own line is the one that throws.

**Sources:** read in this session: src/Economicon.Core/ByteReader.cs (every count is given a limit and a
smallest element size and is checked against the bytes really left; an ID read is capped at
`NamespacedId.MaxLength` and refuses whatever the ID rule refuses; a length of zero reads back as the default
ID); src/Economicon.Core/ByteWriter.cs:107-124; src/Economicon.Core/ByteFormatException.cs (its constructor is
public, so `Economicon.Content` raises the same one exception the reader does, the pattern
src/Economicon.Sim/SetTunable.cs:66-82 already follows); src/Economicon.Core/NamespacedId.cs:70-100 (ordinal
comparison, so the sort is the same on every machine and under any culture, and a key-based hash code, so a
dictionary of IDs is not salted per process); src/Economicon.Sim/TableStore.cs:11-30 (a store's form starts
with a version, which this one follows); work/m3-defs-database/goal.md:94-99 (what the content section must
give); docs/design/2026-12-04-engine-design.md sections 4.3 and 6 (every snapshot carries the table; a dense
integer means nothing outside its run).

**Chosen:** sections named by `NamespacedId`, two constants for the engine's own (`engine:stores`,
`engine:content`), a builder that refuses a clash as it arrives, and this byte form, version 1, every number
little-endian:

    version (UInt32, 1)
    how many sections (Count, under maxSections)
      each section, ascending by its ID:
        its ID (NamespacedId)
        how many entries (Count, under maxEntriesPerSection)
          each entry, ascending by its dense ID:
            the dense ID (UInt32)
            the pack:name (NamespacedId)

Read under the limits the caller passes, never constants. A table is refused with `ByteFormatException`, and
no other exception, for: a version that is not 1; a section or a name with no text; sections or dense IDs not
strictly ascending (which covers a repeat of either); one `pack:name` twice in a section; a dense ID past
`int.MaxValue`; a count past the caller's limit or past the bytes left; and being cut short anywhere. Each
message says which byte **of the table** went wrong, counted from the table's own start, because a table is
read out of the middle of a snapshot and the reader gives what is left rather than where it is.
**What it would cost to change later:** the byte form is frozen in
tests/Economicon.Content.Tests/IdTable.Bytes.verified.txt; changing it before `m2-saves` ships costs that
golden and T4's snapshot writer, and after a save exists costs a migration.

### Notes for review this task added
- `src/Economicon.Content/PublicAPI.Unshipped.txt`: declares `ContentRef` (its members and the `Write` and
  `Read` the build generates into it), `IdTable`, `IdTableSection` and `IdTableBuilder` - the types goal.md's
  *Owner files this goal may change* names for this task. Nothing was removed.
- `tests/Economicon.Content.Tests/ContentRef.Bytes.verified.txt` (new): freezes the content reference's fixed
  little-endian byte form, which goal.md's *Done when* asks for.
- `tests/Economicon.Content.Tests/IdTable.Bytes.verified.txt` (new): freezes the ID table's byte form, which
  the same item asks for.
- No existing golden, baseline, test or setting was changed, and `Economicon.Sim`'s declared public API did
  not move: a column's type code and the list of types a component field may be are both internal.

### What changed in `Economicon.Sim`, and why it belongs to this task
Goal.md's *Done when* says the reference exists "so it can sit in a table store column, an entity component
and a `[ByteFormat]` struct", and the task's acceptance asks for a test of each. A component of references
and a component struct holding one needed one condition in `ComponentLayout.BytesOf` (that list is fixed on
purpose, for the build games ship as); a column of references needed a type code in `TableStore`
(`ContentRefCode = 3`), its array, its block and its refusal message. Both are additive: no table that exists
has a column of this type, so no store's bytes and no committed hash moved.

### Follow-ups noticed (not tasks)
- A grid-shaped table with a reference column cannot be drawn as a picture; `GridStoreImage` already refuses
  it with the right message (src/Economicon.Sim/GridStoreImage.cs:85-93), which until now no world could
  reach. A test through a real world would retire `m2-field-images`' A8 note; nothing is wrong today.
- `IdTable.TryGetSection` walks the sections. With two or three that is right; a table with many sections
  would want a lookup.
- `ContentRef` has no ordering. Nothing sorts references yet; `m3-defs-database` may want it.

## T3: every store reads its own byte form back, and the allocator takes its state back, 2026-12-11

`ReadBytes` on each store kind (`TableStore`, `Component`, `EntityIdStore`), the rows a component's bytes
bring with them (`ArchetypeTable.Restore`, `EntityTables.Restore`), `EntityIdAllocator.Restore` with the
check that tells a state of this world from one that is not, the guard that keeps a restore out of a running
tick, and 62 tests.

**Evidence.** `pwsh -NoProfile -File scripts/check.ps1`: `GREEN in 51.8s` (build, fast tests, guard scan).
The new tests, all green: `EntityIdAllocatorRestoreTests` (13, in `Economicon.Core.Tests`),
`TableStoreReadBackTests` (16), `EntityIdStoreReadBackTests` (12), `ComponentReadBackTests` (19),
`TunablesStoreReadBackTests` (2), and one case added to `WorldStoreAccessTests`. Two bugs the tests caught
while they were written, both fixed: a restored allocator kept the reuse counters of the slots its new state
does not reach, so the first ID of such a slot carried the old counter
(`Restore_OverAnAllocatorThatHandedOutIds_ReplacesWhatItHeld`,
`ReadBytes_OfTheBytesOfAnAllocatorThatHandedOutNothing_LeavesAStoreThatStartsFromTheFirstSlot`); and the
first draft of the component's read applied each table as it read it, which a refusal at the last table
would have left half done (`ReadBytes_OfBytesThatGoWrongAtTheLastTable_LeavesTheComponentAsItWas`).

**What I looked at, not only the tests.** A throwaway host in the gitignored `tmp/readback-look/`, built
against `Economicon.Sim` through the public API alone, runs a world of one table store (grid-shaped), two
components, two archetypes, a tunable and a spawning, writing and removing system for three ticks, then
reads every store's bytes into a second world built from the same module and prints the result as JSON. Four
of the five stores read back and hash to the saved world's number exactly (`look:ledger` 72 bytes,
`look:count` 96, `look:name` 56, `engine:tunables` 32, each `"equal": true` with a different
`loadedHashBefore`); the fifth, `engine:entity-ids`, is `"readBackPublicly": false`, because the world's own
store of its entity IDs is internal and waits on T4's world-level restore (see the decision below). The
loaded world's four live entities print by their own IDs (`2#1`, `4#1`, `1#1`, `3#1`) with their own counts
and with the two that have a name having one, which is the same list the saved world prints: the archetype
each entity sits in came back with the rows a component's bytes carry.

### Decision: how reading a store's bytes back is exposed, and what it refuses (T3, 2026-12-11)
**Options:**
- **On each store, as `ReadBytes(ReadOnlySpan<byte>)`, public on `TableStore` and `Component` and internal on
  `EntityIdStore`, taking exactly that store's bytes.** Every store already writes itself through
  `IStateStore.WriteBytes` (src/Economicon.Sim/IStateStore.cs:21) and T1's measurement chose one pooled
  writer per store, so a snapshot holds each store's bytes as a block of its own and a read of exactly one
  block is the shape the snapshot already has. It also makes "bytes cut short" and "bytes left over" one
  question a store can answer in its own terms: a table of a given registration has one byte length, so the
  read refuses both by comparing that length, naming the store and both numbers.
- **On each store, as `ReadBytes(ref ByteReader)`, reading out of the middle of a snapshot.** What
  `IdTable.Read` does (src/Economicon.Content/IdTable.cs:100). Rejected here: a store that reads out of a
  shared reader cannot tell bytes left over from the next store's bytes, so the "bytes after the end"
  refusal the task asks for would belong to the caller and not name the store. T6 chunks the snapshot and
  hands each store its own block, so nothing needs the shared-reader shape.
- **On the world, as one call per store ID.** Rejected *for this task* and left to T4: a world-level restore
  has to refuse before it changes anything (T5's "a world a restore refused is unchanged"), which means
  checking every store against the snapshot before any of them is read, and it has the tick, the seed, the
  queued commands and the ID table to restore beside the stores. That is T4's and T5's work, and it reaches
  the stores through the internal `IWorldStore`; adding a world-level call here would have no caller.
- **On the public `IStateStore`.** Rejected: `Economicon.Persistence` will reach stores through the
  world-level call above, so a public read-back on the interface has no caller outside the engine, and it
  would widen an interface that is what the hash trail and a snapshot read a store through. The one cost is
  the look above: a host cannot restore `engine:entity-ids` by itself today. T4 closes that.

**What a read refuses**, each with a test and each as `ByteFormatException` and no other type, naming the
store: a form version that is not 1; a header that does not match the registration (a table's column count,
row count or a column's type code; a component's value width or number of archetype tables; more slots than
the world holds live IDs, or more free slots than slots); a row count past what the world may hold at once; a
row under an entity ID whose slot this world cannot hand out or whose reuse counter is even (an entity that
is gone); rows not in ascending entity ID order; an allocator state whose free list is not the slots its
counters say are free (`EntityIdAllocator.ReasonItIsNotAState`); a byte of a block's zero padding that is not
zero; and bytes cut short or left over at the end. The padding is checked rather than skipped for the reason
`ByteReader.ReadBool` gives: a value has one byte form, so equal bytes and equal values stay one question.

**Limits are the registration's, not constants and not passed in.** Every count a read takes is bounded by
what the store was registered with - a table's own column and row counts, the world's `MaximumLiveEntityIds`
(`EntityTables.MaximumRows`, `EntityIdAllocator.MaximumLiveIds`) - which is tighter than any number a caller
could hand in, so `ReadBytes` takes no limit parameter. Nothing is sized by a count the bytes claim: the
three allocation tests show a read that claims a billion rows or slots allocating only its refusal (1,256 B
for a table, 1,440 B for the entity IDs, 1,544 B for a component, against bounds of 2,048 B), and reading
back the 32,000,024-byte grid table of T1's shape allocates **exactly 0 bytes** over three measured reads
(`ReadBytes_OfTheLargeGridTablesBytes_AllocatesNothing`).

**Sources:** read in this session: src/Economicon.Sim/TableStore.cs:11-30 and :255-300 (the form, the
eight-byte block alignment, and that a column's block is the array as it is in memory, so a read is one
`CopyTo` into the array the table already has); src/Economicon.Sim/Component.cs:14-22 and :69-90 (the form's
tables, their row counts and the entity ID of each row); src/Economicon.Sim/EntityIdStore.cs:11-21 and
:53-66; src/Economicon.Sim/ArchetypeTable.cs:1-60 and :120-200 (what a table holds, and that `HoldRows` grows
every column of the table through its components); src/Economicon.Sim/EntityTables.cs:24-30 and :180-200
(`_locations` by slot, and that a stale entry cannot give a wrong answer because `Holds` compares the ID in
the row); src/Economicon.Core/EntityIdAllocator.cs:30-60 and :100-175 (the free list as a chain through the
slots, the counters, and that `Allocate` refuses a spent slot, which fixes 1 to `uint.MaxValue - 1` as the
counters a state may carry); src/Economicon.Core/ByteReader.cs (every count checked against the bytes really
left before it sizes anything, and `ReadBool`'s "a value has one byte form"); src/Economicon.Core/ByteFormatException.cs
(its public constructor, so `Economicon.Sim` raises the one exception the reader does, as
src/Economicon.Sim/SetTunable.cs:66-82 already does); src/Economicon.Core/NamespacedId.cs:166
(`ReasonItIsNotAnId`, the pattern `ReasonItIsNotAState` follows: the owner of a rule words it, and whoever
reads bytes wraps it in a `ByteFormatException`); src/Economicon.Sim/SystemStoreAccess.cs:180-230 (`Reading`
lets a host read between two ticks and `Writing` refuses when no system runs, so a restore needed a check of
its own rather than either).

### Decision: no store's byte form has to change to be read back (T3, 2026-12-11)
The task asks whether any form must change, naming two worries. Neither needs one, so **no golden file and no
committed hash moved** - the gate's "Notes for review" list is T2's three files and nothing of this task.
- **Which archetype each entity sits in.** A component's form already writes, per archetype table it is in,
  that table's row count and the entity ID of every row (src/Economicon.Sim/Component.cs:14-22). So a
  component's own bytes say which of its tables each of its entities is in and in which row, and reading them
  back is what puts the rows there: `Component.ReadBytes` calls `EntityTables.Restore` for each of its tables.
  Where a table has more than one component, each of them carries the same rows and the read writes them
  again, which costs a copy at load and nothing at a tick. A table of an archetype with **no** component is
  in no store's bytes at all; nothing in the engine or the tests registers one, and T4's whole-world snapshot
  is where that would have to be refused or recorded (follow-up below).
- **The allocator's free-slot order.** Already in the form: the free slots are written "in the order the next
  allocations take them" (src/Economicon.Sim/EntityIdStore.cs:11-21), which is exactly what `Restore` rebuilds
  the chain from. The counters give which slots are alive. Nothing else is in the allocator.
- **A table store and the tunables store** are self-describing already (version, column count, row count, type
  codes, then the columns), and the tunables store *is* a table store (`WorldTunables.Build`,
  src/Economicon.Sim/WorldTunables.cs:144), so its rows come back in the ordinal ID order both worlds put them
  in whatever order their modules registered.

### Decision: a restore replaces what a store holds, and no system may make one (T3, 2026-12-11)
**Options:**
- **Replace, and refuse a restore while a system is running.** `ReadBytes` overwrites every value, row and
  free slot the store held, and `SystemStoreAccess.Restoring` refuses it during a tick naming the system. A
  host restores between two ticks, which is where `Reading` already lets it look at whatever it likes
  (src/Economicon.Sim/SystemStoreAccess.cs:180-190). The alternative of going through the write check was
  wrong both ways round: `Writing` refuses when *no* system is running, which is the one moment a restore
  belongs in, and lets a system that declared the store rewrite every row under its own feet.
- **Add to what the store holds, or refuse a store that is not empty.** Rejected: a world restored twice, or
  restored after it ran, would then hold rows or slots of both, and `m2-saves` loading over a running world
  would need a clearing call of its own. Replacing makes a restore the same operation whatever the store held,
  which is what T5's continuation check rests on.
- **Refusing when two components of one table disagree about its rows.** Not done: a store's read can check
  its own bytes only, and the components of one snapshot agree by construction. A snapshot whose components
  disagree is caught where it matters, by T5's "the restored world's hash equals the saved world's", because
  the component whose rows were overwritten then hashes to something else. T4 may add the check at the
  world level, where both components' bytes are in hand (follow-up below).
**To change it later:** the three `ReadBytes` calls and `ArchetypeTable.Restore` would change; the refusals,
the allocator's `Restore` and every test of them would stand.

### Notes for review this task added
- `src/Economicon.Core/PublicAPI.Unshipped.txt`: declares `EntityIdAllocator.Restore`,
  `EntityIdAllocator.ReasonItIsNotAState` and `EntityIdAllocator.MaximumLiveIds` - the allocator restore
  goal.md's *Owner files this goal may change* names for this task. `ReasonItIsNotAState` is public because
  `EntityIdStore` is in another assembly and has to word the same rule as a `ByteFormatException`;
  `MaximumLiveIds` is the bound the world was built with, which the refusal names. Nothing was removed.
- `src/Economicon.Sim/PublicAPI.Unshipped.txt`: declares `TableStore.ReadBytes` and `Component.ReadBytes`,
  the two public store kinds' read-back, the same item. Nothing was removed.
- No golden, baseline, test or setting was changed, and no existing test was renamed or removed:
  `WorldStoreAccessTests` gained one case and nothing of it moved.

### Follow-ups noticed (not tasks)
- `TableStore` passed the guard's 400-line limit, so its read-back is a partial file,
  `src/Economicon.Sim/TableStore.ReadBack.cs`. Nothing else moved.
- An archetype with no component at all is in no store's bytes, so its entities would not survive a
  whole-world snapshot. Nothing in the engine or the tests registers one; T4 either refuses it at build or
  records those rows itself.
- `EntityIdAllocator.ReasonItIsNotAState` allocates one byte per slot for its duplicate check (a free slot
  named twice has to be told from one named once). That is a load, never a tick, and T7's zero-allocation
  rule is about taking a snapshot; a restore that must not allocate would need another way to check.
- T4 could check, where it has every store's bytes in hand, that the components of one archetype table claim
  the same rows. A store's own read cannot.
- The only public way to list every store of a world is still its hash trail, which needs a closed hash tick
  (T1's follow-up, reached again by the look above). T4 needs one that does not.
- One gate run was red on four **other** fixtures' fast tests (a log-writing test, a profiler test, an
  8-thread job test and a field-image scenario) each taking 1.0 to 1.1 s against the 1 s limit, while a qemu
  VM, Steam and two games were resident; the next run, quieter, was green in 33.7 s and no run ever failed a
  test of this task. Judged as *Performance*'s "re-measured once the PC is quieter" rule allows, as T2's
  entry records for the same fixtures.

## T4: the snapshot of a whole world, 2026-12-11

`WorldSnapshot` in `Economicon.Persistence` with `SnapshotStore`, the four public reads it needs from
`Economicon.Sim` (a world lists its stores, a store gives its written mark, a world says whether its entity
command buffer is empty and which system is running), and 30 tests.

**Evidence.** `pwsh -NoProfile -File scripts/check.ps1`: `GREEN in 34.9s` (build, fast tests, guard scan),
and green again after the review pass below. The new tests, all green: `WorldSnapshotReadsTests` (13, in
`Economicon.Sim.Tests`) and `WorldSnapshotTests` (17, in `Economicon.Persistence.Tests`, 171 ms). The two
that carry the goal's own items are
`GetStore_OfEverySnapshottedStore_HoldsBytesThatHashToItsHashInTheTrailAtTheSnapshotsTick` ("Same bytes as
the hash": each store's snapshot bytes, hashed with xxHash3 by the test itself rather than asked of the
store, equal that store's hash in the trail) and
`Of_OfAWorld_HoldsEveryPieceOfStateThatLivesOutsideTheStores` (the list: the tick, the seed, every reuse
counter, the free slots in their order, the queued commands in apply order with their bytes, each store's
written mark - T5 extends this one through a restore).

One bug the tests caught while they were written: the expected written marks assumed the tunables store is
marked only when a tunable is set, and the engine's own command step declares that store as a write, so a
tick marks it whether a tunable moved or not. The marks the snapshot keeps are what the world really holds
(`GetStore_OfEverySnapshottedStore_HoldsTheWrittenMarkTheWorldsStoreHas` asserts both the world's marks and
the exact five).

**What I looked at, not only the tests.** A throwaway host in the gitignored `tmp/snapshot-look/`, built
against `Economicon.Persistence` through the public API alone, runs a world of one module (a plain table
store, a 3 x 3 grid-shaped one, a component with an archetype and a query, a tunable, a command type and a
system that writes both tables, spawns three carts and removes one), advances 5 ticks with hash ticks 2
apart, queues two commands for ticks 6 and 7, takes a snapshot and prints it as JSON. That JSON is the
summary `econ inspect` prints later (goal.md, *Visibility*); here is what it showed:

- 5 stores, 312 bytes together, each with its dense ID, byte size and hash: `engine:entity-ids` 40 B,
  `engine:tunables` 32 B, `look:heights` 96 B, `look:ledger` 88 B, `look:tons` 56 B. **Every one printed
  `"equalsTheTrailsHash": true`**, hashing the snapshot's own bytes against the trail at tick 4, the latest
  hash tick the world closed.
- The ID table: one section, `engine:stores`, 5 entries, `0 -> engine:entity-ids` through
  `4 -> look:tons`, in the world's own store order. No content section (M3's).
- The queued commands, in apply order and not submit order: `slot 0 tick 6 sequence 4` before
  `slot 2 tick 7 sequence 1`, each with its payload hex.
- The entity ID state inside the snapshot's bytes: 3 slots ever handed out, 1 free, reuse counters
  `[2, 1, 1]` (slot 0's is even, so that cart is gone) and the free slots `[0]`, which is the removal the
  system made on tick 3.
- `TakeAgain()` after one more tick: tick 6, the same two commands, a different ledger hash - the same
  buffers, filled again.

### Decision: the snapshot's parts and the order they go in (T4, 2026-12-11)
**Options:**
- **Tick, seed, ID table, then every store in the world's store order (ID, written mark, byte form), then
  the queued commands in apply order.** The table before the stores because the table is what names them, so
  a reader knows what store a block belongs to before it reads the block (design section 4.3: whatever is
  written out carries the table that maps the integers back). The queued commands last because they are the
  only part whose length a tick changes, so a writer that appends them does not have to go back over
  anything; the stores of one world are a fixed list and a fixed size each.
- **Every store first, the table last** (as a trailer, the way a zip file puts its directory at the end).
  Rejected: a reader then has to hold or seek past the whole snapshot before it can say which store the
  first block is, and T6 reads a snapshot in bounded chunks. A trailer earns its place when the writer does
  not know the directory until the end, and here the stores are known before the first byte.
- **Interleaving each store's mark with the world state at the end.** Rejected: the mark is of its store and
  reads next to the store's bytes, and keeping it there means a reader that refuses a store's block has not
  read a mark it must then throw away.
**Sources:** read in this session: src/Economicon.Sim/World.cs (the tick, the seed, the stores and the
queue, and that `Advance` closes the hash tick before it raises the tick number);
src/Economicon.Sim/WorldStores.cs:1-30 (the stores are an array in ordinal ID order, fixed at the world's
build); src/Economicon.Sim/HashTrail.cs:60-120 (the trail's order is the same array's order, which is what
"the same bytes as the hash" is compared in); src/Economicon.Sim/CommandQueue.cs:40-70 and
src/Economicon.Sim/World.Commands.cs:20-35 (the queue's read-back is in apply order and its payload spans
are good only until the next submit or tick, so a snapshot copies them); src/Economicon.Content/IdTable.cs
(the table's own byte form, written and read with `ByteWriter` and `ByteReader`);
docs/design/2026-12-04-engine-design.md sections 4.3, 4.7 and 6.
**Chosen:** the first option. It is the order `WorldSnapshot`'s remarks state and the order T6 writes. **T4
writes no bytes**: A1 split the in-memory copy from the chunked compressed form, so the layout above is
what T6 frames, and this task's snapshot is the parts in that order in memory.

### Decision: how the boundary copy goes into reused buffers (T4, 2026-12-11)
**Options:**
- **One `StoreByteBuffer` a store, held by the snapshot and filled again on every take.** This is T1's way 1
  (each store's `WriteBytes` into a pooled growable `IBufferWriter<byte>`), which measured 1.485 to 1.510 ms
  median over 600 copies of `autosave-load`'s world and **0 bytes** allocated on the copying thread
  (progress.md, T1). The buffer doubles to what its store's form takes on the first take and never grows
  again, so `TakeAgain()` on a world whose stores keep their size allocates nothing. A store's bytes are a
  block of their own, which is what T3's read-back takes and what T6 chunks.
- **One arena for the whole world's bytes, with each store's block at a fixed offset.** Rejected: T1
  measured it as no faster (1.479 to 1.587 ms, inside the noise) and it needs a store to publish its byte
  length before it writes, which `IStateStore` does not and which a mod's store could not be made to.
- **An `ArrayPool<byte>` rent a store a take.** Rejected: a rent of 32 MB comes from the large-object heap
  whatever the pool does, and the pool would hand the bytes back between takes, so the next take's rent is
  a fresh array unless the pool happens to have kept it. Holding the buffer is the thing that makes the
  second take free, and T7's pool is of whole snapshots rather than of arrays.
**Sources:** the T1 measurement above, and read in this session: "System.Buffers - .NET"
(https://learn.microsoft.com/en-us/dotnet/standard/io/buffers) - "GetSpan and GetMemory return a buffer with
at least the requested amount of memory. Don't assume exact buffer sizes" and "A new buffer must be
requested after calling Advance", which is why `StoreByteBuffer.GetSpan` gives back everything left in its
array and grows only when what is left is under what was asked for; src/Economicon.Sim/TableStore.cs:176-192
(a table writes its header then one `writer.Write` a column, so a buffer is asked for a handful of times and
not once a value).
**Chosen:** the first. `WorldSnapshot` holds one buffer a store for its life; T7 adds the pool of snapshots
over it and the allocation test that pins 0 bytes.

### Decision: a snapshot refuses what is half done before it refuses the running tick (T4, 2026-12-11)
A snapshot makes three checks, in this order: the sim event queue, the entity command buffer, then whether a
tick is running. The last two are what goal.md asks be "checked, not saved".
**Options:**
- **The two emptiness checks first, each message also naming the system that is running when one is.** Both
  queues are empty at every tick boundary by construction (`World.Advance` clears the events where the tick
  closes and drops a failed tick's, src/Economicon.Sim/World.cs:230-250; `EntityCommands.Apply` empties the
  buffer in the tick and `DropTheFailedTicksRecords` drops the rest), so the only way a caller can reach
  either refusal is from inside a running tick. Putting them first is what makes both reachable through the
  public API, so both have a real end-to-end test
  (`Of_AskedForWhileASimEventIsWaitingToBeRead_FailsNamingTheEventQueue`,
  `Of_AskedForWhileASpawnIsWaitingToBeApplied_FailsNamingTheEntityCommandBuffer`), and it tells a caller
  what of the tick is half done rather than only that a tick is running. Neither reason hides the other:
  each of the two messages ends with the running system and its tick.
- **The running-tick check first.** Rejected: the two refusals goal.md asks for would then be unreachable
  through the public API, and the only test of them would be a call to an internal helper with two booleans,
  which proves the message and not that a snapshot makes the check.
- **Making the two checks debug-only assertions.** Rejected: design section 8 has anything read back from
  bytes bounds-checked, and these two are the invariant a restore rests on; a release build that skipped
  them would save a world whose events or spawns were silently dropped.
**Sources:** read in this session: src/Economicon.Sim/World.cs:184-220 (`EventQueueIsEmpty`,
`EntityCommandBufferIsEmpty`), src/Economicon.Sim/WorldEvents.cs:150-180 (`CloseTick` and
`DropTheFailedTicksEvents`), src/Economicon.Sim/EntityCommands.cs:123-180 (`Apply` and
`DropTheFailedTicksRecords`), docs/design sections 4.4 and 4.7.
**Chosen:** the first.

### Notes for review this task added
- `src/Economicon.Sim/PublicAPI.Unshipped.txt`: declares the reads a snapshot makes of a world, which
  goal.md's *Owner files this goal may change* names for this task - `IStateStore.WrittenSinceItsLastHash`
  (the written mark, which the snapshot keeps), `World.StoreCount` and `World.GetStore(int)` (the public way
  to list every store without a closed hash tick, T1's follow-up), `World.EntityCommandBufferIsEmpty` (the
  check goal.md asks for) and `World.RunningSystem` (what the refusal names). `Component` and `TableStore`
  declare the interface's new mark. Nothing was removed.
- `src/Economicon.Persistence/PublicAPI.Unshipped.txt`: declares `WorldSnapshot` and `SnapshotStore`, the
  snapshot types the same item names. The file held only `#nullable enable`; nothing was removed.
- `tests/Economicon.Sim.Tests/GridStoreImageTests.cs`: its `StoreOfNoTable` fake gained the interface's new
  member. No test of it changed, and none was renamed or removed.

### The public shape as built
    // Economicon.Sim
    public interface IStateStore { ...; bool WrittenSinceItsLastHash { get; } }
    public sealed partial class World
    {
        public int StoreCount { get; }
        public IStateStore GetStore(int index);          // ordinal ID order, the hash trail's order
        public bool EntityCommandBufferIsEmpty { get; }
        public NamespacedId RunningSystem { get; }       // the ID with no text between two ticks
    }

    // Economicon.Persistence
    public readonly ref struct SnapshotStore
    {
        public NamespacedId Id { get; }
        public ReadOnlySpan<byte> Bytes { get; }
        public bool WrittenSinceItsLastHash { get; }
    }

    public sealed class WorldSnapshot
    {
        public static WorldSnapshot Of(World world);
        public void TakeAgain();
        public IdTable Ids { get; }                      // the engine:stores section, dense 0..StoreCount-1
        public long Tick { get; }
        public WorldSeed Seed { get; }
        public int StoreCount { get; }
        public SnapshotStore GetStore(int index);
        public int QueuedCommandCount { get; }
        public Command GetQueuedCommand(int index);      // apply order, payload over the snapshot's bytes
    }

`Economicon.Persistence` now references `Economicon.Content` directly (it had it transitively through
`Economicon.Sim`), because a snapshot names `IdTable`. `Economicon.Content` is below `Economicon.Persistence`
in design section 3's order, so `LayerDependencyTests` passes unchanged.

### Follow-ups noticed (not tasks)
- `WorldSnapshot` holds the world it was taken from, for `TakeAgain()`. A snapshot read back from bytes
  (T6) has no world, so that path will need a second way to build one; the store IDs, the marks and the
  bytes are already the snapshot's own and not read through the world.
- `StoreByteBuffer.Advance` trusts its count, as an `IBufferWriter<byte>` of the engine's own may: nothing
  outside `Economicon.Persistence` can reach it.
- An archetype with no component at all is in no store's bytes (T3's follow-up). A whole-world snapshot
  still does not refuse or record one; nothing in the engine or the tests registers such an archetype, and
  T5's restore is where a world whose entities went missing would show.
- The snapshot does not yet check that two components of one archetype table claim the same rows (T3's
  follow-up). It has every store's bytes in hand, so it could; T5's "the restored world's hash equals the
  saved world's" catches it where it matters.

## T5: a world restored from a snapshot, and the refusals of one that is not its own, 2026-12-11

`World.Restore(ISavedWorldState)` in `Economicon.Sim` with the two-phase check that makes a refused restore
change nothing, `WorldSnapshot.RestoreInto(World)` in `Economicon.Persistence`, the check-before-apply split
of the three store kinds' read-back, and 22 tests.

**Evidence.** `pwsh -NoProfile -File scripts/check.ps1`: `GREEN in 17.2s` and `GREEN in 17.6s` on the last
two runs of the task (build, fast tests, guard scan), after the tier split below; `GREEN in 35.2s` and
`GREEN in 60.2s` on the runs before it.
The new tests, all green: `WorldRestoreTests` (11, in `Economicon.Sim.Tests`, 78 ms),
`WorldRestoreTests` (9, in `Economicon.Persistence.Tests`) and `RestoredWorldContinuationTests` (5 fast,
6 slow). The ones that carry the goal's own items:

- `RestoreInto_AWorldBuiltFromTheSameModulesAndInputs_GivesItTheSavedWorldsStateHash` - a world of the same
  modules, restored, hashes to the state hash of the trail the snapshot came from.
- `RestoreInto_AWorldBuiltFromTheSameModulesAndInputs_GivesItEveryPieceOfStateOutsideTheStores` - T4's list
  test carried through the restore: the tick, the seed, every reuse counter, the free slots in their order,
  the queued commands in apply order with their bytes, each store's written mark, every store's bytes.
- `Advance_AfterARestoreAtTick300_GivesTheSameHashTrailAsTheUninterruptedRunTo600(1,1)`, `(8,8)`, `(1,8)`,
  `(8,1)` (`[Category("Slow")]`) - `command-load`'s world at a fast size (four orders a tick from two player
  slots, every tenth refused), taken at tick 300 and run to 600: 1,200 trail entries equal, in both
  directions of worker-thread count, and the run really applied and really refused commands.
  `Advance_AfterARestoreMidRun_GivesTheSameHashTrailAsTheRunItWasTakenFrom(1,1)` and its three other thread
  pairs are the same check over a tenth of the ticks (taken at 30, run to 60), in the fast tier. **Why the
  span is split:** the gate caught the 300-to-600 run at 1.2 s against the fast tier's 1 s a test while the
  owner's PC was busy, which is the PC agents measure on (docs/agents/workflow.md: a check that only holds
  on an idle PC is wrong). One tick of that world is 10,000 sim events and its orders, so the span, not the
  check, is what moved: nothing was loosened, deleted or skipped, and every thread pair still runs the
  goal's own span in the slow tier.
- `Advance_AfterARestoreMidRunOfTheFullSizedWorld_GivesTheSameHashTrailAsTheRunItWasTakenFrom`
  (`[Category("Slow")]`, 16 s) - the same on the world `econ bench` runs: `core-load`'s 100,000 churning
  entities beside the thousand orders and ten thousand sim events a tick, on 8 worker threads.
- `Advance_AfterARestoreOfASnapshotWithTick301sCommandsQueued_AppliesThemAtTheirOwnTicks`
  (`[Category("Slow")]`, goal.md's own case: the orders of ticks 301 and 302 queued at the snapshot) and
  `Advance_AfterARestoreOfASnapshotWithCommandsAlreadyQueued_AppliesThemAtTheirOwnTicks` (the same over the
  short span, in the fast tier) - the loaded world applies them at their own ticks with the host submitting
  nothing.
- `RestoreInto_AWorldWithAStoreTheSnapshotHasNot_IsRefusedNamingThatStore`,
  `RestoreInto_AWorldWithoutAStoreTheSnapshotHas_IsRefusedNamingThatStore`,
  `RestoreInto_AWorldWhoseStoreIsOfAnotherSize_IsRefusedNamingTheStoreAndWhatItWrites`,
  `RestoreInto_AWorldWhoseStoreHasAnotherByteForm_IsRefusedNamingTheStoreAndTheColumn` - the four refusals,
  and `RestoreInto_AWorldItRefuses_LeavesEveryPieceOfThatWorldsStateAsItWas` - a world a restore refused
  keeps its state hash, every store's bytes, its tick and the commands it had queued.

**The teeth of the two that matter most, checked by breaking the code.** With the check pass over the stores
cut out of `World.Restore`, `RestoreInto_AWorldItRefuses_...` fails: the first store in store order has been
replaced and the tick and queue have moved, which is exactly what the two-phase restore exists to stop. With
the restore of one store (the orders table) skipped, all five continuation tests fail. The recomputed state
hash, not `FinalStateHash()`, is what the refusal test compares: the trail holds a number recorded at a past
tick, and a restore that half happened does not move it.

**The restore time of a snapshot of `autosave-load`'s shape** (the item asks for it reported, with no
budget), owner's PC, Release, throwaway host in the gitignored `tmp/restore-look/`, `core-load` on 8 worker
threads plus the 1,000,000-row by 4-column grid store, 8 stores and 36,524,528 bytes:

| | |
|---|---|
| restore, median of 30 | **2.898 ms** |
| restore, max | 3.083 ms |
| restore, min | 2.778 ms |
| allocated on the restoring thread | 300,072 B a restore |

That is about 12 GB/s, which is the memory copy and little else. The 300 KB is the load's own, not a tick's:
`EntityIdAllocator.ReasonItIsNotAState` takes one byte per slot to find a free slot named twice, and the
two-phase restore asks it twice (once to check, once to read), so 100,000 entities cost about 200 KB of it.
A load budget is `m2-saves`', and the follow-up below says how to halve this if that budget wants it.

**What I looked at, not only the tests.** The same throwaway host prints what a host sees of the loaded
world as JSON. It built two autosave-load-shaped worlds, advanced the second one two ticks past the first so
their state hashes differed, restored the snapshot into it and printed: tick 101, seed 1, **100,000 live
entities**, no queued command, and all 8 stores with `"equalsTheSnapshotsBytes": true` - the 32,000,024-byte
grid, `core-load`'s five stores, the 400,016-byte entity ID store and the tunables store. `timedTicksHeld`
printed **0**, which is the change below: a world restored to a tick it never ran reports no system times
until it runs one of its own.

### Decision: how a world is restored from a snapshot it cannot name (T5, 2026-12-11)
**Options:**
- **`World.Restore(ISavedWorldState)` in `Economicon.Sim`, with the snapshot implementing that interface.**
  The dependency rule is Core -> Content -> Sim -> Persistence (design section 3), so a world cannot name
  `WorldSnapshot`; the interface is the inversion that lets the restore live where the stores are. That
  matters because the restore has to refuse a saved state that is not this world's **before it changes
  anything**, which needs every store checked before any is read - something only code holding the internal
  `IWorldStore` can do. One public method and one public interface, and a half-restored world is not
  reachable through the public API.
- **A set of public mutators on `World`** (`RestoreStore`, `RestoreWrittenMark`, `RestoreTick`, clear the
  queue), with `Economicon.Persistence` orchestrating. Rejected: five public members instead of two, every
  one of them meaningless on its own, a world left half restored if a caller stops in the middle, and the
  "refused before any state changes" guarantee would move to the caller, where a mod's own loader could not
  be relied on to keep it.
- **`[InternalsVisibleTo("Economicon.Persistence")]` on `Economicon.Sim`.** Rejected: goal.md's *Scope*
  asks for the public additions a restore needs, and a game or a mod that writes its own loader needs the
  same reach a snapshot has. Internals shared between two assemblies would also make the two versions of the
  engine inseparable, which is the opposite of a declared API.
- **A rollback copy**: take a snapshot of the target world, apply the restore, and put the copy back if a
  store refuses. Rejected: it doubles the peak memory of a load (another 35 MB for `autosave-load`'s world),
  it makes the refusal "undone" rather than "never done", and the rollback itself would be an untested path
  that only ever runs after a failure.
**Sources:** read in this session: src/Economicon.Sim/World.cs (the tick, the seed, the ring of system times
and what `Advance` does at a tick's close), src/Economicon.Sim/WorldStores.cs (the stores are an array in
ordinal ID order, so the world's and the snapshot's lists are walked together),
src/Economicon.Sim/CommandQueue.cs (`Submit`'s refusals and `RemoveFirst`, which `Clear` is),
src/Economicon.Sim/Component.cs:106-140 (the read already checked every table before it changed one, which
is the same shape one step up), src/Economicon.Sim/EntityIdStore.cs,
src/Economicon.Sim/TableStore.ReadBack.cs, src/Economicon.Sim/SystemStoreAccess.cs:200-230 (`Restoring`),
src/Economicon.Core/ByteFormatException.cs, docs/design sections 3, 6 and 8. Prior art opened this session:
"Deep Dive: Creating and fine tuning the save system of Shadow Gambit" (Mimimi Games, Philipp
Wittershagen, 2023-12-06, https://www.gamedeveloper.com/programming/deep-dive-the-save-system-of-shadow-gambit):
its load "first clean up all our save-roots and recreate all objects from the Passive Data Structure", with
no validation step before the cleanup and nothing about rollback - a teardown-and-rebuild load, which a
game can afford because it reloads a level and the engine here cannot, since a refused load must leave the
running world alone. The same article is evidence for the state a load has to put back beside the objects:
"Time: We want the time to continue at the moment of the save", "Random: We restore the seed after loads" -
the tick and the random root, which are two of the pieces goal.md lists. (`lib.rs`' page for
`bevy_atomic_save`, the other prior art I went for, answered 403 to an automated fetch; nothing of it is
used here.)
**Chosen:** the first.

### Decision: a restore checks every store before it reads any (T5, 2026-12-11)
`World.Restore` runs in two passes: the seed, the store IDs walked against the snapshot's, every store asked
`CheckItCanBeRestoredFrom`, and the queued commands checked against the queue's capacities and apply order;
then, and only then, the tick, the queue and every store's bytes are replaced.
**Options:**
- **Two passes, with each store kind's read split into a check and an apply** (`TableStore`, `Component` and
  `EntityIdStore` each gained an internal `CheckItCanBeRestoredFrom` that their public `ReadBytes` now calls
  first). The checks are the ones T3 already wrote, moved one step earlier; no refusal and no message
  changed, and T3's 62 read-back tests still pass unchanged. The cost is reading each store's header (and a
  component's row IDs) twice, which is microseconds of a load that copies 35 MB.
- **Checking only what can be told apart without reading the payload** (the store IDs and the byte lengths).
  Rejected: it would miss exactly the refusal goal.md names, "a store whose byte form ... differs". Two
  worlds can register a store of one ID and one byte length whose columns hold different types, and only the
  header says so; the test
  `RestoreInto_AWorldWhoseStoreHasAnotherByteForm_IsRefusedNamingTheStoreAndTheColumn` is that case.
- **One pass, refusing where it finds the trouble.** Rejected: it is what the item "refused before any state
  changes" forbids, and the mutation above shows what it costs - the stores before the bad one are already
  replaced, the tick has moved and the world's own queued commands are gone.
**Sources:** as above; `Component.ReadBytes` was already written this way one level down
(src/Economicon.Sim/Component.cs:114-116: "Every table checked before any of them is changed"), which is
what suggested the same shape for the world.
**Chosen:** the first.

### Decision: what a restore refuses, and what it leaves to `m2-saves` (T5, 2026-12-11)
**What `World.Restore` refuses**, each with a test, all as `ByteFormatException` - the one exception reading
bytes back raises (design section 8), so a host catches one type for every way a save does not fit its world:
- a store the saved world has not, and a store this world has not, naming it (the two lists are walked
  together in ordinal ID order, so the first place they differ names the one store that is in one of them);
- a store whose byte form or size differs, named by the store's own read-back refusal from T3 (the version,
  the column count, the row count, a column's type code, a component's value width or table count, an
  allocator state with more slots than the world holds live IDs, the padding, and bytes cut short or left
  over);
- a saved world under another random root, naming both numbers;
- more queued commands, or more payload bytes, than this world's queue holds; a command whose payload is
  over the limit a command of this world may carry; commands that are not in apply order (which is also what
  two commands of one slot with one sequence for one tick look like); and a command for a tick the saved
  world had already run.

A tick of the world running is an `InvalidOperationException` naming the system and the tick, as a snapshot
asked for during a tick is (T4): that is a caller using the call in the wrong place, not bytes that do not
fit.

**What it does not do, and why that is `m2-saves`':** remapping a snapshot into a world that registered the
same stores in another order (this restore matches by ID and refuses anything else, so a remap is a layer
above it, where the ID table's store section is read); migrations of a store whose byte form changed between
versions (there is no format version outside the stores' own yet - the save file carries it); and refusal
naming a missing module (a world is built from modules before a restore is asked for, so the module list
belongs to the save file's metadata, which is `m2-saves`'). goal.md's *Out* puts all three there.

**What a restore does not take back, because it is of the run and not of the world:** the hash trail, the
per-system times, the log, the metric samples and each store's `HashCount`. A loaded world starts its own.
Two consequences worth stating: a store the snapshot marks unwritten is hashed once by the restore, so the
hash it keeps is the one its restored bytes give and its mark is clear, as the saved store's was - which
costs that store one `HashCount` the saved world did not have, and is what makes the loaded world's next
hash tick record what the saved world's would have. And the ring of per-system times is now counted rather
than worked out from the tick number (`World.TimedTickCount`), so a world restored to tick 300 reports no
times until it runs a tick of its own instead of reporting eight ticks of zeros as if they were
measurements.
**To change it later:** the refusals and their tests; the seed check would have to become a seed restore,
which `WorldBuilder` does not allow today and which would make a loaded world's draws differ from the saved
run's without anything saying so.

### Notes for review this task added
- `src/Economicon.Sim/PublicAPI.Unshipped.txt`: declares `ISavedWorldState` with its eight members and
  `World.Restore`, which goal.md's *Owner files this goal may change* names for this task ("the public
  additions to `Economicon.Sim` ... that restore needs: ... setting the tick, the queued commands and the
  written marks"). Nothing was removed.
- `src/Economicon.Persistence/PublicAPI.Unshipped.txt`: declares `WorldSnapshot.RestoreInto`, the public
  call a host restores a world through. Nothing was removed.
- No golden, baseline or setting changed. No test was skipped, removed or renamed: `TradeModule` gained two
  optional constructor arguments (the ledger's rows and its second column's type) so a restore test can
  build a world whose store of that ID has another size or another byte form, and every existing test of it
  builds it as before; `SnapshotHost` gained two optional arguments (the trail's capacity and the event
  capacity) for the continuation runs. The helpers that read a world and a snapshot in the same terms moved
  out of `WorldSnapshotTests` into `WorldLook`, and that fixture's 17 tests pass unchanged.

### The public shape as built
    // Economicon.Sim
    public interface ISavedWorldState
    {
        long Tick { get; }
        WorldSeed Seed { get; }                         // checked, not restored: a build input
        int StoreCount { get; }
        NamespacedId StoreIdAt(int index);              // ordinal ID order, the hash trail's order
        ReadOnlySpan<byte> StoreBytesAt(int index);
        bool StoreWrittenMarkAt(int index);
        int QueuedCommandCount { get; }
        Command GetQueuedCommand(int index);            // apply order
    }

    public sealed partial class World
    {
        public void Restore(ISavedWorldState saved);    // between two ticks; refuses before it changes
    }

    // Economicon.Persistence
    public sealed class WorldSnapshot : ISavedWorldState
    {
        public void RestoreInto(World world);           // the three store accessors are implemented
    }                                                   // explicitly, so they are not Persistence's API

### Follow-ups noticed (not tasks)
- A restore allocates about 300 KB for `autosave-load`'s world, two thirds of it
  `EntityIdAllocator.ReasonItIsNotAState`'s one byte a slot, asked for twice because the entity ID store is
  both checked and read. A load with a budget (`m2-saves`) can halve it by having the allocator's check hand
  its working array back, or by keeping one buffer for it on the store.
- `ISavedWorldState` has no way to say a store's bytes are not held in one piece. T6 writes a snapshot as
  chunks; it reads each store's bytes back into one buffer before it restores, so nothing changes here, but
  a future restore that streamed a store's bytes would need a different shape.
- The archetype table of an archetype with no component at all is still in no store's bytes (T3's and T4's
  follow-up). A restore replaces the rows of every table a component is in and leaves such a table as it
  was; nothing in the engine or the tests registers one.
- `World.Restore` refuses a saved state whose commands are not in apply order, which is also the duplicate
  refusal. A snapshot read back from bytes (T6) could hold both; its own reader is where a clearer message
  about a duplicate would belong.

## T6: chunks and compression, 2026-12-11

**What changed.** A snapshot is now written to a stream as compressed chunks of a size passed in, and read
back into a `SavedWorld` that restores a world exactly as the snapshot in memory does.

- `src/Economicon.Persistence/SnapshotChunks.cs` - the form in one place: the version, a chunk's header, the
  smallest and largest chunk a snapshot may be written at, Brotli's quality and window, and the most
  compressed bytes a chunk of a given size can come to.
- `src/Economicon.Persistence/SnapshotChunkWriter.cs` - the writing side, with buffers kept between saves.
- `src/Economicon.Persistence/WorldSnapshot.Write.cs` - `WorldSnapshot.WriteTo(Stream, int chunkSizeBytes)`.
- `src/Economicon.Persistence/SnapshotChunkReader.cs` - the bounded reading side.
- `src/Economicon.Persistence/SavedWorld.cs`, `SavedStore.cs` - the saved world read out of those bytes,
  which is an `ISavedWorldState` and so restores through `World.Restore` as T5's snapshot does.
- `src/Economicon.Persistence/SnapshotSummary.cs` - what a host or an agent sees of a snapshot it has not
  restored.

**The byte form.** The version as an unsigned 32-bit number, then each chunk as its uncompressed byte count,
its compressed byte count, the hash of its uncompressed bytes (M1's `StateHash`, little-endian) and that many
compressed bytes. A chunk of no uncompressed bytes is the end marker: its compressed bytes close the
compressor's stream and its hash is `StateHash` over every chunk hash in order, as `HashTrail` combines
hashes, so a chunk dropped, repeated or out of order is refused. The chunks come to the snapshot's state:
the tick, the world seed, the ID table, then every store as its written mark and its byte block in the
world's own store order (the store's `pack:name` is in the ID table's `engine:stores` section under that
place, so a store carries no ID of its own), then the queued commands in apply order.

**The gate.** `pwsh -NoProfile -File scripts/check.ps1`: GREEN in 32.6 s (build, fast tests, guard scan).
The slow fuzz run was run on its own: `ReadFrom_ManyRandomAndDamagedBytes_IsRefusedOrReadWithinItsTimeAndMemory`
passed in 1 s, "100000 cases, 12543 read whole; the most allocated was 4784 B, on 495 bytes of input".

**The tests.**
- `ReadFrom_WhatWriteToWrote_RestoresAWorldToTheSavedWorldsState` at chunk sizes 64, 256 and 1,048,576 bytes
  (one chunk, a few, many) - the world the bytes restore has the state hash of the world they were written
  from.
- `Summary_OfASnapshotReadBack_NamesItsTickItsStoresItsIdTableAndItsChunks` - the tick, every store by
  `pack:name` with its byte count and the hash of its **uncompressed** bytes read straight off the world for
  comparison, the ID table's sections with their entry counts, a chunk for every chunk size of the
  snapshot's bytes, and the bytes written accounted for: the chunks, the form's framing and the one or two
  that close the compressor.
- `ReadFrom_AChunkStatingMoreUncompressedBytesThanTheLimit_IsRefusedBeforeThatMemoryIsTaken` and
  `ReadFrom_ASnapshotComingToMoreUncompressedBytesThanTheLimit_IsRefusedBeforeThatMemoryIsTaken` - the two
  limits, each with the bytes the refused read allocates bounded by `Allocation.Measure` (under 4 KB, and
  under 4 KB plus the limit).
- `ReadFrom_AChunkHoldingMoreUncompressedBytesThanItStates_IsRefusedWithoutGrowingToThem` - the actual
  decompressed size, refused with the room taken being what the chunk states and no more.
- `ReadFrom_ASnapshotCutShort_IsRefusedNamingWhatItRanOutOf`,
  `ReadFrom_ASnapshotWithADamagedChunk_IsRefusedNamingThatChunk` (the refusal's offset is the byte that
  chunk's header began at), `ReadFrom_ASnapshotWithBytesAfterItsEnd_IsRefusedNamingItsEnd`,
  `ReadFrom_BytesOfAnotherVersion_IsRefusedNamingTheVersion`.
- `SnapshotBytesFuzzTests` - random bytes and snapshots the writer gave with a 32-bit number set to an edge
  and then a bit flipped, the end cut off, bytes added or bytes lost: 300 cases in the fast tier, 100,000 in
  the slow one, each refused with `ByteFormatException` or read whole, within 10 s and 32 KB.

**Nothing hashes or compares compressed bytes.** `git grep -n "StateHash.Of\|\.Hash()" -- src/Economicon.Persistence`
gives five lines, every one over uncompressed bytes: `SavedWorld.cs:122` (a store's own bytes, for the
summary), `SnapshotChunkReader.cs:133` and `SnapshotChunkWriter.cs:141` (a chunk's uncompressed bytes),
and `SnapshotChunkReader.cs:201` with `SnapshotChunkWriter.cs:167` (the chunk hashes themselves).
`git grep -n "_compressed" -- src/Economicon.Persistence` gives fifteen lines, every one a write to the
stream, a read from it, or a compress or decompress call: the compressed bytes are never hashed and never
compared, so a different compressor build on another machine changes nothing.

**`ByteWriter` needed no change.** The acceptance allows for a reserve-a-length-and-fill-it-later addition to
`Economicon.Core`; none was needed. A store's bytes are written as `WriteCount(length)` into the small part
writer followed by the store's own span handed straight to the chunker, which is byte for byte what
`WriteBlock` writes and what `ReadBlock` reads, so no length is ever written before it is known and no store
is copied into a second buffer. `src/Economicon.Core` is untouched by this task.

**At `autosave-load`'s size** (owner's PC, AMD Ryzen 9 9950X3D, Release, throwaway host in the gitignored
`tmp/chunks-look/`, `core-load` on 8 worker threads plus the 1,000,000-row by 4-column grid store, 8 stores,
36,524,528 bytes of store form, 36,524,845 bytes of snapshot state, chunks of 256 KiB):

| | |
|---|---|
| written | **29,251,025 B (80.1%)**, 140 chunks |
| write, median of 10 | **76.3 ms** |
| write, max of 10 | 76.8 ms |
| allocated a save, into one stream made once | **32 B** |
| read back, median of 10 | 138.2 ms |
| read back, max of 10 | 147.8 ms |

The 32 B is one Brotli encoder handle, and it is 32 B whatever the world's size: the save makes one
compressor and no buffer a save (the writer keeps its chunk buffer, its compressed buffer and its chunk
hashes). Writing into a `FileStream` made per save measured 1,048,872 B a save, which is that stream's own
1 MiB buffer and not the snapshot writer's; the worker of T7 holds its stream.

**What I looked at, not only the tests.** The same throwaway wrote the file, read it back and printed the
summary a host sees as JSON: tick 101, 36,524,845 uncompressed bytes against a 29,251,025-byte file, all 8
stores by `pack:name` with their byte counts and hashes (the 32,000,024-byte `engine:autosave-grid` down to
the 32-byte `engine:tunables`), one ID table section `engine:stores` with 8 entries, 140 chunks with the
first four at 221,362, 221,761, 221,767 and 228,399 bytes and the last at 502. It then built a second world
of the same modules, advanced it two ticks so its state hash differed, restored it from the **file** and the
hashes were equal.

### Decision: Brotli or Deflate, at which level and chunk size (T6, 2026-12-11)
**Options**, all measured on the owner's PC in Release on the snapshot bytes of `autosave-load`'s shape
(36,524,528 B), throwaway code in the gitignored `tmp/compress-bench/`, 2 warm-up and 5 measured saves a way
with the median reported, and the managed bytes a save over 3 saves with `Allocation.Measure`. Two ways of
chunking were measured, which is the "at least two ways" the item asks for: **a compressor a chunk**, each
chunk compressed on its own, and **a compressor a save**, flushed at every chunk boundary so each chunk's
compressed bytes still read back to exactly its own uncompressed bytes.

A compressor a chunk, at 1 MiB chunks:

| Compressor | Level | Compressed | Compress | Decompress | Allocated a save |
|---|---|---|---|---|---|
| Deflate | Fastest | 30,368,290 (83.1%) | 175 ms | 47 ms | 8,680 B |
| Deflate | Optimal | 25,219,788 (69.0%) | 607 ms | 57 ms | 8,680 B |
| Deflate | SmallestSize | 23,436,368 (64.2%) | 1,587 ms | 57 ms | 8,680 B |
| Brotli | quality 1 (Fastest) | 29,253,732 (80.1%) | 79 ms | 143 ms | 1,120 B |
| Brotli | quality 4 (Optimal) | 27,683,953 (75.8%) | 280 ms | 151 ms | 1,120 B |
| Brotli | quality 5 | 21,900,900 (60.0%) | 1,236 ms | 83 ms | 1,120 B |
| Brotli | quality 11 (SmallestSize) | 18,510,868 (50.7%) | 56,278 ms | 129 ms | 1,120 B |

A compressor a save, flushed at every chunk boundary:

| Compressor | Level | Chunk | Compressed | Compress | Decompress | Allocated a save |
|---|---|---|---|---|---|---|
| Brotli | quality 1 | 256 KiB | 29,249,063 (80.1%) | 67 ms | 131 ms | **32 B** |
| Brotli | quality 4 | 256 KiB | 27,413,140 (75.1%) | 283 ms | 147 ms | 32 B |
| Brotli | quality 5 | 256 KiB | 20,200,202 (55.3%) | 1,020 ms | 71 ms | 32 B |
| Deflate | Fastest | 256 KiB | 30,367,196 (83.1%) | 227 ms | 55 ms | 240 B |
| Deflate | Optimal | 256 KiB | 25,216,285 (69.0%) | 527 ms | 53 ms | 240 B |
| Brotli | quality 1 | 1 MiB | 29,253,730 (80.1%) | 75 ms | 133 ms | 32 B |
| Brotli | quality 1 | 4 MiB | 29,254,291 (80.1%) | 73 ms | 124 ms | 32 B |
| Deflate | Fastest | 4 MiB | 30,366,332 (83.1%) | 222 ms | 55 ms | 240 B |

**Sources:** the experiment above, and read in this session: "BrotliEncoder Struct"
(https://learn.microsoft.com/en-us/dotnet/api/system.io.compression.brotliencoder) and "BrotliDecoder
Struct" (https://learn.microsoft.com/en-us/dotnet/api/system.io.compression.brotlidecoder) for the
span-based `Compress`, `Flush` and `Decompress` and their `OperationStatus`; "DeflateStream Class"
(https://learn.microsoft.com/en-us/dotnet/api/system.io.compression.deflatestream) and "CompressionLevel
Enum" (https://learn.microsoft.com/en-us/dotnet/api/system.io.compression.compressionlevel), which is where
Fastest, Optimal and SmallestSize come from; and a probe of my own in `tmp/brotli-probe/` that showed a
chunk flushed through one Brotli encoder reads back as exactly its own bytes with its own compressed bytes
fed on their own (64 KiB of half-random bytes came back 65,536 of 65,536 with 65,539 compressed bytes
consumed and `NeedMoreData`, chunk after chunk).

**Chosen:** **Brotli, quality 1, window 22, one compressor a save flushed at every chunk boundary, with
`autosave-load` writing chunks of 256 KiB.** Why:
- **It is the only level fast enough.** `autosave-load` saves every 100 ticks, and 100 of its ticks are
  about 400 ms of wall time, so a save that takes longer than that piles up on the background worker.
  Brotli quality 1 takes 67 ms. Deflate's fastest level takes 227 ms for a *worse* file (83.1% against
  80.1%), and every level below them is over 500 ms.
- **A compressor a save is what keeps the allocation flat.** .NET has no way to reset a Brotli encoder or a
  deflate stream, so a compressor a chunk costs one handle a chunk: 32 B a chunk, 1,120 B a save at
  `autosave-load`'s size and four times that for four times the world. One compressor a save is 32 B a save
  whatever the size, which is what `autosave-load`'s "allocation per save does not grow with the size"
  needs. The chunks stay what the item asks for - each states its own uncompressed byte count, is read into
  room for exactly that many bytes, and is refused on its own - and a shared window makes the file slightly
  smaller rather than larger.
- **No new package.** Both compressors are `System.IO.Compression`.
- Brotli quality 5 would give 55.3% but takes 1,020 ms, which is two and a half saves' worth of wall time; a
  game that wants small saves over fast ones is passing a different number, and the quality is one constant
  in `SnapshotChunks` to move if a later goal makes it a parameter (follow-up below).
- 256 KiB chunks over 1 MiB or 4 MiB: the same 80.1% and the fastest of the three, with a chunk buffer and a
  compressed buffer of about 256 KiB each instead of megabytes. The size is the caller's either way.

### Decision: how a chunk's damage is caught, and how a chunk's real size is judged (T6, 2026-12-11)
**Options:**
- **A hash of each chunk's uncompressed bytes in its header, with `StateHash` (xxHash3), and a probe for
  output the decompressor still holds.** Damage is named where it is: the refusal carries the byte the
  chunk's header began at. It is a hash of *uncompressed* bytes, which the item's "nothing hashes or
  compares compressed bytes" requires, and it uses the engine's one hash rather than a second one. The
  probe is needed because a decompressor may take a chunk's bytes into its own buffer and hand them out
  later: in the measurement a chunk whose header understated its size by a factor of sixteen came back with
  `written` equal to what it stated and `taken` equal to all of its compressed bytes, and only asking the
  decompressor for one more byte with no more input showed it still had output. Both together make "a chunk
  holds exactly what it says" a checked rule.
- **Leaning on the decompressor alone.** Rejected by the measurement just described: a chunk that understates
  its size can look right to the statuses, and a damaged chunk that still decompresses to the stated length
  would go unnoticed - the bytes would then be refused, if at all, by a store's own read-back far from where
  the damage was.
- **A CRC32 of the compressed bytes**, as a gzip member or a PNG chunk carries. Rejected: `Crc32` in
  `Economicon.Core` is internal, so it would have to become public for no other reason, and a checksum of
  compressed bytes is the one thing the item forbids - it would make a file written by one runtime's Brotli
  unequal to another's where the uncompressed bytes are the same.
- **A whole-snapshot hash only, in the end marker.** Rejected on its own: it says a snapshot is damaged but
  not where. It is kept *as well*, over the chunk hashes in order, which is what refuses a chunk dropped,
  repeated or put out of order - something per-chunk hashes cannot see.
**Sources:** the probe and the failing test described above; src/Economicon.Sim/StateHash.cs (the engine's
one hash rule) and src/Economicon.Sim/HashTrail.cs:60-100 (hashes combined by hashing their bytes in order,
which the end marker follows); src/Economicon.Core/Crc32.cs (internal, and written for PNG);
src/Economicon.Content/ZipPack.cs:190-215 and ContentLimits.cs:30-56 (the repo's other bounded unpack, which
holds a ratio and a total; a chunk that states its own uncompressed size needs neither, because the room
taken is what it states and never what the ratio allows).
**Chosen:** the first, with the end marker's hash kept beside it.

### Notes for review this task added
- `src/Economicon.Persistence/PublicAPI.Unshipped.txt`: declares `WorldSnapshot.WriteTo`, `SavedWorld` with
  its ten members and `SnapshotSummary` with its nine, which goal.md's *Scope* names for this task ("chunked
  compression, the Brotli or Deflate benchmark, and the bounded, fuzzed snapshot reader"). Nothing removed.
- `tests/Economicon.Persistence.Tests/Economicon.Persistence.Tests.csproj`: adds the `CsCheck` package
  reference (the fuzz run the item asks for; its version is already in `quality/Packages.props`, so no new
  dependency), the `Economicon.Testing` project reference (`Allocation.Measure`, for the read's bounds) and
  `ConcurrentGarbageCollection` off (`Allocation.Measure` refuses to measure in a host that collects in the
  background, as the other two test projects with allocation tests already set).
- No golden, baseline or analyzer setting changed. No test was skipped, removed or renamed. `WorldLook`
  gained `LinesOfTheStores` and `Line`, which no existing test uses.

### The public shape as built
    // Economicon.Persistence
    public sealed partial class WorldSnapshot
    {
        public void WriteTo(Stream to, int chunkSizeBytes);   // chunks of a size passed in
    }

    public sealed class SavedWorld : ISavedWorldState         // a snapshot read back from bytes
    {
        public static SavedWorld ReadFrom(Stream from, int maxChunkBytes, int maxUncompressedBytes);
        public long Tick { get; }
        public WorldSeed Seed { get; }
        public IdTable Ids { get; }
        public int StoreCount { get; }
        public int QueuedCommandCount { get; }
        public Command GetQueuedCommand(int index);
        public void RestoreInto(World world);
        public SnapshotSummary Summary();
    }                                                         // the three store accessors are explicit

    public sealed class SnapshotSummary
    {
        public long Tick { get; }
        public IdTable Ids { get; }                           // its sections and their entry counts
        public int UncompressedByteCount { get; }
        public int StoreCount { get; }
        public NamespacedId StoreIdAt(int index);
        public int StoreByteCountAt(int index);
        public ulong StoreHashAt(int index);                  // of the store's uncompressed bytes
        public int ChunkCount { get; }
        public int ChunkByteCountAt(int chunk);               // its compressed bytes
    }

### Follow-ups noticed (not tasks)
- Brotli's quality and window are constants in `SnapshotChunks`, not numbers a host passes. The epic's
  *Moddability* lists the chunk size among the numbers whoever builds the host passes, and that one is
  passed; a game that wants smaller saves over faster ones would want the quality passed too. `m2-saves`,
  which owns the save file, is where it belongs.
- `SavedWorld.ReadFrom` refuses bytes after the snapshot's end marker, which is what this item asks for. A
  save file that puts metadata after the snapshot (`m2-saves`) will hand it a stream bounded to the
  snapshot's own bytes, or the reader will need a way to stop at the marker and leave the rest.
- `SnapshotSummary.Summary()` hashes every store's bytes on every call. For `autosave-load`'s 36 MB that is
  the work of hashing a world (a few milliseconds); a caller that asks repeatedly would want it kept.
- A snapshot keeps one chunk writer, for the last chunk size it was written at. Writing one snapshot to two
  streams at once is not something the type supports, and T7's worker is where that is settled.

### The gate's one red run during T6, and the flaky fast test behind it, 2026-12-11

One run of `scripts/check.ps1` in this session came back RED while nothing of the source had changed since a
green one, and the commit of this task's notes went out before I had read the failure. Four runs after it were
green, so I reproduced it instead of guessing: eight more runs, one of which failed with

    Advance_AfterARestoreMidRun_GivesTheSameHashTrailAsTheRunItWasTakenFrom(8,8): took 1.2s;
    fast tests must take <= 1s. Speed it up or mark it [Category("Slow")].

That is **T5's** fast-tier continuation case, not T6's work: whichever of its four thread-count cases runs
first pays the test assembly's warm-up on top of two runs of a world of 10,000 sim events a tick on eight
worker threads each, and at thirty ticks before the snapshot and thirty after that came to 1.2 s against the
one second `check.ps1` allows a fast test (`$FastTestLimitSeconds`, scripts/check.ps1:22). Warm it measured
35 ms, which is why T5 did not see it.

**Fixed** by taking the fast tier's span from 30 and 60 ticks to 10 and 20
(tests/Economicon.Persistence.Tests/RestoredWorldContinuationTests.cs): ten ticks before the snapshot and ten
after catch a restore that does not carry on as its run did exactly as thirty and thirty do. Nothing else
changed: goal.md's own span of tick 300 to 600, with all four thread counts, is the slow-tier case beside it,
which `check.ps1 -Full` and CI run at every push, and `Advance_AfterARestoreMidRunOfTheFullSizedWorld_...`
still runs the bench's own world. The worst of the four cases is now 117 ms and the rest under 90 ms, and
`check.ps1` came back green six times running after the change. The reason in one line, as a test change
needs: the fast tier's span was over the gate's time limit when the case ran first, and a third of the ticks
proves the same thing.

The lesson for the rest of this goal: read the gate's own output before committing, not its last four lines.

### CI after T6: macOS red on a flake `main` has already fixed, 2026-12-11

The branch's CI run for this task (48708171619) came back with two red jobs and three green
(`native-aot` among them, which is what shows Brotli builds and runs in the build games ship as):

- **`check (macos-latest)`** failed inside `PublicApiGateTests.Check_WithAPublicApiChangeAndTheDeclaredApiUntouched_IsRedNamingTheSymbolUntilItIsReverted`,
  whose nested gate run reported
  `Advance_OfATickThatThrows_DropsWhatItLeftWithoutAllocating: Expected 0 But was: -240`
  (tests/Economicon.Sim.Tests/WorldAllocationTests.cs:564). That is **not this task's code** - nothing of T6
  touches `Economicon.Sim` - and it is a flake `main` already fixed, in `ebbc04f` ("fix: count a failed
  tick's reset alone, not two subtracted windows"): its message names the same -240 B, from a gen0 collection
  landing inside one of two subtracted 500-tick windows, and reports 13 failures in 855 runs before the fix
  and 0 in 855 after. This branch is 68 commits behind `main` and still carries the version with the
  subtraction. It does not reproduce here: `dotnet test tests/Economicon.Sim.Tests --filter
  "FullyQualifiedName~Advance_OfATickThatThrows_DropsWhatItLeftWithoutAllocating"` passes (72 ms).
- **`compare-trails`** failed only because the macOS job died before writing its trail: "Expected 4 trail
  files, 3 arrived". The three that arrived - linux-x64, linux-x64 NativeAOT and windows-x64 - are
  **byte-identical**, sha256 D7589B6F...3E6EF4, 458,945 bytes each. So the same-result-on-every-machine check
  did not find a difference; it found a missing file.

`gh run rerun` is outside the set of `gh` commands an agent may run, so the re-run is the owner's or the next
push's.

**Not merged.** `git merge origin/main` conflicts in seven files, all of them `Economicon.Sim`'s own and all
of them files T3, T4 and T5 changed: `World.cs`, `Component.cs`, `Component{T}.cs`, `ComponentLayout.cs`,
`ModuleBuilder.cs` and the declared public API of `Economicon.Sim` and `Economicon.Core`. `main` has moved
1,002 lines of them under this branch (content references in component layouts, floor division, the quality
tests' own job). Resolving that is a piece of work of its own and doing it at the end of this task would put
T3 to T5's restore at risk for a macOS test flake that is not this goal's. It is the first thing the next
session should do, before T7: nothing in T6 needed `main`, but T7's worker and T10's scenario file do (the
scenario file waits on `m2-run-reports`, which **is** on `main` now, so T10 is no longer blocked once the
merge lands).

**One more fast test at the gate's time limit, not this goal's.** Running `check.ps1` eight times in a row
after the fix above, one run came back RED with
`Section_WrittenTwiceInOneProcess_HoldsTheSameLines: took 1.0s; fast tests must take <= 1s`
(tests/Economicon.Cli.Tests/CoreLoadTrailTests.cs:62). That test writes `core-load`'s trail twice in one
process, which is about a second of real work, and `git diff HEAD origin/main` on that file is empty, so it
is the same test on `main` and the same marginal case there. It is left alone: changing another goal's test
tier to buy headroom for load is not T6's to do, and the file is one `main` would have to take the change in
anyway. Seven of the eight runs were green, and the eighth names its own cause. Logged here so the adversary
and the owner see it; whoever takes the `main` merge can raise it there.

**Parked as Q1: the quick check's own time limit.** A third fast test,
`ClearAndReadFrame_FrameAfterFrame_AllocatesNothing`, read 1.0 s in the run the stop gate took, after
`Section_WrittenTwiceInOneProcess_HoldsTheSameLines` had done the same in one of eight runs. So I measured the
whole fast tier instead of chasing a third test: **all 1,645 fast tests came in under 342 ms**, with only
five over 270 ms, on the same busy PC (`steamwebhelper`, `qemu-system-x86_64`, `chrome` and a game resident;
no process of mine was left running - I checked). The tests are not marginal; the 1.0 s limit is, and which
test a spike lands on is chance. Raising `$FastTestLimitSeconds` is a `scripts/` change and a loosened check,
both of which are the owner's (docs/agents/workflow.md, *Stop for the owner*), so it is Q1 with the numbers
and three options. It blocks no task: T7 can be worked while it stands, and the gate is green on most runs.

**What the load actually was.** A later stop-gate run read 5.2 s for
`MeasureEveryThread_OfAJobWhoseWorkersAllocate_AnswersTheirBytesAndNoneOfItsOwn` - five times the limit, not
a hair over it - and 1.1 s for `Advance_OfTheCoreLoadWorldAfterWarmUp_AllocatesNothingOnTheTickThreadOrAnyWorker(8)`,
which the sweep had at 283 ms. At that moment the machine held **63 `dotnet` processes with 7.8 GB of its
31 GB, all of them one minute old**, and their command lines name the other goals' worktrees
(`economicon--m2-play-sessions`, `economicon--m4-render-core`) with five `Economicon.Quality.Tests` among
them, each of which runs a whole nested gate of its own. None of them was mine: `dotnet build-server
shutdown` changed nothing, and the processes were starting, not lingering. So the gate's 1 s fast limit is
broken by **this project's own parallel sessions**, not by anything in this goal, and that evidence is in Q1.

## T7: the background worker, 2026-12-11

The host's own thread writes the saves; `Economicon.Persistence` starts none. `SnapshotWriter` holds a pool
of reused `WorldSnapshot` copies of one world: the world's thread calls `TrySave(stream)` at a tick boundary,
which copies every store into a free pooled copy and hands it over, and the host's thread calls
`WriteOneSave()` in a loop, which compresses and writes whatever waits. `econ`'s own thread for that is
`SnapshotWriteThread` (src/Economicon.Cli), which a bench scenario or any host constructs and disposes.

### Decision: what shape the background worker has, and which project holds it (T7, 2026-12-11)
**Options:**
- **A concrete writer the host's thread drives** (chosen). The engine exposes no thread and no callback: the
  host makes a thread, runs `while (writer.WriteOneSave()) { }` on it, and owns its name, its priority and
  its lifetime. Prior art for the shape is in this repo: `JobScheduler` takes the thread count from the host
  and reads nothing about the machine (src/Economicon.Core/Jobs/JobScheduler.cs:43-63), and every world takes
  its clock, log, metrics and pool from the host the same way. Microsoft's own guidance says a dedicated
  thread rather than the thread pool is right here on two counts of its list: "You have tasks that cause the
  thread to block for long periods of time. The thread pool has a maximum number of threads, so a large
  number of blocked thread pool threads might prevent tasks from starting", and "You need to have a stable
  identity associated with the thread, or to dedicate a thread to a task".
- **An interface the host implements** (`ISnapshotBackground.Post(work)`), the engine handing work to
  whatever the host's scheduler is. Rejected: one implementation and one caller, which .claude/rules/code-quality.md
  bans outright ("No interface... unless there are already two real implementations"); and it hands the host
  the chance to post the work to the M1 tick pool, which is the thing the epic forbids. A host that wants its
  own scheduler can still call `WriteOneSave` from it.
- **A thread of the engine's own**, started by `Economicon.Persistence`. Rejected by goal.md outright, and by
  the determinism rule's "Core, Content, Sim and Persistence read no wall clock and start no thread".
**Sources:** https://learn.microsoft.com/en-us/dotnet/standard/threading/the-managed-thread-pool ("When not to
use thread pool threads", read 2026-12-11);
https://learn.microsoft.com/en-us/dotnet/api/system.threading.tasks.taskcreationoptions (`LongRunning` is
only "a hint to the task scheduler", not a dedicated thread, read 2026-12-11); this repo's
src/Economicon.Core/Jobs/JobScheduler.cs:43-63.
**Chosen:** the first. `SnapshotWriter`, `SaveProgress` and their types live in `Economicon.Persistence`,
beside the snapshot they write: the writer needs `WorldSnapshot` and `World` and nothing needs it, so putting
it in `Economicon.Core` or `Economicon.Session` would add a dependency for nothing. The thread itself is the
host's, so `econ`'s one line of `new Thread(...)` lives in `Economicon.Cli`, where the job pool's thread count
and the clock already come from.

### Decision: a save asked for while the last one is still being written (T7, 2026-12-11)
Recorded as the owner-facing assumption **A4** in questions.md, with .NET's four documented behaviours for a
full bounded queue as the evidence: the newest copy is dropped and the asker is told (`TrySave` answers
false, `SavesRefused` counts it). Waiting is out because the sim thread would be waiting on a disk inside a
tick; dropping the oldest is impossible because its bytes are already in the stream.

### Progress
`SaveProgress` is (done bytes, total bytes) of the snapshot's own uncompressed bytes, not of the compressed
bytes that reach the disk: a host showing a bar of compressed bytes would not know where the bar ends until
the save was over. The total is known before the first chunk goes out, from a pass over the snapshot's parts
that counts them instead of writing them (`SnapshotChunkWriter.BytesOf`): one pass over the structure and
none over the bytes, because a store's bytes are counted by their length. The one rough edge is a reading
taken in the moment between a save being handed over and the host's thread picking it up: it still answers
the previous save's "done in full". A host that must tell them apart reads `SavesWritten` beside it. The
writer's progress is checked against the reader's own count of the save's uncompressed bytes
(`Progress_ReadWhileASaveIsWritten_RisesToTheSavesOwnByteCount`), so the two cannot drift.

### What it does on the owner's PC, Release, 2026-12-11
Looked at with a throwaway run of the `command-load` world at the size `econ bench` runs it (100,000
churning entities, 1,000 orders and 10,000 sim events a tick, 8 worker threads), 300 ticks with a save every
100 and two pooled copies at a 256 KiB chunk. `autosave-load`'s own 36 MB store and its baseline are T8's.

| What | Number |
|------|--------|
| The copy inside the tick | 0.18, 0.21, 0.30 ms |
| Save ticks, the copy in them | 1.89, 1.97, 1.98 ms |
| Ticks without a save | median 1.78 ms, max 2.10 ms (the budget is 13.9 ms) |
| The snapshot | 4,533,059 uncompressed bytes, 18 chunks |
| Written per save | 1,660,077 / 1,664,559 / 1,684,072 bytes (36.7% of the snapshot) |
| Sim-thread bytes, 300 ticks with 3 saves | 9,248 B, against 17,112 B for the same 300 ticks with no save: the saves add none |
| Garbage collections over those 300 ticks | 0 of generation 0, 0 of 1, 0 of 2 |
| Saves refused | 0, with two pooled copies and a save every 100 ticks |
| Progress read right after the copy | 0 of 4,533,059; 4,533,059 of 4,533,059 once written |

Two things that run showed, both for T8 rather than for this task:
- **The first save of a run is the expensive one.** The pooled copies take their buffers from the world as it
  stood when the writer was built, so the first save taken after the world has grown (a thousand commands
  queued where there were none) grows the command and payload arrays: 108 KB on the sim thread and a tick of
  16 ms in the first run of this measurement, against 0 B and 2 ms once the copies had each taken one save at
  the size the ticks hold. `econ bench`'s `autosave-load` must therefore take a save during its warm-up ticks,
  or build its writer after the world is filled and its first commands queued, or its first measured save
  tick will be over budget for a reason that has nothing to do with the copy.
- **The host's thread competes for cores.** On a PC running this repo's other sessions, the saving thread got
  no core at all while the measuring thread and eight spinning tick workers held them: a probe that never
  blocked the sim thread saw 0 saves written until it did. Nothing waits and nothing is lost (the copies sit
  in the pool and the saves are refused once it is full), but a test that asks for a save and then asserts it
  was written has to wait on a real condition with a generous timeout, which `SavingThread` does.

### Evidence
- `pwsh -NoProfile -File scripts/check.ps1`: `GREEN in 28.0s` (build, 1,650+ fast tests, guard scan).
- New tests, all green in Release: `BackgroundSaveTests` (6) -
  `TrySave_WithAThreadTheHostHandedIn_WritesTheSaveOnThatThreadAndNotTheSimThread` (the writing thread is the
  host's, and its name is not the tick pool's `Economicon job worker`),
  `TrySave_WithNothingDrivingTheWriter_WritesNothingOfItsOwnAccord` (the engine starts no thread: with nothing
  calling `WriteOneSave`, nothing is written),
  `Progress_ReadWhileASaveIsWritten_RisesToTheSavesOwnByteCount`,
  `Advance_WhileASaveIsStillBeingWritten_WritesTheWorldOfTheSavesOwnTick` (10 ticks while the save is held
  mid-write; the bytes restore to the save's own tick and hash),
  `TrySave_WhileEveryPooledCopyIsStillBeingWritten_IsRefusedAndCounted`,
  `TrySave_WhileOneOfTwoPooledCopiesIsStillBeingWritten_IsTakenAndWrittenAfterIt`;
  `BackgroundSaveAllocationTests` (2) - `TrySave_AfterWarmUp_AllocatesNothingOnTheSimThreadOrTheTickWorkers`
  and `TrySave_WhileEveryPooledCopyIsStillBeingWritten_AllocatesNothingAndDoesNotWaitForTheSave`, both exactly
  0 B on the calling thread and 0 B on the eight tick workers (`Allocation.MeasureEveryThread`);
  `SnapshotWriteThreadTests` (1) - `econ`'s own thread writes a save off the world's thread and the bytes read
  back at the save's tick.

### Notes for review this task added
- `src/Economicon.Persistence/PublicAPI.Unshipped.txt`: declares `SnapshotWriter` with its seven members and
  `SaveProgress`, which goal.md's *Scope* and this task's own item name ("a public background-worker
  interface... declared in PublicAPI.Unshipped.txt"). Nothing removed.
- No golden, baseline, analyzer or package setting changed. No test was skipped, removed or renamed. The test
  helper `SnapshotHost` gained `Workers` (the job pool's allocated bytes) for the allocation tests, and
  `SaveStream` and `SavingThread` are new test helpers.

### The public shape as built
    // Economicon.Persistence
    public sealed class SnapshotWriter : IDisposable
    {
        public SnapshotWriter(World world, int pooledCopyCount, int chunkSizeBytes);
        public SaveProgress Progress { get; }   // readable by any thread while a save is written
        public long SavesWritten { get; }
        public long SavesRefused { get; }
        public bool TrySave(Stream to);         // the world's thread, at a tick boundary: copies and hands over
        public bool WriteOneSave();             // the host's thread: compresses and writes what waits
        public void Stop();                     // the loop ends once what was handed over is written
    }

    public readonly record struct SaveProgress(long DoneBytes, long TotalBytes);

    // Economicon.Cli
    public sealed class SnapshotWriteThread : IDisposable   // econ's own thread for the above
    {
        public SnapshotWriteThread(World world, int pooledCopyCount, int chunkSizeBytes);
        public SnapshotWriter Writer { get; }
        public Exception? Failure { get; }      // what a save threw, which only this thread would see
    }

### Follow-ups noticed (not tasks)
- A save's progress between the hand-over and the host's thread picking it up reads the previous save's, as
  above. A host that shows a bar for every save would want a save number beside the two byte counts.
- `SnapshotWriteThread` is `econ`'s host thread and T8's `autosave-load` scenario is its first caller in a
  program path; this task's caller is its test. Nothing else in `econ` saves a world yet.
- The pool's copies each hold a full set of store buffers, so a pool of n costs n times the world's state in
  memory. `m2-saves` is where a host's choice of n meets a real save file; the epic's *Moddability* already
  lists the pool size among the numbers a host passes, and it is passed.
- A save that throws on the host's thread is kept in `SnapshotWriteThread.Failure` for the host to report.
  Nothing in `econ` reads it yet; `econ bench` should (T8), or a run whose saves all failed would report that
  they had not.

### The stop gate's red run at the end of T7, 2026-12-11

The gate was green when T7's work was committed, and the stop gate right after it came back red with **nine**
fast tests over the one-second limit at once, across five projects, none of them this task's and none of them
touched by it (the build took 64 s against 8 s, the guard scan 12.8 s against 2.4 s). The machine held 64
`dotnet` processes with 6.5 GB, the newest 58 seconds old, none of them this session's: the other goals'
worktrees building and testing. The same check, unchanged, then came back `GREEN in 44.6s`. The numbers are in
Q1, which is exactly about this limit; nothing was changed to get green.

## T8: `autosave-load` in `econ bench`, 2026-12-11

`econ bench engine` holds the scenario `engine:autosave-load`: `core-load`'s world on 8 worker threads plus
one table store of 1,000,000 rows by four 8-byte columns registered as a 1,000 by 1,000 grid, filled at setup
and written by no tick, with an autosave every 100 ticks over 1,000 measured ticks and the copy counted in the
tick it is taken in. The compressing and writing run on `econ`'s own `SnapshotWriteThread` and are in no tick.

**The parts.** `AutosaveLoadModule` (src/Economicon.Sim) registers and fills the grid and one tunable;
`AutosaveLoad` (src/Economicon.Cli) builds and ticks the world, asks for the saves, times the save ticks and
counts the collections; `EngineSuite.AutosaveLoad.cs` declares the scenario, its size, its save numbers and
its budget. The autosave interval, the pooled copies, the chunk size and the two read limits are one
`AutosaveSaving` the scenario hands in, never constants of the load; the world's size and its ticks are one
`AutosaveLoadRun`, which is how the tests run the same shape small.

### Decision: how the large grid is filled, and why no system writes it (T8, 2026-12-11)
**Options:**
- **A system of the module that writes the grid on the world's first tick and nothing after it.** Tried
  first, and it is wrong: `SystemStoreAccess.Revoke` marks every store a system *declared* a write to as
  written when the system's run ends, whatever it really wrote
  (src/Economicon.Sim/SystemStoreAccess.cs:99-109), so a declared grid is rehashed every tick. The test
  `Advance_OfAWorldOfTheModule_RehashesTheFilledGridNoMoreThanOnce` read a hash count of 3 after three ticks
  where the whole point is 1. At the scenario's size that is 32 MB hashed every tick, which is most of the
  13.9 ms budget.
- **The host filling the store between two ticks**, as T1's throwaway spike did. Refused by the world
  itself: `TableStore.Write` asks `SystemStoreAccess.Writing`, which throws "Something writes store
  'engine:autosave-grid' while no system is running" in any world that checks store access. It would work
  only in a world built with the check off, which is a module that depends on a world setting.
- **The module filling the store where it registers it** (chosen). A store's `WrittenSinceItsLastHash`
  starts true (src/Economicon.Sim/TableStore.cs:53), so the first hash of the world hashes the filled grid
  once and every tick after it answers with the hash it has, which is M1's rule
  (src/Economicon.Sim/TableStore.cs:199-206). The check is attached after the modules have registered
  (`SystemStoreAccess` wires every store at the world's build, src/Economicon.Sim/SystemStoreAccess.cs:76),
  so the fill is allowed in a world that checks access and in one that does not.
**Sources:** the three readings above, all in this session, and the measurement under *What it does* below:
`largeGridHashCount` is 0 over the 1,000 measured ticks, and the scenario's median tick is 1.75 ms where
rehashing 32 MB would add milliseconds.
**Chosen:** the third. `AutosaveLoadModule.Register` fills the grid; the module adds no system at all, so
nothing declares a write to the grid and nothing marks it written again.

### Decision: how a scenario reports its saves and fails on its own promise (T8, 2026-12-11)
**Options:**
- **Every number in the `Counts` dictionary a scenario already has.** The six numbers a save has (its tick,
  its tick's time, the background time, the uncompressed and compressed bytes, the bytes the background
  allocated) over ten saves are sixty keys of one flat dictionary, named `autosaveAtTick0100Nanoseconds` and
  the like. Nothing new in `Economicon.Core`, and a report nobody can read: the numbers of one save are not
  together, and a reader has to parse the key to pair them.
- **A `Saves` list beside the `Systems` list the report already carries** (chosen). `BenchmarkScenario.Saves`
  answers `ScenarioSave`s - raw clock units, as `ScenarioSystemTimes` does - and the Cli turns them into
  `SaveReport`s, in nanoseconds by the one rule every time in a report is turned by
  (`ScenarioMeasurement.Nanoseconds`). The JSON then holds one object a save and the text report one bounded
  line, which is the shape `Systems` and `StoreHashes` already have for a world of any size. A mod's
  scenario reports its own saves the same way.
- For the one promise no number could keep - "none is a full (generation 2) collection" - either the scenario
  reports the count and nothing judges it, or the scenario says what it found wrong and the verb fails it.
  A budget nothing checks is not a budget, so `BenchmarkScenario.Faults` is read by `ScenarioJudgement.Of`
  after the pass and each line fails the scenario as a broken time budget does. It is also where the save
  that threw on the writing thread is reported: `SnapshotWriteThread.Failure` is the only place a failed save
  exists, and without this a run whose saves all failed would report that they had (T7's follow-up).
**Sources:** src/Economicon.Core/BenchmarkScenario.cs (the `Systems`, `Counts` and `StateHashes` seams it
already has and their contract that they are read after the pass), src/Economicon.Cli/SystemReport.cs (the
raw-times-to-nanoseconds rule and the one-line summary of a long list), src/Economicon.Cli/ScenarioJudgement.cs
(what fails a scenario today), all read in this session. `GC.Collect` is banned repo-wide
(quality/BannedSymbols.txt:5, "Never force garbage collection"), so the collections are counted over the
measured ticks and the heap is not cleared first; over those ticks the sim thread and the workers allocate
0 bytes and the writing thread 32 bytes a save, so a collection in that window is the scenario's own.
**Chosen:** the `Saves` list, and `Faults` for the promises a number cannot keep.

### Decision: the scenario's budget stays core-load's three numbers (T8, 2026-12-11)
**Options:** The epic's provisional budget is core-load's own - median 4 ms, 99th percentile 6.9 ms, maximum
13.9 ms - with the autosave's copy inside the tick it is taken in. Five Release runs on the owner's PC
measured medians of 1.70 to 1.75 ms, 99th percentiles of 2.20 to 2.32 ms and worst ticks of 4.09 to 4.38 ms,
with 0 hitches and 0 bytes on the sim thread and the eight workers in every run. The suite's rule for
tightening (1.9x the slowest median, 2.5x the worst 99th percentile) would give a median of 3.3 ms and a
99th percentile of 5.8 ms, both inside the owner's.
**Sources:** the five runs under *What it does*, and src/Economicon.Cli/EngineSuite.Budgets.cs:289-306, where core-load's own
budget was left at the owner's numbers in M1 for the reasons that apply here too.
**Chosen:** all three stay. The goal words this scenario's budget as core-load's ("ticks without a save keep
`core-load`'s median and 99th-percentile budgets"), and core-load's own budget could not be tightened by that
rule at all - 1.9x its slowest median is 4.2 ms, above the owner's 4 ms. A tighter budget here than on
core-load would make the same world fail with a copy where it passes without one: core-load's own 99th
percentile read 15.5 ms in the first run of this session, on a busy machine. The maximum is the design's
ceiling for a frame and the line that counts a hitch (docs/design, section 9), which is exactly the number
the goal puts the save ticks under. Nothing is loosened; the measurements are here for the owner to tighten
if he wants a promise closer to what the PC really does.

**How the three numbers cover both halves of the promise.** The goal asks for two things of one sample: no
tick at all over 13.9 ms, and the ticks *without* a save within 4 ms and 6.9 ms. One sample of 1,000 ticks
gives both, because of where the nearest rank puts a percentile
(`ScenarioMeasurement.AtPercent`): the median is the 500th of the sorted 1,000 and the 99th percentile the
990th, so even if the ten save ticks were the ten slowest they would both sit above those two readings, and
only the maximum can be one of them. The maximum is the number the save ticks are judged by.

### Decision: the two store sizes of the allocation test (T8, 2026-12-11)
**Options:** The item asks for two sizes of the large store, one at least four times the other. A grid of 50
by 50 against 200 by 200 is sixteen times the cells but the smaller snapshot is then 1.0 MB, barely more than
`core-load`'s own stores, so the two snapshots differ by less than the item means. A grid of 200 by 200
against 800 by 800 is sixteen times the cells and snapshots of 1,297,069 against 20,497,069 bytes, which is
fifteen times and in the order the scenario itself saves.
**Sources:** the measurement itself, in Debug on the owner's PC:
`Saves_OfAWorldSixteenTimesTheSize_AllocateNoMoreOnTheWritingThreadPerSave` reads **32 bytes a save at both
sizes**, which is the number T6's benchmark measured for one compressor a save (questions.md, A3).
**Chosen:** 200 by 200 and 800 by 800. The test drives the saves one at a time, waiting for each to be
written: a world this small ticks far quicker than a save of twenty megabytes takes, so without the wait the
saves would be refused rather than measured, and the first save of each pooled copy pays for that copy's
chunk buffers (134 KB at 64 KiB chunks) and is not what a save costs.

### What it does on the owner's PC, Release, 2026-12-11
`dotnet econ.dll bench engine --json`, whole suite: **21 scenarios, 21 passed, 0 failed, exit 0.**

| What | Number |
|------|--------|
| Median tick | 1.721 ms (budget 4 ms) |
| 99th percentile | 2.543 ms (budget 6.9 ms) |
| Slowest tick | 4.013 ms (budget 13.9 ms) |
| Ticks over 13.9 ms | 0 of 1,000 |
| Bytes on the sim thread and the eight tick workers, 1,000 ticks | **0** |
| Save ticks, the copy in them | 3.430, 3.517, 3.537, 3.549, 3.593, 3.609, 3.626, 3.643, 3.683, 3.749 ms |
| Background a save | 85.6 to 104.9 ms |
| The snapshot | 36,524,845 uncompressed bytes |
| Written a save | 7,729,786 to 7,857,100 bytes (21.2% of the snapshot) |
| Allocated a save on the writing thread | **32 bytes**, every save |
| Saves written / refused | 13 (the warm-up's three among them) / 0 |
| Collections over the 1,000 measured ticks | 0 of generation 0, 0 of 1, **0 of 2**, 0 ns paused |
| Times the 32 MB grid was rehashed over those ticks | **0** |
| Entities at the end | 100,000 |

Five `--record` runs on the same PC measured medians of 1.694 to 1.749 ms, 99th percentiles of 2.201 to
2.678 ms and worst ticks of 4.009 to 4.568 ms, with 0 hitches and 0 bytes in every one. The committed
baseline for `AMD Ryzen 9 9950X3D 16-Core Processor` is median 1,728,800 ns, 99th percentile 2,522,200 ns,
maximum 4,155,500 ns, and the judged run above reads -0.4 % and +0.8 % against it.

A save packs to 21.2 % here where T6's benchmark of the same 36 MB read 80.1 %: T6 measured a grid of random
values and the scenario's grid is filled by an arithmetic rule (row times the fill step, plus the column), so
the scenario's own saves compress far better than T6's worst case. The compressor and the chunk size are
unchanged; only the data is.

A save takes about 103 ms where a hundred of these ticks are about 172 ms, so a save finishes inside its own
interval with room, which is why two pooled copies refuse nothing.

### The scenario, as `econ bench --json` reports it
    "scenario": "engine:autosave-load", "passes": true,
    "medianNanoseconds": 1721200, "percentile99Nanoseconds": 2542900, "maximumNanoseconds": 4012900,
    "hitches": 0, "allocatedBytes": 0, "bytesAllowed": 0,
    "baseline": { "medianNanoseconds": 1728800, "percentile99Nanoseconds": 2522200,
                  "maximumNanoseconds": 4155500 },
    "counts": { "collectionPauseNanoseconds": 0, "collectionsOfGeneration0": 0,
                "collectionsOfGeneration1": 0, "collectionsOfGeneration2": 0, "largeGridHashCount": 0,
                "liveEntityCount": 100000, "saveProgressDoneBytes": 36524845,
                "saveProgressTotalBytes": 36524845, "savesRefused": 0, "savesWritten": 13 },
    "finalStateHash": "0x048840F5B07C2948",
    "storeHashes": [ "engine:autosave-grid 0xC5CF9D5A09E60894",
                     "engine:core-load-extent 0xEB2CDB59412DA68D",
                     "engine:core-load-field 0x413938B7921EF0FA",
                     "engine:core-load-level 0x34DB141DE43A1FC1",
                     "engine:core-load-total 0xE127F4F58A283331",
                     "engine:core-load-weight 0x763759678D2A1569",
                     "engine:entity-ids 0x41139FB33691B9E9",
                     "engine:tunables 0x7E14DCE4D5BD0DDF" ],
    "parallelWork": { "threadCount": 8, "chunkSize": 1024, "chunkCount": 1108 },
    "saves": [
      { "tick": 500, "tickNanoseconds": 3517200, "backgroundNanoseconds": 104876800,
        "uncompressedBytes": 36524845, "compressedBytes": 7837569, "backgroundAllocatedBytes": 32 },
      { "tick": 600, "tickNanoseconds": 3683100, "backgroundNanoseconds": 102732200,
        "uncompressedBytes": 36524845, "compressedBytes": 7857100, "backgroundAllocatedBytes": 32 },
      ... ticks 700 to 1300, each 3.43 to 3.75 ms with 99.5 to 104.7 ms of background and 32 bytes ...
      { "tick": 1400, "tickNanoseconds": 3549000, "backgroundNanoseconds": 85577300,
        "uncompressedBytes": 36524845, "compressedBytes": 7745036, "backgroundAllocatedBytes": 32 } ]

The thirteen systems, their medians and every store's hash are in the same object, as every world scenario's
are. The text report's own line for the saves is one line whatever the count:
`saves 10, slowest save tick 3749300 ns, slowest background 104876800 ns, largest 36524845 bytes into
7857100, at most 32 bytes allocated a save`.

### Evidence
- `pwsh -NoProfile -File scripts/check.ps1`: `GREEN in 31.2s` (build, 1,660+ fast tests, guard scan).
- `dotnet econ.dll bench engine --json` in Release on the owner's PC: exit 0, 21 of 21 scenarios passed.
- New tests, all green: `AutosaveLoadModuleTests` (6) - the grid's shape and size at the scenario's own
  numbers, the store and the tunable the module gives a world, the values the fill leaves, two worlds of one
  size filling to one hash, the refusal of a read before a world is built, and
  `Advance_OfAWorldOfTheModule_RehashesTheFilledGridNoMoreThanOnce` (the one that caught the fill system);
  `BenchSaveReportTests` (6) - a scenario's saves in the JSON in order, their times in nanoseconds and bytes
  as they are, the one text line, nothing said about saves by a scenario that takes none, a fault failing the
  scenario and naming what it found, and no fault passing it;
  `BenchAutosaveLoadReportTests` (6) - one save reported for every autosave of the measured ticks at the
  right ticks, what every save cost, the collections by generation with their pause, every save written and
  none refused, the large grid hashed no more over the measured ticks, and
  `Bench_EverySaveOfAnAutosaveLoadPass_RestoresToTheWorldOfItsOwnTick` (the "loads back" item: all ten saves,
  each restored into a world of the same registration, hash to the run's hash at the tick each was taken);
  `AutosaveLoadAllocationTests` (1, slow tier) - 32 bytes a save at 1.3 MB and at 20.5 MB;
  `SaveToNowhereStreamTests` (3); `SnapshotWriteThreadTests` gained 2 - what the writing alone cost this
  thread, and a thread given room for no save still writing it.
- `Bench_TheEnginesSuite_RunsEveryTickOfDiagLoad_AndReportsItWithNoByteAllocated`, the slow-tier pass over
  the whole suite, is green with the scenario in it: **2 m 56 s** in Debug, which is where most of this
  goal's addition to the full gate sits (1,300 ticks of the 100,000-entity world twice over, since a
  scenario that may not allocate is measured in two passes).

### Notes for review this task added
- `benchmarks/baselines.jsonl`: the first baseline of `engine:autosave-load` for the owner's PC, which this
  task's own item asks for and goal.md's *Owner files* allows ("the first baseline of `autosave-load` for the
  owner's PC only"). Recorded over five `--record` runs; no existing baseline was touched.
- `src/Economicon.Core/PublicAPI.Unshipped.txt`: declares `ScenarioSave` and the `Saves` and `Faults` seams
  of `BenchmarkScenario`, which are how a scenario - the engine's or a mod's - reports the snapshots it took
  and what it found wrong with its own pass.
- `src/Economicon.Sim/PublicAPI.Unshipped.txt`: declares `AutosaveLoadModule`, the module that gives the
  scenario's world its large slow-changing grid, beside `CoreLoadModule` and `CommandLoadModule`.
- `src/Economicon.Persistence/PublicAPI.Unshipped.txt`: declares `SnapshotWriter.WaitForASave` and
  `WriteTheSaveWaiting`, the two halves of `WriteOneSave`. `Economicon.Persistence` may read no clock (the
  determinism rule), so what a save costs can only be timed by the host, and a host that times
  `WriteOneSave` would be timing its wait for a save as well as the save. `WriteOneSave` is unchanged for
  every host that does not care.
- No golden, analyzer or package setting changed. No test was skipped, removed or renamed. Four tests of
  `EngineSuiteTests` gained the new scenario's name in the lists they check (the suite's scenarios in order,
  the ones that run a world, the ones that count something) and the slow full-suite pass gained its baseline
  line, because the suite now holds one scenario more.

### Follow-ups noticed (not tasks)
- A pooled copy takes its chunk buffers on its first save (134 KB at 64 KiB chunks), so a writer's first
  saves cost more on the writing thread than its later ones. The scenario's warm-up covers it; a game host
  that wants a flat first save would have the writer take those buffers when it is built.
- The whole suite's pass is now about three minutes in Debug and about two in Release, most of it
  `core-load`, `command-load` and `autosave-load` running 1,000 ticks twice each. If that becomes a cost
  worth a task, the second pass exists only to confirm the byte count, and a scenario could state that one
  reading of it is enough.
- `econ bench` reads `SnapshotWriteThread.Failure` now, through the scenario's faults. Nothing else in `econ`
  writes a save yet (T7's follow-up still stands for `m2-saves`).

## T9: a mod's own stores, command and tunable in a snapshot, and the two gates, 2026-12-11

Nothing in `src/` changed: the whole task is three test files, because this is the task that *shows* a mod
needs nothing of the engine's to be saved. The stand-in mod (`testmods/TestMod`) registers its stores through
the public module API alone, and a snapshot keeps them with no registration beyond those stores themselves.

**The world the tests use.** Five of TestMod's modules and no engine module: its dispatch desk (a table store,
a tunable and a command type over an action), its workbench (a component and spawns and removals every tick),
its floor (a table store with a grid shape), its stockroom and its inspection (two more table stores). That
world has seven stores - `engine:entity-ids`, `engine:tunables` and the mod's five - which is every store kind
the item names: table stores, a grid store, a component and a tunable.

**New tests, all green and all in the fast tier** (`tests/Economicon.Cli.Tests/TestModSnapshotTests.cs`, with
`ModWorld.cs` and `GamePackModule.cs` beside it):

| Test | What it shows |
|------|---------------|
| `GetStore_OfASnapshotOfTheModsWorld_HoldsTheModsOwnStoresBytesThatHashToTheirTrailHashes` | all seven stores are in the snapshot in the world's own store order, and each one's snapshot bytes hash to that store's hash in the trail at the snapshot's tick |
| `RestoreInto_OfTheModsWorld_GivesBackEveryCellOfTheModsGridStore` | a restored world's grid store of the mod's holds, cell for cell, the warmth the mod computes for that many ticks with no world in sight |
| `RestoreInto_OfASnapshotHoldingTheModsQueuedCommand_AppliesItAtItsOwnTick` | the mod's dispatch, queued for a tick the saved world had not reached, is in the snapshot and lands on the restored world's desk in that tick, and not before it |
| `RestoreInto_OfASnapshotOfTheModsWorld_GivesBackTheModsTunableAsItWasSet` | the mod's tunable, set away from its default, comes back with the mod's range and the set value |
| `Advance_AfterARestoreOfTheModsWorldAtTick300_GivesTheSameHashTrailAsTheUninterruptedRunTo600` (4 cases) | T5's continuation check for the mod's world: saved at tick 300, run to 600, same trail for ticks 301 to 600 and the same final state hash, with 1 and 8 worker threads in both directions |
| `ReadFrom_OfTheModsWorldWrittenAsChunks_RestoresAWorldThatCarriesOnAsTheSavedRunDid` | the same through the compressed chunked form a save is written as, not only the copy in memory |
| `RestoreInto_AWorldBuiltWithoutTheMod_IsRefusedNamingTheModsMissingStore` | a world of the game's own pack with no mod beside it is refused, naming `'testmod:desk'` as a store "this world has not" |

Ten cases, **84 ms at worst** and 415 ms together, so all of them are fast tier: the mod's world is a few
hundred rows and six live entities, where `RestoredWorldContinuationTests` keeps the same 300-to-600 span of
the engine's hundred-thousand-entity world in the slow tier because there it costs seconds.

**Each test was seen failing first.** Nothing in `src/` needed changing, so the red step was to break the
mechanism each test guards, one break at a time, and confirm the right test went red:

| Break (reverted after each) | Red |
|------|-----|
| `WorldSnapshot.Take` writes bytes only for stores whose pack is `engine` | 8 of 9 - every test but the refusal |
| `TakeTheQueuedCommands` sets `QueuedCommandCount = 0` | the queued-command test alone |
| `World.Restore` skips the store named `tunables` | the tunable test alone |
| `World.Restore` skips the store named `floor` | the grid-cell test and the four continuation cases |
| the store walk in `RefuseStoresThatAreNotTheSavedWorlds` uses `int.Min` instead of `int.Max` | the refusal test alone (`Expected: <ByteFormatException> But was: null`) |
| `SnapshotChunkWriter` writes no bytes for a store whose pack is `testmod` | the chunked-form test alone |

### Decision: which world a snapshot of the mod's world is refused by (T9, 2026-12-11)
**Options:** The item asks for the refusal to name TestMod's missing store. A world of **no modules at all** has
only `engine:entity-ids`: it has no `engine:tunables` either, because that store exists only once a module
declares a tunable, and the restore walks both store lists in ordinal ID order and stops at the first
difference (`src/Economicon.Sim/World.Restore.cs:86-109`), so it is refused for `'engine:tunables'` and never
reaches the mod's stores - measured, that is the message it gave. A world of an **engine module that has a
tunable** (`AutosaveLoadModule`) brings `engine:autosave-grid`, which sorts before `engine:entity-ids`, so that
world is refused in the other direction, for a store *the saved world* has not. A world of the **game's own
pack** - one tunable of its own and no store - holds exactly the two stores the engine brings, so the first
difference is the mod's first store and the message names it.
**Sources:** the three worlds, run: the first gave "store `'engine:tunables'` is one this world has not", the
third gives "store `'testmod:desk'` is one this world has not"; the walk itself at
`src/Economicon.Sim/World.Restore.cs:86-109`.
**Chosen:** the game's own pack (`tests/Economicon.Cli.Tests/GamePackModule.cs`, one tunable, no store). It is
also the case a player meets - a save made with a mod on, loaded into the unmodded game - and it is the only
one of the three whose refusal says what the item asks it to say.
**To change it later:** one test's `ModWorld(withTheMod: false)` world and that one small module.

### What I looked at, not only the tests
A throwaway program in the gitignored `tmp/testmod-look/` (two files, in no project of `Economicon.slnx`)
built TestMod's world, ran it 300 ticks, wrote the snapshot as chunks, read it back from the bytes alone and
printed what it found as JSON:

    "savedAtTick": 300, "storeCount": 7, "uncompressedBytes": 956, "writtenBytes": 364, "chunks": 1
    engine:entity-ids   40 bytes  0x9B5A588B82E1BEB8   (same hash in the written file)
    engine:tunables     32 bytes  0x7157E77F6E0015E8   (same)
    testmod:desk        48 bytes  0xF117DF4537627F61   (same)
    testmod:floor      344 bytes  0x84D61287C771F6CC   (same)
    testmod:order      168 bytes  0xA2F683D0AA4E7B28   (same)
    testmod:stock       56 bytes  0x185E36ED9A63150D   (same)
    testmod:tally       32 bytes  0x5460A69E9B17584C   (same)
    tunable after the restore: testmod:crates-a-tick, Whole, 0..3, value 1
    the mod's floor after the restore == FloorModule.WarmthAfter(300), all 40 cells
    final state hash at tick 600: saved 0xA98393EC9A6D5B76, loaded 0xA98393EC9A6D5B76
    live entities after the restore: 6
    restore into a world without the mod: "store 'testmod:desk' is one this world has not"

Every store is named in the snapshot's own ID table under its dense ID (`fromTheIdTable` matched `id` for all
seven), which is what makes a mod's dense store numbers readable outside the run.

### The gate, both repos
- **`git grep -il testmod -- src/`**: no match, exit 1. Case-sensitive `git grep -n 'TestMod' -- src/`: no
  match either. **No file under `src/` names TestMod.**
- **`pwsh -NoProfile -File scripts/check.ps1`** (fast): `GREEN in 42.9s`, and `GREEN in 24.3s` on the last
  run of the task. Q1's condition recurred twice while this task ran, both times on tests this task does not
  touch and both times green on the next run: eight `JobScheduler` cases of `Economicon.Core.Tests` read
  1.4 to 1.6 s inside the whole fast run and then **362 ms for all 75 of them** run alone, and
  `Advance_AfterARestoreMidRun_...(8,8)` read 1.1 s once. Both are the limit measuring the machine, not the
  test, which is what Q1 asks the owner about; nothing was changed for them.
- **`pwsh -NoProfile -File scripts/check.ps1 -Full`** here, this task's state:
  `[ok] build 36.5s / [ok] tests (all) 395.3s / [ok] guard scan 15.9s` - **`GREEN in 447.7s`**, exit 0.
- **The full gate before this goal:** the goal's merge base (`f7ad2dc`, "chore: add the empty
  Economicon.Persistence project") in a worktree under the gitignored `tmp/`, same machine, same command:
  `[ok] build 53.9s / [ok] tests (all) 490.3s / [ok] guard scan 1.6s` - **`GREEN in 545.9s`**, exit 0. The
  worktree has been removed again.
- **The two numbers do not measure this goal; the machine's load swamps them.** A second run of the *same*
  merge-base worktree, warm, came back `RED in 502.2s` on three tests of its own - two `BaseBuildCache` setups
  over their 2-minute limit and `ReleaseBuild_WithTheEngineRootGivenFromOutside_...` over its 1-minute limit,
  all nested `dotnet build` timeouts, none of them this branch's code (the branch's own full gate above is
  green and so is CI). So: before 545.9 s, after 447.7 s, with a run-to-run spread on this PC of at least
  ±50 s and nested builds that time out under load. The honest reading is that this goal's addition to the
  full gate is inside the noise of a machine the owner games on, and the one measured piece of it is T8's
  `Bench_TheEnginesSuite_RunsEveryTickOfDiagLoad_...` at 2 m 56 s, already recorded there.
- **`../tradegame-game`'s gate against this worktree.** That repo on `main` at `89dfc51`,
  `git status --porcelain` empty before the run. With the environment variable `EngineRoot` set to this
  worktree's path **with its trailing slash** and the working directory in that repo,
  `pwsh -NoProfile -File scripts/check.ps1 -Full`:
  `[ok] build 4.8s / [ok] tests (all) 3.5s / [ok] guard scan 0.2s` - **`GREEN in 8.5s`**, exit 0. Afterwards
  `git -C ../tradegame-game status --porcelain` printed nothing: **no file in that repo changed and no commit
  was made there.** That it was *this* worktree's engine: the game's
  `src/Game/bin/Release/net10.0/Economicon.Core.dll` is byte for byte this worktree's
  `src/Economicon.Core/bin/Release/net10.0/Economicon.Core.dll` (both MD5
  `AD35EFF756956A99043653D5A29246C3`), while the main checkout's copy is a different file
  (`583E840195F58A8C2F968D0A62D6CE9B`).

### Notes for review this task added
None. No file under `src/`, no setting, no golden, no declared public API, no baseline and no package changed;
the six notes the check still lists are T2's, T3's, T4's, T6's and T7's, each with its reason above. No test
was skipped, removed or renamed. The three new files are test files of `Economicon.Cli.Tests`, which already
referenced both `TestMod` and (through `Economicon.Cli`) `Economicon.Persistence`, so no project file changed
either.

### Follow-ups noticed (not tasks)
- `ModWorld` and `GamePackModule` are the first world builders in `Economicon.Cli.Tests` written for snapshot
  tests; `Economicon.Persistence.Tests` has `SnapshotHost` for the same job. If a third place needs one, the
  two should become one helper in `Economicon.Testing` rather than a third copy.
- A world of no modules at all has no `engine:tunables` store, so a save of a world that has tunables can
  never be loaded into one that has none - it is refused for the engine's store before it reaches any mod's.
  That is correct and tested as it stands; `m2-saves`' refusal listing the *modules* a save needs is the
  message that will say it in the player's terms.

## 2026-12-11, T10: `autosave-load` as a shipped scenario file

`m2-run-reports` is on `main`, so the task was not blocked: `origin/main` carries `scenarios/core-load.json`,
`scenarios/diag-load.json` and `docs/formats/scenario-file.md`.

### `origin/main` merged first
The branch was 86 commits behind. Nine files conflicted; all nine were both sides adding to the same place,
and the resolution kept both sides:

- `src/Economicon.Sim/Component.cs` and `Component{T}.cs`: this branch's `RestoreColumn` and main's
  `ValueBytes` are different members. Both kept.
- `src/Economicon.Sim/ComponentLayout.cs`, `ModuleBuilder.cs`: doc comments only.
- `src/Economicon.Sim/World.cs`: both sides had added `StoreCount` and a `GetStore(int)`. Main's naming
  (`order`) is the one on `main`, so it stands, with this branch's sentence about the snapshot kept in the
  doc comment. The duplicate `World.GetStore(int index)` line was dropped from
  `src/Economicon.Sim/PublicAPI.Unshipped.txt`, which now declares `GetStore(int order)` once.
- `src/Economicon.Core/PublicAPI.Unshipped.txt`, `src/Economicon.Sim/PublicAPI.Unshipped.txt`: the union of
  both sides' entries, checked afterwards with `comm -23` against each side: no entry of either was lost,
  and no line is in either file twice.
- `src/Economicon.Cli/EngineSuite.cs` and `tests/.../EngineSuiteTests.cs`: main added
  `core-load-run-report` and the sweep pair to the scenario list, the disposal, the world-scenario list, the
  baselines and the counting list; this branch added `autosave-load` to the same five places. Both, with
  `autosave-load` last in each, which is the order the suite had it in.

Afterwards `git show <ref>:<file>` was used to list every member signature of both sides of `World.cs` and
`Component.cs` and check each is still present in the merged pair of files: all present on both sides.

The merge put two files over the guard's 400-line limit, which is a real failure and not a setting to
loosen, so each was split along a responsibility it already had:

- `src/Economicon.Sim/World.Tick.cs` (new): `Advance`, `RunTick`, `RunSystems` and `ContextAt` - how a world
  runs one tick, beside `World.Commands.cs` and `World.Restore.cs`. `World.cs` 414 to 288 lines.
- `src/Economicon.Sim/Component.ReadBytes.cs` (new): `ReadBytes`, `CheckItCanBeRestoredFrom`, the four
  readers and `_restored` - the half that refuses, every check before a row or value has moved. `Component`
  became `partial`. `Component.cs` 437 to 288 lines.

Both splits are line moves: no statement changed, and the signature check above covers them.

### What T10 added
- `scenarios/autosave-load.json`: `engine:autosave-load`, naming `engine:core-load 1.0.0` and
  `engine:autosave-load 1.0.0` in that order, seed 1, 200 ticks, a checkpoint every tick,
  `maximumEntities` 100,000 and `workerThreads` 8 - `core-load.json`'s own shape - and four claims about the
  grid's cells (`engine:autosave-grid/0/0` = 0, `/0/3` = 3, `/1/0` = 7, `/999999/3` = 6,999,996, which is
  the fill's `(row * 7) + column`).
- `src/Economicon.Cli/ModuleCatalog.cs`: `AutosaveLoadModule` joins `OfTheEngine`, so the shipped file
  resolves against the catalog the binary hands in.
- `docs/formats/scenario-file.md`: the new file named beside the other two in the list of what ships.
- `tests/Economicon.Cli.Tests/AutosaveLoadScenarioTests.cs`: three tests, modelled on
  `CoreLoadScenarioTests`.

### Evidence
- **Red first:** all three new tests failed with "Could not find file '...\scenarios\autosave-load.json'".
- `TheShippedAutosaveLoadScenario_NamesBothModulesOfTheBinarysOwnCatalog` - the file's name is
  `engine:autosave-load` and `ModuleCatalog.OfTheEngine.Build` makes both modules, in the file's order.
- `TheShippedAutosaveLoadScenario_AsksForTheLoadsOwnShape_AndClaimsTheGridsOwnCells` - 100,000 entities, a
  checkpoint every tick, more ticks than `CoreLoadModule.FillTicks`, and every claim names the grid store.
- `Run_OnTheShippedAutosaveLoadScenario_ExitsZero_AndReportsTheGridItClaims` (Slow, 1 s) - `econ run` on
  the published file exits 0 with nothing on the error stream, the report's `pass` is true, its
  `scenario.modules` are both modules, every one of its four claims is in it with `pass` true, and its hash
  trail has one entry per tick.
- **`pwsh -NoProfile -File scripts/check.ps1`** (fast): `GREEN in 24.8s`.

### Looked at, not only tested
`econ run scenarios/autosave-load.json --runs tmp/t10 --json` in Release printed
`{"scenario":"engine:autosave-load","pass":true,...,"ticksRun":200,"ticks":200,"systems":13,"assertions":{"total":4,"failed":0,...},"errors":{"total":0,...}}`,
exit 0, and left a run folder holding `log.jsonl` and `report.json`. `report.json` read back: both modules
with their versions, the settings in force, 200 hash-trail entries (tick 0 `417041fa0cc45057`, tick 199
`c0ad091f4ee148e9`), the four grid claims each with its `expected`, its `actual` and `pass` true, 13
systems, three metric series, `tickTimes` median 1.62 ms, and one captured hitch (the first tick, 40.5 ms,
the fill and the JIT - `core-load.json` behaves the same way at the same budget).

### The full gate, before and after the scenario file
Same machine, same command, one after the other so the load is the same:

- **Before** (the merge commit `4a58152`, in a detached worktree under the gitignored `tmp/`):
  `[ok] build 31.6s / [ok] tests (all) 363.0s / [ok] guard scan 3.1s` - **`GREEN in 397.6s`**, exit 0.
- **After** (this branch's head): `[ok] build 6.9s / [ok] tests (all) 397.7s / [ok] guard scan 3.3s` -
  **`GREEN in 407.9s`**, exit 0.

Tests went 363.0 s to 397.7 s. The scenario file's own cost is three tests, one of them the 1 s run above,
so +34.7 s is the machine, not the file: the spread on this PC is at least ±50 s (T9's entry measured the
same merge base at 545.9 s and then 502.2 s), and a third run of this same head came in at 433.1 s of tests.

**The first "after" run was RED, and the cause was the measurement itself.** The `tmp/before-t10` worktree
sat inside this repo's root, and `Economicon.Quality.Tests.CommittedPackTests` scans the whole worktree root
for `pack.json`, skipping only `bin/` and `obj/`, so it read the nested worktree's sample pack too and
reported two packs called `sample`. Removing the worktree (`git worktree remove --force` on the absolute
path, after `git worktree list` confirmed it was the detached one at `4a58152`) and re-running gave the
`GREEN in 407.9s` above. Nothing in the repo was changed for it. **Follow-up:** a worktree made under `tmp/`
for a measurement breaks that test; measurement worktrees belong outside the repo root.

### The branch's CI is red, from before this task
`gh run list --branch goal/m2-snapshots`: the run on this task's push (48733777122) failed on
`windows-latest` with `Bench_TheEnginesSuite_RunsEveryTickOfDiagLoad_AndReportsItWithNoByteAllocated:
Assert.That(exitCode, Is.Zero) Expected: 0 But was: 1`, and the trail comparison then failed for want of
that job's trail. The same test failed the same way on run 48727812164, pushed before this task and before
the merge, so it came in with T8's `autosave-load` bench scenario and is not T10's.

It does not reproduce here: this branch's own full gate is green twice over, and the test passes in Release
both plainly and with `DOTNET_PROCESSOR_COUNT=4`, which is the runner's core count. That test runs the pass
on a `StandingClock` with every baseline recorded as zero, so no time and no hitch can fail it; what is left
is `AutosaveLoad.Faults()` - a generation 2 collection, a refused or missing save, or a save that threw -
and the test threw the report away. One line now carries it:
`Assert.That(exitCode, Is.Zero, output.ToString())` in `EngineSuiteTests.cs`, so the next CI run names the
scenario and the number. Logged as **T11**, because goal.md's *Done when* for `autosave-load` asks for no
full collection and for the run to exit 0, and that is not met on that machine.

Separately, `econ bench engine --json` run by hand here while the gate's processes were still settling had
`autosave-load` over its 99th-percentile and maximum budgets (31.1 ms and 76.9 ms against 6.9 ms and
13.9 ms, 37 hitches) with no collection of any generation, no refused save and 13 of 13 saves written. That
is the machine under load, not the scenario, and it is the measurement T11 has to separate from the real
cause.

### Notes for review this task added
None. The six the check lists are T2's, T3's, T4's, T6's and T7's, each with its reason in the entries
above. No test was skipped, removed or renamed; `Bench_TheEnginesSuite_RunsEveryTickOfDiagLoad_...` gained a
failure message and no assertion. No setting, golden, baseline, package or CI file changed.

### Follow-ups noticed (not tasks)
- A measurement worktree under `tmp/` fails `CommittedPackTests`, as above. Worth a line in the workflow's
  own guidance if a second agent trips on it.
- `scenarios/autosave-load.json` carries no autosave settings and `report.json` no save section
  (questions.md, A6). If the owner wants `econ run` to take saves, both formats need a version bump.

## 2026-12-11, T11: `autosave-load`'s bench pass on the CI Windows runner

### The reason it exited 1, from the report the failing assertion now carries
The failure message T10 added to `Bench_TheEnginesSuite_RunsEveryTickOfDiagLoad_AndReportsItWithNoByteAllocated`
printed the whole pass on CI run 48737749911 (`windows-latest`). Of 24 scenarios, 23 passed and
`engine:autosave-load` failed, on two of its own `Faults` lines and on no budget:

    FAILED engine:autosave-load: median 0 ns, 99th percentile 0 ns, maximum 0 ns, hitches 0, bytes 0
    engine:autosave-load: 3 autosaves were refused because every pooled copy was still being written,
      so the run saved less than it says.
    engine:autosave-load: 10 of 13 autosaves were written.
    counted savesRefused 3   counted savesWritten 10
    counted collectionsOfGeneration0 0   collectionsOfGeneration1 0   collectionsOfGeneration2 0
    counted collectionPauseNanoseconds 0   largeGridHashCount 0   liveEntityCount 100000
    saves 7, ... largest 36524845 bytes into 7857100, at most 32 bytes allocated a save

So: the scenario is `engine:autosave-load`, the numbers are 3 refused of 13 and 10 written, and the cause is
**a refused save** - not a generation 2 collection (0 of every generation, 0 ns paused), not a missing or
thrown save. The run's own header named the machine: `4 logical processors ... (mask 0xF)`.

### Why that machine and not this one
A save is refused only when every pooled copy is still being written, and the pool was two. The scenario runs
`core-load`'s **eight** tick workers beside the one thread the saves are written on. On this PC's 16 cores
that thread gets a core of its own and a save takes 103 ms against the 172 ms a hundred ticks take, so the
pool of two was never full. On four logical processors nine busy threads share four CPUs, so the writing
thread gets about 4/9 of one: a save then costs about 2.3x what it does here *relative to the ticks*, which
puts it at about 1.3 intervals. Over 13 saves a writer that needs 1.3 intervals each writes `13 / 1.3 = 10`
of them, which is exactly what the runner reported. **The pool size cannot fix that by being a little
larger**: while the writer is the bottleneck it is always busy, so the saves it completes are
`total time / save time` whatever the pool holds.

What did *not* reproduce it here, both measured this session:
- the one test under four logical CPUs, the test host pinned to a four-CPU mask: **passed**, 33 s. (An
  earlier attempt at this pinned nothing: this session's processes run under a job whose own affinity mask is
  `0xFFFFFFFFFFFF0000`, and a mask outside it is refused. Masks must be chosen inside the job's.)
- `econ bench engine --json` pinned to four CPUs with workstation, non-concurrent GC (the test host's own
  settings): `savesRefused 0`, `savesWritten 13`, no collection of any generation - while the *times* blew up
  (99th percentile 23.1 ms, maximum 41.3 ms, 30 hitches). This PC's four slowest CPUs are still several times
  a hosted vCPU, and the ticks slowed as much as the save did, which is why the ratio held here.

### Decision: how `autosave-load` keeps its ten saves on a machine whose writer falls behind (T11, 2026-12-11)
**Options:**
- **A pooled copy for every save the run takes** (chosen). `TrySave` refuses only when
  `taken - written == pool length`; with a copy a save, `taken` never reaches 13 ahead of `written`, so **no
  save can be refused on any machine, by construction**. The copies the writer is behind on are written after
  the measured ticks, where `Faults` already waits for them, so the wait costs the measured ticks nothing.
  It costs the pass 13 x 36.5 MB of buffers, taken at setup and freed with the pass. This is the rule the
  goal's own small-scale tests already use for the same reason: `BenchAutosaveLoadReportTests` pools
  `MeasuredSaves + WarmUpSaves` because "a smaller pool here would refuse saves for a reason the scenario
  never meets", and `AutosaveLoadAllocationTests` waits for each save instead.
- **A larger but fixed pool (three or four).** Rejected by the arithmetic above: a writer that needs 1.3
  intervals a save writes 10 of 13 whatever the pool holds. It would pass on the runner measured today and
  fail on a slower or busier one.
- **Fewer tick workers, or an autosave less often.** Rejected: goal.md fixes the scenario's shape at eight
  worker threads, an autosave every 100 ticks and 1,000 measured ticks.
- **A faster compressor.** Nothing left to take: A3 already chose Brotli quality 1, the fastest of everything
  measured (deflate's fastest level is three times slower for a larger file).
- **Not failing the scenario on a refused save.** Not taken, and not an agent's: it weakens a check, and
  goal.md's *Done when* asks for ten snapshots that each load back.
**Sources:** the CI report above (run 48737749911, `windows-latest`); `SnapshotWriter.TrySave`
(src/Economicon.Persistence/SnapshotWriter.cs:100-114, the refusal condition);
questions.md A3 (the compressor measurements) and A4 (the refusal, and "a host that would rather queue a save
than lose one passes two or more"); goal.md *Agents decide*, which gives the pool size to agents; the two
pinned runs of this session above. **Chosen:** a pooled copy for every save, 13 for the suite's scenario,
written as `(AutosaveLoadWarmUpTicks + AutosaveLoadMeasuredTicks) / AutosaveLoadSaveEveryTicks` so the rule
and not the number is what the code says.

### A copy's own first save had to stop costing its buffers
With a copy a save, every measured save is the first through its own copy, and a copy took its chunk writer,
its compressed buffer and its part writer on its first save. The pass then read **534,176 bytes allocated on
the writing thread for every one of the ten saves**, where the goal asks for the allocation per save to be
reported and T8 measured 32. `SnapshotWriter` now gives each pooled copy its buffers when it is built, by
writing that copy to `Stream.Null` once (`WorldSnapshot.PrepareToWriteAt`): a write and not the buffers one at
a time, because two of the three grow to sizes only this world's own save finds (the part writer to the ID
table's length, the chunk-hash array to the chunk count). Every save of the pass reports **32 bytes** again.
It also removes the wart the two earlier tests had to work around by warming a copy by hand, and costs a
writer one save of the world per pooled copy at load time, which the constructor's remarks now say.

### Evidence
- **Red first.** `TheSuitesAutosaveLoadScenario_PoolsACopyForEverySaveItsRunTakes` failed on the pool of two;
  `WriteOneSave_TheFirstThroughEachPooledCopy_AllocatesWhatALaterSaveOfThatCopyDoes` failed reading
  `312, 312, 312, 32, 32, 32` bytes over three pooled copies, and after the eager buffers reads 32 for all.
- `RunTick_WhileTheWritingThreadIsHeld_RefusesNoSaveAndWritesEveryOneOnceItIsLet` is the behaviour behind the
  rule, and deterministic: a run of the suite's shape at a small size whose save streams all wait on one gate
  the test holds, so the writing thread writes **nothing at all** through 130 ticks and 13 saves. It takes all
  13, refuses none, and writes all 13 once the gate is let go. With a smaller pool the saves asked for after
  the pool filled are lost, which is the CI failure exactly.
- **The fast check:** `GREEN in 65.6s`.
- **The full gate, locally:** `[ok] build 20.0s / [ok] tests (all) 486.2s / [ok] guard scan 5.8s` -
  **`GREEN in 512.2s`**, exit 0.

### Looked at, not only tested: the suite's own pass on this PC, Release
`dotnet econ.dll bench engine --json`, `engine:autosave-load`:

| What | Before (pool 2) | After (pool 13) | Budget |
|------|-----------------|-----------------|--------|
| Median tick | 1.721 ms | **1.739 ms** | 4 ms |
| 99th percentile | 2.543 ms | **2.419 ms** | 6.9 ms |
| Slowest tick | 4.013 ms | **4.471 ms** | 13.9 ms |
| Hitches | 0 | **0** | 0 |
| Bytes on the sim thread and the eight workers | 0 | **0** | 0 |
| Save ticks, the copy in them | 3.43 - 3.75 ms | **3.50 - 4.01 ms** | 13.9 ms |
| Background a save | 85.6 - 104.9 ms | **89.2 - 105.4 ms** | reported |
| Allocated a save on the writing thread | 32 B | **32 B** | reported |
| Saves written / refused | 13 / 0 | **13 / 0** | 13 / 0 |
| Collections over the 1,000 measured ticks | 0 / 0 / **0** | 0 / 0 / **0** | no generation 2 |
| Times the 32 MB grid was rehashed | 0 | **0** | 0 |
| Entities at the end | 100,000 | **100,000** | 100,000 |

`passes: true`, `failures: []`, against the committed baseline for this PC (median 1,728,800 ns, 99th
percentile 2,522,200 ns): **+0.6 % and -4.1 %**, no baseline re-recorded and no budget touched. The save
ticks are 70 to 260 µs slower than with two copies, which is the copy going into a cold buffer out of 475 MB
rather than alternating between two warm ones; it is a quarter of the 9.9 ms of room the maximum has.

Other scenarios of that same pass were over their budgets (`dmath`, `rng-draws`, `entity-ids`, `hash-load`,
and in an earlier pass `command-load` and `core-load-run-report`) - all pure-CPU scenarios, on a PC that at
the time held **31 build and test processes of other goals' sessions over 3.3 GB, a game, a VM and a browser**.
None is this task's: `autosave-load` passed in every one of those passes, and the full gate above is green.

### Notes for review this task added
None. No setting, golden, baseline, package or CI file changed, and no test was skipped, removed or renamed.
The six the check lists are T2's, T3's, T4's, T6's and T7's, each with its reason in the entries above.
`EngineSuite.AutosaveLoadWarmUpTicks`, `AutosaveLoadMeasuredTicks` and `AutosaveLoadSaving` went from
`private` to `internal` so the test can read the rule rather than restate the number; `Economicon.Cli` already
makes its internals visible to `Economicon.Cli.Tests` alone, so no declared public API moved.

### Follow-ups noticed (not tasks)
- Three fast tests tripped the 1 s limit in three runs of the quick check this session, each a different
  test in a different project (`ClearAndReadFrame_FrameAfterFrame_AllocatesNothing`,
  `MeasureEveryThread_OfAJobWhoseWorkersAllocate_...`, and both `On_ASmallTarget_...` render tests at 1.7 s),
  with the next run green and nothing changed. That is questions.md Q1's own evidence, now from a fourth
  session; it still waits on the owner.
- A process's affinity is not inherited by its children on Windows, and this session's job mask is
  `0xFFFFFFFFFFFF0000`, so pinning a `dotnet test` run to CI's core count means pinning the `testhost`
  process itself, to a mask inside the job's. Worth knowing for the next agent that tries to reproduce a
  hosted-runner failure here.
- `AutosaveLoad`'s warm-up saves all go to one shared stream while the measured ones get one each. With a
  copy a save the warm-up's three saves may still be in flight when the measured ticks start; they are
  written in order, so the report still pairs the right cost with the right save. Nothing to change, but the
  invariant "the warm-up's saves are written first" is now only true of the *order* they are written in.

## 2026-12-11, finish-goal: Adversary round 1

**Verdict: FIX FIRST.** One blocking finding, ten non-blocking notes, three risks. The reviewer ran the
full gate itself in a detached worktree of `a0aa439` (`GREEN in 753.6s`, 6 notes for review, each with its
reason already in progress.md) and re-ran `autosave-load` on this PC in Release on a quiet pass: median
1.981 ms, 99th 2.998 ms, maximum 4.936 ms, 0 hitches, 0 bytes on the sim thread, 13 saves written and 0
refused, no collections. CI on `40e8861` is green on all five jobs; the head differs from it only by
status.md. My own full gate this session: `[ok] build 29.7s / [ok] tests (all) 705.0s / [ok] guard scan 3.7s`
- **`GREEN in 738.5s`**, exit 0, the same six notes.

### Finding 1 (blocking): an archetype with no component at all is in no snapshot - **T12**

`ModuleBuilder.AddArchetype()` with an empty component set is legal (`EntityTables.cs:67` refuses a duplicate
component, not an empty set), and a mod reaches it in one line through the same public module API the engine
uses. Entities of such an archetype live only in the entity ID allocator: no store holds a row for them, so
`WorldSnapshot.Of` neither records them nor refuses the world, and `RestoreInto` leaves the world
inconsistent - `World.Entities.LiveCount` says they are alive while no table has their rows, and the next
tick's state hash diverges from the run the snapshot came from. The reviewer's probe (a one-store module
whose archetype has no components, spawning three entities over four ticks) restores with
`LiveCount` 3 in both worlds but the world's own query visiting 3 rows in the saved world and **0** in the
restored one, and a different hash on the tick after the restore.

This is the goal's own *Done when* for the whole-world snapshot - "A piece of state found later joins this
list and this test" - and progress.md records the piece as found three times during T4 ("T4 either refuses it
at build or records those rows itself") without either happening. It is also *Keep the goal the size it was
approved at*'s second case exactly: what the goal built is wrong for an input the goal's own use (a mod's
module) reaches, and the mechanism has no boundary on the one input it cannot handle. **T12 added**, with the
reviewer's probe as its acceptance test.

### Notes recorded, not tasks

Fixed in this session, no review round: status.md's health, which said `on-track` while Q1 waits for the
owner; the workflow doc's `slowed` covers a parked question, and it now says `slowed`.

Follow-ups for `m2-saves` or later, each true but outside what this goal's own use reaches:

- Crafted (not random) snapshot bytes can hold two components of one archetype claiming different row counts,
  or an allocator free list that disagrees with the component rows; stores are checked one at a time, so such
  a snapshot restores into an inconsistent world rather than being refused. T3's and T4's own follow-ups say
  so; nothing in the repo loads untrusted snapshots yet, and `m2-saves` and join-in-progress will.
- The snapshot fuzzer mutates the *compressed* stream, so nearly every mutation dies on the per-chunk hash:
  `SavedWorld`'s state parser and the store read-backs are reached only by valid input and their refusals rest
  on hand-written cases. A fuzzer over the plain chunk payload belongs with the above.
- Brotli's quality and window are constants in `SnapshotChunks` (A3); chunk size, interval, pool size and read
  limits are all passed in. Only the compression level needs a C# edit, which is `m2-saves`' work.
- A world whose queued-command count grows past a pooled copy's high-water mark allocates on the sim thread
  inside the tick (T7's own note: 108 KB, a 16 ms tick when first seen), and there is no public way to
  pre-size a pooled copy's command buffers other than taking a save at peak queue depth.
- `SavedWorld.Parsed` reads the ID table under `ByteLimits.DefaultCount` rather than the limits passed to
  `ReadFrom`; harmless today because the bytes present bound it.
- `World.FinalStateHash()` throws on a world restored but not yet ticked. Correct by design, but `m2-saves`
  and the control API will want a hash immediately after a load.
- Restoring into a world that has already run ticks - the ordinary "load a save while playing" case - holds
  (the reviewer probed it, and probed restoring into a world that had run past the snapshot's own tick: both
  give an identical hash trail), but no committed test covers it; every shipped continuation test restores
  into a never-ticked world.
- The full-size save (36 MB, 140 chunks) is round-tripped only by hand in T6's throwaway host; committed chunk
  round trips use small worlds and the bench pass writes its bytes to nowhere, so no test would catch a
  chunking defect that appears only at many chunks.
- The boundary copy is memcpy-bound and linear (the reviewer re-measured in Release: 32 MB 1.854 ms median /
  2.339 ms maximum, 128 MB 6.719 / 6.962, 288 MB 14.698 / 18.250), so the plain-copy design has about 4x
  headroom over the approved world before a 13.9 ms tick breaks. The epic's "different state layout" question
  returns at that size, not at this one - which is why *Owner decides*' question stayed unparked.
- The suite's `autosave-load` pools one copy a save (13 x 36.5 MB, about 475 MB for the pass), so the bench's
  memory grows with the save count rather than with the world. T11 justified and re-measured it.
- `econ bench engine --json` exits 1 on this PC because `diag-load`, `fixed-math` and `dmath`, all already on
  main, miss their budgets under load; `autosave-load` passed in that same pass.

### Where I read the finding differently

The reviewer notes that the shipped `scenarios/autosave-load.json` takes no autosaves, so plan.json's T10
phrase "with the autosave numbers in it" is not met even though goal.md's *Done when* wording is. That is
A6, decided and recorded in questions.md with its reason: the scenario file runs the world and claims its
grid, and the saves stay in `econ bench`, where the baseline and the budgets live. goal.md governs, A6 is the
owner's to reverse, and no task follows.

### Q1's evidence from a fifth session

Closing this session, the quick check went red on the 1 s fast-test limit with **nothing uncommitted and the
full gate green on the same commit fifteen minutes earlier**: `Advance_AfterARestoreMidRun_...(8,8)` at 1.1 s
and `Run_WithAGpuDriverSdlDoesNotHave_...` at 1.7 s. The next run, no change made, was
`[ok] build 6.9s / [ok] tests (fast) 12.3s / [ok] guard scan 3.3s` - **`GREEN in 22.5s`**. Two tests in two
projects, one of them a render test that cannot touch a snapshot: it is the machine, and it is Q1's question
exactly, now from a fifth session. Nothing changed in response - the limit is the owner's to raise.

Also checked while here: the reviewer's note that no committed test restores into a world that has already
run ticks is **right**. `Advance_AfterARestoreMidRun_...` and its slow-tier and full-size siblings name the
tick the snapshot was *taken* at; all three call `loading.Build(...)` and restore into a world that has
advanced nothing. The follow-up stands as written.

## 2026-12-11, T12: Entities of an archetype with no component at all

The adversary's blocking finding, fixed where the case is found: `ModuleBuilder.AddArchetype()` with an empty
component set now fails the world's load, so an entity whose row no store can hold never exists. Everything
else in the engine is unchanged.

### What changed

- `EntityTables.AddArchetype` refuses an empty component set with an `ArgumentException`, next to the
  refusals of a duplicate component and of another world's component. Thrown out of `IModule.Register`, the
  world's load boundary turns it into a `WorldLoadException` naming the module. The message says why (an
  entity of such an archetype would have a row in no store, so no snapshot could hold it and a restore would
  leave the world saying it is alive with nowhere to find its row) and what to do instead (give the archetype
  a component to mark it by, even a single byte).
- `ModuleBuilder.AddArchetype`'s `<exception>` doc says so, since that is the public call a mod makes.
- `tests/Economicon.Persistence.Tests/BareEntityModule.cs` is the adversary's probe world, committed and
  written the way a mod would write it: one table store, an archetype of no components, a query of no
  components, and a system that spawns one bare entity in each of the first three ticks and writes the number
  of rows its query visits into the table (so the rows change the state hash).
- `TradeModule` gained a query of no components, which visits every entity of every table whatever it holds,
  and `WorldLook.RowsVisitedBy` counts the rows a query visits. That is the measure the probe's failure shows
  up in, now asserted on a world that does restore.

### Decision: refuse an archetype with no component, or record its rows in the snapshot? (T12, 2026-12-11)

**Options:**
- **Refuse where the archetype is registered** (chosen). `EntityTables.cs:67` already refuses a duplicate
  component and another world's component there; an empty set joins them. Nothing is added to the snapshot,
  the world fails its load with the module named, and a mod that wants entities carrying no data gives the
  archetype a marker component: a `byte` column, 1 byte a row, which is already a supported component type
  (`ComponentLayout.BytesOf`). An empty struct is *not* a usable marker - `ComponentLayout.WhyNotHeld`
  refuses it, because C# gives it 1 byte of size and no field, so "it takes 1 bytes and its fields 0".
- **Record the rows in a new engine store.** At most one such table can exist in a world (archetypes of the
  same component set are one table, so all component-less archetypes share one), so this is one store holding
  a run of entity IDs. It still needs a byte form, a golden file, read-back refusals, a fuzz target, a
  hash-trail entry and an ID-table entry, and it would be a store of every world - 1 of the 5 stores of a
  small world - carrying rows that hold no value at all.
- **Derive the rows at restore**: the allocator's live IDs less every row the component stores restored are
  exactly the bare entities, in ascending ID order, which is row order. No new bytes, but it adds an
  O(slots) pass to every restore, it makes the restore order-dependent (the allocator and every component
  before the derivation), and it would turn a crafted snapshot whose allocator and component rows disagree
  into a world with extra bare entities instead of the refusal T3 and T4 give today.

**Sources:** the repo itself, read this session: `src/Economicon.Sim/EntityTables.cs` (`AddArchetype`,
`Restore`, `Build`), `src/Economicon.Sim/EntityCommands.cs:148` (every allocation pairs with a staged spawn
into a table), `src/Economicon.Sim/ComponentLayout.cs` (what a component may hold, and why an empty struct is
not it), `src/Economicon.Sim/WorldBuilder.cs:240` (the load boundary that names the module), and the probe
measured below. No external source: this is a question about this engine's own storage.

**Experiment (the adversary's probe, reproduced here).** With the refusal removed and `BareEntityModule`'s
world snapshotted after four ticks and restored into a world built from the same module:

| | saved world | restored world |
|---|---|---|
| live entities | 3 | 3 |
| rows its own query visits | 3 | **0** |
| state hash of the tick after the restore | 9213005255081890255 | **14783859322823690873** |

The same numbers the reviewer reported (3 live in both, 3 rows against 0, diverging hashes). With the refusal
in place the world is refused at its load and none of this can be reached.

**Chosen:** refuse where the archetype is registered. The input it refuses carries no information - an entity
with no component is nothing but an ID - and the fix for a mod is one component, while both ways of keeping
the rows add engine surface or a restore-time derivation for rows with no value in them. Nothing written to
disk depends on the refusal, so it can be dropped later and the rows kept instead without a format change
(questions.md A7).

**The invariant now holds by construction.** Every archetype has at least one component, every component's
byte form carries its rows' entity IDs (`EntityTables.Restore`), and every ID the allocator hands out pairs
with a staged spawn into a table (`EntityCommands.Apply`). So every live entity has a row some store's bytes
hold, and `World.Entities.LiveCount` and the tables agree after a restore. Round 2 corrected the stronger
wording this paragraph first carried ("no second route to a live ID without a row"): two routes outside this
goal's code still reach a live ID no table holds, and both are recorded as follow-ups below - a tick that
records more spawns than the world's entity bound allows (`EntityCommands.Apply` allocates an ID per staged
spawn before the tables take the batch, and nothing rolls the allocator back when the allocation throws), and
a restore into a world that registers the same stores but groups their components into different archetypes.
Neither makes a snapshot or a restore unfaithful - both reproduce exactly through a save and a load - which is
why neither is this goal's task.

### Evidence

- `pwsh -NoProfile -File scripts/check.ps1`: `[ok] build 15.1s / [ok] tests (fast) 27.0s / [ok] guard scan
  13.9s` - **`GREEN in 56.2s`**, with the same six notes for review as before this task (T2's goldens and the
  four declared public API files; none is this task's).
- `pwsh -NoProfile -File scripts/check.ps1 -Full` on this commit: `[ok] build 31.2s / [ok] tests (all) 559.0s
  / [ok] guard scan 3.3s` - **`GREEN in 593.6s`**, exit 0, the same six notes. The branch's CI run of the
  commit is in the next progress line.
- Tests: `Build_WithAnArchetypeOfNoComponents_FailsNamingTheModuleAndWhatToGiveItInstead`
  (`ArchetypeTableTests`, the refusal and its message),
  `Build_OfAWorldWhoseModuleSpawnsEntitiesOfAnArchetypeWithNoComponent_IsRefusedBeforeAnyTick`
  (`WorldSnapshotTests`, the adversary's probe world refused before a tick runs, so no snapshot and no
  restore happen), and
  `RestoreInto_AWorldBuiltFromTheSameModule_LeavesEveryLiveEntityWithARowTheWorldsQueryVisits`
  (`WorldRestoreTests`, the invariant the probe broke, on a world that does restore). The first two were red
  before the change - both threw nothing, and round 2 re-checked that deleting the refusal turns exactly those
  two red. The third was not: `TradeModule`'s archetypes all have components, so it passes with or without the
  refusal. It is a guard against a future restore that drops rows, and the 3-against-0 measure it uses is the
  one the probe table above fails on, but it is not a red-before test; the sentence here first claimed it was.
- One fast-check run before the green one went red on `Section_WrittenTwiceInOneProcess_HoldsTheSameLines` at
  1.0 s, a run-report logging test this task does not touch, green on the next run with nothing changed. That
  is Q1's question again, from a sixth session.
- Looked at, not only the tests: `econ run scenarios/core-load.json --json` in Release - `pass` true, 200 of
  200 ticks, 13 systems, 0 assertions failed, 0 errors, and a hash trail with a hash for every tick. Worlds
  whose archetypes have components (the scenario's four, one to three components each) build, run and hash as
  before; the refusal reaches only the empty set. The run folder it wrote was deleted after.
- No budget loosened, no baseline re-recorded, no test skipped, removed or renamed, and no setting, golden,
  package or CI file touched. No "Notes for review" line is this task's.

### Follow-ups noticed (not tasks)

- An archetype of no components is now impossible, so `ArchetypeTable` can no longer hold a row no component
  column backs. The read-back path still checks each store on its own, so a crafted snapshot whose component
  stores disagree about a table's row count restores into an inconsistent world; that is T3's and T4's
  existing follow-up, unchanged by this task, and `m2-saves` owns it.

## 2026-12-11, finish-goal: Adversary round 2

**Verdict: FIX FIRST**, on one finding that is not round 1's: round 1's blocking finding is **closed, not
moved**. The reviewer re-ran the full gate in its own detached worktree of `a278db7`
(`[ok] build 35.4s / [ok] tests (all) 448.1s / [ok] guard scan 5.1s` - **`GREEN in 488.6s`**, exit 0, the same
six notes for review), the whole bench suite in Release on a quiet pass (**24 passed / 0 failed**;
`engine:autosave-load` median 1.4977 ms, 99th 2.5099 ms, maximum 3.9782 ms, 0 bytes, 0 hitches, **0
collections of any generation**, 0 ns paused, 13 saves written, 0 refused, 36,524,845 bytes a save; against
its baseline median -13.4 %, 99th -0.5 %), and checked that `autosave-load`'s `finalStateHash`
`0x048840F5B07C2948` is byte-for-byte what progress.md recorded before T12, so no hash moved. My own full
gate this session on `a278db7`: `[ok] build 28.6s / [ok] tests (all) 426.2s / [ok] guard scan 12.8s` -
**`GREEN in 467.7s`**, exit 0, the same six notes.

Round 1's finding 1 held up under attack: the empty component set is refused at the only place an archetype
can be made (`EntityTables.AddArchetype` is the only `new Archetype(` site), thrown out of `IModule.Register`
and wrapped as a `WorldLoadException` naming the module; deleting the check turns exactly the two committed
behaviour tests red and nothing else; worlds whose archetypes have components build, run and hash as before;
and the advice the message gives a mod author works end to end (the reviewer's probe gave the archetype a
`byte` marker component and the world built, ticked, saved and restored with an identical state hash and rows
== `LiveCount` == 3).

### Finding (blocking, round 2's own): the no-collection budget is judged on the whole process

`AutosaveLoad` measures its collections as deltas of `GC.CollectionCount(2)`
(`src/Economicon.Cli/AutosaveLoad.cs:315-329`) and `Faults()` fails the scenario on any gen-2 collection in
that window (`AutosaveLoad.cs:188`). Those counters are **process-wide**, while the fast-tier test
`Bench_AnAutosaveLoadPass_ReportsItsCollectionsByGenerationAndWhatTheyPausedFor`
(`tests/Economicon.Cli.Tests/BenchAutosaveLoadReportTests.cs:128`) runs the pass **inside the NUnit host**, so
a gen-2 collection anything else in that process causes fails the pass and reddens the gate. The reviewer's
probe runs the committed pass unchanged while one unrelated thread allocates: exit code 1,
`gen0 41 gen1 41 gen2 41`, and in the JSON
`"failures":["test:autosave-load: the measured ticks saw 41 garbage collections of generation 2, where the
budget allows none."]` - while `"allocatedBytes":0` and `"savesRefused":0`. So the allocation number is
properly thread-scoped; the collection count and `collectionPauseNanoseconds` are not, and they are what fails
the scenario.

That is what reddened macOS on `6397dec` (CI run 48758789038), not a collection the autosave path causes: in
that same job the **outer** full run of the same test **passed**, and only the **nested** `check.ps1` inside
`PublicApiGateTests` - a second test host and a build on the same loaded runner, with the outer full suite
still in flight - saw `collectionsOfGeneration2` = 1. Same code, same machine, same job, two verdicts. The
nested gate already declines to judge the 1 s fast-test limit for exactly this reason ("The 1s fast-test time
limit is not judged: this gate runs nested inside another gate"); the gen-2 budget is still judged. It also
means the gate can go red on the owner's PC while he games, which the workflow calls wrong by construction.

**Parked as questions.md Q2, not fixed here.** Every way out either changes what the scenario fails on or
changes a test's expectation, and the workflow puts loosening a check or a budget with the owner whatever the
reason. Q2 carries the two options (judge the zero-collection budget only where the process is the bench, or
let the host say the process is shared and drop the budget there as the nested gate drops the 1 s limit) with
this evidence and a recommendation. Round 2 is the second round, so by the finish-goal rule no task is added:
the goal goes to the owner with the status **needs owner**.

### Notes fixed in this session, no further review round

- The T12 record's "**the invariant now holds by construction** ... there is no second route to a live ID
  without a row" was overstated: two routes outside this goal's code still reach a live ID no table holds (the
  two risks below). The paragraph now says so and names them.
- The T12 evidence said "Each was red before the change" of three tests. True of two;
  `RestoreInto_AWorldBuiltFromTheSameModule_LeavesEveryLiveEntityWithARowTheWorldsQueryVisits` passes with or
  without the refusal, because `TradeModule`'s archetypes all have components. Corrected in place.

### Follow-ups round 2 adds (not tasks)

- A tick that records more spawns than the world's entity bound allows leaves live IDs with no row, in
  `m1-entities`' code: `EntityCommands.Apply` allocates an ID per staged spawn and only afterwards hands the
  batch to the tables, so an `EntityIdAllocator.Allocate` that throws partway leaves the allocator holding IDs
  no table took, and nothing rolls it back. Probed at cap 32 (tick 0 spawns 4, tick 1 spawns 40): the throw,
  then `live 32, rows 4`, and a snapshot and restore reproduce that **exactly**, so nothing diverges - the 28
  orphan IDs are simply unreachable and the world sits at its cap. The rollback belongs with the entity
  allocator, not with snapshots.
- A restore into a world that registers the **same stores** but groups their components into **different
  archetypes** is accepted silently: the store IDs and per-store byte shapes match, nothing in the snapshot
  records the table layout, every per-store check passes, and `RestoreInto` returns without an exception
  (probed: saved world 5 live / 5 rows over two archetypes, restored world 5 live / 2 rows over one). goal.md
  hands module changes and migrations to `m2-saves`; this is the case `m2-saves` has to refuse.
- Because the snapshot records no archetype or table layout anywhere, `m2-saves`' "refuse a save whose modules
  changed" cannot refuse a module that regrouped the same components without adding to the frozen format.
  Worth knowing before the format ships.

### CI on the branch head

Red, for reasons outside this goal's code, and `gh run rerun` is not in the agent's allowed `gh` set, so the
re-run is the owner's:

- `48758789038` (`6397dec`): macos-latest only, the nested-gate gen-2 failure above; `compare-trails` then
  failed only because the macOS trail was missing. windows-latest, ubuntu-latest and native-aot green.
- `48834425098` (`a278db7`): windows-latest failed with a `System.TimeoutException` after 5 minutes inside
  `PublicApiGateTests.Check_WithAPublicApiChangeAndTheDeclaredApiUntouched_IsRedNamingTheSymbolUntilItIsReverted`,
  a test on `main` that this goal does not touch; macos-latest never acquired a hosted runner at all;
  ubuntu-latest and native-aot green. The reviewer measured the fast tier at the merge base (`GREEN in 44.8s`)
  against the head (`GREEN in 42.6s`), so this goal did not lengthen what that nested gate has to run.
- `48744756199` (an earlier commit of this branch) was green on all five jobs, and the full gate is green on
  `a278db7` on this PC twice over (mine and the reviewer's).
- `48840306809` (`2bc0585`, this session's finishing commit, watched to the end): **green on all five jobs** -
  windows-latest 20m17s, ubuntu-latest 19m19s, macos-latest 21m35s, native-aot 1m50s, and `compare-trails`
  agreeing that the four hash trails are the same bytes. So neither red above was this goal's code: macOS ran
  the same tests green with nothing changed, which is Q2's evidence, and the Windows nested-gate timeout did
  not recur, which is Q1's.

## 2026-12-11, Q2 answered: the collection budget is judged only under `econ bench`

- Owner answered Q2 with option 1 (judge the zero-generation-2 budget only where the process is the bench),
  so round 2's finding is closed. `AutosaveLoad.Faults()` no longer judges collections; the judgement is
  `AutosaveLoad.CollectionBudgetFaults(counts)`, a pure function of the reported counts, and only the suite
  `econ bench` builds (`BenchCommand.OfTheEnginesSuite`, `EngineSuite { AloneInItsProcess = true }`) adds it
  to the scenario's faults. A suite or pass built inside a test host reports the counts and is not judged on
  them. Test change, for that reason: `BenchAutosaveLoadReportTests`' collections test now asserts
  `collectionsOfGeneration2` is reported (non-negative) rather than zero; `AutosaveLoadCollectionBudgetTests`
  proves the bench's judgement still fails on 1 or 41 collections and passes on none. A test forcing a real
  collection inside a pass was not written: `GC.Collect` is banned (quality/BannedSymbols.txt), and allocating
  until one happens would sidestep the same rule. Gate: `check.ps1` `GREEN in 16.4s`.
- Q1 answered too (raise the fast-test limit to 3 s); `scripts/check.ps1` is a process file, so the
  orchestrator makes that change on `main`, not this branch.
