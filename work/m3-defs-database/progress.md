# Progress

## Planned 8 tasks (2026-12-10)

goal.md's nine *Done when* items are the outcomes, copied verbatim into `plan.json`. The eight tasks follow
goal.md's *Approach* order, each a vertical slice that leaves the repo green:

| Task | Outcomes it closes |
|------|--------------------|
| T1 spike: layouts, index, slot order | 1, 3, 6 (the decisions they rest on) |
| T2 the database: slots and both lookups | 1, and the slots part of 5 |
| T3 stage (c): reference checks and errors | 2, and the cross-reference and error parts of 5 |
| T4 zero-allocation read, `defs-lookup` and its baseline | 3, 6 |
| T5 `content-load` and its baseline | 6 |
| T6 printing a def with each value's position | 4, and the printing part of 5 |
| T7 *waits:* dense IDs through M2's content-reference type | 7 |
| T8 *waits:* the ID table's content entries, printed | 8 |

Outcome 9 (*Gates*) has no task of its own: `finish-goal` confirms `scripts/check.ps1 -Full` and CI once, at
the end, and the `../tradegame-game` gate is already one of the slow quality tests the full check runs
(`tests/Economicon.Quality.Tests/GameOutsideTheSolutionTests.cs`), so a task for it would only re-run gates
(plan-goal, step 3).

T7 and T8 are `blocked_by` "waits on `m2-snapshots` reaching main": the content-reference and ID-table types
are not in `Economicon.Content` on `main` today (checked at plan time; no `ContentRef`, `IdTable`, `ContentId`
or `DenseId` type exists there). goal.md, *Dependencies and blocked work*, says that is a block and not an
owner question, so no question is parked and the other six tasks start at once.

### What `m3-defs-binding` left for this goal (read at plan time, so tasks use what shipped)

- `ContentLoad.Of(packs, defTypes, values, params ReadOnlySpan<ContentCheck> later)` runs the stages and
  already takes stages after binding; `ContentCheck` is `(ImmutableArray<BoundDef>, ICollection<ContentError>)`.
  A stage runs only when every earlier one found nothing, and a faulted load returns no defs.
- `BoundDef` carries `TypeId`, `Id`, `Where`, `Value` (the record instance) and `Fields`
  (`BoundField(string Path, ContentLocation Where)`, with `part.weight` and `steps[2]` paths) - which is what
  T6 prints from.
- `DefTypeRegistry` knows def types only through `Add<TDef>(typeId, metadata)`, and `DefFieldKind.Reference`
  is the unresolved `NamespacedId` field T3 and T7 resolve.
- `ContentErrorKind` ends at `rule-type` (49) and `ContentStage` at `Rules` (4); `ContentError.Names` and
  `StageNames` are indexed by those enums and are output a tool matches on.
- `econ content` has the verbs `validate`, `file` and `rules` with `--json`, `--limit` and `--skip`; def types
  reach it through `Program.Run(args, output, error, DefTypeRegistry?)`, which is how a test hands in the
  sample pack's and `TestMod`'s types in process until M6.
- `ContentReadLoad` is the `content-read` fixture T5 reuses: 20,000 defs of 4 types in one folder pack under
  the machine's temporary folder, written once and read by every pass.
- Baselines live one JSON line per scenario in `benchmarks/baselines.jsonl`; `Economicon.Testing.Allocation`
  `.Measure(warmUpRuns, measuredRuns, run)` is the allocation helper.

### Owner files the tasks will change, each with its reason here when it happens

`src/Economicon.Content/PublicAPI.Unshipped.txt` (T2 the database and its lookups, T6 the printing entry
points, T7 the content-reference members, T8 the table), and `benchmarks/baselines.jsonl` (T4 and T5, each a
first baseline for a new scenario, never a re-recording).

### Follow-ups noticed while planning

- None yet.
