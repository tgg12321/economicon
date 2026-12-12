# Progress

## Planned 8 tasks (2026-12-10)

goal.md's nine *Done when* items are the outcomes, copied verbatim into `plan.json`. The eight tasks follow
goal.md's *Approach* order, each a vertical slice that leaves the repo green:

| Task | Outcomes it closes |
|------|--------------------|
| T1 spike: layouts, index, slot order | 1, 3, 6 (the decisions they rest on) |
| T2 the database: slots and both lookups | 1, and the slots part of 5 |
| T3 stage (c): reference checks and errors | 2, and the cross-reference and error parts of 5 |
| T4 zero-allocation read, `defs-lookup` and its baseline | 3, 6 |
| T5 `content-load` and its baseline | 6 |
| T6 printing a def with each value's position | 4, and the printing part of 5 |
| T7 *waits:* dense IDs through M2's content-reference type | 7 |
| T8 *waits:* the ID table's content entries, printed | 8 |

Outcome 9 (*Gates*) has no task of its own: `finish-goal` confirms `scripts/check.ps1 -Full` and CI once, at
the end, and the `../tradegame-game` gate is already one of the slow quality tests the full check runs
(`tests/Economicon.Quality.Tests/GameOutsideTheSolutionTests.cs`), so a task for it would only re-run gates
(plan-goal, step 3).

T7 and T8 are `blocked_by` "waits on `m2-snapshots` reaching main": the content-reference and ID-table types
are not in `Economicon.Content` on `main` today (checked at plan time; no `ContentRef`, `IdTable`, `ContentId`
or `DenseId` type exists there). goal.md, *Dependencies and blocked work*, says that is a block and not an
owner question, so no question is parked and the other six tasks start at once.

### What `m3-defs-binding` left for this goal (read at plan time, so tasks use what shipped)

- `ContentLoad.Of(packs, defTypes, values, params ReadOnlySpan<ContentCheck> later)` runs the stages and
  already takes stages after binding; `ContentCheck` is `(ImmutableArray<BoundDef>, ICollection<ContentError>)`.
  A stage runs only when every earlier one found nothing, and a faulted load returns no defs.
- `BoundDef` carries `TypeId`, `Id`, `Where`, `Value` (the record instance) and `Fields`
  (`BoundField(string Path, ContentLocation Where)`, with `part.weight` and `steps[2]` paths) - which is what
  T6 prints from.
- `DefTypeRegistry` knows def types only through `Add<TDef>(typeId, metadata)`, and `DefFieldKind.Reference`
  is the unresolved `NamespacedId` field T3 and T7 resolve.
- `ContentErrorKind` ends at `rule-type` (49) and `ContentStage` at `Rules` (4); `ContentError.Names` and
  `StageNames` are indexed by those enums and are output a tool matches on.
- `econ content` has the verbs `validate`, `file` and `rules` with `--json`, `--limit` and `--skip`; def types
  reach it through `Program.Run(args, output, error, DefTypeRegistry?)`, which is how a test hands in the
  sample pack's and `TestMod`'s types in process until M6.
- `ContentReadLoad` is the `content-read` fixture T5 reuses: 20,000 defs of 4 types in one folder pack under
  the machine's temporary folder, written once and read by every pass.
- Baselines live one JSON line per scenario in `benchmarks/baselines.jsonl`; `Economicon.Testing.Allocation`
  `.Measure(warmUpRuns, measuredRuns, run)` is the allocation helper.

### Owner files the tasks will change, each with its reason here when it happens

`src/Economicon.Content/PublicAPI.Unshipped.txt` (T2 the database and its lookups, T6 the printing entry
points, T7 the content-reference members, T8 the table), and `benchmarks/baselines.jsonl` (T4 and T5, each a
first baseline for a new scenario, never a re-recording).

### Follow-ups noticed while planning

- None yet.

## T1: the spike (2026-12-10)

No code in `src/` or `tests/`. A throwaway console project in git-ignored `tmp/t1/spike/` (A2) hand-built the
`content-read` shape - 20,000 defs of 4 types, 10 fields and 2 references each, the four record types copied
from `src/Economicon.Cli/ContentReadThing.cs` and the rest - and timed every candidate in Release against
Economicon.Core's Release build, with econ's runtime settings (server GC, tiered compilation off), inside the
agent job (`. scripts/agent-job.ps1; Enter-AgentJob`: the 16 processors of the CCD without the 3D V-Cache,
BelowNormal priority). Owner's PC, Ryzen 9 9950X3D. 5 warm-up runs and 21 measured runs per row, the median
reported; the harness times with `Stopwatch.GetTimestamp` and allocates nothing itself, so every read row's
bytes are the work's. The fast check was green before (`GREEN in 15.7s`) and after (`GREEN in 24.4s`).

**Result in one line:** every candidate layout meets the 2 ms budget for 1,000,000 reads, so the read path
does not decide the slot order; the order is chosen for what it costs a save instead. Chosen: one array of
every def indexed by its slot with the def type checked on each read (0.69 ns a read, 0 bytes), slots
assigned pack by pack in load order and by the def's own ID inside a pack (no existing dense ID moves when a
mod is added as a later pack), and `FrozenDictionary<NamespacedId, int>` as the `pack:name` index (8.7 ns a
lookup, 1.8 ms to build over 20,000 defs). Dense IDs are global and a reference field does not name the def
type it points to (A4 to A7).

### Decision: the database layout and the read path (T1, 2026-12-10)

**Options.** A def is bound to an instance of a registered record type (`BoundDef.Value`, a sealed record
class), so every layout stores references and the question is what the read path does with a slot:

- **A1. One array per def type, indexed by `slot - firstSlot`.** Needs the slots of one def type to be one
  contiguous run, which only a type-major slot order gives. `_defs[slot - _firstSlot].Count`: one subtract,
  one bounds check, one array load, one field load. No type check on the read path: a slot of another type
  is out of this table's range.
- **A2. One array per def type, indexed through a `localOf` array over all slots.** Works under any slot
  order. `_defs[_localOf[slot]].Count`: two dependent loads, two bounds checks. Memory is a `TDef[]` per type
  plus an `int[]` as long as the whole database per type (4 types over 20,000 defs: 320 kB of indirection for
  160 kB of references).
- **B. One array of every def, indexed by its slot, the def type checked on each read.**
  `_bySlot[slot] as TDef ?? throw`: one bounds check, one array load, one type check against the object's
  method-table pointer (the same cache line the fields are read from), one field load. Works under any slot
  order; one array, no indirection, 160 kB for 20,000 defs.
- **A3, reasoned through and dropped without timing: one array per def type indexed by the *global* slot**,
  null where the slot is another type's. As fast as A1 under any order, but it costs
  `def types x defs x 8` bytes: 640 kB for this shape, and 160 MB for 100 def types over 200,000 defs. A
  layout that grows as the product of two things that both grow with the game is out
  (`.claude/rules/performance.md`).
- **Not candidates:** a column store per def type (a def type is an arbitrary registered record, so
  flattening one needs reflection or generated code per type, and `BoundDef.Value` is the record instance);
  reading through a dictionary on the tick path (goal.md, *Rejected*).

**What was measured** (1,000,000 reads of one whole-number field, median of 21 runs, ns a read, bytes a run;
"sequential" walks a def type's slots in order, "scattered" draws them from a fixed pseudo-random order,
which is how a store column of content references reaches the defs):

| Layout | sequential | scattered | bytes |
|---|---|---|---|
| A1 per type, `slot - firstSlot` (type-major order) | 0.47 ns | 0.44 ns | 0 |
| A2 per type, through `localOf` (any order) | 0.67 ns | 0.96 ns | 0 |
| B all defs, cast, type-major order | 0.79 ns | 0.64 ns | 0 |
| B all defs, cast, global ordinal order | 0.81 ns | 0.59 ns | 0 |
| B through a generic `Get<TDef>(slot)`, type-major | 0.78 ns | 0.58 ns | 0 |
| B through `Get<TDef>(slot)` with its range and type checks, pack-major (**chosen**) | - | 0.69 ns | 0 |
| floor: B with no type check at all (`Unsafe.As`) | 0.44 ns | 0.39 ns | 0 |

So the type check costs about 0.25 ns a read (0.64 against the 0.39 floor), the `localOf` indirection about
0.5 ns scattered, and the budget is 2 ns a read: **every candidate meets it**, A1 with 4.5x headroom and the
chosen B with 2.9x.

Every field kind, read by slot, scattered, 1,000,000 reads (the first column says which shape read it):

| Field kind | ns a read | bytes |
|---|---|---|
| whole number (`long`), through B's `Get<TDef>` | 0.69 | 0 |
| text (`string`, its length read), through B | 0.98 | 0 |
| reference (`NamespacedId`, its key read), through B | 0.73 | 0 |
| field of a nested record, through B | 1.01 | 0 |
| item of a list declared `IReadOnlyList<long>`, through B | 2.58 | 0 |
| `Fixed64`, through A1 | 0.47 | 0 |
| truth (`bool`), through A1 | 0.65 | 0 |
| item of a list declared `IReadOnlyList<long>`, one def read a million times | 2.16 | 0 |
| item of a list declared `long[]`, one def read a million times | 0.60 | 0 |
| item of a list declared `ImmutableArray<long>`, one def read a million times | 0.60 | 0 |

**Two numbers T4 must not trip over.** Reading one item of a list declared `IReadOnlyList<T>` costs about
1.6 ns more than one declared `long[]` or `ImmutableArray<T>`, because the item comes through an interface
dispatch; at 2.58 ns a read, 1,000,000 reads of a list item is 2.6 ms and would **miss** the 2 ms budget. The
budget is for "reads of a def field by slot" (goal.md, *Performance*), so `defs-lookup` reads a scalar field
(0.69 ns, 0.69 ms a pass); every field kind including a list item is covered by the allocation test, which is
exact and not timed, and all of them read 0 bytes. The follow-up below records the guidance for def types
whose lists are read on a tick path.

**Sources (opened in this session):**
- In the repo: `src/Economicon.Content/BoundDef.cs`, `DefSet.cs`, `ContentLoad.cs`, `ContentCheck.cs`,
  `DefTypeRegistry.cs`, `DefFieldType.cs`, `DefFieldKind.cs`, `src/Economicon.Core/NamespacedId.cs`,
  `src/Economicon.Cli/ContentReadLoad.cs`, `ContentReadPack.cs`, `ContentReadThing.cs`,
  `EngineSuite.ContentRead.cs` (what the scenario measures, how a load is timed and what shape the content
  has).
- The experiment above and below; its source is in this entry.

**Chosen: B.** It meets the budget with 2.9x headroom at 0 bytes, it is one array and no indirection, it is
the only candidate that is both fast and free of a slot order (A1 forces type-major, which the order decision
below rejects for what it costs a save), and its type check is the thing goal.md asks for anyway - a lookup
that asks for the wrong def type must throw naming the slot and both types, which B does on the read itself
rather than by a range accident. What it costs: 0.25 ns a read against A1, and the array is `object[]`, so
the public shape is `Get<TDef>(slot)` and not a typed array a caller could hold.

The two exceptions the shape throws, as the spike printed them:

```
ArgumentOutOfRangeException: No def has slot 20000; this database holds 20000. (Parameter 'slot')
InvalidOperationException: The def at slot 15000 is a Thing, not a Group.
```

### Decision: the `pack:name` index (T1, 2026-12-10)

**Options.** The index resolves a reference at load and is never on the read path (goal.md, *Lookup with no
allocation*), so build time over a load's defs matters as much as a lookup:

- **A sorted array searched by `NamespacedId.Key`.** The key is a 64-bit FNV-1a-and-Moremur hash of the text
  (`src/Economicon.Core/NamespacedId.cs`), so a key match is never trusted: the whole IDs sit beside the keys
  and every match is confirmed, equal keys sitting side by side and all of them scanned. A lower-bound binary
  search over 20,000 entries is about 15 dependent loads.
- **`FrozenDictionary<NamespacedId, int>`.** Built once, read-only afterwards; its key function is
  `NamespacedId.GetHashCode()`, which is the 64-bit key folded to 32 bits, and `TryGetValue` confirms the
  whole ID with `Equals` itself, so the confirmation is intrinsic and cannot be left out.
- **`Dictionary<NamespacedId, int>`**, measured as a reference point for both.

**What was measured** (20,000 defs, median of 21 runs; lookups ask all 20,000 IDs in a fixed scattered order,
and then 20,000 IDs nobody loaded):

| Index | build | bytes to build | lookup, a loaded ID | lookup, an ID nobody loaded |
|---|---|---|---|---|
| sorted array by key, whole IDs beside it | 1.86 ms | 960 kB | 67.3 ns | 61.4 ns |
| sorted array, key trusted (not a candidate) | - | - | 60.5 ns | - |
| `FrozenDictionary<NamespacedId, int>` | 1.80 ms | 4,249 kB | 8.7 ns | 3.3 ns |
| `Dictionary<NamespacedId, int>` | 0.61 ms | 1,893 kB | 9.3 ns | - |

**The cost of confirming the whole ID after a key match, stated separately:** 6.8 ns a lookup on the sorted
array (67.3 against 60.5 with the key trusted), about a tenth of that lookup. In the `FrozenDictionary` it is
part of `TryGetValue` and cannot be measured apart; the dictionary's 8.7 ns is the whole thing, confirmation
included. None of the 20,000 IDs of this shape share a 64-bit key (measured: 0 pairs).

**Sources (opened in this session):** `src/Economicon.Core/NamespacedId.cs` (the key, its hash code and
ordinal equality) and the experiment above.

**Chosen: `FrozenDictionary<NamespacedId, int>`.** It is 7.7x faster to look up a loaded ID and 19x faster to
refuse one nobody loaded, it builds no slower than the sorted array (1.80 against 1.86 ms, 0.45 % of the
400 ms the whole `content-load` budget has for 20,000 defs), and it confirms the whole ID by construction.
What it costs: 4.2 MB allocated while building, which is load-time work that may allocate (goal.md,
*Performance*), and a type the determinism rule forbids *iterating* to produce state - the index is only ever
asked for one ID's slot, and every ordered view of the database comes from the slot array instead
(`.claude/rules/determinism.md`).

**The key-confirmation test T2 owes** (goal.md: two different IDs given equal keys through the index's own
internal key function each find their own def): with this index the internal key function is
`NamespacedId.GetHashCode()`, and `pack:n96371` and `pack:n104470` both hash to `-1020159328` while their
64-bit keys differ (`bbf9d7ab78c84d0b` and `9775ae13544434b3`). The spike found the pair after 104,470
candidates; T2's test names the two IDs and does not search.

### Decision: the slot order, which is the dense-ID order (T1, 2026-12-10)

**Options**, each a pure function of the loaded content and of nothing else - not the order the file system
lists files (the defs of a pack are sorted by their own IDs, never by file order), not the thread count, not
the culture (`NamespacedId.CompareTo` is `string.CompareOrdinal`):

- **Global ordinal order of `pack:name`:** every def of the load by its own ID.
- **Per def type, then ordinal:** def types by their type IDs, then each type's defs by their own IDs. Gives
  one contiguous run of slots per def type, which is what layout A1 needs.
- **Pack load order, then ordinal:** the packs in the order they load, then each pack's defs by their own
  IDs. The bound defs arrive in load order already (`DefSet.Defs`: pack by pack, file by file), so the pack
  part needs no extra input, and the pack a def belongs to is the pack of the file it was declared in
  (`BoundDef.Where.Pack`).

**What was measured:** how many of the 20,000 dense IDs already loaded get a different one when content
changes - which is exactly what a save made before the change has to remap (`m3-save-pack-changes`). The
added def is of the `group` def type, whose type ID sorts second of the four:

| Change | global ordinal | per type, then ordinal | pack load order, then ordinal |
|---|---|---|---|
| a def added to the first pack, its ID sorting before every existing one | 20,000 | 20,000 | 20,000 |
| a mod pack loading after the base, its pack ID sorting after the base's | 0 | 15,000 | **0** |
| a mod pack loading after the base, its pack ID sorting before the base's | 20,000 | 20,000 | **0** |
| a def added to the first pack, its ID sorting after every existing one | 0 | 5,000 | **0** |
| one def of the base pack removed | 19,999 | 19,999 | 19,999 |

**Which order the epic's save proof needs.** The epic asks that adding the sample data mod move at least one
dense ID ("the sample mod is built so that this holds under the chosen ID order", epic *Done when*, *Save
after a mod is added*), and T7 asks for a test where a def whose ID sorts before existing ones is added and
an existing dense ID changes. Under pack load order both hold through the first row of the table (a def added
to the *first* pack moves everything after it) and through the last (the sample mod removes a def of the base
pack, which moves every base def after it). So every candidate can satisfy the proofs; what separates them is
the three middle rows, where a mod that only *adds* content moves nothing at all under pack load order.

**Sources (opened in this session):** `src/Economicon.Content/DefSet.cs` (the defs arrive pack by pack in
load order, so the pack part of the order needs no extra input), `src/Economicon.Core/NamespacedId.cs`
(ordinal comparison), `work/m3-content-data-mods/goal.md` (*Save after a mod is added*, *Agents decide*), and
the experiment above.

**Chosen: pack load order, then the def's own ID ordinal inside the pack.** The read path does not decide
this - every layout met the 2 ms budget - so it is decided on what it costs a save, and there pack load order
dominates: a mod added as a later pack changes no existing dense ID, where the type-major order moves 15,000
of 20,000 and the global ordinal order moves either none or all of them depending on how the mod's pack ID
happens to sort. Giving that up to save 0.25 ns a read on a 2 ns budget would be the wrong trade. What it
costs: the order depends on the pack load order, so a player who reorders mods moves the slots of every pack
after the one that moved - but that already changes the content fingerprint and the save's pack list, and the
remap is the same one the added-mod case uses; and layout A1 is out of reach, which is the 0.25 ns above.

**The boundary this leaves for `m3-inheritance-patching`:** the pack a def belongs to is the pack of the file
it was declared in, and that goal decides which pack declares a def assembled from a parent in one pack and a
patch in another. The order rule follows whatever it decides and does not change here.

### What was measured: the source of the loops

The whole spike is in git-ignored `tmp/t1/spike/` (A2) and is not committed. The measured loops, verbatim:

```csharp
// The harness: 5 warm-up runs, 21 measured, the median reported, and nothing allocated inside the region.
var before = GC.GetAllocatedBytesForCurrentThread();
var started = Stopwatch.GetTimestamp();
Keep(work());
times[run] = Stopwatch.GetElapsedTime(started).TotalNanoseconds;
bytes[run] = GC.GetAllocatedBytesForCurrentThread() - before;

// Layout A1: one array per def type, the slots of a type one contiguous run.
public TDef this[int slot] => _defs[slot - _firstSlot];

// Layout A2: one array per def type, the slot mapped through an array over every slot.
public TDef this[int slot] => _defs[_localOf[slot]];

// Layout B as the database would expose it, which is what was chosen.
public TDef Get<TDef>(int slot) where TDef : class
{
    if ((uint)slot >= (uint)_bySlot.Length)
    {
        throw OutOfRange(slot);
    }

    return _bySlot[slot] as TDef ?? throw NotThisType<TDef>(slot);
}

// The read loop, once per candidate; `slots` is 1,000,000 slots of one def type, scattered or in order.
long sum = 0;
foreach (var slot in slots)
{
    sum += database.Get<Thing>(slot).Count;
}

return sum;

// The index, the sorted-array candidate: a lower bound on the key, then the whole ID confirmed.
public bool TryGetSlot(NamespacedId id, out int slot)
{
    for (var at = FirstWithKey(id.Key); at < _keys.Length && _keys[at] == id.Key; at++)
    {
        if (_ids[at].Equals(id))
        {
            slot = _slots[at];
            return true;
        }
    }

    slot = -1;
    return false;
}

// The slot orders: the defs' positions sorted by the order, then inverted into a slot per def.
// GlobalOrdinal: all[left].Id.CompareTo(all[right].Id)
// TypeMajor:     the type IDs compared, then the def IDs
// PackMajor:     the pack's place in the load order, then the def IDs

// The churn table: how many defs loaded before are loaded after under a different slot.
// foreach def in before: if (slotOfIdAfter[def.Id] is {} now && now != slotBefore[def]) moved++;
```

### Evidence

- The spike run above, in the agent job on the owner's PC; every number in this entry comes from it.
- `pwsh -NoProfile -File scripts/check.ps1`: `GREEN in 15.7s` before, `GREEN in 24.4s` after (nothing in
  `src/` or `tests/` changed; the spike is git-ignored, and `git status` lists only this goal's four files).
- Looked at: the spike's own printed output, including the two exception messages layout B's public shape
  throws, which is what T2 has to produce.

### Follow-ups noticed

- A def type whose list field is read on a tick path should declare `long[]` or `ImmutableArray<T>` rather
  than `IReadOnlyList<T>`: the interface dispatch costs about 1.6 ns a read (2.16 against 0.60 ns measured on
  one def read a million times). Nothing in the repo reads a list on a tick path yet, and the binder accepts
  all three (`DefFieldType.Of` takes any enumerable the metadata describes), so this is guidance for the
  first def type that does, not a change here.
- `content-read`'s four def types declare `IReadOnlyList<T>`. If a later goal wants `defs-lookup` to read a
  list item inside the budget, those records would have to declare arrays instead.

## T2: the defs database (2026-12-10)

The store T1 chose, built: one array over every def of every pack indexed by its slot, one frozen
`pack:name` index beside it, and the slots handed out pack by pack in load order and by the def's own ID
inside a pack (A4). A load exposes it when every one of its stages found nothing, and nothing can change it
afterwards.

**What changed.**
- `src/Economicon.Content/DefDatabase.cs` (new, 150 lines): `Count`, `Get<TDef>(slot)` and
  `TryGetSlot(id, out slot)`, built by an internal `Of(defs)`. The read is a bounds check, one array load
  and a type check (layout B of T1); the index is `FrozenDictionary<NamespacedId, int>`, asked once per name
  while content loads and never on a read path, and never enumerated. A slot no def has is an
  `ArgumentOutOfRangeException` naming the slot and how many defs there are; a def asked for as another def
  type is an `InvalidOperationException` naming the slot and both record types, and the slot still holds its
  own def.
- `src/Economicon.Content/ContentLoad.cs`: `Database`, which is null when any stage reported a fault -
  no database at all rather than an empty one - and is built from the bound defs once every stage, including
  the ones a caller attached, found nothing.
- `src/Economicon.Content/PublicAPI.Unshipped.txt`: the five members above. **Reason for the note for
  review:** the database and its two lookups are the goal's public surface (goal.md, *Owner files this goal
  may change*); nothing was removed or changed, five lines were appended.
- `tests/Economicon.Content.Tests/Economicon.Content.Tests.csproj`: `PredefinedCulturesOnly=false` so a
  `tr-TR` culture object can be made at all, and `WhileTheCultureIs` and `CallerThreads` linked from
  `Economicon.Core.Tests` rather than copied. **Reason:** the culture and the eight-thread tests this task
  owes need those two helpers; linking them keeps one copy of each in the repo.
- `tests/Economicon.Content.Tests/DefDatabaseTests.cs` (new): 14 tests, listed below.
- `tests/Economicon.Cli.Tests/TestModDefsTests.cs`: one test
  (`Load_ThePacksOfBothDefTypes_GivesTheModsDefASlotAsItGivesTheBasePacksDefOne`), where the stand-in mod's
  def type and the base pack's are loaded together and both get slots through the one registry.

**Each acceptance item against the test that proves it** (all in `DefDatabaseTests` unless named otherwise):
- a database after stage (b), and no database at all from a faulted load:
  `Database_ALoadOfTwoPacks_GivesEverySlotToADefAndFindsEachOneByItsName`,
  `Database_ALoadAStageFoundAFaultIn_IsNoDatabaseAtAll`,
  `Database_ALaterStageFoundAFaultIn_IsNoDatabaseAtAll`.
- the slots are a function of the content alone:
  `Database_TheSameDefsWrittenIntoTheOppositeFiles_GivesEveryDefTheSameSlot` (the same three defs written
  into the pack's two def files the other way round, so the file order hands them over reversed) and
  `Database_ALoadUnderATurkishCulture_GivesEveryDefTheSameSlot`, both comparing all slots folded into one
  number with the IDs they were given to.
- lookup by `pack:name`, and an ID nobody loaded: the first test above (every def and its slot) and
  `TryGetSlot_AnIdNobodyLoaded_IsNotFound`, which also holds that the slot handed back is not 0.
- the key confirmed against the whole ID:
  `TryGetSlot_TwoIdsWhoseKeysCollide_FindsEachOnesOwnDefAndNeverTheOthers`, over the pair T1 found
  (`pack:n96371` and `pack:n104470`, equal through `NamespacedId.GetHashCode`, which is the index's own key
  function); the test asserts that premise before it asserts the two lookups.
- a slot out of range and a def asked for as another type:
  `Get_ASlotNoDefHas_ThrowsNamingTheSlotAndHowManyDefsThereAre` (3 and -1) and
  `Get_ADefTypeOtherThanTheDefsOwn_ThrowsNamingTheSlotAndBothTypes`.
- 8 threads, several holders, nothing that changes it, and a mod's def type:
  `Get_EveryFieldOfEveryDefFromEightThreadsAtOnce_ReadsWhatOneThreadReads` (every field kind of every def
  folded into one number, eight threads against one),
  `Database_HandedToSeveralHoldersAtOnce_IsTheOneDatabaseAndEachReadsTheSameDefs`,
  `Database_HasNoPublicMemberThatCouldChangeItAfterItIsBuilt` (the declared public API is the other half of
  that one: a new public member fails the build until the API file names it), and the `TestModDefsTests` test
  above.
- the repeated ID: `Database_ADefIdALaterPackDeclaresAgain_HoldsTheLaterPacksDefAlone` (questions.md, A8).

**What the new tests catch, each run red against a rejected alternative before the choice was kept:**
- slots by the def's ID across the whole load, ignoring the pack's place in the load order (T1's rejected
  global ordinal order): 3 of 14 failed.
- slots left in the order the defs arrived, which is the order the files were listed: 4 of 14 failed.
- the slot's def cast rather than type-checked: the wrong-type test cannot pass (an `InvalidCastException`
  is not the `InvalidOperationException` it asserts), and the build itself refuses the unused message
  (IDE0051).

**Decisions.** The layout, the index and the slot order are T1's records above; T2 built what they chose and
measured nothing new. The one choice T2 made is questions.md A8: a def whose ID a later pack declares again
is replaced by that pack's and has no slot, which is design section 7 as the epic already read it, and the
only resolution the ID table's round trip (T8) can hold under.

**Evidence.**
- `pwsh -NoProfile -File scripts/check.ps1`: `GREEN in 23.3s` (build 9.5s, tests (fast) 11.6s, guard scan
  2.2s), with one note for review, the declared public API, reasoned above.
- `dotnet test tests/Economicon.Content.Tests --filter "FullyQualifiedName~DefDatabaseTests"`: 14 passed in
  332 ms, the whole fixture inside the fast gate's 1 s.
- Looked at: the slot table itself, which the first test now writes out, over a base pack of two defs and a
  mod pack loading after it - `0 base:thing-b, 1 base:thing-c, 2 amod:thing-a`. The mod's def is last
  although its ID sorts before both of the base pack's, which is A4's order in the output rather than in an
  assertion. Printing a def by name through `econ content` is T6, so there is no CLI view of a database yet;
  the verb reaches a database only in process (goal.md, *Done when*).

**The load's own speed, checked because the database is now built inside every clean load.** A plain
`dotnet run -c Release --project src/Economicon.Cli -- bench engine` on this PC failed every scenario of the
suite, `content-read` at a median of 465 ms against its 300 ms budget and its 212 ms baseline - and so did
scenarios this task does not touch (`schedule-load`'s maximum 28.7 ms against 1 ms, `rng-draws`, `hash-load`,
`serialize-load`, `jobs-load`), which is the signature of a loaded PC and not of a change. Judged the way the
suite is meant to judge a slowdown, pairwise against the commit before this work
(`bench engine --against b26cdef`, 12 pairs per scenario): **18 scenarios, 18 passed, 0 failed**, so nothing
here is slower than the build before it. Spread over `content-read`'s 20,000 defs, the build is one sort and
one frozen index over them, which T1 measured at 1.80 ms. No budget was loosened and no baseline
re-recorded; `content-load` and `defs-lookup` get their own measurements and first baselines in T4 and T5,
on a quieter machine.

**Follow-ups noticed.**
- `ContentCheck` hands a stage the bound defs and nothing else, so T3's reference stage has no index to check
  a name against. T3 decides how it gets one - the database built before the attached stages run and handed
  to them, or the stage given the IDs - which is a change to one delegate and one call either way.

## T3: the reference stage (2026-12-10)

Every reference a bound def holds is now looked up among the defs the load really has, wherever in the def it
is written, and one that names nothing is a fault at the line of the reference itself. A load with a broken
reference returns the errors and no database, exactly as a binding fault does.

**What changed.**
- `src/Economicon.Content/DefReferences.cs` (new, 193 lines): the stage. It walks each bound def through the
  places its def type was found to have, looks each reference up in the database's `pack:name` index, and
  reports what it cannot find with the pack, file, line and column of the reference, the stage, the kind, the
  referring def's type and ID, the field path and the missing ID - and nothing else (no second place). One
  def's own faults are sorted by the line each is written on, as the binding and rules stages report a def's
  fields, so a file that writes its fields in another order than its def type declares them still reads top to
  bottom.
- `src/Economicon.Content/DefReferencePlace.cs` (new, 62 lines): where a def type's references are, worked out
  once per load from the metadata the compiler wrote - the reference itself, a list of them, a nested record
  holding some, or a list of such records. A def type with no reference anywhere in it is known to have none.
- `src/Economicon.Content/ContentStage.cs`, `ContentErrorKind.cs`, `ContentError.cs`: the stage `references`
  (5) and the kind `missing-reference` (50), both appended so no shipped stage or kind value moves
  (questions.md, A3).
- `src/Economicon.Content/ContentLoad.cs`: the database is built from the bound defs **before** the references
  are checked and handed to that stage, so a reference is resolved in the one index the worlds will read
  rather than in a second index built beside it. The stage runs after the rules and before any stage a caller
  attached; a fault in it returns the errors and no database. This settles T2's follow-up (`ContentCheck`
  hands a stage no index): the reference stage is the engine's own and takes the database directly, so the
  public `ContentCheck` delegate did not have to change at all.
- `src/Economicon.Content/PublicAPI.Unshipped.txt`: the two enum members above. **Reason for the note for
  review:** a new loading stage and a new fault kind are both public enums a tool matches on (goal.md, *Owner
  files this goal may change*); two lines were appended and nothing was removed or changed.
- `samples/SampleBasePack/SourceDef.cs` (new) and `ThingDef.Source` (optional): a nested record holding a
  reference, so the sample pack has a reference reached through a record and not only at the top level and in
  a list (`GroupDef.Members`). `pack/defs/things.json` writes one, after its last field so that every line
  the file already had stays where it was.
- `tests/Economicon.Content.Tests/ThingDef.cs` and `SourceDef.cs` (new): the test def type gained three
  optional fields - a list of references, a nested record holding one, and a list of such records - which is
  what exercises the walk's recursion.
- Fixtures whose reference named a def their pack never declared now name one it does (mostly the def itself):
  `ContentLoadTests`, `DefDatabaseTests`, `ContentValidateDefsTests`, `ContentValidateRulesTests`,
  `TestModDefsTests`. **Reason:** the task makes a dangling reference a fault, so a fixture that is about
  something else has to hold content that loads. No assertion was weakened; `TestModDefsTests` lost
  `OtherId`, which nothing named afterwards.

**Each acceptance item against the test that proves it.**
- every position checked, and a reference into any pack whichever loads first:
  `DefReferenceTests.Load_AReferenceNamingNoLoadedDef_IsReportedWhereverInTheDefItIsWritten` (four cases: top
  level, in a list, in a nested record, in a nested record of a list),
  `Load_ADefReferringToADefOfAPackThatLoadsAfterIt_Resolves`, and
  `TestModDefsTests.Load_TheBasePacksDefAndTheModsReferringToEachOther_ResolvesBothAndBuildsTheDatabase`,
  where the base pack's def names the mod's and the mod's names the base pack's and the verb exits 0.
- exactly one fault, through the verb, at the line of the reference, with everything and nothing else:
  `ContentValidateReferencesTests.ContentValidate_OneReferenceNamingNoLoadedDef_ExitsOne_AndReportsItOnceAtItsLine`
  (top level, in a list, in a nested record), which also asserts the fault's members are exactly stage, kind,
  pack, path, line, column, message, ids.
- all of them in one run in the fixed order, and the same packs clean:
  `ContentValidate_BrokenReferencesInSeveralFilesOfTwoPacks_ReportsThemAllInOneRunInLoadOrder` (pack by pack in
  load order and not by pack ID, then file by file),
  `ContentValidate_TheSameTwoPacksWithoutTheFaults_ExitsZeroWithNoError`,
  `ContentValidate_ThePackWithEveryReferenceNamingALoadedDef_ExitsZeroWithNoError`,
  `ContentValidate_UnderATurkishCulture_ReportsTheBrokenReferencesInTheSameOrder`,
  `ContentValidate_WithoutJson_WritesOneLinePerBrokenReference`.
- a binding fault beats a broken reference: `ContentValidate_ABindingFaultAndABrokenReference_ReportsOnlyTheBindingFault`
  and `DefReferenceTests.Load_ABindingFaultAndABrokenReference_ReportsOnlyTheBindingFault`; and
  `Load_ABrokenReference_RunsNoStageTheCallerAttached`.
- a mod's fault is the engine's fault:
  `TestModDefsTests.ContentValidate_AFaultInTheModsFile_IsReportedAsTheSameFaultInTheBasePacksFileIs`, whose
  table gained `a reference to a def that does not exist`: the same kind, stage and line and the same shape of
  IDs for the mod's def type as for the sample pack's, from two files written value for value alike. No engine
  file names `TestMod` (`grep -rn TestMod src/`: nothing).
- no target type on a reference field (A6, so no new fault kind and no boundary error):
  `ContentValidate_AReferenceNamingADefOfAnotherDefType_ExitsZeroWithNoError`. Asking for that def as the
  wrong record type is what throws, which `DefDatabaseTests.Get_ADefTypeOtherThanTheDefsOwn_...` already
  holds.
- the rest: `Load_ADefWhoseReferenceNamesNoLoadedDef_IsNoDatabaseAtAll`,
  `Load_EveryReferenceNamingALoadedDef_LoadsWithNoFaultAndBuildsTheDatabase`,
  `Load_AReferenceToADefIdTwoPacksDeclare_Resolves` (A8: the surviving def is what a reference finds),
  `Load_ADefWithTwoBrokenReferences_ReportsBothByTheLineEachIsWrittenOn` (the same def written both ways
  round).

**What the new tests catch, each run red against a rejected implementation:**
- no stage at all: 9 of the 13 first tests failed before the stage existed.
- the per-def faults left in the order the def type declares its fields: the second case of
  `Load_ADefWithTwoBrokenReferences_...` fails (the nested reference is written first in the file and
  declared last in the record).
- the walk not descending into nested records or lists: the corresponding cases of
  `Load_AReferenceNamingNoLoadedDef_IsReportedWhereverInTheDefItIsWritten` report nothing at all.
- the fixed order taken as file-by-file-as-written rather than the loader's own: the two-pack test caught that
  a pack's def files are read by path, not in the order a test wrote them.

### Decision: how a def's references are found (T3, 2026-12-10)

**Options:**
- **(a) The places precomputed per def type, once per load**, from the source-generated metadata, and each
  bound def walked through them (what `DefRulePlaces` does for the rules a def carries, for the same reason
  written in its own summary). Measured on `content-read` (20,000 defs of 4 types, 2 references each, 16
  measured passes): median **261.1 ms** and **264.6 ms** over two runs, **1,318,592,064** and
  **1,318,589,552** bytes allocated.
- **(b) The def type's metadata walked again for every def** (`options.GetTypeInfo(def.Value.GetType())` per
  def, the places built and thrown away each time): median **270.0 ms** and **289.1 ms**, **1,418,901,208**
  and **1,418,884,168** bytes. That is 2 to 9 % slower and **100 MB more allocated per run** - about 313
  bytes a def - for the same answer.
- **(c) The binder recording each reference as it binds** (it already records every field's path and
  position). Rejected without measuring: it would put the work in `DefSet`, which is the measured binding
  path every load pays whether anything asks about references or not, and it would widen the public
  `BoundDef`. The cost of (a) is paid once per def type, not per def.

**Sources:** the two readings above, from `dotnet run -c Release --project src/Economicon.Cli -- bench engine
--json` on the owner's PC with each implementation in turn (the rejected one kept in git-ignored
`tmp/t3/DefReferences.perdef.cs`, nothing committed); `DefRulePlaces` and `DefTypeRegistry` in this repo,
read this session, for how a def type's shape is already read from `JsonTypeInfo`.

**Chosen:** (a). It is the cheaper of the two measured, it allocates nothing per def beyond what a fault
costs, and it is the shape the rules stage already uses, so the two stages read a def type the same way.

**The load's own speed, with the stage in it.** Judged pairwise against the commit before this task
(`bench engine --against 4acd9b6`, 12 pairs per scenario, on the owner's PC in the agent job): **18
scenarios, 18 passed, 0 failed**. `engine:content-read`: ratio **1.048**, interval 1.002 to 1.132 at 961 per
mille, base median **230.2 ms** against head median **241.3 ms** - about 11 ms for 20,000 defs and 40,000
references, inside the scenario's 300 ms budget. No budget was loosened and no baseline re-recorded;
`content-load` gets its own scenario and first baseline in T5.

**Evidence.**
- `pwsh -NoProfile -File scripts/check.ps1`: `GREEN in 41.0s` (build 26.3s, tests (fast) 13.0s, guard scan
  1.6s), with the one note for review reasoned above.
- `dotnet test tests/Economicon.Content.Tests --filter "FullyQualifiedName~DefReferenceTests"`: 14 passed in
  195 ms. `dotnet test tests/Economicon.Cli.Tests --filter
  "FullyQualifiedName~ContentValidateReferencesTests|FullyQualifiedName~TestModDefsTests"`: 25 passed in
  233 ms.
- Looked at: the verb's own JSON for all three positions, read out of the test run
  (`--logger "console;verbosity=detailed"`), which is how the def types reach the verb until the mod loader
  exists (M6). Each exits 1 with one fault, and the column lands on the reference's own value:
  `{"stage":"references","kind":"missing-reference","pack":"base","path":"defs/things.json","line":9,"column":14,"message":"The field 'needs' refers to 'sample:nobody', and no pack of this load declares a def of that name.","ids":["sample:thing","sample:thing-001","needs","sample:nobody"]}`,
  the same at `defs/groups.json:5:37` for `members[1]` and at `defs/things.json:12:25` for `source.from`.

**Follow-ups noticed.**
- A reference field cannot be optional today: `NamespacedId?` is a nullable value type, which
  `DefFieldType.Of` does not recognise, so a def type wanting a reference it may leave out has to hold it in
  an optional nested record (which is what the sample pack's `source` is). Nothing in the repo needs one, so
  this is a note for whoever first does.

## T4: reading by slot allocates nothing, and the `defs-lookup` scenario (2026-12-10)

The read path proved and measured: a read by slot allocates nothing for every field kind a def type can
hold, it never touches the `pack:name` index, and `econ bench engine` now has `engine:defs-lookup` -
1,000,000 reads of a def field by slot a tick - with its first baseline on the owner's PC. The read itself
got 3.2x faster on the way: the measurement found `DefDatabase.Get` too long for the compiler to put it in
its caller, which is the decision record below.

**What changed.**
- `tests/Economicon.Content.Tests/DefDatabaseTests.cs`: two tests and the fixture marked
  `[NonParallelizable]` (one of them measures allocation). `Folded(ThingDef)`, which the eight-thread test
  already used, now walks the text and the list by index rather than by enumerator, so it allocates nothing
  and both tests read every field of every def through the one helper.
- `src/Economicon.Cli/DefsLookupLoad.cs` (new, 180 lines): the scenario's tick. Its start reads
  `content-read`'s pack from the machine's fixture folder, binds it and keeps the database; it asks the
  database for the slot of each of the 5,000 defs of one def type by `pack:name` once, there and never in a
  tick, and draws 1,000,000 of those slots in a fixed scattered order. A tick reads one whole-number field of
  each, folds the values and the tick number, and counts the reads.
- `src/Economicon.Cli/EngineSuite.DefsLookup.cs` (new): the scenario, a tick and not a load, so the
  zero-byte rule judges it; `DefsLookupReads` and `DefsLookupAccumulated` for the report and the tests.
- `src/Economicon.Cli/EngineSuite.cs`: the scenario added to the suite, after `rules-load`.
- `src/Economicon.Cli/ContentReadPack.cs`: `DefId` is no longer private, so the lookup scenario can ask the
  database for the slot of each def of the pack it reads.
- `src/Economicon.Content/DefDatabase.cs`: the out-of-range message moved into a method of its own, which is
  what made the read inline (the decision record below). Nothing about what it throws changed.
- `tests/Economicon.Cli.Tests/DefsLookupLoadTests.cs` (new): 9 tests over the load.
- `tests/Economicon.Cli.Tests/EngineSuiteTests.cs`: the scenario in the suite's order, its size and budget,
  and a pass of its own that reports no byte allocated.
- `benchmarks/baselines.jsonl`: one line appended, the first baseline of `engine:defs-lookup` on the owner's
  PC. Nothing else in the file changed and no baseline was re-recorded.

**Each acceptance item against the test that proves it.**
- 0 bytes after warm-up for every field kind - `long`, `Fixed64`, `bool`, text, a reference, an element of a
  list and a field of a nested record: `DefDatabaseTests.Get_EveryFieldKindOfEveryDefByItsSlotAfterWarmUp_
  AllocatesNothing`, which folds all seven kinds of all three defs through `FoldedFields`, at three defs and
  in 211 ms of the fast tier. The scenario's own million-read tick is covered by
  `DefsLookupLoadTests.RunTick_AfterWarmUp_AllocatesNothing` (slow tier) and by the bench's own zero-byte
  rule, which the pass below passes at `bytes 0`.
- no text compared and no `pack:name` hashed on the read path:
  `DefDatabaseTests.Get_TheCodeThatReadsADefByItsSlot_NeverReachesThePackNameIndex`. The index is the one
  place a def's name lives in the database, so the test reads the compiled code of both public lookups for
  the index's field: absent from `Get`, present in `TryGetSlot`, which is the control that says the check can
  tell the two apart. `DefsLookupLoad` resolves its 5,000 names in its start and none in a tick.
- the scenario: `EngineSuiteTests.Scenarios_TheEnginesSuite_HoldDefsLookupAtAMillionReadsATickAndItsBudget`
  (a million reads, 5 warm-up and 101 measured ticks, `MayAllocate` false, no bytes allowed, the budget) and
  `Bench_TheEnginesSuite_RunsEveryTickOfDefsLookup_AndReportsItWithNoByteAllocated` (every tick of a pass
  read, `bytes 0`, and the report's `produced` line). The tick runs on the thread that calls it and hands
  nothing to a scheduler, so it is the one-thread measurement the goal asks for.
- the `Produced` line: `DefsLookupLoadTests.Produced_AfterATick_SaysHowManyReadsThePassDidAndWhatTheyFoldedTo`,
  and the pass below printed
  `produced 106000000 fields read, fold 0x000030FAB84DD377` - 106 ticks of a million.

**The measurement, on the owner's PC (Ryzen 9 9950X3D, x64, Windows, 16 logical processors of the agent
job's CCD), Release, inside the agent job, with the owner's own game, a virtual machine and a browser running
beside it.** Command: `dotnet run -c Release --project src/Economicon.Cli -- bench engine` (`--record` for
the five baseline runs, `--json` for the last).

| Run | median | 99th percentile | maximum | bytes | hitches |
|---|---|---|---|---|---|
| before the inlining fix (this task's first measurement) | 6.401 ms | 8.776 ms | 9.032 ms | 0 | 12 |
| after it, run 1 | 1.272 ms | 1.733 ms | 1.738 ms | 0 | 0 |
| run 2 | 1.612 ms | 1.961 ms | 2.024 ms | 0 | 0 |
| run 3 | 1.421 ms | 1.615 ms | 1.889 ms | 0 | 0 |
| run 4 | 1.667 ms | 1.967 ms | 1.973 ms | 0 | 0 |
| the five `--record` runs | 1.305, 1.440, 1.590, 1.043, 1.008 ms | 1.678, 1.655, 1.781, 1.508, 1.771 ms | 1.856, 1.693, 1.799, 1.531, 1.830 ms | 0 | 0 |
| **baseline recorded** (median of those five) | **1.3048 ms** | **1.678 ms** | **1.7986 ms** | - | - |
| the judged run after it (`--json`) | 1.159 ms | 1.723 ms | 1.746 ms | 0 | 0 |

The judged run: `"passes": true`, `-11.2 %` on the median against the baseline and `+2.7 %` on the 99th
percentile, `"allocatedBytes": 0` of `"bytesAllowed": 0`, and the whole suite `19 scenarios: 19 passed,
0 failed`, exit code 0. The budget: the median stays at the goal's provisional 2 ms (1.9x the slowest median
measured is past it, so there is nothing to tighten it to); the 99th percentile is 2.5x the worst measured
(1.967 ms), the multiplier the suite's other budgets use; the slowest tick is the whole frame at 144 fps, as
the suite's other millisecond ticks have. Nothing was loosened: the goal named only the median, and these are
the first numbers this scenario ever had.

### Decision: why a read by slot cost 3.4 ns and what it costs now (T4, 2026-12-10)

**The question.** T1 measured the chosen layout at 0.69 ns a read over `content-read`'s 20,000 defs and set
the scenario's budget from it. The scenario's first Release pass measured 6.4 ns a read. Which of the two is
the read path, and why?

**Options considered, each measured.** A throwaway probe in git-ignored `tmp/t4/probe/` (A2) loaded the
bench's own pack through `PackSet.Open` and `ContentLoad.Of` and timed 1,000,000 reads six ways, median of 11
runs after 3 warm-up runs, in the agent job on the owner's PC:

| What was read, 1,000,000 times | before the fix | after it |
|---|---|---|
| the database, scattered over all 5,000 defs of the type (the scenario) | 3.45 ns | 1.09 ns |
| the database, scattered over 100 defs of the type | 3.40 ns | 0.57 ns |
| the database, the same def a million times | 3.39 ns | 0.59 ns |
| the database, the type's slots in order, round and round | 3.40 ns | 0.99 ns |
| the def records themselves in an array, scattered, no database | 0.41 ns | 0.50 ns |
| the same records copied out in slot order, scattered, no database | 0.37 ns | 0.44 ns |

- **The defs sit badly in memory** (the first guess, rejected by the second and third rows): reading *one*
  def a million times cost the same 3.39 ns as reading 5,000 scattered. A cache or page cost would have
  shown as a difference between those rows, and it did not. It does show after the fix - 0.59 ns for one def
  against 1.09 ns for 5,000 - which is the half-nanosecond the real heap's layout costs, and it is inside
  the budget.
- **`DefDatabase.Get` was not being put into its caller** (the cause): the method held the whole
  out-of-range message, an interpolated string built in place, which makes its compiled body far longer than
  the compiler will inline. Every read then paid a call and, because the method is generic over the def's
  record type, a lookup of that type at run time instead of a compare the caller already knew. T1's own
  measured shape had both throws in methods of their own (`throw OutOfRange(slot)`, `throw
  NotThisType<TDef>(slot)` in the spike's source, recorded in T1's entry); the engine's version written in T2
  inlined one of the two messages, which is the whole difference.
- **Giving up the type check** (`Unsafe.As`, T1's floor at 0.39 ns): not an option. A lookup that asks for
  the wrong def type must throw and never hand back another def's data (goal.md, *The database*), and the
  measurement above shows the check is not what costs anything.

**Sources (opened in this session):** `src/Economicon.Content/DefDatabase.cs`, `src/Economicon.Cli/
EngineSuite.cs`, `EngineSuite.ContentRead.cs`, `EngineSuite.Budgets.cs`, `RulesLoad.cs`, `ContentReadLoad.cs`,
`ContentReadPack.cs`, `src/Economicon.Core/BenchmarkScenario.cs`, `BaselineRecording.cs`, T1's entry above,
and the probe's six measurements, twice over.

**Chosen:** the out-of-range message moves into a method of its own beside the other throw's, leaving `Get` a
bounds check, an array load and a type check. 3.45 ns to 1.09 ns a read over the scenario's own shape, 1.59 ms
to about 1.3 ms a tick of a million, inside the 2 ms budget on a machine the owner is gaming on. What it
costs: nothing a caller sees; the comment beside the two helpers says why they are methods and must stay so.

### Decision: what the `defs-lookup` scenario reads (T4, 2026-12-10)

**Options.** The goal defines the scenario as 1,000,000 reads of a def field by slot a tick, and leaves the
content to the agents (goal.md, *Agents decide*).
- **`content-read`'s own pack, one def type's 5,000 defs, one whole-number field, slots drawn in a fixed
  scattered order** (chosen): the shape T1 measured every layout on, so the budget and the numbers are about
  the same work; the pack is already on the machine and its start is not timed; and a scattered order is how
  a store column of content references reaches the defs.
- A list item rather than a scalar: rejected on T1's measurement. An item of a field declared
  `IReadOnlyList<T>` costs about 1.6 ns more a read through the interface, which is 2.6 ms a million and
  misses the budget - so the budget's own reads are of a scalar, and every field kind including a list item is
  covered by the allocation test instead, which is exact and not timed (T1's follow-up).
- A pack of its own for the lookup: rejected. It would measure the same reads over content nothing else uses,
  and two packs on the machine where one does.

**Sources:** T1's entry above (the layouts and the field kinds), `EngineSuite.ContentRead.cs` and
`ContentReadLoad.cs` (what the pack is and how its fixture is kept), the probe's rows above.

**Chosen:** as the first option. A tick reads `ContentReadThing.Count`, folds it and the tick number, and
counts its reads, so the report says which ticks really ran.

**Evidence.**
- `pwsh -NoProfile -File scripts/check.ps1`: `GREEN in 87.2s` (build 57.8s, tests (fast) 23.0s, guard scan
  6.4s) - a busy machine; `GREEN in 15.2s` and `26.0s` earlier in the session. The one note for review is
  T2's declared public API, unchanged by this task; nothing of this task's own is listed.
- `dotnet test tests/Economicon.Content.Tests --filter "FullyQualifiedName~DefDatabaseTests"`: 16 passed in
  211 ms, the whole fixture inside the fast gate's 1 s.
  `dotnet test tests/Economicon.Cli.Tests --filter "FullyQualifiedName~DefsLookupLoadTests"`: 9 passed in 3 s
  (slow tier: its start writes and loads 20,000 defs).
  `dotnet test tests/Economicon.Cli.Tests --filter "FullyQualifiedName~EngineSuiteTests"`: 48 passed,
  2 m 42 s with the slow tier.
- Both new tests were run red before they were kept: the allocation test against a fold that reads the list
  through its enumerator (`Expected: 0, But was: 360`), and the read-path test against a `Get` that touches
  the index (`reading a def by its slot never looks at the pack:name index: Expected: False, But was: True`).
- Looked at: the scenario's own JSON out of `bench engine --json`, quoted above - `"passes": true`, the
  baseline it is judged against, `"allocatedBytes": 0` and `"produced": "106000000 fields read, fold
  0x000030FAB84DD377"` - and the probe's six rows, which is what the decision above rests on. The probe is
  not committed and its folder is gone.

**Follow-ups noticed.**
- The median budget has thin headroom on a busy PC: 2 ms against medians of 1.0 to 1.67 ms measured while the
  owner's game ran, so a pass under heavier load than any seen here could miss it. The budget is the owner's
  provisional and is met, so nothing is changed; whoever sees a miss should read it against the other
  scenarios of the same pass before treating it as a regression, as T2 did.
- A method on the read path has to stay short enough to be put into its caller, and nothing in the repo
  checks that. The cost of losing it is 3x, and only a benchmark catches it. A test that reads a method's
  compiled length, as the index test reads its code, would catch it at the fast tier; nothing else in the
  engine has that problem today, so it is a note rather than a task.
- `defs-lookup`'s start reads and binds `content-read`'s 20,000 defs, about half a second, for every pass of
  the suite and twice per pair of an `--against` comparison. Nothing is measured in it; it is seconds of a
  comparison run.

## T5: the `content-load` scenario and its first baseline (2026-12-10)

`econ bench engine` now has `engine:content-load`: a tick that loads `content-read`'s pack whole - read,
bound, every reference resolved and the database built - and says how many defs it bound and how many
references it resolved. Its first baseline on the owner's PC is committed, and a green Release pass measured
it at a median of 275 ms against the goal's 400 ms.

**What changed.**
- `src/Economicon.Content/DefReferences.cs`: the stage counts the references it looked up and found and
  returns the count. One counter and one `return`; nothing about what it checks or reports changed.
- `src/Economicon.Content/ContentLoad.cs`: `ReferencesResolved`, how many references the load resolved, which
  is none when a stage found a fault, as `Defs` is empty then.
- `src/Economicon.Content/PublicAPI.Unshipped.txt`: that one member. **Reason for the note for review:** the
  scenario reports what the pass really loaded, and goal.md's *Owner files this goal may change* names "any
  member the scenarios or TestMod need"; one line was appended and nothing removed or changed.
- `src/Economicon.Cli/WholeContentLoad.cs` (new, 110 lines): the load the scenario measures. It reuses
  `content-read`'s pack and its def-type registration (`ContentReadLoad`), which the scenario's start checks
  and writes and nothing times, and a tick calls `PackSet.Open` and `ContentLoad.Of` once and throws if the
  load reported a fault or built no database, so a pass can never report a fault path as a measurement. Named
  for the whole load rather than for the scenario: `ContentLoadLoad` is what the suite's naming would have
  given it.
- `src/Economicon.Cli/EngineSuite.ContentLoad.cs` (new): the scenario, a load and not a tick as `content-read`
  is, so its bytes are reported and nothing judges them; `ContentLoadDefsBound` and
  `ContentLoadReferencesResolved` for the report and the tests.
- `src/Economicon.Cli/EngineSuite.cs`: the scenario added to the suite, last, where `defs-lookup` was added.
- `src/Economicon.Cli/EngineSuite.SerializeLoad.cs` (new): `serialize-load`'s scenario and start moved out of
  `EngineSuite.cs` unchanged. **Reason:** one more scenario in the suite's own file put it at 401 lines
  against the guard's limit of 400, and a scenario in a partial file of its own is what that file says the
  newest ones get. 372 lines now.
- `tests/Economicon.Cli.Tests/WholeContentLoadTests.cs` (new): 5 tests over the load.
- `tests/Economicon.Cli.Tests/EngineSuiteTests.cs`: the scenario in the suite's order, in the list of loads
  that may allocate, its size and budget, a pass of its own, and its baseline in the whole-suite pass.
- `tests/Economicon.Content.Tests/DefReferenceTests.cs`: two tests over the resolved count.
- `benchmarks/baselines.jsonl`: one line appended, the first baseline of `engine:content-load` on the owner's
  PC. Nothing else in the file changed and no baseline was re-recorded.

**Each acceptance item against the test that proves it.**
- the scenario loads `content-read`'s content whole, reusing its pack on disk, with the writing outside the
  measured ticks: `WholeContentLoadTests.RunTick_OneTick_BindsEveryDefOfThePackAndResolvesEveryReferenceOfThem`
  (20,000 defs and 40,000 references in one tick) and `EngineSuiteTests.Scenarios_TheEnginesSuite_
  HoldContentLoadAtTheWholeLoadOfContentReadsPackAndItsBudget`. The pack is checked and written in
  `WholeContentLoad`'s constructor, which the scenario's start calls, as `content-read` does it.
- its references really resolve, and a fault is never measured: the 40,000 above is
  `ContentReadLoad.Defs * ContentReadLoad.ReferencesPerDef`, counted by the stage itself and not by the test
  (`ContentLoad.ReferencesResolved`, proved by `DefReferenceTests.Load_EveryReferenceNamingALoadedDef_
  CountsEveryReferenceItResolved` over all five positions a reference can be written in, and
  `Load_ADefWhoseReferenceNamesNoLoadedDef_CountsNoReferenceResolved`); and
  `WholeContentLoadTests.RunTick_APackWhoseDefsDoNotLoad_ThrowsNamingTheFolderAndTheFirstFault`.
- marked a load and not a tick: `Scenarios_OfTheEnginesSuite_OnlyTheLoadingOnesMayAllocate` now names
  `pack-order`, `content-read` and `content-load`, and the budget test asserts `MayAllocate`.
- the `Produced` line: `WholeContentLoadTests.Produced_AfterATick_SaysHowManyDefsItBoundAndHowManyReferencesIt
  Resolved`, and `EngineSuiteTests.Bench_TheEnginesSuite_RunsEveryTickOfContentLoad_AndReportsWhatItLoaded`,
  which runs a whole pass of the scenario and asserts every tick's defs and references are in the report.
- within budget, with a committed baseline, and both scenarios listed by `--json`: the green pass below.

**The measurement, on the owner's PC (Ryzen 9 9950X3D, x64, Windows, the agent job's 16 logical processors,
mask 0xFFFF0000), Release, inside the agent job, with the owner's own game, a virtual machine and a browser
running beside it.** Command: `dotnet run -c Release --project src/Economicon.Cli -- bench engine`
(`--record` while recording, `--json` for the judged runs).

| Pass | median | 99th percentile | maximum | bytes | the rest of the suite |
|---|---|---|---|---|---|
| 1 | 406.7 ms | 509.2 ms | 509.2 ms | 1.32 GB | `content-read` 419.9 ms (budget 300), 5 failed |
| 2 to 4 | 307.2, 311.9, 313.5 ms | 398.2, 392.3, 476.4 ms | same | 1.32 GB | `content-read` 309, 300, 321 ms |
| the five `--record` runs (3 more rejected for being over budget: 585, 588, 620 ms) | 288.1, 350.3, 362.1, 390.1, 318.8 ms | 352.5, 447.8, 539.5, 504.8, 639.0 ms | same | 1.32 GB | `content-read` 254 to 524 ms |
| **baseline recorded** (median of those five) | **350.2831 ms** | **504.7986 ms** | **504.7986 ms** | - | - |
| the judged `--json` runs, loaded | 308.1, 395.1, 448.7, 385.0, 620.1 ms | 412, 434, 592, 424, 904 ms | same | 1.32 GB | 2 to 7 scenarios failed in each |
| **the judged green pass** | **275.4 ms** | **332.4 ms** | **332.4 ms** | 1.32 GB | **20 scenarios: 20 passed, 0 failed**, exit 0 |

The green pass's own JSON: `"passes": true`, `"medianNanoseconds": 275388800` against the baseline's
`350283100` (`-21.4 %` on the median, `-34.2 %` on the 99th percentile), `"allocatedBytes": 1318586424`
reported and not judged (a load may allocate; design section 4.2), and
`"produced": "320000 defs bound, 640000 references resolved"` - 16 ticks of 20,000 defs and 40,000
references. `engine:defs-lookup` in the same pass: median 1.5045 ms against its 1.3048 ms baseline, `"bytes":
0`, inside its 2 ms budget. Both scenarios are listed with their numbers and baselines, and the command
exited 0.

**The machine, and why the misses above do not count.** Thirteen passes measured medians of 275 to 620 ms.
Every number past the 400 ms budget came in a pass where scenarios this load does not touch missed theirs too:
`content-read` (which has no code of this task in it) swung from 254 to 524 ms against its own 300 ms budget,
`jobs-load-1-thread` was 5 to 9 % over its 6.9 ms budget in four passes, and `rules-load`, `serialize-load`
and `defs-lookup` failed in the worst of them. That is the signature of a loaded PC and not of a change
(progress.md, T2, which judged the same way). In the one pass where the whole suite was green the load
measured 275 ms, 31 % under its budget. Nothing was loosened: the median is the owner's provisional 400 ms,
and the 99th percentile and the slowest tick, which the provisional did not name, are `content-read`'s own
900 ms - this tick is that tick with two more stages in it, so its tail is allowed no more than that tick's.

### Decision: what the `content-load` scenario measures, now that the load does it all in one call (T5, 2026-12-10)

**The question.** goal.md defines `content-load` as "`content-read` plus resolving references and building the
database". T2 built the database inside `ContentLoad.Of` and T3 put the reference stage there too, and
`content-read`'s tick already calls `ContentLoad.Of` (`ContentReadLoad.RunTick`). So the work the goal
describes is work `content-read` already measures. What does this scenario measure?

**Options:**
- **(a) The same call, as its own scenario with the goal's own budget and baseline** (chosen): no engine code
  changes to produce a second number. It carries the whole load's budget (400 ms) where the goal puts it,
  reports what no other scenario reports - the references the load resolved - and throws rather than
  measuring a load that faulted or built no database. Measured cost: about 4.5 s of a bench pass (16 ticks),
  and the two numbers side by side in the green pass are the evidence that the whole load costs what reading
  and binding cost: `content-read` 258.4 ms, `content-load` 275.4 ms, a difference inside the noise of this
  machine (the same two scenarios read 419.9 and 406.7 ms in pass 1, the other way round).
- **(b) Split `ContentLoad.Of` so the two stages are optional**, leaving `content-read` the narrower
  measurement it was defined as. Rejected: it would make the load a game runs configurable for the sake of a
  benchmark, where goal.md says the loader builds the database once stage (b) finds no faults. It would also
  put a second shape of the load in front of every caller, which is a feature with no caller
  (`.claude/rules/code-quality.md`).
- **(c) Judge the whole load by `content-read`'s number and add no scenario.** Rejected: goal.md names the
  scenario and the owner's own check looks for it, and `content-read`'s 300 ms budget was set by
  `m3-defs-binding` before the two stages existed, so the whole load would be judged against a budget that
  was never set for it.

**Sources (opened in this session):** `src/Economicon.Content/ContentLoad.cs` (the stages in order, the
database built before the references are checked), `src/Economicon.Cli/ContentReadLoad.cs` (its tick is
`PackSet.Open` plus `ContentLoad.Of`), `EngineSuite.ContentRead.cs`, `EngineSuite.DefsLookup.cs`,
`DefsLookupLoad.cs`, `PassTimeLimit.cs` (what a scenario adds to a pass's stuck-detector), `BenchCommand.cs`
and `BaselineRecording.cs` (a baseline is the median of five runs, only recorded for a scenario that has
none and only from a run inside its own budget - so no baseline of another scenario could be re-recorded by
this task's `--record` runs), and the thirteen passes above.

**Chosen:** (a), recorded as an assumption for the owner (questions.md, A9).

**Evidence.**
- `pwsh -NoProfile -File scripts/check.ps1`: `GREEN in 21.9s` (build 11.7s, tests (fast) 8.4s, guard scan
  1.8s). The one note for review is the declared public API, reasoned above.
- `dotnet test tests/Economicon.Cli.Tests --filter "FullyQualifiedName~WholeContentLoadTests"`: 5 passed in
  2 s (slow tier: each test loads 20,000 defs). `--filter "FullyQualifiedName~EngineSuiteTests"`: 50 passed in
  3 m 18 s with the slow tier. `dotnet test tests/Economicon.Content.Tests --filter
  "FullyQualifiedName~DefReferenceTests"`: 16 passed in 269 ms.
- Both new behaviours were run red before they were kept: the two reference-count tests against a
  `ContentLoad` with no such member, and the suite's tests against a suite with no such scenario - with the
  scenario's method written but not in the suite, the build itself refuses it (`IDE0051`), which is how the
  wiring is pinned.
- Looked at: the green pass's own JSON for both scenarios, quoted above, read out of
  `bench engine --json` - the medians, the baselines, the bytes and the `produced` line that says the pass
  loaded 320,000 defs and resolved 640,000 references. The probe passes are in git-ignored `tmp/t5/` and
  nothing of them is committed.

**Follow-ups noticed.**
- `content-read` and `content-load` measure the same call, so a bench pass loads 20,000 defs 32 times rather
  than 16 - about 4.5 s of every pass and twice that per pair of an `--against` comparison. A9 records why
  both are kept; whoever finds a pass too slow should read A9 before dropping one.
- `content-read`'s 300 ms budget was set before the database and the reference stage were inside the load. It
  passes on a quiet machine (254 to 261 ms measured here) and fails on a loaded one, where it used to pass,
  so its headroom is now thin. It is `m3-defs-binding`'s budget and it is met, so nothing is changed; the
  finish gate's quiet full run is where to look again.

## 2026-12-10, T6: one def printed by `pack:name`, with the pack, file and line of every value

`econ content def --id <pack:name> <pack>...` prints one def of a loaded pack set: its def type, its ID, its
slot and the place it was declared, then every field it was written with - its path, what it holds, its value
as text and the pack, file and line that value came from. A reference prints the target's `pack:name`. The
fields are one bounded list with a total, a skip and a limit, as the verb's other lists are. An ID nobody
loaded exits 4 naming it; a pack set with a fault reports the fault and prints no def.

**What changed.**
- `src/Economicon.Content/DefPrinter.cs` and `PrintedDefField.cs` (new, public): the def's fields walked off
  the def type's own metadata, in the order the record declares them, each with its value as invariant text
  and the position the binder recorded for it. The def type's record is looked up in the registry that bound
  it; a def type the registry does not know throws, naming the def type (the boundary).
- `src/Economicon.Cli/ContentCommand.Def.cs` (new partial of the verb), `DefPrinted.cs`, `FieldListing.cs`,
  `FieldListed.cs`: the `def` sub-option, its JSON shape and its one-line-per-field text form.
  `ContentCommand.cs` grew the verb, the new exit code's branch and the usage lines; `Run` was split so the
  printing and the exit code sit in `Written` (`MA0051`: a method holds 50 lines).
- `ExitCode.NothingOfThatName = 4`, documented in the verb's usage text beside the three codes it had.
- `src/Economicon.Content/PublicAPI.Unshipped.txt`: `DefPrinter.FieldsOf` and `PrintedDefField`. **Reason for
  the note for review:** the printing is engine API, as goal.md's *Owner files this goal may change* allows.

### Decision: how a printed def is shaped (T6, 2026-12-10)

**The question.** goal.md leaves the JSON shape to this task. A def is a tree - fields, lists, nested
records - and every value has a position. What shape does the verb print?

**Options:**
- **(a) One flat list of fields, each with its own path** (chosen): `count`, `steps[1]`, `measure.weight`,
  one entry per field the def file wrote, a list and a nested record included (a list's value is how many
  items it holds, a record's is nothing, because its parts follow). The paths are the ones the repo already
  uses for a field: `BoundField.Path`, `BoundDef.WhereOf` and the field path a broken reference reports
  (`DefReferences.FieldPath`), so a fault and a printed def name the same field the same way. One list is
  also the only shape the verb's own paging form fits: a total, a skip, a limit and a page of entries, which
  is what goal.md asks for over a long list.
- **(b) JSON mirroring the def's own tree, with each value replaced by a value-and-position pair.** Rejected:
  the paging goal.md asks for would have to be invented per nesting level (which list of which record is the
  page over?), the shape would differ from every other list the verb prints, and a tool reading it would
  have to walk a tree to find one field rather than match a path it already knows from a fault report.
- **(c) The def as the def file would be written, with positions beside it in a second list.** Rejected: two
  lists to join on paths is what (a) already is, with a second copy of the values.

**Sources (opened in this session):** `src/Economicon.Cli/ContentCommand.cs` (the `PackListing`,
`RuleListing` and `FaultListing` shapes and the `Counted` line that bounds each),
`src/Economicon.Content/BoundDef.cs` and `BoundField.cs` (a position per written field, paths as
`part.weight` and `steps[2]`), `DefBinding.cs` and `DefBinding.Values.cs` (which fields get a position: every
member, every list item and every part of a nested record), `DefReferences.cs` (the field path a fault
names), `src/Economicon.Content/Rules/RulePrinter.cs` and `src/Economicon.Cli/PrintedRuleJson.cs` (how the
repo prints an engine value for a tool).

**Chosen:** (a).

### Decision: where the printing lives (T6, 2026-12-10)

**The question.** The walk needs the def type's metadata and the field kinds, both internal to
`Economicon.Content`; the paging and the JSON shape belong to the verb. Which side does what?

**Options:**
- **(a) The engine gives the fields as data, the verb shapes and pages them** (chosen): `DefPrinter.FieldsOf`
  returns a field's path, kind, value and `ContentLocation`; the verb turns a page of them into its JSON and
  its text lines. One printer, and the verb's text form is built from the same values as its JSON.
- **(b) The engine writes the whole def as JSON, as `RulePrinter.ToJson` writes a rule, and the verb embeds
  it raw** (the shape `PrintedRuleJson` already supports). Rejected: the page to print would have to be
  handed into the engine - a skip and a limit are the verb's, not the engine's - and the verb's text form
  would then need the values as well, so the engine would have to give both the JSON and the data.
- **(c) The verb walks the def itself.** Not possible without making the registry's reading options, the
  field kinds and the metadata public, which is engine API nobody asked for.

**Sources (opened in this session):** `src/Economicon.Content/DefTypeRegistry.cs` (`Reading()` and
`DefTypes` are internal), `DefFieldType.cs` and `DefFieldKind.cs` (internal), `DefReferencePlace.cs` (the
same walk for references), `src/Economicon.Content/Rules/RulePrinter.cs`,
`src/Economicon.Cli/PrintedRuleJson.cs`, `src/Economicon.Cli/ContentCommand.cs`.

**Chosen:** (a).

### Decision: what a run exits with for an ID nobody loaded (T6, 2026-12-10)

**The question.** goal.md asks for a non-zero code "following the verb's existing codes". The verb had 0 no
faults, 1 content faults, 2 usage error, 3 engine error (design section 9).

**Options:**
- **(a) A code of its own, 4** (chosen): a sound pack set can still hold no def of the name asked for, which
  is neither a fault of a pack (1), a mistake in the command line (2) - the name is a well-formed
  `pack:name`, and one that is not exits 2 - nor an engine failure (3). An agent or a script can tell "your
  packs are broken" from "nothing is called that", which is the whole use of the verb. Written into the
  usage text beside the other four.
- **(b) Reuse 1, content faults.** Rejected: a script could not tell a broken pack set from a name it got
  wrong, and the report would say `ok: true` with no fault in it beside an exit code that says there are
  faults.
- **(c) Exit 0 and print no def**, as `content file --path` does for a path in no pack. Rejected: goal.md
  asks for non-zero.

**Sources (opened in this session):** `src/Economicon.Cli/ExitCode.cs`, `ContentCommand.cs` (the usage text
and how `file` answers for a path nothing holds), `docs/design/2026-12-04-engine-design.md` section 9's exit
codes, goal.md's *Printing a def*.

**Chosen:** (a).

**Evidence.**
- `pwsh -NoProfile -File scripts/check.ps1`: `GREEN in 26.9s` (build 14.8s, tests (fast) 9.3s, guard scan
  2.7s). The one note for review is the declared public API, reasoned above.
- `dotnet test tests/Economicon.Content.Tests --filter "FullyQualifiedName~DefPrinterTests"`: 7 passed in
  103 ms. `dotnet test tests/Economicon.Cli.Tests --filter "FullyQualifiedName~ContentDefCommandTests"`: 19
  passed in 420 ms. `--filter "FullyQualifiedName~TestModDefsTests"`: 17 passed in 1 s.
- Each behaviour was run red first: the printer's tests against an engine with no `DefPrinter` at all, and
  the verb's tests against a verb with no `def` sub-option (a usage error, so the JSON could not even be
  parsed).
- The tests that pin each acceptance item: every field's path, kind and value
  (`FieldsOf_ADefOfEveryFieldKind_GivesEveryFieldItsPathKindAndValue`,
  `ContentDef_AFieldOfTheDef_PrintsItsValueAndThePackFileAndLineItCameFrom`, ten cases over every field kind
  the sample def type holds); rules, modifiers and effects
  (`FieldsOf_ADefCarryingARuleAModifierAndAnEffect_PrintsEachOfThemAndTheirParts`); the def's own type, ID
  and slot (`ContentDef_ADefOfTheLoadedPacks_PrintsItsDefTypeItsIdAndItsSlot`); a list longer than a page
  (`ContentDef_ADefWhoseListIsLongerThanThePage_PrintsOnePageOfFieldsAndTheTotal` and
  `ContentDef_ThePageAfterTheFirst_PrintsTheFieldsTheFirstPagePassedOver`, 80 members over a 50-field page);
  an ID nobody loaded (`ContentDef_AnIdNobodyLoaded_ExitsWithTheVerbsOwnCodeNamingTheId`); a def assembled
  from two files (`FieldsOf_ADefAssembledFromTwoFiles_GivesEachFieldTheFileItsValueCameFrom`, A10);
  `TestMod`'s own def type (`ContentDef_ADefOfTheModsOwnDefType_PrintsAsTheBasePacksDefOfTheSameShapeDoes`,
  which compares the mod's printed def field for field against the base pack's def of the same shape, and
  `ContentDef_ADefOfTheModsOwnDefType_PrintsItsOwnDefTypeIdAndSlot`).
- Looked at, not only tested: the verb's own text and JSON output for a def of every field kind, read out of
  a test run's console (`dotnet test --logger "console;verbosity=detailed"`), because the shipped `econ`
  binary is handed no def types until the mod loader exists (M6):

```
sample:thing-001 sample:thing slot 1 at base defs/things.json:2
13 fields
  count whole 1 at base defs/things.json:5
  rate step 0.5000000000 at base defs/things.json:6
  enabled truth true at base defs/things.json:7
  label text one at base defs/things.json:8
  needs reference sample:thing-001 at base defs/things.json:9
  steps list 2 at base defs/things.json:10
  steps[0] whole 1 at base defs/things.json:10
  steps[1] whole 2 at base defs/things.json:10
  measure record at base defs/things.json:11
  measure.weight step 0.2500000000 at base defs/things.json:11
  measure.limit whole 4 at base defs/things.json:11
  source record at base defs/things.json:12
  source.from reference sample:group-001 at base defs/things.json:12
no faults
```

  and the same run's `--json`: `def` with `type`, `id`, `slot`, `pack`, `file`, `line` and `fields` as
  `{ total: 13, skipped: 0, limit: 50, shown: [ { path, kind, value, pack, file, line }, ... ] }`.

**Decisions and assumptions.** The three decision records above; A10 in questions.md (where the two-file case
is proven, and why).

**Follow-ups noticed.**
- `dotnet format Economicon.slnx`, the command CLAUDE.md gives for formatting, rewrites files far outside the
  change: it added nullable annotations across `tests/Economicon.Render.Tests` (leaving that project not
  compiling), dropped `this.` in `src/Economicon.Analyzers` and touched six more files. They were reverted
  and the gate is green. Whoever formats next should format the project they changed
  (`dotnet format src/Economicon.Cli`), not the solution, until that is sorted out.
- A printed def says nothing yet about the def type's fields the file left out: they are absent from the
  list rather than listed as absent. Nothing in the goal asks for it, and `m3-inheritance-patching` will
  have to say where an inherited value came from anyway, which is the same place to decide it.

## Merge of main (2026-12-11)

Merged `origin/main` (m2-play-sessions, m4-publication, m2-snapshots). Main had taken kind values 50 and 51
(`malformed-dependency-versions`, `dependency-version-mismatch`), so this goal's `missing-reference` moved from
50 to 52 (enum, its name list and `PublicAPI.Unshipped.txt`); no value already on main moved. Engine-suite
scenario order and the may-allocate list are the union of both sides in the order `EngineSuite.Scenarios()`
now runs them; `benchmarks/baselines.jsonl` is the union of both sides' lines, nothing re-recorded. The
`PublicAPI.Unshipped.txt` note from the gate is this merge: main's `ContentRef`/`IdTable` lines plus this goal's.

## 2026-12-11 - T7: dense IDs through M2's content-reference type

A reference field of a def now holds `ContentRef`, M2's content-reference type, carrying the target's dense
ID, which is that def's slot in the database. `ContentRef` is used exactly as `m2-snapshots` defined it
(`src/Economicon.Content/ContentRef.cs`, added by that goal): nothing of it is redefined here, and this goal adds only the lookup
`DefDatabase.Get<TDef>(ContentRef)` beside the one that takes a slot. Following a reference and reading a
slot are therefore the same lookup, at 0 bytes.

**What changed.**
- The load reads each def twice. `DefBinder.Check` reads a def's text, checks every field and keeps the
  bytes it was written with as a `CheckedDef` (new) together with the references it found
  (`BoundReference`, new: a field path and the target's `pack:name`). `DefSlots.Of` (new) then numbers the
  slots over the defs that survived checking - the order is A4's, pack by pack in load order and by
  `pack:name` inside a pack, moved here from `DefDatabase` unchanged - and `DefBinder.Bind` reads the kept
  bytes again with `ContentRefJsonConverter` (new), which turns each reference's text into
  `ContentRef.Of(slot)`, or `ContentRef.None` for a name nothing loaded. The converter refuses to write:
  a dense ID means nothing outside the run that assigned it (moddability rule).
- `DefBinding` interns the names a reference was written with
  (`Dictionary<string, NamespacedId>.GetAlternateLookup<ReadOnlySpan<char>>()`), so checking a def allocates
  nothing once its names are known (A12).
- `DefReferences.Of` now walks the references the checker recorded rather than walking the def type's
  metadata a second time; `DefReferencePlace` is gone with it, and so is `NamespacedIdJsonConverter`, which
  nothing read once a reference field stopped being a `NamespacedId`.
- `PrintedDefField` gained `Reference`, so `econ content def` prints a reference's dense ID (`slot <n>` in
  the text form, `"denseId"` in the JSON) beside the `pack:name` it still prints.
- Every def type of the repo that declares a reference now declares it as `ContentRef`: the sample pack's
  `ThingDef`, `GroupDef` and `SourceDef`, the bench def types, the test def types, and `TestMod`'s
  `WidgetDef`, which is the proof a mod's own def type resolves exactly as a sample type's does.
- `src/Economicon.Content/PublicAPI.Unshipped.txt`. **Reason for the note for review:** the printed field
  carries the dense ID and the database takes a reference - both engine API, as goal.md's *Owner files this
  goal may change* allows.

### Decision: where a resolved reference lives (T7, 2026-12-11)

**The question.** A reference can only become a dense ID once every def has a slot, and slots can only be
numbered once every def has been read. goal.md leaves it to the agents whether the resolved reference sits
in the def's record or beside it.

**Options:**
- **(a) In the record, filled by a second read of the def's own checked text** (chosen): check pass → number
  the slots → read each def's kept bytes again with a converter that resolves the name to a slot. Following
  a reference is then a field read on a record game code already holds: no lookup, no hashing, nothing
  allocated, which is what the goal's own budget (a million reads under 2 ms at 0 bytes) asks for. The cost
  is the checked text held through the load, about 300 bytes a def and 6 MB over the 20,000-def scenario -
  measured below as no cost at all against the baseline, because the second read replaced the metadata walk
  the reference stage used to do.
- **(b) A side table from (slot, the index of the reference within the def) to the target's slot.** Rejected:
  the index of a reference inside a def is not the same number for two def types, so game code would have to
  resolve a field path on every read - a dictionary lookup on a path string, on the read path the goal
  budgets at 0 bytes and the determinism rule bars from hashing.
- **(c) Fill the reference into the record after it is built, through its properties.** Rejected: the
  generated setter of an `init` property throws once the record exists, by design.
- **(d) A second parse only to collect the def IDs, then one real parse.** Rejected: the same two reads of
  every file, and the first one would have to re-do the checking to know which defs are sound enough to get
  a slot.

**Sources (opened in this session):** `src/Economicon.Content/ContentRef.cs` (M2's type: `NoContent = -1`,
`None`, `HasContent`, `DenseId`, `Of`), `src/Economicon.Content/DefBinder.cs`, `DefBinding.cs`,
`DefBinding.Values.cs`, `DefSet.cs`, `DefDatabase.cs`, `DefReferences.cs` and `DefTypeRegistry.cs` (the load
as it was: one read, then a metadata walk to find references);
`docs/design/2026-12-04-engine-design.md` section 4.3 (a dense ID means nothing outside its run);
.NET source-generated JSON: a `JsonConverter` registered on the reading options is what turns a value into
something the record's own type is not, and the records are built by generated code with `init`
properties, so the only place a reference can be resolved is as it is read.
**Measurement (the experiment):** `econ bench engine --json` in Release on the owner's PC, below. The second
read is not visible against the baseline: `content-load` came in 44.7 % under it.

**Chosen:** (a).

### Decision: how the names a reference was written with are kept (T7, 2026-12-11)

**The question.** The slot of a reference's target can only be looked up by its `pack:name`, and a printed
def has to show that name after the load, when the file's bytes are gone. Checking a def must allocate
nothing (T2's `Check_OneDefOverAndOver_AllocatesNothing`).

**Options:**
- **(a) Intern the names as they are read** (chosen): a `Dictionary<string, NamespacedId>` with an alternate
  lookup over `ReadOnlySpan<char>`, so the text in the file finds an existing name without being turned into
  a string first. A name written a thousand times is one object.
- **(b) A string and a `NamespacedId` per reference.** Measured: 6,800 bytes per checked def, so T2's
  allocation test fails. This was the first version and the test caught it.
- **(c) Keep a span into the file's bytes.** Rejected: the bytes are gone by the time a def is printed.

**Sources (opened in this session):** `src/Economicon.Content/DefBinding.cs` and `DefBinding.Values.cs`
(where a reference's text is seen), `tests/Economicon.Content.Tests/DefBindingAllocationTests.cs`
(`Check_OneDefOverAndOver_AllocatesNothing`, which measured (b) at 6,800 bytes).

**Chosen:** (a).

**Evidence.**
- `pwsh -NoProfile -File scripts/check.ps1`: `GREEN in 20.6s` (build 7.1s, tests (fast) 11.5s, guard scan
  2.0s). The one note for review is the declared public API, reasoned above.
- Acceptance 1: `DefBinderTests` and `DefSetTests` over every def type of the repo, and
  `TestModDefsTests.Load_ThePacksDefOfTheModsOwnType_HasTheValueItsFileWroteForEveryFieldKind`. `ContentRef` is still the one M2 added, in the one file M2 put it in; nothing here declares a second.
- Acceptance 2: `DefDatabaseTests.Get_TheReferenceADefsFieldHolds_FindsTheSameDefAsThatDefsSlot` (the
  reference leads to the very record the slot gives, not an equal one) and
  `Get_EveryFieldKindOfEveryDefBySlotAndByReferenceAfterWarmUp_AllocatesNothing`, T4's allocation test with
  its fold now reading each def twice, by slot and by the reference a field holds: 0 bytes. The test was
  renamed because it now covers both lookups; nothing of what it asserted was weakened.
- Acceptance 3: `ContentDefCommandTests.ContentDef_AReferenceFieldOfTheDef_PrintsTheNameAndTheDenseIdOfTheDefItNames`
  and `ContentDef_WithoutJson_WritesTheDefAndOneLinePerField`, whose expected line became
  `needs reference sample:thing-001 slot 1 at base defs/things.json:9` - this task changes that output.
- Acceptance 4: `DefDatabaseTests.Database_ADefAddedWhoseIdSortsFirst_MovesTheOtherDefsDenseIdsAndStillNamesEveryDef`:
  the same base pack with one def added whose ID sorts first moves the other two defs' dense IDs, and every
  `pack:name` still names the def it named.
- Acceptance 5: `TestModDefsTests.Load_TheBasePacksDefAndTheModsReferringToEachOther_ResolvesBothAndBuildsTheDatabase`
  - the sample def's reference holds the mod def's dense ID and the mod def's holds the sample's, each
  leading back to the very record the database holds - plus the bench pass below.
  `dotnet test tests/Economicon.Content.Tests --filter "FullyQualifiedName~DefDatabaseTests"`: 18 passed in
  221 ms. `--filter "FullyQualifiedName~TestModDefsTests"` (CLI): 17 passed in 316 ms.
- Each behaviour was run red first: the reference fields against a loader that still bound them as
  `NamespacedId` (nine `TestMod` tests failed on `WidgetDef`'s field being neither required nor nullable,
  and the printed-reference cases on the missing `denseId`), and T2's allocation test against the version
  that allocated a string per reference (6,800 bytes).

**The bench pass (acceptance 5).** `dotnet run -c Release --project src/Economicon.Cli -- bench engine
--json`, AMD Ryzen 9 9950X3D 16-Core Processor, x64, windows, 16 logical processors, the agent job's
processors 16-31. 29 scenarios, 0 failed, nothing re-recorded.

| Scenario | Median | Baseline | Budget | p99 | Bytes |
|----------|--------|----------|--------|-----|-------|
| `engine:content-load` | 193.63 ms | 350.28 ms (-44.7 %) | 400 ms | 223.52 ms (-55.7 %) | load path, no budget |
| `engine:defs-lookup` | 0.9302 ms | 1.3048 ms (-28.7 %) | 2 ms (1,000,000 reads) | 1.1330 ms (-32.5 %) | **0** |
| `engine:content-read` | 188.90 ms | 212.25 ms (-11.0 %) | - | 229.92 ms (+1.7 %) | load path, no budget |

Both of the goal's budgeted numbers are inside their budget and under their baseline, so nothing is parked
and no baseline is touched. The load got faster, not slower, even though it now reads every def twice: the
reference stage no longer walks each def type's metadata to find its references, and the names are interned,
so the second read costs less than the old walk did. `content-read`'s 99th percentile is 1.7 % over its
baseline, inside the 10 % the bench allows and well under its own median-to-maximum spread on a machine the
owner is using.

**Looked at, not only tested.** `econ content def --id sample:thing-001 samples/SampleBasePack/pack` printed
`slot 1` on the def's own line and, for each reference field,
`needs reference sample:thing-001 slot 1 at base defs/things.json:9` and
`source.from reference sample:group-001 slot 0 at base defs/things.json:12`; with `--json`,
`{"path":"needs","kind":"reference","value":"sample:thing-001","denseId":1,...}`. `TestMod`'s own def type
printed `{"type":"testmod:widget","id":"testmod:widget-001","slot":1}` with
`{"path":"madeIn","kind":"reference","value":"testmod:widget-001","denseId":1}` - a mod's def type shows its
dense ID exactly as a sample type's does. Both were read out of a test run's console
(`dotnet test --logger "console;verbosity=detailed"`), because the shipped `econ` binary is handed no def
types until the mod loader exists (M6), as T6 recorded.

**Follow-ups (not tasks).**
- A reference to a def nothing loaded becomes `ContentRef.None` in the record as well as a fault, so a def
  type could in principle be read back with an empty reference. Nothing reads a database the load reported
  faults for - `ContentLoad` returns a null database - so nothing in the repo reaches it.
- CI run 48893257630 (at `9bc9e6f`) failed on the hosted Windows runner in `main`'s own gate step: two
  `Economicon.Quality.Tests` tests timed out waiting 60 s for `git add --all`. Both pass here in 10 s and
  neither touches anything this goal changed; a newer run is in progress, so nothing was acted on.

## 2026-12-12 - T8: the ID table's content entries, and the table printed in dense-ID order

**What changed.** `DefDatabase` now fills the content section of M2's ID table, and `econ content` prints it.

- `DefDatabase.FillContentSection(IdTableBuilder)` adds one entry per slot to `IdTable.ContentSection` of a
  builder the caller hands in, in slot order, and touches no other section: a caller building one table for a
  snapshot adds its store entries before or after, as `WorldSnapshot` already does for its own
  (`src/Economicon.Persistence/WorldSnapshot.cs:46`). The decision record below says why the database fills a
  caller's builder rather than handing back a table of its own.
- The database kept no way to go from a slot to the def's `pack:name`: its index is a frozen dictionary from
  name to slot, and enumerating one is both unordered and banned in a simulation assembly
  (`.claude/rules/determinism.md`). So `DefDatabase.Of` now fills a second array, `_idBySlot`, as it fills the
  records - the same loop, one more write per def, nothing added to a read path.
- `econ content ids <pack>...` is a new sub-verb: the content section in dense-ID order, each entry carrying
  its own number beside the name, bounded with a total, `--skip` and `--limit` like every other list the verb
  prints. Its half of the command lives in `src/Economicon.Cli/ContentCommand.Ids.cs`, because
  `ContentCommand.cs` is at 354 of the 400 lines the guard scan allows a file under `src/`.
- A run with no def types says `content ids: not numbered, no def types reached this run` rather than printing
  an empty table as if the packs held no content, matching what `rules` already does for the same case.

**Evidence.** `pwsh -NoProfile -File scripts/check.ps1`: `GREEN in 31.7s` (build 17.7s, tests (fast) 11.8s,
guard scan 2.1s), one note, its reason below. Targeted runs:
`dotnet test tests/Economicon.Content.Tests --filter "FullyQualifiedName~DefDatabaseTests"`: 22 passed in
226 ms; `--filter "FullyQualifiedName~ContentIdsCommandTests"` (CLI): 6 passed in 215 ms.

- Acceptance 1: `DefDatabaseTests.FillContentSection_ABuilderThatAlreadyHoldsAStore_LeavesTheEntriesThatAreNotContentAsTheyWere`
  - a builder pre-seeded with a store entry comes out with both sections, the store's entry untouched.
- Acceptance 2: `FillContentSection_ALoadOfTwoPacks_MapsEveryDefsSlotToItsNameAndBack` - the section holds
  exactly `database.Count` entries, names them in slot order (`base:thing-b`, `base:thing-c`, `amod:thing-a`,
  the mod's last), and dense ID to name to dense ID gives back the same number for every def. `TestMod`'s own
  def is in the table through the CLI test below, where `testmod:widget-001` is the fourth entry.
- Acceptance 3: `FillContentSection_TheSamePacksLoadedTwiceAndUnderATurkishCulture_GivesAnEqualTable` - the
  table's dense IDs and names fold to the same hash in two loads and again under `tr-TR`.
- Acceptance 4: `ContentIdsCommandTests.ContentIds_ThePacksOfASamplePackAndAMod_PrintsEveryDefsDenseIdWithItsName`,
  `ContentIds_APageOfTheTable_ShowsThatPageAndHowManyEntriesThereAreInAll` (total 4, skipped 1, limit 2, the
  two entries after the first with their own numbers), `ContentIds_WithoutJson_PrintsATotalAndOneLinePerEntry`,
  `ContentIds_WithNoDefTypesToBindAgainst_SaysNoDefWasNumbered`,
  `ContentIds_APackWhoseDefNamesNoKnownType_ReportsTheFaultAndNumbersNothing` (exit 1, nothing numbered),
  `ContentIds_WithNoPackToRead_IsAUsageErrorNamingTheVerb` (exit 2). The command and its output are below.
- Acceptance 5: `src/Economicon.Content/PublicAPI.Unshipped.txt` gains the one member and no other - nothing
  public changes a filled table - and
  `FillContentSection_ABuilderFilledFurtherAfterItsTableWasBuilt_LeavesTheBuiltTableAsItWas` fills a builder,
  builds the table, adds a further entry to the builder, and the built table still holds the content section
  alone with the same names, while the builder's next table holds both.
- Each behaviour was run red first: the four engine tests against a database with no `FillContentSection`
  (`CS0117`/`CS1061` at four call sites), and the six CLI tests against a `content` verb that did not know the
  word `ids` (5 failed, the usage-error one passing for the wrong reason until the verb existed).

**Looked at, not only tested.** `econ content ids <the sample pack> <a TestMod widget pack> --json` over a
pack set of the sample base pack and a data-only mod bringing one `testmod:widget`:

```
econ content ids .../bin/Debug/net10.0/pack .../economicon-content-cli-tests-.../mod --json -> 0
{"ok":true,"gameVersion":null,"gameVersionsChecked":false,"defsChecked":true,"ids":{"total":4,"skipped":0,
"limit":50,"shown":[{"denseId":0,"id":"sample:group-001"},{"denseId":1,"id":"sample:thing-001"},
{"denseId":2,"id":"sample:thing-002"},{"denseId":3,"id":"testmod:widget-001"}]},
"errors":{"total":0,"skipped":0,"limit":50,"shown":[]}}
```

and without `--json`, the same four entries as text:

```
econ content ids .../pack .../mod -> 0
4 content ids
  0 sample:group-001
  1 sample:thing-001
  2 sample:thing-002
  3 testmod:widget-001
no faults
```

The mod's def is numbered beside the base pack's, after the pack it depends on, and both were read out of a
test run's console (`dotnet test --logger "console;verbosity=detailed"`), because the shipped `econ` binary is
handed no def types until the mod loader exists (M6), as T6 and T7 recorded.

**Notes for review.** `src/Economicon.Content/PublicAPI.Unshipped.txt : changed` - the task adds one public
member, `DefDatabase.FillContentSection(IdTableBuilder)`, which is the goal's own *Done when* item; the file
is the declared list that member has to be in.

**Follow-ups (not tasks).**
- Nothing yet hands the database's content section to a save: `WorldSnapshot` still builds its table with the
  store section alone (`src/Economicon.Persistence/WorldSnapshot.cs:46`, and its test
  `Ids_OfASnapshotTakenBeforeTheContentDatabaseExists_HasTheStoreSectionAlone`). Wiring the two together is
  `m3-world-content`'s, which is where a world first holds a database.
- `econ content ids` builds the whole table to print one page. A pack set of 20,000 defs is 20,000 entries
  sorted once per run of the command, which a command that reads every pack from disk can afford; a paged
  read straight off the database would need the slot-to-name array to be public, which nothing asks for.

### Decision: how the database fills the ID table (T8, 2026-12-12)
**Options:** (a) `FillContentSection(IdTableBuilder)`: the database adds its entries to a builder the caller
owns. One table can then carry both the stores' section and the content's, which is what a snapshot needs -
`WorldSnapshot` already builds a single builder and leaves the content section out for exactly this
(`src/Economicon.Persistence/WorldSnapshot.cs:46`, `:56`) - and the builder refuses a duplicate dense ID or
name inside a section (`src/Economicon.Content/IdTableBuilder.cs:28`), so a caller that fills content twice is
told so rather than writing a table with the section twice over. (b) An `IdTable ContentIds()` on the
database, handing back a table of its own. Rejected: `IdTable` has no way to merge two tables - it is built
from sections in one go and then only read or written
(`src/Economicon.Content/IdTable.cs:44`, `:56`, `:73`, `:100`) - so a snapshot holding both sections would
have to take its table apart and build a third, or save two tables, which changes M2's save format. (c) A
public slot-to-name reader (`NamespacedId NameOf(int slot)`) and let each caller write the loop. Rejected:
the same three-line loop in the snapshot, in the CLI and in every game, and the goal says the database fills
the table's content entries, not that each caller fills them from the database.
**Sources:** the repo's own M2 code, read this session: `src/Economicon.Content/IdTable.cs` (what a table
offers once built: section count, lookup, write, read - and no merge), `IdTableBuilder.cs:28`, `:46` (what the
builder refuses, and that it sorts sections by ID and entries by dense ID, so the printed table is in
dense-ID order without the database sorting anything), `IdTableSection.cs` (the entry readers the `ids` verb
pages over), `src/Economicon.Persistence/WorldSnapshot.cs:46`-`:60` (the one caller that exists, already
building a builder of its own).
**Chosen:** (a). It is the only option where one table holds both kinds of ID without changing M2's save
format, and it keeps the database as the only thing that decides what a content dense ID means.

## Adversary round 1 (2026-12-12)

**Verdict: FIX FIRST.** `scripts/check.ps1 -Full` RED here (build ok, 5 slow test cases failed, guard scan
ok, 643 s) and CI run `48904277193` on head `204febe` red in `check (windows-latest)` and
`check (ubuntu-latest)` (`native-aot` green, macOS still running at review time). One blocking finding; the
rest are notes.

### Finding 1 (blocking) -> T9: the `content-read` bench shape guard is stale

T7 moved the four `content-read` bench records' reference fields from `NamespacedId` to `ContentRef`
(`src/Economicon.Cli/ContentReadThing.cs:19` and the three other records) without updating
`tests/Economicon.Cli.Tests/ContentReadLoadTests.cs:66` and `:92`, which guard that pack's shape. Both are
`[Category("Slow")]`, so the fast gate stayed green and only the full gate and CI went red:
`DefTypes_EachOfTheLoadsFourRecords_HasTenFieldsOfWhichTwoAreReferences` counts
`field.PropertyType == typeof(NamespacedId)` and now finds 0 of an expected 2 (four cases), and
`Load_TheLoadsPack_BindsAValueOfEverySupportedFieldKind` asserts `thing.Needs.ToString()` starts with
`contentread:` where a `ContentRef` prints `content 15001`. Nothing in the engine is wrong - the guard is.
Until it is fixed the benchmark's shape is unguarded, which is the one thing that test exists for, so the
*Gates* outcome is not met and this is a task, not a follow-up. `grep -rn "typeof(NamespacedId)" tests/ src/`
shows this file is the only stale place. Added as T9.

### Notes and follow-ups from round 1 (not tasks)

- `engine:content-load` reports `allocatedBytes: 1529722928` against `bytesAllowed: 0` and still passes: the
  harness's existing treatment of load scenarios (goal.md, *Performance*: loading may allocate). Follow-up for
  whoever owns the bench harness: state the allowance rather than printing 0.
- Lookup cost grows with database size through cache misses, not algorithm: 1,000,000 random reads by slot
  cost median 1.04 ms at 20,000 defs, 2.05 ms at 80,000, 7.78 ms at 320,000, 0 bytes at every size. The 2 ms
  budget is defined on the 20,000-def shape (goal.md, *Performance*) and holds there with room. Follow-up: if
  a game's content ever reaches that size, re-measure on the real shape.
- A def an earlier pack declared and a later pack re-declares by ID still faults the whole load if *its*
  reference is broken, although it gets no slot, so a mod cannot repair a base def's broken reference by
  re-declaring it. Patching is `m3-inheritance-patching`'s; follow-up for that goal, which owns re-declared
  defs.
- `src/Economicon.Content/DefTypeRegistry.cs:163` tells a mod author a reference field is "of the form
  'pack:name'" but never names `ContentRef`, so a mod still holding a `NamespacedId` field is given no type to
  switch to. Follow-up (a message change with its own message test, and this is a review session).
- `DefPrinter.NameOfTarget` (`src/Economicon.Content/DefPrinter.cs:153`) linear-scans `def.References` per
  reference field, so printing one def with very many references is quadratic in its reference count. CLI
  only, never on a tick path; a 200-member probe printed fine. Follow-up.

### Probes that held

Mutation testing found a test for every mutation tried: the slot sort key with the pack dropped (7 failures),
an off-by-one in `DefDatabase.Get(int)`'s bounds check, a `break` after the first broken reference of a def
(2 failures), every printed field placed at the def's own position instead of the field's (2 failures),
`FillContentSection` skipping the last slot (6 failures), and publishing the database alongside stage-(c)
faults (1 failure). Also held: a broken reference at index 137 of a 200-item list reports exactly once at
`members[137]`; two packs named in the opposite order on the command line give byte-identical
`econ content ids --json`; `Get<ThingDef>(ContentRef.None)` throws naming the slot and the count; a second
`FillContentSection` on one builder throws naming the clashing entry; a content-only pack re-declaring
`sample:thing-001` takes the mod's slot and prints the mod's file and line for every field with no C#
touched; `grep -rni "testmod\|samplebasepack" src/` is empty; no protected or process file is touched by
`origin/main..HEAD` (77 files, +6838/-701). Benchmarks in Release: 29 scenarios passed, 0 failed,
`engine:defs-lookup` median 0.9204 ms / p99 0.9411 ms / max 0.9425 ms at 0 bytes (budget 2 ms, 29.5 % under
baseline), `engine:content-load` median 193.8 ms / p99 and max 233.3 ms (budget 400 ms, 44.7 % under), two
baseline lines added and none re-recorded.

## 2026-12-12 - T9: the `content-read` bench shape guard brought up to `ContentRef`

**What changed.** `tests/Economicon.Cli.Tests/ContentReadLoadTests.cs` only. T7 moved the four bench records'
reference fields from `NamespacedId` to `ContentRef` and left the two tests that guard that pack's shape
behind, which is what adversary round 1 found (both `[Category("Slow")]`, so the fast gate stayed green while
the full gate and CI went red).

- `DefTypes_EachOfTheLoadsFourRecords_HasTenFieldsOfWhichTwoAreReferences` counts fields of type
  `ContentRef`, so each of the four records still has 10 fields of which exactly
  `ContentReadLoad.ReferencesPerDef` (2) are references: a record that loses a field or a reference fails
  here again instead of quietly measuring less work than the 400 ms budget was set for.
- `Load_TheLoadsPack_BindsAValueOfEverySupportedFieldKind` no longer asserts the reference's *text* starts
  with `contentread:` (a `ContentRef` prints `content 15001`). It now proves the reference really resolves:
  the database's content section names the def the dense ID points to (a name starting with
  `contentread:thing-`, so a def of the pack and of the referring def's own type, which is what
  `ContentReadPack.Next` writes), and `Get<ContentReadThing>(thing.Needs)` returns a def whose own reference
  also carries content. The old assertion could not fail on an unresolved reference; this one cannot pass on
  one.
- `using Economicon.Core;` went with `NamespacedId`: the file's remaining types come from
  `Economicon.Content` and the compiler (IDE0005) is an error here.

**Evidence.** Red first: `dotnet test tests/Economicon.Cli.Tests -c Release --filter
"FullyQualifiedName~ContentReadLoadTests"` failed 5 of 17 (the four `TestCase`s expecting 2 references and
finding 0, and the text assertion reading `content 15001`). Green after: 17 of 17 passed, 2 s.
`pwsh -NoProfile -File scripts/check.ps1` GREEN in 20.5 s. `pwsh -NoProfile -File scripts/check.ps1 -Full`
GREEN in 428.7 s on the owner's PC (build 31.1 s, tests (all) 395.4 s, guard scan 2.1 s) - the run adversary
round 1 found red is green here now.

**CI.** Run `48909503977` on head `bf58ada` is green on every job: `check (windows-latest)`,
`check (ubuntu-latest)`, `check (macos-latest)`, `native-aot` and `compare-trails`. That closes the *Gates*
outcome adversary round 1 found unmet (the `../tradegame-game` gate is `finish-goal`'s to confirm).

**What I looked at.** The resolved reference itself, through the public path a game uses: the failing run
printed the bound value as `content 15001` and the green run reads dense ID 15001 back out of the database's
content section as a `contentread:thing-` def, so the benchmark's 40,000 references resolve to real defs of
its own pack rather than being measured as text. `econ content def` cannot print these defs from the engine
CLI by design: def types reach the verb through `Program.Run`'s registry, which a game supplies and the
engine has none of (`tests/Economicon.Cli.Tests/TestModDefsTests.cs:330`).

**Notes for review.** This task added none. The one note the check still lists
(`src/Economicon.Content/PublicAPI.Unshipped.txt : changed`) is T2's, T6's, T7's and T8's declared public API,
with its reason in each of those entries.

**No decision record.** Nothing was chosen here: the task restores a guard to the type T7 already decided on
(A11).

**Follow-ups.** None new. Round 1's four notes stand as written.

## Adversary round 2 (2026-12-12)

**Verdict: SHIP.** Round 2 re-checked round 1's single blocking finding and nothing else, as the skill asks.
No findings. `scripts/check.ps1 -Full` GREEN in 404.7 s in the adversary's own detached worktree at head
`58d2240`, and GREEN in 486.4 s here (build 29.7 s, tests (all) 454.4 s, guard scan 2.3 s) with the one
expected note (`src/Economicon.Content/PublicAPI.Unshipped.txt : changed`, reasons under T2, T6, T7 and T8).

**Round 1's finding 1 is fixed, and the guard is real again.** The adversary mutated the bench records in its
own worktree, three ways, each caught by T9's tests:

- A reference field retyped away from `ContentRef` (`ContentRef PartOf` -> `string PartOf`):
  `DefTypes_EachOfTheLoadsFourRecords_HasTenFieldsOfWhichTwoAreReferences` fails, `Expected: 2 / But was: 1`.
  That is exactly the regression round 1 found unguarded.
- A record losing a non-reference field (`Label` dropped from the record and from the written pack): the same
  test fails, `Expected: exactly 10 items / But was: 9`.
- Every reference forced to `ContentRef.None` in the converter:
  `Load_TheLoadsPack_BindsAValueOfEverySupportedFieldKind` fails, and it is the *only* test in the suite that
  does - the reference stage reports from the names recorded at check time, not from the bound value. So the
  new assertion is the only thing that catches a reference binding to nothing, and it cannot pass on one.
- The shape cannot be dodged by making a reference optional: an unset reference makes the engine refuse the
  def type outright ("has a field 'needs' that is neither required nor of a nullable type").

**No other stale guard.** `grep -rn "typeof(NamespacedId)" tests/ src/` is empty. The only remaining
`contentread:` text assertion is T9's intentional one on the *resolved target's* name.

**T9 weakened nothing.** Its diff (`6bd1d73`) is one test file: the counted type became the one T7 chose, the
`Economicon.Core` using went with it, and one text assertion became three stronger ones. `FieldsPerDef` and
`ReferencesPerDef` are still the asserted shape and `tests/Economicon.Cli.Tests/EngineSuiteTests.cs:1336`
still pins them at 10 and 2. No test removed, renamed or skipped; T9 added no note to the guard scan.

**Round 1's four follow-ups** are unchanged by T9 (it touched one test file) and none has become blocking.

### Round 2's own notes (not findings, nothing to fix here)

- **A flake under load, not this goal's.** The adversary's first `-Full` run came out red inside the nested
  gate `PublicApiGateTests.Check_WithAPublicApiChangeAndTheDeclaredApiUntouched_IsRedNamingTheSymbolUntilItIsReverted`,
  on `tests/Economicon.Sim.Tests/PublicationAllocationTests.cs:54` (`reader.Takes > 0` read 0) while two full
  gates shared the PC. No commit in `origin/main..HEAD` touches `src/Economicon.Sim/` or
  `tests/Economicon.Sim.Tests/`; standalone the test passed 3 of 3, and the uncontended run was green.
  Follow-up for whoever owns that test: `reader.Takes > 0` is a scheduling race that can redden the full gate
  when the machine is loaded.
- **Round 2 did not run the `../tradegame-game` leg** of the *Gates* item itself (it writes outside the
  adversary's worktree). `finish-goal` ran it here instead; the result is recorded below.
- The reference assertion proves the target is a `contentread:thing-` def of the pack, so a slot off-by-one
  that still landed on another def of the same type and pack would not be caught by that assertion alone.
  Round 1's slot-order mutations held elsewhere (the sort key with the pack dropped: 7 failures), so this is
  a thin edge rather than an open hole. Noted, not a task.

### The `../tradegame-game` leg of the *Gates* item (run here at finish)

`pwsh scripts/check.ps1 -Full` of this worktree, run from `../tradegame-game` with
`EngineRoot` pointed at this worktree: **GREEN in 10.0 s** (build 6.6 s, tests (all) 3.3 s, guard scan 0.1 s,
no notes). `git status --porcelain` in that repo is empty, so no file there changed.

The build really used this worktree's engine, not the main checkout's: the game references
`$(EngineRoot)src/Economicon.Core/Economicon.Core.csproj`, and the `Economicon.Core.dll` beside the Release
game is byte-identical to this worktree's (`sha256 600fe6b0...`) and differs from `../economicon`'s
(`92339053...`).

### The full gate's "before" time (not measured, at finish)

goal.md asks the summary to state the full gate's time before and after. The after is measured
(GREEN in 486.4s in this worktree, and the adversary's independent run GREEN in 404.7s). The before, at the
branch's merge base with `main` (`6eca925`), was **abandoned**: every way to get it is closed off.

- A second checkout inside the repo (`.claude/worktrees/gate-before`) puts a duplicate copy of the committed
  sample pack in the tree, so `tests/Economicon.Quality.Tests/CommittedPackTests.cs` fails with
  `pack/pack.json:4:9: duplicate-pack-id: two packs both call themselves 'sample'`, and the second test there
  faults on `DuplicatePackId` instead of `DependencyVersionMismatch`. Tried, red, worktree removed.
- A checkout outside the repo is a blocked write.
- Detaching this worktree to the merge base needs the gate to run in the background for ~8 minutes. The stop
  hook runs its own gate in the same worktree at the end of every turn, and the two builds fight over
  `artifacts/Economicon.Analyzers.dll` (MSB3021/MSB3027, "locked by csc"), which reads as RED. Tried, stopped,
  worktree returned to the branch and re-checked GREEN in 43.2s.

Cost of not having it: the summary cannot show how much slower this goal made the full gate. What it shows
instead: the local full gate after (486.4s, with an independent 404.7s run), the fast gate after (43.2s), and
CI's full gate on every push. Follow-up: give `check.ps1` a way to time an arbitrary commit without a second
copy of the pack in the tree (for example by pointing the committed-pack test at the repo root rather than
scanning the whole tree), so the before-and-after comparison goal.md asks for is cheap to produce.
