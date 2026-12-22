# Progress

## Orchestrator note (2026-12-22): lanes beside this one, and no heavy performance runs
**Owner, 2026-12-22: no intensive performance runs for now, because other agents are using this PC.** Until a later
note lifts this:
- Do not run `econ bench` suites, soaks, full-size load scenarios or repeated 1440p timing runs, and record no
  baseline. Allocation tests, the fast check and short functional runs are fine.
- Build and test everything else. Put owner-PC timing acceptance in tasks of its own, last, and mark them blocked
  with "waits on the owner's PC being free for performance runs". That is a wait, not an owner question, and it
  never counts as passed: the budgets in goal.md stand unchanged.

**Owner, 2026-12-22: do not stop on an open choice.** Take the option you would recommend, log it in questions.md
as an assumption headed "Owner review:", and keep going. The guardrails (never weaken a check, budget or test;
process files) still stand.

Commits and pull requests carry no attribution lines.

Lanes run in parallel, five at a time on this PC. To keep merges clean:
- Only append lines to shared lists: scenario lists, public API files, `baselines.jsonl`, `.github/macos-gate.slnf`.
- Put a new bench scenario in its own partial file.
- `m5-layout-tree` is in final review and will reach `main` soon: put new UI types in new files. `m6-mod-loader` owns
  the pack manifest, `ModuleCatalog` and how `econ` finds modules. `m7-idle-rules` works in its own folder under
  `samples/`. `m4-sample` owns the sample scene.
- `m5-table-spike` is on `main`, so list properties can start at once. `m5-widgets` has not started: mark the tasks
  that bind widgets or a button blocked with "waits on m5-widgets reaching main".
- Two full gates at once have caused a false red: before `check.ps1 -Full`, look for another one running and wait
  for it; if a timing limit fails while the PC is busy, re-run alone before treating it as a fault. Never loosen
  the limit. Group small commits into one push where you can: the hosted Mac machines are scarce.

## Planned 9 tasks (2026-12-22)

Nine rather than the six to eight the skill asks for, because three of the nine carry no engine behaviour of
their own and could not be folded into the others:

- **T3 (refusals)** is split from T2. goal.md's *Approach* names them in one step, but the full lookup (four
  kinds, indices, change versions, commands, list properties, a golden source and the caching test) already
  fills a task's five criteria, and the refusals add four more diagnostics with their release-notes entries,
  warm-up entries and line-position tests.
- **T7 and T8** wait on `m5-widgets`, which has not started (only `goal.md` exists under `work/m5-widgets/`).
  They are last but for the held measurement so the six unblocked tasks run first; each is marked
  `blocked_by` "waits on `m5-widgets` reaching main" as goal.md's *Dependencies* directs.
- **T9** is the held measurement: every timing on the owner's PC, the first baseline and registering
  `bind-load` in the `presentation` suite of `econ bench`. It is blocked for the orchestrator note's reason
  and for `m4-frame-bench`, never counted as passed, and goal.md's *Performance* allows the goal to finish
  and merge without it, with each held measurement listed as open in the summary.

What the plan rests on, read in this session:

- `m5-table-spike` is on `main`: `RowSource` with `ReportChanged` and per-row change counts,
  `TableWidget` over a `RowSource`, and a `WidgetTree` that so far holds tables only. List properties and the
  mod's bound table therefore need no wait, and T6 binds its table by constructing a `TableWidget` over the
  generated list property rather than through the by-name binding T7 adds.
- `ByteFormatGenerator`, `ByteFormatSource`, `ByteFormatRefusal`, `PartialTypeSource`,
  `ByteFormatGeneratorCachingTests` and `GeneratorRun` are the pattern T1 to T3 follow, down to holding a
  refusal as plain values so an edit elsewhere leaves every output cached.
- The trim and AOT analyzers are build errors in every project (`quality/Economicon.props`,
  `IsAotCompatible`), so "no trimming or AOT warning" is the ordinary build in T1; CI's `native-aot` job
  publishes `econ` with `PublishAot=true`, which T6 runs locally once a published assembly holds a generated
  view model.
- `SessionPort` holds `TryAdvance`, `Submit` and a read of `Tick` and has no per-tick hook, and
  `WorldEvent<T>.OutboundLastTick` is a span over a buffer the next closing tick replaces: T4 adds the
  callback and the buffer, and is listed with no dependency because it needs nothing this goal builds first.
- `HostFrameReport` already counts `RefusedOrders` and serialises to JSON, which is the path T6's counts and
  T4's overflow count join.
