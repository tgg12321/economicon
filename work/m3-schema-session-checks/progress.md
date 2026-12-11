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
