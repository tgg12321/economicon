# The defs database: one immutable, shared store of loaded content, zero-allocation lookup, broken-reference errors with pack, file and line, dense IDs and the ID table

- **Status:** approved
- **Size:** feature
- **Created:** 2026-12-09, drafted by Claude under the owner's delegation of 2026-12-09 (overnight push; he reviews decisions after the fact)
- **Parent:** m3-content-data-mods
- **Repo:** economicon

## For the owner
**Name:** Fast shared lookup of loaded content
**Summary:** Gathers all loaded game content into one store that running worlds can share, and finds any item in it fast enough never to slow the game. A link to an item that does not exist is reported naming the mod, the file and the line.
**You'll get:**
- Broken links between content items named by mod, file and line
- A million content reads in under a third of one frame
- Any content item shown with the file and line of each value
- Mods' own kinds of content linked and numbered the same way

## Why
After `m3-defs-binding` every def in every loaded pack is bound to an immutable record of its registered type,
with the pack, file and line of each value, but the defs are still loose: a reference field holds the target's
`NamespacedId` unresolved, nothing checks that the target exists, and nothing can find a def quickly. Design §7
asks for cross-references resolved to dense integer IDs; design §4.3 says state refers to content by dense
integer ID and every snapshot carries the table that maps them back to `pack:name`; design §4.1 says defs are
immutable and shared between worlds; design §9 says nothing allocates per tick. The epic gives this child the
database, the dense IDs, filling the ID table, the broken-reference errors, printing a def and the ID table,
and the `content-load` and `defs-lookup` benches. It sits on the critical path: `m3-inheritance-patching`'s
reference errors, `m3-world-content` (worlds built from the database), and through it the rules in a world,
hot reload and saves with a changed pack list all stand on it.

## Done when
Items marked *waits* need M2's content-reference and ID-table types on `main` first; see *Dependencies and
blocked work*. They come last, followed only by the gates. Where an item runs `econ content validate --json`,
it runs the verb the way `m3-defs-binding` shipped it (in-process with the sample and TestMod def types handed
to it, if that is what shipped); no engine file names the sample module or TestMod.
- [ ] **The database.** After stage (b) finds no faults, the loader builds one immutable defs database in
      `Economicon.Content` from the bound defs of every loaded pack, and gives each def a slot: a dense integer
      in one order, chosen and recorded by the spike, that depends only on the loaded content (def types, def
      IDs, pack load order) and never on the order the file system lists files, the thread count or the culture.
      A load whose stages report any fault returns the errors and no database. Tests: the same packs loaded
      twice, once with their files handed over in reverse order and once under the `tr-TR` culture, give every
      def the same slot (all slots folded into one value compared between runs); a lookup by `pack:name` finds
      every loaded def and its slot, and an ID nobody loaded is reported as not found; a lookup by a slot out of
      range, or one that asks for a def type other than the def's own, throws an exception naming the slot and
      the types involved and never returns another def's data; 8 threads reading every field of every def at
      once read exactly what one thread reads. `NamespacedId.Key` is a 64-bit hash, so if the `pack:name` index
      searches by it, every match is confirmed against the whole ID: a test gives two different IDs equal keys
      through the index's internal key function and finds each one, never the other's def. The declared public
      API has no member that changes a database after it is built, and one database can be handed to any number
      of holders (worlds hold it in `m3-world-content`).
- [ ] **Broken references.** The database adds the reference checks of the epic's stage (c) at the place
      `m3-defs-binding` left for it. Every reference field, at the top level of a def, inside a list and inside a
      nested record, is checked against the loaded def IDs, and a reference resolves to a def of any loaded pack
      whichever pack loads first (the epic's Mods proof has base defs refer to TestMod's). For the fault kind
      "reference to a def that does not exist", a test pack set seeded with exactly that one fault makes
      `econ content validate --json` exit 1 and report it exactly once, at the line of the reference, with pack,
      file, line, stage, kind, the referring def's type and ID, the field path and the missing ID, and nothing
      else: one test with the reference at the top level, one in a list, one in a nested record. One pack set
      with broken references in several files of two packs reports all of them in one run, in the fixed order
      `m3-defs-binding` shipped. A pack set with one stage-(b) fault and one broken reference reports only the
      stage-(b) fault. The same packs without the faults exit 0 with no errors. If reference fields name the def
      type they point to (*Agents decide*), a reference to a def of another type is a boundary error with pack,
      file, line, both types and one test, not a new fault kind. A reference to a def a later pack removed is
      `m3-inheritance-patching`'s, not this goal's.
- [ ] **Lookup with no allocation.** After warm-up, reading a def's fields by slot allocates exactly 0 bytes,
      for every supported field kind (`long`, `Fixed64`, `bool`, text, a reference, an element of a list, a
      field of a nested record), proved by a fast test with the `Economicon.Testing` allocation helper at a small
      size. The read path does no text comparison and no hashing of `pack:name` (resolving by `pack:name` happens
      at load, never on the read path).
- [ ] **Printing a def.** One def can be printed by `pack:name` as JSON through `econ content` (the
      sub-option is the agents'): its type, ID and slot, and every field with its value and the pack, file and
      line its value came from; a reference shows the target's `pack:name`. A list longer than the verb's page is
      bounded with a total and paging in the form the verb already uses. An ID nobody loaded exits non-zero
      naming it. A test prints a def bound from a tree assembled from two files (the shape
      `m3-inheritance-patching`'s merged trees take) and reads each field's own file and line back from the
      JSON; `m3-inheritance-patching` extends the same output to parents and patches.
- [ ] **A mod can use it.** In a test pack set, a sample def refers to a TestMod def and a TestMod def refers
      to a sample def: both resolve; a broken reference in a TestMod file gives the same error, with pack, file
      and line, as the same fault in a sample file; TestMod's defs get slots and print with their positions.
      TestMod writes nothing for this beyond its record type and its registration from `m3-defs-binding`, and no
      engine file names TestMod. (TestMod in dense IDs and the ID table: the two *waits* items below.)
- [ ] **Benchmarks.** `econ bench` has the `content-load` and `defs-lookup` scenarios in *Performance*; on the
      owner's PC in Release each exits 0 within its budget, `defs-lookup` at exactly 0 bytes, and each has a
      committed baseline for that PC. The numbers are in progress.md.
- [ ] **Dense IDs** (*waits*). Every reference field resolves to M2's content-reference type, carrying the
      target's dense ID, which is its slot. Lookups by the content-reference type find the same def as lookups
      by slot, at 0 bytes after warm-up (the allocation test above extended). The printed def shows its dense
      ID. A test adds to a pack set one def whose ID sorts before existing ones under the chosen order: at least
      one existing def's dense ID changes, and every `pack:name` still names the same def (what
      `m3-save-pack-changes` remaps). TestMod's defs get dense IDs and their cross-references with sample defs
      resolve to dense IDs, exactly like a sample type's. Both scenarios are re-run and still within budget and
      baseline; a number past its baseline is parked as a question with the measurements, never re-recorded.
      How the content-reference type sits in records or beside them is the agents'; what M2 defined is used as
      defined, never redefined here.
- [ ] **The ID table** (*waits*). The database fills the content entries of M2's ID-table type; if that type
      also maps other IDs (M2's saves remap store IDs through it), those entries are M2's and this goal neither
      fills nor changes them. Every content dense ID maps to its def's `pack:name`, exactly the loaded defs
      (TestMod's included) and no other content, and dense ID to `pack:name` to dense ID gives back the same ID
      for every def. The same packs give an equal table in two runs and under the `tr-TR` culture. The table can
      be printed as JSON through `econ content` in dense-ID order, bounded with a total and paging.
- [ ] **Gates** (at finish, after every item above). `pwsh scripts/check.ps1 -Full` is green here. It is green
      in `../tradegame-game` built against this worktree, with no file in that repo changed. CI on the goal
      branch is green: the three OS jobs (Windows x64, Linux x64, macOS ARM64) and the NativeAOT job.

## Scope
**In:**
- The immutable defs database in `Economicon.Content`: built from the bound defs after stage (b), one slot per
  def in a deterministic order, lookup by `pack:name` and by slot, shareable by many holders, and its declared
  public API.
- The stage-(c) reference checks and the "reference to a def that does not exist" errors in
  `econ content validate --json`.
- Zero-allocation reads by slot, the allocation test, the `defs-lookup` and `content-load` scenarios and their
  baselines.
- Printing one def by `pack:name` with each field's position.
- Dense IDs through M2's content-reference type and filling the content entries of M2's ID-table type; printing
  the ID table (*waits*).
- TestMod's defs in all of the above.
- Decision records for: the database layout, the `pack:name` index, the slot (dense ID) order, whether
  dense IDs are per type or global, whether reference fields name their target type, and how resolved
  references are kept.

**Out:**
- The content-reference type and the ID-table type themselves, and any entry of the ID table that is not
  content (M2's, defined by `m2-snapshots`' early task; epic, *Decisions already made*).
- `parent`, add, replace, patch and remove, references to removed defs naming the removing pack, and parents
  and patches in the printed def (`m3-inheritance-patching`).
- The canonical writer, the round trip and the fingerprint (`m3-fingerprint`).
- Worlds holding the database, def types through `IModule`, content references in stores and entity
  components, world settings and tunable defaults as defs, defs and the ID table through M2's state queries
  (`m3-world-content`).
- Snapshots carrying the ID table, remapping a save through it, refusals (`m2-snapshots`, `m3-save-pack-changes`).
- Swapping the database on hot reload (`m3-hot-reload`); here it is only built once and never changed.
- Rules (`m3-rules-compile`, `m3-rules-world`).
- Loading mod code into the `econ` process (M6); text, art and audio as content; any real game content; any
  change to `tradegame-game`.

## Decisions already made
- **State refers to content by dense integer ID through the content-reference type, and the ID table maps
  them back to `pack:name`** (design §4.3, §6; epic). M2 owns both types; M3 fills dense IDs and the table's
  content entries (epic, *Who builds what across M2 and M3*). This goal never defines its own version of either.
- **Defs are immutable after load and shared between worlds** (design §4.1, epic). Def values are tier L
  inputs, not in snapshots or the hash trail (epic).
- **Cross-references are resolved to dense integer IDs at load** (design §7).
- **Every content error names the pack, file and line**; validation runs in stages, every fault of a stage
  reported, a later stage only when the earlier ones found none (design §7, epic *Precise errors*). A bad pack
  fails at load and never crashes a running world (epic).
- **Nothing allocates per tick** (design §9); loading runs as a background job and may allocate (epic,
  *Performance*).
- **`Economicon.Content` is tier L** (epic); this code builds under the determinism bans and analyzers.
- **A module's def type is handled exactly like an engine type** (design §2 principle 3), through the
  registry `m3-defs-binding` shipped.
- **What this goal uses from `m3-defs-binding`** (on `main` before this goal starts): the def-type registry,
  bound defs with the position of every field, the stage pipeline with the place for stage (c), the verb's
  error output and paging, the sample base pack and TestMod's def type, and the `content-read` scenario's
  generated content. Use what it shipped, not names guessed here.
- **No new package** (epic). Anything used here is part of .NET itself.
- **Implementation choices are researched** (workflow doc, *Decide with evidence*).

## Approach
0. The branch is made from `main` once `m3-defs-binding` is on `main` (`m3-content-packs` reaches it first).
   The tasks that need M2's types come last; each merges `origin/main` first.
About eight tasks, in this order:
1. Spike, measured on the `defs-lookup` and `content-load` shapes: at least two database layouts (for example
   one array of records per def type indexed by slot, against one array of all defs with a type check per
   read), at least two `pack:name` indexes (for example a sorted array searched by the ID's 64-bit key, which
   is a hash, so every match is confirmed against the whole ID, against .NET's frozen dictionary), and the slot
   order (for example global ordinal order of `pack:name`, against per type then ordinal, against pack load
   order then ordinal), recording for each order which IDs move when a mod adds a def. Settles per-type or
   global IDs and whether reference fields name their target type.
2. The database: build after stage (b), slots, lookups by `pack:name` and slot, the key confirmation, the order
   and thread tests.
3. Stage (c): the reference checks and errors, TestMod and sample cross-references.
4. The zero-allocation read test and the `defs-lookup` scenario with its baseline.
5. The `content-load` scenario with its baseline.
6. Printing a def with each field's position.
7. *Waits:* dense IDs through M2's content-reference type, TestMod in them; the scenarios re-run.
8. *Waits:* filling the ID table's content entries, printing it, TestMod in it; the gates.

Rejected: resolving a reference by `pack:name` at each read (text hashing on the tick path, which breaks the
0-byte and 2 ms budget); a database changed in place after build (design §4.1; hot reload swaps a whole new
one); defining an interim content-reference type in M3 (the epic gives the type to M2 so snapshots need not
wait on three M3 children; two types would have to be reconciled); holding the whole goal until `m2-snapshots`
lands (the database, the lookup, the reference errors and the benches need no M2 type, and this goal is on
M3's critical path).

## Performance
Measured on the owner's PC (Ryzen 9 9950X3D) by `econ bench`, Release build. Loading runs as a background job
(design §4.2), so it may allocate; the lookup runs inside a tick and allocates zero bytes after warm-up.

| Scenario | Budget | Where the number comes from |
|----------|--------|-----------------------------|
| `content-load`: `content-read` plus resolving references and building the database | median ≤ 400 ms | provisional |
| `defs-lookup`: 1,000,000 reads of a def field by dense ID inside a tick | median ≤ 2 ms, 0 bytes | provisional; 0 bytes from design §9 |

`content-read` is `m3-defs-binding`'s scenario (20,000 defs of 4 types in one pack, 10 fields and 2 references
each; 1 thread); its generated content is reused, and generating it is not measured. Before the *Dense IDs*
item lands, `defs-lookup` reads by slot, which is the same integer the dense ID will carry. Budgets follow the
epic's rule: measure early, a met budget stands, a miss is parked with the measurements while other tasks go
on, and agents may tighten a number but never loosen it. Measured while other lanes run, a pass stands and a
miss is re-measured once the PC is quieter before it counts. Developer loop: no new limit; each fast test stays
within the gate's 1 s (full-size runs go in the slow tier). The summary states the full gate's time before and
after.

## Moddability
A def type a C# module registers gets slots, reference checks, precise broken-reference errors, zero-allocation
lookup, printing with positions, dense IDs and a place in the ID table with no extra code: the database knows
types only through the registry, for the engine, the sample types and `TestMod` alike. A mod's defs and base
defs refer to each other freely by `pack:name`, whichever pack loads first. A modder can print any def by
`pack:name` and see the file and line of each value. No hooks, callbacks or options for modders. Proof: the
*Done when* item "A mod can use it" and the TestMod parts of *Dense IDs* and *The ID table*.

## Visibility
`econ content validate --json` reports every broken reference with pack, file, line, stage, kind, the referring
def's type and ID, the field path and the missing ID, bounded with a total and paging. One def can be printed by
`pack:name` with its slot or dense ID and each field's value and position. The ID table's content entries (dense
ID to `pack:name`) can be printed in dense-ID order, bounded with a total and paging.

## Agents decide / owner decides
**Agents decide (record the choice in progress.md):** the database layout; the `pack:name` index; per-type or
global dense IDs; whether reference fields name their target def type; how resolved references are kept (in the
records or beside them) and how the content-reference type is used there; the lookup's public shape (for
example a typed table fetched once and indexed by slot); the exception types; the `econ content` sub-options
and JSON shapes for printing a def and the ID table; the non-zero exit code for an unknown ID (following the
verb's existing codes); how the scenarios' content is generated beyond `content-read`'s; internal naming,
namespaces and file layout; public member names.
**Decided by agents under the 2026-12-09 delegation, recorded as assumptions in questions.md and listed in the
summary for the owner's review after the fact:** the dense-ID order (it decides which IDs move when a mod adds
or removes content, which every save remap goes through; epic, *Agents decide*); that a reference may point to
a def of any loaded pack, whichever loads first; if reference fields name a target type, that a reference to a
def of another type is an error.
**Owner decides (park in questions.md):** loosening any budget; re-recording a baseline; any package; any
process file; anything that weakens a check; any departure from the design or from the epic's split of the
content-reference and ID-table types to M2; a design decision with a significant trade-off that is costly to
change later (workflow doc, *Stop for the owner*); any game-design or creative content.

## Owner files this goal may change
- `src/**/PublicAPI.*.txt`: declare the database, its lookups, the reference-error kind if it is public, the
  printing entry points, and any member the scenarios or TestMod need

## Dependencies and blocked work
- M1 on `main`: `m1-measurement` (the `Economicon.Testing` allocation helper, `econ bench`, the scenario API,
  baselines), `m1-rng-ids` (`NamespacedId` and its 64-bit key), `m1-fixed-math` (`Fixed64`),
  `m1-determinism-analyzers`, all there. No further M1 child is needed.
- M3: `m3-defs-binding` on `main` before this goal starts (it brings `m3-content-packs` with it).
- M2: **M2-snapshots**, the M2 epic's child `m2-snapshots` (no folder yet), whose early task puts the
  content-reference type and the ID-table type in `Economicon.Content`. Tasks 7 and 8 (*Dense IDs* and *The
  ID table*, TestMod's part in each included) need them.

Start at once: the spike, the database, the stage-(c) reference checks, the zero-allocation lookup, both
scenarios with their baselines, and printing a def. The tasks that need M2's types come last. Each merges
`origin/main` first; if the content-reference and ID-table types are not in `Economicon.Content` on `main`, the
task is marked blocked with the reason "waits on `m2-snapshots` reaching main" (not an owner question), and the
orchestrating session restarts the autopilot when the types land.

## Risks and unknowns
- **M2's types arrive late.** `m2-snapshots` starts only once `m1-entities` is on `main`, and the M2 epic's
  Breakdown does not yet list the early type task the M3 epic counts on (M3 epic, *Risks*: the orchestrating
  session puts that task first in its child). Until then this goal's last two tasks stay blocked and
  `m3-world-content` waits on them; everything else is built first so the wait costs only those two tasks.
- **The ID table is shared with M2.** M2's saves remap store IDs through the same table, so this goal fills only
  its content entries. If M2's type has no clear place for them, that is raised with the orchestrating
  session's M2 lane, not solved by a second type here.
- **The ID key is a hash.** `NamespacedId.Key` is a 64-bit hash of the text, so two different IDs can share
  it; a key match is never trusted alone. The spike measures the cost of confirming the whole ID.
- **The slot order is the dense-ID order.** Which IDs move when a mod adds a def decides what every save remap
  touches, and the epic's save proof needs an order under which the sample mod moves at least one ID. Cheap to
  change now, costly once saves exist; record it as an assumption and test it in the *Dense IDs* item.
- **The lookup path changing under its baseline.** The *Dense IDs* task reads through M2's type after the
  `defs-lookup` baseline is committed; the dense ID is the slot, so the read path should not move. If it does,
  the miss is parked, never re-recorded.
- **2 ms for 1,000,000 reads** is about 2 ns per read: a type check, a virtual call or a bounds check per read
  can matter. The spike measures the layouts on this shape first.
- **Records hold lists and text as objects.** Reading them must not allocate (no enumerator boxing, no copies);
  the allocation test covers every field kind.
- **What the CLI knows.** Before M6 the `econ` process loads no mod code; follow how `m3-defs-binding` reached
  the verb with the sample and TestMod types, and say in the summary which command or test shows the output.
- **Busy PC:** budgets are judged as the epic says.
- **Context size.** Plan the spike and its implementation as separate tasks.

## How the owner will check it
1. `pwsh scripts/check.ps1 -Full`: green.
2. The validation run the summary names, on a pack set with a broken reference in a sample file and one in a
   TestMod file: exit 1, one error each with pack, file, line, the referring def and field, and the missing ID;
   the same packs without the faults: exit 0.
3. The print commands the summary names: one def with each value's file and line; the ID table with every def.
4. `dotnet run -c Release --project src/Economicon.Cli -- bench <suite> --json` (the summary names the suite):
   exit 0, `content-load` and `defs-lookup` listed with their numbers and baselines.
5. Read in `work/m3-defs-database/progress.md`: the layout, index and order decision records with their
   measurements, and in questions.md the assumptions made under the delegation.
6. GitHub Actions on the goal branch: the three OS jobs and the NativeAOT job, all green.
