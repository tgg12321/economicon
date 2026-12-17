# Progress

## 2026-12-12: Planned 8 tasks

`work/m3-fingerprint/goal.md` is approved and everything it needs but `m3-world-content` is on `main`:
`src/Economicon.Content` holds the packs, the binder, the def database and the inheritance and patching stages
(`PackSet.Open`, `ContentLoad.Of`, `DefDatabase`), `src/Economicon.Sim` holds the xxHash3 helper
(`StateHash.Of`) and `ModuleVersion`, `src/Economicon.Cli` holds `econ content validate`, the module catalog
and the bench suite with `engine:patched-content-load`, and `samples/SampleBasePack`, `samples/SampleDataMod`
and `testmods/TestMod` are the pack, the data mod and the mod the goal builds on. Eight tasks, one per
*Approach* step, which is what the goal estimates; T1 to T7 can run back to back and T8 waits.

What the reading of the code settled before the tasks were written:

- **The writer belongs in `Economicon.Content`, the fingerprint value in `Economicon.Sim`.**
  `Economicon.Content.csproj` references only `Economicon.Core` and has no `System.IO.Hashing`;
  `Economicon.Sim.csproj` references `Economicon.Content` and `System.IO.Hashing`. So Content produces the
  canonical bytes and Sim combines them with the module list through `StateHash` - no new package and no new
  project reference, which is what goal.md's *Risks* item about the helper asks for.
- **Order comes from the slot array, never from a dictionary.** `DefDatabase` keeps `_idBySlot` and `_bySlot`
  in pack load order and, inside a pack, by the def's own ID, with a `FrozenDictionary` only for lookup. The
  writer and the hash walk the slots; the frozen dictionary has no content-decided order (determinism rule,
  no unordered iteration).
- **Field order already exists.** `DefPrinter.FieldsOf` walks a def type's properties in declaration order
  and skips the ones a file left out, which is the traversal the canonical form needs; `DefFieldKind` lists
  the kinds a field can be, including Rule, Modifier and Effect, with `Unsupported` for the rest - that enum
  is the boundary T2's refusal is built on.
- **A rule is already text.** `WrittenRule.Text` holds the rule as its file wrote it with the JSON escapes
  resolved, so a rule field is written back verbatim and its `RuleColumns` (a file position) stay out of the
  form and out of the hash. The sample base pack has a rule field today (`things.json`, `output`), so T2
  cannot defer rules.
- **The module list is reachable from the CLI.** `ModuleCatalog` sits in the Cli project, `VerbHost` defaults
  it to `ModuleCatalog.OfTheEngine`, and `CatalogedModule` already prints `<id> <version>` - so
  `econ content validate` can print the module part and a test can hand in a catalog carrying TestMod (T5).
- **The CI comparison needs no new script.** `.github/compare-trails.ps1` holds no list of files or sections:
  it compares whatever artifacts arrive against a named reference with an expected count, so T6 adds a second
  artifact family (`fingerprint-*`) and reuses the script. `nightly.yml` runs the whole `bench engine` suite,
  so T7's scenario joins the nightly job by being registered in the suite.

Order and what each task de-risks:

- **T1** settles the form with evidence and writes it down beside the content format, then writes a loaded
  database out. First because every later task depends on the bytes it fixes, and because the number-text
  risk (goal.md, *Risks*) is proved here by the two-cultures and two-directories tests rather than waiting for
  CI in T6.
- **T2** covers the remaining field kinds, draws the boundary for a kind the writer cannot write, and puts the
  writer behind an `econ` verb, so the form can be looked at without a test harness (visibility rule).
- **T3** is the round trip itself, in the slow tier, for the three cases the goal names.
- **T4** is the fingerprint and its parts, with the change and no-change tests, and takes the budget
  measurement the goal asks for "early (with task 4)".
- **T5** puts the value and its parts in `econ content validate`, text and `--json`, with goldens.
- **T6** is the cross-machine check, which can only be green once a machine-independent value exists.
- **T7** is the bench scenario, its first baseline and the cross-repo gate in `../tradegame-game`.
- **T8** waits on `m3-world-content` reaching `main` and is planned last (goal.md, *Approach* step 0).

Open files these tasks must change, each as narrowly as the work needs (reasons repeated at the commit):
`src/Economicon.Content/PublicAPI.Unshipped.txt` (T1, the writer), `src/Economicon.Sim/PublicAPI.Unshipped.txt`
(T4, the fingerprint value), `.verified.*` goldens (T1, T2, T5), `.github/workflows/ci.yml` (T6) and
`benchmarks/baselines.jsonl` (T7, the first baseline of the new scenario only). No task needs a process file.

The choices the goal leaves to agents are logged as assumptions A1 to A5 in questions.md; nothing is parked
for the owner.

## 2026-12-12: T1 - the canonical def form, documented and written out

`CanonicalContent.Of(load, packs, defTypes)` builds the canonical form of a loaded database as a list of
`CanonicalFile(Path, Text)`, and `WriteTo(folder)` puts it on the disk. `CanonicalText` builds the text of one
file. `docs/formats/canonical-def-files.md` states the rules a person writing a pack by hand follows.

What moved to make room: the six field-name constants of `PackManifest` went from `private` to `internal`, so
the one file that reads a manifest's field names is the one file that says what they are called; and
`RecordOf(typeId)` moved out of `DefPrinter` into `DefTypeRegistry`, where both the printer and the writer ask
for the record a def type binds to.

**Evidence.** `pwsh -NoProfile -File scripts/check.ps1` -> `GREEN in 34.5s` (build 21.2s, tests (fast) 11.9s,
guard scan 1.4s). Six tests in `CanonicalContentTests`, one per acceptance item:
`Of_TheSampleBasePack_WritesAFolderPerPackOfTheLoad`, `Of_TheSampleBasePack_IsTheTextOfTheGoldenFile`,
`WriteTo_TwiceInOneProcess_IsByteIdenticalFiles`, `WriteTo_FromAnotherWorkingDirectory_IsByteIdenticalFiles`,
`Of_UnderACultureThatWritesADecimalComma_IsTheTextOfTheGoldenFile` and
`Of_ValuesAtTheEdgeOfTheirKind_WritesTheTextTheFormStates` (zero, a negative, `long.MaxValue`,
`long.MinValue`, the smallest `Fixed64` step, an empty string, and a string holding a quote, a backslash, a
tab, a line end, `<` and a non-ASCII character).

**What I looked at.** Wrote the sample base pack's canonical form to a scratch folder with `WriteTo` and read
the two files; then loaded the written folder back through the CLI:
`econ content validate tmp/t1-canonical/sample --json` -> `{"ok":true,...,"errors":{"total":0,...}}`, exit 0,
and `econ content ids` the same. The written form is loadable content, not just bytes a test compares. The CLI
registers no def type of the sample pack, so it reports `defsChecked:false` and cannot bind the defs - the
full round trip through the binder is T3's, and T2 puts the writer behind a verb so this needs no scratch
folder again.

**Notes for review, with reasons.**
- `src/Economicon.Content/PublicAPI.Unshipped.txt`: 18 lines for `CanonicalContent` and `CanonicalFile`, the
  public call acceptance item 3 asks for. Nothing else in the file changed.
- `tests/Economicon.Content.Tests/CanonicalContent.SampleBasePack.verified.txt`: a new golden, the sample base
  pack's written form (acceptance item 4). It records a new behavior; no existing golden changed.

**Follow-ups.**
- `PackVersionRange.ToString()` returns the text the manifest declared, so `[1.0.0]` and `[1.0.0,1.0.0]` write
  differently though they mean one range. Two packs that differ only in that spelling would get different
  fingerprints. Documented as a rule rather than normalised; normalising it later is a writer change and new
  goldens.
- `defs/defs.json` is one file per pack. Splitting a large pack's defs over several files would be friendlier
  to read and to diff, and would not change any rule above; nothing in this goal needs it.

### Decision: What exactly are the canonical bytes of a loaded def database? (T1, 2026-12-12)

**Options:**

- **Sort every object's field names and strip all whitespace**, as RFC 8785 (the JSON Canonicalization Scheme)
  requires: "JSON object properties MUST be sorted recursively", the sort key being the raw unescaped names
  "formatted as arrays of UTF-16 code units... independent of locale settings" (section 3.2.3), and
  "Whitespace between JSON tokens MUST NOT be emitted" (section 3.2.1). RFC 8785 sorts because a JSON object
  is an unordered set of pairs and a scheme with no schema has no other order two writers agree on; it records
  the cost itself, that lexicographic ordering "adds fuzziness to the data from a human (developer or technical
  support) perspective" and that the single line it produces "may be less than ideal for debugging and
  logging" (Appendix C).
- **Keep the order the schema already fixes, and keep the layout readable.** This is the line Canonical XML
  1.1 takes: element children are emitted "in document order" (section 2.3) and only the genuinely unordered
  constructs are sorted - namespace nodes "sorted lexicographically by local name", attributes "sorted
  lexicographically with namespace URI as the primary key and local name as the secondary key" (section 2.4),
  with the comparison "based on the UCS codepoint values". Its stated goal is the same as ours: "to establish a
  method for determining whether two documents are identical".
- **Numbers as quoted strings.** RFC 8785 Appendix D says "numbers that do not have a natural place in the
  current JSON ecosystem MUST be wrapped using the JSON string type", and Protocol Buffers' JSON mapping does
  exactly that for 64-bit integers: `int64`, `fixed64` and `uint64` map to "a decimal string", because
  "ProtoJSON serializers emit int64s as strings to ensure no precision loss will occur".

**Sources:** RFC 8785, https://www.rfc-editor.org/rfc/rfc8785.html (sections 3.1, 3.2.1-3.2.4, Appendices B,
C, D). Canonical XML 1.1, https://www.w3.org/TR/xml-c14n11/ (Introduction, sections 2.1, 2.3, 2.4). Protobuf
JSON mapping, https://protobuf.dev/programming-guides/json/ (the scalar table, field presence, "Serializers
should not emit null values"). Protobuf text format spec,
https://protobuf.dev/reference/protobuf/textformat-spec/, which defines no canonical form at all -
implementations "emit neither a consistent nor canonical text format", so tools "must explicitly use" a
formatter; evidence that a format without a written rule set does not become canonical by itself.
`http://wiki.laptop.org/go/Canonical_JSON` answered 401 and nothing is cited from it.

**Chosen:** the second option, with numbers as bare JSON numbers in the engine's own grammar.

- **Field order is the def type's declared record order** (`DefTypeRegistry.RecordOf` then the source-generated
  `JsonTypeInfo.Properties`). Both the writer and the reader hold that record, so the declared order is an
  order they agree on without sorting, and unlike a sorted order it is the order a person reads a def in -
  the "fuzziness" RFC 8785 Appendix C admits to. It is also an order no content file decides, which is what
  `DefPrinter` already relies on. Defs come in the database's slot order, which is pack load order and then
  the def's own ID compared ordinally (`DefSlots`), and a list keeps the order its file wrote (RFC 8785 is
  explicit that "array element order MUST NOT be changed"). No dictionary, file system or thread order reaches
  the output: the writer walks a slot array it fills itself, and the one dictionary it builds
  (`CanonicalContent.ByPack`) is only ever looked up by key.
- **Layout stays readable**: two spaces a level, one value to a line, `\n`, UTF-8 without a byte order mark, a
  line end at the end of the file. Uniqueness here comes from the schema, so stripping whitespace would buy
  nothing and cost the diffs an agent and the owner read. This is a deliberate departure from RFC 8785
  section 3.2.1, and the doc says so rather than claiming compliance.
- **A whole number** is `long.ToString(CultureInfo.InvariantCulture)`: ASCII digits, a leading `-`, nothing
  else, over the full range of a `long`. **A `Fixed64`** is `Fixed64.ToString()` with trailing zeros and then
  a trailing point trimmed: `0`, `2`, `-0.5`, `0.0000000002` for the smallest step. Neither option above fits.
  RFC 8785 requires "JSON number data MUST be expressible as IEEE 754 double-precision values" (section 3.1)
  serialized the ECMAScript way (section 3.2.2.3), and says integers should stay within +-9007199254740991
  with extended precision "not taken into consideration" (Appendix B); a `Fixed64` is a Q32.32 fraction whose
  ten-decimal text no double reproduces, and a `long` count runs past that bound. Quoting them (RFC 8785
  Appendix D, ProtoJSON) would make every pack a modder writes by hand quote its numbers, which is a worse
  format for the thing the engine is for. The third route is safe here because the engine never parses a def
  number through a double: `Fixed64.ToString()` writes the ten decimal places that are the fewest giving each
  value its own text, and `NumberText` reads back exactly what it writes (work/m1-fixed-math/questions.md,
  A30), so trimming zeros a reader supplies anyway loses nothing.
- **Absent fields are left out**, nested records included, which is what the binder means by absent and what
  ProtoJSON says of presence ("Serializers should not emit null values"). An empty list is `[]`; the one
  `null` the form writes is an item of a list that holds nothing.
- **A reference** is the quoted `pack:name` of the def it points at, read back out of the writer's own slot
  array. A dense integer means nothing outside the run that assigned it (moddability rule), and
  `BoundDef.References` is empty for a reference a def inherited, so the slot array is the only complete
  source. **A rule** is its text (A4). **A nested record** is a nested object under the same rules.
- **File layout**: one folder per pack of the load in load order, named by the pack ID, each with `pack.json`
  and `defs/defs.json` (`[]` when the pack declared no defs). Paths are relative and always forward-slashed,
  so the bytes do not depend on where the folder is or which machine wrote it.

### Decision: Who lays out the canonical text? (T1, 2026-12-12)

**Options:** `Utf8JsonWriter` with `WriteIndented = true`, which the repo already uses to write JSON; or a
small writer of our own over a `StringBuilder`.

**Sources:** the experiment. The first writer was `Utf8JsonWriter`. A `Fixed64` has to be written with
`WriteRawValue`, the only way to hand that writer number text of our own, and `WriteRawValue` emits neither
the line end nor the indentation the writer gives every other token: the first received file held
`"rates": [0.25,0.75\n    ]` where every other list was one item to a line. No option on `JsonWriterOptions`
changes that. The alternative - converting a `Fixed64` to `decimal` and calling `WriteNumberValue` - is not
available either: `Fixed64` is Q32.32 with a step of 2^-32, so its ten-decimal text is a rounding that no
exact decimal conversion reproduces (`src/Economicon.Core/Fixed64.Display.cs`).

**Chosen:** `CanonicalText`, 140 lines over a `StringBuilder`, owning the indentation, the line ends, the
comma placement and the number text, and escaping strings with
`JavaScriptEncoder.UnsafeRelaxedJsonEscaping`. Beyond the bug above, the bytes these files hold are what the
content fingerprint is taken over, so the layout should be a rule this repo states and tests, not a framework
default that could differ between releases. It is a closed piece of work - the writer emits only the value
kinds `DefFieldKind` lists - so the build-or-adopt rule does not apply.

## 2026-12-12 — T2: every field kind written, a refusal for one with no form, and the `econ` verb

**What changed.** The canonical writer now has a test for every field kind the packs use, refuses a def type
it has no form for before writing a byte, and is reachable from the command line.

- `CanonicalContent.ReasonItCannotBeWritten` walks a def type's fields (through lists and nested records,
  stopping on a record already on the walk) and names the def type, the field path and the kind where one has
  no text in the form. `CanonicalContent.Of` runs it over every registered def type before it writes.
- `CanonicalContent.Packs` (new `CanonicalPack` value: pack ID and def count) says what each written folder
  holds, so a caller does not re-group the load to find out.
- `econ content write --out <folder> <pack>...` writes the load as packs and reports the folder and the packs
  under `written` in `--json`, or one line per pack as text. `ContentVerb.Write`, `ContentOptions.Out`,
  `ContentReport.Written`, `ContentWritten`/`PackWritten`, and `ContentCommand.Write.cs` beside
  `ContentCommand.cs` (the file-length guard; `ContentCommand.Ids.cs` is the precedent).

**Acceptance, criterion by criterion.**

1. Every field kind: whole, `Fixed64`, truth, text, reference, list, nested record in
   `CanonicalRoundTripTests.WriteTo_TheSampleBasePackLoadedAgain_HoldsEveryFieldValueItHeldBefore`; rules,
   modifiers and effects in `WriteTo_ADefOfEveryKindOfRuleLoadedAgain_HoldsEveryRuleItHeldBefore`, and the
   columns a file used dropping out of the form in
   `Of_TheSameRulesWrittenAtOtherLinesAndColumns_IsTheSameCanonicalForm`. Each compares the field values of a
   reload against the values the first load held, printed by `DefPrinter` rather than by the writer, so a
   lossy field shows up as a difference.
2. The refusal: `ReasonItCannotBeWritten_AFieldOfAKindTheWriterHasNoFormFor_NamesTheDefTypeTheFieldAndTheKind`
   and `..._AFieldOfANestedRecordTheWriterHasNoFormFor_NamesThePathOfThatField` assert the def type, the field
   path and the kind are in the message; `..._ADefTypeTheSamplePacksUse_IsNothing` asserts the sample packs
   pass it.
3. Absent optional fields, patch, replace, inherit and remove:
   `SampleDataModCanonicalFormTests.Of_ADefWhoseOptionalFieldsNoFileWrote_LeavesThoseFieldsOut`,
   `Of_ADefTheModPatched_WritesTheValueTheDatabaseHolds`,
   `Of_ADefThatInheritedAPatchedField_WritesTheValueTheDatabaseHolds`,
   `Of_ADefTheModReplaced_WritesItUnderTheModsOwnPack`, `Of_ADefTheModRemoved_IsAbsentFromEveryPack`.
4. The verb: `ContentWriteCommandTests`, seven tests over both outputs — the JSON shape and the files on
   disk, the written folders loading again with no faults, a def of the written packs holding the field values
   it was written from, the text form, `--out` missing (exit 2), no def types (exit 3), and a pack with a def
   of no known type (exit 1, nothing written).
5. The modded golden: `Of_TheSampleBasePackWithTheDataModAfterIt_IsTheTextOfTheGoldenFile` against
   `SampleDataMod.CanonicalForm.verified.txt`, with `Of_TheDataMod_WritesOnlyTheDefsItsOwnFilesDeclare`
   asserting the mod's folder holds exactly the two defs its own files declare.

**Evidence.** `scripts/check.ps1`: `GREEN in 40.6s` (build 18.6s, fast tests 19.4s, guard scan 2.6s). Commits
`279d0a6`, `510543f`, `a05af23`, `4cfac42`, each pushed at green.

**Looked at it.** Ran the built `econ.exe`: `content write` with no `--out` prints the new usage line and the
`--out` sentence and exits 2; `content write --out <tmp> samples/SampleBasePack/pack --json` exits 3 with
`econ content write: nothing to write, no def types reached this run.`, because the shipped `econ` registers no
def types — that is how every stage (b) verb already behaves (`defsChecked:false`), not something this task
added. The loaded case was read from the CLI tests' own console output:
`{"ok":true,...,"defsChecked":true,"written":{"folder":"...\\written","packs":[{"id":"sample","defs":8},{"id":"testmod","defs":1}]},"errors":{"total":0,...}}`,
and as text `2 packs written to ...\written` / `  sample 8 defs` / `  testmod 1 def` / `no faults`.

### Decision: where does a def type with no canonical form get refused? (T2, 2026-12-12)

**Options:** (a) throw from `WriteValue` when a value of an unsupported kind arrives, which needs the field
path threaded through every write so the message can name it — on the pack T7 benchmarks (8,500 defs of about
ten fields) that is roughly 85,000 short-lived strings per fingerprint, against a 50 ms budget, to build a
message for a case no pack can reach, since `DefTypeRegistry.Add` already refuses such a def type.
(b) walk each registered def type once in `Of`, before any text is built, and refuse there.

**Sources:** the experiment is the repo itself: `DefTypeRegistry.Add` already rejects a def type holding an
unsupported field, so `Unsupported` is unreachable through the public path and only the writer's own view of
what it can write is testable (through `InternalsVisibleTo`). The budget is goal.md's 50 ms median for the
patched `content-load` pack.

**Chosen:** (b). It costs per def *type*, not per field written, so it is outside the fingerprint's hot path;
it fails before a byte is written, so no half-written folder is left behind; and it keeps the writer's own
list of what it can write beside the registry's, so the two cannot drift apart unnoticed. `WriteValue` keeps a
`default` arm that throws without a path, for a kind added later that reaches it anyway.

### Decision: how is TestMod's def type covered? (T2, 2026-12-12)

**Options:** reference the TestMod project from `Economicon.Content.Tests` and write its def type into the
round-trip tests; or exercise it through the new CLI verb in `Economicon.Cli.Tests`, which already has it.

**Chosen:** the CLI. `WidgetDef`'s field kinds are a strict subset of `ThingDef`'s and `GroupDef`'s (whole,
`Fixed64`, truth, text, reference, list, nested record), all of which the round-trip tests already cover
through the sample base pack, so a new project reference into the content tests would buy nothing but a second
copy of the same kinds. `ContentWrite_ADefOfTheWrittenPacks_HoldsTheFieldValuesTheDefItWasWrittenFromHeld`
compares `econ content def --json` over the originals with the same over the written folders, which is the
round trip for that def type end to end.

**Notes for review, with reasons.**

- `src/Economicon.Content/PublicAPI.Unshipped.txt` changed: `CanonicalContent.Packs` and the new
  `CanonicalPack` value are the public API the CLI reads to say what it wrote.
- `tests/Economicon.Content.Tests/CanonicalContent.SampleBasePack.verified.txt` changed: T1's golden, recorded
  in that task; T2 did not touch it.
- `tests/Economicon.Content.Tests/SampleDataMod.CanonicalForm.verified.txt` added: the new golden for
  criterion 5, read line by line and hand-checked against what the mod patches, replaces, inherits and
  removes before it was promoted from `.received.txt`.

**Follow-ups noticed.**

- The sample data mod's canonical-form test and its golden are named after the pack because
  `SamplePackNamesTests` only lets a file whose own path carries a sample data pack's name mention it. The
  first drafts (`CanonicalModdedContentTests.cs`,
  `CanonicalContent.SampleBasePackWithTheDataMod.verified.txt`) failed that guardrail; renaming was the fix.
- `econ content write` is unreachable from the shipped `econ` until a host hands in def types, as every stage
  (b) verb is. If that matters for an agent inspecting content without a game, a verb that registers the
  engine's own def types would be its own goal.

## 2026-12-12 - T3: the round trip proved, def by def and field by field

**What changed.** `tests/Economicon.Content.Tests/RoundTrip.cs` (new) holds what a round trip is judged by:
`ReasonTheWrittenContentDiffers(content, written, defTypes)` returns the first difference between two loads in
words, or null when they match. It fills a `BoundDef` per slot from `load.Defs` and `DefDatabase.TryGetSlot`
(the same pattern `CanonicalContent.BySlot` uses, since the database has no by-slot accessor), compares the def
counts, then the def at each slot in slot order, then every field of each def read through `DefPrinter`. Seven
`[Category("Slow")]` tests use it:

- `CanonicalRoundTripTests`: the sample base pack written, altered and loaded again -
  `WriteTo_TheSampleBasePackLoadedAgain_HoldsEveryDefAtTheSameSlotWithTheSameFields` plus four tests that
  assert the exact message for an altered field value, a def taken out, a def ID changed and a field added or
  dropped. The alteration goes through a `Func<string, string>` over the written def file, so each test says
  only what it breaks.
- `SampleDataModCanonicalFormTests`: `WriteTo_TheModdedFormLoadedAgain_HoldsEveryDefAtTheSameSlotWithTheSameFields`
  and `..._HoldsWhatTheModAddedReplacedPatchedAndRemoved`, which names the mod's result on both sides at once
  (added `sample.mod:thing-added` count 2, replaced `sample:thing-swap` count 5, patched `sample:thing-001`
  count 9, the patched parent's rate 3.5 inherited by `sample:thing-heir`, removed `sample:thing-spare` absent).
- `ContentWriteCommandTests`: `ContentWrite_TheFoldersItWrote_HoldEveryDefAtTheSameSlotWithTheSameFields`, over
  the base pack and the data-only `testmod` pack, comparing the load the command wrote from with the load of
  the folders it wrote.

**Why this is not what T1 and T2 already had.** The existing round trips compare `WrittenForm.FieldsOf`, which
orders defs by ID. A def written at another slot, a def lost or a def arriving twice passes that and fails
this, and the fingerprint is taken over the slots.

**Evidence.** `pwsh -NoProfile -File scripts/check.ps1` -> `GREEN in 49.1s` (`[ok] build 35.9s`,
`[ok] tests (fast) 11.6s`, `[ok] guard scan 1.6s`). Slow tier:
`dotnet test tests/Economicon.Content.Tests --filter "TestCategory=Slow"` -> 26 passed, 41 s;
`dotnet test tests/Economicon.Cli.Tests --filter "TestCategory=Slow&FullyQualifiedName~ContentWrite"` -> 1
passed. The red step was real: a stub returning `"they differ."` failed the three message tests with the
expected text and passed the rest, which also proved all three file alterations still load without faults.
The `rate` assertion first failed as `3.5` against the printer's `3.5000000000` - a rate is an exact step, not
a float - and the expectation now names that form through a `Rate` constant.

**Decision: where the comparison lives.** Written up as A9 in questions.md: a test helper linked into
`tests/Economicon.Cli.Tests` with `<Compile Include="../Economicon.Content.Tests/RoundTrip.cs" Link=... />`,
the way `WhileTheCultureIs.cs` already is, rather than public API in `Economicon.Content` (T4 adds the real
comparison surface, the fingerprint) or `Economicon.Testing` (which would need a content reference). Linking
keeps the helper `internal` and the message one text.

**What was looked at.** `econ content ids samples/SampleBasePack/pack samples/SampleDataMod/pack` still prints
`not numbered, no def types reached this run`: the standalone CLI binary has no def types until the mod loader
exists (M6), which is why T3's criterion 3 is met in-process - the content verbs take a `DefTypeRegistry?`
through `Program.Run`, not a `ModuleCatalog`, so "TestMod in the module catalog" is TestMod's def type
registered through its own public `WidgetPack.Register` and no other code of the mod. The module list is part
of the fingerprint and belongs to T4/T5. The written modded form itself was read in
`tests/Economicon.Content.Tests/SampleDataMod.CanonicalForm.verified.txt`: `sample:thing-001` count 9,
`sample:thing-heir` rate 3.5, `sample.mod:thing-added` count 2, `sample:thing-swap` count 5, no `thing-spare`.

**Notes for review.** T3 added none; the three standing notes are T2's and keep their reasons there.

**Follow-ups.**
- The seven new slow tests run in milliseconds each (the Content.Tests slow tier's 41 s is the pre-existing
  tests in it). They carry `[Category("Slow")]` because T3's criterion 5 asks for it; they could move to the
  fast tier if the round trip is ever wanted between TDD steps.
- `Economicon.Sim.Tests.PublicationAllocationTests.Advance_WithPublicationsSubscribedAndAReaderOnAnotherThread_AllocatesNothingOnTheSimThread`
  failed once on a busy PC (`reader.Takes` was 0: the reader thread never got scheduled) and passed on its own
  and in the next full fast run. It is nothing this goal touches; the test waits on another thread making
  progress, which is not something an idle-PC assumption should decide.

## 2026-12-12 - T4: the content fingerprint

**What changed.** `ContentFingerprint` in `Economicon.Sim` turns a loaded content set into three comparable
parts and one 64-bit value: `Packs` (`FingerprintedPack(string Id, PackVersion Version)` in load order),
`Modules` (`FingerprintedModule(NamespacedId Id, ModuleVersion Version)` sorted by id) and `ContentHash` (the
canonical form of every def, hashed). `Of(ContentLoad, PackSet, DefTypeRegistry, IReadOnlyList<Module...>)`
builds it; `Value` is the one number that stands for the whole; `ToString()` prints `0x` and 16 uppercase hex
digits; `ReasonItDiffersFrom(other)` returns null when two are equal and otherwise names the first part that
differs, with what each side holds.

- `src/Economicon.Sim/ContentFingerprint.cs`, `FingerprintedPack.cs`, `FingerprintedModule.cs` (new).
- `tests/Economicon.Cli.Tests/ContentFingerprintTests.cs` (12 fast tests: the parts, what changes the value,
  what does not, the three difference messages), `ContentFingerprintRoundTripTests.cs` (2 fast),
  `SampleDataModFingerprintTests.cs` (2 fast), `ContentFingerprintScaleTests.cs` (1 slow, the timing).
- `src/Economicon.Content/CanonicalFields.cs`, `CanonicalField.cs` (new) and `CanonicalContent.cs`: the writer
  works a def type's fields out once per write instead of once per def. Behavior is unchanged; see the
  decision record below for why and the numbers.
- `tests/Economicon.Content.Tests/CanonicalContentTests.cs`: one test that a text value far longer than any
  other still writes the same escapes as a short one, found while measuring the writer.
- `tests/Economicon.Cli.Tests/PackFolder.cs`: `Manifest` takes an optional `version` so a test can make two
  packs that differ only in version. Existing callers are untouched.

**How the three parts combine (criterion 1).** The fingerprint is built in `Economicon.Sim`, which already
holds `StateHash` and the module versions; `Economicon.Content` sits below it and gains no reference and no
package. The value is `StateHash` over a small canonical text: one `pack <id> <version>` line per pack in load
order, one `module <id> <version>` line per module sorted by id, then `content 0x<HASH:X16>`. The content hash
is itself a little-endian fold of the per-file `(path, text)` hashes of `CanonicalContent.Of`, so a def moving
between files changes it. Packs stay in load order because load order is what decides patch results; modules
are sorted because a host may register them in any order and that order changes nothing in the sim. There is
no form-version stamp in the text: the canonical form is pinned by golden files, and a change to it is meant to
change every fingerprint.

What "affects the sim" leaves out: nothing. Every field of every def type is written and hashed - the rule is
default-to-include, because a field a def type declares is a field some system can read, and a fingerprint
that quietly skipped one would call two different content sets the same. Rule values, errors and the ID
numbering are not in it: they are derived from the defs the hash already covers.

Rejected shapes: taking a prebuilt `CanonicalContent` (a caller could pass one built from other content);
`IReadOnlyList<IModule>` (the sim's module type is not what a host holds at load); adding `Version` to
`CanonicalPack` (the canonical form is the def form, not the pack list); a `record struct` for the fingerprint
itself - record equality over `ImmutableArray` compares array references, so two equal fingerprints would
have compared unequal. It is a `sealed class` with equality through `Value`.

### Decision: how to close the gap between the fingerprint's 66 ms and its 50 ms budget (T4, 2026-12-12)

**Options:** (a) leave it and park the budget - the measurement is the honest number, and nothing in the frame
waits on it; (b) cut allocation in the writer - 12.4 MB of text through a `StringBuilder` looked like GC
pressure; (c) encode escapes into a stack buffer instead of the allocating `JavaScriptEncoder.Encode(string)`;
(d) work each def type's fields out once per write instead of per def, so `JsonSerializerOptions.GetTypeInfo`
and `DefFieldType.Of` run once per type rather than 1.5 million times; (e) rewrite the writer to UTF-8 bytes
in pooled buffers, or generate per-def-type writers.

**Sources:** a scratch timing harness run in Release on the owner's PC over the patched `content-load` fixture
(24,500 defs, 8,500 mod changes, 12.4 MB of canonical text), measuring each stage separately:
- the split: `form median 64.3 ms, encode 2.1 ms, hash 0.3 ms` - the hash and the UTF-8 encoding are noise;
  the canonical form is the whole cost.
- allocation and a floor: `form median 67.8 ms, allocated 67 MB, gen0 1, builder floor 7.4 ms`. One gen0
  collection for 67 MB, so (b) was wrong: allocation is not the cost. Appending the same 12.4 M characters to a
  `StringBuilder` and nothing else takes 7.4 ms, so about 60 ms is the per-value walk - boxed reflection
  getters, `GetTypeInfo` and `DefFieldType.Of`.
- (c) measured worse, twice: fingerprint 69.9 ms against a 66.6 ms baseline, form 59.5 ms where the reverted
  code gave 56.3 ms. `JavaScriptEncoder.Encode(string)` returns the same string when nothing needs escaping,
  which is almost every value here; the span overload always copies. Reverted with `git checkout --`.
- (d) measured better: form 67.8 -> 56.3 ms (17%), fingerprint median 66.6 -> 59.7 ms, with the same output
  (the golden files and all 1225 Content tests unchanged).

**Chosen:** (d), committed as `perf: work out a def type's fields once per write`, and (a) for the rest. (e) is
a different writer - the remaining cost is per-value reflection and appends, not allocation - and it would
touch the form that T1 to T3 pinned with golden files, so it is not T4's work. goal.md says a budget miss is
parked with the numbers and that loosening any budget is the owner's, so the 59.7 ms against 50 ms is Q11.

**Evidence.** `pwsh -NoProfile -File scripts/check.ps1` -> `GREEN in 42.4s` (`[ok] build 28.4s`,
`[ok] tests (fast) 12.2s`, `[ok] guard scan 1.8s`). Fast tests: `ContentFingerprintTests` 12 passed in 227 ms,
`ContentFingerprintRoundTripTests` 2 passed in 151 ms, `SampleDataModFingerprintTests` 2 passed in 159 ms,
`Of_ATextValueFarLongerThanAnyOther_WritesTheSameEscapesAsAShortOne` 1 passed in 90 ms. After the writer
change: `dotnet test tests/Economicon.Content.Tests` -> 1225 passed, 40 s; its slow tier 26 passed, 40 s;
`tests/Economicon.Cli.Tests --filter "TestCategory=Slow&FullyQualifiedName~Content"` -> 44 passed, 36 s.

Criterion by criterion: the three parts and the single value are `ContentFingerprintTests`
(`Of_TwoPacks_ListsThemInLoadOrder`, `Of_TheSamePackAtAnotherVersion_ChangesThePackListAndTheValue`,
`Of_AModuleListInAnotherOrder_IsTheSame`, `Of_ADefsFieldChanged_ChangesTheContentHashAndTheValue`,
`Of_TheSameContentTwice_IsTheSame`). The difference message is `ReasonItDiffersFrom_...` for packs, modules and
the content hash. The round trip of all three T3 cases keeping the value is
`ContentFingerprint_TheSampleBasePackWrittenBackOutAndLoadedAgain_IsTheSame`,
`ContentFingerprint_AModsDefTypeWrittenBackOutAndLoadedAgain_IsTheSame` and
`ContentFingerprint_TheBasePackUnderTheDataModWrittenBackOutAndLoadedAgain_IsTheSame`.

**Timing, criterion 5.** `ContentFingerprintScaleTests.Of_ThePatchedContentLoad_FingerprintsItAndReportsWhatItTook`,
Release, owner's PC (the agent job, below normal priority, cores shared with whatever else runs), the patched
`content-load` fixture, content loaded once outside the timed region, 5 warm-ups and 11 measured passes:
**median 59.7 ms, fastest 57.9 ms, slowest 64.8 ms, against the provisional 50 ms budget** - 19% over. The test
asserts nothing about time (only that the value is not zero), so no gate turns red on a busy PC; the budget is
held by T7's bench scenario, which is why T7 is now blocked on Q11.

**What was looked at.** `econ content validate samples/SampleBasePack/pack samples/SampleDataMod/pack --json`
prints the pack-list part's own inputs: `"packs":{"total":2,"shown":[{"id":"sample","version":"1.0.0",
"reason":"id-tie-break"...},{"id":"sample.mod","version":"1.0.0","dependencies":[{"id":"sample"...}],
"reason":"follows-dependency","follows":"sample"...}]}` - ids and versions in load order, with why each sits
where it does. `econ content write --out tmp/t4-look ... --json` exits 1 with `nothing to write, no def types
reached this run`: the standalone CLI still has no def-type registry until the mod loader (M6), the same limit
T3 recorded, so the content-hash part is only visible in-process today. The values themselves, printed by the
round-trip tests: the base pack alone `0x86914C4C0B23BFFA`, base plus the data mod `0xD49F64CFF48933F2`, base
plus TestMod `0xE8B95FF09C8747A0`, each identical before and after the writer's round trip.

**Notes for review.** `src/Economicon.Sim/PublicAPI.Unshipped.txt : changed` - the new public fingerprint value
and its two part types, which criterion 2 asks for as public API. The other three notes are T2's and keep their
reasons there.

**Follow-ups.**
- The content-hash part cannot be printed from the command line until def types reach the CLI. T5 prints what
  it can and says `defsChecked:false` for the rest; the full fingerprint from a terminal waits on M6.
- A byte-level writer (UTF-8 into pooled buffers, or generated per-def-type writers, or hashing while writing
  instead of materialising 12.4 MB of text) is where the next 20 ms would come from, if Q11 says the budget
  must hold. It changes `Economicon.Content` only, not the form.
- `CanonicalFields` caches per `JsonSerializerOptions` instance, which is one per write. Caching across writes
  would save the first def of each type and would be static mutable state, which the determinism rule bans.

## 2026-12-12 - T5: the fingerprint and its parts in `econ content validate`

**What changed.** `econ content validate` now prints what a run on the content it checked would be made with.
The text output gains one line after the `defs:` line, `fingerprint: 0x849A3A32D2F59731`, and `--json` gains a
`fingerprint` object with the three parts. The JSON field names (goal.md, *Agents decide*):

| Field | What it holds |
|-------|---------------|
| `fingerprint.value` | the whole fingerprint, `0x` and sixteen hex digits, the form a save carries |
| `fingerprint.packs[].id`, `.version` | the pack part: every pack of the load in load order, with its version |
| `fingerprint.modules[].id`, `.version` | the module part: the host's modules, sorted by ID by the engine |
| `fingerprint.contentHash` | the content part: the hash over the canonical form, same `0x` form as the value |

The object is left out of the JSON entirely, and the text line says why, where no fingerprint can be taken:
`fingerprint: not taken, the content has faults` (content the loader refused has no canonical form to hash,
and a number over it would claim two runs agree on content neither can run) and `fingerprint: not taken, no
def types reached this run`. Only `content validate` prints the line; the other content verbs report on files,
defs or rules and have no pack list in their output.

New code: `ContentCommand.Fingerprint.cs` (the fingerprint part of the verb, split off because
`ContentCommand.cs` reached the guard's 400-line limit), `ContentFingerprinted` and `VersionedId` (the report
shape), `ModuleCatalog.IdsWithVersions` (the module part, straight off the catalog the host handed in).
`ContentCommand.Run` and the public `Program.Run(string[], TextWriter, TextWriter, DefTypeRegistry?,
ModuleCatalog?)` take the modules; the `econ` binary passes `ModuleCatalog.OfTheEngine` as it already did.

**Evidence.** `pwsh -NoProfile -File scripts/check.ps1` -> `GREEN in 32.4s` (`[ok] build`, `[ok] tests (fast)`,
`[ok] guard scan`). `dotnet test tests/Economicon.Cli.Tests --filter "FullyQualifiedName~ContentValidate"` ->
145 passed.

Criterion by criterion. The text line and the `--json` parts: `ContentValidateFingerprintTests.ContentValidate_
TheSampleBasePack_PrintsTheFingerprintAndItsThreeParts` and the four golden tests. The module part off the
host's catalog: `ContentValidate_AHostWhoseCatalogCarriesAMod_ListsTheModsModuleWithItsVersion` (a catalog
carrying the mod's module prints `testmod:mod 2.1.0`). No second computation in the CLI:
`ContentValidate_TheSampleBasePack_PrintsTheValueTheEnginesOwnApiTakes` compares the printed value with
`ContentFingerprint.Of` over the same sources through the public API alone. Same sources twice and the same
packs copied elsewhere on disk: `ContentValidate_TheSameSourcesTwice_PrintsTheSameFingerprint` and
`ContentValidate_ThePackFoldersCopiedElsewhereOnDisk_PrintsTheSameFingerprint`. The goldens, with exit 0
asserted in each: `ContentValidate.SampleBasePack.verified.txt`, `ContentValidate.SampleBasePack.Json.verified.txt`,
`SampleDataMod.Validate.verified.txt`, `SampleDataMod.ValidateJson.verified.txt`. Base pack alone
`0x849A3A32D2F59731` (content hash `0x43C23AD49DC8F580`), with the data mod after it `0xAA82A24F82893B50`
(content hash `0xB8F66C9D7D9AB952`): the extra pack shows in the pack part and in both numbers.

**A defect my own diff found.** The first version of the text line read its reason off `DefsChecked`, which is
false both when no def types reached the run and when the pack set itself was refused before the def stage
(`ContentLoad.Of` returns `defsChecked: false` for `!packs.Ok`). A modder validating a pack whose dependency is
missing would have been told the def types were the problem. `ContentValidate_APackSetTheLoaderRefused_
SaysTheFaultsAreWhyNoFingerprintWasTaken` now fails on that wording, and the line reads its reason off `Ok`.

**Decision: a def type the canonical writer has no form for is not caught here.** `CanonicalContent.Of` throws
`NotSupportedException` for such a type. Options: catch it in the verb and report an engine error, or let it
go. No registry the CLI can be handed holds such a type - `DefTypeRegistry.Add` refuses one, and the tests for
the refusal reach it only through `ReadWith(UnbindableDefs.Default)` (tests/Economicon.Content.Tests/
CanonicalContentTests.cs:195-245) - and `econ content write` already lets the same exception go
(`ReasonItCouldNotWrite` catches only `IOException` and `UnauthorizedAccessException`). Chosen: let it go, so
the two verbs behave the same and no fixture exists only to be caught. To change it later: one `catch` in
`ContentCommand.Fingerprint.cs` and the same in the write path, with a test pack carrying such a type.

**Decision: the goldens run on one fixed module, not the engine's catalog.** Recording the engine's own
synthetic modules would make all four goldens change whenever any goal adds or versions an engine module, and
a golden change needs the owner. `ContentChecked` hands in a catalog of one mod module instead, so the goldens
move only when the sample packs' content, the fingerprint itself or the report shape moves. The module part
off the real catalog is covered by the test above.

**Notes for review.** Four new golden files - `tests/Economicon.Cli.Tests/ContentValidate.SampleBasePack.verified.txt`,
`ContentValidate.SampleBasePack.Json.verified.txt`, `SampleDataMod.Validate.verified.txt` and
`SampleDataMod.ValidateJson.verified.txt`: criterion 3 asks for the verb's output recorded for both sample pack
sets in both forms, and each was read by hand before it was committed. The other notes are T2's and T4's and
keep their reasons there. No public API file changed: the report types are internal and `Program.Run` gained an
optional parameter on an existing overload.

**What was looked at.** `dotnet run --project src/Economicon.Cli -- content validate samples/SampleBasePack/pack`
and the same with `samples/SampleDataMod/pack` added, in text and `--json`: both exit 0, both list the packs in
load order, and both print `fingerprint: not taken, no def types reached this run`, because the standalone
binary still has no def-type registry (the same M6 limit T3 and T4 recorded). The fingerprint itself was looked
at through the verb in the test runs, whose output each test writes to the test log: `econ content validate
<base pack> --json -> 0` with `"fingerprint":{"value":"0x849A3A32D2F59731","packs":[{"id":"sample","version":
"1.0.0"}],"modules":[{"id":"testmod:mod","version":"2.1.0"}],"contentHash":"0x43C23AD49DC8F580"}`, and the text
run printing the `fingerprint: 0x849A3A32D2F59731` line between `defs:` and `no faults`.

**Follow-ups.**
- The fingerprint is only visible from a terminal once def types reach the CLI (M6's mod loader). A host that
  calls `Program.Run` with a registry - a game repo, or these tests - sees it today. Worth telling the owner in
  the goal summary, since running the verb himself shows the `not taken` line.
- `econ content write` does not surface `NotSupportedException` either (decision above); if the writer ever
  gains a reachable unwritable type, both verbs want the same catch.

## 2026-12-12 - T6: four machines write the content fingerprint, and CI fails unless they agree

**What changed.** A second hash trail and the CI jobs that compare it.

- `src/Economicon.Cli/ContentTrail.cs` (new): the trail `content`, two sections, one line each -
  `content:one-pack` over `ContentReadLoad` (20,000 defs) and `content:pack-and-mod` over `PatchedContentLoad`
  (24,500 defs after a mod pack's 8,500 changes). Each line carries `value=`, every `pack=`, every `module=`,
  `defs=` and `hash=`, so a line that covered no defs cannot pass silently and a mismatch says which part moved.
- `src/Economicon.Cli/HashTrailCommand.cs`: the verb took one trail name; it now looks the name up in a small
  table (`SectionsOf`) and a word that is no trail still exits 2 with the usage text, which now lists both.
  A mod's sections follow whichever trail was asked for.
- `src/Economicon.Cli/Verbs.cs`: the verb's description says what each trail writes - the documented command
  criterion 5 asks for (`econ hash-trail content --out <file>`).
- `.github/workflows/ci.yml`: a `FINGERPRINT_TRAIL: content` env value, two steps in each of the three OS
  `check` jobs and the `native-aot` job (write the file from the build that job already made, upload it as
  `fingerprint-<trail>` with `if-no-files-found: error`), and two steps on the existing `compare-trails` job
  (download `fingerprint-*` merged into one folder, run `.github/compare-trails.ps1 -Expected 4 -Reference
  "fingerprint-linux-x64.txt"`). Both new comparing steps carry `if: ${{ !cancelled() }}`, as the trail
  comparison does, so a failure in one comparison cannot hide the other.

**Evidence.** `GREEN in 45.9s` (build 31.3s, tests (fast) 12.3s, guard scan 2.3s) with the code change in, and
`GREEN in 48.6s` at the commit before it. Tests, all `[Category("Slow")]` in `tests/Economicon.Cli.Tests/
ContentTrailTests.cs` (3 passed, 13 s): `HashTrailContent_WritesOneLinePerLoad_WithTheNumberAndThePartsItIsMadeOf`
(two lines, each matched whole by a regex over the parts, including `defs=20000` and `defs=24500`),
`HashTrailContent_WithAModOverThePack_WritesAnotherNumberAndAnotherContentHash` (both `value=` and `hash=`
differ between the lines) and `HashTrailContent_RunTwiceInOneProcess_WritesTheSameBytes` (same bytes, no
carriage return, ends in one line feed). `HashTrail_WithArgumentsItDoesNotKnow_ExitsTwo_AndSaysWhatItTakes`
gained the case `hash-trail content` with no `--out`.

**Criterion 3, run by hand** (a scratch folder under `tmp/`, filled with copies of the real file, deleted after):

```
pwsh -NoProfile -File .github/compare-trails.ps1 -Folder tmp/m3-fingerprint-t6/three -Expected 4 -Reference "fingerprint-linux-x64.txt"
  -> exit 1, "Expected 4 trail files, 3 arrived: fingerprint-linux-x64.txt, fingerprint-macos-arm64.txt, fingerprint-windows-x64.txt"
pwsh -NoProfile -File .github/compare-trails.ps1 -Folder tmp/m3-fingerprint-t6/empty -Expected 4 -Reference "fingerprint-linux-x64.txt"
  -> exit 1, "fingerprint-linux-x64-aot.txt is empty. An empty trail would make the comparison say nothing."
pwsh -NoProfile -File .github/compare-trails.ps1 -Folder tmp/m3-fingerprint-t6/four  -Expected 4 -Reference "fingerprint-linux-x64.txt"
  -> exit 0, "All 4 trails are the same bytes."
```

The third command is not asked for; it is there because two failures prove nothing on their own.

**Decision: which content does CI fingerprint on four machines?** The full record is `questions.md, A12`: the
standalone binary has no def-type registry until M6, so the sample base pack's content hash cannot be taken by
`econ` at all. The trail fingerprints the CLI's own fixed-seed fixtures instead - 20,000 and 24,500 defs
against the samples' 4 and 6 - which keeps the criterion's shape (two lines, two subjects, one documented
command) and compares more content, not less. Sources: `src/Economicon.Cli/Program.cs` (no registry passed),
`samples/SampleBasePack` (the sample def types, outside the CLI's references), `tests/Economicon.Cli.Tests/
ContentReadPack.cs` (the seed and the shapes), and this session's own run of the verb on the owner's PC below.

**Decision: one more job, or two steps on the one that exists?** `compare-trails` already downloads artifacts
and runs the script with `-Expected 4` and a named reference; a second job would copy its `needs`, its
`if: ${{ !cancelled() }}` and its checkout for the same script over a second folder. Two steps on the existing
job keep one place that knows how four machines are compared. Chosen: two steps. To change it later: lift the
two steps into a job of their own; nothing else moves.

**Note for review.** `.github/workflows/ci.yml : changed (CI)` - criterion 2 asks CI to compare the
fingerprints, which cannot be done without a workflow change. No existing step was removed, reordered or
allowed to fail; the four edits only add steps and one env value, and `CiWorkflowTests` (no `continue-on-error`,
no `--record`) still passes. The other eight notes are T2's, T4's and T5's and keep their reasons there.

**What was looked at.** `dotnet run --project src/Economicon.Cli -- hash-trail content --out <file>` on the
owner's PC (Windows, x64, JIT) wrote 534 bytes:

```
content:one-pack value=0x5E4364E72763589F pack=contentread/1.0.0 module=diag:load/1.0.0 ... defs=20000 hash=0x78AC7B88762F10D7
content:pack-and-mod value=0xFCF208590DA009AB pack=contentread/1.0.0 pack=contentreadmod/1.0.0 ... defs=24500 hash=0x1F888461475935BF
```

(five `module=` pieces on each line: `diag:load`, `engine:autosave-load`, `engine:core-load`,
`engine:schedule-load`, `engine:turn-order`, all `1.0.0`.) `--json` reports the same run as
`{"trail":"content","sections":[{"section":"content:one-pack","lines":1,...},{"section":"content:pack-and-mod",
"lines":1,...}]}`. Those are the two lines CI's windows-x64 file must hold, so the comparison can be checked
against this machine by hand.

**Follow-ups.**
- Swap the two fixtures for the sample pack sets once M6's mod loader gives `econ` a def-type registry (A12).
- The first CI run with these steps is the only place the four files have been compared for real; the run on
  this branch is the evidence, and `finish-goal` reads it.

## 2026-12-12 - T7: the fingerprint bench scenario, its baseline and the goal's gates

**What changed.** `src/Economicon.Cli/ContentFingerprintLoad.cs` (new) builds the patched `content-load` content
once - the same two packs `PatchedContentLoad` writes, 24,500 defs - and a tick takes one fingerprint of it with
`ContentFingerprint.Of`. `src/Economicon.Cli/EngineSuite.ContentFingerprint.cs` (new) registers the scenario
`engine:content-fingerprint` on the tick thread with 5 warm-up and 11 measured ticks; `EngineSuite.cs` lists it
after `engine:patched-content-load` and disposes it. The packs are written, opened and loaded in the untimed
start, so the measured time is the fingerprint and nothing else.

**Criterion 1: the scenario and its JSON.** `econ bench engine --json` reports it as one entry of `scenarios`
with `scenario`, `passes`, `medianNanoseconds`, `percentile99Nanoseconds`, `maximumNanoseconds`, `hitches`,
`allocatedBytes`, `baseline`, `failures`, `againstTheBaseline`, `produced` and `counts`; the scenario's own
counts are `counts.defsFingerprinted`, `counts.modulesFingerprinted` and `counts.packsFingerprinted`.

**Criterion 2: the budget and the baseline on the owner's PC.** Release, five `econ bench engine --record`
passes (AMD Ryzen 9 9950X3D, x64, Windows, 16 logical processors, the owner's games running as usual).
Medians 59.34, 60.33, 57.89, 56.94, 54.48 ms; 99th percentiles 67.7, 70.9, 80.8, 82.6, 90.3 ms; 0 hitches;
947.4 MB allocated per 16-tick pass. The fifth pass wrote the baseline from the five runs: median 57,890,600 ns,
99th percentile 80,820,300 ns, maximum 80,820,300 ns. A verifying pass with no `--record` then came in
`ok engine:content-fingerprint: median 64627500 ns, 99th percentile 123150800 ns, maximum 123150800 ns,
hitches 0, bytes 947428264` - 64.6 ms against the 70 ms median budget (owner, Q11/A11), verdict `ok`, exit 0
for the scenario. `git diff` on `benchmarks/baselines.jsonl` is one added line: 35 entries before, 36 after,
no existing baseline touched, and the transient recording file is gone.

**Decision: the 99th percentile and maximum for the budget.** The median the owner set is 70 ms; the tail
needed a number. `content-load` (400/900/900 ms) and `patched-content-load` (600/1350/1350 ms) both put the
tail at 2.25x the median, so this scenario does the same: 157.5 ms. Evidence from this session's runs: the
widest of the five recording passes was 90.3 ms (1.66x its own median) and the verifying pass 123.2 ms
(1.91x), both inside 2.25x, so the tail allows the spread a busy PC actually produces without allowing a
doubling. Sources: `src/Economicon.Cli/WholeContentLoad.cs` and `PatchedContentLoad.cs` budgets, and the
measurements above.

**Decision: the scenario may allocate.** `MayAllocate = true`. A fingerprint hashes the canonical form of all
24,500 resolved defs, which is materialised as text first - 59 MB per fingerprint, 947 MB per pass. A
fingerprint is taken at a save, a replay and a join, never inside a tick, so the no-allocation-per-tick rule
does not apply to it; the scenario sits with the other loading scenarios in
`Scenarios_OfTheEnginesSuite_OnlyTheLoadingOnesMayAllocate`.

**Criterion 4: nothing in the engine, a test helper or the base pack names the sample data mod or TestMod.**

```
git grep -n -i -E "SampleDataMod|sample-data-mod|sample data mod|TestMod" -- src quality samples
  -> no output, exit 1
```

That is clean after one edit: `samples/SampleBasePack/SampleBasePack.csproj` said its determinism tier matched
"a mod that brings def types (TestMod)"; the parenthetical is gone and the comment says the same thing without
naming a mod. Nothing else in `src`, `quality` or `samples` mentioned either name.

The same grep over the shared test helpers (every `tests/**/*.cs` that is not a `*Tests.cs` file) does hit:
`Economicon.Cli.Tests/ContentChecked.cs:6`, `CrateWatchModule.cs:5`, `DefTypeUnderTest.cs:6,50,51`,
`FloorWatcher.cs:3`, `ModWorld.cs:7,81`, `PackFolder.cs:11`, and
`Economicon.Platform.WindowAndInput.Tests/BindingPack.cs:43`, `RebindingPacks.cs:7`. Those are the fixtures the
same *Done when* item asks for - "tests run in-process with TestMod in the module catalog, through the public
API alone" - so they name the mod because they load it, through the public API, as any game would. The
coupling the criterion guards against is the engine or the base pack knowing a mod by name, and there is none.

**Tests.** `tests/Economicon.Cli.Tests/EngineSuiteTests.cs`:
`Scenarios_TheEnginesSuite_HoldContentFingerprintAtThePatchedContentAndItsBudget` (fast) pins the warm-up and
measured ticks, `MayAllocate` and the exact budget, so a change to any of them is a failure and not a surprise
in a nightly run. `Bench_TheEnginesSuite_RunsEveryTickOfContentFingerprint_AndReportsWhatItFingerprinted`
(`[Category("Slow")]`, 16 ticks) runs the verb and asserts the `ok` line, the 16 fingerprints, 24,500 defs, a
non-zero fingerprint value, the `produced` line and `counted defsFingerprinted 24500` /
`counted packsFingerprinted 2`, so a scenario that silently fingerprints nothing cannot pass. The existing
whole-suite tests (`...OnlyTheLoadingOnesMayAllocate`, the scenario-name list, `...RunsEveryTickOfDiagLoad...`)
gained the new name.

**Note for review.** `tests/Economicon.Cli.Tests/EngineSuiteTests.cs : Scenarios_TheOthers_CountNothing` -
the task adds a scenario that reports counts, so the new name moves into that test's "these count" list; the
test still asserts every other scenario counts nothing. `benchmarks/baselines.jsonl : changed (open)` -
criterion 2 asks for the first baseline for this PC to be committed; one line added, none re-recorded.

**Observed, not this task's doing: four scenarios of the engine suite fail on this PC.** A plain
`econ bench engine` in Release reports `31 scenarios: 27 passed, 4 failed` and exits 1. The failures are
`engine:diag-load` (30 hitches), `engine:fixed-math` (5 hitches) and `engine:schedule-load` (1 hitch), which
is the owner's PC under its usual load, and

```
FAILED  engine:publish-load: median 1026000 ns, 99th percentile 1166500 ns, maximum 2137000 ns, hitches 0, bytes 0
        engine:publish-load: its median adds 672300 ns over engine:publish-load-no-view's median of 353700 ns,
          more than the 500000 ns that it may add.
        engine:publish-load: the median of 1026000 ns is +63.7 % against its baseline of 626700 ns, more than
          the 10 % tolerance.
```

which repeated across every pass and looks real rather than noise. `publish-load` came with
`7d105cf` ("let a mod publish its own store and read it from its own view") on `main`, before this branch, and
nothing in this task touches publishing or views. Recorded as a follow-up for the owner to aim a goal at; it
is not weakened or re-recorded here.

**Criterion 3: the scenario joins the nightly benchmark job.** No workflow change was needed -
`.github/workflows/nightly.yml` runs the whole `engine` suite - so the evidence is the nightly job's own
command, run here in Release:

```
pwsh -NoProfile -File .github/comparison-commit.ps1 -Repository . -Branch origin/main -HoursOld 24 -Head <HEAD>
  -> 7d105cf36378e1c59c1d9b4f23134c63520ebb74
dotnet src/Economicon.Cli/bin/Release/net10.0/econ.dll bench engine --against 7d105cf... --json
  -> exit 1, 25,847 bytes of JSON, nothing on standard error
```

The report holds `engine:content-fingerprint` as a `notCompared` entry with `"measuredBy": "Head"`,
`"runs": 12`, `"allocationFailures": []`, `"passes": true`. That is the shape the comparison gives a scenario
only one of the two builds has (`ComparisonReport.NotComparable`, `ScenarioNotCompared.OfThisBuild`): the base
commit is a day-old `main` and has no such scenario, exactly as it has no `content-load`,
`patched-content-load`, `autosave-load`, `defs-lookup` or `publish-load`. From the next nightly run on, when
the base commit carries it too, it will be compared like any other scenario.

**Observed in that run: `engine:content-read` is the one compared failure.** Median pair ratio 1.206
(interval 1.153 to 1.647 over 12 pairs, 5 % tolerance), base median 254.6 ms against head 307.1 ms, which is
what made the comparison exit 1. Nothing in this task touches content reading; what sits between that base
commit and this branch is the `main` merge that brought the defs database, inheritance and patching,
snapshots, publication and platform input. On this PC, with two other agent sessions and a third worktree's
test suite running, the plain run has `content-read` inside its 300 ms budget (median 283.9 ms, verdict `ok`)
and +33.8 % against a baseline recorded on a quieter machine. A verdict on it belongs to the nightly job on a
quiet runner, so it is a follow-up for the owner and not touched here.

**Criterion 5: both gates.** `pwsh -NoProfile -File scripts/check.ps1 -Full` here:
`GREEN in 910.1s` (build 43.0s, tests (all) 864.3s, guard scan 2.8s), with the nine notes for review that T2,
T4, T5 and T6 already have reasons for plus this task's two above.

And the same gate in the game repo beside this one, built against this worktree (the engine path needs its
trailing slash; without it the game repo's build import fails restore with `MSB4181`):

```
cd ../tradegame-game
EngineRoot="C:/Users/Trenton/source/repos/economicon--m3-fingerprint/" pwsh -NoProfile -File scripts/check.ps1 -Full
  -> exit 0
     [ok  ] build             4.3s
     [ok  ] tests (all)       5.1s
     [ok  ] guard scan        0.4s
     GREEN in 9.8s

git -C ../tradegame-game status --porcelain
  -> (no output)
```

That repo is on `main` and no file in it changed, before or after. That it really compiled against this
worktree and not its default sibling checkout shows in what the build left behind:
`git grep -rl "economicon--m3-fingerprint"` over the game repo's build output hits
`src/Game/obj/project.assets.json`, `src/Game/obj/Game.csproj.nuget.dgspec.json`, the two assembly-reference
caches and the same three files under `tests/Game.Tests/obj/`.

**Follow-ups for the owner.** Neither is this task's doing and neither is touched here: the four engine-suite
scenarios that fail a plain Release run on this PC (the publication one looks like a real regression, the
other three are hitch counts on a loaded machine), and the content-reading scenario's 20.6 % pair ratio
against the day-old base commit, which wants a verdict from the nightly job on a quiet runner.

## T9 finding 1 (orchestrator, 2026-12-17): unordered collections refused

- `DefFieldType.Of` now classes a collection as a list only when its order is its written order (1-D arrays, `List<T>`, `IList<T>`, `IReadOnlyList<T>`, `IReadOnlyCollection<T>`, `IEnumerable<T>`, which the binder builds as `List<T>`). Sets, dictionaries and other collections are refused at registration with a message asking for an ordered list. Chosen over sorting when written: refusing is simpler and keeps written order meaningful. Written by Codex (run fp-unordered), one test assertion fixed for analyzers, fast gate green. Findings 2 and 3 still open.

## T9 pre-review finding 2: text limit measured on decoded text (2026-12-17)
- The text limit counted the source characters as written, escapes included, while canonical writing escapes characters such as U+2028 as six characters. A value of 2,000 U+2028 characters loaded but its canonical form failed to reload with TextTooLong.
- Fix: the limit now counts the decoded value's UTF-8 bytes. A value with no backslash is counted from the source bytes as-is (no allocation); only an escaped value is decoded to count. The written form handed on is unchanged.
- Tests (TextValueLimitTests): canonical round trip of 2,000 U+2028; escaped source over the limit whose decoded text is within it loads; 4,097 two-byte characters, raw and escaped, are refused at 8,194 bytes. Three of the four fail on the old code. Fast check green.

## T9 pre-review finding 3: canonical defs split across files (2026-12-17)
- Canonical form wrote all of a pack's defs into one file, which could pass the 64 MiB per-file load limit and fail to reopen.
- Fix: defs are split at def boundaries, in order, into files of at most 16 MiB of UTF-8 (a def bigger than that goes alone). The threshold is a fixed constant, not the configurable load limit, so the canonical bytes and the fingerprint never depend on settings. One file keeps the name defs/defs.json (no golden changed); more are defs/defs-0001.json onward, zero-padded so the ordinal load order is the written order.
- Tests (CanonicalDefSplittingTests, small threshold through an internal overload): split output reloads with every def in order and the same fields; writing twice gives identical files; content exactly at the threshold keeps the single name. Content tests 1,242 green, fast check green. T9 done.

- Follow-up (Codex re-review 20261217-005423-fp-rereview, 2026-12-17): one def whose canonical text alone exceeds the 64 MiB default file limit (e.g. ~32 MiB of U+2028 text, which canonical escaping expands sixfold) is still written as one file that would not reload. Only a crafted pack reaches it; nothing in the repo does, so per the scope rule it is logged, not a task. A fix would refuse such a def with a clear content error when building the canonical form.

## 2026-12-17 orchestrator: merged main

Merged origin/main (world-content and others). Test registries now use ModuleDefTypes.Of with EngineDefsModule; goldens re-accepted for the new sample world defs (new fingerprints); sample def count 8 to 10; added engine:content-fingerprint to the suite registration list. Gate green. T8 unblocked.

## 2026-12-17 T8: a patched world setting moves the fingerprint

The sample data mod already patches the base pack's `engine:world-settings` def `sample:world` from
`chunkSize` 64 to 128. Three tests in `tests/Economicon.Cli.Tests/SampleDataModFingerprintTests.cs` (the one
file allowed to name the data mod) now pin what that patch does to the fingerprint, with TestMod's
`FloorModule` and `StockroomModule` in the module list so the comparison runs with modules present:

- `Of_TheModPatchingAWorldSettingToAnotherValue_ChangesTheValueAndNamesTheContentHash` — a copy of the mod
  whose only edit is `chunkSize` 128 -> 256 fingerprints differently, while `Packs` and `Modules` stay equal
  and `ReasonItDiffersFrom` names the content hash.
- `Of_TheDataModCopiedWordForWordToAnotherFolder_IsTheSameFingerprint` — the control: the same bytes in
  another folder give the same number, so the difference above can only be the patched setting, and where a
  pack lies on disk stays out of the number.
- `WriteTo_TheBasePackUnderTheDataModLoadedAgain_HoldsTheWorldSettingTheModPatchedIn` — the canonical write
  puts `chunkSize` 128 under the *base* pack (the owner of the def), and reloading the written folders reads
  it back as 128.

Existing `ContentFingerprint_TheBasePackUnderTheDataModWrittenBackOutAndLoadedAgain_IsTheSame` already covers
the round trip keeping the number; the new write test adds the resolved value it must carry.

Refactors in the same file: `Fingerprint` takes the module list, and `Opened` / `Loaded` / `FieldOf` /
`CopyOfTheMod` / `Fingerprinted` factor out the repeated open-load-assert.

Chose copying the mod's real files and rewriting the one patched number over removing the patch entry (the
def files carry comments, so editing them means a JSON-with-comments round trip) and over writing a synthetic
mod from scratch (it would drift from the shipped sample): the copy keeps the manifest and every other def
byte-for-byte, so nothing but the one number can move the fingerprint.

**Evidence.** Red step proven: with the copy rewriting `chunkSize` 128 to 128, the test failed with both
sides printing `0xE535E639EB337FA1 over sample, sample.mod`. Green: `dotnet test tests/Economicon.Cli.Tests
--filter "FullyQualifiedName~SampleDataModFingerprintTests"` -> Passed 5, Failed 0, 248 ms. Fast gate:
`check.ps1` GREEN in 45.4s (build 18.9s, tests (fast) 22.9s, guard scan 3.6s), the same 9 pre-existing notes
for review and no new ones.

**Looked at it through the CLI**, not only the tests (`econ content validate` and `econ content write`):

| pack set | value | content hash | chunkSize |
|---|---|---|---|
| base pack alone | `0x1C6B718E74CE60AF` | `0xBCC6A2DF4E02EC47` | 64, from `sample` |
| base pack + shipped mod | `0x8EFD20665B4C915A` | `0xE24A658FB5534095` | 128, from `sample.mod` |
| base pack + widened copy | `0x42E0E756FA91BF7D` | `0xB8EF66F9F5892870` | 256, from `sample.mod` |

`econ content write` of the shipped pair put `"chunkSize": 128` under `sample/defs/defs.json`, and validating
the written pair gave `0x8EFD20665B4C915A` again — the round trip keeps the number.

Naming check (acceptance 4): `git grep -ln "SampleDataMod\|sample\.mod\|TestMod" -- src quality samples` hits
only the mod's own `samples/SampleDataMod/pack/pack.json` and `defs/changes.json`. The only file changed is a
`*Tests.cs`, not a shared helper. Acceptance 1 was already satisfied by the main merge in `6155b726`.

No new notes for review, no follow-ups. Every task in the plan now passes; the goal is ready for
`finish-goal`.

## Adversary round 1 (finish-goal, 2026-12-17)

Reviewed commit `34a58f5e` on `goal/m3-fingerprint`. **Verdict: FIX FIRST.** Four findings, all of them real
and all confirmed here; four tasks added (T10-T13). This session added no code beyond one comment fix: a
review session that also builds outgrows its context.

My own `pwsh -NoProfile -File scripts/check.ps1 -Full` at the same commit agrees: **RED in 1,242.8s**
(`[ok] build 50.3s`, `[FAIL] tests (all) 1,188.0s` with the same two failures, `[ok] guard scan 4.5s`, 9 notes
for review). CI on the branch head (run 50102308386) failed too. The fast gate is green, which is how this
went unnoticed after the `main` merge.

### Findings and what each became

1. **The full gate is red** (`tests/Economicon.Content.Tests/CanonicalRoundTripTests.cs:199,210`). The `main`
   merge `6155b726` added `engine:world-settings` and `engine:tunable-default-whole` defs to the sample base
   pack, and two `[Category("Slow")]` round-trip tests still hard-code the pre-merge def count (8/7, now 10/9)
   and slot 0's id (`sample:group-001`, now `sample:autosave-fill-step-default`). Only the fast gate was
   re-run after the merge. Blocks the *Gates* item and the *round trip* item's CI clause. -> **T10**.
2. **The fingerprint bench is over budget** (`src/Economicon.Content/CanonicalContent.DefsFiles.cs:31`,
   `SplitDefsText`). T9's splitting fix (`979efe4b`) builds each def's text in its own `CanonicalText`,
   substrings it and holds every body before joining; allocation went from 947,421,728 bytes at `4c5ba015` -
   exactly T7's recorded 947.4 MB - to ~2,010,260,000 at HEAD (+112 %). Five Release runs on the owner's PC
   all exited 1: medians 78.8, 140.6, 178.7, 216.3 and 97.0 ms against the 70 ms budget, best run 77.8 ms,
   +36.1 % over the 57.9 ms baseline. The bench was never re-run after T9 or after the merge. Blocks *The
   fingerprint budget*. -> **T11**. The fix is to make it cheaper (stream the split into one builder); the
   budget is not loosened and the baseline is not re-recorded - those are the owner's.
3. **The canonical writer can write outside the folder it was given**
   (`src/Economicon.Content/CanonicalContent.cs:97`). Pack ids are joined into the output path unchecked and
   `NamespacedId.ReasonItIsNotAPackId` allows `.`, so a pack whose id is `..` writes through the target:
   `econ content write tmp/adv/dotdot --out tmp/adv/out/keep --json` returned `{"ok":true,...}` with exit 0
   while overwriting `tmp/adv/out/pack.json` and writing nothing under `keep`. The same hole is in the public
   mod-facing `CanonicalContent.WriteTo`. This is the boundary the workflow doc asks for on a mechanism whose
   inputs cannot all be listed, and it destroys data silently, so it is a task, not a follow-up. -> **T12**.
4. **CI fingerprints the wrong packs** (`.github/workflows/ci.yml:11,112-116`, `src/Economicon.Cli/ContentTrail.cs`).
   *Done when* "The same fingerprint on every machine" names the sample base pack with and without the sample
   data mod; the four jobs collect the CLI's generated bench fixtures instead. A12, the assumption that allowed
   that, rests on two premises that are false at HEAD: `Program.Main` does hand `ContentCommand` a
   `DefTypeRegistry` (`src/Economicon.Cli/Verbs.cs:122-123` passes `host.Catalog.DefTypes()`), and the CLI does
   reference the samples (`src/Economicon.Cli/Economicon.Cli.csproj:65`). The shipped Release `econ` already
   prints both required values today (`0x1C6B718E74CE60AF`, and `0x8EFD20665B4C915A` with the mod), so the
   item can simply be met. -> **T13**, which also corrects A12.

No finding is disagreed with.

### Fixed in this session

- `tests/Economicon.Cli.Tests/ContentFingerprintScaleTests.cs:14` said the budget is a median of 50 ms; the
  owner set 70 ms (Q11/A11). A misleading comment, fixed here without another review round.

### Follow-ups from the round (not tasks)

- The `fingerprint` block in `econ content validate --json` prints `packs` and `modules` in full and ignores
  `--limit`, unlike every other section, which carries total/skipped/limit/shown.
- `ContentFingerprint.ById` uses an unstable `Array.Sort`. Harmless today, because `ModuleCatalog` refuses
  duplicate ids, but it is the one place module order could become machine-dependent.
- Still standing from the re-review: a single def whose canonical text exceeds the 64 MiB load limit is
  written as one file that cannot reload, with no clear error.
- Pre-existing, not this goal: leftover pack folders under a worktree's `tmp/` turn
  `Economicon.Quality.Tests.CommittedPackTests` red, because it scans the working folder rather than tracked
  files.

### Probes that held (the round found nothing wrong with these)

All three pre-review fixes are genuinely guarded (reverting each fails 4, 3 and 2 tests). Dropping the module
sort fails a test. The same packs copied elsewhere on disk, and their def files renamed to change enumeration
order, give the identical fingerprint. The full CLI round trip through `content write` then `content validate`
gives the same value and content hash. `econ hash-trail content --out` run twice is byte-identical.
`.github/compare-trails.ps1` fails on a count mismatch, an empty file, a missing reference and any byte
difference. No process file is touched by the branch diff, and `git grep` finds no engine, test-helper or
base-pack file naming the data mod or TestMod. The owner's check-it steps 1 and 2 behave as goal.md promises.

### Not re-verified

The cross-repo gate (`check.ps1 -Full` green in `../tradegame-game` built against this worktree) was recorded
at T7 and has not been re-run since the `main` merge. T10 should re-run it once the gate is green here.

## T10 (2026-12-17): the slow round-trip tests read the pack instead of a copy of it

`ReasonTheWrittenContentDiffers_ADefMissingFromTheWrittenFiles_NamesBothDefCounts` and
`..._ADefIdAlteredInTheWrittenFiles_NamesTheSlotAndBothIds` held the pre-merge sample base pack's numbers:
`8`/`7` defs and `sample:group-001` at slot 0. The `main` merge (6155b726) added the `engine:world-settings`
and `engine:tunable-default-whole` defs, so both were wrong at HEAD (10/9, and
`sample:autosave-fill-step-default` at slot 0) and the slow tier went red.

Both now build their expected message from a new `TheSampleBasePackAsLoaded()` helper in the same file, which
opens the pack, loads it and returns the def count and the ID the load puts at slot 0. The counts come out as
`{pack.Defs}` and `{pack.Defs - 1}`; the slot-0 ID comes out as `{pack.AtSlotZero}`. Both assertions still
compare the whole sentence, so the two messages are still held to naming the def counts, and the slot with
both IDs: nothing about the diagnosability the tests were written for is dropped. A def added to the sample
base pack later cannot break them again.

Chose a second load of the pack in the helper over threading the load out of `ReasonTheWrittenPackDiffers`:
the pack is 10 defs, both tests are already `[Category("Slow")]`, and the other four call sites of that helper
stay as they are.

**Evidence.**

```
dotnet test tests/Economicon.Content.Tests -c Release --filter "FullyQualifiedName~CanonicalRoundTripTests"
  -> before: Failed: 2, Passed: 8     (the two above, with the pre-merge numbers)
  -> after:  Failed: 0, Passed: 10, Total: 10, Duration: 354 ms

pwsh -NoProfile -File scripts/check.ps1
  -> GREEN in 33.4s

pwsh -NoProfile -File scripts/check.ps1 -Full
  -> GREEN in 940.4s  (build 47.2s, tests (all) 889.0s, guard scan 4.2s)
```

The nine "Notes for review" are unchanged and already have their reasons under T2, T4, T5, T6 and T7; this
task adds none of its own (the only file it changes is a test file).

**The cross-repo gate, re-run** (the adversary's round left it un-reverified since before the `main` merge):

```
cd ../tradegame-game    # on main, clean before and after
EngineRoot="C:/Users/Trenton/source/repos/economicon--m3-fingerprint/" pwsh -NoProfile -File scripts/check.ps1 -Full
  -> exit 0
     [ok  ] build             4.7s
     [ok  ] tests (all)       3.8s
     [ok  ] guard scan        0.2s
     GREEN in 8.7s

git -C ../tradegame-game status --porcelain
  -> (no output)
```

**Looked at, not only the tests.** `econ content ids samples/SampleBasePack/pack` prints `10 content ids`
with `0 sample:autosave-fill-step-default` and `1 sample:group-001` - the count and the slot-0 ID the helper
now derives, from the shipped CLI rather than from the test code. It also confirms the altered ID the second
test writes, `sample:aaa-spare`, still sorts ahead of every ID in the pack, which is what puts it at slot 0 in
the written files.

## T11 (2026-12-17): the defs files are cut out of one written array

T9's splitting fix built every def in a `CanonicalText` of its own, substringed the result out of its array
brackets, held all the bodies and joined them per file: the canonical text was built once per def and copied
twice more. `SplitDefsText` now writes the whole array into one builder, records where each def's text ends
(`CanonicalText.Length`, three new lines), and `CutBetweenDefs` walks those ends counting UTF-8 bytes with
`Encoding.UTF8.GetByteCount` over a span of the finished string, cutting between two defs when the next one
would take the file over the threshold. `Sliced` hands back the builder's own string when a file holds every
def, so the common one-file case copies nothing at all.

The cut points are the same ones the old code chose - the same per-def byte counts, the same "a def that
would take it over starts the next file", the same `[\n` / `,\n` / `\n]\n` around and between the bodies - and
a def is indented one level inside an array either way, so its text does not depend on which file it lands in.
The canonical goldens are unchanged and the bench's fingerprint and content hash are the same values as before
the change.

**The allocation guard this adds.** `CanonicalDefSplittingAllocationTests` writes 100 defs whose text is four
long labels each (so the text, not the fields, is what is measured) and asserts
`CanonicalContent.Of` allocates under 8 bytes per character of canonical text it produces, both cut into 13
files and as one. Building the text once and handing it out as a string is 4 bytes a character; the split
pays one more copy. Before the fix both cases were 10.3 bytes a character and the test was red; after, the
split is 6.0 and the single file 4.0. Nothing guarded this before - the bench records `allocatedBytes` but
does not fail on it, which is how T9's doubling got through.

A split-against-one-file comparison was tried first and cannot catch this: `SplitDefsText` ran its per-def
pass whatever the threshold, so both thresholds cost the same and the test passed over the bug. Chose bytes
per character of produced text over a fixed byte count: it does not move when the fixture's def count or
label length changes.

**Evidence.** Five Release runs of the bench on the owner's PC (AMD Ryzen 9 9950X3D, x64, 16 logical
processors allowed, 16-31), after, against five at the parent commit, before:

| | median ms | 99th ms | allocated bytes |
|---|---|---|---|
| before | 63.9, 64.5, 66.6, 66.7, 64.3 | 84.4, 86.0, 87.4, 82.7, 70.9 | 2,010,254,232 - 2,010,259,320 |
| after | 46.1, 46.0, 46.6, 44.6, 45.2 | 64.3, 79.8, 58.8, 59.1, 67.6 | 948,515,144 - 948,531,456 |

```
dotnet run -c Release --project src/Economicon.Cli -- bench engine --only engine:content-fingerprint --json
  -> exit 0 on all five runs after; "passes": true, no "failures"
```

Median 44.6-46.6 ms against the 70 ms budget, and -19.5 % to -22.9 % against the 57.9 ms baseline rather than
the +10.3 % at the parent commit. Allocation is 948.5 MB against T7's recorded 947,421,728 bytes (+0.1 %),
back from 2.01 GB. The baseline in `benchmarks/baselines.jsonl` is not re-recorded and the budget is not
loosened; the scenario is simply inside both again. All five runs produced
`16 fingerprints of 24500 defs, value 0xE95F63155CD60119, content hash 0x1F888461475935BF`, the same pair the
before runs produced.

```
pwsh -NoProfile -File scripts/check.ps1
  -> GREEN in 59.4s  (build 34.1s, tests (fast) 21.6s, guard scan 3.7s)

dotnet test tests/Economicon.Content.Tests --filter "FullyQualifiedName~CanonicalDefSplitting"
  -> Failed: 0, Passed: 5, Total: 5   (3 splitting tests, 2 allocation cases)

dotnet test tests/Economicon.Content.Tests -c Release --filter "FullyQualifiedName~CanonicalRoundTripTests"
  -> Failed: 0, Passed: 10, Total: 10   (the slow tier that writes and reloads the sample packs)
```

This task adds no "Notes for review" of its own: it changes one source file, one three-line addition to
another, and adds a test file.

**Looked at, not only the tests.** `econ content validate samples/SampleBasePack/pack --json` prints
`"value": "0x1C6B718E74CE60AF"` - the same fingerprint the branch recorded for that pack before this change,
from the shipped Release CLI rather than from test code.

**Follow-up noticed.** The bench reports `allocatedBytes` for every scenario but has no allowance to hold it
to (`bytesAllowed` is 0 and the scenario passes at 2 GB). A per-scenario allocation allowance, like the median
budget, would have caught T9's doubling on the first run after it.

## 2026-12-17 - T12: a pack ID the writer would write outside the folder it was given

**What changed.** `CanonicalContent.WriteTo` now checks every pack of the form before it writes any file,
and refuses one whose ID is not a single plain folder name: `""`, `.`, `..`, or an ID holding `/`, `\` or
`:`. The reason is a `NotSupportedException` naming the pack - the same way the writer already refuses a def
type whose field kind it has no form for - and `ContentCommand.Write` catches it as an engine error, so
`econ content write` exits 3 with the message on stderr and prints nothing on stdout. The catch covers the
def-type refusal too, which until now would have escaped the CLI as an unhandled exception.

The check runs over every pack before the first file is written, not per file: a refusal halfway through
would leave a half-written folder, and a pack reaching outside it would already have written there.

Chose the writer's own rule over widening `NamespacedId.ReasonItIsNotAPackId`: the two answer different
questions (what a mod may call itself, against what may name a folder), and loading a pack called `..` is
not itself wrong - only writing one into a folder of that name is. Chose the separators and drive marker of
both OS families, not `Path.GetInvalidFileNameChars()` of the running machine, so the same content is
refused on every machine rather than written on one and refused on another.

**Evidence.**

```
pwsh -NoProfile -File scripts/check.ps1
  -> GREEN in 47.6s  (build 13.7s, tests (fast) 29.1s, guard scan 4.8s)

dotnet test tests/Economicon.Content.Tests --filter "FullyQualifiedName~CanonicalPackFolderName"
  -> Failed: 0, Passed: 10, Total: 10
dotnet test tests/Economicon.Cli.Tests --filter "FullyQualifiedName~ContentWriteCommandTests"
  -> Failed: 0, Passed: 10, Total: 10
```

`CanonicalPackFolderNameTests.WriteTo_APackCalledDotDot_RefusesAndWritesNothingOutsideTheFolderItWasGiven`
loads a pack whose manifest declares `"id": ".."`, writes it into `out/keep`, and asserts the refusal, that
`out/pack.json` was not made, and that `out/keep` was not made either.
`ContentWriteCommandTests.ContentWrite_APackWhoseIdIsNotOnePlainFolderName_SaysWhyAndWritesNothing` runs the
verb over the same pack with and without `--json` and asserts exit 3, the message on stderr, empty stdout
and no file outside `--out`. `ReasonItIsNotAPackFolderName` has its own cases for the forms no manifest can
carry today (an empty ID, a separator, a drive) beside the three plain IDs it must accept.

**Both tests fail when the check is reverted.** With the `foreach` in `WriteTo` removed:

```
dotnet test tests/Economicon.Content.Tests --filter "FullyQualifiedName~CanonicalPackFolderName"
  -> Failed: 1 (Expected: <System.NotSupportedException> But was: null)
dotnet test tests/Economicon.Cli.Tests --filter "FullyQualifiedName~APackWhoseIdIsNotOnePlainFolderName"
  -> Failed: 2; stdout held "1 pack written to ...\written\keep / .. 0 defs / no faults" at exit 0
```

**Looked at, not only the tests.** The shipped Release CLI, over a pack folder holding only a manifest with
`"id": ".."` and an `out/pack.json` already there:

```
dotnet run -c Release --project src/Economicon.Cli -- content write --out tmp/t12/out/keep tmp/t12/dots --json
  -> Pack '..' cannot be written: a pack is written into a folder of its own, so its ID must be one plain
     folder name.
  -> exit 3; tmp/t12/out/pack.json still held its own text; tmp/t12/out/keep was not made

dotnet run -c Release --project src/Economicon.Cli -- content write --out tmp/t12/out/keep samples/SampleBasePack/pack --json
  -> {"ok":true,...,"written":{"folder":"tmp/t12/out/keep","packs":[{"id":"sample","defs":10}]},...}
  -> exit 0, tmp/t12/out/keep/sample written
```

This task adds no "Notes for review" of its own: two source files changed, one test file added, one test
added to an existing file.

**Follow-up noticed.** A pack ID ending in a dot (`mod.`) or made only of dots (`...`) is a plain segment by
this rule but not a folder name Windows keeps: it trims trailing dots, so `mod.` would be written into a
folder named `mod` and the two would collide. Nothing reaches outside the folder asked for, so it is not
this task's boundary; worth refusing when the mod loader lands.

**Follow-up noticed (not this task's code).** With a game running on the owner's PC, the fast check went red
three times in a row on the 3 s per-test limit, each time on a different pair of tests and none of them
touching content writing: `Call_WithRun_ReachesTheWorldInThatFolder_AndNotTheNewestOne` (3.2 s),
`Draw_AFontAModReplaces_LaysOutAndDrawsWithTheModsFileAndNotTheBasePacks` (3.3 s),
`Build_TheMostPeersEachClaimingTheLargestModuleList_StartsTheGame` (3.1-3.9 s),
`Watched_FromWhereTheWatchWasSetSkipsWhatCameBeforeIt` (3.5 s),
`Call_CarryingATokenThatIsNotThisRuns_...` (3.3 s), `a table store registered with no grid shape` (3.1 s).
The same commit was green four times in the same session. They are the tests that start a child `econ`
process, so what they measure under load is process start, not their own work. The limit is the owner's and
was not touched; the tests were not marked slow. Worth either moving these to the slow tier or having them
share one started process.

## 2026-12-17 - T13: the sample packs' fingerprints in the cross-machine check

Each machine's `fingerprint-<trail>.txt` now carries four lines instead of two: the engine's generated pack
and that pack with a mod pack over it (unchanged, written by `econ hash-trail content`), then the sample base
pack and the same pack with the sample data mod over it, appended by `.github/sample-fingerprints.ps1`. The
comparing job is untouched: it still downloads one artifact per machine and demands four files, none empty,
all the same bytes.

**What the script does.** Asks the build it is given for each load and appends one line per load:

```
econ content validate samples/SampleBasePack/pack --json
econ content validate samples/SampleBasePack/pack samples/SampleDataMod/pack --json
```

Both are documented commands anybody can type by hand on any machine. It is run as
`pwsh -NoProfile -File .github/sample-fingerprints.ps1 -Econ dotnet -Assembly <the built econ> -Out <file>`
for a regular build, and with `-Econ <the native econ>` and no `-Assembly` for the NativeAOT one. The pack
folders are found from the script's own location, so the working directory does not matter. Both lines are
taken before either is written, so a failed load leaves the file as it was and exits 1 rather than leaving
half a file for the comparison to be happy with. Lines end in a line feed with no byte order mark, as the
trail writes its own.

A line is the number first and then the parts it was folded from, in the shape `ContentTrail` writes the
engine's lines in, so a comparison that stops on one says which part moved:

```
samples:base-pack value=0x1C6B718E74CE60AF pack=sample/1.0.0 module=... hash=0xBCC6A2DF4E02EC47
samples:base-pack-and-data-mod value=0x8EFD20665B4C915A pack=sample/1.0.0 pack=sample.mod/1.0.0 module=... hash=0xE24A658FB5534095
```

Both numbers match what the shipped Release `econ` prints (the task's own note), and they differ from each
other, which is the bug the third test catches: a second load of the base pack would print the first number
twice and the mod would go unchecked.

**Evidence.**
- `pwsh -NoProfile -File scripts/check.ps1` -> GREEN in 57.3s (build, tests (fast) 21.7s, guard scan 3.2s).
- `dotnet test tests/Economicon.Quality.Tests --filter "FullyQualifiedName~SampleFingerprints"` -> 5 passed
  (`SampleFingerprintsTests`, `[Category("Slow")]`): appends without losing what was there, writes the number
  and the three parts, gives the modded load its own number, writes line feeds and no byte order mark, and
  exits 1 appending nothing when the build cannot run.
- `CiWorkflowTests.Workflows_WriteTheSampleFingerprintsIntoEveryFingerprintFileTheyCompare` holds the two
  producing jobs together: every fingerprint file a `hash-trail` line writes must also be written by a
  `sample-fingerprints.ps1` line. Proved red by deleting the NativeAOT job's line
  (`sed -i '382d' .github/workflows/ci.yml`): `Expected is <System.String[2]>, actual is <System.String[1]>`,
  file restored.
- The comparing script was run by hand over a folder short one file and over a folder with an empty one
  (`.github/compare-trails.ps1` is unchanged; these runs are the record the acceptance asks for):

```
pwsh -NoProfile -File .github/compare-trails.ps1 -Folder tmp/t13/compare/missing -Expected 4 -Reference fingerprint-linux-x64.txt
  -> "Expected 4 trail files, 3 arrived: ..."   exit 1
pwsh -NoProfile -File .github/compare-trails.ps1 -Folder tmp/t13/compare/empty -Expected 4 -Reference fingerprint-linux-x64.txt
  -> "fingerprint-linux-x64-aot.txt is empty. An empty trail would make the comparison say nothing."   exit 1
pwsh -NoProfile -File .github/compare-trails.ps1 -Folder tmp/t13/compare/missing -Expected 4 -Reference fingerprint-linux-x64.txt
  (after the fourth file was put back)
  -> "All 4 trails are the same bytes."   exit 0
```

- The moddability clause still holds. `git grep -n -i -E "SampleDataMod|sample-data-mod|sample data mod|sample\.mod|TestMod" -- src quality samples`
  finds the pack only in its own two files (`samples/SampleDataMod/pack/pack.json:6`,
  `samples/SampleDataMod/pack/defs/changes.json:9`); with `':!samples/SampleDataMod'` added it prints nothing
  and exits 1. `SamplePackNamesTests` is green, which is what caught the first draft of the new test naming
  `sample.mod` in an assertion - it now checks the modded load for the pack piece the base load does not
  carry instead of naming it.
- Looked at the real file the comparison gets, written here with the Release build: four lines, 1,503 bytes,
  no carriage return and no byte order mark, the two sample lines reading as above.

**Why the sample lines are a CI script and not `ContentTrail`.** questions.md, A13: no engine file may name the
sample data mod (the moddability clause `SamplePackNamesTests` enforces), and CI's own files are not covered
by those scans, so the script is the only route that keeps one artifact per machine without the engine
learning a mod pack's name.

**A12 corrected.** Its two reasons for leaving the sample packs out were both false by this commit: `econ`
does get def types (`Verbs.cs` passes `host.Catalog.DefTypes()`, `e383e062`) and the CLI does reference the
sample base pack (`aea75a5e`, T10). The heading now says the generated packs came first and the sample packs
were added later, with a correction block pointing at A13. `ContentTrail`'s own summary repeated the same
false reason and now says why the generated fixture is still worth its two lines (20,000 defs covering every
field kind) instead.

**Notes for review added by this task.**
- `.github/sample-fingerprints.ps1 : changed (CI)` - new file: the two sample lines of every machine's
  fingerprint artifact, which the goal's *Done when* asks CI to compare.
- `.github/workflows/ci.yml : changed (CI)` - one line added to each of the two steps that already write a
  fingerprint file, plus their comments. No step removed, none allowed to fail, no new job or artifact.

**Follow-up noticed.** The script's lines are checked for shape, not for their values: the two numbers move
whenever the sample content changes, and pinning them in a test would mean an edit to the samples failing a
test in `tests/Economicon.Quality.Tests` with no way to tell an intended change from a drift. CI comparing
four machines is what pins them. If the samples ever stop changing, a golden file here would be cheap.

## Adversary round 2 (finish-goal, 2026-12-17)

Reviewed commit `cf43d388` on `goal/m3-fingerprint`. **Verdict: SHIP.** No findings. A confirmation round, as
the workflow doc asks: it re-checked round 1's four findings only and swept nothing new.

My own `pwsh -NoProfile -File scripts/check.ps1 -Full` at the same commit: **GREEN in 1,020.3s**
(`[ok] build 45.1s`, `[ok] tests (all) 970.6s`, `[ok] guard scan 4.5s`), 10 notes for review, every one with
its reason under T1, T2, T4, T5 or T13.

### Round 1's four findings, each confirmed fixed with a probe that fails when the fix is reverted

1. **T10, the red full gate.** The two slow round-trip tests now derive the def counts and the slot-0 ID from
   a `TheSampleBasePackAsLoaded()` helper. Probe: appending a def to the sample base pack (10 -> 11 defs, slot
   0 moves to `sample:ab-probe`) leaves both tests passing, where the same kind of change made them red at
   `34a58f5e`. Mutating the two difference messages to swap the counts and drop the IDs fails exactly those
   two tests, so the diagnosability is still pinned.
2. **T11, the bench over budget.** Four Release runs of `bench engine --only engine:content-fingerprint`, all
   exit 0 with `"passes": true`: medians 50.9, 48.9, 54.1 and 45.7 ms against the 70 ms budget (7-21 % under
   the 57.9 ms baseline), allocation 948.5 MB against T7's 947.4 MB, from round 1's 2.01 GB. The baseline was
   not re-recorded (`git diff 34a58f5e..HEAD -- benchmarks/` is empty) and the budget is untouched. Reverting
   `SplitDefsText` turns `CanonicalDefSplittingAllocationTests` red (2 of 5). The adversary's own stronger
   probe: the split's file count, UTF-8 lengths and SHA-256 per file over 572 thresholds and a 40-def pack
   with multi-byte text are byte-for-byte what the old implementation produced.
3. **T12, writing outside the `--out` folder.** `..` and `.` are refused before the first file is written,
   exit 3 in both text and `--json`, with a sentinel file at the parent of `--out` intact. The adversary tried
   to get past it with other separators, drive letters, mixed slashes, unicode, reserved device names and
   dot-only segments: the pack-ID character rule blocks most before a manifest can hold them, and nothing it
   could construct wrote a byte outside the folder given or reported ok at exit 0 while failing. Deleting the
   check turns `CanonicalPackFolderNameTests` and the two CLI cases red.
4. **T13, CI fingerprinting the wrong packs.** All four producing jobs append both sample lines from
   `.github/sample-fingerprints.ps1`. End to end with the Release build the artifact is 4 lines, LF only, no
   BOM, carrying `samples:base-pack value=0x1C6B718E74CE60AF` and
   `samples:base-pack-and-data-mod value=0x8EFD20665B4C915A`. `compare-trails.ps1` exits 0 on four equal
   files, 1 on a missing file, 1 on an empty file and 1 when one machine's sample lines are truncated away.
   Dropping the NativeAOT line, or making the script's second line skip the mod, turns `CiWorkflowTests` and
   `SampleFingerprints` red. A12 carries its correction and A13 records the script-versus-`ContentTrail`
   choice.

**Moddability clause re-verified.** `git grep` over `src`, `quality` and `samples` (excluding the mod's own
folder) finds nothing naming the sample data mod or TestMod; `SamplePackNamesTests`, which also scans
`tests/`, is green. The only new file naming the mod is `.github/sample-fingerprints.ps1`, CI's own file,
outside every scan the clause defines.

**Sweep for weakened checks in `34a58f5e..HEAD`:** no test removed, skipped or loosened, no suppression added,
no budget changed, no golden or baseline re-recorded.

### Non-blocking notes from the round (follow-ups, not tasks)

- A pack ID of `...` or `....` passes the new rule and then dies on a filesystem error at exit 3; nothing is
  written outside `--out`, so there is no escape. Already noted under T12.
- A pack ID ending in a dot (`mod.`) writes into a folder named `mod` on Windows while the report says `mod.`,
  and a reserved device name (`con`) is written without complaint. Both stay inside `--out`. Already noted
  under T12.
- `sample-fingerprints.ps1`'s "econ exited 0 but printed no fingerprint value" branch has no test; the "build
  cannot run" branch does.
- One of the four bench runs showed a 101 ms maximum against a ~48 ms median, on a machine also running the
  full check. The budget allows 157.5 ms.

No finding is disagreed with, because the round found none.
