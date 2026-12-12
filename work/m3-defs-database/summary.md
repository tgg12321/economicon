# Fast shared lookup of loaded content

## For the owner
**What changed for you:**
- All loaded content sits in one store every world can share
- A link to missing content names the mod, the file and the line
- Any content item prints with the file and line of each value

**Before you merge:**
- Check the numbering order picked for content: every future save remap goes through it
- You cannot see the link errors or a printed item from the command line until mods can load
- The long check can fail on an unrelated flaw if two long checks run on this PC at once

## Details

### What was built

`Economicon.Content` now builds one immutable `DefDatabase` from the bound defs of every loaded pack once
stage (b) finds no faults (a load with any fault returns the errors and no database). Each def gets a slot -
pack load order, then the def's own ID ordinal inside the pack - which is also its dense ID. Lookup is by
`pack:name` through a `FrozenDictionary<NamespacedId, int>` built at load, or by slot / `ContentRef` on the
read path, which compares no text and hashes nothing. Stage (c) checks every reference field (top level, in a
list, in a nested record, across packs in either direction) against the loaded def IDs and reports
`missing-reference` with pack, file, line, column, the referring def's type and ID, the field path and the
missing ID. References resolve to M2's `ContentRef` inside the def's own record, filled by a second read of
the def's checked bytes once slots are numbered, so following a reference is a field read on a record game
code already holds. `econ content def --id <pack:name> <pack>...` prints a def's type, ID, slot and every
field with its value, dense ID and the pack, file and line that value came from, paged like the verb's other
lists; an unknown ID exits 4. `econ content ids <pack>...` prints the ID table's content section in dense-ID
order, paged. `DefDatabase.FillContentSection(IdTableBuilder)` fills the content entries of M2's ID table and
touches no other section.

### How to see it working

- The gate: `pwsh -NoProfile -File scripts/check.ps1 -Full`.
- The benches: `dotnet run -c Release --project src/Economicon.Cli -- bench engine --json` - 29 scenarios,
  `engine:content-load` and `engine:defs-lookup` listed with their numbers and baselines.
- The broken-reference reports, the printed def and the printed ID table come out of test runs, not the
  shipped `econ` binary: def types reach the verb through the registry a game supplies, and the engine CLI is
  handed none until the mod loader exists (M6). The commands that show them:
  - `dotnet test tests/Economicon.Cli.Tests --filter "FullyQualifiedName~ContentValidateReferencesTests" --logger "console;verbosity=detailed"`
  - `dotnet test tests/Economicon.Cli.Tests --filter "FullyQualifiedName~ContentDefPrintTests|FullyQualifiedName~TestModDefsTests" --logger "console;verbosity=detailed"`
  - `dotnet test tests/Economicon.Cli.Tests --filter "FullyQualifiedName~ContentIdsTests" --logger "console;verbosity=detailed"`

### Benchmarks (owner's PC, Ryzen 9 9950X3D, Release, agent job on processors 16-31)

| Scenario | Median | Baseline | Budget | p99 | Bytes |
|----------|--------|----------|--------|-----|-------|
| `engine:content-load` | 193.63 ms | 350.28 ms (-44.7 %) | 400 ms | 223.52 ms | load path, no budget |
| `engine:defs-lookup` | 0.9302 ms | 1.3048 ms (-28.7 %) | 2 ms (1,000,000 reads) | 1.1330 ms | **0** |

Both budgeted numbers are inside budget and under baseline. No budget was loosened and no baseline
re-recorded. Two baseline lines were added in `benchmarks/baselines.jsonl`, both first baselines.

### Adversary

- **Round 1 (2026-12-12): FIX FIRST.** One blocking finding: the `content-read` bench shape guard in
  `tests/Economicon.Cli.Tests/ContentReadLoadTests.cs` was stale after T7 moved the bench records'
  reference fields to `ContentRef`, so the full gate and CI were red and the benchmark's shape was
  unguarded. Became T9 and was fixed. Four notes were accepted as follow-ups (listed below).
- **Round 2 (2026-12-12): SHIP.** No findings. Three mutations of the bench records (a reference retyped
  away from `ContentRef`, a record losing a field, every reference forced to `ContentRef.None`) were each
  caught by T9's tests, and the reference assertion is the only test in the suite that catches a reference
  binding to nothing.
- **Disagreements:** none. Every round-1 and round-2 finding was accepted.

### Assumptions made (questions.md; any can be reversed)

- A1: proof that needs the owner's PC, the build server or the game repo is recorded output in progress.md.
- A2: speed-trial code is throwaway and git-ignored; each baseline is recorded once, when its check is new.
- A3: checking links between content items is a stage of its own, added after the existing stages.
- A4: content is numbered mod by mod in load order, and by name inside a mod.
- A5: one number space for every content item, not one per kind of item.
- A6: a link may point at any kind of item, and the kind is checked when the link is read.
- A7: content from any mod can link to content from any other, whichever loads first.
- A8: a mod declaring a content item the base game already has replaces it.
- A9: the whole-load speed check measures the same work as the reading check beside it.
- A10: the two-file check reads the printed values, not the printed text.
- A11: a reference sits in the def record itself, filled by a second pass over the def's own text.
- A12: the names a reference was written with are interned as they are read.
- A13: the ID table is printed by a sub-verb of its own, `econ content ids`.

### Decision records (progress.md)

- The database layout: one array of all defs with a type check per read, over one array per def type - meets
  the budget with 2.9x headroom at 0 bytes and needs no indirection.
- The `pack:name` index: `FrozenDictionary<NamespacedId, int>` over a sorted key array - 7.7x faster to look
  up and 19x faster to build, and no hash collision to confirm on the read path.
- The slot order: pack load order, then the def's own ID ordinal inside the pack.
- Finding a def's references: the reference places precomputed per def type once per load, over walking the
  metadata per def - 2 to 9 % faster and 100 MB less allocated per run of the 20,000-def scenario.
- Why a read by slot cost 3.4 ns: the out-of-range message moved into a method of its own so `Get` is small
  enough for the compiler to inline - 3.2x faster.
- What `defs-lookup` reads: a tick reads one whole-number field per draw and folds it with the tick number.
- What `content-load` measures: the whole load in one call, with generating and writing the pack outside the
  measured ticks.
- How a printed def is shaped: one flat list of fields, each with its own path, so a fault and a printed def
  name the same field the same way and the verb's existing paging fits.
- Where the printing lives: the engine gives the fields as data, the verb shapes and pages them.
- What a run exits with for an ID nobody loaded: a code of its own, 4, beside the verb's existing 0 to 3.
- Where a resolved reference lives: in the record, filled by a second read of the def's own checked text.
- How a reference's written names are kept: interned as they are read, through a span lookup, so checking a
  def still allocates nothing.
- How the database fills the ID table: `FillContentSection(IdTableBuilder)` adds to a builder the caller
  owns, so one table carries both the stores' section and the content's without changing M2's save format.

### Notes for review (from `check.ps1 -Full`; not failures)

- `src/Economicon.Content/PublicAPI.Unshipped.txt : changed (the declared public API)` - the declared list of
  public members the goal's own *Done when* items add: the database and its lookups (T2), the printing
  entry points (T6), the reference type's use (T7) and `FillContentSection` (T8). Reasons are in progress.md
  under each of those tasks. No other note.

### Questions still parked

None. Every question raised was decided and recorded as an assumption.

### Follow-ups (not tasks in this goal)

- The bench harness prints `bytesAllowed: 0` for a load scenario that is allowed to allocate; it should state
  the allowance instead. For whoever owns the bench harness.
- Lookup cost grows with database size through cache misses, not algorithm: 1,000,000 random reads cost
  1.04 ms at 20,000 defs, 2.05 ms at 80,000, 7.78 ms at 320,000, 0 bytes at every size. The 2 ms budget is
  defined on the 20,000-def shape and holds there with room; re-measure if a game's content ever grows that
  far.
- A def a later pack re-declares still faults the whole load if *its* reference is broken, although it gets
  no slot, so a mod cannot repair a base def's broken reference by re-declaring it. For
  `m3-inheritance-patching`, which owns re-declared defs.
- `src/Economicon.Content/DefTypeRegistry.cs:163` tells a mod author a reference field is "of the form
  'pack:name'" but never names `ContentRef`, so a mod still holding a `NamespacedId` field is given no type
  to switch to. A message change with its own message test.
- `DefPrinter.NameOfTarget` (`src/Economicon.Content/DefPrinter.cs:153`) linear-scans `def.References` per
  reference field, so printing one def is quadratic in its reference count. CLI only, never on a tick path; a
  200-member probe printed fine.
- `tests/Economicon.Sim.Tests/PublicationAllocationTests.cs:54` asserts `reader.Takes > 0`, a scheduling race
  that can turn the full gate red when two full gates share the PC. Nothing this goal touched; it reddened
  one of the adversary's runs and passed 3 of 3 standalone.
- A reference field cannot be optional: `NamespacedId?` is a nullable value type `DefFieldType.Of` does not
  recognise, so a def type wanting an optional reference has to hold it in an optional nested record.
  Nothing in the repo needs one.
- Nothing yet hands the database's content section to a save: `WorldSnapshot` still builds its table with the
  store section alone. Wiring them together is `m3-world-content`'s, where a world first holds a database.
- `econ content ids` builds the whole table to print one page: 20,000 entries sorted once per run of a
  command that already reads every pack from disk.
- The full gate cannot be timed at an arbitrary commit: a second checkout inside the repo gives
  `CommittedPackTests` two packs named `sample`, and a checkout outside it is a blocked write. Pointing
  that test at the repo root instead of scanning the whole tree would make the comparison cheap.

### Gates

- `pwsh -NoProfile -File scripts/check.ps1 -Full` in this worktree: **GREEN in 486.4s** (build 29.7s,
  tests (all) 454.4s, guard scan 2.3s), with the one note above. The adversary's independent run in its own
  detached worktree at the same head: GREEN in 404.7 s.
- The same gate run from `../tradegame-game` with `EngineRoot` pointed at this worktree: **GREEN in 10.0s**
  (build 6.6s, tests (all) 3.3s, guard scan 0.1s, no notes), and `git status --porcelain` in that repo is
  empty, so no file there changed. The build really used this worktree's engine: the `Economicon.Core.dll`
  beside the Release game is byte-identical to this worktree's and differs from `../economicon`'s.
- Full gate time at the branch's merge base with `main`, for comparison: **not measured**. Three ways to
  get it are all closed off: a second checkout inside the repo puts a duplicate copy of the committed
  sample pack in the tree, so `CommittedPackTests` fails on `duplicate-pack-id`; a checkout outside the
  repo is a blocked write; and detaching this worktree to the merge base needs a long background gate,
  which collides with the stop hook's own gate over `artifacts/Economicon.Analyzers.dll`. The
  before-and-after comparison that is available: the fast gate is **GREEN in 43.2s** here, and CI runs
  the full gate on every push (below).
- CI on the branch head (`c99feeb`, run `48915300542`): all five jobs green - `check (windows-latest)`,
  `check (ubuntu-latest)`, `check (macos-latest)`, `native-aot` and `compare-trails`. The last commit that
  changes code, `bf58ada`, was green on the same five jobs in run `48909503977`; every commit after it
  touches `work/m3-defs-database/` only, including the finish commit this summary goes in.
