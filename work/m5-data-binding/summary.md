# Screens that show live game values

## For the owner
**What changed for you:**
- Tables and labels follow the running game by themselves
- Buttons send real orders, and the game's news reaches the screen
- Asking a screen for a value that isn't there stops the build

**Before you merge:**
- Three choices are marked for you to look over below; you can reverse any of them
- The speed runs on your PC still wait for you to lift the pause on heavy timing work

## Details

### What was built

A screen's data now lives in a class marked with one tag. The build writes the lookup for it: every value is
found by name and by index with its kind (text, whole number, `Fixed64`, truth), carries a change version that
moves only when the value really changes, and a list of rows becomes a table's `RowSource`. Commands are found
the same way. No reflection anywhere, so the build games ship as (NativeAOT) publishes with no trim or AOT
warning. Eight kinds of misuse are build errors on the offending line, each with its own diagnostic ID.

On top of that: a view model fills itself from a publication on the first frame begun after it and reports only
the rows whose values moved, with neither thread ever waiting; text, checkbox, list and table bind by name, and
an unknown name or a wrong kind is an error that names the view model, the name asked for and the names it has;
a bound button's click reaches the simulation through `GameHost.QueueOrder`, with a full queue counted in
`HostFrameReport.RefusedOrders` rather than thrown; and outbound events published in several ticks between two
frames all arrive, in tick and publish order, exactly once, each with its tick, with overflow counted and logged
once per episode. `testmods/TestMod.Presentation` marks a view model of its own over `FloorModule.WarmthView`
and binds a table to it through the engine's public API only.

### How to see it working

```
pwsh -NoProfile -File scripts/check.ps1 -Full
dotnet test tests/Economicon.Cli.Rendering.Tests --filter "FullyQualifiedName~BindLoadScene"
dotnet test tests/Economicon.UI.Tests --filter "FullyQualifiedName~BoundValues"
dotnet test tests/Economicon.Analyzers.Tests --filter "FullyQualifiedName~ViewModel"
dotnet publish src/Economicon.Cli -c Release -p:PublishAot=true
econ bench presentation --json --only presentation:host-paused
```

The bind-load scene's own report, drawn on the GPU while its simulation runs at 40 ticks a second — 10,000 rows
by 8 columns with 1,000 changed per tick — is where the four binding numbers are readable as JSON:

```
{"backend":"direct3d12","rows":10000,"columns":8,"changedPerTick":1000,"requestedRate":40,"frames":3,
 "framesWithNewRows":2,"bindingChanges":12000,"rowsCompared":20000,"rowsRebuilt":12,"publicationWaits":0,
 "simWaits":0,"lastFrame":3}
```

The same three per-frame fields (`bindingChanges`, `rowsCompared`, `rowsRebuilt`) sit in the nested frame object
of every presentation scenario through the CLI, so an agent can read a frame's binding work without a window.

### The review

**Round 1: FIX FIRST**, one blocking finding — a `[Bound]` list whose row type declares its columns as
auto-properties (`public long Degrees { get; set; }`, the most ordinary way to write the struct) was accepted
silently as a list of zero columns: the table bound, laid out no cell, reported no row changed, and nothing said
why; a row with private fields produced `CS0122` inside generated source. It became T10 and was fixed with two
refusals, `ECON0137` on the list property's line and `ECON0138` on the field's line, the second reading
accessibility through Roslyn's own `Compilation.IsSymbolAccessibleWithin`.

**Round 2: SHIP**, no findings. It confirmed the fix with eighteen probe compilations of its own, including two
shapes the committed tests do not have (a row struct from a second assembly with `internal` fields, and a
positional `record struct` row) — both refused correctly — and proved each part of the fix load-bearing by
reverting it and watching committed tests go red. Its own full gate at the head: GREEN in 983.1s.

**No disagreements with either round.** Every finding was agreed with and either fixed or recorded as a
follow-up below.

### Assumptions made (reverse any of them)

Three are marked for the owner's review: A8, A11 and A14.

- **A1** (T1): a screen's data is marked with one tag on the class and one on each value.
- **A2** (T1): an unknown name is answered, not thrown, and kinds reuse the table vocabulary.
- **A3** (T2): a screen's values get their own five-name vocabulary, beside the one tables use.
- **A4** (T2): a value can be shown under a name that is not the one the code gives it.
- **A5** (T2): a list of rows reports its own changes, so its value never counts as changed.
- **A6** (T3): misusing a screen's data tags stops the build, with the mistake's own message.
- **A7** (T3): a value and a button may share one name; two values or two buttons may not.
- **A8** (T4, **owner review**): a frame that falls far behind loses the newest news, not the oldest.
- **A9** (T5): a screen's list can be asked how often each of its rows changed.
- **A10** (T6): the load changes every tenth row, so every screenful holds the same share of them.
- **A11** (T7, **owner review**): a screen reaches a value by name through one shared door.
- **A12** (T7): a bound value's text is the string the view model holds, not a copy of it.
- **A13** (T7): a bound table or list is pointed at its rows once and never refreshed.
- **A14** (T8, **owner review**): a button and a hotkey give one and the same order.
- **A15** (T8): a bound button names its command, and the view model's own method runs.
- **A16** (T8): a screen's button can only be bound to a command a click could really give.

### Decisions recorded, with their evidence, in progress.md

- How a widget resolves a bound name once and reads its value every frame (T1).
- How a bound property's value is written so the change version can move with it (T2).
- How outbound events cross from the simulation thread to the frame (T4).
- How a frame learns which rows changed (T5).
- How the view model fills a row from a publication's columns (T6).
- How a widget reads a view model's value with no reflection (T7).
- T8's choice of `ActionCommands.Submit` over a new `GameHost.TryQueueOrder` has its options, evidence and
  reversal cost in questions.md (A14) rather than under a `### Decision:` heading in progress.md.
- T10's two refusals, two diagnostic IDs over one, and the removal of the dead `moved.Clear()` arm.

### Notes for review in the full gate (seven, nothing hidden)

- `tests/Economicon.UI.Tests/Gauge.cs:12` — `[StructLayout(LayoutKind.Explicit, Size = 24)]`, the explicit
  layout the padding test needs so a row has real padding bytes between its members (T5).
- `src/Economicon.UI/PublicAPI.Unshipped.txt` — the attribute, the bound-view interface, `BoundValues` and its
  `Shows`, `Gives`, `Rows` and `Clicked`: everything a screen or a mod calls to bind.
- `src/Economicon.Host/PublicAPI.Unshipped.txt` — the `SessionPort` callback the event hand-over needs (T4),
  and `ViewFrame.ReportBinding` with its three counts (T6).
- `src/Economicon.Sim/PublicAPI.Unshipped.txt` — 16 lines for `BindLoadModule`, the load scene's world (T6).
- `src/Economicon.Platform/PublicAPI.Unshipped.txt` — `ActionCommands.Submit(action)`, how a screen gives a
  mapped command with no key pressed (A14, T8).
- `testmods/TestMod.Presentation/PublicAPI.Unshipped.txt` — the mod's own generated view model (T6), which then
  gained the generated command names every view model carries (T8).
- `tests/Economicon.Analyzers.Tests/ViewModelGenerator.WarmthView.verified.txt` — the golden generated source,
  re-recorded as the generator grew through T2, T7 and T8.

No test was removed, skipped, renamed or loosened, no budget was moved, no suppression was added, no package
was added and no process file was touched. Both adversary rounds checked each of those.

### Held measurements, still open (T9)

**Measured 2026-12-26: `bind-load` is inside every limit and its first record is stored (progress.md). Its
entries below are closed.**


goal.md's *Performance* holds every timing on the owner's PC, every baseline, and registering the scene in the
bench suite until he lifts the pause on heavy performance work. T9 stays blocked and is not counted as passed;
it also waits on `m4-frame-bench` reaching `main` for the presentation suite's bench path. Each open item, with
its command and budget:

| Open | Command | Budget |
|------|---------|--------|
| Simulation's added cost per tick | `econ bench presentation --json --only presentation:bind-load` | median ≤ 0.5 ms, 0 bytes |
| Frame that takes a publication | same | median ≤ 0.5 ms, 0 bytes |
| Frame waits | same | 0 |
| Rows re-laid out | same | = changed visible rows |
| First baseline for the scene | the same run, recorded | — |

**What is measured now, and green:** 0 bytes per tick and 0 bytes per frame on a small bind-load with the
simulation on its own thread, `ReaderWaits` and `SimWaits` both 0, rows re-laid out equal to the changed visible
rows at the top, the middle and the end of the scene's rows, and a NativeAOT publish with a generated view model
in it, with no trim or AOT warning.

**The margin the row comparison has.** Round 1's Release probe of `RowsOf.Take` at the scene's exact 64-byte row
shape, on a PC that was not idle: 10,000 rows median 0.0242 ms (p99 0.0324, max 0.0342) and 0 bytes; 40,000 rows
0.1721 ms; 160,000 rows 0.5818 ms — linear, worst case 1.1× the median, 0 bytes at every size. At the scene's
10,000 rows that is about 4% of the 0.5 ms the comparison was sized against, so roughly 20× of margin. T9 holds
the real numbers.

### Follow-ups (not tasks)

- `src/Economicon.Host/SimulationDriver.cs:258` claims an ordering invariant (events carried before the new tick
  is published) that nothing guards; swapping the two leaves all 86 `GameHostTests` green. A test would keep the
  comment honest.
- No widget can show a whole-number or `Fixed64` property yet — `BoundValues.Shows` takes a text widget or a
  checkbox only — so such a property is a value no screen uses until `m5-themes-text`.
- `m5-layout-files` wants pack, file and line in the two binding refusals; `Shows`, `Gives` and `Rows` throw
  `ArgumentException`, which has nowhere to carry a source place.
- `RowSource.ChangeCountOf` is public and throws `IndexOutOfRangeException`, not `ArgumentOutOfRangeException`,
  for a negative row.
- A cross-assembly row's unreachable field is refused correctly but with no file and no line: a metadata symbol
  has no source location.
- A positional `record struct` row is refused correctly but is not among the committed test cases; round 2's
  probe covers it and adding it is a one-line guard.
- No test mod binds a button yet, though a mod reaches that path through the same public API.
- `BoundValues` lets a screen bind two values, or two commands, to one widget; the first bound wins.
- A bound property named `BoundCommandNames`, `BoundViewName` or `BoundPropertyNames` would clash with the
  generated static of that name.
- `ServeCommandTests.Stop_WhileAnotherClientIsStillBeingAnswered_LetsThatAnswerArriveWhole` flaked once for
  round 2 with two full gates on the PC at once; already recorded in `work/m4-sample-ci/progress.md` and owned
  by the serve verbs, not by this goal.

### Nothing parked

questions.md holds no unanswered `Q` entry.

### The checks

- **Engine, full gate at the head:** `pwsh -NoProfile -File scripts/check.ps1 -Full` —
  `[ok] build 123.5s`, `[ok] tests (all) 992.6s`, `[ok] guard scan 19.7s`, **GREEN in 1,135.8s**, exit 0,
  with the seven notes above. The adversary's own run in its own worktree: **GREEN in 983.1s**.
- **Game repo, unchanged:** `scripts/check.ps1 -Full` in `../tradegame-game` built against this branch —
  **GREEN in 25.8s**, exit 0, and that repo's working tree untouched.
- **Fast gate time, before and after the generator existed:** `GREEN in 58.8s` before, `GREEN in 69.5s` warm
  after, on a PC 22% and 36% busy with the owner's own programs. The spread between runs (up to 84.4s at 43%
  busy) is that load, not the generator; the first run after any change to the analyzer assembly rebuilds every
  project and took 132.4s.
- **CI:** green. The branch cannot start a run of its own — the owner's workflow runs a branch in full only once
  it has a pull request — so the run this goal is judged on is this pull request's: run `51442575204` at
  `69cbe8a6`, **all 19 jobs green**, `compare-trails` among them. That covers Windows x64, Linux x64 and Linux
  ARM64, the three systems a pull request runs by the owner's own machine list; the Mac joins on `main`, which is
  after the merge and every night.
