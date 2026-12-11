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
