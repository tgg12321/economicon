# Content data files, checked on load

## For the owner
**What changed for you:**
- The engine reads game content from data files and checks it
- A broken file is named by mod, file and line, in one run
- Mods add their own kinds of content, checked the same way
**Before you merge:**
- One question waits: can a mod add rules and content kinds from one project?
- A missing field inside a group of facts is reported at the group's line, not the thing's

## Details

### What was built

Eight parts, in the order of goal.md's *Approach*, across twelve tasks (T1 to T12; T10 to T12 were added on
the way - T10 by the owner's answer to Q2, T11 and T12 by the first adversarial review).

1. **An exact decimal reader** (`NumberText` in `Economicon.Core`, public). Decimal text becomes a `Fixed64`
   or a `long` through integer arithmetic only, never `float`, `double`, `decimal` or `System.Math`: the
   fraction is held in limbs of nine digits and doubled 32 times with a sticky bit, so a value that Q32.32
   cannot hold rounds to nearest with ties to even. `0.1` gives raw 429,496,730; a 256-digit string rounds
   exactly, including one whose only nonzero digit past the halfway point is its last; `MinValue`, `MaxValue`
   and `Epsilon` round-trip through `ToString()`; 100,000 generated values round-trip under the invariant,
   `en-US`, `de-DE` and `tr-TR` cultures; and every refusal the grammar makes is named in words, one test per
   reason. The proof that no floating point is involved: `git grep -nE "(^|[^/*[:alnum:]_.])(double|float|decimal)[[:space:]]|System\.Math|Math\." -- 'src/Economicon.Core/NumberText*.cs' 'src/Economicon.Content/*.cs'`
   returns seven lines, every one of them the word "decimal" or "double" inside prose - a fault message, a
   doc comment or a comment about doubling. No code hit.
2. **A cross-machine constant.** The parsed raw values of a fixed set of 100,000 generated texts fold into one
   value compared against a constant, and CI's three OS jobs (Windows x64, Linux x64, macOS ARM64) are green
   with the same constant. Inverting the tie parity fails 11 Core tests including this one; dropping the
   long-digit sticky bit fails 13.
3. **A public def-type registry** (`DefTypeRegistry` in `Economicon.Content`). An instance, no static mutable
   state, taking a def type's `NamespacedId` and its record type. It refuses at registration: the same type ID
   twice, a field of a C# type the binder does not support (naming the def type, the field and the type), a
   field using one of the reserved names, and a nullable value type. Supported kinds: `long`, `Fixed64`,
   `bool`, text, a `pack:name` reference, lists of those, and nested records of those. The engine, the sample
   pack and `TestMod` all register through this one call; no file under `src/` names the sample pack or
   TestMod.
4. **Binding that keeps positions** (`DefSet`, `DefBinder`, `DefBinding`). One def's position tree becomes an
   immutable record through System.Text.Json source generation, with no reflection: a check over the generated
   metadata first, then the generated deserializer fed from the tree. `Economicon.Content` builds with
   `IsAotCompatible` and warnings as errors, and the NativeAOT job publishes `econ`. Every bound field's pack,
   file and line can be read back, including for a def assembled from values of two files - the shape
   `m3-inheritance-patching` will hand it. Comments and trailing commas are accepted; field names match
   case-sensitively.
5. **Stage (b) and precise field errors.** Every stage-(b) fault kind - JSON syntax error, unknown field,
   wrong value type (including `null` and a broken `NamespacedId`), missing required field, malformed number
   or number out of range - is reported exactly once at its line with pack, file, line, stage, kind and the
   IDs involved (def type, def ID, field path). One pack set with every kind, one per file, reports all of
   them in one run; the same packs without the faults exit 0. No follow-ons: a syntax error reports only
   itself and the pack's other files are still checked, a wrong-typed field is not also reported missing, and
   one def with two faults reports both. Boundary errors (a field written twice, a def ID declared twice, an
   unregistered def type, a reserved name used before its feature lands, and each of the four limits) each
   carry pack, file, line and a plain message. Errors come out in one fixed order - stage, pack load order,
   file path, line, field path, all ordinal - the same in two runs and under `tr-TR`, and the verb's list is
   bounded with a total and paging. A stand-in later stage proves a stage-(b) fault stops it and that a
   stage-(a) fault hides stage (b) entirely.
6. **Untrusted files.** Four fuzz runs: 10,000 generated and mutated def files, 400 limit cases, and 100,000
   number texts. No unhandled exception, no stack overflow, every failure a reported error with pack, file and
   line, and a per-case watchdog of 1 s over work that touches no file system. Limits: nesting depth 64, list
   length 4096, text 8192 bytes, 256 digits.
7. **A synthetic sample base pack** (`samples/SampleBasePack`), `sample:` IDs, no game meaning, registering
   its own def types through the public registry and covering every supported field kind.
8. **A mod using it** (`testmods/TestMod`): its own def type, its own `testmod:` pack, a record plus one
   `[JsonSerializable]` line and nothing more than an engine def type writes, and one seeded fault per
   stage-(b) kind giving the same error as the same fault in a sample type's file.
9. **The `content-read` benchmark**: 20,000 defs of 4 types, 12 fields each (10 facts of which 2 are
   references, plus type and ID), read, bound and validated a tick. Median **212 ms** against the 300 ms
   budget goal.md set, with a committed baseline for the owner's PC.

### How to see it working

```
pwsh -NoProfile -File scripts/check.ps1 -Full
dotnet run --project src/Economicon.Cli -- content validate samples/SampleBasePack/pack --json
dotnet run -c Release --project src/Economicon.Cli -- bench engine --json
dotnet test tests/Economicon.Cli.Tests --filter "FullyQualifiedName~ContentValidate_EveryKindOfDefFaultOnePerFile_ReportsThemAllInOneRun"
```

The second command reports the sample pack ordered with `"ok":true` and no faults, and also
`"defsChecked":false`: before M6 the `econ` process loads no mod code, so the command line knows no def types
for an arbitrary pack (assumption A8). The def-file checking itself is shown by the fourth command - the test
that seeds one fault of every stage-(b) kind, one per file, and reads back the verb's own JSON with every
error at its line. `ContentValidateDefsTests` holds the one-fault-per-kind cases beside it.

### The adversarial review

Two rounds, both recorded in progress.md.

- **Round 1: FIX FIRST**, three findings. The def-file fuzz test timed the disk, so the full gate was red at
  random, which became T11. No test held a nested record that leaves out a required field, and a mutation
  proved the loader threw an unhandled exception there while all 911 tests stayed green, which became T12. And
  the two relaxed determinism rules had been assumed under the overnight delegation when goal.md keeps them
  for the owner - re-parked as Q1, below.
- **Round 2: SHIP**, no findings. All three were re-attacked with round 1's own probes and fresh ones: the
  fuzz run's timed region now peaks at 30 ms under 8 disk stressors and 24 CPU spinners against its 1 s limit
  (round 1 measured 1.44 s), round 1's seed replays green, the watchdog still fails a case two ways, and round
  1's mutation now fails two binder tests, one verb test and the fuzz run itself, each with the exception the
  acceptance names. Nothing was weakened to make them pass: case counts, floors, limits, generators and
  budgets are all unchanged, and no test was skipped, ignored, loosened or removed.

**Disagreements: none.** Nothing in either round was recorded as disagreed with.

### Assumptions made (questions.md A1 to A10) - reverse any of them

- **A1** Where the exact number reader lives: `Economicon.Core`, beside `Fixed64` and public, so it could be
  built before anything else landed.
- **A2** What number text a content file accepts: JSON's grammar without the exponent form; `1e5` is
  malformed, and a whole-number field takes no decimal point, not even `5.0`.
- **A3** The def file layout: a file holds a list of things, each naming its own kind and its own ID as fields
  at the top; the grouping of files is entirely the pack author's.
- **A4** Field names are written as they read (camel case) and must match exactly; a near miss is told it is
  not a field rather than guessed at.
- **A5** Seven field names are held back now, before any content exists: the two that say what kind a thing is
  and what it is called, the one that says a thing is based on another, and the four for adding, replacing,
  changing and removing what another pack brought.
- **A6** Four more mistakes are errors, not guesses: a field written twice, a def ID declared twice in a pack,
  a def naming a kind nobody registered, and `null` where a value belongs.
- **A7** A pack keeps its content files in a folder called `defs`, `.json` at any depth inside it; a pack with
  no such folder simply brings no content.
- **A8** Before M6, checking a folder of content from the command line reports the packs and everything wrong
  with the pack itself, and says plainly that the content files were not checked because no kinds of content
  reached that run. Everything about the files themselves is checked where the kinds are known.
- **A9** The second safety check (ECON0105, culture-dependent text) needed the same relaxation as the first
  and got it, and no other of the six. This rides on Q1: a "no" there undoes it too.
- **A10** Each piece of content in the speed check writes ten facts of which two are links, plus its kind and
  its name - twelve lines per piece.

### Decision records (progress.md)

- How decimal text becomes an exact Q32.32 step (T1): repeated doubling with a sticky bit, cross-checked
  against an independent `BigInteger` oracle that agrees on every answer.
- The number grammar, the digit limit and where the parser lives (T1): JSON's grammar without the exponent
  form, 256 digits, in `Economicon.Core` (A1, A2).
- What pins the reader against a machine disagreeing (T2): a fold of 100,000 parsed values into one constant,
  checked by CI's three OS jobs.
- How the number fuzz half is generated and what it asserts (T2): five generator arms, one thread, 100,000
  iterations, so the time one text took is that text's time.
- How a def's position tree becomes an immutable typed record (T3): our own check over System.Text.Json's
  generated metadata first, then its generated deserializer - the only option that kept every position and
  caught unknown, duplicate and missing fields with no follow-ons.
- What a def file looks like and which names are held back (T3): a list of defs per file, camel-case fields
  matched exactly, seven reserved names (A3 to A6).
- What the spike settles for the registry's public surface (T3): a def type is an immutable record whose
  required fields are `required` init-only properties and whose optional fields are nullable with no
  initializer - measured, because a property initializer does not survive the generated deserializer.
- How a def type is handed to the engine, and what the call refuses (T4): the author writes the record and one
  `[JsonSerializable]`, and the registry takes the type ID, the record type and the generated context.
- What the registry refuses, and why at registration (T4): an `ArgumentException` naming the def type and the
  field path, at registration rather than at load, so a broken def type cannot ship.
- Nullable value types are not a field kind (T4): refused by name; an optional field is a nullable reference
  type.
- The sample pack's assembly carries no tier stamp (T4): with the reason in the project file. Superseded in T8
  - the pack gained the stamp once the rules allowed a serializer context.
- What the binder takes now that the real tree has landed (T5): walking the tree and deleting as it goes
  rather than filling a second one, 44 to 48 ms against the stand-in's 63 ms.
- A def's faults are content errors of a stage of their own (T5): the def-type ID, the def's ID and the field
  path go in `Ids`, in that order.
- How text reaches the bound record (T5): the escapes a file writes stand for the characters they name, held
  by a test over a tab, a quote and a unicode escape.
- Which files of a pack hold its defs (T5): `defs/`, as `DefSet.Folder` (A7).
- A def file's syntax error belongs to the stage that asked for the file (T6): stage (b), because that is who
  found it.
- How the verb is handed def types that are not the engine's own, before M6 (T6): handed in from the program
  that holds them, with a run that was handed nothing reporting `defsChecked: false` (A8).
- The four limits a def file is held to (T7): nesting 64 (where the reader already had it), list length 4096,
  text 8192 bytes, 256 digits - each a `const`, not a value a host can replace, because a pack must load the
  same way on every machine.
- The reserved names are held back on a def, not inside its nested records (T7): no pack loses anything by it.
- A def ID the pack already used is reported at the line the def opens on (T7), with the first declaration's
  line named too.
- What "the same error" means when a mod's file and a sample's file are not the same text (T8): the test
  compares the kind, the stage, the line, the file and the IDs.
- ECON0105 as well as ECON0102, and nothing else (T8): one helper both rules call, the other four determinism
  rules untouched (A9, and Q1 below).
- How one def of the scenario is shaped (T9): ten facts of which two are references, plus type and ID (A10).
- Where the scenario's pack lives and when it is written (T9): one folder under the machine's temporary path,
  written once, the same way `pack-order` does it.
- What made the read faster, measured one change at a time (T9): binding a def without a string per field or
  number, from 485-963 ms to 276-288 ms.
- Keeping a pass of the suite inside the time a pass is allowed (T9): 11 measured ticks, and five minutes -
  what a base build already gets.
- What of a content read was waste, measured one change at a time (T10): five commits, each with the whole of
  `Economicon.Content.Tests` behind it, bringing the median to 212 ms.
- Whether the baseline could be recorded in this task at all (T9): yes - the budget is untouched at 300 ms and
  `--record` cannot store a run that is over it.
- How to keep the per-case watchdog without timing the file system (T11): read the bytes once outside the
  timed region, which is what this repo's two disk-free fuzz runs already do.
- Which line a nested record's missing field is reported at (T12): the record's own line, so a def holding
  twenty records points at the one that is short. See *Before you merge* - goal.md's wording reads either way.

### Notes for review from `check.ps1 -Full` (not failures), each with its reason

- `src/Economicon.Analyzers/ToolsOwnType.cs` (5 lines) and
  `tests/Economicon.Analyzers.Tests/SourceAToolWroteTests.cs` (6 lines), flagged as "switches off analysis or
  nullability": the scan matching the words "generated" and "nullable" in files whose whole subject is
  generated code - the analyzer reads a `[GeneratedCode]` attribute, and the test sources are the generated
  code it reads. No analysis setting and no nullability directive changed in either file. (progress.md, T8.)
- Test renamed: `Scenarios_OfTheEnginesSuite_OnlyPackOrderMayAllocate` to `..._OnlyTheLoadingOnesMayAllocate`
  - T9 adds the suite's second loading scenario, which is the behaviour the test is about.
- Tests renamed: `TestMod_DeclaresAReferenceToEconomiconCoreAndEconomiconSimAlone` and
  `TestMod_ReferencesTheTwoEngineAssembliesAModSeesAndNoOther` - T8 is what changes that behaviour, because
  goal.md's *A mod can use it* item asks for the `Economicon.Content` reference. Both still check exactly what
  they checked before.
- `.github/macos-gate.slnf` changed (CI): the sample base pack project was added, so the macOS gate builds
  every project (`GateSolutionTests`).
- `src/Economicon.Content/PublicAPI.Unshipped.txt` and `src/Economicon.Core/PublicAPI.Unshipped.txt` changed
  (the declared public API): the registry and its errors, `DefSet`, `ContentLoad`, `ContentCheck`, the four
  `ContentErrorKind` values, `NumberText`, and `NamespacedId.ReasonItIsNotAnId` taking a span where it took a
  string so a reference can be checked without building one. goal.md's *Owner files this goal may change*
  grants `src/**/PublicAPI.*.txt`.
- Three tests in `DefBinderTests` were rewritten in T6 for the fixed error order it introduces; all three
  still check what they checked before.

### Still parked for the owner

**Q1 (T8): should a mod be able to add its own kind of content from one project?** The full question, its
three options and the recommendation are in questions.md. In short: a def type needs one `[JsonSerializable]`
line on a serializer context in its own assembly, and the generated context holds statics that the engine's
mutable-static rule (ECON0102) reports in a tier L assembly. The recommended option - which was built, on a
reading of the overnight delegation that the first review found too wide - makes that rule, and the
culture-dependent-text rule beside it (A9), skip a member inside a type a generator the engine does not own
declared. The other four determinism rules are untouched, the flag that makes generated code analysed at all
stays on, and a test holds both halves of each rule: a tool's own type passed over, the same code in a
hand-written partial still reported. A "no" reverses two lines and a test, and `testmods/TestMod` then needs a
second, unstamped project for its def type, which breaks goal.md's *A mod can use it* item as written. Round 2
added one detail to the question: the exemption tests only for the `[GeneratedCode]` attribute and not for the
tool's name, which is the same thing today but would cover an engine generator that ever declared a whole type
of its own.

### Follow-ups (not tasks)

- `ZipPackFuzzTests` still times the file system with a measure-twice retry, because `ZipPack.Open` takes a
  path. It predates this goal; it is the remaining place where a busy PC can colour the full gate.
- `DefSetFuzzTests` is the only one of the four fuzz runs with no whole-run watchdog, so a load that never
  returns hangs the run rather than failing it. Worth adding when a form that is not wall clock over 10,000
  cases is settled.
- The `content-read` budget keeps 300 ms against a 212 ms baseline, but its 99th percentile and maximum are
  still 900 ms against a measured 226 ms, so a 3x tail regression would pass silently. Tightening it needs a
  measurement of the tail on a busy PC. T11 measured the median at 329 ms after an hour of building on the
  machine, so that budget has the same machine sensitivity T11 removed from the fuzz run.
- `econ content validate` on a pack whose only def file is `this is not json at all {{{` prints `"ok":true`
  with `"defsChecked":false` and exits 0. Sanctioned by A8, but claiming `ok` while nothing was checked is
  worth reconsidering when M6 loads mod code.
- `DefFieldKind`, `DefFieldType` and `DefBinding.DefField` are internal and `BoundDef` exposes no per-field
  kind, so `m3-defs-database` and `m3-fingerprint` must either live inside `Economicon.Content` or add public
  surface; nothing public says which field paths hold references. `DefTypeRegistry` likewise has no accessor
  for what is registered, which `m3-schema-session-checks` will need.
- The message for a nested record's missing field says "a def of 'sample:thing' needs a field 'measure.limit'"
  where the thing short of the field is a record inside the def. The path and the line are right; the wording
  is loose.
- `SomethingLeftOut` in the fuzz generator takes out the first occurrence of the drawn field name, so in a
  file of two or three defs it is always the first def that loses it. A drawn def would widen the shape.
- `ContentError.Stage` is `init`-settable, so a def file's reader fault can be re-stamped as binding; an
  error's stage is no longer fixed where it is created.
- `_faults.Sort` in `DefBinding.Faults()` is unstable on (line, field path); no current pair of faults shares
  both, but a future kind that could would order nondeterministically.
- A JSON escape inside an ID is read two ways - a def's own `id` comes from the unescaped text, while
  reference values and field names are matched against the file's raw bytes. No ID character needs escaping,
  so no real file reaches it.
- Performance left on the table, all measured in T9 and T10: the reader's own share of a tick,
  `DefBinder.Bind` asking `GetTypeInfo` per def, `NamespacedId` building two strings per ID, the
  repeated-member check hashing every member name, and a read file keeping up to a quarter more table than it
  holds.
- `ContentStage.Reading`'s doc comment says reading covers a pack's files "and their text", which is now true
  of the manifest only.

### The checks

`pwsh -NoProfile -File scripts/check.ps1 -Full` on the branch head: `[ok] build 46.8s`, `[ok] tests (all)
258.9s`, `[ok] guard scan 2.8s`, **GREEN in 308.6s**. The fast gate runs in about 15 to 20 s; the full gate
took 224.7 s before this goal's last tasks and 308.6 s now. `../tradegame-game`'s own full gate against this
worktree is green in 7.3 s with no file in that repo changed. CI on `5057a9c` (run 48495887984):
`check (windows-latest)`, `check (ubuntu-latest)`, `check (macos-latest)`, `native-aot` and `compare-trails`
all success.
