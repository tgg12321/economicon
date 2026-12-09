# Content data files checked on load: the def-type registry, exact number parsing, binding defs to typed records, and staged field-level errors with pack, file and line

- **Status:** approved
- **Size:** feature
- **Created:** 2026-12-09, drafted by Claude under the owner's delegation of 2026-12-09 (overnight push; he reviews decisions after the fact)
- **Parent:** m3-content-data-mods
- **Repo:** economicon

## For the owner
**Name:** Content data files, checked on load
**Summary:** Lets the engine read game content from data files and check every value as it loads. A broken file gets an error naming the mod, the file and the line, and every mistake a check finds is listed in the same run, none caused by another.
**You'll get:**
- Broken content named by mod, file and line
- Every mistake a check finds listed in one run, none caused by another
- Numbers like 0.1 read the same on every machine
- Mods can add their own kinds of content, checked the same way

## Why
After `m3-content-packs` the engine can find packs, order them and read their JSON into a tree that knows the
pack, file and line of every value, but nothing turns that tree into the typed records the engine and modules
use. Design §7 says defs are typed records loaded from JSON through System.Text.Json source generation, with
schema validation at load and pack, file and line in every error; design §2 principle 3 says a def type a
module registers is loaded exactly like an engine type. No decimal parser for `Fixed64` exists yet
(`m1-fixed-math` shipped `Fixed64.ToString()`, ten places, and left parsing to M3), and reading numbers through
`double` would differ across machines. Every later M3 child builds on this one: `m3-defs-database` resolves the
references bound here, `m3-inheritance-patching` merges trees that this binder must accept with their positions
intact, `m3-fingerprint` writes back what was bound, `m3-schema-session-checks` exports the registry's types,
and `m3-rules-compile` parses rule text bound here with its position.

## Done when
Items marked *waits* need another child on `main` first; see *Dependencies and blocked work*. Where an item runs
`econ content validate --json`, the tests run the verb in-process with the sample and TestMod def types handed to
it (see *Agents decide*); no engine file names the sample module or TestMod.
- [ ] **Exact numbers.** A culture-invariant parser turns decimal text into `Fixed64` and into `long` exactly,
      never through `float`, `double`, `decimal` or `System.Math` (`git grep` in the summary shows it). Tests:
      `0.1` gives the nearest Q32.32 value (raw 429,496,730) and is not an error; a value exactly halfway
      between two neighbouring `Fixed64` values rounds to the even one, for positive and negative values, both
      when the lower neighbour is even and when the upper one is; a digit string of at least 100 digits rounds
      exactly, including one whose only nonzero digit past the halfway point is its last; `Fixed64.MinValue`,
      `MaxValue` and `Epsilon` parse back from their `ToString()` form; parsing `ToString()` of at least 100,000
      generated values (edges included) gives back the same value under the invariant, `en-US`, `de-DE` and
      `tr-TR` cultures; text that would round outside the `Fixed64` range is out of range; `long` accepts
      `long.MinValue` and `long.MaxValue`, rejects one past each as out of range, and rejects a fraction
      (`1.5`). Every text the grammar in *Agents decide* refuses is rejected naming the reason, one test per
      reason. A test folds the parsed raw values of a fixed set of at least 100,000 generated texts into one
      value compared with a constant; CI's three OS jobs (Windows x64, Linux x64, macOS ARM64) are green with
      the same constant. The decision record names the algorithm and its source.
- [ ] **Def-type registry.** A public registry in `Economicon.Content` takes a def type's type ID (a
      `NamespacedId`, from `m1-rng-ids`) and its record type. It is an instance handed to the loader, with no
      static mutable state. A test each: registering a type ID twice throws an exception naming it; a record
      with a field of a C# type the binder does not support fails at registration naming the def type, the
      field and the C# type; a record with a field whose name is one of the reserved names fails at
      registration naming both. Supported field kinds: `long`, `Fixed64`, `bool`, text, a reference to another
      def by `pack:name`, lists of these, and nested records made of these. The loader learns def types only
      from the registry; the sample types, `TestMod`'s type and any engine type all register through the same
      public call, and there is no other (a test or `git grep` in the summary shows it). *Waits* on the
      `Economicon.Content` project.
- [ ] **Binding keeps positions.** One def's position tree binds to an immutable instance of its registered
      record type through System.Text.Json source generation, with no reflection: `Economicon.Content` builds
      with the AOT and trim analysis every project has (`IsAotCompatible`, warnings as errors), and the
      NativeAOT job publishes `econ`, which reaches the binder through `econ content validate`. The position
      (pack, file, line) of every bound field's value can be read back from the result. A test binds a tree
      assembled in code from values of two files and reads each field's own file and line back, which is the
      shape `m3-inheritance-patching`'s merged trees take. Comments and trailing commas are accepted (a test).
      Field names match case-sensitively. *Waits* on `m3-content-packs` (the tree).
- [ ] **Precise field errors.** For each stage-(b) fault kind of the epic: JSON syntax error; unknown field;
      wrong value type (including `null`, and text that breaks the `NamespacedId` rule in a reference field or
      a def's own ID); missing required field; malformed number or number out of range (including a `long`
      with a fraction and a `Fixed64` that rounds outside its range), a test pack set seeded with exactly that
      one fault makes `econ content validate --json` exit 1 and report it exactly once, at its line (for a
      missing field, the line where the def that lacks it starts), with pack, file, line, stage, kind and the
      IDs involved (def type, the def's ID when it has one, the field path), and nothing else. One pack set
      with every one of these kinds, one per file, reports all of them in one run. The same packs without the
      faults exit 0 with no errors. No follow-on errors: a file with a syntax error reports only that error
      and the pack's other files are still checked; a field of the wrong type is not also reported missing;
      one def with two different faults reports both. Faults outside the epic's kinds are boundary errors,
      each with pack, file, line and a plain message and one test, not counted as new kinds: a field written
      twice in one def (both lines named), a def ID declared twice in one pack (both lines named), a def
      naming a type nobody registered, a reserved field name (`parent`, the patch operation) used before the
      feature that owns it lands, and every limit in *Agents decide* being passed. *Waits* on
      `m3-content-packs` (the tree and the verb).
- [ ] **Stages.** Validation runs in the epic's stages; this goal adds stage (b) after `m3-content-packs`'
      stage (a) and the place where stages (c) and (d) attach. With a stand-in later stage in a test: a pack
      set with one stage-(a) fault and one stage-(b) fault reports only the stage-(a) one; a stage-(b) fault
      keeps the stand-in stage from running; with no faults it runs. Errors come out in one fixed order
      (stage, pack load order, file path by ordinal order, line, field path by ordinal order), the same in two
      runs and under the `tr-TR` culture. The verb's error list is bounded with a total and paging, in the
      form `m3-content-packs` shipped. *Waits* on `m3-content-packs`.
- [ ] **Untrusted files.** Fuzz tests (CsCheck) over at least 10,000 generated and mutated def files and at
      least 100,000 number texts: never an unhandled exception or a stack overflow, and no single input takes
      more than 1 s; every failure is a reported error with pack, file and line (a number text alone: a
      rejection naming the reason). Deep nesting, long lists, long text and long digit strings hit the limits
      in *Agents decide* and are reported naming the limit. The number-parser half starts at once; the
      def-file half *waits* on `m3-content-packs`.
- [ ] **Sample base pack.** A synthetic base pack under `samples/` (design §12), IDs like `sample:thing-001`,
      no game names, meaning or numbers, with a manifest in `m3-content-packs`' format. Its def types are
      registered by sample code through the public registry, never by an engine-only path, and together cover
      every supported field kind: references, lists and nested records included. Its def files can be written
      once the def file layout is decided; its manifest and loading it with zero errors through the same call
      a mod's pack uses *wait* on `m3-content-packs`. Later M3 children extend it.
- [ ] **A mod can use it.** `testmods/TestMod` declares its own def type and registers it through the public
      registry, referencing only the public API of `Economicon.Core` and `Economicon.Content`. A pack of its
      defs (`testmod:` IDs) loads and validates exactly like a sample type: a test of TestMod's code checks one
      bound value of each field kind it uses, and one seeded fault per stage-(b) kind in its files gives the
      same error, with pack, file and line, as the same fault in a sample type's file. For binding, TestMod
      writes exactly what an engine type writes (its record type and whatever the registration takes, such as
      a source-generation declaration), nothing more. No engine file names TestMod. *Waits* on
      `m3-content-packs`.
- [ ] **Benchmark.** `econ bench` has the `content-read` scenario in *Performance*; on the owner's PC in
      Release it exits 0 within its budget and has a committed baseline for that PC. The numbers are in
      progress.md. *Waits* on `m3-content-packs`.
- [ ] **Gates.** `pwsh scripts/check.ps1 -Full` is green here. It is green in `../tradegame-game` built against
      this worktree, with no file in that repo changed. CI on the goal branch is green: the three OS jobs and
      the NativeAOT job.

## Scope
**In:**
- The exact decimal parser for `Fixed64` and `long`, its tests, the cross-machine constant and its declared
  public API if it is public.
- The public def-type registry in `Economicon.Content`, the supported field kinds and the registration-time
  errors.
- Binding one def's position tree to its typed record through System.Text.Json source generation, keeping
  each field's position.
- The stage-(b) checks and errors, the boundary errors and limits, and the stage pipeline later stages attach
  to; stage (b) in `econ content validate --json`.
- Fuzz tests of the parser and the binder.
- The synthetic sample base pack and the sample def types.
- TestMod's def type and its tests.
- The `content-read` scenario and its baseline.
- Decision records for: the number-parsing algorithm and grammar, the binding approach (from the spike), the
  def file layout and the reserved field names, the limits, how the verb is handed non-engine def types.

**Out:**
- The position-carrying reader and tree, manifests, packs, the layered lookup, load order, stage (a) and the
  verb's first version (`m3-content-packs`).
- Dense IDs, resolving references, the ID table, broken-reference errors, the database and printing a def
  (`m3-defs-database`). Here a reference field holds the target's `NamespacedId` and its position, unresolved.
- `parent`, add, replace, patch and remove, and merging trees (`m3-inheritance-patching`). Here their field
  names are reserved only.
- The canonical def writer, the round trip and the fingerprint (`m3-fingerprint`).
- JSON Schema export (`m3-schema-session-checks`); the registry keeps what it needs (field kinds, required
  fields) but writes nothing.
- Def types registered through `IModule`, world settings and tunable defaults as defs (`m3-world-content`).
- Parsing rules (`m3-rules-compile`). Here rule text is ordinary text with its position.
- Comparing the number constant between the JIT and NativeAOT builds (the parser is integer-only, as
  `Fixed64` is; cross-build checks belong to `m1-acceptance` and `m3-fingerprint`).
- Loading mod code into the `econ` process so the command line knows non-engine def types (M6).
- Text, art and audio as content types; hot reload; any real game content; any change to `tradegame-game`.

## Decisions already made
- **Defs are JSON read with System.Text.Json and its source generation**, comments and trailing commas allowed
  (design §7, epic). No reflection-based serializer (principle 8).
- **Exact numbers** (epic): `Fixed64` and `long` are parsed from their decimal text, never through `double`. A
  decimal `Fixed64` cannot hold exactly rounds to nearest, ties to even (owner, 2026-12-07), so `0.1` is no
  error; only a malformed number, a number out of range, or a `long` with a fraction is.
- **Every content error names the pack, file and line** (design §7), and validation runs in stages, every fault
  of a stage reported, a later stage only when the earlier ones found none (epic, *Precise errors*).
- **Merging works on the position tree before binding** (epic, *Approach*), so the binder takes one def's tree,
  not a file.
- **Defs are immutable after load** and shared between worlds (design §4.1).
- **A module's def type is loaded exactly like an engine type** (design §2 principle 3, §7.1), through one
  public registry.
- **IDs are `NamespacedId`** (on `main` from `m1-rng-ids`): def type IDs, def IDs and reference values follow
  its `pack:name` rule and its length limit.
- **Packs are untrusted input** (design §8, epic): bounds-checked, size-limited, fuzz-tested.
- **`Economicon.Content` is tier L** (epic); this code builds under the determinism bans and analyzers.
- **Sample content is synthetic** with no game meaning (epic).
- **No new package.** System.Text.Json and its source generator are part of .NET (design §11); CsCheck is
  already a test tool (design §11, in `quality/Packages.props`).
- **What this goal assumes from `m3-content-packs`** (approved, being built): what the epic promises: a
  position-carrying reader and tree with pack, file and line on every value; pack loading and the layered
  lookup; `econ content validate --json` with stage (a) and bounded output. Use what it ships, not the names
  guessed here.
- **Implementation choices are researched** (workflow doc, *Decide with evidence*).

## Approach
0. This branch is made from `main` before `m3-content-packs` merges and before the empty `Economicon.Content`
   project lands (neither is on `main` on 2026-12-09). Work first what needs neither; merge `origin/main`
   before each task that needs them.
About eight tasks, in this order:
1. Exact numbers: research at least two exact decimal-to-binary methods, build the parser test-first with the
   rounding and round-trip tests.
2. The number fuzz half and the cross-machine constant.
3. Spike the binding approach, on System.Text.Json's own reader as a stand-in for the tree: at least two ways to
   use its source generation (for example, its generated type metadata driving a binder over the tree, or its
   generated deserializer fed from the tree with each error mapped back to a position), judged on keeping
   positions, catching unknown, duplicate and missing fields without follow-ons, AOT with trim warnings as
   errors, what a mod writes for its own type, and speed on the `content-read` shape. It also settles the def
   file layout and the reserved names.
4. The registry, shaped by the spike, once `Economicon.Content` is on `main`; the sample def types and the
   sample pack's def files.
5. Once `m3-content-packs` is on `main`: binding over the real tree and loading the sample pack.
6. The field errors, the boundary errors, the stages and stage (b) in the verb.
7. The def-file fuzz half and the limits.
8. TestMod's def type, then the `content-read` benchmark and its baseline.

Rejected: binding to typed records first and mapping System.Text.Json's path-based errors back to lines
afterwards as the only source of positions (merged values come from several files, so a path no longer names
one line; epic, *Approach*); parsing numbers through `double` or `decimal` (machine differences, banned in tier
L, and the rounding is not ours); a reflection-based binder (principle 8, AOT); a binder generator of our own
instead of System.Text.Json's (design §7 names it; only if the spike shows it cannot keep positions does this
become an owner question).

## Performance
Measured on the owner's PC (Ryzen 9 9950X3D) by `econ bench`, Release build. Loading runs as a background job
(design §4.2), so it may allocate; nothing here runs inside a tick.

| Scenario | Budget | Where the number comes from |
|----------|--------|-----------------------------|
| `content-read`: 20,000 defs of 4 types in one pack, 10 fields and 2 references each; read, bind and validate; 1 thread | median ≤ 300 ms | provisional (epic, set under the owner's delegation of 2026-12-09) |

The scenario's content is synthetic and generated deterministically; generating it is not measured. The
budget follows the epic's rule: measure early, a met budget stands, a miss is parked with the measurements
while other tasks go on, and agents may tighten it but never loosen it. Measured while other lanes run, a pass
stands and a miss is re-measured once the PC is quieter before it counts. Developer loop: no new limit; each
fast test stays within the gate's 1 s (the 100,000-value round trips and the fuzz runs go in the slow tier if
they need to). The summary states the full gate's time before and after.

## Moddability
A def type a C# module registers gets loading, binding, field checks and precise errors with no extra code:
the registry and its one public call are the only way in, for the engine, the sample types and `TestMod`
alike. A modder's file gets the same errors with pack, file and line as a base-game file, and every mistake of
a stage in one run. Modders can write decimals such as `0.1` and get the same value on every machine. The
reserved field names are fixed here so that packs written now keep working when inheritance and patching land.
No hooks, callbacks or options for modders. Proof: the *Done when* item "A mod can use it".

## Visibility
Every error in `econ content validate --json` carries pack, file, line, stage, fault kind and the IDs involved
(def type, def ID when there is one, field path), in one fixed order, in bounded output with a total and
paging. A bound field's position can be read back, so later children can print where each value came from.

## Agents decide / owner decides
**Agents decide (record the choice in progress.md):** the number algorithm; the number grammar (default: JSON's
number grammar; whether exponent forms are accepted, evaluated exactly, or refused as malformed; whether a
`long` written `5.0` is accepted); where the parser lives (default: `Economicon.Core` beside `Fixed64`, so it
can start before `Economicon.Content` exists) and whether it is public; the binding approach, from the spike;
how a record declares required and optional fields and defaults; whether text values are interned; how
positions are stored beside a bound record; the fault-kind names in the JSON; whether a column is reported
besides the line; the limits (nesting depth, list length, text length, digit count; the digit limit allows at
least 100 digits); the exception types; internal naming, namespaces and file layout; public member names;
where the sample pack and its def types live under `samples/`; how the scenario's content is generated; how
`econ content validate` is handed def types that are not the engine's own before M6 loads mod code (default:
follow what `m3-content-packs` shipped; otherwise the in-process hand-off `econ bench` uses for TestMod's
scenario today; no engine file names the sample module or TestMod).
**Decided by agents under the 2026-12-09 delegation, recorded as assumptions in questions.md and listed in the
summary for the owner's review after the fact:** the def file layout modders write (one or many defs per file,
how a def names its type and ID); the field naming convention and case-sensitive matching; the reserved field
names; that a field written twice, a def ID declared twice in one pack and an unregistered def type are errors;
that `null` is a wrong value type; that, before M6, the command-line `econ` validates only packs whose def
types it knows, with the sample and TestMod types checked in-process (if that holds).
**Owner decides (park in questions.md):** loosening the budget; re-recording a baseline; any package; any process
file; anything that weakens a check; any departure from the design, including a binder generator of our own in
place of System.Text.Json's; any game-design or creative content.

## Owner files this goal may change
- `src/**/PublicAPI.*.txt`: declare the registry, the bound-def and error types the loader returns, the
  number parser if public, and any member the scenario or TestMod needs

## Dependencies and blocked work
- M1 on `main`: `m1-fixed-math` (`Fixed64`), `m1-rng-ids` (`NamespacedId`), `m1-measurement` (`econ bench`,
  the scenario API, baselines), all there. When `m1-determinism-analyzers` lands, merge it and fix what it finds.
- The empty `Economicon.Content` project (put on `main` by the orchestrating session first; not there on
  2026-12-09): the registry and everything after it.
- `m3-content-packs`: binding over the tree, the field errors, the stages and the verb, the def-file fuzz half,
  the sample pack's manifest and loading it, TestMod and the benchmark.
- M2: none.

Start at once: the number parser and its tests, the cross-machine constant and the number fuzz half; the
binding spike. Then the registry and the sample def types and files. The items that wait come last, in the
order of *Approach*. A task that needs another child's work merges `origin/main` first; if that work is not on
`main` yet, the task is marked blocked with the reason "waits on `<child>` reaching main" (for the project:
"waits on the `Economicon.Content` project reaching main"), not an owner question, and the orchestrating
session restarts the autopilot when it lands.

## Risks and unknowns
- **Positions through System.Text.Json's source generation.** Its generated deserializer reads JSON text and
  reports JSON paths, not lines, and knows nothing of our tree. The spike settles whether its generated
  metadata can drive a binder over the tree, or whether feeding it from the tree keeps every position, before
  the registry's public surface is fixed.
- **What a mod writes.** Source generation needs a declaration per type (a serializer context); if the
  registry needs one from the engine's types, a mod's type needs the same, and that is allowed. Anything a mod
  would need beyond what an engine type writes is a failure of the "A mod can use it" item.
- **Follow-on errors.** A deserializer that stops at the first fault, or reports a wrong-typed required field
  also as missing, breaks the one-error-per-fault rule. The spike tests both cases on each option.
- **Exact rounding of long digit strings.** Correct ties-to-even needs every digit, and 20,000 defs with 10
  fields is 200,000 numbers inside the 300 ms budget. Measure the parser on that shape early.
- **The tree is not on `main` yet.** Its shape is `m3-content-packs`' choice; follow what ships.
- **The def file layout and reserved names are what modders write.** No content exists yet, so they are cheap
  to change now and costly once packs exist; record them as assumptions.
- **Def types the CLI knows.** Before M6 the `econ` process loads no mod code; the sample types and TestMod's
  type reach the verb in-process. If a command-line run on the sample pack cannot work without an engine file
  naming a sample or mod assembly, keep the in-process tests, record it as an assumption, and say in the
  summary which command shows the owner the verb's output instead.
- **Untrusted files:** recursion on deep nesting, huge digit strings, long lists. Limits and fuzz tests.
- **Busy PC:** the budget is judged as the epic says.
- **Context size.** Plan the spikes and their implementations as separate tasks.

## How the owner will check it
1. `pwsh scripts/check.ps1 -Full`: green.
2. The validation run the summary names (`dotnet run --project src/Economicon.Cli -- content validate <sample
   pack> --json` if the command line knows the sample types, otherwise the named in-process test, whose JSON
   the summary shows): exit 0 on the sample base pack. The same on the seeded pack set with every fault kind:
   exit 1, one error per fault, each with pack, file and line.
3. `dotnet run -c Release --project src/Economicon.Cli -- bench <suite> --json` (the summary names the suite):
   exit 0, `content-read` listed with its number and baseline.
4. Read in `work/m3-defs-binding/progress.md`: the number and binding decision records with their
   measurements, and in questions.md the assumptions made under the delegation.
5. GitHub Actions on the goal branch: the three OS jobs and the NativeAOT job, all green.
