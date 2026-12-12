# Game worlds built from content: `WorldBuilder` takes the defs database, def types registered through `IModule`, the base pack through the mod path, content references in stores, world settings and tunable defaults as defs, the data mod in a world, and defs through state queries

- **Status:** approved
- **Size:** feature
- **Created:** 2026-12-12, drafted by Claude under the owner's approval of 2026-12-12 (he reviews decisions after the fact), from the approved epic's Breakdown (child 7). The epic names no choice for this child for the owner in advance, and no choice here clears the owner's bar (workflow doc, *Stop for the owner*), so *Owner decides* holds the guardrails only
- **Parent:** m3-content-data-mods
- **Repo:** economicon

## For the owner
**Name:** Game worlds built from content
**Summary:** Worlds are now built from the loaded content packs, and the base game's pack takes the same road as any mod's. Engine numbers that were fixed in code, and the starting values of adjustable settings, move into that pack, so a data mod can change them.
**You'll get:**
- A data mod's additions, changes and removals seen inside a running world
- Engine numbers a data mod can change like any other content
- Many worlds sharing one copy of the content, with no slowdown
- Content looked up by its name from the command line

## Why
Design §7 says the base game loads as the first content pack through the same path as any mod, and that defs
are immutable data the sim reads. Design §9 *Tunables* says tunable defaults live in packs so a mod patches
them like any other content, and the M1 epic's *Moddability* note kept the engine numbers a game would tune
(chunk size, hash interval, ring sizes) passed in by whoever builds the world so they could move into content
here. The epic's **Data mod** item asks that every change the sample data mod makes be seen in a world built
from it. Today packs load, bind, resolve and validate into a defs database (`m3-content-packs`,
`m3-defs-binding`, `m3-defs-database`, `m3-inheritance-patching`), but no world is built from one: def types
are handed to the content verb from outside, and every world takes its settings from code or the scenario file.

`m3-schema-session-checks` needs a world built from the sample base pack and data mod for its peers scenario;
`m3-rules-world`, `m3-hot-reload` and `m3-save-pack-changes` build on this goal.

## Done when
Items and clauses marked **[waits]** need work that is not on `main` when this goal starts. Their tasks are
planned after every task not marked [waits] (see *Approach*, step 0). Everything else this goal uses is on
`main`: all of M1 (`m1-world-schedule`, `m1-table-stores-hashing`, `m1-entities`, `m1-jobs`, `m1-acceptance`
with `core-load`), `m2-commands-events` (tunables), `m2-snapshots` (the content-reference and ID-table types),
`m3-defs-database` and `m3-inheritance-patching` (the sample data mod).
- [ ] **Worlds built from one database.** `WorldBuilder` takes a loaded defs database. One database is shared
      by many worlds: defs are immutable and held once per process, not per world (a count, in a test that
      builds 8 `core-load` worlds from one database). A system reads a def by its dense ID or content
      reference with 0 bytes allocated per tick (allocation tests).
- [ ] **Def types through `IModule`.** A module registers its def types through `IModule`'s registration
      call, which is the only way a def type enters the registry; the engine's own def types go through the
      same call. `econ content validate` takes its def types from the modules in the catalog, with nothing
      handed in beside it.
- [ ] **The base pack through the mod path.** A scenario file names the packs its world is built from (the
      scenario format's new version, documented). `econ run` loads them through the same public loading call a
      mod's pack goes through, with no base-only path, and builds the world from the resulting database. A
      scenario naming a pack that is missing or has a fault is refused with the content error (pack, file,
      line) and the exit code `econ content validate` gives it; a scenario that names no packs runs as today.
- [ ] **Content references in stores, hashed.** A table store column and an entity component can hold a
      content reference. Both are covered by the state hash: a test that changes one reference in a store and
      one in a component changes the hash at that tick, and two runs that do not differ hash the same.
- [ ] **World settings and tunable defaults as defs.** The engine's world settings (chunk size, hash interval,
      ring sizes) and the default values of registered tunables are defs in the base pack, read when a world
      is built; the world's values come from them. The sample data mod patches one world setting and one
      tunable default, and a world built from base pack plus data mod uses the patched values while one built
      from the base pack alone uses the base values (tests).
- [ ] **The data mod in a world.** A world built from the sample base pack with the sample data mod loaded
      after it shows each change the mod makes, read by a system in the world: the added def is there; the
      replaced def has only the replacement's fields; the patched def has the one patched field and keeps its
      other base values; the removed def is not there; the children of the patched parent inherit the change
      unless they set the field themselves. Removing a def another def still refers to fails at load with the
      precise error, and no world is built. No engine file, test helper or base-pack file names the mod
      (`git grep` in the summary).
- [ ] **[waits] Defs and the ID table through state queries.** Defs, with every field, and the ID table (dense
      ID to `pack:name`) are reachable by `pack:name` through M2's state queries: `econ inspect --json` on a
      run or snapshot of a world built from packs prints a def's fields and the ID table (needs
      `m2-queries-watches`), and the control API answers the same query through the same path (needs
      `m2-control-api`).
- [ ] **The many-worlds budget.** `econ bench` has the scenario in *Performance*. On the owner's PC in Release it
      exits 0 within budget, with a newly committed baseline for the new scenario; `core-load` reading its
      settings from content stays within its existing M1 budget and baseline. The numbers are in progress.md.
      The scenario joins the nightly CI benchmark job.
- [ ] **A mod can use it.** Tests run in-process with TestMod in the module catalog, through the public API
      alone, and show:
      - TestMod registers its def type (`WidgetDef` with its nested `GradeDef`) through `IModule`, and
        `econ content validate` with TestMod in the catalog reads its defs;
      - a TestMod system reads its own defs, and base defs it refers to, in a world built from packs;
      - a data mod's patch of TestMod's tunable default reaches a world built from it.

      No engine file names TestMod (`git grep` in the summary).
- [ ] **Gates.** `pwsh scripts/check.ps1 -Full` is green here. It is green in `../tradegame-game` built against
      this worktree, with no file in that repo changed. CI on the goal branch is green: the three OS jobs, the
      NativeAOT job and the hash comparison job.

## Scope
**In:**
- `WorldBuilder` taking the defs database; one database shared by many worlds.
- Def-type registration through `IModule` as the only path; `econ content validate` reading it from the catalog.
- Scenario files naming their packs; `econ run` building worlds from packs through the mod path.
- Content references in table stores and entity components, hashed.
- World settings and tunable defaults as base-pack defs; the data mod patching one of each.
- The **Data mod** item in a world.
- Defs and the ID table through state queries.
- 8 `core-load` worlds from one database in `econ bench`.

**Out:**
- The content fingerprint (`m3-fingerprint`); refusals by fingerprint at session start and in replays
  (`m3-schema-session-checks`).
- Rules running in a world (`m3-rules-world`); hot reload (`m3-hot-reload`); saves after a pack change and
  the remap (`m3-save-pack-changes`).
- Per-entity variables and mod assembly loading (epic *Out*, M6).
- Any change to `tradegame-game`.

## Decisions already made
- **Defs are immutable and shared between worlds**; def values are tier L inputs, not in snapshots or the
  hash trail (epic).
- **Who builds what** (epic): M2 owns the content-reference and ID-table types; `m3-defs-database` fills dense
  IDs; this goal puts the reference in stores.
- **Def types:** a C# module registers its own def types through the same public registry and `IModule` call
  as the engine; they get loading, validation, references, schema export, patching and fingerprinting with no
  extra code (epic *Moddability*).
- **Engine numbers** (world settings and tunable defaults) become base-pack defs, apply when a world is built,
  and count in the fingerprint (epic). Changing them by hot reload is refused (`m3-hot-reload`).
- **A tunable's runtime change is a command** (design §9, `m2-commands-events`); only its default moves.
- **No new packages.**

## Approach
0. **Blocking rule.**
   - The epic starts this child once `m3-defs-database`, `m1-world-schedule` and `m1-table-stores-hashing`
     are on `main`; they are, as are `m1-entities`, `m1-jobs`, `m1-acceptance`, `m3-inheritance-patching` and
     the tunables of `m2-commands-events`.
   - The state-query task needs `m2-queries-watches` (and its control API half `m2-control-api`). If they are
     not on `main`, the task is blocked "waits on `m2-queries-watches` reaching main" (or `m2-control-api`).
   - A task that needs other work merges `origin/main` first. A blocked task is not an owner question; the
     orchestrating session restarts the autopilot when the work lands.
   - Waiting work is planned after every task that needs nothing new.
1. **Def types through `IModule`**; `econ content validate` from the catalog; TestMod's registration.
2. **`WorldBuilder` takes the database**: shared, held once, 0-byte lookups.
3. **Scenarios name their packs**: the format version, `econ run` through the mod path, refusals.
4. **Content references in stores and components**, hashed.
5. **World settings as defs**: the def type, base-pack values, the data mod's patch.
6. **Tunable defaults as defs**: the same, TestMod's tunable.
7. **The data mod in a world**: each change seen by a system; the referenced-removal failure.
8. **The many-worlds bench**, its baseline and `core-load` within its M1 budget.
9. **[waits] Defs and the ID table through state queries** (`m2-queries-watches`, `m2-control-api`).

About 9 tasks.

**Rejected:**
- **A database per world.** Defs are immutable; copying them per world multiplies memory by the world count
  (epic *Decisions*).
- **A separate loading call for the base pack.** The epic forbids a base-only path; a mod must reach
  everything the base game does.
- **Keeping world settings in the scenario file or in code for worlds built from packs.** A data mod could
  not patch them, which the epic asks for.

## Performance
| Scenario | Budget | Where the number comes from |
|----------|--------|-----------------------------|
| 8 `core-load` worlds built from one loaded database | the defs are held once per process, not per world (a count); `core-load` reading its settings from content stays in its M1 budget: median ≤ 4 ms, 99th percentile ≤ 6.9 ms, maximum ≤ 13.9 ms per tick | the epic, provisional; `core-load`'s budget from the M1 epic |

Def lookups allocate exactly 0 bytes per tick on the sim thread and the tick workers (the epic's **Speed**
item). The budget is measured early (with task 2); a met budget stands and is tightened, never loosened; a miss
is parked as an owner question with the numbers. The first baseline of the new scenario is committed; the
existing `core-load` baseline is not re-recorded. Fast tests stay within the gate's per-test limit; the
8-world and full-size runs go in the slow tier.

## Moddability
This goal is where content reaches the world, so it is mostly moddability: a data mod adds, replaces, patches
and removes defs a world reads; it patches world settings and tunable defaults; the base pack has no path a
mod lacks; a C# module (TestMod) registers its own def type through `IModule` and its systems read its defs and
the base defs they refer to. A mod's stores and components hold content references and are hashed like the
engine's.

## Visibility
`econ content validate --json` lists every def type the catalog's modules register. Once the state queries
land, `econ inspect --json` and the control API print a def's fields and the ID table by `pack:name`. A world's
settings and tunable defaults, with the pack each came from, are printed by the content check like any other
def.

## Agents decide / owner decides
**Agents decide (record the choice in progress.md):**
- how the content-reference type is used in stores (epic *Agents decide*), and what the hash covers for a
  reference (dense ID or `pack:name`), within the same result on every machine;
- the def types holding world settings and tunable defaults, which pack the engine's own synthetic scenarios
  (`core-load` and the rest) name for them, and how each value maps to a scenario setting it replaces, so
  each value has one source;
- what a world does when no loaded pack gives a world setting or a registered tunable's default (refused
  naming the missing def, or the value the module registered), recorded with what it means for a mod;
- how a scenario names its packs (folders, IDs, load order from dependencies) and the scenario format version;
- how `WorldBuilder` and tests that build worlds directly are given a database;
- the bench scenario's name, `--json` field names, internal naming and file layout.

**Owner decides (park in questions.md):**
- loosening any budget, provisional or not;
- re-recording an existing baseline, `core-load`'s included;
- any package;
- anything that weakens a check;
- any departure from the design or the epic, such as a base-only loading path or world settings a data mod
  cannot patch.

## Owner files this goal may change
These are marked open in `quality/protected-paths.txt`. Each change is as narrow as the work needs, with a
one-line reason in progress.md.
- `src/**/PublicAPI.*.txt`: declare `WorldBuilder`'s database input, the `IModule` def-type registration and the
  world-settings and tunable-default def types.
- `benchmarks/baselines.jsonl`: the first baseline of the many-worlds scenario for the owner's PC only.
- `.verified.*` golden files for `econ content validate --json` with the catalog's def types, the scenario
  format and `econ run --json` of a scenario built from packs.
- `.github/workflows/nightly.yml`: the many-worlds scenario in the nightly benchmark job. No existing step is
  removed or allowed to fail.

## Dependencies and blocked work
- **On `main` now:** all of M1, `m2-commands-events` (tunables), `m2-snapshots` (content-reference and ID-table
  types), `m2-run-reports` and `m2-play-sessions` (the scenario format and `econ run`), `m3-content-packs`,
  `m3-defs-binding`, `m3-defs-database` and `m3-inheritance-patching`.
- **Not on `main`:** `m2-queries-watches` (no goal folder yet: state queries and `econ inspect`) and
  `m2-control-api` (no goal folder yet), for the state-query task only. That task is blocked "waits on
  `m2-queries-watches` reaching main" (and `m2-control-api` for its control API half).
- **Waiting on this goal:**
  - `m3-schema-session-checks`' sample content scenario as several peers;
  - `m3-fingerprint`'s world-setting clause;
  - `m3-rules-world`, `m3-hot-reload` and `m3-save-pack-changes`.

## Risks and unknowns
- **Every world-building call changes.** M1 and M2 tests and the engine's synthetic modules build worlds with
  settings passed in; moving them to defs touches many call sites. No committed hash trail may move; if one
  does, every golden and committed hash it moves is listed with the reason.
- **The scenario format grows.** `m2-replays` and `m2-snapshots` read scenario files and recordings; a new
  format version keeps older files reading as before, tested.
- **`core-load` within its budget** while reading settings from content: the read happens when the world is
  built, not per tick, so the tick path is unchanged; the bench is the proof.
- **The state queries are not written yet.** Their shape is `m2-queries-watches`'; this goal uses it as it
  lands and does not build its own query path.
- **Context size.** Plan registration, the builder, scenarios, references, settings, tunables and the data
  mod as separate tasks.

## How the owner will check it
1. `pwsh scripts/check.ps1 -Full`: green.
2. `dotnet run --project src/Economicon.Cli -- run scenarios/core-load.json --json`: exit code 0, its world built
   from the packs the scenario names.
3. `dotnet run --project src/Economicon.Cli -- content validate samples/SampleBasePack/pack samples/SampleDataMod/pack --json`:
   exit code 0, listing the world-settings and tunable-default defs with the data mod's patched values.
4. `dotnet run -c Release --project src/Economicon.Cli -- bench <the suite named in the summary> --json`: exit
   code 0, with the many-worlds scenario and `core-load` listed with their numbers and baselines.
5. Once the state queries land: `-- inspect <run> <a def by pack:name> --json` prints its fields.
6. GitHub Actions on the goal branch: the three OS jobs, the NativeAOT job and the hash comparison, all green.
