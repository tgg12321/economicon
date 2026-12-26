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

## 2026-12-22 — T2

### Decision: how a bound property's value is written so the change version can move with it (T2, 2026-12-22)

**Options:**

- **The generator implements each bound property as a partial property** (declaration in the hand-written
  class, implementation in the generated file) over its own backing field, so the setter writes the value and
  bumps the version in one place. C# 13 added partial properties; the implementing declaration repeats the
  accessibility and `partial` and must use an explicit backing field here, since the `field` contextual keyword
  is C# 14 and binds to a synthesized field the generator cannot also read for the comparison. Costs: the
  hand-written property must say `partial` and have no body, and a `[Bound]` property that forgets it is
  invisible to the lookup until T3 refuses it.
- **Generate a `SetPlace(string)` method per property** beside hand-written auto-properties. Nothing to
  remember in the view model, but presentation and game code then write values through a second vocabulary
  (`view.SetPlace(x)` rather than `view.Place = x`), and nothing stops a caller assigning the property direct
  and losing the version bump. A silently missed bump is exactly the bug the version exists to prevent.
- **Hand-written setters that bump the version themselves**, with the generator writing only the lookup. Every
  view model, including every mod's, repeats the comparison and the `unchecked` increment by hand; one that
  forgets shows stale values on screen with no test to catch it.

**Sources:** <https://learn.microsoft.com/en-us/dotnet/csharp/language-reference/keywords/partial-member>
(what an implementing declaration must repeat, and that only one of each may exist),
<https://learn.microsoft.com/en-us/dotnet/csharp/whats-new/csharp-13> (partial properties are C# 13),
<https://learn.microsoft.com/en-us/dotnet/csharp/language-reference/keywords/field> (the `field` keyword is
C# 14, and reading it outside the accessor is not possible).

**Chosen:** partial properties. The value is written the way a C# author expects (`view.Place = "Harbour"`),
the bump cannot be forgotten by a game or a mod, and the generated setter is the only code that touches the
version. A view model reads as an ordinary class with `partial` on the bound members.

### T2 — the full lookup: kinds, indices, versions, commands and lists (2026-12-22)

**What changed.** The generator now writes the whole by-name lookup a screen needs, for all five kinds.

- `src/Economicon.UI/BoundKind.cs` — a new public enum (`Text`, `Whole`, `FixedPoint`, `Truth`, `Rows`) naming
  what a bound property holds.
- `src/Economicon.UI/RowsOf.cs` — `RowsOf<TRow> : RowSource`, the base a generated row source derives from:
  it holds a grow-only copy of plain rows and `Take(ReadOnlySpan<TRow>)` copies a screen's rows in and reports
  them changed. The generated subclass supplies the columns, read out of the row struct's fields.
- `src/Economicon.UI/BoundAttribute.cs` — takes an optional name, so a property can be bound under a name that
  is not its own (`[Bound("average")] public partial Fixed64 Mean`).
- `src/Economicon.Analyzers/ViewModelMembers.cs`, `BoundProperty.cs`, `BoundColumn.cs`, `BoundKind.cs` — the
  reading half, turning symbols into plain descriptions the generator's cached steps can carry.
- `src/Economicon.Analyzers/ViewModelSource.cs` — the writing half: backing fields, the partial-property
  implementations, `TryPropertyNamed`, `KindOf`, `VersionOf`, one reader per kind present, `TryCommandNamed`,
  and a nested row-source class per list property.
- `tests/Economicon.UI.Tests/` — `WarmthView` now carries one property of every kind plus two commands, with
  `Reading` as the row struct; 31 tests over the generated members.
- `tests/Economicon.Analyzers.Tests/ViewModelSources.cs` — the all-kinds view model source, shared by the
  generator tests and the caching tests, so a caching test's edit changes something the generator writes.

**Evidence.** `pwsh -NoProfile -File scripts/check.ps1` green in 211.3 s (build 116.9 s, fast tests 83.0 s,
guard scan 11.4 s; the 3 s fast-test limit was not judged, other programs used 47% of the PC).
`dotnet test tests/Economicon.UI.Tests --filter ViewModelTests` → 31 passed; `dotnet test
tests/Economicon.Analyzers.Tests --filter ViewModel` → 11 passed. The acceptance items each have a test:
name → index and index → kind over all five properties (`TryPropertyNamed_…`, `KindOf_…`, with the
renamed-property cases `[TestCase("Mean")] [TestCase("Average")]` proving the declared name is hidden); a
version per property with one test per kind (`VersionOf_A<Kind>PropertySet_MovesOnlyWhenTheValueIsNew`, and
`VersionOf_AListPropertyWhoseRowsWereTaken_StaysWhereItIs`); commands over two of them
(`TryCommandNamed_TheNameOfABoundCommand_AnswersItsIndex`); a list property read through a real `TableWidget`
(`Rows_…_AnswersASourceATableLaysCellsOutFrom`); and the whole generated file frozen as a golden, with T1's
caching tests moved onto this view model.

**Looked at, beyond the tests.** T2 adds no `econ` verb either (T8 does), so the thing to look at is again the
generated source, read in full before it was recorded: the four setters compare and bump, the get-only
`Readings` returns its field and never assigns it, `TryPropertyNamed` is one string switch over all five names
with the renamed `"average"` in place of `"Mean"`, `KindOf` and `VersionOf` are bare integer switches, only the
four kinds this view model has get a reader, and `ReadingsRows` reads `Rows[row].Entity` and `Rows[row].Degrees`
straight out of the row struct. Reading it is what caught two wording bugs ("has no a whole number property at
that index", "have no column column at that index") and the `if (!_valueOfWarmth == value)` the first version
emitted, which does not compile. The `TableWidget` test is the other look: a table laid out over a generated
row source prints `7` and `1.0000000000`.

**Notes for review, with reasons.**

- `src/Economicon.UI/PublicAPI.Unshipped.txt` — declares the public surface T2 adds: `BoundKind` and its five
  members, `RowsOf<TRow>` with `Rows`, `Take` and `RowCount`, and `BoundAttribute`'s name argument.
- `tests/Economicon.Analyzers.Tests/ViewModelGenerator.WarmthView.verified.txt` — re-recorded because T2 is
  the task that changes the generated shape; T1's golden was the 52-line whole-numbers-only file.

**Routine choices.** Chose a primary-constructor `readonly struct` over a record for `BoundProperty` and
`BoundColumn`: the analyzers project targets netstandard2.0, which has no `IsExternalInit`, so a record's
setters do not compile, and `MutableStaticStateAnalyzer.Finding` already does it this way. Chose to generate a
reader only for the kinds a view model actually has, over always generating five: the extra ones were dead
switches with only a throw.

**Follow-ups (not tasks).**

- A generated row source can never have a text column, because a row is an unmanaged struct and a string is
  not. A table of named goods would want one; it needs a decision about how a row carries text (an id resolved
  by the source, a fixed-size character buffer) that no *Done when* item of this goal reaches.
- `Raise(int command)` is not generated: T2 answers a command's index, T8 is where a widget invokes it.
- A get-only *value* property marked `[Bound]` would generate a backing field nothing assigns (CS0649); a
  `[Bound]` property that is not `partial`, or whose type has no kind, is silently left out of the lookup.
  T3 owns all three refusals.
- `RowsOf<TRow>.Take` of an empty span after a non-empty one shrinks the source without reporting a change.
  Nothing reads it wrongly today — a table lays out only rows below `RowCount` — but T5, which fills a list
  from a publication, should confirm it.

## 2026-12-22 — T3: Refuse misuse with diagnostics that point at the line

Every way of misusing `[ViewModel]` and `[Bound]` is now a build error on the offending line, and a refused
class is not written at all.

**What changed.** `ViewModelRefusal` grew from one diagnostic to six (`ECON0130`–`ECON0135`, category
`ViewModel`, all errors), each with a message naming the type and the member it is about. `ViewModelMembers.Of`
returns its refusals beside the properties and commands; `ViewModelSource.Of` returns a `ViewModelMade`, which
carries either the file to add or the refusals, never both. `SourcePlace` (new) holds where a refusal points as
a path and two spans, so a refusal keeps nothing of the compilation it was read from — the same reason
`ByteFormatRefusal` does it. The generator combines the attribute-driven reads with
`CompilationProvider.Select(SimTierOfAssembly.Of)` so that a view model in a tier L or A assembly is refused,
and so that a project becoming simulation code re-runs the refusal in an editor; reading the tier inside the
transform would have gone stale. The documented example on `[ViewModel]` now shows a `partial` property, which
T3 makes the only form that compiles.

**Evidence.** `GREEN in 298.2s` (build 154.0s, fast tests 121.5s, guard scan 22.6s); 377 analyzer tests pass.
New `ViewModelRefusalTests` covers each ID, its message and the line and column it reported, that nothing is
written, that a bad member does not hide the next one
(`Generate_EveryBadMemberOfOneViewModel_IsReportedRatherThanOnlyTheFirst`), and the three row shapes that are
*not* refused (both column kinds, a `const` field, a `static` field).
`Generate_AViewModelThatIsNotPartial_RefusesItAndWritesNothing` now asserts the line too. The two caching tests
grew a second refused view model, so a refusal located from a symbol is proved cached as well as one located
from the class: six outputs stay `Cached` when an unrelated file changes.

**Looked at it.** Built `tests/Economicon.UI.Tests` with a deliberately misused view model in it (a non-partial
bound property and a `partial double Rate`) and read the compiler's own output: `ScratchMisuse.cs(11,17):
error ECON0131: View model 'ScratchMisuseView' binds 'Warmth', which the build cannot write: it is not
partial, …` and `(14,27): error ECON0132: … binds 'Rate' of type 'double', which the lookup has no kind for:
…`. The file was deleted afterwards. `ECON0135` cannot be shown this way inside this repo: a tiered project
would have to reference `Economicon.UI`, which references the tiers, so the stamped-compilation test is the
evidence for it.

**Routine choices.** Chose a getter-only property and an explicit constructor over a positional record for
`SourcePlace` and `ViewModelMade`: netstandard2.0 has no `IsExternalInit`, so a positional record does not
compile, and the compiler still writes value equality, which is what the caching needs. Escaped the braces in
`ECON0131`'s message (`{{ get; set; }}`): a literal brace in a diagnostic's format string makes
`string.Format` throw, and the build then prints the format string with `{0}` in it, which the first run of
the tests caught.

**Two tests written and then dropped.** One read `AnalyzerReleases.Unshipped.md` from disk to prove each ID is
listed; the Roslyn release-tracking analyzers already make a missing or mismatched entry a build error, which
is stronger, and the test's path walked five levels up out of the artifacts folder. One asserted that a view
model in an assembly with no tier is written, which
`Generate_AViewModelOfEveryKind_WritesAFileThatCompiles` already proves.

**One test rewritten.** `Generate_WhatItWritesInATierLAssembly_BreaksNoneOfTheSixDeterminismRules` assumed a
view model may sit in a tier L assembly, which goal.md line 80 says it may not. It is now
`Generate_WhatItWritesReadAsTierLCode_…`: the file is generated with no tier and then read as tier L code, so
it still proves the generated source breaks no determinism rule.

**Notes for review.** The check's two notes (`src/Economicon.UI/PublicAPI.Unshipped.txt` and
`ViewModelGenerator.WarmthView.verified.txt`) are T2's, with reasons in its entry; T3 added none.

**Follow-ups (not tasks).**

- A `[Bound]` method with parameters, or one that returns a value, is left out of the lookup silently. T8 is
  where a widget invokes a command and is the place to decide whether that is a refusal.
- A `[Bound]` field or event is ignored rather than refused: nothing in the repo writes one, and the boundary
  T3 draws is over properties and methods.

## 2026-12-22 — T4: Hand outbound events from the simulation thread to the frame

### Decision: how outbound events cross from the simulation thread to the frame (T4, 2026-12-22)

**Options:**

- *A fixed-capacity single-producer single-consumer ring the frame drains.* The tick callback copies each
  event out of `OutboundLastTick` into an entry of `(tick, payload)` and publishes it by moving one index; the
  frame reads from its own index. Neither index is ever written by both threads, so no lock and no wait exists
  on either side. The event-queue write-up makes the case for the plain array: no dynamic allocation, no
  bookkeeping pointers, contiguous memory; it uses `head == tail` for empty and `(tail + 1) % MAX_PENDING` to
  advance, which is the shape used here on monotonically increasing `long` indices (the same shape
  `SimulationDriver`'s order ring already uses in this repo). It leaves overflow as a bare `assert` and its
  threading section only says "use a lock", so the policy below is not from it.
- *A swapped pair of buffers.* The simulation fills one buffer while the frame reads the other, and the two
  are exchanged. Todd's write-up is explicit about the cost: "When both threads are done, they swap" and "you
  only have to use a lock once per frame, during the swap" — one lock instead of many, which is why he prefers
  it to a locked render queue. But a swap is a rendezvous: the tick that finishes first waits for the frame.
  This goal's constraint is that *neither* thread waits, and the sim ticks at a rate unrelated to the frame
  rate (several ticks per frame at speed, no tick at all when paused), so there is no frame boundary to swap
  on. It also loses the per-event tick number unless each buffer carries it anyway.
- *Overflow policy* (its own trade-off, with the two real options compared in questions.md A8): keep the oldest
  and drop the newest, counted. `BoundedChannelFullMode` names exactly these four choices for a bounded queue
  — `Wait`, `DropNewest`, `DropOldest`, `DropWrite` — and `Wait` is the one this goal rules out. What is
  implemented here is `DropWrite` ("Drops the item being written"), which keeps what the frame has not read.

**Sources:**

- <https://gameprogrammingpatterns.com/event-queue.html> (ring buffer shape, why a plain array, `assert` on
  overflow, locks in its threading section)
- <https://www.gamedeveloper.com/programming/the-poor-man-s-threading-architecture> (Evan Todd, 2016-01-13:
  double buffering swaps when both threads are done, one lock per frame)
- <https://learn.microsoft.com/en-us/dotnet/api/system.threading.channels.boundedchannelfullmode> (the four
  named policies for a full bounded queue)
- <https://docs.rs/crate/rtrb/latest> ("a wait-free single-producer single-consumer ring buffer", as evidence
  that the wait-free SPSC ring is the established realtime answer; it documents no capacity or full policy)

**Chosen:** the ring. It is the only one of the two that lets a tick finish without the frame, which is the
goal's own constraint, and it carries the tick number per event for free, which criterion 3 needs. Capacity is
per event type, given when the buffer is opened, defaulting to `GameHost.DefaultEventCapacity` = 1024: about 25
seconds of a world publishing one event a tick at 40 ticks a second, allocated once at startup at
`1024 × (8 + sizeof(T))` bytes and never again.

**What changed.** `OutboundEvents<T>` (new) is the ring: `Take(tick, span)` on the simulation thread,
`TryRead(out tick, out payload)` on the frame. `SessionPort` takes an optional `Action<long> takeEvents` the
game's composition code supplies; `SimulationDriver.Advance` calls it after every tick that closed, with that
tick's number, *before* publishing the new tick, so a frame that sees the tick finds its events already
carried. `GameHost.OpenEvents<T>` opens one buffer per type and `NextFrame` adds that frame's drops to
`HostFrameReport.DroppedEvents` (cumulative, unlike the per-frame numbers) and logs once per episode.
`SimulationDriver.Run`'s advance branch moved into `Advance` and `NextFrame`'s pump moved into `PumpInput`
(both were over the 50-line limit); the outbound-event members live in `GameHost.Events.cs` because
`GameHost.cs` went over the 400-line limit.

**Evidence.** `GREEN in 107.9s` (build 31.3s, fast tests 68.2s, guard scan 8.3s). Four new tests, all passing:
`OutboundEvents_PublishedInSeveralTicksBetweenTwoFrames_ReachTheFrameOnceInTickAndPublishOrder` (criterion 3
and the span: it draws frames with no tick behind them, then drains three ticks' six events in one frame in
order and asserts a second frame adds nothing — tick 0's payloads still read as tick 0's only because `Take`
copied out of a span that ticks 1 and 2 have since swapped away under),
`OutboundEvents_TakenPastTheirCapacity_DropTheNewestAndAreCountedAndLoggedOnce` (criterion 4: a capacity of 4
keeps the first four, counts 2 then 3 dropped in the report and its JSON, logs exactly one line, and allocates
0 bytes over 32 take-and-draw rounds), `OutboundEvents_WithAFullBufferNoFrameDrains_DoNotStopTheSimulationAdvancing`
(criterion 4's no-wait half: a capacity of 2 that no frame drains still lets the sim past tick 10) and
`OutboundEvents_SubscribedToTheRejectionType_ReadARejectionOnTheFrameAfterTheTickThatRejectedIt` (criterion 5:
an order of a command type the session carries but no module registered is refused by the world, and the whole
`CommandRejected` arrives on the first frame after the tick it names).

**Looked at it.** `econ bench presentation --json --only presentation:host-20` (Release): the report JSON now
carries `"droppedEvents":0` beside `"refusedOrders":0`, and the scenario still reports `"allocatedBytes":0`.
Its times came in far over budget (median 4.54 ms against 2 ms, 31 hitches, maximum 283 ms against a stored
baseline median of 0.0609 ms) on a PC the gate itself measured as 42% busy; that is machine contention, not
this change — nothing allocates, the scenario opens no event buffer, and the only frame-path addition is a
`foreach` over an empty list. T9 is the task that measures with the PC free.

**Notes for review.** `src/Economicon.Host/PublicAPI.Unshipped.txt` changed: it records the new
`OutboundEvents<T>`, `GameHost.OpenEvents<T>`, `GameHost.DefaultEventCapacity`,
`HostFrameReport.DroppedEvents` and the `SessionPort` constructor's new optional parameter (criterion 2 asks
for exactly this). The other two notes (`src/Economicon.UI/PublicAPI.Unshipped.txt` and
`ViewModelGenerator.WarmthView.verified.txt`) are T2's, with reasons in its entry.

**Assumption.** A8 records the overflow policy and the 1024 default for the owner to review.

**Follow-ups (not tasks).**

- `Take` drops the rest of a tick's events once the buffer is full, rather than resuming if the frame drains
  mid-copy, so that a tick's events never reach the frame with a gap in the middle. No test distinguishes it
  from resuming, because doing so needs the frame to drain *during* one `Take` call; the comment on the branch
  carries the reason.
- A buffer opened after the simulation started receives nothing, since the callback is bound at
  `StartSimulation`. Nothing in the repo opens one late and the doc comment says to open it first.

## 2026-12-22 — T5: fill a view model from a publication and report the rows that changed

`RowsOf<TRow>.Take(ReadOnlySpan<TRow>)` now takes the rows presentation read from a publication, works out
which positions hold a different value than the last take, and reports those through `ReportChanged` as runs.
The view-model generator writes the comparison into each list property's nested row source as a field-by-field
loop (`ViewModelSource.Rows.cs`, `MovedRowsOf`), so a row costs no call and padding is never read.

### Decision: how a frame learns which rows changed (T5, 2026-12-22)
**Options:**
- *Compare row bytes on the frame thread.* One `SequenceEqual` per row over the copy both sides already hold.
  Needs no sim-side work and survives any number of skipped ticks, because it compares what the frame last
  showed against what it is showing now. Reads padding, so a row type with a gap between its members reports
  changes that did not happen; `Gauge` in the UI tests is exactly such a type.
- *Mark rows in `IPublicationWriter<T>` on the simulation thread.* The writer knows which store rows it wrote,
  so it could set a flag per row. Fails a skipped tick: a mark is relative to the tick that made it and rides
  in a buffer the frame may never take, so the marks of every publication the frame skipped are lost with the
  buffer. Making it survive needs a monotonic per-row version column instead of a flag — 8 bytes a row
  (~80 KB at the goal's 10,000 rows), published every tick, plus the same comparison on the frame side anyway,
  and the comparison the sim does to maintain it lands inside the sim's own 0.5 ms budget.
- *Compare row members on the frame thread* (chosen). Same place and same skipped-tick behaviour as the byte
  compare, but the generator writes `was[row].Field != now[row].Field || ...` for the columns it already knows,
  so padding bytes cannot read as a change and the comparison is a tight loop over two spans.
**Sources:** a local microbenchmark written and run this session (`dotnet run compare.cs -c Release`, scratch
outside the repo), 10,000 rows of 8 `long` columns = a 64-byte row, 625 KB a copy, 1,000 scattered rows
changed, 200 warm-up and 2,000 timed runs. **The PC was busy** (other programs used 30–64% of it during this
session's runs), so these are comparisons between the three, not a baseline:

```
row bytes compared on the frame thread  : median 0.0560 ms, best 0.0520 ms, found 1000
row members compared on the frame thread: median 0.0177 ms, best 0.0160 ms, found 1000
columns compared on the sim thread      : median 0.0576 ms, best 0.0450 ms, found 1000
```

All three found exactly the 1,000 changed rows. **Chosen:** members on the frame thread — about three times
faster than bytes at this shape, the only one of the three that cannot be fooled by padding, and it needs
nothing of the simulation thread, whose 0.5 ms budget is the tighter one.

A per-row virtual `ValuesDiffer(in TRow, in TRow)` on `RowsOf<TRow>` was rejected before measuring: 10,000
calls that cannot inline would give back the speed the member compare won, and RCS1242 bans `in` parameters of
a non-readonly struct, which a row written field by field by a publication writer has to be. The seam is one
call per take instead: `protected abstract void MarkRowsThatMoved(ReadOnlySpan<TRow> was, ReadOnlySpan<TRow>
now, Span<bool> moved)`.

**What reporting by position costs, at this goal's shape:** with no row added or removed, exactly the rows
whose values moved are reported — the 1,000 changed rows of the performance scene cost 1,000 reports, and only
the visible ones are re-laid out. A row added or removed at position *p* shifts every later row, so all
10,000 − *p* of them report changed: 9,000 extra at the front, about 5,000 extra for a change in the middle,
none at the end. goal.md's *Approach* asks for position first because it is always correct; a later goal can
cut the shift by matching on the entity column, which every row keeps (`Dial.Sensor` in the host test,
`Reading.Entity` in the UI tests).

**Evidence.** `GREEN in 127.6s` (build 55.3s, fast tests 64.0s, guard scan 8.2s). Tests:
`RowsOfTests` (9) covers rows that stood still, scattered rows that moved, a row whose entity changed, a
publication that grew and one that shrank, a row removed from the middle, the entity column still readable at
its new position, and gap bytes that differ while no value moved; `RowsOfAllocationTests.Take_RowsOfASizeAlreadyHeld_AllocatesNothing`
holds the 0-bytes-a-frame budget once the buffer has grown; `GameHostTests.BoundRowsShowTheNewestPublicationAndReportOnlyTheRowsThatMoved`
runs a real `GameHost` with the simulation on its own thread, shows the first frame the only tick published so
far, lets the simulation run to tick 4 so the next frame skips ticks, and asserts the view holds that
publication's values, that the pinned row is never reported changed, that the turning rows are, and that
`ReaderWaits + SimWaits` is 0 after `Dispose`. That last test fails (dial 0 reported changed) when `Take` is
made to report every row, which is the bug it catches.

**Looked at.** The frame side has no CLI or control-API surface yet: `econ` has no screen or widget verb
(`grep` over `Economicon.Cli`, `Economicon.Session`, `Economicon.Host` finds none), because screens become a
readable widget tree in the widgets goal (T7/T8). What could be looked at was the publishing side:
`econ run scenarios/diag-load.json --snapshot --json` (pass, 10 ticks, 11 systems) and
`econ inspect runs/20261222-195724-ac4069/world.snapshot --json` (tick 10, the store list and hashes). The
real `GameHost` run is in the host test above. Follow-up: when T7 adds the widget tree, a bound list's rows
and their change counts should be readable from it, so an agent can see a screen's rows without a test.

**Notes for review added by this task:**
- `src/Economicon.UI/PublicAPI.Unshipped.txt` — two lines: `RowsOf<TRow>.MarkRowsThatMoved`, the seam the
  generator overrides, and `RowSource.ChangeCountOf`, which went from internal to public so a widget outside
  `Economicon.UI` (a mod's own table, or a host-level test) can tell a row that moved from one that stood still.
- `tests/Economicon.Analyzers.Tests/ViewModelGenerator.WarmthView.verified.txt` — the golden now holds the
  `MarkRowsThatMoved` override the generator writes; the only change in it.
- `tests/Economicon.UI.Tests/Gauge.cs:12` — the guard reads `[StructLayout(LayoutKind.Explicit, Size = 24)]`
  as a skip or retry. It is neither: it is the row type with a gap between its members that acceptance item 5
  needs, and the gap is the whole point of the test.

**Follow-ups:** none blocking. `src/Economicon.Analyzers/ViewModelSource.cs` reached the 400-line limit and was
split into `ViewModelSource.Rows.cs` (the nested row source: columns, cells, the comparison); nothing else
moved.

- The `econ serve` flake found in T1 struck again at the end of T5, this time at
  `InspectContentQueryTests.Inspect_OfADefOfTheWorldsPacks_PrintsEveryFieldOfItWithItsSlot` in
  `StopAndWaitFor` (`host:stop` exited 3, "Unable to read beyond the end of the stream"), on a PC 43% used by
  other programs. Same cause and same narrow fix as recorded under T1: `ServedWorld.EndTheConnections` cuts
  off the very connection whose request stopped the world after 250 ms. The six tests of that fixture pass in
  isolation and the gate is green on this commit (GREEN in 112.6s). Still not fixed here: no *Done when* item
  of this goal needs it. It has now bitten four goals, so it is worth a goal of its own.

## 2026-12-22 — T6: Generate a mod's view model and prove bind-load allocates nothing

A mod now marks a view model of its own and binds a table to it, and the goal's own load scene exists on both
sides: a world of 10,000 entities publishing a row of 8 columns with 1,000 of those rows changed a tick, and a
frame that takes the newest publication, compares every row, lays out the window's changed rows and writes the
draw list.

**What was built.**
- `testmods/TestMod.Presentation/WarmthReading.cs` and `WarmthReadings.cs`: the mod's row type and its
  `[ViewModel]` partial over `FloorModule`'s publication, with a table bound to its list property.
  `WarmthTableTests` publishes warmth from the mod's own world and reads the values back out of the laid-out
  cells through the engine's public API alone, with the mod's real committed font.
- `src/Economicon.UI/RowsOf.cs` and `TableWidget.cs`: `RowsCompared`, `ChangesApplied` and `RowsRebuilt`, the
  three counts a frame's binding work produces.
- `src/Economicon.Host/ViewFrame.cs`: `ReportBinding(changesApplied, rowsCompared, rowsRebuilt)`, which adds a
  view's counts into the host's frame report; `GameHost.NextFrame` resets them with the frame's other counters.
- `src/Economicon.Sim/BindLoadModule.cs` and `BindLoadValues.cs`: the load's world. One archetype, seven
  `long` components plus the entity column, no churn, every row spawned on tick 0 and every tenth row changed
  on each tick after it (assumption A10).
- `src/Economicon.Cli/BindLoadRow.cs`, `BindLoadView.cs` and `BindLoad.cs`: the row type, the generated view
  model that fills it from the publication, and the scene that opens a host offscreen, runs the world on the
  simulation thread and draws a table bound to the view model.

**Where the two sides live.** The world side is in `Economicon.Sim`, beside `EntityLoadModule` and
`PublishLoadModule`, so the banned-symbol and determinism checks of a simulation assembly cover it; the price
is 16 lines of declared public API. The view model and the scene are in `Economicon.Cli`, which is the only
assembly that has both `Economicon.UI` and the generator and the only one the `econ` publish includes
(acceptance item 5). Rejected: putting the scene in the test project (a published assembly is required),
and marking a view model inside a simulation assembly (it would have to reference the UI).

### Decision: how the view model fills a row from a publication's columns (T6, 2026-12-22)
**Options:** a `switch` over the column number writing `rows[i].Value3 = values[i]` and so on, which is what
the generator writes for a mod's own row types and costs a branch per column per take; or laying the row out
as contiguous `long`s and writing each column through `MemoryMarshal.Cast<BindLoadRow, long>(rows)` at a
stride of eight, which is a single loop over a span.
**Sources:** the repo's own uses of `MemoryMarshal.Cast` on row and vertex spans
(`src/Economicon.Core/FieldRasterizer.cs:53`, `src/Economicon.Render/MeshVersion.cs:46`,
`src/Economicon.Sim/Component.cs:135` and `:309`); the publication writer interface's own three overloads,
which hand the writer a column at a time (`src/Economicon.Sim/IPublicationWriter.cs`).
**Chosen:** the cast, because this scene's whole purpose is to measure the frame's binding cost and not the
cost of filling rows, and the scene is the one place in the repo whose row type can be pinned to that layout.
`BindLoadRow_HoldsTheEntityAndItsValuesAsEightWholeNumbersAndNothingElse` asserts
`Unsafe.SizeOf<BindLoadRow>() == 8 * sizeof(long)`, so the cast cannot silently start writing into padding.
A mod keeps the generated per-column writes, which need nothing of its row's layout.

**Evidence.** `GREEN in 120.8s` (build 67.8s, fast tests 49.2s, guard scan 3.7s; the fast-test time limit was
not judged because other programs used 24% of this PC). Tests:
- `BindLoadTests` (9, 65 ms, fast): the publication holds a row of an entity and eight whole numbers; a second
  publication compares all 10,000 rows and applies exactly the 1,000 the tick changed; the window re-lays out
  `VisibleRows / 10` rows at the top, the middle and the end of the scene's rows; `Advance` allocates nothing
  after warm-up (0 bytes a tick); taking a publication and laying the table out allocates nothing after
  warm-up (0 bytes a frame); the row is eight contiguous whole numbers; and a load whose changed rows do not
  divide its rows fails naming both numbers.
- `BindLoadScenarioTests` (2, slow, GPU): the scene drawn while its simulation runs at 40 ticks a second
  allocates 0 bytes over 200 measured frames, binds rows in frames of that run, and finishes with no
  publication wait on either side; its report carries the scene's shape and what its frames bound.
- `WarmthTableTests` (2), `RowsOfTests` and `TableRebuildTests` (23), `GameHostTests.BindingReport` (3).

**Looked at.** The scene's own report, from the GPU run (`dotnet test
tests/Economicon.Cli.Rendering.Tests --filter "FullyQualifiedName~BindLoadScene_Reported"`):

```
{"backend":"direct3d12","rows":10000,"columns":8,"changedPerTick":1000,"requestedRate":40,"frames":3,
 "framesWithNewRows":2,"bindingChanges":11000,"rowsCompared":20000,"rowsRebuilt":11,"publicationWaits":0,
 "simWaits":0,"lastFrame":3,
 "frame":{"hostFrame":3,"bindingChanges":1000,"rowsCompared":10000,"rowsRebuilt":1,
          "publicationTicks":{"engine:bind-load-rows":2},"publicationTick":2, ...}}
```

The two frames that found a new publication are the first, which bound all 10,000 rows of the fill and laid
out its whole 10-row window, and the second, which applied the tick's 1,000 changes, compared all 10,000 rows
and laid out the 1 changed row its window held — the count the budget asks for, through the host's own frame
report.

Through the CLI, the same three fields appear in the nested frame object of every presentation scenario:
`econ bench presentation --json --only presentation:host-paused` (the NativeAOT publish of `econ`, on this
busy PC) reports `"bindingChanges":0,"rowsCompared":0,"rowsRebuilt":0` beside `"hostFrame":1155`, zero because
the host-load scene binds no table. (That run's own times are far over budget and its baseline: the owner's
performance runs are held, and nothing here judges them.)

**NativeAOT publish (acceptance item 5).** `dotnet publish src/Economicon.Cli -c Release -p:PublishAot=true`
completed with 0 warnings and 0 errors, and the generated view model is in the published assembly
(`BindLoadView` appears in `econ.dll`). The native image itself does not hold it: nothing the CLI runs reaches
the scene yet, so the trimmer drops it, exactly as it keeps `presentation:host-paused`, which the suite does
register. T9 registers `bind-load` in the `presentation` suite, and from then on the generated view model is
in the native image too.

**Notes for review added by this task:**
- `src/Economicon.Sim/PublicAPI.Unshipped.txt` — 16 lines for `BindLoadModule`, the load's world, which is
  public for the same reason the other load modules are: a bench scenario in `Economicon.Cli` builds it.
- `src/Economicon.Host/PublicAPI.Unshipped.txt` — 4 lines: `ViewFrame.ReportBinding` and the three counts it
  adds into the frame report, which is how a frame's binding work reaches JSON.
- `testmods/TestMod.Presentation/PublicAPI.Unshipped.txt` — 20 lines, the members the generator writes into
  the mod's public view model; a mod proves the generated API is reachable from outside the engine.
- `src/Economicon.Cli/Economicon.Cli.csproj` — `InternalsVisibleTo` for `Economicon.Cli.Rendering.Tests`: the
  bind-load scene stays internal until the presentation suite registers it, and its own tests need a GPU, so
  they live in the rendering test project.

**Follow-ups:** none blocking. The scene builds the draw list and does not hand it to the renderer, because no
renderer path consumes a `UiDrawList` yet (the `table-load` scene of the widgets goal does the same); when one
exists, both scenes should draw what they build.

## Orchestrator note (2026-12-23): `m5-widgets` is on `main`; merge it first
**First step: merge `origin/main`** (515a06bf or later) into this branch, before any task. It conflicts, and the
conflicts are design, not text: `m5-widgets` replaced the fixed widget kinds with a registry (`WidgetTypes.Register`,
`WidgetType` with `LayOut`, `TakesPointer` and `WriteDrawList`; one state object per widget through `StateOf<T>`),
`WriteDrawList` takes `WidgetLooks`, and `GameHost.NextFrame` moved to `GameHost.Frames.cs` with the interface's input
step in `GameHost.Input.cs`. Read `work/m5-widgets/summary.md` first.
Conflicts: `GameHost.cs` (your per-frame binding counts go into `GameHost.Frames.cs`), `HostFrameReport.cs`, `RowSource.cs`,
`TableWidget.cs`, `TableRebuildTests.cs`, `GameHostTests.Driver.cs` and three public API files. Then T7 and T8 are open.
T9 still waits on `m4-frame-bench` reaching `main`.
In the `PublicAPI.Unshipped.txt` files keep both sides, minus whatever no longer exists, and let the build say what is
left. Files the merge brings in from `main`, process files included, are taken from `main` as they are. Check that no
conflict marker is left before you commit, and run `check.ps1` on the merge before going on.

**Timeouts.** This session runs with `ECONOMICON_CI_TIMEOUT_SCALE=3`, the scale CI uses, because stuck-build limits kept
failing on this PC while several agents build. It changes no check and no budget.

**Cleaning up.** Before a recursive delete, resolve the target to an absolute path, list what it holds and confirm it
is the scratch folder you made. Pass that absolute path: never a bare glob, a variable that could be empty, or a
delete after a `cd`. If it holds anything you do not recognise, leave it and say so.

## 2026-12-23 - merge of `main` and T7: widgets bind by name

### The merge of `origin/main` (515a06bf)
`m5-widgets` is on `main`, and the orchestrator note asked for the merge before any task. Nine files
conflicted; each was design, not text.

- `GameHost.cs` / `GameHost.Frames.cs`: `NextFrame` moved to the new file on `main`. The three per-frame
  binding counts and the dropped-event count now reset there. The reset grew the method past the 50-line
  limit, so it is one named step, `ForgetTheLastFrame`.
- `HostFrameReport.cs`, `src/Economicon.Host/PublicAPI.Unshipped.txt`,
  `src/Economicon.UI/PublicAPI.Unshipped.txt`, `testmods/TestMod.Presentation/PublicAPI.Unshipped.txt`: both
  sides' members kept, the old `GameHost` constructor line dropped for `main`'s wider one.
- `RowSource.cs`: `main`'s `Reports` count plus this branch's fuller note on `ChangeCountOf`.
- `TableWidget.cs`: `main` now takes the first laid-out position from the clip, not the scroll offset; this
  branch's `reread` count rides along.
- `TableRebuildTests.cs`, `GameHostTests.Driver.cs`: both sides' tests and both sides' parameters.

Then the build said what the merge left: `WidgetTree.AddTable` is gone (a table is added through the registry's
`Add` with `KindFor(WidgetTree.Table)`), `UiDrawList.StartFrame` takes the root's rectangle, a kind's draw goes
through the tree with `WidgetLooks`, and `TableTints` has six colours. The bind-load scene now draws with
`TableLoad.Tints`, the same greys, since no colour changes what a frame costs.

**One real defect the merge exposed.** `TableWidget.RowsRebuilt` was written only inside the row layout, and
`main` skips that layout entirely when nothing the table shows has moved - so a frame that laid nothing out
reported the count of the last frame that did. `StartLayout` now clears it beside the cell-text counts, which
is the frame-report contract: the per-frame numbers hold what this frame did.
`LayOut_AFrameInWhichNothingChanged_CountsNoRowReLaidOut` fails when that line is reverted.

**Evidence.** `GREEN in 246.8s` (build 103.7s, fast tests 138.7s, guard scan 4.3s) at the merge commit
`d6d75b70`; the guard scan is clean, the process files the merge brought in are `main`'s own bytes
(`git diff origin/main` over them is empty).

### T7 - bind text, checkbox, list and table widgets by name
A screen now points a widget at a view model's property by name, through the same call a mod makes.

**What was built.**
- `src/Economicon.UI/IBoundView.cs`: what every view model has - its own name, its property names, the
  name-to-index lookup, the kind of each index and each property's change count. The generator adds the base
  list and writes `BoundViewName` and `BoundPropertyNames`; the kinds' readers stay written only for the kinds
  a view model holds, so a widget bound to a kind it could never hold is still a build error (A11).
- `src/Economicon.UI/BoundValues.cs` with `BoundText`, `BoundTruth` and `BoundRows`: one screen's bindings.
  `Shows` resolves the name once, checks the kind, writes the value in at once and remembers the version;
  `Refresh` writes into a widget only where the version moved and answers how many it wrote into; `Rows`
  answers the `RowSource` a table or a list is built over (A13).
- `src/Economicon.UI/ListWidget.cs`: `TextOf(LaidOutCell)`, so a list's rows can be read as a table's cells
  already could - which is how the list's binding is proved, and what the visibility rule asks of a screen.
- The generated text reader answers the string the value holds rather than a span over it (A12), so a bound
  label costs nothing when it changes.
- `testmods/TestMod.Presentation/WarmthReadings.cs` and `src/Economicon.Cli/BindLoadView.cs`: each had a
  hand-written `TableOf` doing by hand what `BoundValues.Rows` now does. Both are gone; the mod's screen and
  the engine's own load scene bind through the engine's path. The mod's view model gained a bound text
  (`TakenAt`) and a bound truth (`WholeFloor`), both filled from its publication, so a label and a checkbox
  are proved over a real publication too.

### Decision: how a widget reads a view model's value with no reflection (T7, 2026-12-23)
**Options:** one interface carrying only the members every view model has, with the kind's reader handed in as
a method of the view model; the same interface with all five readers always generated, which would turn A3's
build-time refusal of a kind the view model has none of into a run-time throw; or no interface, each screen
passing the lookup's members in or closing over them, which repeats the plumbing per screen and leaves the two
refusals without one place to be worded.
**Sources:** the generator's own shape from T1 and T2, which already writes `TryPropertyNamed`, `KindOf` and
`VersionOf` into every view model and a reader only per kind held
(`src/Economicon.Analyzers/ViewModelSource.cs:110` and the golden); `main`'s widget registry, which took the
same decision for widget kinds - an object carrying its own behaviour over a table of delegates - and measured
virtual dispatch per drawn widget at ratio 1.000 (`work/m5-widgets/progress.md`, T1); the repo's own named
delegates for one-off seams (`DrawView`, `SubmitOrder`, `TakeInput` in `Economicon.Host`); and this task's own
measurement, below.
**Chosen:** the interface with the reader handed in. It keeps the build-time refusal, words both failures once,
and costs one interface call and one delegate call per bound widget per frame. Measured with
`BoundValuesAllocationTests` (2,000 measured frames after 20 warm-up): **0 bytes** both on a frame in which no
bound property moved and on a frame in which a label and a checkbox were both written into. Recorded as A11
with the owner-review heading, because the binding call is what every game's screen is written against.

**Evidence.** Fast gate `GREEN in 214.4s` (build 87.4s, fast tests 114.1s, guard scan 12.9s; the fast-test
time limit was not judged, other programs used 40% of this PC). Tests, one per acceptance item:
- Item 1, each of the four kinds shows the value: `Refresh_ATextWidgetBoundToATextProperty_ShowsWhatThe`
  `PropertyHolds`, `Refresh_ACheckboxBoundToATruthProperty_ShowsWhetherThePropertyIsTrue`,
  `Rows_AListBoundToAListProperty_ShowsTheValuesOfItsRows` (through `ListWidget.TextOf`),
  `Rows_ATableBoundToAListProperty_ShowsTheValuesOfItsRows`, and
  `Shows_ATextWidgetBoundToAPropertyAlreadyFilled_ShowsItWithoutWaitingForAFrame`. Over a real publication:
  `WarmthTableTests.LayOut_ATableBoundToTheModsWarmthByName_ShowsTheCellsThePublicationHandedOver` and
  `Refresh_ALabelAndACheckboxBoundToTheModsViewModelByName_ShowWhatThePublicationHandedOver`.
- Item 2, no layout work when nothing moved, by count:
  `LayOut_AFrameInWhichNoBoundPropertyMoved_LaysOutNoBoundWidgetAgain` (the tree's own
  `WidgetsLaidOutAgain` is 0), `Refresh_AFrameInWhichNoBoundPropertyMoved_WritesIntoNoWidget` and
  `Refresh_AFrameInWhichOneBoundPropertyMoved_WritesIntoThatWidgetAlone`.
- Item 3, unknown name: `Shows_ANameTheViewModelDoesNotHave_ThrowsNamingTheViewModelTheNameAndTheNamesItHas`,
  and `Rows_ANameNoBoundListOfTheViewModelHas_RefusesNamingTheViewModelAndTheNamesItHas` from the mod.
- Item 4, wrong kind: `Shows_ANameOfTheWrongKindForTheWidget_ThrowsNamingBothKindsTheViewModelAndTheName` and
  `Rows_ANameOfTheWrongKindForATable_ThrowsNamingBothKindsTheViewModelAndTheName`.
- Item 5, rows added and removed between frames:
  `LayOut_ABoundListThatGainedAndLostRowsBetweenFrames_ShowsWhatTheNewestRowsHold` reads the cells at two
  rows, then three, then one.
- The generator: `Generate_AViewModelOfEveryKind_WritesABoundViewWithItsOwnNameAndItsPropertyNames`, the
  golden, and the existing reflection, determinism and caching tests (378/378 in that project).

**Looked at.** The bind-load scene, which now binds its table through `BoundValues`, run on the GPU
(`dotnet test tests/Economicon.Cli.Rendering.Tests --filter "FullyQualifiedName~BindLoadScene"`, 2/2):

```
{"backend":"direct3d12","rows":10000,"columns":8,"changedPerTick":1000,"requestedRate":40,"frames":3,
 "framesWithNewRows":2,"bindingChanges":12000,"rowsCompared":20000,"rowsRebuilt":12,"publicationWaits":0,
 "simWaits":0,"lastFrame":3,
 "frame":{"hostFrame":3,"bindingChanges":0,"rowsCompared":10000,"rowsRebuilt":0, ...}}
```

The scene binds and draws exactly as it did before the binding went through the engine's path, with no
publication wait on either side. The last frame is the interesting one: it took a publication, compared all
10,000 rows, found no row of them changed, and so laid out nothing and reported `rowsRebuilt` 0 - which before
the merge fix would have reported the previous frame's count.

**Notes for review added by this task, each with its reason:**
- `src/Economicon.UI/PublicAPI.Unshipped.txt` - `IBoundView`, `BoundValues<TView>`, the three reader delegates
  and `ListWidget.TextOf`: the binding API a game and a mod write against, and a list's rows made readable.
- `testmods/TestMod.Presentation/PublicAPI.Unshipped.txt` - the mod's two new bound properties and the two
  generated readers they bring, less the `TableOf` the engine's own call replaced.
- `src/Economicon.Host/PublicAPI.Unshipped.txt` and `src/Economicon.Sim/PublicAPI.Unshipped.txt` - the merge:
  both sides' members, minus the `GameHost` constructor line `main` widened.
- `tests/Economicon.Analyzers.Tests/ViewModelGenerator.WarmthView.verified.txt` - the generated view model now
  carries the interface, its own name and its property names, and its text reader answers a string (A11, A12).
- `WarmthTableTests.TableOf_ANameNoBoundListOfTheViewModelHas_Refuses` renamed to
  `Rows_ANameNoBoundListOfTheViewModelHas_RefusesNamingTheViewModelAndTheNamesItHas`: the member it tested
  was replaced by the engine's own call, and the refusal it asserts is now worded by the engine.

**Follow-ups noticed (not tasks).**
- No screen in the repo yet passes `Refresh`'s count into `ViewFrame.ReportBinding`, because the two screens
  that bind are a table and a mod test; a screen with bound scalars should add it to `changesApplied` so the
  work shows in the frame report's JSON.
- A view model with a bound property called `BoundViewName` or `BoundPropertyNames` would clash with the two
  generated statics. The generator refuses two properties alike (A7) but not one named after these; a mod
  would see the compiler's own error rather than a diagnostic pointing at the line.
- Whole-number and fixed-point properties have no widget to bind to yet: text placeholders (`m5-themes-text`)
  and chart series (`m5-charts`) are the goals that read them.

**CI at the end of this session.** No run exists yet for any of this session's five commits: the run on the
pre-merge head (51351812075, `e25f993d`) was still going when the session started and only finished at
15:18 UTC. It is **red**, and not on this work: the hosted queue cancelled both macOS jobs, so `compare-trails`
found three trails where it wants four. The three it found are identical to the byte
(sha256 `B942614E…205751`, 646,029 bytes each, Linux x64, Linux x64 native and Windows x64), so nothing
differs between machines. The next session checks the run on `6b4b03f7`.

### T8 - a bound button's command, from the click to the published effect
A click on a button bound to a view model's command queues an order through the host, and what the
simulation made of it comes back to the screen in a later publication.

**What was built.**
- The generator writes `BoundCommandNames` into every view model, and `Give(int command)` into any that has
  commands: a switch over the index calling the command's own method, so the name a screen bound by is
  resolved once and the member behind it can be renamed (A15). A view model with no command has no giver, so
  binding a button to one that could give nothing does not compile.
- `src/Economicon.UI/BoundCommand.cs`, and `BoundValues.Gives` and `Clicked`: a screen says which widget
  gives which command by name; the binding holds the widget as a handle, and the frame hands over whatever
  the pointer report said was clicked. A click on the index a rebuilt screen handed to another widget gives
  nothing.
- `ActionCommands.Submit(action)` submits the command an action is mapped to, now, with no key pressed
  (A14). The host already wires that submission to count a full order queue in `HostFrameReport.RefusedOrders`
  instead of throwing, so a button and the key bound to the same action give one and the same order.
- `ECON0136`: a `[Bound]` method a click could not give - one that takes arguments, answers a value, is static
  or generic - is refused at the line it was written on, rather than breaking inside the generated giver (A16).

**Evidence.** Fast gate `GREEN in 146.6s` (build 75.1s, fast tests 67.5s, guard scan 4.0s; the fast-test time
limit was not judged, other programs used 23% of this PC). Tests, one per acceptance item:
- Item 1, the click queues the order in the frame it is pumped in:
  `BoundButtonsCommandQueuesOneOrderInTheFrameAfterTheClickAndItsEffectComesBackPublished` injects the click,
  runs one frame and then reads the queued order's target (`host.TryReadTarget`) without running another, so
  the only frame that can have queued it is the one after the click; a second read answers false, so one click
  gave one order.
- Item 2, the effect comes back published: the same test drives frames until the view model's bound value is
  the 7 crates the command ordered, which it can only have got from a publication of the store the world's
  action wrote.
- Item 3, a full queue: `BoundButtonClickedWhileTheOrderQueueIsFull_CountsARefusedOrderAndThrowsNothing`
  fills the one-order ring, clicks, and reads `refusedOrders` 1 out of the frame report's JSON while the
  screen still counted the click. Nothing is thrown.
- Item 4, no allocation: `Clicked_FramesInWhichABoundButtonIsClickedAfterWarmUp_AllocatesNothing` reports a
  pointer frame carrying a whole click and gives the command, 2,000 measured frames after 20 warm-up: **0
  bytes**, with the command given in every one of them. `Submit_ACommandGivenByAScreenEveryFrame_Allocates`
  `Nothing` says the same of the submission itself.
- The binding: `Clicked_TheButtonACommandIsBoundTo_GivesThatCommand`,
  `Clicked_AWidgetNoCommandIsBoundTo_GivesNothing`, `Clicked_NoWidgetAtAll_GivesNothing`,
  `Clicked_TheIndexOfARebuiltScreensButton_GivesNothing`,
  `Gives_ANameNoCommandOfTheViewModelHas_ThrowsNamingTheViewModelTheNameAndTheNamesItHas`.
- The generator: `Generate_AViewModelWithCommands_WritesTheirNamesAndOneMethodThatGivesThemByIndex`,
  `Generate_AViewModelWithNoCommand_WritesNoMethodThatGivesOne`, the golden, and
  `Generate_ABoundMethodAClickCouldNotGive_NamesTheViewModelTheCommandAndWhy` over four shapes.
- The submission: `Submit_AMappedAction_SubmitsOneCommandOfThatActionsType` (the same payload bytes the key
  path writes) and `Submit_AnActionNoCommandIsMappedTo_IsRefused`.

**Both host tests fail when the click gives nothing.** Commenting out the one line in `BoundValues.Clicked`
that gives the command fails both of them, so neither passes for a reason beside the one it is about.

**Looked at.** The frame report of the refused click, on this PC's D3D12 host, which is how an agent sees a
click the queue had no room for:

```
{"hostFrame":2,"refusedOrders":1,"droppedEvents":0,"bindingChanges":0,"rowsCompared":0,"rowsRebuilt":0,
 "publicationTicks":{},"pumpedFrame":2,...}
```

And the `bind-load` scene on the GPU after the generator change, since every view model's generated file
changed (`dotnet test tests/Economicon.Cli.Rendering.Tests --filter "FullyQualifiedName~BindLoadScene"`, 2/2):
10,000 rows by 8 columns, 3 frames, 2 of them with new rows, 10,000 changes applied, 20,000 rows compared,
10 rows laid out again, 0 publication waits and 0 sim waits. The binding path is unchanged by this task.

**Notes for review added by this task, each with its reason:**
- `src/Economicon.UI/PublicAPI.Unshipped.txt` - `BoundCommand`, `BoundValues.Gives` and `Clicked`, and the
  interface's `BoundCommandNames` and `TryCommandNamed`: the call a screen makes to point a button at a
  command, and what every view model answers about its commands.
- `src/Economicon.Platform/PublicAPI.Unshipped.txt` - `ActionCommands.Submit(action)`: how a screen gives a
  mapped command with no key pressed (A14).
- `testmods/TestMod.Presentation/PublicAPI.Unshipped.txt` - the mod's view model gained the generated
  `BoundCommandNames`, which every view model now carries.
- `tests/Economicon.Analyzers.Tests/ViewModelGenerator.WarmthView.verified.txt` - the generated view model now
  carries its command names and the giver (A15).
- `src/Economicon.Host/PublicAPI.Unshipped.txt` and `src/Economicon.Sim/PublicAPI.Unshipped.txt` are the
  earlier merge's, unchanged by this task.

**Follow-ups noticed (not tasks).**
- No test mod binds a button yet. A mod reaches all of this through the same public API - the attribute, the
  generator, `BoundValues.Gives` and `ActionCommands.Submit` - and the view model the host test binds
  (`StockView`) lives outside the engine's own assemblies and uses nothing else, but a mod's own button over
  the mod's own command would prove it the way T6 proved the mod's view model.
- `BoundValues` lets a screen bind two commands, or two values, to one widget; the first bound wins. Binding
  twice is a screen's own mistake and nothing in the repo does it, so it is not refused.
- A view model with a bound property called `BoundCommandNames` would clash with the generated static, as
  T7 noted for `BoundViewName` and `BoundPropertyNames`.

**CI at the end of this session.** Still no run for any commit after `e25f993d`, which is the pre-merge head
from two sessions ago: the last four pushes, T7's two and this task's, have started nothing. The only run
that exists is that one, and it is red for the reason T7 recorded - the hosted queue cancelled both macOS
jobs, so `compare-trails` found three trails where it wants four, and the three it found are identical to the
byte. Nothing to act on here; the next session checks again.

**No workable task is left.** T1 to T8 pass. T9 is the held measurement task - every timing on the owner's
PC, every baseline and adding `bind-load` to the `presentation` suite of `econ bench` - which goal.md
(*Performance*) says stays blocked until he lifts the pause and is never counted as passed, and which also
waits on `m4-frame-bench` reaching `main`. goal.md says the goal can finish and merge without it, with each
held measurement listed in the summary as an open follow-up with its command and budget, so the next session
runs `finish-goal` rather than looking for another task. Health is `on-track`, not `stuck`: nothing is
waiting on an answer, the repo is green and the branch is ready for its review.

## 2026-12-23 — finish: the gates before the review

**The engine's full gate**, `pwsh -NoProfile -File scripts/check.ps1 -Full` on `e3dada0a`: `[ok] build 81.0s`,
`[ok] tests (all) 623.4s`, `[ok] guard scan 9.1s`, **GREEN in 713.6s**, exit 0, with the seven notes for review
this goal's tasks already gave reasons for (the five declared-public-API files, the generator's golden, and
`tests/Economicon.UI.Tests/Gauge.cs:12`, the explicit layout the padding test needs — T5, line 531).

**The game repo's full gate**, *Done when* item 8's other half, which no task of this goal owned:
`scripts/check.ps1 -Full` in `../tradegame-game` with `EngineRoot=C:/Users/Trenton/source/repos/economicon--m5-data-binding/`:
`[ok] build 10.7s`, `[ok] tests (all) 14.5s`, `[ok] guard scan 0.6s`, **GREEN in 25.8s**, exit 0, and that
repo's `git status --porcelain` empty before and after. `dotnet msbuild src/Game/Game.csproj -getProperty:EngineRoot`
with the same variable answers this worktree's path, so the run really built against this branch. It matters
here and could not be derived from the diff the way `bench-ab` derived it: that repo imports
`quality/Economicon.props`, which wires `src/Economicon.Analyzers` into every project it builds, and this goal
adds a generator and six diagnostics to that assembly. Nothing in the diff touches `quality/` or
`src/Economicon.Core`, which is all else the game repo consumes.

**CI cannot be started on this branch, by design.** The owner changed `.github/workflows/ci.yml` on 2026-12-22
so a branch is run in full only once it has a pull request, or by hand: `on: push` is `branches: [main]` only.
`gh workflow run` is outside the guard's allowed set (`work/m1-ci-hash-compare/goal.md`, *Agents decide*), so
this session cannot dispatch one. That is what the last four pushes starting nothing means — not a queue
problem. The workflow doc agrees ("the full check runs ... on the goal's pull request; a push to a branch
without one starts nothing"), so the run this goal is judged on is the pull request's, opened at the end of
this session. The only run that exists on the branch is `51351812075` at `e25f993d`, red for the reason T7
recorded: the hosted queue never acquired a runner for both macOS jobs, so `compare-trails` found three trails
where it wants four and the three were identical to the byte.

## 2026-12-23 — Adversary round 1

**Verdict: FIX FIRST.** The adversary's own full gate in its own worktree at `6125cbc4`: `GREEN in 778.5s`
(build 107.3s, tests 661.2s, guard scan 9.8s), and the fast gate green again after every probe was reverted.
It confirmed, among much else, the mutation proof on `RowsRebuilt`, the threaded host tests 5 runs in a row
with no flake, the event hand-over's keep-the-oldest behaviour and its single log line, the moddability path
through public API only, and the four binding numbers in the frame report's JSON. Its Release probe of
`RowsOf.Take` at the scene's exact 64-byte row shape: 10,000 rows median 0.0242 ms / p99 0.0324 / max 0.0342
and **0 bytes**, 40,000 rows 0.1721 ms, 160,000 rows 0.5818 ms — linear, worst 1.1× the median, 0 bytes at
every size (the PC was not idle; T9 holds the real numbers).

**The one blocking finding, agreed, now T10.** A `[Bound]` list whose row type declares its columns as
auto-properties — `public long Degrees { get; set; }`, the most ordinary way to write a C# struct — is
accepted silently as a list of **zero** columns: `ColumnsOf` (`src/Economicon.Analyzers/ViewModelMembers.cs:178`)
walks the row's fields and skips `IsImplicitlyDeclared`, which is exactly what an auto-property's backing
field is, and `MovedRowsOf` (`src/Economicon.Analyzers/ViewModelSource.Rows.cs:55`) then writes
`moved.Clear()` for the no-column case. The build is green, the table lays out no cell and no row is ever
reported changed. That is the failure A6 rejected option (a) for, and it is reached by this goal's own use:
*Done when* item 7 is a mod writing a view model over a row type of its own, and a mod author gets a dead
table with nothing anywhere saying why. The same root cause has a milder face: a row whose fields are
`private` generates code that cannot read them, so the author gets `CS0122` **inside generated source**, which
is what A16 exists to prevent. Verified in this session by reading both methods. Added as T10 with the
finding's own probe as its acceptance.

**Notes taken as follow-ups, not tasks** (true, but the goal's own use does not reach them):
- `src/Economicon.Host/SimulationDriver.cs:258` claims an ordering invariant (events carried before the new
  tick is published) that nothing guards: swapping `TakeEvents` and the `_tick` write leaves all 86
  `GameHostTests` green. Nothing is lost or reordered either way, so no *Done when* item rests on it; a test
  that pins the order would keep the comment honest.
- No widget can show a `Whole` or `FixedPoint` property yet — `BoundValues.Shows` takes a `TextWidget` or a
  `CheckboxWidget` only — so `[Bound] public partial long X` is a value no screen uses until `m5-themes-text`,
  which is where the per-kind readers belong.
- `m5-layout-files` wants pack, file and line in the two binding refusals; `Shows`, `Gives` and `Rows` throw
  `ArgumentException` with nowhere to carry a source place, so that goal re-words the message after catching
  it or adds an overload that takes one.
- `RowSource.ChangeCountOf` is public and throws `IndexOutOfRangeException`, not `ArgumentOutOfRangeException`,
  for a negative row.
- T8's mechanism choice (`ActionCommands.Submit` over a new `GameHost.TryQueueOrder`) has its options, its
  evidence and its reversal cost in questions.md A14 but no `### Decision:` heading here, as T1, T2, T4, T5, T6
  and T7 have. The substance is recorded; only the placement differs.

**Fixed in this session, no second review earned.** `src/Economicon.Cli/Economicon.Cli.csproj` listed
`InternalsVisibleTo Include="Economicon.Cli.Rendering.Tests"` twice after T6 added it beside the entry that
was already there; the duplicate is gone and T6's reason now sits above the one remaining entry.

**Nothing parked for the owner and nothing disagreed with.** Every gate note has its reason, no process file is
touched, no test was removed, skipped, renamed or loosened, no package was added and no budget moved — the
adversary checked each of those itself.

## 2026-12-23 — T10: refuse a bound list whose row gives the lookup no column

The one blocking finding of the adversary's first round. A `[Bound]` list over a row type the generator can
read no field of was written anyway, as a list of **zero** columns: the table bound, laid out no cell, reported
no row as changed, and nothing anywhere said why. Three row types reach it — one that declares its columns as
auto-properties (`public long Degrees { get; set; }`, the most ordinary way to write the struct), one with no
member at all, and one whose fields are `private` — and the third also generated `was[row]._warmth` inside the
rows class, which is `CS0122` in generated source on a line its author never wrote (what A16 exists to prevent).

**Two refusals, each on the line its author has to change.**
- `ECON0137` on the list property's own line: the row type gives the lookup no column it can read. The row type
  is what the author handed the list, and no single field of it is what to fix, so the list is where it points.
  Names the view model, the list, the row type and what a column has to be.
- `ECON0138` on the field's own line: a field of a column's type the view model cannot reach. Read with
  Roslyn's `Compilation.IsSymbolAccessibleWithin`, so it is the compiler's own accessibility rule and not a
  guess from the `private` keyword — `internal` from another assembly is caught too, and a row nested inside
  the view model is not let off (C# gives an enclosing type no access to a nested type's private members, which
  a probe in this session confirmed: the generated class reported `CS0122` for exactly that shape).

A field the lookup cannot reach is refused on its own rather than skipped, so a row with one good column beside
one unreachable field is not a table that quietly shows one column fewer than its author declared.
`ECON0137` is held back when a field of the same row was already refused (by either `ECON0133` or `ECON0138`):
those errors already say which field to fix, and a second error about the row as a whole would send the author
looking for a second problem. Chose two IDs over one: the two point at different lines and read differently, and
one descriptor carries one message.

**The dead arm is gone.** `MovedRowsOf` had an arm that wrote `moved.Clear()` when a row type had no column.
Nothing can reach it now — a row with no member at all is refused by `ECON0137`, which
`Generate_ARowWithNoMemberAtAll_IsRefused` pins — so it is deleted and the generated comparison always has a
field to read.

**Evidence.** `pwsh -NoProfile -File scripts/check.ps1`: `[ok] build 115.2s`, `[ok] tests (fast) 61.9s`,
`[ok] guard scan 5.4s`, **GREEN in 182.5s**. Seven new test cases in
`tests/Economicon.Analyzers.Tests/ViewModelRefusalTests.cs`:
`Generate_ARowWhoseColumnsAreProperties_NamesTheViewModelTheListAndTheRowWhereTheListIsDeclared` (the ID, the
message and the line `(16,` the list is declared on), `Generate_ARowTheLookupCanReadNoColumnOf_...` over a row
with no member, a row of nothing but a constant and a row of nothing but a static field, and
`Generate_ARowFieldTheLookupCannotRead_...` over a private field beside a column and as the row's only field,
each asserting the message names the row, the field and the view model, the line `(9,18)` it is declared on,
that no file was written and that no generated file left a `CS0122` behind. The golden
(`ViewModelGenerator.WarmthView.verified.txt`) and all four caching tests are unchanged and green, which is the
proof that what the generator writes for every view model that has columns is byte-identical to before.

**Looked at it in a real build, not only in the tests.** The generator tests drive the compiler in-process;
these two errors were also read out of an ordinary `dotnet build testmods/TestMod.Presentation` with the mod's
own row type broken each way in turn, then restored:
```
WarmthReadings.cs(43,42): error ECON0137: View model 'WarmthReadings' binds the list 'Cells' over row
'WarmthReading', which gives the lookup no column it can read: a column is a field of the row, of type long or
Fixed64, one column each in the order they are declared. A property is not a column, because the build reads a
row's columns by field; declare each of them as 'public long Name;'.

WarmthReading.cs(19,18): error ECON0138: Row 'WarmthReading' holds '_warmth', which view model
'WarmthReadings' cannot read: a row's columns are read from the class the list is bound on, so each column is
a field that class can reach. Make it 'public long Name;', or leave it out of the row.
```
No `CS0122` appeared in either build, and with the row restored the mod builds with `0 Error(s)`. That is the
moddability side of this too: a mod author gets the error on their own line, in their own build.

**No new notes for review.** The seven the check lists are the earlier tasks', each with its reason above. The
two new rule IDs are in `src/Economicon.Analyzers/AnalyzerReleases.Unshipped.md` and in
`tests/Economicon.Analyzers.Tests/CompilerWarmUp.cs`, as that file's header requires, so neither rule's first
run lands on whichever fast test the compiler happens to reach first.

**Follow-up noticed (not a task).** `protected` on a row field is C#'s own error in a struct (CS0666) and
`RowsOf<TRow>` takes `unmanaged` rows only, so the only unreachable fields that can really occur are `private`
and `internal` from another assembly; the test covers `private`, and a cross-assembly row struct with internal
fields has no second assembly to be written in within these tests.

**The full gate on this task's commit** (`6c7ef59a`), which acceptance item 4 asks for:
`pwsh -NoProfile -File scripts/check.ps1 -Full`: `[ok] build 79.1s`, `[ok] tests (all) 792.5s`,
`[ok] guard scan 27.0s`, **GREEN in 898.7s**, exit 0, with the same seven notes and no new one.

## 2026-12-23 — Adversary round 2

**Verdict: SHIP.** Round 2 only confirmed round 1's one blocking finding (the `[Bound]` list over a row the
lookup can read no column of, fixed by T10 at `6c7ef59a`); it swept nothing new, as the workflow asks. Its own
full gate in its own worktree at the head `673fa82e`: `[ok] build 33.6s`, `[ok] tests (all) 924.4s`,
`[ok] guard scan 25.0s`, **GREEN in 983.1s**, with the same seven notes for review this goal already accounts
for. **No findings.**

**What it proved, with its own probes rather than the committed tests.** Eighteen probe compilations driving
`ViewModelGenerator` through `GeneratorRun`, all passing: nine zero-column row shapes (auto-property as
`{ get; set; }`, `{ get; init; }`, `{ get; }` and over `Fixed64`, a row with no member at all, a row of nothing
but a method, a constant, a static field, and the mixed case) each report `ECON0137` on the list property's own
line and write no file; four unreachable-field shapes (`private`, private beside a good column,
`private readonly`, `private Fixed64`) each report `ECON0138` on the field's own line and write no file; two bad
lists in one view model report both refusals in declaration order; a row whose only field is badly typed reports
`ECON0133` alone, with `ECON0137` correctly held back; and a good two-column row is still written, compiles
clean and still carries `MarkRowsThatMoved`. No `CS0122` in any of them.

**Two shapes the committed tests do not have, and both hold.** A row struct emitted into a *second assembly*
with an `internal` field, referenced from the view model's compilation, is refused with `ECON0138` — the case
T10's write-up listed as untested for want of a second assembly. It works because the check asks Roslyn's own
`Compilation.IsSymbolAccessibleWithin` rather than reading the `private` keyword. And a **positional
`record struct`** row (`internal record struct Reading(long Entity, Fixed64 Degrees);`), the most ordinary
modern way to write one, is refused with `ECON0137`.

**Every part of the fix is load-bearing.** Three mutations in its own worktree, each run against the whole
390-test `Economicon.Analyzers.Tests` suite: removing the accessibility arm in `ColumnsOf` reddens 2 tests
(`Generate_APrivateRowFieldBesideAColumn_IsRefused`, `Generate_APrivateRowFieldAsTheRowsOnlyField_IsRefused`);
removing the no-column refusal in `Read` reddens 4 (`Generate_ARowWithNoMemberAtAll_IsRefused`,
`Generate_ARowOfNothingButAConstant_IsRefused`, `Generate_ARowOfNothingButAStaticField_IsRefused`,
`Generate_ARowWhoseColumnsAreProperties_...`); and dropping only the `refuses.Count == refusedBefore` guard that
holds `ECON0137` back reddens 1. Even that sub-clause is pinned by a test. Two weaker mutations never reached
the tests: the build's own analyzers refused them (CS0162, IDE0060).

**Nothing that worked broke.** `git diff 6c7ef59a..HEAD` over `src/Economicon.Analyzers`, `src/Economicon.UI`,
the bind-load files and both test projects is **empty** — no m5 code moved since the fix. The golden and the
four caching tests are unchanged and green, `testmods/TestMod.Presentation` and every other view model build,
and the deleted `moved.Clear()` arm is unreachable: a `Rows` property with no column can now only come from a
row whose field was already refused, and that path writes no file at all.

**It checked the guardrails in the diff since round 1 itself.** `786e22e6` loosens nothing: the widget
allocation test still asserts 0 bytes on the frame thread *and* on every other thread, now reading the
other-thread baseline after the warm-up through the pre-existing `Allocation.MeasureEveryThread` that the drawn-table
and layout scenes already use; the missing-packs test still asserts the exit code, the named folder, no picture
and no output, now against an empty temp folder instead of renaming the live `samples` folder under a Windows
file lock. No test removed, skipped or loosened, no budget raised, no suppression added.

**Its three notes, all taken as follow-ups** (non-blocking, and none reached by this goal's own use):
- Its first full gate went red once on
  `ServeCommandTests.Stop_WhileAnotherClientIsStillBeingAnswered_LetsThatAnswerArriveWhole`
  (`EndOfStreamException`), with two full gates running on the PC at once; the 21 `ServeCommandTests` pass alone
  in 5s and its second gate on a quiet machine was green. This goal touches no serve or control-client code, and
  the flake is already recorded in `work/m4-sample-ci/progress.md` ("Follow-up: a flaky stop in the served-world
  tests", same message, same stop handshake, a different test). Still open for whoever owns the serve verbs.
- A cross-assembly row's unreachable field is refused correctly but with no file and no line, because a metadata
  symbol has no source location and `SourcePlace.Of` falls back to `Location.None`. T10 already listed this case
  as a follow-up; round 2 shows the refusal itself holds.
- The positional `record struct` row is the shape most likely to bite a mod author next. It is refused
  correctly, but it is not among the committed cases; adding it to `ViewModelRefusalTests` is a one-line guard.
  Taken as a follow-up rather than done here: extra coverage of a path the committed auto-property cases already
  exercise is a follow-up by the workflow doc, and a review session does not build.

**The engine's own full gate at the head**, run in this session in the goal worktree on `d2af5423`:
`[ok] build 123.5s`, `[ok] tests (all) 992.6s`, `[ok] guard scan 19.7s`, **GREEN in 1,135.8s**, exit 0, with the
same seven notes.

## 2026-12-23, finish-goal: CI green at the branch head

**Run `51442575204` at `69cbe8a6`, the pull request's own first run: all 19 jobs green**, `compare-trails`
among them, in 18 minutes. The branch could not start a run of its own — the owner's workflow (`on: push` is
`branches: [main]` only, since 2026-12-22) runs a branch in full once it has a pull request, and
`gh workflow run` is outside the guard's allowed set — so this is the first CI at the head, and nothing was
re-run to get it.

**The three systems.** `.github/ci-machines.ps1` gives a pull request Windows x64, Linux x64 and Linux ARM64;
macOS joins on `main` and every night, by the owner's own comment in that file ("macOS joins on main, which is
after every merge and every night"). So *Done when* item 8's "CI is green on all three systems" is met as the
workflow defines it, and the Mac's run follows the merge.

Pull request: https://github.com/tgg12321/economicon/pull/76 ("Screens that show live game values"),
summary.md as its body.

## 2026-12-25 - T9: measured on the quiet PC, still open

Taken 2026-12-25, 03:15 to 03:32, on the owner's PC (Ryzen 9 9950X3D, Direct3D 12) in Release at `86876e76`, on processors 16 to 31,
with the owner away for 13 hours, every agent paused and the processor 0 to 1% busy before the first pass.

`presentation:bind-load`: median 1.045, 1.048, 1.046 ms against 0.5 ms for a frame that takes a publication; 0 bytes. The tick side is met: 0.047 to 0.048 ms with a view against 0.021 to 0.022 without, so 0.026 ms added of 0.5 allowed. **The frame misses, so the task stays open and no baseline is recorded.**

## 2026-12-25 - bind-load: where the time goes, what changed, and what the 0.5 ms covers (branch `goal/speed-scenes`)

**Most of the row is the graphics card, in a frame that draws nothing.** The row times from the frame's start to its
completion on the GPU. The scene writes a draw list and never draws it (0 draw calls, 0 sprites in its own report),
and it waits about 25 ms for the next tick between frames, so the card has usually gone idle (`nvidia-smi` read P8,
210 MHz between most passes). Medians in ms from a throwaway build that stamps each part, on a PC other agents were
using:

| Part | Time |
|---|---|
| Pump, begin the frame, copy the rows out of the publication | 0.04 to 0.12 |
| Compare the 10,000 rows, take them, report changes | 0.04 to 0.10 |
| Lay the table out, write the list | 0.014 to 0.04 |
| Record and submit | 0.08 to 0.31 |
| **CPU frame, all of the above** | **0.17 to 0.22 when least disturbed** (up to 0.63) |
| **Waiting for the GPU** | **two states: about 0.83 to 0.92, or about 0.10 to 0.19** |

The slow state is mostly not pixels: with the target cut to 64 by 64 for a test, that wait still measured 0.69 in one
pass, and 0.04 to 0.15 in the others. That the slow state is the card waking is an inference from the clock readings
and this test, not something measured directly.

**What changed:** a pass nothing is drawn into is no longer begun. Every frame began four, two state changes of the
target each in SDL's Direct3D 12 backend (`D3D12_BeginRenderPass`, `D3D12_EndRenderPass`,
https://github.com/libsdl-org/SDL/blob/release-3.2.x/src/gpu/d3d12/SDL_gpu_d3d12.c), and the scene's also cleared a
depth buffer. In five alternating pairs the slow wait went from 0.90-0.92 to 0.83-0.85, with two new passes in the
fast state. Every screen gains, as few draw into all four.

**Against the old build in alternation** (medians in ms, too disturbed to give a size):

| Pairs | Old | New |
|---|---|---|
| 5 | 0.843, 1.477, 1.384, 0.640, 0.536 | 1.103, 0.711, 0.764, 0.699, 1.104 |
| 5 | 0.707, 0.475, 1.411, 0.809, 0.714 | 0.528, 0.422, 0.670, 0.514, 0.698 |
| 1 | 0.585 | 1.154 |

**It is not shown to meet 0.5 ms, and on a quiet PC I expect it to miss:** about 0.2 of CPU and 0.85 of an idle card
is about 1 ms. Nothing the binding does can change that; it would take keeping the card awake between frames (power
spent in every game for a number) or a row that covers something else.

**What the 0.5 ms covers** is not settled by goal.md. *Performance* says "Frame that takes a publication: median
<= 0.5 ms"; *Approach* argues it only from comparing 640 KB of rows. What each reading would give:
- the whole frame to its completion on the GPU, as the row is now: about 1 ms expected, over;
- the frame on the CPU, start to submission: about 0.2, met;
- the binding alone (compare, take, lay out, list): about 0.06 to 0.14, met.

Nothing was redefined: the row and its budget are as they were, and T9 stays open for the owner's reading.

**The other finished scenes**, old against new, five alternating pairs each, median of medians in ms: text-load 2.74
to 2.11, typing-load 1.09 to 0.87, drawn-table-load 0.208 to 0.168, mesh-load 1.028 to 1.025, layout-load 0.047 to
0.046, layout-load-frame 0.080 to 0.093 (pair by pair 0.069/0.066, 0.183/0.167, 0.165/0.153, 0.080/0.093,
0.060/0.059). frame-load is **undecided**: eleven pairs, 4.50 to 4.63, the new build faster in six and slower in five,
single passes between 3.9 and 8.2. It needs the quiet PC.

## 2026-12-26 - T9: measured on the quiet PC, first record stored (branch `goal/quiet-measurements`)
Owner's PC (Ryzen 9 9950X3D, RTX graphics card on Direct3D 12), Release, 2560x1440, the agents paused and the processor
2% busy; `econ bench presentation --only presentation:<scene> --record` five times, then once more against the record.
- `bind-load`, a frame that takes a publication (engine time, the owner's decision of 2026-12-25): median 0.105 to 0.118 ms
  (0.5 allowed), 0 bytes, 0 waits either way, 6,360 rows laid out again for 6,360 changed rows on show.
- `bind-load-tick` over `bind-load-tick-no-view`: 0.030 ms added a tick (0.5 allowed), 0 bytes. Comparing the rows was sized
  against that 0.5 ms, so about 0.47 ms of it is left.
