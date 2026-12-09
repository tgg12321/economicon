# Mods that add, change and remove content: inheritance through `parent`, add, replace, patch and remove across packs, per-field provenance and the sample data mod

- **Status:** approved
- **Size:** feature
- **Created:** 2026-12-09, drafted by Claude under the owner's delegation of 2026-12-09 (overnight push; he reviews decisions after the fact)
- **Parent:** m3-content-data-mods
- **Repo:** economicon

## For the owner
**Name:** Mods that add, change and remove content
**Summary:** Lets mods add content, replace it, change single values in it or remove it, whether the base game or another mod brought it. Content can also build on other content and change only what differs. Every value can be traced to the mod, file and line it came from.
**You'll get:**
- Mods that add, replace, change or remove any content, no programming
- Content that builds on other content, changing only what differs
- Each value traceable to the mod, file and line it came from
- Clear errors when a mod changes or builds on content that isn't there

## Why
After `m3-content-packs` and `m3-defs-binding` the engine reads packs in load order and binds each def's
position tree to a typed record, but every pack only adds: a later pack cannot change, replace or remove what an
earlier one brought, and no def can build on another. Design §7 lists inheritance (`parent`) as a def feature
and says a pack can add, replace, patch (field-level merge) and remove any def; design §2 principle 3 says the
base game is the first pack, so a mod reaches the base game's content only through these operations. The epic's
*Approach* step 2 puts merging on the position tree before binding, so that a field-level patch knows which
fields were written and every merged value keeps the pack, file and line it came from. `m3-defs-binding` already
reserved the field names this goal gives meaning to (`parent`, `add`, `replace`, `patch`, `remove`, in its
`ReservedFieldNames`) and made a file that uses them a boundary error until now. `m3-fingerprint` (canonical
writer and round trip), `m3-world-content` (the data mod in a world) and `m3-save-pack-changes` (a save after
the data mod is added or removed) all start from what this goal resolves.

## Done when
Items marked *waits* need another child on `main` first; see *Dependencies and blocked work*. Where an item runs
`econ content validate --json`, the tests run the verb the way `m3-defs-binding` shipped it (in-process with the
sample and TestMod def types handed to it, if that is still how it works); no engine file names the sample
pack, the sample data mod or TestMod. Type names below are those on `m3-defs-binding`'s and `m3-content-packs`'
branches on 2026-12-09 (`DefTypeRegistry`, `DefBinder`, `BoundDef`, `BoundField`, `ContentPosition`); use what
ships.
- [ ] **The reserved names take effect.** The five names this goal owns (`parent`, `add`, `replace`, `patch`,
      `remove`) stop being `m3-defs-binding`'s "used before the feature lands" boundary error, and the test
      that held that error is rewritten for the new behavior with a one-line reason in progress.md. `type`
      and `id` keep their meaning. A def type that declares a field under any of the seven names is still
      refused when it is registered (that test stays green, unchanged).
- [ ] **Inheritance.** A def that names another def of the same type in `parent` resolves to its parent's
      resolved fields with its own fields written over them; chains resolve through any number of levels up to
      the limit in *Agents decide*. Tests: a field the child sets keeps the child's value; a field it leaves out
      takes the nearest ancestor's value; three levels resolve; a nested record merges by the rule in *Agents
      decide*, and a list by its rule; the resolved def binds to its record through `m3-defs-binding`'s binder
      (`DefBinder`) with no new binding code and no change to how a def type is declared. A def with a parent
      is checked for missing required fields on its resolved form (a required field may come from its parent):
      a field missing there is reported once, in stage (c), with `m3-defs-binding`'s missing-required-field
      kind, at the line where the def starts, and never also in stage (b); a def with no parent keeps
      `m3-defs-binding`'s stage-(b) check on its own fields, and those tests stay green unchanged. Parent
      resolution is iterative or otherwise bounded, never a recursion a long chain can overflow (a test at the
      limit and one past it).
- [ ] **Operations across packs.** In load order, each pack's defs act on the defs as they stand after every
      earlier pack: a def with a new ID is added; a def with an ID an earlier pack declared replaces it whole
      (replace by repeated ID, epic *Decisions already made*); an explicit replace does the same; a patch
      writes only the fields it names and every other field keeps its earlier value (including fields it does
      not name inside a nested record, by the merge rule); a remove takes the def out. Inheritance resolves
      after all packs' operations, so a patch to a parent reaches every child that does not set that field
      itself. Tests, each through the public loading API with packs of no game meaning: one per operation;
      two mods patching different fields of one def both apply; two mods patching the same field leave the
      later pack's value; a replace after a patch drops the patch; a patched parent's field reaches a child
      that leaves it out and not one that sets it; a replaced parent's fields reach its children; a removed
      def is absent from the result. The result is the same whatever order the packs and files are handed in
      (load order and ordinal file order decide), and the same under the `tr-TR` culture.
- [ ] **Precise errors, stage (c).** This goal adds to stage (c) its fault kinds from the epic: missing parent,
      parent cycle, and patch, replace or remove of a def that does not exist (a test each for patch, replace
      and remove). For each, a test pack set seeded with exactly that one fault makes `econ content validate
      --json` exit 1 and report it exactly once, at its line, with pack, file, line, stage, kind and the IDs
      involved, and nothing else: a missing parent names the child, the missing ID and, when a later pack
      removed it, that pack and the line of its remove; a parent cycle is one error naming every def in the
      cycle; an operation on a missing def names the operation, the target ID and, when an earlier pack
      removed it, that pack. One pack set with every kind this goal adds, one per file, reports all of them in
      one run; the same packs without the faults exit 0 with no errors. No follow-on errors: a def whose
      parent, directly or through others, is missing or in a cycle gets no error of its own for that; a def
      that cannot be resolved is not checked for missing required fields; stage (c) runs only when stages (a)
      and (b) found none, and each patch body's and replacing def's own fields are checked in stage (b)
      against their def type like any def's (unknown field, wrong type, bad number). Boundary errors, each
      with pack, file, line and a plain message and one test, not counted as new kinds: a parent of another
      def type; an operation or repeated ID whose def type differs from its target's; two operations on one
      def ID in one pack (both lines); an explicit add of an ID that already exists, if *Agents decide* makes
      add strict; each case of the merge rules the goal does not handle; the operation forms *Agents decide*
      rules out; and every limit being passed.
- [ ] **Where each value came from.** The resolved def gives, through the public API (by default the
      per-field positions `BoundDef` already carries, read from a merged tree in which every value keeps its
      own position), the pack, file and line of every field's value: the def's own file, the ancestor it came
      from, or the patch that set it last. Tests: a field set by the def itself, one inherited from a
      grandparent, one set by a patch, one inherited from a patched parent (the patch's position, not the
      parent's file), one inside a nested record set by a patch while its sibling keeps the base position, and
      one from a replace (the replacing pack's file). An error on a resolved def's field names the position
      its value came from.
- [ ] **Sample data mod.** A synthetic data mod under `samples/`, IDs in its own pack (no game names, meaning or
      numbers), whose manifest declares a dependency on the sample base pack (`m3-defs-binding`'s, under
      `samples/`), so it loads after it. The sample base pack gains what the mod needs, synthetic as before: a
      parent def with two children, one that sets the field the mod patches and one that leaves it out, and a
      def nothing refers to. The mod adds a def, replaces a def, patches one field of a def, removes the def
      nothing refers to, and patches the parent so that the child that leaves the field out inherits the
      change and the other does not. A test per change checks the resolved result field by field, with the
      base pack's other fields kept and each field's source as in the item above. The base pack loaded alone
      still loads with zero errors, and its existing tests stay green unchanged. No engine file, test helper or
      base-pack file names the mod. Later M3 children extend it.
- [ ] **A mod can use it.** A def type that `testmods/TestMod` registers through the public registry
      (`DefTypeRegistry`) gets inheritance and all four operations with no code beyond what `m3-defs-binding`
      asked of it: a test pack inherits from, patches, replaces and removes `testmod:` defs, and a test of
      TestMod's code checks each result. A seeded fault of each kind this goal adds, in a TestMod def file,
      gives the same error, with pack, file and line, as the same fault in a sample type's file.
- [ ] **Untrusted files.** CsCheck fuzz tests over at least 10,000 generated pack sets of random parent graphs
      and operations (and mutations of the sample packs): never an unhandled exception or stack overflow, no
      case takes more than the per-case timeout agents set for a busy PC, every failure is a reported error
      with pack, file and line, and the same input gives the same result twice. Long parent chains, wide
      inheritance and many operations on one def hit the limits in *Agents decide* and are reported naming the
      limit. A failing case prints the seed that reproduces it.
- [ ] **References to removed defs.** A def field that refers to a def a later pack removed is reported once,
      naming the referring def and field, the removed ID, and the pack (with file and line) that removed it,
      at the referring value's line; removing a def another def refers to fails this way (the epic's **Data
      mod** item), and removing one nothing refers to does not. With this, the stage-(c) pack set holding every
      stage-(c) kind (this goal's and `m3-defs-database`'s) reports all of them in one run. *Waits* on
      `m3-defs-database` (reference resolution).
- [ ] **In the database, and visible.** The **Sample data mod** checks run again against `m3-defs-database`'s
      database, looking defs up by `pack:name` and dense ID. One resolved def printed by `pack:name` through the
      print `m3-defs-database` ships shows each field with the pack, file and line its value came from (its own
      file, a parent or a patch), with `--json`, in bounded output; progress.md shows it on the sample data
      mod's patched parent and one of its children. *Waits* on `m3-defs-database`.
- [ ] **Benchmark.** `econ bench` has the scenario in *Performance*; on the owner's PC in Release it exits 0
      within its budget and has a committed baseline for that PC. The numbers are in progress.md, with the
      merge-only time measured early (see *Performance*). *Waits* on `m3-defs-database` (`content-load`).
- [ ] **Gates.** `pwsh scripts/check.ps1 -Full` is green here. It is green in `../tradegame-game` built against
      this worktree, with no file in that repo changed. CI on the goal branch is green: the three OS jobs
      (Windows x64, Linux x64, macOS ARM64) and the NativeAOT job.

## Scope
**In:**
- Giving meaning to the five reserved names this goal owns, retiring `m3-defs-binding`'s boundary error for
  them.
- `parent`: resolution on the position tree, the same-type rule, the chain limit, missing-parent and
  parent-cycle errors, the required-field check on resolved defs that have a parent.
- The merge rules on the position tree (scalars, nested records, lists), with a boundary error for any case not
  handled.
- Add, replace (explicit and by repeated ID), patch and remove across packs in load order; the errors for an
  operation on a missing def; the boundary errors.
- Binding the resolved defs through `m3-defs-binding`'s binder, after resolution.
- Per-field provenance on the resolved def, in the public API.
- Stage (c)'s parent and operation checks in `econ content validate --json`, attached where `m3-defs-binding`
  left the place for stage (c).
- Fuzz tests and limits for parent graphs and operations.
- The synthetic sample data mod and the base-pack defs it needs; TestMod's def type under inheritance and the
  operations.
- Once `m3-defs-database` is on `main`: errors for references to removed defs naming the removing pack; the data
  mod checked in the database; provenance in its printed def; the scenario in *Performance* and its baseline.
- Decision records for: the operation file form and its use of the reserved names, the merge rules, the order of
  operations and inheritance, the parent rules and chain limit, how provenance is stored, the required-field
  rule for defs with a parent.

**Out:**
- The reader, packs, load order and stage (a) (`m3-content-packs`); binding, the registry, stage (b), the
  reserved names themselves (`m3-defs-binding`).
- Dense IDs, reference resolution, the database, the ID table, printing a def and printing the ID table
  (`m3-defs-database`). This goal adds the removing pack to its broken-reference errors and provenance to its
  print, nothing more.
- The canonical def writer, the round trip and the fingerprint (`m3-fingerprint`).
- The data mod in a world, world settings and tunable defaults as patchable defs (`m3-world-content`); the save
  remap and refusal (`m3-save-pack-changes`); patching rule fields as rules (`m3-rules-world`).
- Abstract (template-only) defs, finer list operations (insert, remove one entry), and a patch that clears an
  optional field, unless *Agents decide* settles one within this goal's tests; each otherwise is a boundary
  error and a follow-up line.
- Hot reload; JSON Schema for operations; any real game content; any change to `tradegame-game`.

## Decisions already made
- **Inheritance (`parent`) and the four operations** (design §7, epic): add, replace, patch (field-level merge)
  and remove, on any def, including def types registered by C# modules.
- **Merging works on the position tree before binding** (epic, *Approach*), so a patch knows which fields were
  written and every merged value keeps its pack, file and line. The binder is `m3-defs-binding`'s, unchanged in
  how a def type is declared.
- **A def declared again by ID in a later pack replaces the earlier one** (epic, reading of design §7). A def ID
  declared twice in one pack stays `m3-defs-binding`'s error.
- **Operations apply in load order** (`m3-content-packs`), and within a pack in ordinal file path order (the
  order `m3-content-packs`' lookup lists a pack's files in).
- **The fault kinds and stages are the epic's** (*Precise errors*): this goal adds missing parent, parent cycle,
  and patch, replace or remove of a def that does not exist to stage (c), and the removing pack to "reference
  to a def a later pack removed"; every fault of a stage is reported, no error is a follow-on of another.
- **The reserved field names** are `type`, `id`, `parent`, `add`, `replace`, `patch`, `remove`
  (`m3-defs-binding`'s decision record, its questions.md A5); this goal gives meaning to the last five and adds
  no reserved name.
- **Defs are immutable after load** and shared between worlds (design §4.1); resolution happens during loading,
  which runs as a background job and may allocate (epic, *Performance*).
- **Packs are untrusted input** (design §8): limits and fuzz tests.
- **Sample content is synthetic** with no game meaning (epic).
- **`Economicon.Content` is tier L** (epic); this code builds under the determinism bans and analyzers.
- **No new package.** CsCheck is already a test tool (`quality/Packages.props`).
- **What this goal assumes from `m3-defs-binding` and `m3-content-packs`:** what their goal.md promise and what
  shipped: the position tree with pack, file, line and column on every value; the def file layout (a list of
  defs, each with `type` and `id`); the registry and the binder over a tree assembled from several files, with
  each bound field's position readable back (`BoundDef`); stage (b) and the place where stage (c) attaches; the
  verb with bounded output. Use what shipped, not the names guessed here.
- **Implementation choices are researched** (workflow doc, *Decide with evidence*).

## Approach
0. Branch from `main` once `m3-defs-binding` is on it (it brings `m3-content-packs`). If it is not there when
   the first session starts, the first task is blocked "waits on `m3-defs-binding` reaching main".
About eight tasks, in this order:
1. Research and decide, with a decision record: the operation file form (how a pack writes patch, replace and
   remove with the reserved names, and what `add` means), the merge rules for scalars, nested records and lists,
   and the order of operations and inheritance; compare at least two real options from data-driven games' and
   engines' documented patch formats as evidence about trade-offs (never copied). Time the merge alone on the
   *Performance* shape and record it.
2. Parent resolution: same-type rule, chain limit, missing parent and cycles with no follow-ons, the required
   check on resolved defs with a parent, binding the result; retire the reserved-name boundary error for the
   five names.
3. The operations across packs and their errors, with the boundary errors; stage (c) in the verb.
4. Provenance per field through the public API.
5. The sample data mod with the base-pack defs it needs, and TestMod's def type under inheritance and the
   operations.
6. Fuzz tests and limits.
7. Once `m3-defs-database` is on `main`: references to removed defs naming the removing pack; the data mod in
   the database; provenance in its printed def.
8. Once `m3-defs-database` is on `main`: the scenario in *Performance* and its baseline.

Rejected: merging bound records (loses "was this field set" and each value's line; epic, *Approach*); applying
inheritance per pack before later packs' operations (a patched parent would not reach its children, which the
epic's **Data mod** item requires); a recursive parent walk (a long chain in an untrusted pack overflows the
stack); a second provenance store beside `BoundDef`'s positions when the merged tree already keeps each value's
own position (two records of one fact).

## Performance
Measured on the owner's PC (Ryzen 9 9950X3D) by `econ bench`, Release build. Loading runs as a background job
(design §4.2), so it may allocate; nothing here runs inside a tick.

| Scenario | Budget | Where the number comes from |
|----------|--------|-----------------------------|
| `content-load` plus a mod pack with 2,000 patches, 1,000 replaces, 500 removes, and 5,000 defs inheriting 3 levels deep | median ≤ 600 ms | provisional (epic, set under the owner's delegation of 2026-12-09) |

`content-load` is `m3-defs-database`'s scenario, so this one waits on it; `m3-fingerprint` and `m3-hot-reload`
call this one "the patched `content-load`". Task 1 times the merge alone on this shape and records it, so a
choice that would sink the budget is caught before then. The scenario's content is synthetic and generated
deterministically; generating it is not measured. The budget follows the epic's rule: measure early, a met
budget stands, a miss is parked with the measurements while other tasks go on, and agents may tighten it but
never loosen it. Measured while other lanes run, a pass stands and a miss is re-measured once the PC is quieter
before it counts. Developer loop: no new limit; each fast test stays within the gate's 1 s (fuzz runs go in the
slow tier if they need to). The summary states the full gate's time before and after.

## Moddability
This goal is the data mod: a pack adds, replaces, patches field by field and removes any def of any earlier
pack, the base game's included, and any def can build on another of its type with `parent`. A def type a C#
module registers (today `testmods/TestMod`) gets all of it with no extra code. A modder sees where every value
of a resolved def came from, and an operation on a def that is not there, or a reference to a def a mod removed,
names the pack, file and line and the pack that removed it. The base pack and a mod go through the same loading
call; no engine file names a pack. No hooks, callbacks or options for modders. Proof: the *Done when* items
"Sample data mod" and "A mod can use it".

## Visibility
Stage (c) errors in `econ content validate --json` carry pack, file, line, stage, fault kind and the IDs
involved (the def, the parent or target ID, the removing pack when there is one), in `m3-defs-binding`'s fixed
order and bounded output. Every resolved field's source is readable through the public API now, and through
`m3-defs-database`'s printed def once that lands.

## Agents decide / owner decides
**Agents decide (record the choice in progress.md):** the merge rules for nested records and lists (default:
a nested record merges field by field; a list is replaced whole; anything finer is a boundary error and a
follow-up); how provenance is stored (default: `BoundDef`'s per-field positions read from the merged tree,
nothing stored twice); the chain depth limit and the other limits; how stage (c) orders its parent and
operation checks internally; the fault-kind names in the JSON; how an operation names its def type so stage (b)
can check its body (default: every entry, operations included, carries `type` and `id` as `m3-defs-binding`'s
layout asks); whether an operation may target a def of its own pack (default: no, a boundary error); whether a
replace may change a def's type (default: no, a boundary error); whether a patch may change `parent` or `type`;
whether a later pack may add again an ID an earlier pack removed; internal naming, namespaces and file layout;
public member names; exception types; where the sample data mod lives under `samples/`; the scenario's
generated content and its name.
**Decided by agents under the 2026-12-09 delegation, recorded as assumptions in questions.md and listed in the
summary for the owner's review after the fact:** the operation file form modders write, and what the reserved
`add` means (a strict add that is an error on an existing ID, or the name released); the merge rules modders
see; that inheritance resolves after every pack's operations; that a parent must be of the same def type; that a
def with a parent is checked for required fields on its resolved form, while a def with no parent is checked on
its own; that there are no abstract (template-only) defs, since one would need an eighth reserved name; that two
operations on one def ID in one pack are an error.
**Owner decides (park in questions.md):** loosening the budget; re-recording a baseline; any package; any process
file; anything that weakens a check; any departure from the design; a new reserved field name; any game-design or
creative content.

## Owner files this goal may change
- `src/**/PublicAPI.*.txt`: declare the resolved-def provenance, the operation and error types the loader
  returns, and any member the scenario or TestMod needs

## Dependencies and blocked work
- To start: `m3-defs-binding` on `main` (in flight; it brings `m3-content-packs`). Everything in tasks 1 to 6
  needs nothing more.
- `m3-defs-database` (not started; it starts when `m3-defs-binding` is on `main`, and its dense-ID tasks wait on
  **M2-snapshots**' early task): references to removed defs, the data mod in the database, provenance in its
  printed def, and the benchmark (tasks 7 and 8). Both children attach to stage (c); whichever lands second
  merges `origin/main` and orders the two halves (parents and operations first, then references on the
  resolved defs).
- M1 on `main`: nothing beyond what is there (`m1-rng-ids`, `m1-fixed-math`, `m1-measurement`,
  `m1-determinism-analyzers`, `m1-world-schedule`, all merged); this code builds under the determinism analyzers
  from its first task.
- M2: none beyond `m3-defs-database`'s.

Start at once (after `m3-defs-binding` is on `main`): tasks 1 to 6. Tasks 7 and 8 come last. A task that needs
another child's work merges `origin/main` first; if that work is not on `main` yet, the task is marked blocked
with the reason "waits on `m3-defs-database` reaching main" (or "waits on `m3-defs-binding` reaching main"), not
an owner question, and the orchestrating session restarts the autopilot when it lands.

## Risks and unknowns
- **Positions through merging.** Every merged value must keep its own pack, file and line, through inheritance
  and patches. `m3-defs-binding` proved its binder reads positions from a tree assembled from several files;
  if what shipped does not hold for a deeply merged tree, fix it here with a test.
- **Binding moves after resolution.** `m3-defs-binding` binds each def in stage (b); a child def or a patched def
  only has its final form after stage (c). The final records are bound from the resolved trees, while stage (b)
  still checks each def's and each patch body's own fields, so no fault is found twice and no record is bound
  from an unresolved tree.
- **Where the required-field check runs.** `m3-defs-binding` checks required fields on each def's own tree in
  stage (b); a child def legitimately leaves out what its parent gives. Moving the check for defs with a parent
  to the resolved form must not change a stage-(b) result for a def with no parent (its tests stay green
  unchanged), and must not report a field twice.
- **Follow-on errors across operations and parents.** A removed parent, a patch on a removed def and a reference
  to a removed def can each look like several faults; each must be reported once, naming the removing pack.
- **Two lanes on stage (c).** `m3-defs-database` may land its reference checks in stage (c) before or after this
  goal; merge `origin/main` before tasks 3 and 7.
- **The operation file form is what modders write.** No mod exists yet, so it is cheap to change now and costly
  once packs exist; record it as an assumption.
- **Untrusted files:** deep or wide parent graphs and many operations on one def. Limits and fuzz tests.
- **Busy PC:** the budget is judged as the epic says.
- **Context size.** Plan the research and its implementation as separate tasks.

## How the owner will check it
1. `pwsh scripts/check.ps1 -Full`: green.
2. The validation run the summary names (`dotnet run --project src/Economicon.Cli -- content validate <sample
   base pack> <sample data mod> --json` if the command line knows the sample types, otherwise the named
   in-process test, whose JSON the summary shows): exit 0 with both packs in load order. The same on the seeded
   pack set with every stage-(c) kind: exit 1, one error per fault, each with pack, file and line.
3. Once `m3-defs-database` is on `main`: the printed resolved def the summary names, each field with the mod,
   file and line its value came from.
4. Once `m3-defs-database` is on `main`: `dotnet run -c Release --project src/Economicon.Cli -- bench <suite>
   --json` (the summary names the suite): exit 0, the scenario listed with its number and baseline.
5. Read in `work/m3-inheritance-patching/progress.md` the operation-form and merge decision records with the
   early merge timing, and in questions.md the assumptions made under the delegation.
6. GitHub Actions on the goal branch: the three OS jobs and the NativeAOT job, all green.
