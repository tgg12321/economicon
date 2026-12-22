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

## 2026-12-22 — T1

### Decision: how a widget resolves a bound name once and reads its value every frame (T1, 2026-12-22)

**Options:**

- **Two generated switches (chosen).** `TryPropertyNamed(string name, out int property)` is a `switch` over
  string constants, called once when a widget binds; `KindOf(int property)` and `Whole(int property)` are
  `switch`es over the index, called per frame. Roslyn lowers a string switch of 7 or more labels to a
  hash-based jump table (`SwitchStringJumpTableEmitter.ShouldGenerateHashTableSwitch`: "Generate hash table
  based string switch jump table if we have at least 7 case labels. Otherwise emit direct string comparisons
  with each case label constant"), and from the same source a length-then-character bucketing is used instead
  when every bucket holds at most 5 strings (`LengthBasedStringSwitchData`). Both are compiler work: nothing
  is allocated and no table is built at run time. Measured here (below): 1.7 ns a read, 1.5 ns a resolve, 0
  bytes. Generated source for 8 properties: 27 lines, 981 characters.
- **A generated table of entries plus function pointers.** A `static readonly` array of
  `(string Name, ColumnKind Kind, delegate*<T, long> Read)` entries; resolve scans the names, read calls
  through the pointer. Measured: 1.4 ns a read (0.3 ns better, inside this PC's noise with the owner's game
  running), 13 ns a resolve (8x worse, because a scan compares names one by one). Needs `unsafe` on the
  generated type, builds a static array at type load, and the generated source is 39 lines, 1351 characters
  for the same 8 properties — 31% more.
- **Generated per-property accessor methods only** (what the prior art generates: `DotNetExtended.NoReflection`
  emits a `ReadOnlySpan<char>` switch that checks length then `SequenceEqual`; `Kros.SourceGenerators`
  `PropertyAccessorsGenerator`, `Shiny.Reflector` and `Wen.Property.Generator` emit a name-keyed accessor).
  Rejected without measuring: a widget would hold a name and pay the name lookup every frame, which the goal
  forbids ("nothing allocated or looked up by string per frame").

**Sources:**

- `https://source.dot.net/Microsoft.CodeAnalysis/CodeGen/SwitchStringJumpTableEmitter.cs.html` —
  `ShouldGenerateHashTableSwitch(int labelsCount) => labelsCount >= 7`; buckets dispatch through an integral
  jump table on the key hash and end in direct string comparisons. No run-time allocation.
- `https://source.dot.net/Microsoft.CodeAnalysis.CSharp/BoundTree/LengthBasedStringSwitchData.cs.html` —
  "first bucketing on Length, then bucketing on a character position selected by heuristic, and finally
  switching to exact string"; used when the hash-table heuristic holds and no bucket exceeds 5 candidates.
- Own experiment, a scratch Release console over 8 properties on the owner's PC with other programs active
  (the scratch project is not committed):

  ```
  read, switch over index:    84 ms / 50,000,000 reads   (~1.7 ns)
  read, function pointers:    69 ms / 50,000,000 reads   (~1.4 ns)
  resolve, switch over name:   3 ms /  2,000,000 resolves (~1.5 ns)
  resolve, scan of names:     26 ms /  2,000,000 resolves (~13 ns)
  bytes allocated by all four: 0
  ```

**Chosen:** the two switches. Per-frame cost is the same within this PC's noise, the generated source is a
third smaller and holds no `unsafe` and no static array, and resolving a name — which a screen does for every
bound widget when it opens — is eight times faster. Nothing is allocated either way, so the smaller, safer
source wins. Real numbers on a quiet PC are T9's, which holds every timing in this goal.

### T1 — the view-model attribute and generator spike (2026-12-22)

**What changed.** `[ViewModel]` and `[Bound]` in `Economicon.UI`, and `ViewModelGenerator` in
`Economicon.Analyzers`, which writes one partial-type file per marked class holding four members:
`TryPropertyNamed(string, out int)`, `KindOf(int)`, `Whole(int)` and `TryCommandNamed(string, out int)`.
Shape and emission follow `ByteFormatGenerator` exactly — `ForAttributeWithMetadataName`, a `Select` that
returns two strings, a `SelectMany` for refusals, emission through `PartialTypeSource` — so caching holds by
value equality and nothing a compilation owns crosses a generator run. One refusal, `ECON0130`, for a
declaration the build cannot write into (generic, not partial, or a non-partial type around it).

**Evidence.**

- `pwsh -NoProfile -File scripts/check.ps1`: `GREEN in 69.5s`.
- `tests/Economicon.UI.Tests/ViewModelTests.cs` (8 tests) reads all four generated members on a real marked
  class compiled into the test assembly, not through a generator harness:
  `TryPropertyNamed_TheNameOfABoundProperty_AnswersItsIndex`,
  `KindOf_TheIndexOfAWholeNumberProperty_AnswersWhole`,
  `Whole_TheIndexOfAWholeNumberProperty_AnswersTheValueTheViewModelHolds`,
  `TryCommandNamed_TheNameOfABoundCommand_AnswersItsIndex`, and
  `TryPropertyNamed_ANameNoBoundPropertyHas_AnswersNotFound` over `"Chill"`, `"warmth"` and `""` — false and
  -1, no throw.
- `tests/Economicon.Analyzers.Tests/ViewModelGeneratorTests.cs` (7) holds the golden
  (`ViewModelGenerator.WarmthView.verified.txt`), a written-source test that compiles a caller using all four
  members, an assertion that the generated source names no floating-point type, reflection or dictionary, the
  tier-L determinism rules over the generated tree, nesting in partial types with no namespace, the
  `ECON0130` refusal, and no file written when nothing is marked.
- `ViewModelGeneratorCachingTests.cs` (4) proves adding an unrelated file leaves every output `Cached`, in the
  shape `ByteFormatGeneratorCachingTests` uses. Two marked classes plus one refused class give four outputs
  (the `Select` runs once per marked class, including the refused one; the `SelectMany` adds the refusal), and
  a fifth test shows `[Cached, Modified]` when a bound property is added to one of them.

**No trim or AOT warning.** `quality/Economicon.props` sets `IsAotCompatible` and `TreatWarningsAsErrors` for
every project including tests, so the trim, single-file and AOT analyzers run over the generated code in
`Economicon.UI.Tests` as build errors. The green build is the proof; T6 repeats it on a published assembly.

**Gate wall time (criterion 4).** Before the generator existed: `GREEN in 58.8s` (build 12.1s, fast tests
44.0s, guard 2.7s, other programs 22% of the PC). After, warm: `GREEN in 69.5s` (build 15.6s, tests 50.9s,
guard 2.9s, other programs 36%). A second warm run came in at 84.4s with the PC 43% busy, and the first run
after the change at 132.4s because touching `Economicon.Analyzers` rebuilds every project. The spread is the
owner's games, not the generator: the fast-test 3s limit was "not judged" in every run for the same reason.
Seconds of gate time are not worth a task (workflow doc), so nothing was done about it.

**Notes for review, and why.**

- `src/Economicon.UI/PublicAPI.Unshipped.txt` — the two attributes are the goal's mod-facing surface; a mod
  marks its own view models with them.
- `tests/Economicon.Analyzers.Tests/ViewModelGenerator.WarmthView.verified.txt` — new golden, the first record
  of what the generator writes; nothing was re-recorded.
- `src/Economicon.Analyzers/AnalyzerReleases.Unshipped.md` — `ECON0130` under a new `ViewModel` category;
  RS2000 is a build error for a rule ID that is not tracked.
- `tests/Economicon.Analyzers.Tests/CompilerWarmUp.cs` — `RunEveryRuleAndBothGeneratorsOnce` renamed to
  `RunEveryRuleAndEveryGeneratorOnce` because there are now three generators, and a warm-up run of
  `ViewModelGenerator` added so the first real generator test does not pay Roslyn's first-compilation cost.
- `tests/Economicon.Analyzers.Tests/Economicon.Analyzers.Tests.csproj` — a project reference to
  `Economicon.UI`, so the in-memory test compilations can see `[ViewModel]`, `[Bound]` and `ColumnKind`
  instead of a copy of them.

**Looked at, beyond the tests.** T1 adds no CLI surface, so the thing to look at is the generated source
itself: the golden file is the whole file the build writes, read line by line, and `WarmthView` in
`Economicon.UI.Tests` is a real marked class whose generated members the test assembly calls. Both switches
are there as designed — strings only in `Try…Named`, a bare integer switch in `KindOf` and `Whole`, no
dictionary, no reflection, no allocation. `econ` has no view-model verb until T8.

**Follow-ups (not tasks).**

- A bound property whose type is not `long` is silently left out of the lookup; a bound indexer or a write-only
  property would generate code that does not compile. T3 owns both refusals.
- `Whole` is generated even when a view model has no whole-number property, as a switch with only the throw.
  Harmless; T2 replaces this method set when the other kinds arrive.
- goal.md's "names in code are the names in files" allows an attribute argument giving another name; T1's
  attributes take none. T2 generates the full lookup and is where that argument belongs.
- **A flake in `econ serve`, unrelated to T1, with its cause found.** Twice in this session the gate went red
  on a busy PC (26% and 60% of the machine used by other agents' builds) at
  `DecimalQueryTests.Inspect_OfASnapshotOfDecimalStateAsText_PrintsTheSameDigits` and then at
  `ServedQueryTests` "a row the store has not", both in `StopAndWaitFor`: `host:stop` exited 3 with "Unable to
  read beyond the end of the stream". Each passes in isolation (3 passed, 298 ms) and the gate is green on the
  same commit. The message is `Stream.ReadExactly`'s, so the client read the response header and then hit the
  end of the stream: the answer was cut between its header and its content. `ServedWorld.EndTheConnections`
  (`src/Economicon.Cli/ServedWorld.cs:163`) gives a client thread `AnswerPatience` — 250 ms — to finish writing
  the answer it is on and then disposes its stream under it, and the thread it cuts off is the one writing the
  answer to `host:stop`, because running that request is what ends the serve. On a loaded PC 250 ms is not
  enough. The narrow fix is to give the one connection whose request stopped the world the full `EndPatience`
  (the host thread knows which `HandedOverRequest` set `_stopping`), leaving idle clients at 250 ms. Not done
  here: it is another lane's code, no *Done when* item of this goal needs it, and a test that fails when the
  fix is reverted needs a seam for a slow write that `ServedWorld` does not have today. Worth a task of its
  own — this test only holds on an idle PC, which the workflow says is wrong.
