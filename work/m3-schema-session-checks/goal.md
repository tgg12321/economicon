# Editor schemas and mod-mismatch checks: a JSON Schema for every def type, and the content fingerprint checked at multi-peer session start and in replays

- **Status:** approved
- **Size:** feature
- **Created:** 2026-12-09, drafted by Claude under the owner's delegation of 2026-12-09 (overnight push; he reviews decisions after the fact)
- **Parent:** m3-content-data-mods
- **Repo:** economicon

## For the owner
**Name:** Editor help and mod-mismatch refusals
**Summary:** Gives modders a description of every kind of game content, which their editor uses to suggest and check fields as they type. Games started together, and replays, are stopped before they begin when the mods differ, and the mod that differs is named.
**You'll get:**
- Modders' editors suggest and check content fields as they type
- A mod's own kinds of content described the same way, with no extra work
- Players whose mods differ are stopped at the start, the mod named
- A replay without the mods it was recorded with is refused, naming them

## Why
Once `m3-defs-binding` is in, def types are registered in one public registry (`DefTypeRegistry`) and loaded
from hand-written JSON. But modders get no help in their editor: no field suggestions and no warning before the
engine loads the file. Design §7 asks for exactly that: `econ content schema` writes a JSON Schema for every def
type, "generated from the same source as the loader". Design §7 also says the content fingerprint is "required
to match in ... replays and multiplayer handshakes", and design §8 says a session-start mismatch "is reported by
pack and module, so players see which mod differs". M2 checks only the module list (`m2-multi-peer-checks` at
session start, `m2-replays` when replaying). `m3-fingerprint` computes the fingerprint, but nothing compares
it. This goal makes sessions and replays compare it. It is also the replay refusal path that `m3-hot-reload`
builds on (epic Breakdown), and it gives the M3 epic its sample content scenario run as several in-process
peers.

## Done when
Every item *waits* on another child reaching `main` (this goal starts once `m3-defs-binding` is there); see
*Dependencies and blocked work*. No engine file names the sample packs or TestMod. Where a test runs an `econ`
verb on sample or TestMod def types, it hands them in-process in the way `m3-defs-binding` settles for
`econ content validate`.
- [ ] **A schema per def type.** For every def type registered in a `DefTypeRegistry` there is one JSON Schema
      object schema. It is built from the registry and its field-kind reading, the same source the loader binds
      through, with no second list of fields. The schema holds:
        - `type` as a constant equal to the def type's ID;
        - `id` as a string under `NamespacedId`'s `pack:name` rule: its characters and `NamespacedId.MaxLength`;
        - every field the loader accepts, under the name a file writes (camel case, exact), each with its kind:
          - whole number: an integer within `long`'s range;
          - `Fixed64`: a number within `Fixed64`'s range;
          - true or false: a boolean;
          - text (rule text included: a rule field is text here): a string;
          - reference: a string under the `pack:name` rule;
          - list: an array of its item kind;
          - nested record: an object with its own fields, under the same rules.
      Every required field is required and every optional field is not. `null` is accepted nowhere, because the
      loader calls it a wrong value type. No field the loader would call unknown is accepted, at any depth. A
      limit the loader enforces (list length, text length) appears where JSON Schema can state it. Tests:
        - one test per field kind;
        - one test per reserved field name (the seven `m3-defs-binding` fixed), showing the schema treats it as
          the loader on `main` does;
        - a test that, for every sample def type and TestMod's, compares each schema's fields, kinds and
          required list against the registry's own, so a field the loader gains or loses without the schema
          following makes it fail.
      The decision record of the exporter spike (see *Approach*) names what the .NET schema exporter gives for
      references, `Fixed64`, required and nullable fields, and nested records, and the option chosen.
      *Waits* on `m3-defs-binding`.
- [ ] **The verb.** `econ content schema <folder> [--json]` writes one schema file per def type into the
      folder, plus whatever else *Agents decide* settles, and nothing outside it.
        - File names map one-to-one from def type IDs and are valid on Windows, Linux and macOS. Tests: two IDs
          that a naive mapping would merge (such as `sample:x.y` and `sample.x:y`) get two files; an ID whose
          pack or name is a Windows device name (`con`, `nul`), one whose name ends in `.`, and one with `..`
          each get a file inside the folder.
        - The output is byte-identical across two runs and under the `tr-TR` culture, with one fixed field order
          and `\n` line endings.
        - `--json` lists each def type ID with its file, in bounded output with a total and paging.
        - Exit codes follow design §9 (0 written, 2 usage error such as a missing folder argument, 3 engine error
          such as a folder that cannot be written), with a test for each code the verb can return. If
          `econ help --json` (`m2-run-reports`) is on `main`, the verb has its entry there.
        - The exporter builds with the AOT and trim analysis every project has (warnings as errors), and the
          NativeAOT job publishes `econ` with the verb in it.
      *Waits* on `m3-defs-binding`.
- [ ] **Golden sample schema.** A committed expected copy of the schemas for the sample base pack's def types
      and TestMod's def type is compared byte for byte by a test that runs the verb through the same entry point
      as the binary. It is green on the Windows x64, Linux x64 and macOS ARM64 jobs. progress.md shows the test
      going red when one field of a sample def type is renamed. *Waits* on `m3-defs-binding`.
- [ ] **Inheriting and patching defs.** Once `m3-inheritance-patching` is on `main` (it is before any later
      item can start, since `m3-fingerprint` needs it), the schema accepts `parent` and the patch operations
      exactly where and as that loader accepts them, including a def that leaves required fields to its parent
      or patches only some fields. The reserved-name tests and the golden copy are updated to match, and a test
      shows one sample data mod def using each of them accepted. *Waits* on `m3-inheritance-patching`.
- [ ] **Session start.** A multi-peer session over in-process peers compares the peers' content fingerprints
      before any tick and refuses to start on a mismatch, with one refusal per difference:
        - one peer loads the sample data mod and the other does not: the refusal names the pack, with its
          version on the side that has it and "missing" on the other;
        - both load the same packs in a different order: the refusal names the packs out of place;
        - both load the same packs at the same versions, but one field of one peer's copy of the data mod is
          edited: the refusal says the content differs with the same packs and versions, naming the pack when
          the fingerprint's parts can tell which;
        - TestMod (an `IModule`) is presented at two different `ModuleVersion`s: the refusal names the module
          and both versions, once, with no second refusal for the same module from M2's module-list check.
      Every refusal carries both fingerprints and their parts (pack list with versions in load order, module
      list with versions, content hash) in its message and its JSON form. Peers with equal fingerprints start as
      before. If a fingerprint crosses M2's transport as bytes, its decoding is bounds-checked and fuzz-tested
      (CsCheck) like the replay section below. *Waits* on `m3-fingerprint` and `m2-multi-peer-checks`.
- [ ] **Replays.** A replay records the content fingerprint and its parts beside M2's engine version and
      module list.
        - A replay recorded with the sample data mod and replayed without it is refused through the public
          replay call and by `econ replay`, which exits 3 naming the pack.
        - A replay recorded with a different TestMod version is refused naming the module and both versions,
          once, with no second refusal from M2's module-list check, and with the exit code M2 documents for a
          module-list refusal.
        - Every refusal prints both fingerprints and their parts. The same content replays exactly as before
          (exit 0, checkpoints equal).
        - The fingerprint section of a replay file is untrusted input. Truncated, oversized and fuzzed (CsCheck)
          fingerprint sections are refused with a clear error, never a crash or an unbounded allocation.
      The in-process cases *wait* on `m3-fingerprint` and `m2-replays`. The `econ replay` case, recorded by
      `econ run` on the sample content scenario, also *waits* on `m3-world-content`.
- [ ] **Sample content as several peers.** A sample content scenario is shipped and runs as 2 and as 4
      in-process peers over loopback in CI on all three operating systems on every push. It is a world built
      from the sample base pack and the sample data mod, with synthetic content and assertions on values the
      data mod changed. All peers' checkpoint hashes are equal and the assertions pass. If M2's multi-peer job
      does not pick up every shipped scenario on its own, the scenario is added to it. *Waits* on
      `m3-world-content` and `m2-multi-peer-checks`.
- [ ] **A mod can use it.** TestMod's def type is in the exported schemas from its registration alone, with
      no line of TestMod's or the engine's code added for the schema (`git grep` in the summary shows it). The
      sample data mod and TestMod are what the session and replay refusals above name, so a mod pack and a
      mod module are each named by their own ID.
- [ ] **Gates.** `pwsh scripts/check.ps1 -Full` is green here. It is also green in `../tradegame-game` built
      against this worktree, with no file in that repo changed. CI on the goal branch is green: the three OS
      jobs and the NativeAOT job, and, once the last items land, the multi-peer job.

## Scope
**In:**
- The exporter spike and its decision record.
- Schema generation from the registry: field kinds, required and optional, no `null`, no unknown fields,
  limits, the `type` and `id` fields, and `parent` and the patch operations as the loader on `main` accepts
  them. Its declared public API, if public.
- `econ content schema`: file naming, deterministic bytes, `--json`, exit codes.
- The golden sample schema, TestMod's type included.
- The fingerprint comparison at multi-peer session start, refusals naming the pack or module with both
  fingerprints.
- The fingerprint and its parts in the replay file, the replay refusals, and their fuzz tests.
- The sample content scenario, and running it as several peers in CI.
- Decision records for: the exporter (spike), the JSON Schema draft and `$id` form, the file layout and naming,
  how fingerprint differences are found and shown, and where the session check sits relative to M2's module
  check.

**Out:**
- Computing the fingerprint, its parts, the canonical writer and the round trip (`m3-fingerprint`).
- Fingerprints in saves, the remap and the missing-content refusal (`m3-save-pack-changes`). Saves record the
  fingerprint but do not require it (epic).
- A JSON Schema validator in the engine or as a test package (epic *Out*; no package is granted).
- Rule syntax inside the schema. A rule field is text here (`m3-rules-compile` owns rules).
- Field descriptions written by a def type's author. The schema carries kinds, limits and the reference rule.
- Def schemas listed in `econ help --json`: `m2-run-reports` left them to M3 and the epic names no child for
  them. One follow-up line in progress.md for the epic.
- Network handshakes beyond in-process peers, joining mid-game, resync, and fetching a missing mod (design §13:
  built with the first multiplayer game).
- Refusing a hot reload in a multi-peer session, and replay refusal at a recorded reload (`m3-hot-reload`).
- The tier A refusal and M2's module-list check, except to keep one refusal per difference.
- Mod assembly hashes in the fingerprint (M6). Schemas for UI layouts, text, art or audio (M4, M5).
- Any real game content, and any change to `tradegame-game`.

## Decisions already made
- **The schema is generated from the same source as the loader** (design §7): the registry and its
  field-kind reading, so the two cannot disagree.
- **The schema is for modders' editors.** The engine does not validate against it. Load-time checks stay the
  loader's (epic *Out*).
- **System.Text.Json's schema exporter is part of .NET**, and the epic grants it. Whether it is used is the
  spike's call (epic *Risks*).
- **The fingerprint must match in replays and at multi-peer session start; saves record it but do not require
  it** (epic, design §6, §7).
- **A mismatch is reported by pack and module** (design §8). A refused replay over a missing pack exits 3
  (epic, design §9).
- **What this goal assumes from `m3-defs-binding`** (approved, being built): one public registry as the only
  way in (`DefTypeRegistry.Add<TDef>(typeId, metadata)` on its branch, with `typeId` a `NamespacedId`); the
  field kinds (whole number, `Fixed64`, true or false, text, reference, lists of these, nested records); a def
  file that is a list of defs each naming `type` and `id`; camel-case field names matched exactly; seven
  reserved names (`type`, `id`, `parent`, `add`, `replace`, `patch`, `remove`); `required` for a required field
  and nullable for an optional one; `null` as a wrong value type; the in-process hand-off of non-engine def
  types to `econ` verbs. Use what ships, not the names guessed here.
- **What this goal assumes from `m3-fingerprint`** (no goal.md yet): what the epic promises. That is a public
  fingerprint with its parts (pack list with versions in load order, module list with versions, content hash),
  computed through `m1-table-stores-hashing`'s xxHash3 helper. Follow what ships.
- **What this goal assumes from M2**: from `m2-multi-peer-checks`, N in-process peers over loopback with peer 0
  ordering turns, the refusal of differing module lists, `econ run --peers N`, and the CI job running every
  shipped scenario as 2 and 4 peers. From `m2-replays`, the replay file (initial snapshot or seed, engine
  version, module list, command log, checkpoint hashes), `econ replay`, and its refusal path. Follow what
  ships.
- **Replay files and anything a peer sends are untrusted input** (design §8): bounds-checked, size-limited and
  fuzz-tested.
- **`Economicon.Content` is tier L** (epic). Building a schema needs no file IO; writing files lives in the
  host (`Economicon.Cli`).
- **No new package.** System.Text.Json and its schema exporter are part of .NET; CsCheck is already a test
  tool.
- **Sample content is synthetic** with no game meaning (epic).
- **Implementation choices are researched** (workflow doc, *Decide with evidence*).

## Approach
0. Start once `m3-defs-binding` is on `main`. The first task merges `origin/main`; if it is not there, the task
   is marked blocked "waits on `m3-defs-binding` reaching main".
About eight tasks, in this order:
1. Spike the schema exporter (`JsonSchemaExporter` over the registry's metadata under the engine's options)
   against a walk of our own over the registry's field kinds. Judge them on: references and `Fixed64` (custom
   converters, about which the exporter may say nothing), required versus nullable, `null` refused,
   unknown-field refusal at every depth, nested records, AOT and trim, and how much code each needs. Record the
   choice with the generated output of both.
2. Schema generation, test-first per field kind, with the registry comparison test and TestMod's type.
3. `econ content schema`: naming, deterministic bytes, `--json`, exit codes, and the golden sample schema on
   three OS.
4. `parent` and the patch operations in the schema. *Waits* on `m3-inheritance-patching`.
5. Session start: the fingerprint comparison and its refusals. *Waits* on `m3-fingerprint`,
   `m2-multi-peer-checks`.
6. Replays: the fingerprint in the replay file, the refusals, and fuzz tests of the new section. *Waits* on
   `m3-fingerprint`, `m2-replays`.
7. The sample content scenario as 2 and 4 peers in CI, and the `econ replay` exit-3 case recorded from it.
   *Waits* on `m3-world-content`, `m2-multi-peer-checks`, `m2-replays`.
8. The gates: `check.ps1 -Full` here and in `tradegame-game`, and CI.

Rejected:
- A hand-written schema per def type. It would be a second source that drifts from the loader (design §7).
- Validating sample files against the schema with a test package. No package is granted, and the engine's own
  loader is the check.
- Comparing only the module list at session start, as M2 does. That misses the packs, which design §8 asks to
  name.

## Performance
`m3-schema-session-checks` adds no tick path and no scenario (epic, *Performance*). The fingerprint comparison
runs once at session start and once when a replay opens. The schema export runs on demand from the command
line. The sample content scenario has no speed budget; the multi-peer job judges it by equal checkpoint hashes,
as it judges every scenario. Developer-loop time: no new limit; each fast test stays within the gate's 1 s, and
the fuzz runs go in the slow tier if they need to. The summary states the full gate's time before and after.

## Moddability
A def type that a C# module registers (today TestMod's, from M6 a loaded mod's) gets its schema with no extra
code, through the same registry as the engine's and the sample's. A modder points their editor at the written
schemas and gets field suggestions and checks for their own and the base game's def files, including defs that
inherit or patch. A data mod or a module that differs between peers, or between a replay and its replaying
host, is named by its own pack or module ID. No hooks, callbacks or options for modders. Proof: the *Done when*
items "A mod can use it", "Session start" and "Replays".

## Visibility
`econ content schema --json` lists every def type and its file, with a total and paging. Session-start and
replay refusals carry, in their message and JSON form, the differing pack or module and both fingerprints with
their parts. `econ replay` prints them with its `--json` output and exit code.

## Agents decide / owner decides
**Agents decide (record the choice in progress.md):**
- the exporter or our own walk (from the spike);
- the JSON Schema draft (default 2020-12) and the `$schema` and `$id` form;
- the file layout and naming (one-to-one and valid on all three OS). Default: one file per def type plus one
  schema for a def file, a list whose items pick their def type's schema by `type`, since one file mixes def
  types;
- how a reference shows the def type it points to, when the registry knows it;
- which limits appear in the schema;
- what the verb does with files already in the folder;
- the JSON output shapes;
- how fingerprint parts are compared and the differences listed;
- where the session check sits relative to M2's module-list check (one refusal per difference);
- how a test presents TestMod at a second version without changing TestMod itself;
- how the replay file stores the fingerprint (by M2's format-version rules);
- how `econ replay` learns which packs are present;
- the sample content scenario's synthetic content and assertions, and how a scenario names its packs if
  `m3-world-content` does not ship that;
- internal naming, namespaces and file layout; public member names.

**Decided by agents under the 2026-12-09 delegation, recorded as assumptions in questions.md and listed in the
summary for the owner's review after the fact:**
- the schema layout modders point their editors at (files, names, draft);
- that the same packs in a different order are refused at session start, as the fingerprint's load order
  implies;
- that a module-version refusal in a replay keeps M2's exit code.

**Owner decides (park in questions.md):** loosening any budget; re-recording a baseline; any package (a JSON
Schema validator included); any process file; anything that weakens a check; any departure from the design,
such as starting a session or a replay despite a fingerprint mismatch; any game-design or creative content.

## Owner files this goal may change
- `src/**/PublicAPI.*.txt`: declare the schema builder if public, the refusal types and their members, and any
  member the scenario or TestMod needs
- `.github/workflows/*.yml`: the sample content scenario in the multi-peer job, if that job does not pick it up
  on its own

## Dependencies and blocked work
- M1 on `main`: `m1-rng-ids` (`NamespacedId`), `m1-fixed-math` (`Fixed64`'s range), `m1-world-schedule`
  (`IModule`, `ModuleVersion`), all there. The sample content scenario needs what `m3-world-content` needs
  (`m1-world-schedule`, `m1-table-stores-hashing`, `m1-entities`, `m1-jobs`, `m1-acceptance`) and reaches them
  through it.
- `m3-defs-binding`: everything (the registry, the field kinds, the sample pack, TestMod's type, the verb
  hand-off).
- `m3-inheritance-patching`: `parent` and the patch operations in the schema.
- `m3-fingerprint`: the session and replay checks.
- `m3-world-content`: the sample content scenario as peers, and the `econ replay` case recorded from it.
- M2: `m2-multi-peer-checks` (the M3 epic's **M2-session**) for the session check and the peers scenario;
  `m2-replays` (**M2-replays**) for the replay check.

Start once `m3-defs-binding` is on `main`: the spike, schema generation, the verb and the golden schema. The
inheritance, session, replay and peers tasks come last, in the order of *Approach*. A task that needs another
child's work merges `origin/main` first. If that work is not on `main` yet, the task is marked blocked with the
reason "waits on `<child>` reaching main", not an owner question, and the orchestrating session restarts the
autopilot when it lands.

## Risks and unknowns
- **The exporter on custom types.** `Fixed64` and `NamespacedId` are read by engine converters, about which
  the exporter may say nothing (an empty schema). A nullable optional field may come out as "string or null",
  which the loader refuses. The spike settles both before any public surface is fixed.
- **Inheritance and patches change what is required.** A def with `parent`, or a patch, may leave out required
  fields. Until `m3-inheritance-patching` lands the schema follows the loader on `main`, which refuses those
  names; its own item brings the schema in line once it lands. The registry comparison test makes a mismatch
  with the loader fail.
- **No validator to prove an editor reads the schema.** Tests check the schema's structure. The summary shows
  one sample def file opened against it in an editor, by hand.
- **Shapes not yet written.** `m3-fingerprint` and `m3-world-content` have no goal.md, and the M2 children are
  not on `main`. Follow what ships; a mismatch with this goal is recorded, not guessed around. If a session or
  recording cannot be handed its fingerprint before `m3-world-content` gives a world its content, that task is
  marked blocked "waits on `m3-world-content` reaching main".
- **Double refusals.** M2 already refuses differing module lists, at session start and in replays. Two checks
  naming the same module break the one-refusal-per-difference rule.
- **Cross-OS bytes and file names** for the golden schema: line endings, number formatting, and names Windows
  reserves or trims.
- **Command-line def types and modules.** Before M6, `econ` knows only the engine's def types and the modules
  in its catalog. If the command line cannot show the sample schemas, or cannot run the sample content scenario
  (for the multi-peer job and the `econ replay` case), the tests run it through the same entry point as the
  binary with the sample types handed in-process, as M2 runs TestMod's scenario, and the summary names that
  test.
- **Busy PC and CI runners:** the peers job is judged as M2 judges it.
- **Context size.** Plan the spike and its implementation as separate tasks.

## How the owner will check it
1. `pwsh scripts/check.ps1 -Full`: green.
2. `dotnet run --project src/Economicon.Cli -- content schema <folder> --json`, or the in-process test the
   summary names: exit 0, one schema per def type, the sample types and TestMod's included.
3. Optionally, open a sample def file in an editor pointed at the written schema and see field suggestions.
4. The session and replay refusal outputs the summary shows: the differing pack or module named, both
   fingerprints, and `econ replay` exiting 3.
5. GitHub Actions on the goal branch: the three OS jobs, the NativeAOT job, and the multi-peer job with the
   sample content scenario.
6. Read `work/m3-schema-session-checks/progress.md` for the exporter decision record, and questions.md for the
   assumptions made under the delegation.
