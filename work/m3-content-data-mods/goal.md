# M3 content and data mods: everything a game contains comes from packs that mods can change

- **Status:** approved
- **Size:** epic
- **Created:** 2026-12-09, drafted by Claude under the owner's delegation of 2026-12-09 (overnight push; he reviews decisions after the fact)
- **Repo:** economicon

## For the owner
**Name:** Game content and mods from data
**Summary:** Everything a game is made of (its items, numbers and simple rules) comes from data files, and the base game is just the first set of them. Mods add, change or remove any of it without programming, and broken content gets an error saying where.
**You'll get:**
- Mods that add, change or remove any game content, no programming needed
- Clear errors naming the mod, file and line when content is broken
- Saves that load with a mod added, and list what's missing when one is gone
- Content edits that take effect mid-run in test runs, no restart needed
**Parts:**
- `m3-content-packs`: Content packs and their load order
- `m3-pack-dependency-versions`: Mods that say which versions they need
- `m3-defs-binding`: Content data files, checked on load
- `m3-defs-database`: Fast shared lookup of loaded content
- `m3-inheritance-patching`: Mods that add, change and remove content
- `m3-fingerprint`: Spotting when two setups' mods differ
- `m3-schema-session-checks`: Editor help and mod-mismatch refusals
- `m3-world-content`: Game worlds built from content
- `m3-rules-compile`: Simple game rules written as data
- `m3-rules-world`: Data rules that change a running world
- `m3-hot-reload`: Content edits without a restart
- `m3-save-pack-changes`: Saves that survive mod changes
- `m3-acceptance`: The full content proof on every system

## Why
After M1 and M2 the engine has a deterministic world, commands, saves and tooling, but nothing a game is made
of can live in data yet: there are no packs, no defs, no load order and no way for a mod to change anything
without C#. Design principle 3 says the base game is the first pack, loaded through exactly the path a mod
uses, and that a feature a mod cannot reach is unfinished; design §7 describes the pieces (packs and manifests,
defs with inheritance and patching, load order, the content fingerprint, hot reload, schema export, the rules
layer) and §6 how a save survives a changed pack list. Design §13 defines M3 as exactly that row. It is also
the last milestone the TradeGame planet port needs before it can start in the game repo (§13).

## Done when
- [ ] All twelve child goals are merged and CI on `main` is green: Windows x64, Linux x64, macOS ARM64, the
      NativeAOT job and the cross-machine hash comparison.
- [ ] **Round trip.** The sample base pack (synthetic content with no game meaning, IDs like
      `sample:thing-001`) loads; the engine writes the loaded defs back out as def files; those files load to a
      defs database equal to the first, def by def and field by field, with the same content fingerprint. The
      test runs in `check.ps1 -Full` and in CI on all three operating systems, and CI fails unless the sample
      pack's fingerprint is byte-identical on Windows x64, Linux x64, macOS ARM64 and the NativeAOT build.
- [ ] **Precise errors.** Validation runs in stages: (a) packs and load order, (b) parsing and each def's own
      fields, (c) parents, patch operations and references, (d) rules. Every fault of a stage is reported; a
      later stage runs only when the earlier ones found none, so no error is a follow-on of another. Fault
      kinds: JSON syntax error, unknown field, wrong value type, missing required field, malformed number or
      number out of range (a decimal `Fixed64` cannot hold exactly, such as `0.1`, is not a fault: it rounds by
      the owner's 2026-12-07 rule), reference to a def that does not exist, reference to a def a later pack
      removed, missing parent, parent cycle, patch, replace or remove of a def that does not exist, missing
      pack dependency, dependency cycle, incompatible game version, a player order that breaks a dependency,
      invalid rule (syntax or type). For each kind, a test pack set seeded with exactly that one fault makes
      `econ content validate --json` exit 1 and report it exactly once, at its line, with pack, file, line and
      the IDs involved, and nothing else. For each stage, one pack set with every fault kind of that stage, one
      per file, reports all of them in one run. A broken reference names the referring def and field, the
      missing ID, and, when a pack removed the target, that pack. The same packs without the faults exit 0
      with no errors.
- [ ] **Data mod.** The sample data mod, loaded after the base pack because it declares a dependency on it,
      adds a def, replaces a def, patches one field of a def (its other fields keep the base values), removes
      a def nothing refers to, and patches a parent so that its children inherit the change unless they set
      the field themselves. `m3-inheritance-patching` tests each of these in the loaded database;
      `m3-world-content` tests each in a world built from it. Removing a def that another def still refers to
      fails with the precise error above. No engine file, test helper or base-pack file names the mod.
- [ ] **Save after a mod is added.** A save from a world running the base pack loads after the data mod is
      added. The test asserts that at least one content reference in the save gets a different dense ID after
      the load (the sample mod is built so that this holds under the chosen ID order). Every content reference
      in the loaded state names the same `pack:name` as before, M2's diff by `pack:name` between the saved
      snapshot and the loaded world shows no difference, the command log since the snapshot replays with
      remapped IDs, and the world then ticks with the mod's content in use.
- [ ] **Save after a needed mod is removed.** A save whose state refers to the data mod's content is refused
      after that mod is removed: `econ run` starting from that save (M2's load path) loads nothing and exits 3
      (engine error, design §9), and its JSON lists every missing pack and every missing `pack:name` with the
      number of state references to it, exactly those and no more. The same list is returned by the public
      load call, so a game can decide what to do. A save that refers to nothing from a removed pack still loads.
- [ ] **Mods** (one proof per child, all loaded as packs or through the public module API, no engine file
      naming them):
      - `m3-content-packs`: a mod pack that depends on the base pack loads after it whatever their IDs; a
        player-chosen order is used when given; a file at the same path in a later pack replaces the earlier
        one for anything that reads pack files; a pack marked as carrying code loads its data and is listed as
        carrying code.
      - `m3-defs-binding`: `testmods/TestMod` declares its own def type and registers it through the public
        def-type registry; it is loaded and validated exactly like an engine type.
      - `m3-defs-database`: `TestMod`'s defs get dense IDs, appear in the ID table and are cross-referenced
        from base defs exactly like an engine type's.
      - `m3-inheritance-patching`: the database half of the **Data mod** item.
      - `m3-fingerprint`: adding the data mod changes the fingerprint; patching one world setting in it changes
        the fingerprint; the round trip keeps it.
      - `m3-schema-session-checks`: two in-process peers whose pack lists differ are refused at session start
        with the differing pack named, and two whose module versions differ with the module named; a replay
        recorded with the data mod is refused without it, naming the pack (exit 3), and a replay recorded with
        a different `TestMod` version is refused naming the module; the sample content scenario passes as
        several in-process peers in CI; `TestMod`'s def type gets its own schema.
      - `m3-world-content`: the world half of the **Data mod** item; the base pack reaches the world through
        the same loading call a mod uses, with no base-only path; `TestMod` registers its def type through
        `IModule`; the engine's world settings (chunk size, hash interval, ring sizes) and the default values
        of registered tunables are defs in the base pack, the data mod patches one of each, and a world built
        from it uses the patched values.
      - `m3-rules-compile`: a rule written in the data mod compiles and evaluates through the same path as a
        base rule; a broken rule in it fails validation with pack, file and line.
      - `m3-rules-world`: the data mod patches a formula in a base def, adds a modifier, and adds a def whose
        condition and effect a base system evaluates; the world's hash trail changes accordingly and is the
        same on all three operating systems; `TestMod` registers one value rules can read and one they can
        write, and a data rule uses both.
      - `m3-hot-reload`: editing a field in the data mod's file while a headless world runs puts the new value
        in use at a tick boundary; the reload is in the run's command log and report with the new fingerprint.
      - `m3-save-pack-changes`: the two **Save** items.
- [ ] **Visibility** (all `--json`, bounded output with a total and paging):
      - `m3-content-packs`: `econ content validate --json` lists the packs in load order with ID, version,
        dependencies, why each sits where it does (dependency, ID tie-break or player order) and whether it
        carries code.
      - `m3-defs-binding`: every error carries pack, file, line, stage and the IDs involved.
      - `m3-defs-database` and `m3-inheritance-patching`: one resolved def can be printed by `pack:name`, each
        field with the pack, file and line its value came from (its own file, a parent or a patch); the ID
        table (dense ID to `pack:name`) can be printed.
      - `m3-fingerprint`: `econ content validate --json` prints the fingerprint and its parts (pack list with
        versions in load order, module list with versions, content hash).
      - `m3-schema-session-checks`: `econ content schema` writes one JSON Schema per def type, `TestMod`'s
        included, listing every field the loader accepts with its type and every required field as required; a
        golden test records the sample schema. Session and replay refusals print the differing pack or module
        and both fingerprints.
      - `m3-world-content`: defs and the ID table are reachable by `pack:name` through M2's state queries
        (`econ inspect` and the control API).
      - `m3-rules-compile`: a compiled rule can be printed next to its source position.
      - `m3-rules-world`: a rule that fails at run time (overflow, division by zero) is logged with tick,
        system, pack, file and line, and the world keeps running.
      - `m3-hot-reload`: every reload is logged and reported through the control API with its tick, result,
        new fingerprint and any errors with pack, file and line; a failed or refused reload leaves the old
        content in use and says why.
      - `m3-save-pack-changes`: a loaded save's report lists the packs it was saved with and the packs now
        loaded, and the refusal list of the item above.
- [ ] **Speed.** `econ bench` on the M3 suite exits 0 on the owner's PC and every scenario in *Performance*
      has a stored baseline for that PC. After warm-up, def lookups by dense ID, rule evaluation and modifier
      combining allocate exactly zero bytes per tick (a fast test with the `Economicon.Testing` helper proves
      it at a small size). While content reloads, `core-load` (from `m1-acceptance`) at 8 threads has no tick
      over 13.9 ms.
- [ ] `pwsh scripts/check.ps1 -Full` passes in `tradegame-game` built against `main`, with no file in that
      repo changed.

## Scope
**In** (the M3 row of design §13, nothing more):
- The new `Economicon.Content` project between Core and Sim (design §3).
- Packs: folders and zip archives with a manifest (ID, version, dependencies, compatible game versions,
  carries code); a layered file lookup; load order (design §7).
- Defs: typed records loaded from JSON with comments and trailing commas, exact number parsing, schema
  validation at load, cross-references resolved to dense integer IDs, filling the ID table, an immutable
  database shared between worlds; errors with pack, file and line.
- Inheritance (`parent`) and the four patch operations: add, replace, patch (field-level merge), remove.
- The canonical def writer and the round trip; the content fingerprint (resolved content, pack list and load
  order, module list with versions), checked at session start and by replays.
- Hot reload: watch, reload, validate, swap the defs database at a tick boundary, reachable from `econ serve`.
- `econ content validate` and `econ content schema`.
- The first rules layer (design §7.1), with the operator set listed under *Decisions already made*.
- Loading a save with a changed pack list: remap through the save's ID table, or refuse with a precise list.
- World settings and tunable defaults as base-pack defs (the M1 epic's *Moddability* note moved them out of
  code for this; design §9 *Tunables*).
- The sample base pack and sample data mod the tests load (design §12), synthetic with no game meaning.

**Out:**
- M4 and M5: art, audio, UI layouts, text and localization as content types (packs carry the files and the
  layered lookup finds them; nothing interprets them yet); the in-game mod-development mode and the dev tools.
  Hot reload in M3 reaches headless runs and `econ serve` only.
- M6: loading C# mod code, the mod SDK package, mod assembly hashes in the fingerprint, and attributing system
  time to a pack (a system belongs to a pack once code packs exist). Rule evaluation time counts to the system
  that evaluates it.
- Loading a save anyway and dropping orphaned content (each game's decision, design §6). The engine returns
  the missing list; an override to load anyway waits for a game that asks for it.
- Hot reload that adds or removes defs or changes world settings or tunable defaults (refused with the IDs or
  fields named; a new world applies them). Replaying a run across a reload. Both are follow-ups.
- Per-entity variables for data-only mods (see *Decisions already made*).
- Rules beyond the operator set below; rules that define their own triggers or new systems (rules run when a
  module's system evaluates them); systems with a tick interval.
- Save format migrations across format versions (M2), mod browsing, downloading, Workshop, pack signing.
- A JSON Schema validator inside the engine (the schema is for modders' editors).
- Network handshakes beyond in-process peers (built with the first multiplayer game, design §13).
- Any real game content, names or balance. Any change to `tradegame-game` beyond keeping its gate green.

## Decisions already made
- **Who builds what across M2 and M3** (agreed with the M2 epic; both Breakdowns name it). M2 owns the
  formats: the content-reference type and the ID-table type, defined in `Economicon.Content` as an early task
  of **M2-snapshots** (they need no world); snapshots that carry the ID table; command payloads whose content
  fields use the content-reference type, so the log's content IDs can be found; the save metadata slots
  (engine version, content fingerprint, pack list and module list with versions, ID table, format version);
  the save load path and its exit codes. Until M3, M2 fills them with what exists (the module list, an empty
  pack list and ID table). M3 fills the rest: dense IDs and the ID table's contents (`m3-defs-database`), the
  fingerprint and pack list (`m3-fingerprint`), and the remap and refusal (`m3-save-pack-changes`).
- **`Economicon.Content` is tier L** and sits between Core and Sim (design §3, §5). Def values are tier L
  inputs: immutable, not in snapshots or the hash trail, and covered by the content fingerprint. Rules are
  evaluated in tier L arithmetic (§7.1). File watching lives in the host, not in tier L.
- **Defs are JSON read with System.Text.Json and its source generation**, comments and trailing commas allowed
  (design §7). No reflection-based serializer (principle 8). Numbers for `Fixed64` and `long` are parsed
  exactly from their decimal text, never through `double`. A decimal `Fixed64` cannot hold exactly rounds by
  the owner's 2026-12-07 rule (nearest, ties to even), so modders can write `0.1`; only a malformed number, a
  number out of range, or a `long` with a fraction is an error.
- **Every content error names the pack, file and line** (design §7, moddability rule). A bad pack fails at
  load and never crashes a running world. Validation reports every fault of a stage, in stages, as the
  **Precise errors** item says.
- **State refers to content by dense integer ID through the content-reference type**, so stores, snapshots,
  the command log and the remap know which values are content IDs; the ID table maps them back to `pack:name`
  (design §4.3, §6).
- **Defs are immutable after load and shared between worlds** (design §4.1).
- **Load order** follows declared dependencies with ties broken by pack ID; a player-chosen order replaces the
  tie-breaking. A player order that puts a pack before a pack it depends on is a load error naming both.
- **"A file in a later pack overrides the same ID in an earlier one"** (design §7) is read as: a def declared
  again by ID in a later pack replaces the earlier one (the replace operation), and any other file is
  identified by its path inside the pack, so the same path in a later pack replaces it in the layered lookup.
- **A pack whose compatible game versions exclude the running game is a load error.**
- **The fingerprint** hashes the resolved content that affects the sim (world settings included, since chunk
  size decides the per-chunk random streams), the pack list with versions in load order, and the module list
  with versions, with xxHash3 through the helper `m1-table-stores-hashing` puts in Core (design §7, §6). It
  must match in replays and at multi-peer session start. Saves record it but do not require it: design §7
  says it must match in saves, but §6 says saves outlive updates and load with a changed pack list through
  the remap, which a required match would forbid.
- **Hot reload** reads and validates in the background (design §4.2, §7) and applies through the one mutation
  path: it is submitted as an engine command, applied at the start of a tick like any command, and recorded
  in the run's command log and report with the new fingerprint. A failed reload keeps the old database. A
  reload is refused, with the reason named, when it adds or removes def IDs, when it changes a world setting
  or a tunable default (both are read once, when a world is built), or when the session has more than one
  peer. A replay runs up to a recorded reload and then refuses with exit 3, naming the tick and both
  fingerprints; a save taken after the reload replays normally.
- **Rules** (design §7.1): no script interpreter; formulas, conditions, modifiers and effects in defs,
  compiled at load and evaluated in tier L. The first version is exactly this set, scoped from what the
  *Done when* items need, since no base game exists yet to scope it from:
  - value types `Fixed64`, `long`, `bool`, with no implicit mixing (a type error names the position);
  - number and `true`/`false` literals; `+`, `-` (also unary), `*`, `/`; `<`, `<=`, `>`, `>=`, `==`, `!=`;
    `and`, `or`, `not`;
  - the `DMath` functions the owner approved on 2026-12-07 (`Abs`, `Sign`, `Min`, `Max`, `Clamp`, `Floor`,
    `Ceiling`, `Round`, `Truncate`, `Sqrt`, `Exp`, `Log`, `Pow`);
  - references to a field of the def that carries the rule, and to values a module registers as readable;
  - modifiers that combine on a registered value in two ways, add and multiply, as
    (base + sum of adds) × product of multipliers, each list taken in a fixed order that does not depend on
    thread count; a module states which of the two a value accepts;
  - conditions that gate a modifier or an effect;
  - two effect kinds on values a module registers as writable: set and add.
  Effects are applied by the system evaluating them, within its declared writes, so state still changes only
  in a tick (principle 5). A rule that fails at run time never wraps and never crashes the world: that
  evaluation is abandoned the same way on every peer, logged, and the evaluating system decides what
  follows. Anything more (another operator, function, type or effect kind) waits for a consumer, the M7
  sample or TradeGame, in its own goal (design risk 4).
- **Where rules live:** parsing, type checking, compiling and evaluating are in `Economicon.Content`, against an
  abstract value-access interface defined there; `Economicon.Sim` binds it to stores and the system's
  context. So the compiler and evaluator need no world; agents decide the interface's form.
- **No per-entity variables for data-only mods in M3** (the decision §4.3 and §7.1 leave to this goal):
  nothing in the repo needs them, C# modules already add stores, and adding them later breaks no pack.
- **Loading with a changed pack list** remaps content IDs in stores, entity components and the command log
  since the snapshot through the save's ID table, and refuses, listing exactly what is missing, when the save
  refers to content of a pack no longer loaded (design §6). The refusal exits 3.
- **Packs are untrusted input**: bounds-checked readers, size limits on files and archives, no path leaves
  the pack, fuzz tests (design §8).
- **A pack that carries code** is flagged in its manifest and listed; its code is not loaded before M6.
- **Sample content is synthetic** with no game meaning, as `core-load` is. No game names, mechanics or numbers.
- **Packages:** System.Text.Json (with its source generator and schema exporter), System.IO.Compression and
  `FileSystemWatcher` are part of .NET. xxHash3 comes through `m1-table-stores-hashing`'s helper and its
  package line; M3 adds no package line. Any other package is an owner decision.
- **Performance is measured on the owner's PC** (design §9). Provisional budgets are settled by measurement,
  as in M1. **Implementation choices are researched** and recorded (workflow doc, *Decide with evidence*).

## Approach
Content first and on its own, then the world, then the things that need a running world and saves.
1. The JSON reader that keeps pack, file and line for every value is built once, as `m3-content-packs`'s first
   task (a spike with recorded evidence), and everything else reads through it.
2. Merging (inheritance and patches) works on that position-tagged tree before binding to typed records, so
   that field-level merges and line numbers survive.
3. Packs, defs, inheritance, patching, the fingerprint and the rules compiler need no `World`, so they are
   built first and can start while M1 is still merging. The content-reference type comes from M2 early.
4. Then content enters the world (def types through modules, content references in stores, world settings
   from defs), rules act on the world, then hot reload, then saves with a changed pack list (needs M2's
   saves), then the full proof.
Rejected: one large content goal (M0's first goal grew from 9 tasks to 24); merging typed records instead of
JSON (loses "was this field set" for patches and inheritance, and the line of each value); building the world
integration first (it would wait on M1 for no reason); M3 owning the content-reference type and ID table (M2's
snapshots would wait on three M3 children).

## Performance
Measured on the owner's PC in a Release build by `econ bench`. Loading runs as a background job (design §4.2),
so it may allocate; tick paths allocate zero bytes after warm-up. The design gives the frame budget (6.9 ms),
the hitch line (13.9 ms) and zero allocation per tick; it gives no load, lookup or rule budget, so those
numbers are provisional: each child measures its scenario early, a met budget stands, a miss is parked with
the measurements while other tasks go on, and a child may tighten a number but never loosen one.

| Child | Scenario | Budget | Where the number comes from |
|-------|----------|--------|-----------------------------|
| 1 `m3-content-packs` | `pack-order`: 200 pack manifests, 3 dependencies each, read and ordered | median ≤ 50 ms | provisional |
| 2 `m3-defs-binding` | `content-read`: 20,000 defs of 4 types in one pack, 10 fields and 2 references each; read, bind and validate; 1 thread | median ≤ 300 ms | provisional |
| 3 `m3-defs-database` | `content-load`: `content-read` plus resolving references and building the database | median ≤ 400 ms | provisional |
| 3 `m3-defs-database` | `defs-lookup`: 1,000,000 reads of a def field by dense ID inside a tick | median ≤ 2 ms, 0 bytes | provisional; 0 bytes from design §9 |
| 4 `m3-inheritance-patching` | `content-load` plus a mod pack with 2,000 patches, 1,000 replaces, 500 removes, and 5,000 defs inheriting 3 levels deep | median ≤ 600 ms | provisional |
| 5 `m3-fingerprint` | the fingerprint of the patched `content-load` | median ≤ 50 ms | provisional |
| 7 `m3-world-content` | 8 `core-load` worlds built from one loaded database | the defs are held once per process, not per world (a count); `core-load` stays in its M1 budget when it reads its settings from content | provisional; `core-load` budget from the M1 epic |
| 8 `m3-rules-compile` | `rules-load`: 100,000 evaluations per tick of a 16-node formula and a 4-term condition, 1 thread | median ≤ 3 ms, 0 bytes | provisional |
| 9 `m3-rules-world` | `modifier-load`: 100,000 values with 8 modifiers each combined per tick, 1 thread | median ≤ 3 ms, 0 bytes | provisional |
| 10 `m3-hot-reload` | one edited file of the patched `content-load` while `core-load` runs on 8 threads | new content in use ≤ 2 s after the file is saved; the swap at the tick boundary ≤ 100 µs; no tick over 13.9 ms | provisional; 13.9 ms from design §9 |
| 11 `m3-save-pack-changes` | loading a `core-load`-size save with a changed pack list, 100,000 content references remapped | remap ≤ 20 ms on top of M2's load time, in the background; no running world's tick over budget | provisional |
| 12 `m3-acceptance` | all of the above at full size, with baselines | as above | — |

`m3-schema-session-checks` adds no tick path and no scenario. Developer-loop time: no new limit; each child's
summary states the full gate's time before and after.

## Moddability
This milestone is where the base game becomes the first pack. What a mod reaches:
- **Packs:** a mod is a pack with the same manifest as the base game, ordered by its declared dependencies;
  its files replace same-path files of earlier packs.
- **Defs:** a data mod adds, replaces, patches (field by field) and removes any def, including those of
  def types registered by C# modules, and can inherit from any def with `parent`.
- **Def types:** a C# module (today `testmods/TestMod`, from M6 a loaded mod) registers its own def types
  through the same public registry and `IModule` call as the engine; they get loading, validation,
  references, schema export, patching and fingerprinting with no extra code.
- **Engine numbers:** world settings (chunk size, hash interval, ring sizes) and tunable defaults become
  base-pack defs, so a data mod patches them, as the M1 epic's *Moddability* note planned and design §9
  *Tunables* asks. They apply when a world is built, and count in the fingerprint (chunk size changes the
  random streams).
- **Rules:** a data mod patches formulas, conditions, modifiers and effects, and adds defs that carry them;
  a C# module registers the values rules read and write.
- **Tooling:** modders get JSON Schemas for their editor, precise errors, a printable resolved def that shows
  where each value came from, and hot reload in headless runs and `econ serve`.
- **Saves and sessions:** saves survive an added mod; a missing mod is named; peers and replays name the
  differing pack or module.
- No hooks, callbacks or options are added for modders beyond the registries listed here.
Proof: the **Data mod**, **Save** and **Mods** items in *Done when*, and one such item in every child.

## Agents decide / owner decides
**Agents decide (record the choice in progress.md):** every implementation choice the design leaves open:
manifest file name and field names, version and version-range syntax, archive limits, the position-tagged
tree, merge rules for lists and nested objects (with a clear error for any case not handled), the order in
which dense IDs are assigned (deterministic), the canonical form written back and hashed, how the
content-reference type is used in stores (its definition is M2's), the rules' value-access interface, the
compiled rule form, the fixed order of modifiers, CLI sub-options and output shapes beyond the items above,
the schema layout, file-watch debouncing.
**Decided by agents under the 2026-12-09 delegation, recorded as assumptions and listed in each summary for
the owner's review after the fact:** the rules syntax modders write (researched against prior art, chosen by
`m3-rules-compile`'s first task; cheap to change until game content is written in it); the rules operator set
above; a player order that breaks a dependency is an error; an incompatible game version is an error; a def
with the same ID in a later pack replaces it, and other files override by path; saves record the fingerprint
but do not require it to match; validation stops after the first stage with faults; hot reload is a recorded
command, refuses added or removed defs and changed world settings or tunable defaults, and is off in a
session with more than one peer; replays refuse at a recorded reload; a refused save exits 3; no per-entity
variables for data-only mods; system time per pack waits for code packs (M6).
**Owner decides (park in questions.md):** loosening any budget; re-recording a baseline; any package; any
process file; anything that weakens a check; any departure from the design; a design decision with a
significant trade-off that is costly to change later (workflow doc, *Stop for the owner*); any growth of the
rules layer without a consumer; any game-design or creative content.

## Risks and unknowns
- **Line numbers through merging and binding.** System.Text.Json's reader gives byte offsets and its binding
  errors give JSON paths, not lines; merged values must keep the pack, file and line they came from.
  `m3-content-packs` spikes the reader first; `m3-defs-binding` proves binding keeps positions.
- **Exact numbers.** No decimal-text parser for `Fixed64` exists yet; going through `double` would differ
  across machines. `m3-defs-binding` builds it with tests against M1's rounding rule.
- **The content-reference type is M2's.** M3's dense-ID tasks wait on M2's early task that defines it; if that
  slips, `m3-defs-database` stalls. The orchestrating session puts that M2 task first in its child.
- **Schema export for custom types.** The .NET schema exporter may say nothing useful for references and
  `Fixed64`; `m3-schema-session-checks` spikes it first.
- **The rules layer becoming a poor language** (design risk 4): the operator set is fixed above; anything more
  needs a consumer and an owner-approved goal.
- **Modifier rounding.** `Fixed64` multiplication rounds, so the product of multipliers depends on order;
  the fixed order is part of the determinism check.
- **Hot reload timing.** Editors save through temp files and renames; tests drive file events directly, never
  wall-clock sleeps, because the PC is busy.
- **Untrusted archives**: oversized files, compression bombs, paths that leave the pack. Limits and fuzz tests.
- **M2 is not on `main` yet.** The last tasks of six children wait on M2 children (see *M2 children this epic
  waits on*).
- **Shared PC and lanes**: speed budgets measured while other lanes run are judged as in M1.

## How the owner will check it
1. `pwsh scripts/check.ps1 -Full` in `economicon`, then in `tradegame-game`: both green.
2. `dotnet run --project src/Economicon.Cli -- content validate <the sample packs> --json`: exit 0, the packs
   in load order and the fingerprint. The same with a seeded broken pack set: exit 1 and one error per fault,
   each with pack, file and line.
3. `dotnet run --project src/Economicon.Cli -- content schema <output folder>`: one schema per def type.
4. `dotnet run -c Release --project src/Economicon.Cli -- bench <the M3 suite> --json`: exit 0, every scenario
   with its baseline.
5. The save demo in `m3-save-pack-changes`'s summary: a save loading with the data mod added, and refused
   with exit 3 and a list after it is removed.
6. GitHub Actions on `main`: three OS jobs, the NativeAOT job and the hash comparison green.
7. Each child's `summary.md`, including the list of decisions made under the delegation.

## Breakdown
Each child is a feature of about 6 to 8 tasks and carries its own **Mods** and **Visibility** proof from
*Done when*. "M1 on `main`" lists the M1 children a child needs merged; "M2" uses the labels below.

### M2 children this epic waits on
The blocked reason uses the M2 child's folder name from the M2 epic's Breakdown:

| Label | What M3 needs from it | M2 folder |
|-------|-----------------------|-----------|
| **M2-snapshots** | early task: the content-reference type and ID-table type in `Economicon.Content`; then snapshots carrying the ID table | (from the M2 Breakdown) |
| **M2-commands** | commands, the command log, payload content fields marked by the content-reference type | (from the M2 Breakdown) |
| **M2-saves** | saves with their metadata slots, the load path in `econ run`, exit codes | (from the M2 Breakdown) |
| **M2-replays** | replays and their refusal path | (from the M2 Breakdown) |
| **M2-session** | the loopback session with in-process peers | (from the M2 Breakdown) |
| **M2-diff** | diff with content shown by `pack:name` | (from the M2 Breakdown) |
| **M2-queries** | state queries, `econ inspect` | (from the M2 Breakdown) |
| **M2-tunables** | registered tunables with defaults | (from the M2 Breakdown) |
| **M2-serve** | `econ serve` and the control API | (from the M2 Breakdown) |

### Children
1. `m3-content-packs` (feature): the position-carrying JSON reader and tree (spike first, comments, trailing
   commas, pack/file/line on every value); pack manifests; folders with path containment; zip archives with
   size limits and fuzz tests; the layered file lookup; load order with player order and the pack-stage
   errors (missing dependency, cycle, incompatible version, player order breaking a dependency); the first
   `econ content validate` (packs); `pack-order` bench. Proves the pack faults of "broken refs fail with
   precise errors". Expected owner files: the declared API files. Depends on `m3`: —. M1 on `main`:
   `m1-measurement`, `m1-rng-ids` (namespaced IDs), both there; `m1-determinism-analyzers` (merges and fixes
   what they find when they land). M2: none.
2. `m3-defs-binding` (feature): the public def-type registry; exact `Fixed64` and `long` parsing; binding from
   the position tree to typed records through source generation; field-level errors (unknown field, wrong
   type, missing required, bad number) with pack, file and line; staged validation with no follow-on errors;
   the synthetic sample base pack; `TestMod`'s def type through the registry; `content-read` bench. Proves
   the def-field faults of the precise-errors criterion. Expected owner files: the declared API files.
   Depends on `m3-content-packs` (reader, packs). M1 on `main`: `m1-fixed-math` (there). M2: none.
3. `m3-defs-database` (feature): deterministic dense-ID assignment and reference resolution through M2's
   content-reference type; filling the ID table; broken-reference errors naming the referring def and field;
   the immutable shared database with zero-allocation lookup by dense ID; printing a def and the ID table;
   `content-load` and `defs-lookup` benches with the allocation test. Proves "broken refs fail with precise
   errors". Expected owner files: the declared API files. Depends on `m3-defs-binding`. M1 on `main`:
   `m1-measurement` (allocation helper, there). M2: **M2-snapshots**' early task (the types).
4. `m3-inheritance-patching` (feature, database only): `parent` with cycle and missing-parent errors; merge
   rules on the position tree; add, replace (explicit and by repeated ID), patch and remove across packs in
   load order; errors for operations on missing defs and references to removed defs naming the removing pack;
   per-field provenance in the printed resolved def; the sample data mod; the patched `content-load` bench.
   Proves "a sample data mod adds, patches and removes base content" in the database. Expected owner files:
   the declared API files. Depends on `m3-defs-database`. M1 on `main`: nothing beyond what is there. M2:
   none beyond its dependency's.
5. `m3-fingerprint` (feature): the canonical form and the canonical def writer; the round trip; the
   fingerprint through `m1-table-stores-hashing`'s xxHash3 helper; its parts in `econ content validate
   --json`; the sample fingerprint in CI's cross-machine comparison, NativeAOT included; fingerprint bench.
   Proves "sample content round-trips". Expected owner files: `.github/workflows/*.yml`, the declared API
   files. Depends on `m3-inheritance-patching`. M1 on `main`: `m1-table-stores-hashing` (helper),
   `m1-world-schedule` (module list), `m1-ci-hash-compare`. M2: none.
6. `m3-schema-session-checks` (feature): spike the .NET schema exporter on references and `Fixed64`;
   `econ content schema` with `TestMod`'s type; the golden sample schema; fingerprint and module checks at
   multi-peer session start; replay refusal on a different fingerprint naming the pack or module; the sample
   content scenario as several in-process peers in CI. Proves no exit criterion alone; serves the
   fingerprint's "required to match in replays and handshakes". Expected owner files:
   `.github/workflows/*.yml`, the declared API files. Depends on `m3-defs-binding` (schema), `m3-fingerprint`
   (checks), `m3-world-content` (the peers scenario). M1 on `main`: as `m3-world-content`. M2:
   **M2-session**, **M2-replays**.
7. `m3-world-content` (feature): `WorldBuilder` takes the defs database, one database shared by many worlds;
   modules register def types through `IModule` (the only owner of this); the base pack through the mod
   path; content references in table stores and entity components, hashed; world settings and tunable
   defaults as base-pack defs read when a world is built; the **Data mod** item in a world; defs and the ID
   table through state queries; 8 `core-load` worlds from one database. Proves the world half of "a sample
   data mod adds, patches and removes base content". Expected owner files: the declared API files. Depends
   on `m3-defs-database`, `m3-inheritance-patching`. M1 on `main`: `m1-world-schedule`,
   `m1-table-stores-hashing`, `m1-entities`, `m1-jobs` (chunk size), `m1-acceptance` (`core-load`, last
   task). M2: **M2-tunables**, **M2-queries** (last tasks).
8. `m3-rules-compile` (feature): the syntax (researched and recorded first); parsing with pack, file and line;
   type checking with the invalid-rule errors in `econ content validate`; compiling to a flat form; the
   zero-allocation evaluator over constants, with overflow and division by zero abandoning the evaluation;
   references to def fields and to registered values through the value-access interface (a test double
   until `m3-rules-world` binds it); `rules-load` bench. Proves the rule faults of the precise-errors
   criterion. Expected owner files: the declared API files. Depends on: syntax, parser, type checker,
   compiler and constant evaluator on nothing; def-field references and validation errors on
   `m3-content-packs` and `m3-defs-binding`. M1 on `main`: `m1-fixed-math`, `m1-measurement` (there). M2: none.
9. `m3-rules-world` (feature): binding the value-access interface in `Economicon.Sim`; modules register
   readable and writable values through `IModule` with the combining they accept; modifiers (add, multiply,
   fixed order); conditions gating modifiers and effects; set and add effects applied within declared writes;
   run-time failure logging, world keeps running; `modifier-load` bench; the data mod proof with the hash
   trail compared across the three operating systems. Proves no exit criterion alone; completes "the first
   rules layer". Expected owner files: `.github/workflows/*.yml` (the rules scenario in the hash comparison),
   the declared API files. Depends on `m3-rules-compile`, `m3-world-content`. M1 on `main`:
   `m1-world-schedule`, `m1-table-stores-hashing`, `m1-entities`, `m1-ci-hash-compare`. M2: none.
10. `m3-hot-reload` (feature): the host-side watcher with debouncing; background reload and validation; the
   reload command applied at a tick boundary, in the command log and report with the new fingerprint; the
   refusals (added or removed defs, world settings, tunable defaults, multi-peer sessions) and a failed reload
   keeping the old content; replay refusal at a recorded reload; `econ serve` and control API reach; the
   reload-under-load check. Proves no exit criterion alone; delivers design §7 hot reload. Expected owner
   files: the declared API files. Depends on `m3-world-content`, `m3-fingerprint`, `m3-schema-session-checks`
   (replay refusal path). M1 on `main`: all of M1, `m1-acceptance` included (`core-load`). M2:
   **M2-commands**, **M2-replays**, **M2-serve**.
11. `m3-save-pack-changes` (feature): fill the save's pack list and fingerprint slots; remap content references
   in stores and entity components through the save's ID table; remap the command log since the snapshot;
   refusal with the exact missing list, exit 3, and the list from the public load call; the save demo with the
   sample data mod, asserting at least one dense ID changes; the remap bench. Proves "a save loads after a mod
   is added, and is refused with a precise list after a mod it needs is removed". Expected owner files: the
   declared API files. Depends on `m3-world-content`, `m3-fingerprint`, `m3-inheritance-patching`. M1 on
   `main`: all of M1, `m1-acceptance` included. M2: **M2-snapshots**, **M2-commands**, **M2-saves**,
   **M2-diff**.
12. `m3-acceptance` (feature): every scenario at full size with its baseline; CI runs `econ content validate`
   on the samples and the sample content scenario as several peers; the cross-machine fingerprint gate; the
   `tradegame-game` gate. Proves the milestone's acceptance as a whole. Expected owner files:
   `.github/workflows/*.yml`. Depends on every other M3 child.

### Parallel lanes
Same rules as M1 (owner, 2026-12-09): each child in its own worktree; merging to `main` follows the
dependencies above; the five-autopilot cap is shared by the M1, M2 and M3 lanes, and when slots are scarce
the children nearest M1's and M2's critical paths go first.
- An empty `Economicon.Content` project goes on `main` first, as `Economicon.Sim` did: tier L, with its test
  project, the same build settings as `Economicon.Sim` (tier stamp, AOT compatibility, empty declared public
  API files), referencing only `Economicon.Core`, and referenced by `Economicon.Sim` (on `main` since
  2026-12-09) and `Economicon.Cli`. Design §3 asks for an architecture test of the dependency rule; if none
  is on `main`, this step adds one covering Core, Content and Sim, otherwise it teaches the existing one the
  new layer. It must land before **M2-snapshots**' early task, which puts the content-reference type there.
- **Can start before M1 is fully on `main`:**
  - `m3-content-packs` at once, all tasks.
  - `m3-rules-compile` at once for the syntax research, parser, type checker, compiler and constant
    evaluator, and its bench; def-field references and validation errors wait on `m3-content-packs` and
    `m3-defs-binding` reaching main.
  - `m3-defs-binding` at once for the def-type registry, exact number parsing and the sample base pack files;
    binding and validation wait on `m3-content-packs` reaching main.
- `m3-defs-database` starts when `m3-defs-binding` is on `main`; its dense-ID tasks wait on **M2-snapshots**'
  early task. It needs no further M1 child.
- `m3-inheritance-patching` starts when `m3-defs-binding` is on `main` (parents and patch operations work on
  the tree); its reference errors wait on `m3-defs-database`. It needs no further M1 child.
- `m3-fingerprint` starts when `m3-inheritance-patching` is on `main` (canonical writer and round trip); the
  fingerprint waits on `m1-table-stores-hashing`, its module list on `m1-world-schedule`, its CI check on
  `m1-ci-hash-compare`.
- `m3-schema-session-checks` starts when `m3-defs-binding` is on `main` (schema tasks); its session and replay
  checks wait on `m3-fingerprint`, **M2-session** and **M2-replays**; the peers scenario on `m3-world-content`.
- `m3-world-content` starts once `m3-defs-database`, `m1-world-schedule` and `m1-table-stores-hashing` are on
  `main`; entity component references wait on `m1-entities`; world settings on `m1-jobs`; the data mod in a
  world on `m3-inheritance-patching`; the `core-load` worlds on `m1-acceptance`; state queries and tunables on
  **M2-queries** and **M2-tunables**.
- `m3-rules-world` starts after `m3-rules-compile` and `m3-world-content`; the cross-OS check waits on
  `m1-ci-hash-compare`.
- `m3-hot-reload` starts after `m3-world-content` and `m3-fingerprint`; the reload command waits on
  **M2-commands**, replay refusal on `m3-schema-session-checks` and **M2-replays**, `econ serve` reach on
  **M2-serve**, the under-load check on `m1-acceptance`.
- `m3-save-pack-changes` starts after `m3-world-content`, `m3-fingerprint` and **M2-saves** are on `main`;
  the log remap waits on **M2-commands**, the diff check on **M2-diff**, the bench on `m1-acceptance`.
- `m3-acceptance` once everything else is.

A task that needs another child's work merges `origin/main` first. If that work is not on `main` yet, the task
is marked blocked with the reason "waits on `<child>` reaching main" (not an owner question); the orchestrating
session restarts the autopilot when it lands. Speed budgets measured while other lanes run are judged as
measured: a pass stands; a miss is re-measured once the PC is quieter before it counts.
