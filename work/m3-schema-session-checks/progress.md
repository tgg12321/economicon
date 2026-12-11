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
