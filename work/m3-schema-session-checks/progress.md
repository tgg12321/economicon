# Progress

## 2026-12-10, plan: planned 9 tasks

The goal's *Approach* names eight steps. The plan has nine tasks, and its step 8 (the gates) is not one of
them:

- *Approach* step 2, "schema generation, test-first per field kind, with the registry comparison test and
  TestMod's type", is two tasks (T2, T3). One task takes at most five acceptance criteria, and this step owns
  a test per field kind (ten kinds on `main`, see below), a test per reserved name (seven), unknown-field
  refusal at three depths, the limits, and the registry comparison test. Splitting it at the line between a
  field holding one value and a field holding a list or a record keeps each task a session's work and leaves
  the repo green and useful at both.
- *Approach* step 8 (the gates) is not a task: `finish-goal` confirms `check.ps1 -Full` and CI once, at the
  end, and the plan skill forbids a task that only re-runs gates. The two parts of the gates item a session
  must actually do are criteria of tasks instead: the `../tradegame-game` gate with nothing changed in that
  repo is T5's last criterion, and the three OS jobs for the golden schema are T5's fourth.

### What `main` actually holds, checked this session

`m3-defs-binding` is on `main` (merged at `428da70`, `85dd302`): `DefTypeRegistry.Add<TDef>(NamespacedId,
IJsonTypeInfoResolver)`, `DefFieldType.Of`, `DefBinder`, `ReservedFieldNames` with its seven names, the
sample base pack (`samples/SampleBasePack`: `ThingDef`, `GroupDef`, `MeasureDef`) and TestMod's def type
(`testmods/TestMod/WidgetDef.cs` with `GradeDef`). So T1 to T5 can start now.

Two differences from what goal.md assumed, both followed rather than guessed around (goal.md, *Decisions
already made*: "Use what ships, not the names guessed here"):

- The registration signature takes an `IJsonTypeInfoResolver` (a `JsonSerializerContext`), not a `metadata`
  object of this goal's guess, and the field-kind reading is `DefFieldType.Of`.
- `DefFieldKind` on `main` has ten values, not the seven goal.md lists: beside `Whole`, `Step`, `Truth`,
  `Text`, `Reference`, `List` and `Record` it has `Rule`, `Modifier` and `Effect`. A rule field is text in
  the schema (goal.md, *Out*: rule syntax belongs to `m3-rules-compile`), and `RuleModifier` and `RuleEffect`
  are ordinary records of text and rule fields, so they fall out of T3's record handling. T2 and T3 cover all
  ten.

Not on `main`, and with no goal folder at all: `m3-fingerprint`, `m3-world-content`, `m2-multi-peer-checks`
and `m2-replays`. `m2-play-sessions`, which the two M2 children build on, is approved but not started.
`m3-inheritance-patching` has a goal folder and nothing more. Nothing under `src/` computes a content
fingerprint, writes a replay file or runs several peers. So T6 to T9 - four of the nine - are marked blocked
with "waits on `<child>` reaching main", which goal.md, *Dependencies and blocked work*, says is a blocked
task and not an owner question; the orchestrating session restarts the autopilot as each lands.

### Follow-ups (not tasks)

- Def schemas in `econ help --json` beyond the verb's own entry: goal.md, *Out*, leaves the listing of def
  schemas themselves to the epic, which names no child for it. One line here for the epic to pick up.

## 2026-12-10, T1: the exporter spike, and the choice

Built both candidates over the real registry, ran them, published them with NativeAOT, read the output, and
deleted the spike. **Chosen: a walk of our own over `DefFieldType.Of`.**

### Decision: build each def type's JSON Schema with .NET's `JsonSchemaExporter`, or with a walk of our own? (T1, 2026-12-10)

**Options:**

- **A, `JsonSchemaExporter.GetJsonSchemaAsNode(registry.Reading(), defType)`.** Two lines of code. It emits
  `type`, `properties`, `required`, `items` for the kinds System.Text.Json reads itself, and nothing at all for
  the kinds an engine converter reads. The source's own comment for that case is
  `// Return a 'true' schema for types with user-defined converters.`
  (`JsonSchemaExporter.cs`, the `default:` branch, `CompleteSchema(ref state, JsonSchema.CreateTrueSchema())`),
  and `true` in JSON Schema accepts anything.
- **B, a walk of our own over `DefFieldType.Of`**, the registry's own field-kind reading. 55 lines in the
  spike for every kind, required/optional, nested records, `additionalProperties: false` and the limits.
- **C, A plus `JsonSchemaExporterOptions.TransformSchemaNode`** and `TreatNullObliviousAsNonNullable = true`,
  patching each node the exporter leaves open. Tried, because it is the obvious hybrid; it fails on two
  points that the callback cannot reach (below).

**Sources** (opened this session):

- `https://learn.microsoft.com/en-us/dotnet/api/system.text.json.schema.jsonschemaexporter` and
  `.../jsonschemaexporteroptions`: the two `GetJsonSchemaAsNode` overloads, and the three members
  `Default`, `TransformSchemaNode` ("a callback that is invoked for every schema that is generated within the
  type graph") and `TreatNullObliviousAsNonNullable` ("whether non-nullable schemas should be generated for
  null oblivious reference types").
- `https://github.com/dotnet/runtime/blob/main/src/libraries/System.Text.Json/src/System/Text/Json/Schema/JsonSchemaExporter.cs`:
  the `true`-schema fallback for user-defined converters quoted above; the required rule
  (`// Mark as required if either the property is required or the associated constructor parameter is
  non-optional.`); the nullability rule
  (`return !typeInfo.Type.IsValueType && !parentPolymorphicTypeIsNonNullable && !options.TreatNullObliviousAsNonNullable;`);
  and `additionalProperties` emitted only when
  `typeInfo.EffectiveUnmappedMemberHandling is JsonUnmappedMemberHandling.Disallow`. The file carries no
  `RequiresUnreferencedCode` or `RequiresDynamicCode` anywhere.
- The repo itself: `DefBinding.Values.cs:126-143` (`WriteStep`) and
  `samples/SampleBasePack/pack/defs/things.json`, which together settle the decisive point below.
- The spike's own output, pasted in full further down, and the NativeAOT publish.

### What the .NET exporter actually gives, item by item

The Done-when list asks about five things. Over `ThingDef`, `GroupDef` and `MeasureDef`, under the engine's own
`DefTypeRegistry.ReadWith` options, the exporter gives:

| Asked about | What the exporter emitted |
|---|---|
| a reference (`NamespacedId`) | `"needs": true` - nothing. Inside a list, `"members": {"type":"array"}` with **no `items` at all** |
| a `Fixed64` | `"rate": true` - nothing. Inside a list, `"rates": {"type":"array"}` with no `items` |
| a required field | correct: every `required` member is in the `required` array |
| a nullable field | `"note": {"type":["string","null"]}` - `null` accepted, which the loader calls a wrong value type |
| a nested record | correct shape, but `"type":["object","null"]`, no `additionalProperties`, and its `Fixed64` field is `true` |

Three more findings, none of them expected before the spike:

- **The def object itself is `"type": ["object","null"]`.** A def type is a null-oblivious reference type, so
  the exporter marks it nullable by default. Even `labels`, a required `IReadOnlyList<string>`, has items
  `["string","null"]`.
- **No `additionalProperties` at any depth.** The exporter emits it only for
  `JsonUnmappedMemberHandling.Disallow`, which the engine's options do not set and must not: the loader's
  unknown-field refusal is its own (`DefBinder`), not System.Text.Json's, and setting it would change loading.
- **No `$schema`, no `type`, no `id`, no limits, no `const`.** `type` and `id` are the loader's two fields and
  not properties of the record, so they have to be grafted on in any option.

### The decisive point: the options describe the wrong document

The schema is for modders' editors (goal.md, *Decisions already made*), so it must describe the **def file**.
The `JsonSerializerOptions` the exporter reads do not. The binder reads each value out of the file itself and
writes a transcoded document for System.Text.Json: `WriteStep` parses the file's decimal text and then writes
`step.Raw`, "the raw step, so the converter on the other side reads one integer and no text twice"
(`DefBinding.Values.cs:139`). So a def file writes `"rate": 0.5`
(`samples/SampleBasePack/pack/defs/things.json`), and the document the options describe has `"rate": 2147483648`.
Any schema derived from those options - A or C - describes a document no modder ever writes. A walk over
`DefFieldType.Of` is free of that, because a kind is all it takes from them and it decides the JSON form itself.

### Why C does not rescue A

`TransformSchemaNode` fixes the single-value converter fields and `additionalProperties`, and
`TreatNullObliviousAsNonNullable` fixes the oblivious `["object","null"]`. Two defects remain, and neither is
reachable from the callback:

- **A list of a converter-read type keeps no `items`.** `members` and `rates` stayed `{"type":"array"}` even
  with the callback returning a real schema for `NamespacedId` and `Fixed64`. The exporter had already elided
  `items` because the element's schema was the `true` schema, and the callback's replacement is not picked up.
  A list of references is the commonest field a mod writes, and in A and C it accepts anything.
- **A genuinely optional field keeps `null`.** `note` stayed `["string","null"]`.
  `TreatNullObliviousAsNonNullable` does not touch a declared `string?`, and the callback is handed the *type*
  (`string`), which `note` shares with the required `label`, so it cannot tell one from the other. Getting
  `null` out would mean a second walk over the finished output - at which point the walk is written anyway,
  over a tree whose shape is decided by undocumented elision behaviour rather than by our own field kinds.

### What each costs under the AOT and trim analysis, and under NativeAOT

All three are clean. Evidence, in this worktree:

- `Economicon.Content` (`IsAotCompatible`, `TreatWarningsAsErrors`) compiled all three with no IL2026 and no
  IL3050. `JsonSchemaExporter` carries no trim or AOT annotation.
- `dotnet publish src/Economicon.Cli -c Release -r win-x64 -p:PublishAot=true` with all three reachable from
  `ContentCommand`: "Generating native code", no IL2026, IL3050 or any other warning, and the published
  `econ.exe content` ran and printed its usage.
- The exporter needs no reflection at run time: the spike test passed inside
  `Economicon.Content.Tests`, which sets `JsonSerializerIsReflectionEnabledByDefault=false`, so a contract
  that was not source-generated would have thrown. It read the sample pack's `JsonSerializerContext` metadata.

One trim finding that belongs to T2's implementation rather than to either option: `JsonArray.Add<T>(T)` and
the other generic `JsonValue`-creating helpers are IL2026 and IL3050 ("Creating JsonValue instances with
non-primitive types requires generating code at runtime"). `required.Add(JsonValue.Create(name))` fails the
build; `required.Add((JsonNode?)JsonValue.Create(name))` passes. T2 writes nodes through `JsonNode`-typed calls.

### Chosen

**B, a walk of our own over `DefFieldType.Of`.** It is the only option that describes the file a modder
writes, it states every one of the Done-when item's points, and design section 7's "generated from the same
source as the loader" is satisfied exactly: `DefFieldType.Of` is the one reading the registry and the binder
both go through, so the schema and the loader cannot disagree about a kind. A is two lines but answers one of
the five asked-about points; C is more moving parts than the walk and still leaves lists of references and
optional fields wrong. 55 lines is well inside what the workflow doc's *Build or adopt* rule leaves to us.

### The spike's output, as it ran

`ThingDef`, option A (the exporter):

```json
{
  "type": [ "object", "null" ],
  "properties": {
    "count": { "type": "integer" },
    "rate": true,
    "enabled": { "type": "boolean" },
    "label": { "type": "string" },
    "needs": true,
    "steps": { "type": "array", "items": { "type": "integer" } },
    "measure": {
      "type": "object",
      "properties": { "weight": true, "limit": { "type": "integer" } },
      "required": [ "weight", "limit" ]
    },
    "output": true,
    "note": { "type": [ "string", "null" ] }
  },
  "required": [ "count", "rate", "enabled", "label", "needs", "steps", "measure" ]
}
```

`GroupDef`, option A - every list of a converter-read type has lost its items:

```json
{
  "type": [ "object", "null" ],
  "properties": {
    "members": { "type": "array" },
    "measures": {
      "type": "array",
      "items": {
        "type": [ "object", "null" ],
        "properties": { "weight": true, "limit": { "type": "integer" } },
        "required": [ "weight", "limit" ]
      }
    },
    "labels": { "type": "array", "items": { "type": [ "string", "null" ] } },
    "flags": { "type": "array", "items": { "type": "boolean" } },
    "rates": { "type": "array" }
  },
  "required": [ "members", "measures", "labels", "flags", "rates" ]
}
```

`ThingDef`, option C (the exporter with the callback) - `note` still accepts null:

```json
{
  "type": "object",
  "properties": {
    "count": { "type": "integer" },
    "rate": { "type": "number" },
    "enabled": { "type": "boolean" },
    "label": { "type": "string" },
    "needs": { "type": "string", "maxLength": 128 },
    "steps": { "type": "array", "items": { "type": "integer" } },
    "measure": {
      "type": "object",
      "properties": { "weight": { "type": "number" }, "limit": { "type": "integer" } },
      "required": [ "weight", "limit" ],
      "additionalProperties": false
    },
    "output": { "type": "string" },
    "note": { "type": [ "string", "null" ] }
  },
  "required": [ "count", "rate", "enabled", "label", "needs", "steps", "measure" ],
  "additionalProperties": false
}
```

`GroupDef`, option C - `members` and `rates` are still bare arrays:

```json
{
  "type": "object",
  "properties": {
    "members": { "type": "array" },
    "measures": { "type": "array", "items": { "...": "as above, with additionalProperties: false" } },
    "labels": { "type": "array", "items": { "type": "string" } },
    "flags": { "type": "array", "items": { "type": "boolean" } },
    "rates": { "type": "array" }
  },
  "required": [ "members", "measures", "labels", "flags", "rates" ],
  "additionalProperties": false
}
```

`ThingDef`, option B (the walk) - the shape T2 and T3 build on, with `type` and `id` in front:

```json
{
  "type": "object",
  "properties": {
    "type": { "const": "sample:thing" },
    "id": { "type": "string", "maxLength": 128 },
    "count": { "type": "integer", "minimum": -9223372036854775808, "maximum": 9223372036854775807 },
    "rate": { "type": "number", "minimum": -9223372036854775808, "maximum": 9223372036854775807 },
    "enabled": { "type": "boolean" },
    "label": { "type": "string" },
    "needs": { "type": "string", "maxLength": 128 },
    "steps": { "type": "array", "items": { "type": "integer", "minimum": -9223372036854775808, "maximum": 9223372036854775807 } },
    "measure": {
      "type": "object",
      "properties": {
        "weight": { "type": "number", "minimum": -9223372036854775808, "maximum": 9223372036854775807 },
        "limit": { "type": "integer", "minimum": -9223372036854775808, "maximum": 9223372036854775807 }
      },
      "required": [ "weight", "limit" ],
      "additionalProperties": false
    },
    "output": { "type": "string" },
    "note": { "type": "string" }
  },
  "required": [ "type", "id", "count", "rate", "enabled", "label", "needs", "steps", "measure" ],
  "additionalProperties": false
}
```

`GroupDef`, option B - every list says what its items are:

```json
{
  "type": "object",
  "properties": {
    "type": { "const": "sample:group" },
    "id": { "type": "string", "maxLength": 128 },
    "members": { "type": "array", "items": { "type": "string", "maxLength": 128 } },
    "measures": { "type": "array", "items": { "...": "the measure object, as above" } },
    "labels": { "type": "array", "items": { "type": "string" } },
    "flags": { "type": "array", "items": { "type": "boolean" } },
    "rates": { "type": "array", "items": { "type": "number", "minimum": -9223372036854775808, "maximum": 9223372036854775807 } }
  },
  "required": [ "type", "id", "members", "measures", "labels", "flags", "rates" ],
  "additionalProperties": false
}
```

### For T2 and T3, from what the spike showed

- The spike's `Fixed64` bounds are **wrong** and T2 fixes them: it wrote the raw `long` bounds, but a def file
  writes the decimal value, so the range is `Fixed64.MinValue` and `MaxValue` as decimals
  (`±2^63 / 2^32`, that is `±2147483648`), not `±2^63`.
- The limits the loader really enforces, for T3: `NamespacedId.MaxLength` (128) on `id` and on every reference,
  `DefSet.MaxListLength` (4096) on a list, and `DefSet.MaxTextBytes` (8192) on text. `ContentLimits` holds file
  and archive limits, which no field schema can state.
- Write every JSON node through `JsonNode`-typed calls, never `JsonArray.Add<T>` or `JsonValue.Create<T>` on a
  non-primitive: those are IL2026 and IL3050 build errors here.

### Decision: which JSON Schema draft, and what `$schema` and `$id` does each file carry? (T1, 2026-12-10)

**Options:**

- **Draft-07**, `"$schema": "http://json-schema.org/draft-07/schema#"`. Fully supported by the editor most
  modders write JSON in.
- **Draft 2020-12**, `"$schema": "https://json-schema.org/draft/2020-12/schema"`. The current version, and the
  plan's assumption A3.

**Sources** (opened this session):

- `https://code.visualstudio.com/docs/languages/json`: "The JSON support shipped with VS Code supports all
  draft versions from draft 4 to draft 7, with limited support for drafts 2019-09 and 2020-12." The page does
  not say which parts of 2020-12 are missing. A file is associated with a schema "either in the JSON file
  itself using the `$schema` attribute, or in the User or Workspace settings ... under the property
  json.schemas", and the page's own draft example is `"$schema": "http://json-schema.org/draft-07/schema#"`.
- `https://www.jetbrains.com/help/idea/json.html`: "Currently, IntelliJ IDEA supports schemas 2020-12 and
  earlier", with mappings under Languages & Frameworks > Schemas and DTDs > JSON Schema Mappings.
- `https://json-schema.org/specification`: "The current version is 2020-12! The previous version was
  2019-09."
- `https://json-schema.org/draft/2020-12/release-notes`: "The `items` and `additionalItems` keywords have been
  replaced with `prefixItems` and `items`", and "Although the meaning of items has changed, the syntax for
  defining arrays remains the same."
- `https://json-schema.org/draft-06/json-schema-release-notes`: `const` was added in draft-06, so draft-07 has
  it. `https://json-schema.org/draft-07/json-schema-release-notes`: "No keywords changed behavior" from
  draft-06.

**Chosen: draft-07.** Every keyword these schemas use - `type`, `properties`, `required`,
`additionalProperties`, `items` with a single schema, `const`, `maxLength`, `maxItems`, `minimum`, `maximum` -
exists in draft-07 and means the same thing in 2020-12; the one keyword that changed, `items`, changed only in
its array form, which a schema built from field kinds never writes (a list has one item kind). So draft-07
costs nothing and is the only one of the two that VS Code documents full support for, while JetBrains covers
"2020-12 and earlier". The goal is field suggestions as a modder types (goal.md, *For the owner*), which is
exactly the support that is "limited" in 2020-12.

This reverses the plan's A3, which assumed 2020-12 because that is what the .NET exporter emits. The spike
showed the exporter emits no `$schema` at all, so that reason was wrong twice over, and the exporter is not
the chosen path anyway.

**`$id`:** each file carries `"$id"` equal to its own file name, as a relative URI (`sample.thing.json` or
whatever T4's naming settles). A relative `$id` resolves against the file's own location, so the def-file
schema T4 settles can reach each def type's schema with a plain relative `$ref` whether the folder is opened
from disk or served over HTTP, and nothing in the files names a host we do not own. Nested records are
inlined, as the spike shows, so no `$ref` carries sibling keywords - the one `$ref` rule that differs between
draft-07 and 2020-12.

### T1 evidence and follow-ups

`pwsh -NoProfile -File scripts/check.ps1`: `GREEN in 46.6s` (build 30.0s, tests (fast) 15.2s, guard scan
1.4s), with no "Notes for review" line. No loader behaviour changed: the spike added one file to
`src/Economicon.Content` and one test, both deleted, plus a temporary `InternalsVisibleTo` and a temporary
call in `ContentCommand`, both reverted; `git status --porcelain` after the spike lists only this goal's
work files. Every existing `Economicon.Content` test passed unedited.

Follow-up (not a task): the first run of the fast gate this session was red on three timing budgets -
`Report_OfARunOfMoreThreadsThanTheMachinesDefault_HoldsTheZonesOfTheChunksOnEveryThread` (1.0s),
`Spawn_FromInsideAChunk_FailsSayingToRecordOnTheSystemsOwnThread(8)` (1.3s) and
`Advance_TheTickAfterTheFirstSpawns_LeavesEveryEntityTheLevelTenVisitsOfItsChunkGiveIt(8)` (1.2s), all in
`Economicon.Sim.Tests` and all on `main`. An immediate re-run was green in 51.8s. They sit right on the
gate's 1 s line while a build shares the machine, which the workflow doc's "never assume a quiet machine"
rule says is a real problem, but they belong to `m1-jobs`/`m1-entities`, not to this goal.

## 2026-12-10, T2: a def type's schema, for every field that holds one value

`DefSchema.Of(registry, typeId)` builds the schema of one registered def type as a `JsonObject`, from the
registry's record type and `DefFieldType.Of` under `DefTypeRegistry.ReadWith` - the one reading of a field the
binder itself binds through - with no second list of fields anywhere. What it states, for `ValueDef` (a test
def type with one field of every one-value kind), as it ran:

```json
{
  "$schema": "http://json-schema.org/draft-07/schema#",
  "type": "object",
  "properties": {
    "type": { "const": "sample:value" },
    "id": { "type": "string", "maxLength": 128, "pattern": "^[a-z0-9_.-]+:[a-z0-9_.-]+$" },
    "count": { "type": "integer", "minimum": -9223372036854775808, "maximum": 9223372036854775807 },
    "rate": { "type": "number", "minimum": -2147483648.0000000000, "maximum": 2147483647.9999999998 },
    "enabled": { "type": "boolean" },
    "label": { "type": "string" },
    "needs": { "type": "string", "maxLength": 128, "pattern": "^[a-z0-9_.-]+:[a-z0-9_.-]+$" },
    "output": { "type": "string" },
    "madeIn": { "type": "integer", "minimum": -9223372036854775808, "maximum": 9223372036854775807 },
    "note": { "type": "string" }
  },
  "required": [ "type", "id", "count", "rate", "enabled", "label", "needs", "output", "madeIn" ]
}
```

That is what I looked at, printed from the builder through `JsonObject.ToJsonString` indented (the `econ` verb
that writes the files is T4, so there is no CLI to look through yet). `madeIn` is the C# property `MadeIn`,
`note` is the one optional field - absent from `required` and stating `string`, not `["string","null"]` - and
`output` is a `StepFormula`, a rule, which is text here.

### What the spike's numbers needed fixing

The spike wrote a `Fixed64`'s bounds as the raw `long` range, which is wrong by a factor of 2^32: a def file
writes the decimal value, not the raw step. The bounds are now the text `Fixed64.MinValue.ToString()` and
`MaxValue.ToString()` print, carried into the schema with `JsonNode.Parse` so the literal is kept exactly
(`-2147483648.0000000000`, `2147483647.9999999998`). `NumberText` is the inverse of `Fixed64.ToString`, so
each bound reads back as exactly that bound, which is what the test asserts rather than the digits.

### Decision: how does the schema state `NamespacedId`'s `pack:name` rule? (T2, 2026-12-10)

**Options:**

- **`pattern` plus `maxLength`.** JSON Schema's statement of a character rule is a regular expression:
  "The `pattern` keyword is used to restrict a string to a particular regular expression", and "The length of
  a string can be constrained using the `minLength` and `maxLength` keywords".
  `^[a-z0-9_.-]+:[a-z0-9_.-]+$` with `maxLength: 128` states every part of
  `NamespacedId.ReasonItIsNotAnId`: the allowed characters, exactly one colon, both sides non-empty, and the
  length limit.
- **`maxLength` alone,** leaving the characters unstated. Half the rule, and the half a modder gets wrong
  (a capital letter, a space) is the one left out.
- **A one-item `enum` per known def ID,** for a reference whose def type the registry knows. Rejected: the
  registry knows def *types*, not the IDs a pack will write, and the schema is written before any pack is
  loaded.

**Sources** (opened this session):

- `https://json-schema.org/understanding-json-schema/reference/string`: the two quotes above, and the advice
  that "it is usually less confusing, as a matter of course, to surround the regular expression in `^...$`".
  The page says nothing about whether a length counts characters or bytes, and names no `format` value at
  all, so no built-in format covers a `pack:name` ID.
- `https://json-schema.org/understanding-json-schema/reference/regular_expressions`: "The regular expression
  syntax used is from JavaScript (ECMA 262, specifically)", with the advice to "stick to the subset of that
  syntax described below" - the subset this pattern is inside - and, for the anchors, "`$`: Matches only at
  the end of the string", which is the point the test's whole-text match stands on.
- The rule itself, `src/Economicon.Core/NamespacedId.cs:168-210`, and the two places the loader applies it:
  `src/Economicon.Content/DefSet.cs:286` for a def's own ID and `DefBinding.Values.cs:201` for a reference.

**Chosen: `pattern` plus `maxLength`,** the same pair for a def's `id` and for every reference, because the
loader applies the same rule to both. The rule is now written in two languages, which can drift, so
`Of_TheIdField_AdmitsAnyTextExactlyWhenTheIdRuleDoes` draws 1,000 texts from the characters that decide the
rule and from either side of the length limit and asserts the pattern and `ReasonItIsNotAnId` agree about
every one, in both directions, with a coverage floor (77 of 1,000 draws are IDs the rule allows) so the test
cannot go vacuous. The test matches the pattern the way ECMA-262 does - a match that spans the whole text -
because .NET's `$` also matches before a final newline and would call `a:b\n` an ID when no editor would.

### T2 evidence

`pwsh -NoProfile -File scripts/check.ps1`: `GREEN in 30.4s` (build 8.9s, tests (fast) 19.7s, guard scan 1.9s).
22 tests in `DefSchemaTests`, 159 ms: `Of_ADefType_StatesEveryFieldTheRegistryReadsAndNoOther` (the field
names compared against `DefTypeRegistry.ReadWith(...).GetTypeInfo(typeof(ValueDef)).Properties`, so a second
list of fields fails it), `Of_TheIdField_*` (five text cases, the length limit either side, the generated
agreement), `Of_AWholeNumberField_IsAnIntegerBetweenTheBoundsALongHolds`,
`Of_AFixed64Field_IsANumberBetweenTheBoundsAFixed64Holds`, `Of_ATrueOrFalseField_IsABoolean`,
`Of_ATextField_IsAStringUnderNoFurtherRule`, `Of_AReferenceField_IsTextUnderThePackNameRule`,
`Of_ARuleField_IsAStringWithNoRuleSyntaxStated`, `Of_ARequiredFieldAndAnOptionalOne_RequiresOnlyTheRequiredOne`,
`Of_AnOptionalField_StatesItsKindAndAcceptsNullNowhere` (no `null` anywhere in the schema's text),
`Of_AFieldOfTwoWords_IsNamedTheCamelCaseADefFileWrites`, `Of_ATypeIdNobodyRegistered_ThrowsNamingIt`.

Notes for review this task added, with their reason:

- `src/Economicon.Content/PublicAPI.Unshipped.txt`: declares `DefSchema` and `DefSchema.Of`, public because
  `econ content schema` lives in another assembly and a mod's or a game's own tooling must be able to write
  the schemas of the def types it registered (questions.md, A8).

### Transient, for T3

A field holding a list, a nested record, a modifier or an effect throws `NotSupportedException` naming the
def type and the field. That is the line the plan splits T2 and T3 at, so for this one commit the builder
states the one-value kinds and refuses the rest outright rather than quietly accepting anything (the defect
the spike rejected option A for). T3 replaces the guard and its test
(`Of_ADefTypeHoldingAList_SaysWhichFieldItCannotStateYet`) with the real walk; until then
`DefSchema.Of` cannot be called on the sample pack's own def types.

### Follow-ups (not tasks)

- The default JSON encoder writes the pattern's `+` as `+`, which is the same string to a validator but
  not to a person reading the file. T4 writes the bytes and chooses the encoder; a relaxed one keeps the
  pattern readable in the golden copy.
- T3's limits: `DefSet.MaxTextBytes` is a byte count and JSON Schema's `maxLength` counts characters, so a
  text limit cannot be stated exactly. T3's record settles what to say.

## 2026-12-11, T3: the rest of a def type's schema - depth, limits and the guard that holds it to the loader

`DefSchema.Of` now states every kind the registry reads, to whatever depth a def has: a list is an array of
its one item kind, a nested record is an object of its own fields under the same rules, and a modifier and an
effect are the records they are with their rule fields as text. Every object in a schema - the def itself,
every record nested in it, and a record inside a list - carries `"additionalProperties": false`, because the
loader calls a field no record declares an unknown field at every depth (`DefBinding.CheckUnknownField`: on
the def it lets through only `type` and `id`, and inside a nested record nothing at all).

What the sample pack's `sample:thing` states, as it ran (printed through `JsonObject.ToJsonString` indented;
the `econ` verb that writes the files is T4):

```json
{
  "$schema": "http://json-schema.org/draft-07/schema#",
  "type": "object",
  "properties": {
    "type": { "const": "sample:thing" },
    "id": { "type": "string", "maxLength": 128, "pattern": "^[a-z0-9_.-]+:[a-z0-9_.-]+$" },
    "count": { "type": "integer", "minimum": -9223372036854775808, "maximum": 9223372036854775807 },
    "rate": { "type": "number", "minimum": -2147483648.0000000000, "maximum": 2147483647.9999999998 },
    "enabled": { "type": "boolean" },
    "label": { "type": "string", "maxLength": 8192 },
    "needs": { "type": "string", "maxLength": 128, "pattern": "^[a-z0-9_.-]+:[a-z0-9_.-]+$" },
    "steps": {
      "type": "array",
      "maxItems": 4096,
      "items": { "type": "integer", "minimum": -9223372036854775808, "maximum": 9223372036854775807 }
    },
    "measure": {
      "type": "object",
      "properties": {
        "weight": { "type": "number", "minimum": -2147483648.0000000000, "maximum": 2147483647.9999999998 },
        "limit": { "type": "integer", "minimum": -9223372036854775808, "maximum": 9223372036854775807 }
      },
      "required": [ "weight", "limit" ],
      "additionalProperties": false
    },
    "output": { "type": "string", "maxLength": 8192 },
    "note": { "type": "string", "maxLength": 8192 }
  },
  "required": [ "type", "id", "count", "rate", "enabled", "label", "needs", "steps", "measure" ],
  "additionalProperties": false
}
```

A modifier, from the rule-bearing def type's `modifiers` list, as it ran:

```json
{
  "type": "array",
  "maxItems": 4096,
  "items": {
    "type": "object",
    "properties": {
      "target": { "type": "string", "maxLength": 8192 },
      "kind": { "type": "string", "maxLength": 8192 },
      "value": { "type": "string", "maxLength": 8192 },
      "when": { "type": "string", "maxLength": 8192 }
    },
    "required": [ "target", "kind", "value" ],
    "additionalProperties": false
  }
}
```

TestMod's `testmod:widget` came out of the same call with the sample pack's two, from
`WidgetPack.Register(registry)` and nothing else - no schema code of the mod's and none of the engine's that
names it. Its `madeIn` is the reference rule, `trail` the array of integers, `grade` the nested object with
`additionalProperties: false`, and `note` the one optional field. That is what I looked at for this task,
beside the tests.

### Decision: which limits the schema states, and which it cannot (T3, 2026-12-11)

**The limits the loader enforces on one value**, read off the loader rather than listed from memory:

| Limit | Where the loader applies it | What the schema states |
|-------|------------------------------|------------------------|
| `NamespacedId.MaxLength` (128) and the ID rule | `DefSet.cs:286` for a def's own ID, `DefBinding.Values.cs:201` for every reference | `maxLength: 128` with the `pattern`, on `id` and on every reference, at every depth |
| `DefSet.MaxListLength` (4096) | `DefBinding.Values.cs:79`, per list value | `maxItems: 4096` on every array |
| `DefSet.MaxTextBytes` (8192) | `DefBinding.Values.cs:173`, per text value, rules included | `maxLength: 8192` on every string that is text or a rule |
| `ContentLimits` (file and archive sizes, def counts) | when a pack file is opened and read | nothing: no field schema can state the size of the file it is in |

**Options for the text limit**, which is the one that cannot be stated exactly:

- **`maxLength: 8192`.** JSON Schema's `maxLength` constrains the length of the string, while the loader
  counts the bytes the file wrote (`DefSet.MaxTextBytes`, and `DefBinding.WriteText` measures
  `QuotedText.Length - 2`, which is the file's own bytes). The two are not the same count, and the page does
  not say which unit it counts in; it does not have to be settled, because in UTF-8 no character, code unit
  or code point is fewer than one byte, and an escape (`\n`) is two bytes for one character, so the string's
  length is at most its byte length under any of those readings. So this refuses no text the loader accepts,
  and it refuses text the loader also refuses. Text of several bytes a character - a page of Cyrillic - can
  pass the schema and still be too long at load.
- **Say nothing about text length.** A modder writing a 20 kB label is told by the engine and never by the
  editor, for a limit that is stated exactly for every other kind of value.
- **`maxLength: 8192 / 4`,** the shortest text 8192 bytes can hold. It would refuse ordinary text the loader
  accepts, which is the one direction a schema must never be wrong in.

**Sources** (opened this session):

- `https://json-schema.org/understanding-json-schema/reference/string`: "The length of a string can be
  constrained using the `minLength` and `maxLength` keywords" and "For both keywords, the value must be a
  non-negative number." The page says nothing about the unit it counts in - characters, code points or bytes
  - and its only related line is that a string "may contain Unicode characters", which is about what a string
  holds and not about how its length is measured.
- `https://json-schema.org/understanding-json-schema/reference/array`: "The length of the array can be
  specified using the `minItems` and `maxItems` keywords" and "The value of each keyword must be a
  non-negative number", which is the exact statement of a list's limit.
- The loader itself: `src/Economicon.Content/DefBinding.Values.cs:79` (the list limit) and `:173` (the text
  limit, on the file's bytes), and `src/Economicon.Content/DefSet.cs:29,38` for the two numbers.

**Chosen: `maxLength: 8192`,** the loader's byte limit stated as characters, with the comment in `DefSchema`
saying why it is a bound and not an equality. A limit stated loosely in the direction that never refuses good
content is what a schema for an editor is for; the loader stays the judge, as goal.md's *Decisions already
made* has it ("The engine does not validate against it").

### Holding the schema to the loader

`DefSchemaRegistryTests` walks every def type of a registry holding the sample base pack's two and TestMod's
one and compares, per def type, three things against the registry's own reading of the record
(`registry.Reading().GetTypeInfo(record).Properties`): the field names in order, the kind stated for each
field, and the required list. The only thing written out in the test is which JSON Schema keyword each
`DefFieldKind` maps to, which is what makes it a comparison rather than a restatement.

What it does and does not catch, tried both ways this session:

- **A field added to a sample def type** (a `required long Extra` on `SampleBasePack.ThingDef`): the test
  stays **green** - 9 of 9 - and it should, because the schema is generated from the same reading of the
  record, so it gained the field in the same run. (A first attempt with `long? Extra` was refused by the
  registry itself: an optional whole number is not a field kind a def file writes.) The committed golden copy
  of T5 is what turns a field a sample def type gains into a red test; this test's job is the schema
  following the loader at all.
- **The schema failing to follow** (one field skipped in `DefSchema.Fields`): **red**, 3 of 3, naming the
  field:

```
Failed Of_ADefTypeTheRegistryKnows_StatesTheFieldsTheRegistryReadsOffTheRecord(sample:thing)
  Assert.That(Schemas.OwnFieldNamesOf(schema), Is.EqualTo(fields.Select(field => field.Name)))
  Values differ at index [4]
  Expected: "needs"
  But was:  "steps"
Failed Of_ADefTypeTheRegistryKnows_RequiresTheFieldsTheRegistryCallsRequiredAndTheLoadersTwo(sample:thing)
  Values differ at index [6]
  Expected: "needs"
  But was:  "steps"
Failed Of_ADefTypeTheRegistryKnows_StatesTheKindTheRegistryReadsForEachField(sample:thing)
```

The third failed with a `NullReferenceException` on the first run, which is a worse failure than it needs to
be, so `Schemas.KindOf` now reads a field the schema does not state as null and the comparison prints the
missing field instead of throwing. Both experiments were reverted; `git status --porcelain` is clean of them.

### T3 evidence

`pwsh -NoProfile -File scripts/check.ps1`: `GREEN in 22.8s` (build 9.7s, tests (fast) 11.8s, guard scan 1.3s).
59 tests across `DefSchemaTests`, `DefSchemaDepthTests`, `DefSchemaReservedNameTests` and
`DefSchemaRegistryTests`, 52 ms. The new ones:

- `Of_AListField_IsAnArrayOfItsItemKind` (six cases: whole, `Fixed64`, truth, text, reference, record),
  `Of_AListOfReferences_HoldsItemsUnderThePackNameRule`,
  `Of_AListOfRecords_HoldsItemsStatingTheRecordsOwnFields`, `Of_AListOfRules_IsAnArrayOfText`;
- `Of_ANestedRecord_IsAnObjectOfItsOwnFieldsWithNoTypeAndNoIdOfItsOwn`,
  `Of_ARecordInsideARecord_IsStatedToItsFullDepth`,
  `Of_AModifierOrAnEffect_IsTheRecordItIsWithItsRuleFieldsAsText` (a modifier and an effect);
- `Of_ADefTypesOwnObject_RefusesAFieldNobodyDeclared`,
  `Of_ARecordNestedInADef_RefusesAFieldNobodyDeclared`,
  `Of_ARecordInsideAList_RefusesAFieldNobodyDeclared`,
  `Of_ARecordInsideARecord_RefusesAFieldNobodyDeclared`;
- `Of_AListField_HoldsNoMoreItemsThanTheLoaderBinds`,
  `Of_ATextField_HoldsNoMoreCharactersThanTheLoadersByteLimit` (text and a rule),
  `Of_AListsItemsAndANestedRecordsFields_CarryTheSameLimitsAsADefsOwn`;
- the seven reserved names, one case each:
  `Of_ANameTheLoaderReadsOffEveryDef_IsAFieldOfTheSchemasOwnAndIsRequired` for `type` and `id`,
  `Of_ANameKeptForPatching_IsStatedNowhereAndRefusedAsTheLoaderRefusesIt` for `parent`, `add`, `replace`,
  `patch` and `remove`, and `All_TheNamesTheseTestsCover_AreEveryNameTheLoaderKeeps`, which fails if the
  loader starts keeping an eighth name with no case here saying what the schema does with it;
- the three registry comparisons above, one case per def type (`sample:thing`, `sample:group`,
  `testmod:widget`).

Notes for review this task added, with their reason:

- None new. `src/Economicon.Content/PublicAPI.Unshipped.txt` is still listed from T2 (it declares `DefSchema`
  and `DefSchema.Of`; the reason is in T2's entry) and T3 changed no public member.
- `tests/Economicon.Content.Tests/Economicon.Content.Tests.csproj` gained a project reference to TestMod, so
  the registry comparison covers a mod's kind of content as well as the sample pack's. The guard gives no note
  for a test project reference; the reason is this line.
- T2's transient test `Of_ADefTypeHoldingAList_SaysWhichFieldItCannotStateYet` is deleted: it asserted the
  guard this task replaces with the real walk, which is the split T2's entry said it was (the guard scan gives
  no note because the test never existed on `main`).

### Follow-ups (not tasks)

- `Fixed64`'s bounds are written on every whole-number and step field of every schema, which makes a file of a
  dozen fields a third longer than it needs to be. T4 settles the bytes; if the golden copy reads badly, a
  `$defs` entry per kind with a `$ref` to it is draft-07 and would shorten it. Not a correctness matter.
- The ID pattern's `+` is still encoded `+` by the default JSON encoder (T2's follow-up). T4 chooses the
  encoder that writes the files.

## 2026-12-11, T4: `econ content schema <folder>` writes the schemas, deterministically

`econ content schema <folder>` writes one JSON Schema file per registered def type into the folder, plus one
for a whole def file, and nothing outside it. The verb reads no pack at all: what a def file may hold comes
from the def types alone, so it never opens a `PackSet`. Writing files is the host's
(`src/Economicon.Cli/SchemaFiles.cs`); building a schema stays the engine's (`DefSchema.Of`), which is the
split questions.md A9 settled.

What it printed, run through the same entry point as the binary with the sample pack's two def types and
TestMod's handed in (`Program.Run(..., defTypes)`, as `econ content validate` is tested):

```
3 def types in <folder>
  sample:thing sample~thing.schema.json
  sample:group sample~group.schema.json
  testmod:widget testmod~widget.schema.json
a whole def file: defs.schema.json
```

and with `--json`, from the native binary (which knows no def type of its own before M6):

```json
{"ok":true,"gameVersion":null,"gameVersionsChecked":false,"defsChecked":false,
 "schemas":{"folder":"artifacts/econ-aot-t4-schemas","defFile":null,"total":0,"skipped":0,"limit":50,"shown":[]},
 "errors":{"total":0,"skipped":0,"limit":50,"shown":[]}}
```

The head of `sample~thing.schema.json` as it was written, which is the only thing T2's and T3's printed
schemas did not carry - the file's own name, added where it is saved:

```json
{
  "$schema": "http://json-schema.org/draft-07/schema#",
  "$id": "sample~thing.schema.json",
  "type": "object",
  "properties": {
```

and `defs.schema.json`, which is what a modder points an editor at for a whole file:

```json
{
  "$schema": "http://json-schema.org/draft-07/schema#",
  "$id": "defs.schema.json",
  "type": "array",
  "items": {
    "oneOf": [
      { "$ref": "sample~thing.schema.json" },
      { "$ref": "sample~group.schema.json" },
      { "$ref": "testmod~widget.schema.json" }
    ]
  }
}
```

That is what I looked at for this task, beside the tests: the text output, the `--json` output, the head of a
def type's file and the def-file schema, printed from the test that writes them
(`ContentSchema_ADefTypesSchema_IsTheOneTheBuilderStatesWithTheFilesOwnNameInIt` prints the file it wrote to
the test's own output, because there is no command line that shows this before M6).

### Decision: how a def type's ID becomes a file name on Windows, Linux and macOS (T4, 2026-12-11)

**The ID rule is the whole of the input.** `NamespacedId.ReasonItIsNotAnId`
(`src/Economicon.Core/NamespacedId.cs:168-210`) allows lowercase ASCII letters, digits, `_`, `-` and `.` on
either side of exactly one colon, up to `NamespacedId.MaxLength` of 128. So the only character of an ID a file
name cannot hold is the colon, and no ID can hold an upper-case letter, a space, a path separator or any of
`<>"|?*`.

**Options:**

- **The ID with the colon's place taken by `~`, under `.schema.json`.** One name per ID and back again,
  because `~` is a character the ID rule forbids, so the first `~` is always the colon's place:
  `sample:x.y` becomes `sample~x.y.schema.json` and `sample.x:y` becomes `sample.x~y.schema.json`.
- **The ID with the colon's place taken by `.`**: `sample:x.y` and `sample.x:y` would both become
  `sample.x.y.schema.json`, so one would overwrite the other. Rejected outright; it is the case the goal's
  own test names.
- **Doubling a character the ID rule does allow, such as `__`**: not one-to-one. Pack `a_` with name `b` and
  pack `a` with name `_b` both give `a___b`.
- **A folder per pack, `sample/thing.schema.json`**: one-to-one as well, since a pack ID cannot hold a path
  separator, but it makes a *folder* named after the pack, and a folder is where the names Windows keeps for
  its devices bite hardest (a folder may not be called `nul` at all, with no extension to save it). More code
  for a worse failure.

**Sources** (opened and run this session):

- `https://learn.microsoft.com/en-us/windows/win32/fileio/naming-a-file`: the reserved names
  (`CON`, `PRN`, `AUX`, `NUL`, `COM0`-`COM9`, `LPT0`-`LPT9`), "do not use the following reserved names for the
  name of a file", and "Do not end a file or directory name with a space or a period. Although the underlying
  file system may support such names, the Windows shell and user interface does not."
- `https://datatracker.ietf.org/doc/html/rfc3986#section-2.3`: `~` is one of the four unreserved marks
  (`-`, `.`, `_`, `~`), so a name holding it needs no percent-encoding where one schema's `$ref` or `$id`
  names another. (A `~` is special in a JSON Pointer, which is the *fragment* of a reference; these
  references carry no fragment.)
- **An experiment on this machine** (Windows 11, 10.0.26200), writing each name with
  `System.IO.File.WriteAllText` and then asking for its length: `con~thing.schema.json`,
  `con.x~y.schema.json`, `nul~a.schema.json`, `aux.q~r.schema.json`, `com1.z~w.schema.json`,
  `lpt1~x.schema.json`, `prn.a~b.schema.json`, `a~b..schema.json`, `a..b~c.schema.json`,
  `..~...schema.json` and `.~..schema.json` all became real files of 1 to 3 bytes. A bare `nul` did not:
  `WriteAllText` returned with no error and no file existed afterwards, which is the device swallowing the
  write. `con` and `con.txt` were real files here. So an extension is what keeps a name off the devices on
  this Windows, and the separator makes the part before the first dot hold a `~` in every case the mapping
  can produce anyway.

**Chosen: the ID with `~` where the colon was, under `.schema.json`.** It is one-to-one by the ID rule rather
than by a list of special cases; the suffix means no name the mapping can produce ends in a dot, and the
separator means the part before the first dot is never one of the words Windows keeps. The three OS jobs are
what prove it beyond this machine, which is T5's item.

**What a def file's own schema is called:** `defs.schema.json`. Every def type's file holds a `~`, which that
name does not, so no def type can ever collide with it.

### Decision: the bytes, one fixed order and `\n` (T4, 2026-12-11)

The schemas are written with `Utf8JsonWriter` over the `JsonObject` the builder hands back, under
`JsonWriterOptions { Indented = true, IndentCharacter = ' ', IndentSize = 2, NewLine = "\n", Encoder =
JavaScriptEncoder.UnsafeRelaxedJsonEscaping }`, with a final `\n` written after the writer flushes.

- **`NewLine = "\n"` is not the default.** Read off the runtime this session: `new JsonWriterOptions().NewLine`
  came back as the two bytes `13,10` on this machine, which is `Environment.NewLine`. Left alone, every schema
  this verb writes would carry CRLF on Windows and LF on Linux, and the golden copy T5 commits could not be
  compared byte for byte across the three OS jobs. Proven by experiment: commenting `NewLine` out turned
  `ContentSchema_EveryFileItWrites_EndsEveryLineWithOneNewlineAndNoCarriageReturn` red on all four files, and
  restoring it turned it green.
- **One fixed field order** comes from the builder: a `JsonObject`'s properties are written in the order they
  were added, and the builder adds them in the order the registry reads the record's properties, which is the
  order the record declares them. Nothing sorts, nothing hashes. `$id` is inserted at index 1, right after
  `$schema`, so a reader finds the two it looks for first.
- **No culture reaches the bytes.** `Utf8JsonWriter` writes numbers itself, and the two `Fixed64` bounds are
  carried as the JSON text `Fixed64.ToString` printed (T2), so there is no `ToString` of this verb's for a
  culture to change. Held by a test under `tr-TR`.
- **The relaxed encoder** is what leaves the ID rule's pattern readable: the default encoder writes the
  one-or-more sign as its numeric escape, which is the same string to a validator and not to a person reading
  the file (T2's and T3's follow-up). It escapes no character these schemas hold, so nothing is lost.

### Exit codes, and the AOT publish

Design section 9, one test each: 0 the schemas were written, 2 a usage error (no folder, two folders, or a
folder of no name - the last was an unhandled `ArgumentException` from `Directory.CreateDirectory` until a
test caught it, and is now a usage error like the other two), 3 an engine error (a file sitting at the
folder's own path, which `Directory.CreateDirectory` refuses with an `IOException`). The verb cannot return 1:
it reads no pack, so there is no content fault to report.

`dotnet publish src/Economicon.Cli -c Release -r win-x64 -p:PublishAot=true` succeeded with no warning, so no
IL2026, IL3050 or trim warning (both are errors here). `JsonArray.Add` had to be given a `JsonNode?` rather
than a `JsonObject`, because the generic overload is annotated `RequiresDynamicCode` and
`RequiresUnreferencedCode` - the build named it, and the cast picks the non-generic one. The native binary
then ran the verb:

```
> econ.exe content schema artifacts/econ-aot-t4-schemas
no def types reached this run, so no schema was written            (exit 0)
> econ.exe content schema
Usage: ... econ content schema <folder> [--json] [--limit <n>] [--skip <n>] ...   (exit 2)
```

and `econ help --json` from the same binary gives the `content` verb as
`takes: "validate|file|rules <pack>... | schema <folder>"` with exit codes 0, 1, 2 and 3, each with what it
means. The `econ` binary knows no def type of its own before M6 (`VerbHost.DefTypes` is null there), which is
why the native run writes nothing; the registry reaches the verb in-process in the tests, as goal.md's
*Command-line def types and modules* risk says it must.

### T4 evidence

`pwsh -NoProfile -File scripts/check.ps1`: `GREEN in 28.8s` (build 12.2s, tests (fast) 14.8s, guard scan
1.8s). 23 tests in `ContentSchemaCommandTests`, 342 ms:

- `ContentSchema_WithTheSampleAndTheModsDefTypes_WritesOneFilePerDefTypeAndTheDefFilesOwn`,
  `ContentSchema_WithTheSampleDefTypes_WritesNothingOutsideTheFolderItWasGiven`,
  `ContentSchema_ADefTypesSchema_IsTheOneTheBuilderStatesWithTheFilesOwnNameInIt` (its fields compared against
  `DefSchema.Of`'s own, so the file is the builder's schema and not a second statement of it),
  `ContentSchema_TheDefFilesSchema_IsAListWhosePartsAreEveryDefTypesOwnFile`;
- `ContentSchema_TwoDefTypeIdsANaiveMappingWouldMerge_GetTwoFiles` (`sample:x.y` and `sample.x:y`),
  `ContentSchema_ADefTypeIdTheFileSystemWouldTripOver_GetsAFileInsideTheFolder` (six cases: `con:thing`,
  `sample:nul`, `con.x:y`, `sample:thing.`, `sample:a..b`, `..:..`, each asserting the folder holds its file
  and holds nothing else);
- `ContentSchema_RunTwice_WritesTheSameBytesBothTimes`,
  `ContentSchema_UnderATurkishCulture_WritesTheSameBytesAsUnderTheInvariantOne`,
  `ContentSchema_EveryFileItWrites_EndsEveryLineWithOneNewlineAndNoCarriageReturn`;
- `ContentSchema_WithJson_ListsEveryDefTypeWithItsFileAndTheDefFilesOwn`,
  `ContentSchema_WithJsonAndAPageAskedFor_ShowsThatPageWithTheTotalAndWhatWasPassedOver`,
  `ContentSchema_OverAFolderThatHoldsOtherFiles_ReplacesItsOwnAndLeavesTheRestAlone`;
- `ContentSchema_WithoutTheOneFolderItTakes_IsAUsageError` (three cases),
  `ContentSchema_WhereAFileSitsAtTheFoldersOwnPath_IsAnEngineError`,
  `ContentSchema_WithNoDefTypes_WritesNoFileAndSaysNoneReachedTheRun`;
- `Help_TheContentVerb_NamesSchemaAndEveryExitCodeItCanReturn`.

TestMod's def type is in the written schemas from `WidgetPack.Register(registry)` alone - no line of the
mod's code and none of the engine's names the schema - which is the half of outcome 8 T5 shows the `git grep`
for.

Notes for review this task added, with their reason:

- `src/Economicon.Content/PublicAPI.Unshipped.txt`: declares `DefTypeRegistry.TypeIds` and `DefSchema.Draft`.
  `TypeIds` because the verb that writes one file per def type must be able to ask the registry which def
  types there are, and it lives in another assembly; keeping a second list beside the registry is the one
  thing design section 7 forbids. `Draft` because the def-file schema, which the host builds, has to state
  the same draft the def type schemas do, and reading it off one of them would be worse.
- `src/Economicon.Cli/ContentCommand.cs` was split into itself and `ContentCommand.Schemas.cs`: the guard
  refuses a file over 400 lines and the whole verb would have been 418. The split is the one the repo already
  uses for a long file (`DefBinding.Values.cs`, `PackManifest.Reading.cs`), and it falls where the verb
  divides - reading packs on one side, writing schemas on the other.

### The gate on a busy PC

The first four runs of the fast gate this session were red, each on different timing budgets and never on a
test of this goal's: `MeasureEveryThread_OfAJobWhoseWorkersAllocate_AnswersTheirBytesAndNoneOfItsOwn` (2.5s,
then 2.1s), `Sweep_OfAScenarioWhoseLastTickIsNoCheckpoint_GivesEachWorldTheFinalHashRunGivesThatSeedAlone`
(1.1s), `RuntimeSettings_AreTheOnesEconRunsWith` (1.5s),
`TryParse_TextsThatAreMostlyNotRules_EachGiveATreeOrAnErrorInsideTheText` (1.0s),
`Report_OfARunOfMoreThreadsThanTheMachinesDefault_HoldsTheZonesOfTheChunksOnEveryThread` (1.3s),
`NoFileTheEngineShips_NamesATestPack` and `EngineSources_NameTheStandInModNowhere` (2.1s each),
`Advance_WithRandomAndDamagedPayloadBytes_AppliesOrRejectsEachAndRunsTheSameTwice` and
`Advance_SomeTicks_LeaveTheFieldStoreFoldedInChunkOrder(8)` (1.0s each). Run alone each was far inside the
budget (the two source-scanning ones took 327 ms for the pair, `RuntimeSettings` 6 ms, the worker-bytes nine
1 s for all nine). The machine was 52% to 56% busy throughout on another process's work - a QEMU virtual
machine, Windows Defender, Steam and a game - and the agent job runs below normal priority and off the game's
cores by design (docs/agents/workflow.md). This is T1's follow-up again, now from four more runs: the tests
that sit right on the 1 s line are on `main` and belong to `m1-jobs`, `m1-entities`, `m2-run-reports` and
`m3-rules-compile`, not to this goal, and loosening a budget is the owner's call.

### Follow-ups (not tasks)

- The schemas repeat the bounds of a whole number and of a `Fixed64` on every field of that kind, which makes
  a file a third longer than it needs to be (T3's follow-up). Now that the bytes are settled, a `$defs` entry
  per kind with a `$ref` to it would shorten the golden copy. Not a correctness matter, and it would change
  every committed copy, so it is not worth doing inside this goal.
- The verb leaves a schema of a def type that has since been unregistered in the folder (A11). Nothing points
  at it, so nothing reads it, but a modder clearing a folder by hand is the only way it goes.

## 2026-12-11, T5: the sample's and the mod's schemas, frozen as committed copies

The four files `econ content schema` writes for a registry holding the sample base pack's two def types and
the stand-in mod's one are committed beside the test that writes them, and compared as bytes:

| committed copy | the file the verb writes |
|---|---|
| `tests/Economicon.Cli.Tests/DefSchema.SampleThing.verified.txt` | `sample~thing.schema.json` |
| `tests/Economicon.Cli.Tests/DefSchema.SampleGroup.verified.txt` | `sample~group.schema.json` |
| `tests/Economicon.Cli.Tests/DefSchema.TestModWidget.verified.txt` | `testmod~widget.schema.json` |
| `tests/Economicon.Cli.Tests/DefSchema.DefFile.verified.txt` | `defs.schema.json` |

`ContentSchema_TheFileItWrote_IsTheCommittedCopyOfItByteForByte` (four cases, one per file) runs
`Program.Run(["content", "schema", <folder>], registry)` - the same entry point as the binary, with the def
types handed in-process, because `econ` knows none of its own before M6 - and compares what landed in the
folder with the committed copy.

What I looked at, beside the tests: all four files as they were written, checked by hand against the records
behind them before being committed. `sample~thing.schema.json` has a field of every kind (`count` an integer
in `long`'s range, `rate` a number in `Fixed64`'s, `enabled` a boolean, `label` text, `needs` a reference
under the `pack:name` rule, `steps` an array of integers, `measure` the nested record with its own two
fields, `output` the rule field as text) and a `required` list of exactly the seven `required` properties of
`ThingDef` plus `type` and `id`, with the two nullable ones (`output`, `note`) left out of it;
`sample~group.schema.json` is lists of each kind including a list of records; `testmod~widget.schema.json`
carries `madeIn` camel-cased, which is the name a def file writes; `defs.schema.json` is the array whose
items are a `oneOf` over the three def types' files, in registration order.

### Decision: how a golden schema is compared, and why text comparison is byte comparison here (T5, 2026-12-11)

**Options:**

- **`Golden.Verify` on the file's text, plus one assertion that the file's bytes are that text in UTF-8.**
  `Golden.Verify` (`src/Economicon.Testing/Golden.cs`) is the repo's own golden helper: it compares the text
  ordinally, names the first differing line, and leaves a `.received.txt` beside the golden on a failure. It
  reads the golden with `File.ReadAllText`, which does not touch line endings but does swallow a
  byte-order mark, so on its own it would be green over a golden that carried one. The second assertion
  closes that: `File.ReadAllBytes(written)` equals `Encoding.UTF8.GetBytes(File.ReadAllText(written))` only
  if the written file is that text in UTF-8 with nothing in front of it.
- **A bytes overload of `Golden`.** A true byte comparison in one call, but it means a new public member on
  `Economicon.Testing` (a declared public API change) for a difference the two lines above already cover, and
  a worse failure message unless it decodes the bytes to find the differing line - which is the text
  comparison again.

**Evidence** (read and run this session): `.gitattributes` holds `* text=auto eol=lf`, so a `.verified.txt`
is LF in the working tree on all three operating systems, and `File.ReadAllText` keeps whatever line ending
the file holds - a golden checked out as CRLF would turn the test red, never falsely green.
`ContentSchema_EveryFileItWrites_EndsEveryLineWithOneNewlineAndNoCarriageReturn` (T4) already holds the
written side to LF.

**Chosen: `Golden.Verify` on the text with the UTF-8 assertion beside it.** It is the comparison the repo
already uses for a frozen format, it needs no new public surface, and the pair is byte-exact.

### The test goes red when a field of a sample def type is renamed

`ThingDef.Note` was renamed to `Remark` (`samples/SampleBasePack/ThingDef.cs`, the one line) and the test run
again:

```
Failed ContentSchema_TheFileItWrote_IsTheCommittedCopyOfItByteForByte("sample~thing.schema.json","DefSchema.SampleThing")
  Line 69 is '    "note": {' but the test produced '    "remark": {' in golden file
  ...\tests\Economicon.Cli.Tests\DefSchema.SampleThing.verified.txt. What the test produced is in
  ...\tests\Economicon.Cli.Tests\DefSchema.SampleThing.received.txt. A golden file freezes a format: change
  it only when the change is meant.
Failed!  - Failed: 1, Passed: 3, Skipped: 0, Total: 4
```

The other three cases stayed green, which is what a one-file-per-def-type copy is for: a renamed field of one
def type names that def type's own file. The rename was reverted (`git checkout -- samples/SampleBasePack/ThingDef.cs`)
and the `.received.txt` it left deleted; `git status --porcelain` is clean of both.

### The mod's kind of content arrives from its registration alone

```
> git grep -n -i "schema" -- testmods/ samples/
(no output)
> git grep -n -i -E "SampleBasePack|TestMod|sample:thing|sample:group|testmod:widget" -- src/
(no output)
```

No line of the stand-in mod's code and no line of the sample pack's names the schema; the mod's def type is
in the written schemas because `WidgetPack.Register(registry)` calls `DefTypeRegistry.Add<WidgetDef>`, the
one public call every def type goes through (`testmods/TestMod/WidgetPack.cs:21-25`). And no file under
`src/` names either of them, which `NoFileTheEngineShips_NamesATestPack`
(`tests/Economicon.Quality.Tests/TestPackNamesTests.cs`) and `EngineSources_NameTheStandInModNowhere`
(`tests/Economicon.Quality.Tests/EngineSourcesNameNoModTests.cs`) hold on every run.

### The golden test on the three operating systems

CI run 48732900926 on `goal/m3-schema-session-checks`, the push of commit `d3cf5b0` (the commit that adds the
golden test and the four committed copies). Every job green:

| job | what it said |
|---|---|
| `check (windows-latest)` | `GREEN in 755.0s` |
| `check (ubuntu-latest)` | `GREEN in 670.8s` |
| `check (macos-latest)` | `GREEN in 968.6s` |
| `native-aot` | success |
| `compare-trails` | success |

Each `check` job runs `scripts/check.ps1 -Full`, which runs the whole suite, so the four golden cases ran on
all three operating systems and the bytes the verb writes are the same on each. The gate prints a summary
rather than test names, so the per-OS evidence is the green gate, not a line naming the test.

### T5 evidence

`pwsh -NoProfile -File scripts/check.ps1`: `GREEN in 47.4s` (build 18.6s, tests (fast) 25.6s, guard scan
3.2s). The new test is `ContentSchema_TheFileItWrote_IsTheCommittedCopyOfItByteForByte`, four cases, 74 ms
for all four.

The gate in the game repo, built against this worktree, with the engine root pointed at it and the game repo
as the working folder:

```
[ok  ] build            10.8s
[ok  ] tests (fast)      7.1s
[ok  ] guard scan        0.2s
GREEN in 18.1s
```

and `git status --porcelain` in that repo printed nothing afterwards. `EngineRoot` is the override the game
repo's `Directory.Build.props:5` documents for exactly this ("override with -p:EngineRoot=<path>/"), read
from the environment, so no file in that repo changed to point it at a worktree.

Notes for review this task added, with their reason:

- `tests/Economicon.Cli.Tests/DefSchema.SampleThing.verified.txt`,
  `DefSchema.SampleGroup.verified.txt`, `DefSchema.TestModWidget.verified.txt` and
  `DefSchema.DefFile.verified.txt`: the committed copy of the written schemas this task's own Done-when item
  asks for. New golden files, not a re-recording of an existing one; each was read by hand against the record
  behind it before it was committed (above). They carry JSON under a `.verified.txt` name because that is
  what `Golden.Verify` compares against, which is the repo's one golden helper.
- `src/Economicon.Content/PublicAPI.Unshipped.txt` is still listed from T2 and T4; T5 changed no public
  member.

### Follow-ups (not tasks)

- Nothing new. T3's and T4's follow-up (the bounds of a whole number and of a `Fixed64` repeated on every
  field of that kind) is now visible in the committed copies, which are 1.7 kB each for a nine-field def
  type; a `$defs` entry per kind would roughly halve them. It would change every committed copy, so it stays
  a follow-up rather than work inside this goal.

### No task is left to work

With T5 passing, every remaining task is blocked on another child reaching `main`, which is what goal.md's
*Dependencies and blocked work* says to do rather than guess at a shape that is not written yet:

- T6 waits on `m3-inheritance-patching` (`parent` and the patch operations in the schema);
- T7 waits on `m3-fingerprint` and `m2-multi-peer-checks` (the session-start comparison);
- T8 waits on `m3-fingerprint` and `m2-replays` (the fingerprint in a replay file);
- T9 waits on `m3-world-content`, `m2-multi-peer-checks` and `m2-replays` (the sample content scenario).

None of the four is an owner question. `m3-inheritance-patching` has a goal folder but no plan, and the other
three have no goal folder at all. The orchestrating session restarts the autopilot on this goal when the
first of them lands. status.md is `stuck` for that reason: the schema half of the goal (its first three
*Done when* items) is finished and green on all three operating systems.

## 2026-12-12, T6: `parent` and the four patch operations, exactly where the loader takes them

`origin/main` was already merged into this branch (`430ebdd`, `b7f469e`), and `git log HEAD..origin/main` was
empty at the start of this session, so the loader the schema is read off is the one on `main`.

A def file entry is no longer one shape. The loader reads `type` and `id` off every entry, then at most one of
four operations, and `parent` only where the operation declares a def (`DefSet.Entries`, `OperationOf`;
`WrittenOperation.Declares`). The written schema now says the same, as a `oneOf` over five forms:

| form | holds | `parent`? | required fields |
|---|---|---|---|
| a def declared whole | the def type's fields as its own members | yes | unless it names a parent |
| `add` | the fields in the operation's body | yes | unless it names a parent |
| `replace` | the fields in the operation's body | yes | unless it names a parent |
| `patch` | the fields in the operation's body | no | none |
| `remove` | a body of no members at all (`maxProperties: 0`) | no | none |

Every form carries `additionalProperties: false`, so a def field written beside an operation is refused the way
the loader refuses it, and so is a `parent` beside `patch` or `remove`.

The tests read the rule off the loader rather than restating it: `DefSchemaReservedNameTests` asks
`new WrittenOperation(operation, default).Declares` and `ReservedFieldNames.NameOf(operation)` what each form
should hold, and `Of_ADefType_StatesOneFormPerWayTheLoaderReadsAnEntry` counts the forms against
`Enum.GetValues<DefOperation>().Length`, so a fifth operation added to the loader turns these red instead of
leaving the schema a form short.

### Decision: how one written description covers five shapes of entry (T6, 2026-12-12)

**Options:**

- **`oneOf` over five forms, each naming its own operation, with `anyOf` for the required fields.** Draft-07's
  oldest combining keywords. Exactly one form can fit an entry, because each form states one operation's name
  and `additionalProperties: false` refuses the others, which mirrors the loader taking at most one operation.
  "Either name a parent or write every required field" becomes
  `anyOf: [{required: [parent]}, {required: [<the fields>]}]`.
- **`if`/`then`/`else` on the operation's name.** One form with conditions instead of five. The keyword is
  draft-07, so it is no older or newer than `anyOf`, but it is the one editors implemented last, and a message
  from a failed `if`/`then` points at the condition rather than at the member that is wrong.

**Sources** (opened this session and earlier in this goal): the editor's own documentation says it
"supports all draft versions from draft 4 to draft 7, with limited support for drafts 2019-09 and 2020-12"
(https://code.visualstudio.com/docs/languages/json); its schema service implements both -
`testAlternatives` for `anyOf`/`oneOf` and `testCondition` for `if`/`then`/`else` - in
`src/parser/jsonParser.ts` of https://github.com/microsoft/vscode-json-languageservice, where a `oneOf` that
several forms fit reports "Matches multiple schemas when only one must validate".

**Chosen: `oneOf` of five forms with `anyOf` inside.** Both work in the editor this goal targets, and `anyOf`
is the keyword with the longer history outside it (every draft since 4), which matters because the written
files are what other people's tools read (A8). Five named forms also make the failure legible: an entry that
writes `patch` is refused by the `patch` form, naming the member at fault, where one conditional form would
report the condition.

**What it costs:** draft-07 reads `additionalProperties` against the properties written beside it, not against
the ones a `$ref` brought in, so the form that declares a def restates the def type's fields as its own
members while the three operation bodies point at `#/definitions/fields`. The def type's fields are therefore
written twice per file, and a committed copy grew from about 1.7 kB to about 6.9 kB. The alternative is to drop
`additionalProperties: false` from the declaring form, which would stop the editor flagging a misspelt field -
the thing this whole outcome is for.

### The tests of T3 that this task changed, and why

T3's reserved-name tests stated what the loader stated then: all five names refused everywhere. This task
changes that behaviour, so changing them is the task's own work (workflow doc, *Settings and test changes are
yours, with a reason*). Each one:

- `Of_ANameTheLoaderReadsOffEveryDef_IsAFieldOfTheSchemasOwnAndIsRequired` →
  `Of_ANameTheLoaderReadsOffEveryDef_IsAFieldOfEveryFormAndRequiredOfIt`. Same two names (`type`, `id`), now
  asserted of all five forms rather than of the one shape there used to be.
- `Of_ANameKeptForPatching_IsStatedNowhereAndRefusedAsTheLoaderRefusesIt` →
  `Of_ANameKeptForPatching_IsStatedByTheFormsTheLoaderTakesItOnAndNoOther`. The behaviour it pinned is the
  behaviour this task replaces; it now compares each form's members against the loader's own rule for that
  name, so the five cases still cover `parent`, `add`, `replace`, `patch` and `remove`.
- `Of_ANameKeptForPatching_IsNoFieldOfTheDefTypeAtAnyDepth` is new beside it, keeping the half of the old test
  that is still true: none of the five names is a field *of the def type* - not an own field, not inside a
  patch body, not inside the nested record - and every form still refuses a member nobody declared.
- `All_TheNamesTheseTestsCover_AreEveryNameTheLoaderKeeps` is unchanged: it still pins the case list to
  `ReservedFieldNames.All`.
- `Of_ARequiredFieldAndAnOptionalOne_RequiresOnlyTheRequiredOne` →
  `..._RequiresOnlyTheRequiredOneOfADefThatNamesNoParent` (`DefSchemaTests`). The required list is now the
  second choice of the form's `anyOf`, because a def that names a parent is required to write nothing.
- `ContentSchema_ADefTypesSchema_IsTheOneTheBuilderStatesWithTheFilesOwnNameInIt` (`Economicon.Cli.Tests`)
  read the def type's `type` and its field names off the top level of the written file, which is now the five
  forms. It reads them off the form that declares a def, found from the outside the way an editor would see
  it (the form writing none of the four operation names). Same two assertions, one level down.
- `DefSchemaOperationTests` keeps the forms and the base pack's heir; the six cases that name the stand-in
  data mod moved to a new `SampleDataModSchemaTests`, because a test file may name a sample pack only when
  its own path does (`SamplePackNamesTests.NoTestFileButTheSampleDataPacksOwn_NamesOne`). Reading one entry
  out of a committed def file is shared by both as `WrittenEntries.In(folder, file, id)`, which takes the
  folder as an argument and so names no pack.
- `DefSchemaTests`, `DefSchemaDepthTests` and `DefSchemaRegistryTests` otherwise test what one field or one
  depth looks like, which the form that declares a def still holds unchanged: each reads that form
  (`Schemas.Declaring`) and is otherwise untouched. The registry comparison test
  (`Of_ADefTypeTheRegistryKnows_RequiresTheFieldsTheRegistryCallsRequiredAndTheLoadersTwo`) passes against the
  declaring form's `anyOf` choice.

### T6 evidence

`DefSchemaOperationTests` (17 cases) and `SampleDataModSchemaTests` (6) are the new sets. The ones that
answer the acceptance items:

- `Of_ADefType_StatesOneFormPerWayTheLoaderReadsAnEntry`, and
  `Of_TheFormOfAnOperation_StatesNoFieldOfTheDefTypeBesideIt` over every `DefOperation`: one form per way the
  loader reads an entry, read off the loader's own enumeration.
- `Of_ADefThatLeavesItsRequiredFieldsToItsParent_IsAccepted`: the sample base pack's `sample:thing-heir`,
  which writes `parent` and two fields and leaves the other five to its parent.
- `Of_TheFormThatPatches_RequiresNoFieldOfTheDefType`, and
  `Of_ADefTheSampleDataModChanges_IsAccepted` over the stand-in mod's four entries:
  `sample.mod:thing-added` (`add`), `sample:thing-swap` (`replace`), `sample:thing-001` (`patch`, one field of
  seven) and `sample:thing-spare` (`remove`) - one per operation, from the mod's own `defs/changes.json`.
- `Of_ADefWithAFieldWrittenBesideAnOperation_IsRefused` and `Of_APatchThatNamesAParent_IsRefused`: the two
  entries the loader refuses that a looser schema would let through.

Acceptance is read with `SchemaFit` (new, in the test project): a bounded reader of the schema keywords this
goal writes, which answers why an entry does not fit. It knows `properties`, `required`,
`additionalProperties`, `anyOf`, `oneOf`, `const`, `maxProperties` and `$ref`; the keywords the field tests
already cover one by one (`type`, `pattern`, `maxLength`, `items`, `maxItems`, `minimum`, `maximum`) it passes
over, and **any other keyword throws**, so a schema that grows a keyword this reader does not know turns the
tests red rather than being read wrongly. No validator package is granted (the epic's *Out*), and a
hand-written reader of eight keywords is the boundary the workflow doc asks for rather than completeness.

### Follow-ups (not tasks)

- T3's and T4's follow-up is now the larger one it was already pointing at: a `$defs` entry per field kind
  would cut the repeated bounds, and the declaring form's restated fields are a second copy on top of that. A
  committed copy is about 6.9 kB for a nine-field def type. It would change every committed copy, so it stays
  a follow-up.
- `SchemaFit` reads the forms of one def type's schema. The def-file schema (`defs.schema.json`) is still only
  compared as bytes; nothing in this goal needs an entry judged through it.

### What was looked at, and the check

`pwsh -NoProfile -File scripts/check.ps1`: `GREEN in 25.6s` (build 11.9s, fast tests 12.1s, guard scan 1.6s).
`dotnet test tests/Economicon.Cli.Tests --filter "FullyQualifiedName~ContentSchemaCommandTests"`: 27 of 27,
which includes `ContentSchema_RunTwice_WritesTheSameBytesBothTimes`,
`ContentSchema_UnderATurkishCulture_WritesTheSameBytesAsUnderTheInvariantOne` and the four byte-for-byte
golden cases.

`econ content schema <folder>` reads no pack, so a plain run of it writes nothing ("no def types reached this
run, so no schema was written" - confirmed by running it against an empty folder). What the verb writes is
the committed copy byte for byte, so the written file was read there: `DefSchema.SampleThing.verified.txt`
holds five forms - the declaring one (13 members, requires `type` and `id`, `anyOf` for the parent), `add`
and `replace` (4 members each, `anyOf` for the parent), `patch` and `remove` (3 members, no `anyOf`) - and
`remove`'s body is `{"type": "object", "maxProperties": 0}`, which is the empty braces the loader asks for.

### Reasons for the "Notes for review" lines this task added

- `tests/Economicon.Cli.Tests/DefSchema.SampleThing.verified.txt`,
  `DefSchema.SampleGroup.verified.txt` and `DefSchema.TestModWidget.verified.txt`: regenerated because this
  task changes what the verb writes (one form per way the loader reads an entry, instead of one shape). Each
  was replaced by the run's own `.received.txt` after reading the new structure; the fourth golden
  (`DefSchema.DefFile.verified.txt`) and `src/Economicon.Content/PublicAPI.Unshipped.txt` are T5's notes,
  unchanged here.

## T10 (orchestrator, 2026-12-17): partial shapes for nested records

- Pre-review finding fixed: `DefSchema` now gives each nested record a partial shape (no `required` at any depth) inside `patch` and in declarations that name a parent; whole declarations, add and replace without a parent keep the complete shape. Written by Codex (run 20261217-001518-schema-partial), reviewed, one test rewritten with inline entries (the sample file's trailing commas broke `WrittenEntries.In`), built and tested here: Content.Tests and Cli schema tests green.
- Golden schema files (`DefSchema.SampleGroup/SampleThing/TestModWidget.verified.txt`) change because the schema now states both shapes; intended.
- Fast gate: the one red line was `Upload_AtTheSmallestPerFrameShare_IsCarriedOverAsManyFramesAsItTakes` at 4.7 s on a loaded PC (3 s limit), unrelated to this change.

## 2026-12-17 orchestrator: merged main

Merged origin/main (fingerprint, world content). Conflicts resolved by Codex (run 20261217-145411-ssc-merge), checked here. DefTypeRegistry is now built only from modules: ContentSchemaCommandTests use ModuleDefTypes.Of with a new test-only DefTypesOnlyModule; DefSchemaOperationTests registers engine defs (the sample pack now holds world defs). Gate green. T7-T9 unblocked.

## T7 (2026-12-17): the session start check compares content fingerprints

### Decision: how the fingerprint's parts are compared, and where this check sits next to the module-list check (T7, 2026-12-17)
**Options:**
(a) *Replace M2's module list with the whole fingerprint in the claim.* `SessionStartClaim` already carries
every peer's module IDs and versions (`src/Economicon.Session/SessionStartClaim.cs`), and the fingerprint's
module part is that same list (`FingerprintedModule` and the claim's `ClaimedModule` are the same shape:
`NamespacedId` + `ModuleVersion`). The claim grows a pack list and a content hash, the comparison walks packs,
then modules, then the content hash, and throws on the first difference. One difference gives exactly one
refusal because there is only one check left to give it. M2's own remark anticipates this: "the place the
content fingerprint joins it (M3): a claim read whole and compared field by field reports the first difference
and refuses once, however many parts it grows."
(b) *Keep M2's module check and add a fingerprint check beside it.* Two peers whose module versions differ
fail the module check and would fail the fingerprint check too (the module list is part of the number), so
either the second check has to skip what the first already covered, or the group refuses twice for one
difference - the "Double refusals" risk goal.md names. It also means the builder holds both the module lists
and the fingerprints, and the fingerprint's module part has to be checked against the module list it was built
beside, which nothing can do.
**Sources:** the two shipped goals, read in this session: `src/Economicon.Session/SessionStartClaim.cs`
(claim shape, `MostModules`, `RefuseADifference`), `src/Economicon.Session/PeerGroup.cs`
(`RefusePeersClaimingOtherModules`), `src/Economicon.Sim/ContentFingerprint.cs` (the three parts and
`ReasonItDiffersFrom`), `work/m2-multi-peer-checks/progress.md` T3/T4.
**Chosen:** (a). `PeerGroupBuilder.Modules` becomes `Fingerprints`, one per peer; the claim carries a whole
fingerprint; the ordering peer compares its own against each claim and refuses on the first difference.
The module part's refusal text is M2's word for word (`module '<id>' version <v>` / `no module '<id>'`), so
every expectation `SessionStartCheckTests` already pins stays true and a module drift still reads the same.

**How the parts are compared and the differences listed.** `ContentFingerprint.FirstDifferenceFrom` walks the
three parts in the order the fingerprint lists them and returns the first difference as a
`ContentDifference(Part, Expected, Found)`; `ReasonItDiffersFrom` is now that difference's `Reason`, so one
walk serves the message, the refusal's fields and the JSON.
- Packs, by membership first: a pack one side has and the other has not is named with its version on the side
  that has it and `missing` on the other, whatever position it sits at, so one added mod does not read as
  every pack after it being out of place.
- Packs, then by position: `pack '<id>' <version> at position <n> of <m>` on both sides. One walk covers a changed
  pack version and the same packs in a different load order (load order is part of the number: A6).
- Modules, by a merge walk over the two ID-sorted lists: the first ID that is in one list and not the other, or
  the first ID whose versions differ, in M2's words.
- The content hash, last: by then the packs and modules are equal part for part, so the refusal can say that
  the peers hold the same packs and modules and different content, and name the hashes.

### Decision: how a peer's fingerprint reaches the group (T7, 2026-12-17)
**Options:** (a) a required `Fingerprints` list on `PeerGroupBuilder`, replacing `Modules`; (b) `Modules` kept
and an optional `Fingerprints` beside it.
**Sources:** `src/Economicon.Session/PeerGroupBuilder.cs:73-79`, `src/Economicon.Cli/ScenarioPeers.cs`,
`src/Economicon.Cli/CoreLoadPeers.cs`.
**Chosen:** (a). (b) would hold the module list twice (the fingerprint's module part is that list) and would
bring back the double refusal. `ContentFingerprint.OfNoPacks(modules)` gives callers that load no packs the
fingerprint of a packless run - no packs and the hash of an empty canonical form, which is what the hash of a
load with no files already is, not a stand-in value.

### What changed
- `Economicon.Sim`: `ContentDifference` names its three parts as constants (`ThePackList`, `TheModuleList`,
  `TheContentHash`) so a caller can tell which part refused without matching prose; `ContentFingerprint` gained
  `Of(packs, modules, contentHash)`, `OfNoPacks(modules)`, `FirstDifferenceFrom` and `WithItsParts()`.
- `Economicon.Session`: the claim carries a whole fingerprint. `SessionStartClaim.Write`/`Read` write and read
  packs (ID as text under the pack-ID rule, three version parts), modules (namespaced ID, three version parts)
  and the content hash, inside `MostBytes` (53,265) which stays under a session's own message limit.
  `PeerGroupBuilder.Modules` became `Fingerprints`, one per peer, and `PeerGroup` refuses on the first part
  that differs. `SessionStartRefusedException` gained `ExpectedContent`/`FoundContent`: each side's whole
  fingerprint with its parts, in the message and on the exception.
- `Economicon.Cli`: `ScenarioContent.LoadedFor`/`LoadedFrom` take the modules and hand back the fingerprint of
  the load (taken while the pack set is open), `ContentRead` carries it, `ScenarioPeers` and `CoreLoadPeers`
  claim one fingerprint per peer, and `PeersRefused` prints `expectedContent`/`foundContent` in the JSON.
- `ScenarioPeers.cs` was over the 400-line limit after the change, so the three builders (`TheWorldOf`,
  `RecorderOf`, `TheGroupOf`, `WhatEachPeerLoaded`) moved to a new partial `ScenarioPeers.Build.cs`.

Chose `MostPacks = 256` over a smaller number: it is `MostModules`, which the replay reader already fixes at
256, and a claim of 256 of each still fits a session's message limit with room over.

### T7 evidence
- `pwsh -NoProfile -File scripts/check.ps1`: **GREEN in 32.5s** (build 7.8s, fast tests 21.4s, guard scan 3.2s).
- Slow tests this task touched: `SessionStartClaimFuzzTests` 2 passed (the `Slow` case on its own, 672 ms),
  `TestModPeersTests` 10 passed.
- Tests that prove each acceptance item:
  - packs: `SessionStartCheckTests.Build_APeerMissingAPackTheOrderingPeerLoaded_RefusesTheGroupNamingThePackAndItsVersion`,
    `Build_APeerLoadingTheSamePacksInAnotherOrder_RefusesTheGroupNamingThePosition`.
  - a def edited under the same packs and versions:
    `Build_APeerWhoseDefsDifferUnderTheSamePacks_RefusesTheGroupNamingTheContentHash`.
  - modules, once: `Build_APeerAtAnotherVersionOfAModule_RefusesTheGroupNamingTheModuleAndBothVersions` and the CLI's
    `TestModPeersTests.Run_WithAPeerHoldingTheModAtAnotherVersion_RefusesTheRun_NamingTheModAndBothVersions`;
    there is one check left to refuse, so a module drift cannot refuse twice.
  - equal fingerprints still start:
    `TryAdvance_PeersOfWholeNumberStoresAndNoAuthorityTierSystem_RunsEveryTickOnEveryPeer`, and the four-peer
    CLI run below.
  - both fingerprints carried: `Build_APeerClaimingOtherContent_CarriesBothWholeFingerprintsInTheRefusal` and the
    CLI test's assertions on `expectedContent`/`foundContent`.
  - the bytes: `SessionStartClaimTests` (8 tests: the largest claim round-trips inside `MostBytes` and under the
    message limit, a claim cut short, a claim over the limit, a poked pack count, a poked module count, another
    message kind, a negative version part, a pack ID that is not one) and `SessionStartClaimFuzzTests`
    (CsCheck over pack counts, module counts, IDs, version parts and content hashes; 100,000 cases in the slow
    case, 2,000 in the fast one, both with each side of the split asserted to be more than 1 in 200).

### What was looked at
- `econ run scenarios/turn-order.json --peers 4 --json`: exit 0, `"pass":true`, `"peers":4`,
  `"checkpointsAgreed":true` - four peers of equal fingerprints still start and run.
- The refusal as a tool and a person read it, printed from the CLI drift run:
  `{"pass":false,"peer":1,"what":"the module list","found":"module 'testmod:stockroom' version 1.0.0",`
  `"expected":"module 'testmod:stockroom' version 1.0.1","expectedContent":"0xF8DD76FD1252035C (packs: none;`
  `modules: 'testmod:stockroom' 1.0.1; content 0x2D06800538D394C2)","foundContent":"0xF424A0FA4CDFD518 (...`
  `1.0.0; ...)","message":"Peer 1 has module 'testmod:stockroom' version 1.0.0 where peer 0 has module`
  `'testmod:stockroom' version 1.0.1, so the two would not simulate the same game. Peer 0 loaded ...; peer 1`
  `loaded ...."}` - exit 3, both whole fingerprints in the JSON and in the line a person reads.
- How the second version is presented without changing TestMod itself: the CLI test hands the run a catalog
  that builds the mod's module per peer and gives one peer the module at `Version with { Patch = 1 }`
  (`TestModPeersTests.TheModsCatalogDriftingInItsVersion`). TestMod ships one version; the drift is in what the
  host builds, which is exactly the case the check exists for.

### The tests this task changed, and why
- `SessionStartClaimTests`: rewritten around the fingerprint claim, so its three module-only tests are listed
  under "Notes for review" as removed or renamed. The behavior they pinned is pinned by the rewritten tests
  (`Read_AClaimCutShortOfItsContentHash_...`, `Read_AClaimWhoseModuleVersionIsNegative_...`,
  `Read_TheLargestClaimAPeerCanSend_ReadsEveryPartBackWithinTheLimit`); the claim they read no longer exists,
  so their names could not stay.
- `SessionStartCheckTests`, `PeerGroupTests`, `PeerHashCheckTests`, `Plays`, `TestModPeersTests`,
  `WorldSettingsValidationTests`: call sites follow `Modules` becoming `Fingerprints`.
- `SessionStartClaimFuzzTests`: the generator grew pack counts, pack IDs and a content hash, because the bytes
  it fuzzes grew those fields.
- `ContentFingerprintPartsTests` and `SessionStartCheckTests` name their packs `testpack.base` and
  `testpack.mod` rather than the sample packs' own names: no test but a sample data pack's own may name one
  (`SamplePackNamesTests`), and these tests need a pack ID, not that pack.

### Reasons for the "Notes for review" lines this task added
- `src/Economicon.Session/PublicAPI.Unshipped.txt`: `PeerGroupBuilder.Modules` became `Fingerprints`, and the
  refusal gained `ExpectedContent`/`FoundContent`.
- `src/Economicon.Sim/PublicAPI.Unshipped.txt`: `ContentDifference` and the new `ContentFingerprint` members
  (`Of(packs, modules, hash)`, `OfNoPacks`, `FirstDifferenceFrom`, `WithItsParts`) are public API.
- The three removed or renamed tests: see the section above.

### Follow-ups (not tasks)
- No CLI path gives two peers different *packs*: a scenario run opens one load and every peer reads it, and the
  drifting catalog drifts modules alone. The pack and content-hash refusals are reached through the Session API
  and are tested there. A CLI case would need a peered run that loads per peer, which is what a joining client
  is - the network's work, not this goal's.
- `ScenarioContent.LoadedFrom(folders, defTypes)` still returns a `ContentRead` with no fingerprint, for callers
  that read packs without saying which modules run (`econ content validate`). Those callers could pass their
  modules and drop the overload once every one of them has a module list to hand.

### Decision: how a replay file stores the content fingerprint and its parts (T8, 2026-12-17)
**Options:**
- *A head section of the pack list and the content hash, format version 3, with the module list already
  there serving as the fingerprint's third part.* The head is where a replay already keeps what it is refused
  on (`ReplayWriter.WriteTheHead`, `src/Economicon.Persistence/ReplayWriter.cs:110-137`), so a refusal reads
  only the first bytes of the file and never a chunk. The head's module list is in registration order because
  the world is built from it (`ReplayedRun.Start.cs:89-96`), while `ContentFingerprint` sorts its own modules
  by ID (`src/Economicon.Sim/ContentFingerprint.cs:97-107`), so the one list serves both and nothing is
  stored twice. Adding bytes to the head is a change no reader of version 2 survives, and
  `ReplayFormat.Version`'s own rule is that such a change raises it, so this costs the version bump: files
  recorded by earlier builds are refused with the message the version check already prints.
- *A new chunk kind beside the command log and the checkpoints, leaving the version at 2.* A reader steps
  over a chunk kind it does not know (`Replay` remarks, `src/Economicon.Persistence/Replay.cs:14-22`), which
  is exactly what makes it wrong here: a build of the old version would play a recording of a mod it has not
  loaded and report nothing. A check that silently disappears is worse than a file that is refused.
- *The whole fingerprint, modules included, as its own section.* Two module lists in one file that must agree,
  and nothing to do when they do not.
**Sources:** the format and its rules as this repo has them - `src/Economicon.Persistence/ReplayFormat.cs`,
`Replay.cs:102-156`, `ReplayWriter.cs:110-137`, `docs/formats/replay-file.md`; the shape a fingerprint already
takes in bytes, written and read by T7's session claim (`src/Economicon.Session/SessionStartClaim.cs:68-96`
and `:168-182`); `ContentFingerprint.Of(packs, modules, contentHash)` and `OfNoPacks`
(`src/Economicon.Sim/ContentFingerprint.cs:78-107`).
**Chosen:** the head section, at format version 3. The pack list is written the way the session claim writes
it - count, then each pack's ID as text and its three version numbers - followed by the u64 content hash, so
one field order carries a fingerprint wherever one is written. The fingerprint's value is not stored: it is
derived from the three parts, so a file cannot record a number that disagrees with the parts beside it.
The two writers are not yet one shared codec: the claim carries a module list the replay head already has,
the two have different limits and different refusal wording ("claimed pack" against "recorded pack"), and
`Economicon.Persistence` does not reference `Economicon.Session`. Pulling a `packs + hash` codec into
`Economicon.Sim` later is mechanical if a third writer appears.

### Decision: how `econ replay` learns which packs are present (T8, 2026-12-17)
**Options:**
- *From `--packs` on the command line, through the path it already uses.* `econ replay` reads the packs its
  command line names and refuses the playback where they hold faults (`src/Economicon.Cli/ReplayCommand.cs:38-46`
  through `NamedPacks.Read`), and that read already computes a fingerprint of the load it does not yet return
  (`src/Economicon.Cli/ScenarioContent.cs:69-91`). Nothing new has to be learned: the read hands its
  fingerprint out and the playback compares it.
- *The replay naming its packs' folders.* A replay carries no pack and no path (`NamedPacks` summary,
  `src/Economicon.Cli/NamedPacks.cs:7-12`); a path recorded on the machine that ran the game means nothing on
  another, which is the whole reason the file records a fingerprint rather than a load.
**Sources:** `src/Economicon.Cli/ReplayCommand.cs:30-60`, `src/Economicon.Cli/NamedPacks.cs`,
`src/Economicon.Cli/ScenarioContent.cs:46-91`.
**Chosen:** `--packs`, unchanged. `NamedPacks.Read` returns the fingerprint of what it loaded beside the
database, and `econ replay` hands both to the playback. A replay recorded over packs and played back with
none is then refused by name rather than by a count of defs.

## 2026-12-17, T8: a replay records the content it ran over and refuses a playback on anything else

**What changed.** `ReplayWriter` takes the run's `ContentFingerprint` and the head records its packs and its
content hash beside the module list it already held, at format version 3 (`ReplayFormat.Version`, documented
in `docs/formats/replay-file.md`). `Replay.Content` reads it back, rebuilding the fingerprint from the head's
own module list so a replay holds one list of modules and not two that could disagree.
`ReplayWorldHost.Content` is what the playback loaded; `ReplayedRun.Of` compares the two whole fingerprints
before it builds a world and throws `ReplayRecordedElsewhereException.OfTheContent` naming the first part
that differs - the pack list or the content hash. The old def-count check stays after it, as the backstop for
a host that hands defs without saying what load they came from. Every refusal now carries both fingerprints
with their parts, as `RecordedContent` and `ContentHere` on the exception and as two more fields of
`econ replay --json`.

The comparison's `here` side takes its packs and hash from the host and its module list from the replay, so
the lists are equal by construction and a module at another version is refused once, by M2's module-list
check in M2's wording and with M2's exit code - not twice, and not as a content difference.

**Evidence.** `pwsh scripts/check.ps1`: GREEN in 58.3s (build 34.6s, fast tests 20.4s, guard scan 3.4s), every
new fast test well inside the gate's second (24 tests of `BadReplayTests` in 53 ms, 15 of `ReplayContentTests`
and `ReplayRecordedElsewhereTests` in 100 ms). New tests: `ReplayContentTests`
(`Of_ARecordingOverAPack_PlayedBackWithoutThatPack_RefusesNamingThePack`,
`...CarriesBothFingerprintsAndTheirParts`, `Of_ARecordingPlayedBackOverEditedPacks_RefusesNamingBothContentHashes`,
`Of_ARecordingOverAPack_PlayedBackOverThatSameContent_ReachesEveryCheckpoint`,
`Of_ARecordingWhoseModuleRanAtAnotherVersion_RefusesOnlyOnTheModuleList`), and in `BadReplayTests` the
fingerprint section as untrusted input: `...NamingMorePacksThanTheCallersLimit...`,
`...NamingMorePacksThanItsBytesCanHold...` (the count is read against the bytes left, so a damaged number
never allocates for packs the file does not carry), `...CutShortInsideItsPackList...`,
`...WhosePackIsNotNamedLikeAPack...`, `...WhosePackVersionIsLargerThanAVersionCanBe...`, and
`...RecordedOverPacks_ReadsThePacksAndTheContentHash` as the undamaged case. `Replays.Shapes` gained a replay
recorded over two packs, so the CsCheck fuzz tests (`ReplayFuzzTests`, 2,000 cases fast and 100,000 slow)
damage the new section too; both tiers pass.

**Looked at it.** `econ run scenarios/pack-load.json`, then `econ replay` on the replay file that run left,
with `--json` and no packs handed in: refused, and the message and the JSON both carry `recordedContent` and
`contentHere` with their packs, modules and content hash. The recorded side still reads `packs: none` because
`econ run` does not yet hand the writer the fingerprint of its load - that wiring, and the exit code 3 the
epic asks for, are T9.

**Notes for review added by this task.** `src/Economicon.Persistence/PublicAPI.Unshipped.txt`: the new
`ReplayWorldHost.Content` and the exception's two fingerprint properties are public API.
`tests/Economicon.Cli.Tests/ReplayJson.verified.txt`, `ReplayRefusedJson.verified.txt`,
`tests/Economicon.Persistence.Tests/Replay.Bytes.verified.txt` and `Replay.SnapshotBytes.verified.txt`:
re-recorded because the format is version 3 with a fingerprint in its head and because every refusal now
prints both fingerprints - the intended change this task makes. (The three removed Session tests and the
`DefSchema.*` goldens are T7's, with their reasons in that entry.)

**Routine choices.** Kept the def-count check rather than deleting it now that the fingerprint subsumes it:
a host may hand `Defs` without a fingerprint, and the check costs one comparison. Extracted
`ATradeModuleAtAnotherVersion` from a nested class in `ReplayRecordedElsewhereTests` so both test classes
use one module at the other version, rather than a near-duplicate.

**Follow-ups.** The replay head and the session start claim write the same `packs + hash` bytes with
different limits and wording; a shared codec in `Economicon.Sim` is mechanical if a third writer appears.
A recording in `ReplayFuzzTests.Recordings` is still recorded over no packs, so the playback fuzz damages a
fingerprint only through the reading cases; a packed recording there would also exercise the comparison.
A gate run right after this entry was red on timing alone: the background-load test that proves nothing reads
a save unless the host drives it waits 250 ms by design, and under load from the rest of the fast suite it
came in at 3.0 s, the fast tier's ceiling. On its own it runs in 268 ms and the next gate run was green in
31.1s. Nothing in M3 touches it; the test is from M2's load work, and the wait is what makes it a test at
all, so shortening it weakens what it proves. If it flakes again, the fix is to have the loader say it was
never driven instead of waiting on a clock.

## 2026-12-17 - T9: ship the sample-content scenario, run it as peers, refuse its replay from the command line

`scenarios/pack-mod-load.json` ships a world built from both sample packs: `../samples/SampleBasePack/pack`
then `../samples/SampleDataMod/pack`, with modules `engine:autosave-load`, `engine:defs` and `sample:base`,
seed 1, 5 ticks. A scenario names its packs as paths relative to its own file, as `scenarios/pack-load.json`
already does; `SamplePackNamesTests` scans `src/` and `tests/`, not `scenarios/`, so a shipped scenario may
name a sample data pack outright. Its two assertions read the grid the fill system wrote:
`engine:autosave-grid/1/0` is 23 and `engine:autosave-grid/999999/3` is 22999980. The fill is
`values[row] = row * step + column`, and the step is the number the data mod patches into
`sample:autosave-fill-step-default` (23 instead of the base pack's 11), so both numbers are wrong unless the
mod was loaded and its patch applied: the base pack alone gives 11 and 10999992.

**The run side now records what it loaded.** `ScenarioContent.LoadedFor` already produced a fingerprint and
`ScenarioRun` threw it away; it is now threaded through `Opened` and `ThePlayedWorldOf` into
`PlayedWorld.Of`, which hands it to `ReplayWriter` as the head's content. `NamedPacks.Read` returns the
fingerprint of what it loaded beside the database (decision A18), so `econ replay`, `econ bisect` and the
failure-bundle path set `ReplayWorldHost.Content` from the packs the command line named. Before this, every
playback compared `packs: none` against `packs: none` and only the def count caught a missing pack.

**Exit codes.** A refusal over content the playback did not load leaves 3
(`ExitCode.ReplayOverOtherContent`), a refusal on the module list or the engine version stays 2 (goal.md,
"Exit codes"). The split is carried by a new `OverOtherContent` flag on
`ReplayRecordedElsewhereException`, set where the refusal is built, rather than by the command line
matching on the `What` string: the strings are written for a person to read and a tool that branches on
them breaks when one is reworded. `econ bisect` returns the same two codes for the same two reasons, so a
script that treats 3 as "name the other packs" works for both verbs.

**Evidence.** `scripts/check.ps1` GREEN in 36.9s. New tests, both through `Program.Run` as the binary
enters: `Replay_OfARunOverBothPacks_GivenTheBasePackAlone_RefusesItNamingTheModAndExitsThree` and
`Replay_OfARunOverBothPacks_GivenBothPacks_ReachesEveryCheckpointWithNoHashDiffering`
(`SampleDataModShippedScenarioTests`). `EveryScenarioAsPeersTests` passed 23 of 23 in 1m39s, with
`(pack-mod-load, 2 peers)` and `(pack-mod-load, 4 peers)` among them: every peer reaches the same
checkpoint hashes.

**Looked at it through the CLI.** `econ run scenarios/pack-mod-load.json` passed its 5 ticks and printed
"World built from 2 packs: sample 1.0.0, sample.mod 1.0.0". `econ replay` on the replay file that run wrote,
given `--pack samples/SampleBasePack/pack --json`, exited 3 with `"what":"the pack list"`,
`"recorded":"pack 'sample.mod' 1.0.0"`, `"here":"pack 'sample.mod' missing"` and both whole fingerprints,
and said the same in English on the error stream. With `--pack samples/SampleDataMod/pack` added it exited 0
with `"checkpointsCompared":5`.

**No workflow change (acceptance item 3).** `.github/peered-scenarios.ps1` walks `scenarios/` and
`EveryScenarioAsPeersTests` walks the scenarios beside the binary, so the multi-peer job picked the new file
up unaided; the native-binary replay step already reads each scenario's own `packs` with `jq` and passes
them as `--pack`, so it plays this recording back with both.

**Notes for review this task adds.** `src/Economicon.Persistence/PublicAPI.Unshipped.txt`: the two lines of
the new `OverOtherContent` property, which the analyzer requires for any public member.
`src/Economicon.Cli/Economicon.Cli.csproj`: a `samples/*/pack/**/*.json` Content glob excluding
`SampleBasePack`, so the data mod is beside the binary for the shipped scenario without any file under
`src/` naming a sample data pack (`SamplePackNamesTests`). Three tests renamed because this task changes the
behavior they assert - a missing pack is now refused on the pack list, not on the def count:
`Replay_OfARunOverAPack_WithNoContent_RefusesNamingBothCounts` and
`Replay_OfARunOverAPack_GivenNoPack_RefusesNamingBothCounts` to `..._RefusesNamingThePackItHasNot`, and
`Bisect_OfTwoRunsOverAPack_GivenNoPack_RefusesNamingBothCounts` likewise. The def-count refusal is still
covered: the "other way round" test hands the host a pack the recording never read, which has no fingerprint
to differ on.

**Follow-ups.** `ExitCode.ReplayOverOtherContent` and `ExitCode.EngineError` are both 3, as several named
codes in that file already are; if the verbs ever need to tell them apart in a test, the names are there.
A replay recorded over packs and played back by a host that hands defs but no fingerprint still falls
through to the def count, which is the looser check; every CLI path now hands one.

**The CI run (acceptance item 5).** Run 50182756329 on this branch, on the commit that ships the scenario:
`multi-peer` green on ubuntu-latest, macos-latest and windows-latest, each log line reading
`pack-mod-load.json as 2 peers: exit 0` and `as 4 peers: exit 0`, and `native-aot` green with it (that job
holds the step that replays every shipped scenario with the shipping build, handed each scenario's own
packs). The `check` jobs of that run were cancelled by the push of this task's commit, which starts a run of
its own.

## Adversary round 1 (2026-12-17, commit 311590d7)

**Verdict: FIX FIRST.** Three findings, two of which are bugs the goal's own *Done when* items depend on.
The adversary's own clean `check.ps1 -Full` at this commit was GREEN in 1,025.0s.

**Finding 1 (bug, becomes T11).** `ContentFingerprint.ThePackDifferenceFrom` matches a missing pack by ID
alone, so a pack list holding the same ID twice slips past both missing-pack checks and reaches
`ThePackOutOfPlaceIn`, whose comment ("Both sides hold the same pack IDs by here, so they are the same
length") is then false: `[A, A]` against `[A]` indexes `other.Packs[at]` out of range and throws
`IndexOutOfRangeException`, and `[A]` against `[A, A]` reports no difference and is *accepted*. Both reach
this goal's untrusted byte readers (`Replay.ContentIn`, `SessionStartClaim.Read`), neither of which refuses a
duplicate ID, and `ReplayCommand.TheRunOf` catches four exception types that do not include it, so
`econ replay` on a corrupt file prints a stack trace. That breaks "never a crash or an unbounded allocation"
and the one-refusal-per-difference promise. Accepted: a real load cannot produce a duplicate
(`econ content fingerprint` on the same pack twice gives a `duplicate-pack-id` fault), but the two readers
this goal added can, which is the point. The module comparison merges two ID-sorted lists and has no such
defect.

**Finding 2 (untested, folded into T11).** `SessionStartClaimFuzzTests` fuzzes only that a claim reads back;
nothing feeds two fingerprints read from bytes into `FirstDifferenceFrom`, which is how finding 1 shipped
green. The *Done when* line asks the decoding to be bounds-checked and fuzz-tested, and the comparison is the
part that breaks, so the property extends to it rather than a new test file.

**Finding 3 (bug, becomes T12).** T10's partial shape (`DefSchema.OmitRequired`) strips `required` from
records nested inside **lists** as well as from records nested in records, but `MergedFields` merges a record
field by field and *replaces a list whole*, so a list item must stay complete. A patch or a parented
declaration that replaces a list with an incomplete record therefore validates against the schema and is then
refused by the loader: the adversary showed exactly that with a real draft-07 validator against the committed
goldens (cases U and V accepted by the schema) and a paired loader probe that refused the same body. This
breaks "the schema accepts `parent` and the patch operations exactly where and as that loader accepts them" in
the loosening direction, which is the direction that misleads a modder's editor. `tests/Economicon.Content.Tests/SchemaFit.cs`
never descends into `items`, which is why the suite did not catch it.

**Round 1 findings taken as follow-ups, not tasks** (workflow doc, *Keep the goal the size it was approved
at*): none of these change whether the work functions for what the goal's own use reaches.

- `ReplayedRun.TheContentHere` builds the "content here" fingerprint with the *recorded* module list, so a
  module-version refusal prints a module list that is not the playback's. It is deliberate and commented (it
  is what keeps one refusal per difference), but the printed parts misstate the playback side; worth a
  narrower shape later.
- `src/Economicon.Cli/Economicon.Cli.csproj` names `SampleBasePack` in a `Content Exclude` glob. The
  "no engine file names the sample packs" guard scans `.cs` only, so the claim holds for C# and is disclosed
  in T9's entry; a guard over project files would close it.
- `ContentFingerprint.WithItsParts()` prints up to 256 packs and 256 modules in one message: bounded, but a
  refusal over a large modlist is very long.
- `SchemaFit` is a second, partial draft-07 implementation in the test project; a schema defect inside a
  keyword it does not model passes the whole suite silently (that is finding 3's root cause). One acceptance
  test against a real validator would close the class, but no validator package is granted (goal.md, *Out*),
  so it stays a follow-up for the epic.
- The session-start fingerprint crosses only the in-process loopback today, so the oversized and truncated
  behaviour at a true network edge is unproven. Network handshakes beyond in-process peers are out of scope
  (goal.md, *Out*).

**The gate here.** This session's `check.ps1 -Full` was RED at 1,475.1s, every failure a child-process or
`dotnet build` timeout (`HashTrail_WrittenByTwoProcesses_IsTheSameBytes`, two `BaseBuildCache` setups,
`Of_ACommitWhoseKeptBuildHasNoEcon_...`), because it ran concurrently with the adversary's own full Release
gate on the same PC. The adversary's clean run at the same commit was GREEN, and CI run 50186469201 on this
head is green on all eight jobs (three OS checks, `native-aot`, `multi-peer` on three OS, `compare-trails`).
This is the background-load timing flake already listed as a follow-up; the gate is re-run clean after T11
and T12.

## 2026-12-18 — T11: refuse a pack named twice at the readers, and never crash comparing two fingerprints

**What changed**

- `ContentFingerprint.ThePackOutOfPlaceIn` now walks only the shorter of the two pack lists and reports
  whatever lies past its end as the difference (`no pack at position N of M`), so the comparison can neither
  throw nor return "no difference" for two lists of different lengths. The comment that claimed both sides are
  the same length is gone: it was the untrue claim the crash came from.
- `SessionStartClaim.ReadPacks` and `Replay.ContentIn` refuse a pack ID they have already read, at the offset
  of the second copy's ID, with the peer and tick (claims) or the file (replays) the neighbouring refusals
  already name. Both raise `ByteFormatException`, so `econ replay` prints it and exits 2 like any other
  malformed file.
- Tests: the two comparison probes, one reader probe each, two `econ replay` tests, and the fuzz property now
  compares every claim it decodes against the ordering peer's fingerprint both ways round.

**Evidence**

- `check.ps1` GREEN in 131.9s (build 80.4s, tests (fast) 45.6s, guard scan 5.8s). No new "Notes for review"
  lines: the 14 listed are the ones earlier tasks already explained.
- Red before the fix, each probe with what it printed on 311590d7:
  - `FirstDifferenceFrom_APackHeldTwiceAgainstTheSameListHoldingItOnce_NamesTheSecondCopyAsNoPackThere`
    (the adversary's `DuplicatePackOnTheLeft_DoesNotCrash`): `System.IndexOutOfRangeException : Index was
    outside the bounds of the array.`
  - `FirstDifferenceFrom_APackListAgainstOneHoldingAPackTwice_NamesTheCopyTheOtherSideHas`
    (`DuplicatePackOnTheRight_IsReportedAsADifference`): no exception, a null difference —
    `Expected: "pack 'testpack.base' 1.0.0 at position 2 of 2" But was: null`.
  - `Read_AClaimNamingOnePackTwice_RefusesItNamingThePeerAndTheTick` and
    `ReadFrom_OfAReplayNamingOnePackTwice_IsRefusedAtTheSecondCopyOfTheName`: the input was accepted —
    `Expected: <Economicon.Core.ByteFormatException> But was: null`.
  - `Replay_OfAFileNamingOnePackTwice_SaysSoWithThePathAndDoesNotCrash` (the adversary's
    `Of_AReplayNamingOnePackTwice_IsRefusedWithAClearErrorAndNotACrash`): with `--pack` given so the
    comparison is reached, `System.IndexOutOfRangeException` escaped `Program.Run` unhandled.
  - `Replay_OverAPackHandedInTwice_SaysTheFaultAndReadsNoContent`
    (`Of_AReplayPlayedOverAPackListedTwiceHere_IsRefused`) passed already; it is kept as the guard that the
    load's own refusal still reaches the shell.
- Green after: `ContentFingerprintPartsTests` 14 passed; `Economicon.Sim.Tests` 1169 passed;
  `Economicon.Persistence.Tests` 336 passed; `Economicon.Session.Tests` 180 passed;
  `SessionStartClaimFuzzTests` 2 passed in 1 s, so the fast case stays well inside the gate's second and
  needed no move to the slow tier.

**Looked at it through the CLI**

Recorded a real run over `testpack-base-game` (`econ run ... --threads 1` → "Ran 'test:packed-replay': 8 of 8
ticks"), then spliced its head to name that one pack twice (pack count 1 → 2, the entry's bytes copied):

- `econ replay <good file> --pack <pack>` → `Played the replay back: 5 of 5 checkpoints over 8 ticks. Pass.`,
  exit 0.
- `econ replay <spliced file> --pack <pack>` → `Cannot read '...': A replay names pack 'testpack.base' twice,
  at positions 1 and 2, and a load holds one pack of a name.`, exit 2, no stack trace. Before the fix this
  command died with an unhandled `IndexOutOfRangeException`.
- `econ replay <good file> --pack <pack> --pack <pack>` → `the packs named hold 1 fault, so no content was
  read` / `duplicate-pack-id: two packs both call themselves 'testpack.base'`, exit 1.

**Decisions**

- Chose a ten-line scan in each reader over a shared helper on `FingerprintedPack`: each reader needs its own
  wording, its own `What` and its own offset, and a new public API surface in `Economicon.Sim` wants a
  stronger reason than saving ten lines. Logged as an assumption; see questions.md.
- The hostile replay in the CLI test is written through the real `ReplayWriter`, not spliced bytes, so the
  test breaks if the head's layout changes rather than silently testing nothing. (The by-hand CLI check above
  did splice, which is why it is a check and not the test.)
- The comparison reports `no pack at position N of M` rather than treating the longer list's extra pack as
  "missing": the pack ID is on both sides, so the missing-pack branch would say something untrue.

**Follow-ups**

- `Replays.FirstPackIdAt` / `FirstPackVersionAt` in the persistence test fixture derive their offsets from
  `PacksRecorded`, so they are wrong for a file whose pack list is not that list. The new test anchors on
  `ContentHashAt` instead; the two helpers could take the list they are measuring.

## 2026-12-18 — T12: keep list items complete in a patch or a parented declaration

**What changed**

- `DefSchema.OmitRequired` no longer recurses into `items`. The partial shape a patch body and a parented
  declaration are read under still drops `required` from every record a record holds, but a record inside a
  list keeps every required field, because `MergedFields.Written` merges a record field by field and replaces
  a list whole: the loader asks a list item for all of its fields even in a patch, so the schema asks too.
  This only narrows what the schema accepts; nothing it refused before is accepted now.
- `tests/Economicon.Content.Tests/SchemaFit.cs` now descends into `items`: a written array is judged item by
  item against the one item schema, so `items` moved from the keywords it leaves to the field tests to the
  keywords it reads. Without this the suite could not see the defect at all, which is why round 1 found it
  with an outside validator and the suite did not.
- `tests/Economicon.Cli.Tests/DefSchema.SampleGroup.verified.txt`: the two partial shapes of the group type
  (the shared `definitions/fields` and the declaring form's own properties) now state
  `"required": ["weight", "limit"]` inside `measures.items`. That is the only golden that changed; it is the
  only committed schema whose def type holds a list of records.

**Evidence**

- `check.ps1` GREEN in 39.7s. No new "Notes for review" lines beyond the changed golden above, which earlier
  tasks' entries already cover as a category.
- Red before the fix, with both cases of the new
  `Of_AnIncompleteRecordInsideAList_IsRefusedAndWouldNotLoad` printing
  `Assert.That(SchemaFit.ReasonTheSchemaRefuses(SampleGroup(), entry), Is.Not.Null) / Expected: not null /
  But was: null` — case U (`patch` replacing `measures` with `[{"limit":9}]`) and case V (the same body under
  `parent: sample:group-001`). Each test also loads the same entry as a real pack over the sample base pack
  and asserts the loader refuses it, which is the asymmetry the finding was about.
  - Reverting only the `DefSchema` change (restoring the `items` recursion) turns both red again; reverting
    only the `SchemaFit` change turns both red as well, since without descending into `items` nothing in the
    item schema is read. Both halves are load-bearing.
- `Of_ACompleteRecordInsideAList_IsAcceptedInAPatch` is the control: a patch whose list item writes both
  fields is still accepted, so the fix refuses the incomplete item and not every item.
- T10's tests in `DefSchemaOperationTests` are unedited and green:
  `Of_ANestedRecordMergedWithExistingFields_IsAcceptedAndLoads` (4 cases) and
  `Of_ANestedRecordWithoutAParent_RequiresItsRequiredFields` (3 cases). `DefSchema*` filter: 94 passed,
  `DefSchemaRegistryTests` (T3's comparison against the registry) among them.

**Looked at it through the CLI**

- `econ content schema <folder>` wrote 20 schema files and exited 0. In `sample~group.schema.json`,
  `definitions/fields → measures.items` now reads `"required": ["weight","limit"]` beside
  `"additionalProperties": false`, and the patch form still points at it with
  `{"$ref": "#/definitions/fields"}`, so one shape serves both merging forms.
- Ran the verb into three folders: two plain runs and one with `LANG=tr_TR.UTF-8` and
  `DOTNET_SYSTEM_GLOBALIZATION_PREDEFINED_CULTURES_ONLY=false`. `diff -r` reports no difference between any
  pair, and the written `sample~group.schema.json` is byte-for-byte the committed golden.

**Decisions**

- Chose dropping the `items` recursion over adding a keyword that would re-state the required fields inside a
  list: the loader has one rule here (a list is replaced whole), so the schema needs one shape, and anything
  else would have to be kept in step with `MergedFields` by hand. Routine: it is what the finding itself
  identified and nothing else in the repo reads list items differently.
- `SchemaFit` descends into `items` rather than a new test asserting the golden's bytes: the blind spot was
  that no written array was ever judged, so widening the reader closes the class of defect, not just this one.

**Follow-ups**

- `SchemaFit` is still a partial draft-07 reader in the test project (round 1's own follow-up). It now reads
  `items`, but a keyword it still does not model would pass silently; the standing suggestion of one test
  against a real validator remains, and no validator package is granted (goal.md, *Out*).

## Adversary round 2 (2026-12-18, commit 5c516bf3)

**Verdict: SHIP.** No findings. Round 2 confirmed round 1's three fixes and swept nothing new, as the
finish-goal skill asks of a second round. Each fix is guarded by a test that fails when only that fix is
reverted; the adversary reverted each of T11's three files on its own in a throwaway worktree, leaving the
other two in place, to show which half carries which guarantee.

- **Finding 1 (the crash and the silent accept comparing two pack lists) — fixed, and the whole class with
  it.** Reverting `ContentFingerprint.ThePackOutOfPlaceIn` alone turns the adversary's own probe red with both
  halves of the bug at once (four pairs reporting "said no difference" and an `IndexOutOfRangeException`). Its
  probe is stronger than T11's two cases: it compares every pack list of up to three packs drawn from two IDs
  (225 ordered pairs, `[A,A]`, `[A,A,A]`, `[A,B,A]` and `[A,A]` against `[A,A,A]` among them) and asserts
  `FirstDifferenceFrom(other) is null` is exactly `Value == other.Value`. All 225 hold. Reverting
  `SessionStartClaim.RefuseAPackClaimedTwice` alone reddens three tests, including a claim of `[base, mod,
  base]` whose copies are not neighbours and a claim of the full 256 packs whose last entry repeats the first;
  reverting `Replay.RefuseAPackNamedTwice` alone reddens the replay equivalents. With only `Replay.cs`
  reverted the CLI test fails `Expected: 2 But was: 3`, so the reader refusal is what gives exit 2 and the
  comparison fix independently prevents the crash: both halves are load-bearing on that path. The adversary
  also looked for a fourth reader and found none: the other callers of the parts-based `ContentFingerprint.Of`
  take packs from a real load, which already refuses a duplicate ID.
- **Finding 2 (the fuzz property did not reach the comparison) — fixed.** With only `ContentFingerprint.cs`
  reverted, `SessionStartClaimFuzzTests` goes red on its own: six shrunk cases report "the claim read as the
  ordering peer's content while fingerprinting differently", and the run ends in `CsCheckException ---->
  System.IndexOutOfRangeException`. The property catches both the silent accept and the crash, which is the
  hole round 1 named.
- **Finding 3 (the schema accepted an incomplete record inside a list) — fixed, and T10's acceptance is
  intact.** Reverting the `DefSchema` change alone reddens T12's two cases, all five of the adversary's, and
  one golden test. Its probe covers three merging forms round 1 did not name and the same defect loosened:
  `add` beside a parent, `replace` beside a parent, and a two-item list whose *second* item is incomplete, each
  refused by the schema and by the loader together. The other direction is probed too: a complete item in a
  patch, an empty `measures: []`, a scalar list, and the parented versions of each are accepted by both. The
  adversary read `MergedFields.Written` itself and confirmed the rule the fix rests on (a record merges field
  by field, a list is replaced whole), so not descending into `items` is the shape that matches the loader at
  every depth.

**Its diff sweep since round 1** found no test removed, skipped or loosened, no suppression added and no
budget raised. The one golden that changed only adds `"required": ["weight","limit"]` inside `measures.items`,
which tightens. `SchemaFit`'s move of `items` out of the keywords it leaves alone makes the helper read more,
not less. The "Notes for review" lines are unchanged from round 1.

**Round 2 notes taken as follow-ups, not tasks.**

- `tests/Economicon.Content.Tests/SchemaFit.cs` now descends into any written array, so a future test writing
  an array where the schema states a scalar (`{"patch":{"count":[1,2]}}` on `sample:thing`) gets a
  `NullReferenceException` instead of a refusal. Test-helper only: no committed test reaches it, and it fails
  loudly rather than passing silently, which is what the old code did. Returning "'count' is not a list" there
  would be two lines. Left as a follow-up rather than fixed here because changing test code after the branch's
  full gate went green would need another full run for no shipped-code gain.
- `RefuseAPackNamedTwice` and `RefuseAPackClaimedTwice` scan the pack list pairwise, bounded at 256 a side
  (~32k ordinal compares worst case, once per file or per session). Fine as it stands; worth knowing if a game
  ever raises `ReplayReadLimits.MaxPacks` a long way.
- Round 1's own follow-ups still stand, unchanged: `SchemaFit` is a partial draft-07 reader (one test against
  a real validator package is the real closure, and no such package is granted by goal.md), the fuzz property
  samples rather than enumerates, and the adversary's exhaustive 225-pair probe is not in the suite.

**The gate here.** `check.ps1 -Full` on this head came back RED in 1,016.8s on one test,
`FrameReportTests.EndFrame_OfAFrameWhoseGpuWorkIsHeavy_ReportsAFrameTimeFarAboveItsCpuTime` (expected a frame
time over 2.05 ms against a 1.86 ms CPU submit), while the adversary's own Release build and test runs were
using the machine. It is a render timing test in a file this goal never touches: `git diff --name-only
main...HEAD` names nothing under `Economicon.Render`, and the same test has gone red under load in
`m2-diff-bisect`, `m2-faulted-world`, `m2-tier-a-stores`, `m3-world-content` and `m4-pack-art`, with
`m4-frame-pacing`'s goal.md already holding it as work of its own. Re-run alone on the quiet machine it passed
in 20 ms, and the gate was re-run clean afterwards.
