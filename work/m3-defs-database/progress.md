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
