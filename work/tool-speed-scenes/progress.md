# Progress

## 2026-12-26, planning: planned 9 tasks

Nine tasks, one over the skill's eight. The goal is seven independent measurements, each in a different part
of the repo (the control screen, the tools screen and console, the inspector and profiler, the hot-reload
watcher, the idle game's screens, the report flow, the replay playback). None of them shares a scene with
another, so folding two into one task would mean one session building two unrelated scenes against two
different budgets, over five acceptance criteria. T1 to T7 are one measurement each, T8 is the one command
over all of them, and T9 is the quiet-window pass goal.md holds back. T1 carries the survey the goal asks for
("Where a scene existed already, progress.md names it") because it is the lightest scene of the seven.

### What the seven open tasks ask for, read from their own plans

Read this session, each from the goal's own plan on this branch, except the scrubber's, which is read from
`origin/goal/m5-replay-scrubber` because that goal has not merged.

| Open task | What it measures | Budget it names |
|-----------|------------------|-----------------|
| `m5-devtools-console` T9 | tools open over `table-load`, console one command per frame; tools closed as well | p99 6.9 ms, max 13.9 ms, closed adds at most 0.05 ms to the median, 0 bytes/frame |
| `m5-inspector-profiler` T10 | inspector paging a 1,000,000-row store, 32 plots, profiler view of 200 systems over `table-load`'s heaviest tick, offscreen 2560x1440 | p99 6.9 ms, max 13.9 ms; metric-series memory after 1,000 and 1,000,000 ticks reported |
| `m5-mod-dev-mode` T8 | editing a layout, a theme and a text file under the running sample screen; and the same with the mode off | each change on screen within 1 s, no frame over 13.9 ms; mode off: 0 bytes/frame and no watcher |
| `m5-ui-control` T9 | the test screen's tree read every frame for 1,000 frames | no frame over 13.9 ms, each answer within 100 ms, at most 200 widgets by default, each input answered the next frame, 0 bytes/frame unused |
| `m7-idle-game` T10 | 1,000 workshops at 2560x1440 on every screen; an autosave during play; an eight-hour catch-up | p99 6.9 ms and max 13.9 ms on every screen and during the autosave; the catch-up is reported, not bounded |
| `report-hotkey` T10 | the visible 2560x1440 sample through capture, note entry and bundle writing over the representative snapshot world | no frame over 13.9 ms, existing 6.9 ms p99 held, screenshot inside its upstream 1 s bound, no budget loosened |
| `m5-replay-scrubber` T8 | a jump to tick 9,000 of a 10,000-tick `core-load` recording on eight threads | no frame over 13.9 ms; playback tick median within 10 % of `core-load`'s own at eight threads |

### Which already have a scene (goal.md, *What is already known*, asks this be checked)

Every scenario name `econ bench` declares today was listed from `src/Economicon.Cli` this session. **None of
the seven is covered.** The nearest existing rows and why each falls short:

- **`m5-ui-control` T9 - not measurable as it stands.** `presentation:widgets-load` draws 2,000 widgets but
  never reads a tree, and that goal's own summary records the command as the check screen started with
  `--host --control` plus `econ call ui:tree`, which reports no frame times and judges no limit. Its summary
  already carries light Release timings (200 widgets at 0.189 ms median, 6.46 ms max) taken on a busy PC, and
  the 0-byte and count figures are proved by its tests; what is missing is a scene that reports frame times
  and the answer times against the two limits and says whether they held. T1 builds it.
- **`m7-idle-game` T10 - not measurable as it stands.** `idle:game-load` exists, but it measures a *tick* of
  100,000 workshops, not a frame; it draws nothing, opens no screen, writes no autosave and never catches up.
  T5 builds the frame rows, the autosave row and the catch-up row.
- The other five have no row of any kind. `presentation:drawn-table-load` and `presentation:table-load` are
  the table the console and the inspector scenes sit on top of; `engine:core-load-replay` is the playback the
  scrubber scene jumps within; `engine:autosave-load` measures the save path but not a frame beside it.

### Decisions taken at planning

- **New files, small edits to shared ones.** goal.md warns that `goal/speed-test-isolation` is rewriting the
  same presentation suite files and is unmerged. Every new scene gets its own file; the only edit to a shared
  file is the one line that adds a row to a scenario list, which merges cleanly.
- **The scrubber scene waits for main, it does not pull the branch.** `ReplayScrub` lives only on
  `origin/goal/m5-replay-scrubber` (checked this session: it is not an ancestor of `origin/main`). T7 merges
  `main` first, as goal.md directs. It is ordered late so main has time to carry it; if it still has not
  merged when every other task is done, T7 stays open and the summary says so, rather than this branch
  carrying another goal's unreviewed code.
- **`econ bench` already keeps going after a miss.** `BenchCommand.Run` stops only on an engine error and
  returns `ScenarioFailed` at the end of the pass, so a scene over its limit still leaves results for the
  scenes after it. T8's remaining question is how one command reaches scenes that live in different suites;
  that is its first acceptance criterion, with the research.

### Files outside the usual scope the tasks may touch

- T9 adds first baseline rows to the stored baselines, which goal.md's *Permissions* allows for rows that
  have none. Nothing stored is re-recorded.
- T8 edits the documentation under `benchmarks/`.
- Scenes made public for their tests change the declared public API file of the project they live in.
- No process file is touched: no `scripts/`, no `.claude/`, no workflow document, no other goal's text.

## 2026-12-26, T1: the survey, and the scene that reads a screen every frame

### The survey: every number the seven open tasks ask for, what measures it today, what this goal builds

Each row's numbers are read this session from that task's own `plan.json` acceptance on this branch, except
the scrubber's, which is read from `origin/goal/m5-replay-scrubber` because that goal has not merged. The
scenario names `econ bench` declares were listed from the source this session (`{Name}:` scenario constants,
74 of them); the "measures it today" column names only rows that exist there now.

| Open task | Every number its acceptance asks for | What measures it today | What this goal builds |
|-----------|--------------------------------------|------------------------|-----------------------|
| `m5-devtools-console` T9 | tools open over `table-load`, console one command a frame: p99 at most 6.9 ms, no frame over 13.9 ms; the same scene with the tools closed adds at most 0.05 ms to the median; 0 bytes a frame in both runs | nothing. `presentation:drawn-table-load` and `presentation:table-load` are the table it sits on; no row opens the tools or runs a command a frame | T2: a scene of the tools open over the drawn table with one console command a frame, a second row with them closed, the added-cost limit between them, and 0 bytes a frame |
| `m5-inspector-profiler` T10 | inspector paging a 1,000,000-row store, 32 plots, a profiler view of 200 systems, over `table-load`'s heaviest tick, offscreen at 2560x1440: p99 at most 6.9 ms, no frame over 13.9 ms; the metric-series memory after 1,000 and after 1,000,000 ticks | nothing | T3: that scene, with the row, plot and system counts in its output, and the two memory figures reported |
| `m5-mod-dev-mode` T8 | a layout, a theme and a text file edited under the running sample screen: each change on screen within 1 s, no frame over 13.9 ms; with the mode off, 0 bytes a frame and no watcher | nothing. `engine:reload-under-load` reloads content under a tick, not files under a screen | T4: a scene that edits the three files under the running screen and times each change onto the screen, and a second row with the mode off |
| `m5-ui-control` T9 | the test screen's tree read every frame for 1,000 frames: no frame over 13.9 ms, each answer within 100 ms, at most 200 widgets in the default answer, each input answered in the frame after it, 0 bytes a frame while nobody asks | **not measurable as it stood.** `presentation:widgets-load` draws 2,000 widgets and never reads a tree (`WidgetsLoad` holds no `ScreenReads`, read this session); that goal's summary gives the command as the check screen started with `--host --control` plus `econ call ui:tree`, which reports no frame time and judges no limit (work/m5-ui-control/summary.md, *Still open*) | **T1, done here:** `presentation:tree-read` |
| `m7-idle-game` T10 | 1,000 workshops at 2560x1440 on every screen: p99 at or under 6.9 ms, no frame over 13.9 ms; the same while an autosave is written during play; an eight-hour catch-up measured and reported, not bounded | **not measurable as it stands.** `idle:game-load` measures a *tick* of 100,000 workshops (`IdleGameSuite`, read this session): it draws nothing, opens no screen, writes no autosave and never catches up. `engine:autosave-load` measures the save path with no frame beside it | T5: the frame rows on every screen at 1,000 workshops, the autosave-during-play row and the catch-up row |
| `report-hotkey` T10 | the visible 2560x1440 sample through capture, note entry and bundle writing over the representative snapshot world: no frame over 13.9 ms, the existing 6.9 ms p99 held, request-to-evidence-ready and submit-to-complete apart with typing excluded, background allocations and retained memory, the screenshot inside its upstream 1 s bound, no budget loosened, frames shown continuing while completion is held | nothing | T6: that flow as a scene, with the two spans timed apart and the frames shown continuing |
| `m5-replay-scrubber` T8 | a jump to tick 9,000 of a 10,000-tick `core-load` recording on eight threads: no frame over 13.9 ms, the playback's tick median within 10 % of `core-load`'s own at eight threads, with its counts in `econ bench --json` | nothing. `engine:core-load-replay` is the playback the jump happens inside; it never jumps | T7, after `main` carries that goal |

So: **none of the seven had a scene.** One of them has one now.

### What T1 built

`presentation:tree-read` (`TreeReadLoad`, `PresentationSuite.TreeRead.cs`): a screen of 200 widgets in 19
panels at 2560x1440, drawn offscreen frame after frame while an agent on a thread of its own asks for the
whole widget tree at every frame and drives an input by widget ID every hundredth ask. 200 widgets because
that is what one default answer holds (`ScreenCopy.DefaultLimit`), so the agent reads the whole tree in one
answer and that answer sits exactly at the limit the goal names.

The row reports, and judges: the frames against the 13.9 ms maximum (median and 99th percentile against the
6.9 ms frame every drawn scene has, since that task states only the maximum), each answer's own time against
the 100 ms one is allowed, the widgets an answer held against the 200 a default answer holds, the frames an
input waited against the frame after it was asked, and 0 bytes a frame on the frame thread and on the agent's.
The scene faults the pass on each of those, so a miss is a failure of the row and not a number somebody has to
read.

**What I looked at, not only the tests.** `econ bench presentation --only presentation:tree-read --json` in
Release on this PC, which the owner was using: 1,061 frames of 200 widgets in 19 panels on direct3d12 at
2560x1440, median 0.282 ms, p99 0.420 ms, maximum 2.672 ms, no hitch, 0 bytes allocated; 542 whole-tree
answers of 200 widgets each, the longest taking 2.261 ms of the 100 ms allowed; 5 inputs applied, none
refused, each at the very frame it was asked at. The only failure the run reported is the missing baseline,
which is T9's to record on a quiet PC. These numbers are not the quiet-PC measurement: they say the scene
works and is inside its limits on a busy machine.

**The agent answers about half the frames.** The scene asks at every frame, and `ScreenReads` serves one ask
at a time by design, so a frame finds no ask pending while the agent is still writing the answer before: 514
of the 1,061 frames above. Writing a 200-widget answer took about two of this scene's 0.28 ms frames; inside a
game's 6.9 ms frame at 144 fps it is a fifth of one. The count is in the row's output
(`framesTheAgentWasBusyAt`) so the quiet-window run records it rather than leaving it to be guessed.

### Decision: how the scene counts the frames an input waited (T1, 2026-12-26)

**Options:** (a) the agent reads the frame number just before it asks - what the scene did first; (b) the
frame thread waits, between frames, for the ask to be lodged with the screen, and the agent's reading of the
frame number is then the frame that runs next; (c) drop the frame count and hold the input's wait in time
against a frame of 144 fps.
**Sources:** the Release pass itself. Under (a) the same pass read a worst wait of 4 frames and then 2, and
failed the row, while `ScreenReads` applies an input at the first frame after it is lodged and
`Economicon.UI.Tests.ScreenReadsTests` proves that exactly. The frames in between were the agent's thread
being woken: this scene's frames are 0.28 ms, so a wake-up of under a millisecond spans several of them,
which is a fact about this PC's scheduler and not about the screen. Under (b) the same pass reads 0.
**Chosen:** (b). The count then measures what the goal is about - the screen answering at the next frame -
and not thread scheduling. The wait is between frames, where nothing is measured, and only for an input (one
ask in a hundred); a read is never waited for, because the frame never waits for an agent (design section 9).
It needed one new reading on the mechanism, `ScreenReads.AnAskIsWaitingForAFrame`, which is the pair of flags
the frame thread already reads; (c) was not taken because the task's own acceptance asks for the frame after
it, and a time limit would answer a different question.

### Notes for review this change adds

- `src/Economicon.UI/PublicAPI.Unshipped.txt`: one line, `ScreenReads.AnAskIsWaitingForAFrame`. A frame loop
  that has to know the screen owes an answer before it runs the frame that gives it had no way to ask; the
  decision above is why the scene needs it. Covered by a test of its own in `ScreenReadsTests`.

### Follow-ups noticed

- `bytesTheAgentAllocated` in the row's counts covers the warm-up frames too, where the buffers behind an
  answer finish growing (138,992 bytes on this PC), so it reads as a figure about the pass when it is not.
  The bench's own byte count over the measured window is 0 and is what judges the row. Other scenes report
  their loads' bytes the same way (`ThemeSwitchLoad`), so this is left as it is.
- Five scenes now carry a `FillTheAtlas` loop of their own, the same eight-quiet-frame shape each time
  (`WidgetsLoad`, `ChartLoad`, `DrawnTableLoad`, `LayoutLoad`, and now `TreeReadLoad`). A shared helper on
  `UiScene` would delete four copies; out of scope here.

## 2026-12-26, T2: the tools open over the drawn table, one console line a frame

Two rows of `econ bench presentation`, `presentation:devtools-console-closed` and
`presentation:devtools-console` (`DevToolsConsoleLoad`, `.Setup.cs`, `.Report.cs`;
`PresentationSuite.DevToolsConsole.cs`): the `table-load` table of 10,000 rows by 8 columns drawn at 2560x1440
with the engine's own development tools composed over it the way the sample program composes them, closed in
the first row and open in the second with one line of their console run on every frame. Both rows are held to
a 99th percentile of 6.9 ms and a maximum of 13.9 ms and to 0 bytes a frame on the frame thread and on every
thread they hand work to; the open row carries the goal's 0.05 ms allowance over the closed one, and the
report says whether it held.

The composition is the sample's (`SampleScene.Run.DevelopmentToolsOverTheScene`): the tools' pack opened
through `PackSet`, read against the engine's presentation def types, its theme and screens loaded into
libraries of their own and the key it binds read into the host's own bindings; the tools handed to the host as
its interface step; the table drawn in one view and the tools' widget tree in a second over it. A line is
typed into the console's entry once and the Run button clicked by widget ID inside every frame's input step,
where a real click of the pointer is answered.

**Why a host and not the offscreen scene every other drawn row uses.** `ToolsScreen` needs a `GameHost`: its
time controls queue the host's speed and step commands and its state queries read the host's own frame report.
`UiScene` owns an `App` of its own and only one may exist in a process, so a scene cannot have both. The rows
therefore draw through a hidden host window at 2560x1440, which is what `presentation:host-*` and
`presentation:frame-load` already measure under. This is why the closed row cannot be compared with
`presentation:drawn-table-load` (questions.md, A2).

**Evidence.** `pwsh -NoProfile -File scripts/check.ps1`: `GREEN in 236.9s`. The tests of the two rows:
`DevToolsConsoleLoadTests` (open) and `DevToolsConsoleClosedLoadTests` (closed) in
`Economicon.Cli.Rendering.Tests`, 9 tests, which hold the console lines run against the frames run, the table's
rows, the tools open in the one row and closed in the other, 0 bytes a frame on the frame thread and on the
others, and the row's own faults empty; and
`InterfaceSceneBudgetTests.DevToolsConsole_MayAdd50MicrosecondsOverTheSameSceneWithTheToolsClosed`, which holds
the 0.05 ms allowance, the row it is over, the order the two run in and the 10,000 measured frames.
`PresentationSuiteTests.Scenarios_OfThePresentationSuite_AreEveryDrawnSceneInTheOrderAPassRunsThem` gained the
two rows (a test the task changes by adding rows to the suite).

**What I looked at, not only the tests.** `econ bench presentation --only presentation:devtools-console-closed
--only presentation:devtools-console --json` in Release on this PC, which the owner was using. Both rows ran
10,288 frames of 60 visible rows out of 10,000 at 2560x1440 on direct3d12, 72 sorts, 0 bytes allocated on the
frame thread and on the others:

| Row | Median | 99th percentile | Maximum | Hitches | Tools drawn | Console lines |
|-----|--------|-----------------|---------|---------|-------------|---------------|
| tools closed | 0.300 ms | 0.798 ms | 2.452 ms | 0 | nothing | 0 |
| tools open | 0.328 ms | 1.093 ms | 32.057 ms | 1 | 62 boxes, 1,183 characters | 10,288 |

The open row ran exactly one console line on every frame, refused none, and drew the tools in 4 interface draw
calls against the closed row's 2. **The added cost the row reports: a median of 0.0279 ms over the closed row,
against the 0.05 ms allowed - it held.** These numbers are not the quiet-PC measurement; they say the rows work
and, the maximum apart, sit inside their limits on a busy machine.

**The one frame over the maximum, and its suspected cause.** The open row's slowest frame was 32.06 ms, of
which 0.53 ms was the time to submit: the frame spent 31.5 ms neither drawing nor submitting, which is a frame
that was descheduled. The check beside it reported other programs using 68 to 77 % of this PC, and the closed
row - the same table, the same pump, the same 10,288 frames - had no frame over 2.45 ms while the open row's
99th percentile is 1.09 ms. So the suspected cause is the machine at that moment and not the tools. Making
anything faster is out of scope here; T9's quiet-window run is what decides it.

**Notes for review this change adds.** None that the guard scan flags. Two build-file changes the scene needs,
each with its reason in the project file: `Economicon.Cli` now references `Economicon.DevTools` (the suite
composes the tools; no verb that draws nothing makes that suite, so no run of `econ` that draws nothing loads
it), and ships `packs/economicon.devtools` beside the binary as it already ships the interface and audio packs
(the scene reads the tools' screens, theme and key out of it through the ordinary load path).

**Follow-ups noticed.**
- The fast tests of these two rows run the window at the full 2560x1440, unlike the other drawn scenes' tests,
  because the tools lay themselves out over the whole window and a narrow one leaves the console's Run button
  covered by the widget beside it. The frames and the rows are what keep them in the fast tier; both fixtures
  together finish in about a second.
- `DevToolsConsoleLoad` builds its own font library, glyph supply, glyph thread and interface drawer over the
  host, which is the third place in this project that does so (`FrameLoad`, `UiScene`). A shared piece for
  "an interface drawn over a host" would delete two copies; out of scope here.

## 2026-12-26, T3: the inspector, the plots and the profiler view over the drawn table

One row of `econ bench presentation`, `presentation:devtools-inspector` (`DevToolsInspectorLoad`, `.Setup.cs`,
`.Drawing.cs`, `.Report.cs`; `PresentationSuite.DevToolsInspector.cs`): the `table-load` table of 10,000 rows
by 8 columns drawn at 2560x1440 with the engine's development tools composed over it, their inspector paging a
1,000,000-row store, all thirty-two of their plots drawing a metric series and their profiler view showing the
systems of a two-hundred-system world. The row is held to a 99th percentile of 6.9 ms and a maximum of 13.9 ms
and reports whether each held. The goal's second budget - what one metric series costs in memory after 1,000
and after 1,000,000 ticks - is read in the scene's setup (`MetricSeriesMemory`) and reported in the row's
counts.

The world the tools inspect is new (`InspectedWorld`): one table store of a million rows the inspector pages,
thirty-two metric counters the plots draw, and one system that writes a row and records every series on each
tick, run beside `ScheduleLoadModule`'s two hundred systems - the number the budget names. The host plays it at
its fastest rate, 1,000 ticks a second, so the one state channel answers about as often as a frame runs. The
composition of the tools is the sample program's, now shared with the console row (`ToolsOverAHost`), and the
three panels are driven exactly as a developer or an agent drives them: the store typed into the inspector's
field and its open button clicked, the systems button clicked, each series typed into the plots' field and
the add button clicked, and the forward button clicked every sixteenth frame of the measured window.

**Evidence.** `pwsh -NoProfile -File scripts/check.ps1`: `GREEN in 109.3s`. The tests: `DevToolsInspectorLoadTests`
in `Economicon.Cli.Rendering.Tests`, 9 tests, which hold the store's million rows, the sixteen a page shows,
the sixteen the inspector is showing, all thirty-two plots holding points and all thirty-two drawn, the 202
systems and the sixteen the profiler shows, the pages turned with none refused, the two metric-series
readings, and the row's own faults empty; `InspectedWorldTests` and `MetricSeriesMemoryTests` in
`Economicon.Cli.Tests`, 7 tests, which hold the store, the series and the systems as the state queries answer
them and the two readings of what a series costs;
`InterfaceSceneBudgetTests.DevToolsInspector_IsHeldToItsGoalsTimesAndReportsItsBytes`; and
`PresentationSuiteTests.Scenarios_OfThePresentationSuite_AreEveryDrawnSceneInTheOrderAPassRunsThem`, which
gained the row (a test the task changes by adding a row to the suite).

**What I looked at, not only the tests.** `econ bench presentation --only presentation:devtools-inspector --json`
in Release on this PC, which the owner was using: 10,288 frames at 2560x1440 on direct3d12, median 0.470 ms,
99th percentile 0.774 ms, maximum 1.709 ms, 0 hitches. The row's own counts say it was the scene asked for: a
store of 1,000,000 rows paged 16 at a time, 643 pages turned and 643 answered with none refused, 32 of 32
plots drawn in 3,392 points, 202 systems with 16 of them on the profiler's page, 231 boxes and 2,726
characters of the tools drawn in 5 interface draw calls, and both metric-series readings 0 bytes. The table's
re-sort really is its heaviest frame: a sorting frame's median was 0.392 ms against 0.010 ms for the frames
between sorts, and the slowest frame of the pass was a sorting one. The only failure the run reported is the
missing baseline, which is T9's to record on a quiet PC. These numbers are not the quiet-PC measurement: they
say the scene works and is inside its limits on a busy machine.

### Decision: how one metric series' memory is read (T3, 2026-12-26)

**Options:** (a) the bytes the sampling thread allocates between a series' first sample and its last, for a
run of 1,000 ticks and a run of 1,000,000; (b) the managed memory a live sampler holds, taken as the change in
`GC.GetTotalMemory(true)` around building and sampling it; (c) the bytes the series' own arrays occupy, worked
out from its capacity and its merged levels.
**Sources:** the experiment itself. `MetricSeriesMemory.BytesOverTicks` reads 0 for both runs and a million
ticks of it take about 60 ms, so both readings fit in a fast test (`MetricSeriesMemoryTests`, 3 tests in
59 ms). `MetricSampler` merges ten points of each level into one of the level above over three levels
(`MetricSampler`, `LevelCount`), so a series can only keep more history by allocating.
**Chosen:** (a). It is exact on every machine, where (b) is a figure that moves with whatever else the process
is holding and would be read differently on each run, and (c) would restate the shape of the sampler's own
arrays rather than measure anything. The goal's own budget line calls this reading "a count".

### Notes for review this change adds

- None of this change's own. The one note the scan reports, `src/Economicon.UI/PublicAPI.Unshipped.txt`, is
  T1's and has its reason in that task's entry.

### Follow-ups noticed

- Every page the inspector turns costs the frame thread about 1,125 bytes, because the inspector and the
  profiler read their answer with a JSON document where the plots read theirs with a reader over the bytes
  (`Inspector.ReadWhatTheRunAnswered`, `ProfilerPanel.ReadWhatTheRunAnswered`, against
  `MetricPlots.Answers.cs`). A developer holding the forward button down pays it once a click; nothing is
  allocated per plot, per point, per system or per pass, which a fast test holds. Making the two panels read
  the way the plots do is a follow-up for the tools' own goal, not for this one (questions.md, A4).
- The tools' composition over a host is now one place (`ToolsOverAHost`), which deleted the copy T2 had left
  in `DevToolsConsoleLoad.Setup.cs`. The `FillTheAtlas` loop is still copied in six scenes, as T1 noted.
- The scene puts a value in the tools' entry fields through `EditableText.Show` rather than typing it, because
  a field keeps what was typed into it and thirty-two series names would land on the end of one another. A
  developer's select-all-and-retype comes to the same thing; typing with a clear between would need a way to
  clear a field by widget ID, which nothing in the engine has yet.

## 2026-12-26, T4: mod-development mode reloading a layout, a theme and a text file under a running screen

Two rows of `econ bench presentation`, `presentation:mod-dev-mode-off` and `presentation:mod-dev-mode`
(`ModDevModeLoad` with `.Setup.cs`, `.Edits.cs`, `.Report.cs`; `ModDevModePack`, `ModDevModeView`;
`PresentationSuite.ModDevMode.cs`). The scene draws a screen out of an unpacked pack folder frame after
frame, and on the row with the mode on an editor saves that pack's layout file, its theme file and its text
file in turn. Each save travels the whole way the mode carries it - the watcher, the read off the frame
thread, the switch and the screen built again - and the row reports the time from each write to the frame
that first drew what it said, against the 1 second the measurement allows, and the slowest frame of the pass
against 13.9 ms. The wiring is the sample program's (`SampleScene.Run.PresentationReloadOverTheScene`): the
game owns the watcher, the engine owns everything hard. The mode itself is the engine's own switch
(`ModDevelopmentMode` over a `PlayerSettings` of the scene's own), read once where a game's program reads it,
so the two rows differ by the switch and not by a flag of the scene's.

The row with the mode off composes none of it: no watch is made, no read begun and no save written, and the
bench holds its frame thread to no byte at all (`MayAllocate` is false for that row alone).

**Evidence.** `pwsh -NoProfile -File scripts/check.ps1`: `GREEN in 107.6s`. The tests:
`ModDevModeLoadTests` (7) and `ModDevModeOffLoadTests` (4) in `Economicon.Cli.Rendering.Tests`, which hold the
three saves each drawn on the screen, each timed from its own write and inside its second, the watcher
present in the one row and absent in the other, the screen built again once per save with no read refused, 0
bytes a frame with the mode off, and both rows' faults empty;
`InterfaceSceneBudgetTests.ModDevMode_IsHeldToItsGoalsFrameTimeAndToNoByteWithTheModeOff` (2 cases) and
`ModDevMode_RunsTheRowWithTheModeOffBeforeTheRowWithItOn`; and
`PresentationSuiteTests.Scenarios_OfThePresentationSuite_AreEveryDrawnSceneInTheOrderAPassRunsThem` gained the
two rows (a test the task changes by adding rows to the suite). The whole 11-test fast fixture runs in about
0.7 s of assertions over one pass per row; the pass itself waits out three of the watcher's own 250 ms quiet
windows, which is the one wait here that cannot be made shorter without settling a burst the editor had not
finished writing.

**What I looked at, not only the tests.**
`econ bench presentation --only presentation:mod-dev-mode-off --only presentation:mod-dev-mode --json` in
Release on this PC, which the owner was using. Both rows drew the 20-widget screen at 2560x1440 on
direct3d12, 1 interface draw call:

| Row | Median | 99th percentile | Maximum | Hitches | Frames | Frame-thread bytes |
|-----|--------|-----------------|---------|---------|--------|--------------------|
| mode off | 0.031 ms | 0.062 ms | 0.724 ms | 0 | 1,061 | **0** |
| mode on | 0.030 ms | 0.087 ms | 6.406 ms | 0 | 23,384 | 0 outside a save, 74,992 over the three saves |

**The three saves, and whether each held.** The mode-on row saved all three files and drew all three:
**the layout in 280.0 ms, the theme in 252.9 ms and the text in 252.6 ms, against the 1 second allowed - each
held**, with 3 saves seen, 3 reads begun, 3 reads put in use, 3 screens built again and **0 refused**. The
slowest frame of the pass was 6.41 ms against the 13.9 ms allowed, and no frame passed the threshold, so
**the frame limit held too**. Roughly 250 ms of each timing is the watcher's own quiet window, which matches
what the mode's own goal measured by hand (297 to 300 ms, `work/m5-mod-dev-mode/progress.md`, T2 and T3). The
mode-off row's last frame reads the label, the wording and the panel colour the pack's files were read with,
and the mode-on row's reads the three the saves put there. The only failure either row reports is the missing
baseline, which is T9's to record on a quiet PC. These numbers are not the quiet-PC measurement: they say the
rows work and sit inside their limits on a busy machine.

**Where the mode-off row's claim stops.** The row shows that this scene starts no watch, reads nothing again
and allocates nothing - what a scene can show about itself. That no assembly of the mode is even loaded in a
build that ships is proved where it can be, on a Release run of the sample
(`tests/SampleScene.Run.WithTheModeOff.Tests/ModeOffCostsNothingTests.cs`, `work/m5-mod-dev-mode`, T9). A
`FileSystemWatcher` on Windows is served by the thread pool and starts no thread of its own, so "no watcher
thread" is shown by no watch being made at all.

### Decision: what screen the reload scene runs, and out of which pack (T4, 2026-12-26)

**Options:** (a) a pack of the scene's own, generated as the other bench scenes generate theirs, shaped like
the sample screen; (b) a copy of `samples/SampleScreenPack`; (c) a copy of `packs/economicon.devtools`, the
screen the mode's own goal reloaded.
**Sources:** read this session - `samples/SampleScreenPack/pack/defs` holds `look.json` and `screens.json`
and no text file at all; `packs/economicon.devtools/defs/texts.json` declares one `engine:ui-language` and
not one `engine:ui-text`, and the tools' labels stand in their layout files; `src/Economicon.UI/TextType.cs`
and `ScreenLibrary.Load.cs:253` show that a widget reaches a wording through its `says` field, which neither
pack uses. `BenchPackFixture` is how `ScreenOpenUnderLoad` and `ReloadUnderLoad` keep a generated pack on the
disk and put it back pristine for every pass.
**Chosen:** (a). The measurement names three files and each one's change has to show on the screen for its
timing to mean anything; with no wording in either shipped pack, a text edit to them could not reach a
screen. A pass also saves over these files, and nothing committed may be saved over. The engine path measured
is identical either way (questions.md, A5).

### Decision: which frames of a reloading pass are held to no byte (T4, 2026-12-26)

**Options:** (a) hold only the frame that swaps the screen apart, as a first cut did; (b) hold apart every
frame while a save of the pass is on its way to the screen; (c) report the bytes and judge nothing, as the
inspector row does.
**Sources:** the experiment itself. With (a) the fast test reported 30,640 bytes on "the other frames",
because a read runs in the background over many frames and the warming over the last of them, and
`PresentationSwitch.Advance` allocates on those - frames that belong to the reload and not to the steady
state. With (b) the Release pass reports **0 bytes on the frame thread outside a save** over 23,384 frames
and 74,992 over the three saves together, about 25 KB a save, which is what binding a 20-widget screen costs
and is paid once a save rather than once a frame.
**Chosen:** (b). It is the promise worth making and the stronger one: a game in this mode that is not being
edited allocates nothing at all, and the row faults on the first byte of such a frame
(`ModDevModeLoad.Faults`). (c) would have given the owner a number with nothing judging it when the goal's
own budget for the mode off is a byte count.

### Notes for review this change adds

- None of this change's own. The one note the scan reports, `src/Economicon.UI/PublicAPI.Unshipped.txt`, is
  T1's and has its reason in that task's entry.

### Follow-ups noticed

- A refused read - a modder saving a mistake - is reported by the scene (`readsRefused`, `lastFault`) and
  faults the row, but no test of this goal saves a mistake: that behaviour is the mode's own goal's and is
  tested there (`PresentationReloadOverARealFolderTests`, `ToolsScreenReloadTests`). A row that saved a
  mistake and then fixed it would measure what a modder's wrong edit costs; nothing in this goal asks for it.
- The scene's `_readsOnTheFrameThread` can only fire if this scene's own `OnAThreadOfItsOwn` were changed to
  run the read inline. It is a guard on the wiring rather than on the engine, as `ThemeSwitchLoad`'s is.
- `FillTheAtlas` is now copied in a seventh scene, as T1 and T3 both noted; a shared piece for "an interface
  drawn until its glyphs settle" would delete six copies. Still out of scope.
- The two fast fixtures leave their pack folders under the machine's temporary folder, as every other bench
  scene with a generated pack does; nothing cleans them up and the next pass rewrites them.

## 2026-12-26, T5: the idle game's frame on every screen, an autosave during play, an eight-hour catch-up

Seven new rows of `econ bench idle`, beside the tick row that was already there: `presentation`-style drawn
rows named `idle:frame-workshops`, `idle:frame-market`, `idle:frame-upgrades`, `idle:frame-yard`,
`idle:frame-settings`, `idle:frame-saving` and `idle:catch-up` (`IdleFrameLoad` with `.Setup.cs` and
`.Report.cs`, `IdleGamePacks`, `IdleGameSuite.Frames.cs`). Each opens the idle game as a player starts it -
`IdleGameRun`, the program's own composition - over a copy of the game's shipped packs with the workshop kinds
patched to stand 1,000 workshops from the first tick, draws it offscreen at 2560x1440, and shows one screen for
the whole pass. The saving row turns the game's own save timer on and holds its measured window open until a
save has been written in full; the catch-up row writes a save, puts its file back eight hours, opens the game
again from it with a cap that carries the whole absence, and holds its window open until every missed tick has
run. Every row reports its frame times against the 6.9 ms 99th percentile and the 13.9 ms maximum the goal
states and says whether each held; the catch-up row alone is measured with nothing judging it and reports what
it took, which is the number the epic sets its budget from.

**Evidence.** `pwsh -NoProfile -File scripts/check.ps1`: `GREEN in 105.9s`. The tests:
`IdleFrameLoadTests` (11) in `Economicon.Cli.Rendering.Tests`, which run a short version of each row through
the same code and hold 1,000 workshops standing, 1,000 drawn on 1,000 patches of yard, the screen each row
drew for every one of its frames, the fixture's own copy of the packs, a save of the game's own timer written
inside the measured frames, every tick of a shorter absence run inside them with the time it took reported, the
last frame as JSON, the row names, and the rows covering every screen the pack declares read out of the pack's
own layout file; and `IdleGameBenchTests` in `Economicon.Cli.Tests`, which gained
`Scenarios_TheIdleGamesSuite_HoldADrawnRowForEveryScreenTheSavingAndTheCatchUp` and
`Scenarios_OfTheIdleGamesDrawnRows_AreJudgedAgainstTheGoalsFrameTimesAndNoByte`. Falsified both ways: with the
pack patched to 999 workshops all five screen tests fail on the count, and with the save timer set past the
row's window the saving test fails on the save that never came. The whole 11-test fixture runs in about 5 s,
no test over 2 s (each timed on its own: 0.18 s a screen, 1 s saving, 2 s catch-up).

**What I looked at, not only the tests.** `econ bench idle` in Release on this PC, which the owner was using,
all eight rows in one process on direct3d12 at 2560x1440, 2 frames in flight:

| Row | Median | 99th percentile | Maximum | Frames | Frame-thread bytes |
|-----|--------|-----------------|---------|--------|--------------------|
| `idle:frame-workshops` | 0.096 ms | 0.122 ms | 0.877 ms | 1,001 | **0** |
| `idle:frame-market` | 0.103 ms | 0.124 ms | 0.154 ms | 1,001 | **0** |
| `idle:frame-upgrades` | 0.092 ms | 0.122 ms | 1.341 ms | 1,001 | **0** |
| `idle:frame-yard` | 0.090 ms | 0.108 ms | 0.150 ms | 1,001 | **0** |
| `idle:frame-settings` | 0.096 ms | 0.154 ms | 1.105 ms | 1,001 | **0** |
| `idle:frame-saving` | 0.095 ms | 0.112 ms | 1.221 ms | 9,597 | **0** |
| `idle:catch-up` | 0.098 ms | 0.118 ms | 1.582 ms | 28,652 | **0** |

**Whether each limit held.** Every screen is inside the 6.9 ms 99th percentile by a factor of about fifty and
inside the 13.9 ms maximum by a factor of ten, and so is the frame while the game saves itself: **all seven
held**, on a PC the owner was using. The saving row wrote 1 save inside its own frames and the catch-up row
**carried eight hours - 576,000 ticks of the game - on in 2.819 s**, 573,800 of them inside its measured window
and the rest during its warm-up, with none left to run. Each row drew 1,000 workshops on 1,000 patches of yard
under its screen's own widgets (7 on the yard to 19 on the settings) and words (31 to 217 characters), in 2 or
3 interface draw calls, with 0 frames on another screen. `econ bench idle --only idle:frame-market --json`
carries the whole of it nested under the scenario, the budgets among it
(`budgetPercentile99Nanoseconds 6900000`, `budgetMaximumNanoseconds 13900000`, `timeBudgetsJudged true`). These
are not the quiet-PC measurement: they say the rows work and sit well inside their limits on a busy machine.
The only failure any row reports is its missing baseline, which is T9's to record. `idle:game-load` reports
the same, and did before this task: its stored baseline was recorded on this CPU at 16 logical processors and
the machine now reports 32.

### Decision: how econ's bench rows reach the idle game's drawing side (T5, 2026-12-26)

**Options:** (a) reference the game's own program, `samples/IdleGame.Run`, and drive `IdleGameRun` as the
game's rendering tests do; (b) reference `samples/IdleGame.Presentation` and compose the game inside econ, as
`FrameLoad` composes the sample scene; (c) a documented command over `IdleGame.Run` itself rather than a bench
row.
**Sources:** read this session - `IdleGameRun` already exposes every hook a row needs (`Frame`, `Screens.Show`,
`AskForASave`, `SavesWritten`, `CatchingUpStill`, `TicksCaughtUp`, `Away`, `HasPlayed`, `Host`) and is driven
offscreen by `tests/IdleGame.Rendering.Tests` (`ScreensFromThePackTests`, `CarryingOnFromASaveTests`), which is
where the backdated-save recipe and the 1,000-workshop pack patch come from; `IdleGameRun.cs` is over 1,200
lines of composition, so (b) would be a second assembly of the same game; `IdleGameReport` carries no frame
time and judges no limit, so (c) reports none of what the acceptance asks for. `PresentationArchitectureTests`
bans no such reference, and econ already references `samples/IdleGame` and `samples/SampleScene.Presentation`
for the same reason.
**Chosen:** (a). A row that measured a game assembled differently would measure a game nobody plays, and (a)
is also by far the least new code. The program's public API files stay empty by design, so econ reaches it from
inside through `InternalsVisibleTo` as its two test projects already do - named `econ`, which is what the
assembly is called. The experiment that settled the shape: the reference also brings the game's look, screens
and keys packs beside econ with no content line of econ's own, which a build and a listing of
`bin/Release/net10.0/samples` confirmed.

### Decision: the reference is aliased (T5, 2026-12-26)

**Options:** (a) an `Aliases="idlegame"` reference and `extern alias` in the four files that use it; (b) move
the shared control wiring of `src/DrivenHost` into an assembly both programs reference; (c) make the game's own
types public instead of visible, which needs no alias.
**Sources:** the experiment. Without an alias the build failed with 21 CS0436 errors: every program serving a
game host compiles `src/DrivenHost/*.cs` into itself rather than sharing it (`DrivenTicks.cs` says why), so
`ScreenArguments`, `ScreenControl`, `AskedArguments`, `DrivenClick` and `Screenshotted` exist in both econ and
`IdleGame.Run`, and internals visibility makes the game's copies visible in econ's compilation.
**Chosen:** (a). Four `extern alias` lines against (b)'s change to a decision another goal took on purpose,
or (c)'s change to the game program's stated invariant that nothing outside it consumes a type of its own.
Nothing of either project's design moves.

### Decision: whether a row is declared per screen or one row draws them all (T5, 2026-12-26)

**Options:** (a) a row per screen, named after the screen, with a test holding the row list to every screen the
pack declares; (b) one row that shows each screen in turn; (c) rows built by reading the pack when the suite
lists its scenarios.
**Sources:** the acceptance says "a row per screen", and a row's name is what a baseline is stored under
(`BenchmarkScenario.MeasuredUnder`, `benchmarks/README.md`); `econ bench --list` and `BenchSuitesTests` call
`Scenarios()` with no content loaded, so (c) would read pack files in the listing path.
**Chosen:** (a). (b) would fold five screens into one median and give the epic one number where it asked for
five. (c) would make the row set, and so the stored baselines, move with a mod. The coverage the acceptance
asks for is proved instead by a test that reads every `engine:screen` out of the pack's own layout file and
holds the suite's list equal to it, so a screen added to the pack and left out of the rows fails the check.

### Notes for review this change adds

- None of this change's own. The one note the scan reports, `src/Economicon.UI/PublicAPI.Unshipped.txt`, is
  T1's and has its reason in that task's entry.
- Two tests of `Economicon.Cli.Tests` changed because this task changes what the suite holds:
  `Scenarios_TheIdleGamesSuite_HoldTheWholeGameOverAHundredThousandWorkshops` took the suite's one scenario
  with `Single()` and now takes the first of eight, and
  `Bench_TheIdleGamesSuite_RunsEveryTickOfTheGame_OverEveryWorkshopWithNoByteAllocated` now names
  `--only idle:game-load`, because the suite's drawn rows need a GPU device and that project runs headless.

### A bug this task's own review caught

The three factories that make a row at the budget's size delegated to the overloads a test uses, so every
measured row would have read and saved into the fixture's folders. Each now names its own
(`IdleFrameLoad.SavingFolder`, `CatchUpFolder`, `NameOf`), and the fast tests hold a fixture's content root to
the `-test` suffix, which fails if the two ever share a folder again.

### Follow-ups noticed

- The rows report no picture (`BenchmarkScenario.SavePicture`): `GameHost.TryCaptureFrame` asks the *next*
  frame to be captured, so a row would have to draw one more frame after its pass to leave a file. What the
  last frame drew is in the row's JSON instead, which is what an agent reads. A picture per row would need
  that one extra frame and nothing in this goal asks for it.
- The saving row's other-thread bytes are the host's loading threads' alone: the thread a save's bytes are
  written on counts its own and `IdleGameRun` does not report it. A number for it would need a property on the
  game's own `SavedGames`, which is the game's goal's to add.
- `IdleGamePacks` repeats the pack copy and the `startingCount` patch that `tests/IdleGame.Rendering.Tests`
  does in `ACrowdedGame`, because that helper is in a test project econ cannot reference. A shared fixture
  would delete one of the two.
- The catch-up row's absence ends inside the row's own frames here, but a few thousand of its ticks run during
  the warm-up and are reported apart. A row whose warm-up were much longer than its absence would fault on
  "the catch-up was over before the measured window opened" rather than report a short number, which the fast
  test's thirty-minute absence is picked to stay clear of.

## 2026-12-26, T6: the report flow from the press to the bundle written

`presentation:moment-report` draws the sample at 2560x1440 over the representative snapshot world (the
sample's own world plus the million-row grid the snapshot and save budgets were set on) and runs the whole
report flow twice through the keyboard and the pointer: the hotkey press, the request, the screenshot, the
world copy, the note typed, submit, the bundle written. It runs hidden and takes a real window from
`econ bench presentation --only presentation:moment-report --visible-window`.

New: `src/Economicon.Cli/MomentsOverAHost.cs` (the engine's moment reports composed over a `GameHost` through
the public module API, the way a game's program does it), `MomentReportLoad*.cs` (the scene, its setup, its
flow and its report), `MomentReportShape.cs`, `MomentReportLookModule.cs`,
`PresentationSuite.MomentReport.cs`, and `tests/Economicon.Cli.Rendering.Tests/MomentReportLoadTests.cs`.
`--visible-window` is a new `econ bench` word; `GameHost.PicturesBeingWritten` is a new property on the host.

### What it reports

Request-to-evidence-ready and submit-to-complete are two separate times with the typing between them left
out, per report, beside the bytes the copy allocated on the simulation thread, the bytes the save wrote in
the background, the frame thread's own bytes split into idle frames and flow frames, and the memory still
held after the last file is closed. The screenshot stage is reported as the first poll at which no picture is
still being written, which is an upper bound on it. The second report's completion is held inside the scene's
own save write until 64 frames have been drawn, and the output reports those frames as a count and as their
individual times rather than asserting they ran.

### Evidence

- `pwsh -NoProfile -File scripts/check.ps1`: `[ok] build 12.0s`, `[ok] tests (fast) 152.8s`,
  `[ok] guard scan 9.2s` — green in 174.1s.
- `dotnet test tests/Economicon.Cli.Rendering.Tests --filter "FullyQualifiedName~MomentReportLoadTests"`:
  8 of 8 green. The ones that carry the acceptance:
  `Pass_OverTheReportFlow_PublishesEveryReportWithNoFault`,
  `Pass_OfEachReport_RanItsStagesInTheOrderTheFlowAsksFor`,
  `TheTwoLatencies_OfTheFirstReport_AreTimedApartWithTheTypingInNeither`,
  `Pass_WhileTheReportsCompletionWasHeld_WentOnDrawingTimedFrames`,
  `Pass_OfTheScreenshot_FinishedInsideItsUpstreamSecond`,
  `Pass_OfTheIdleFrames_AllocatedNoByteOnTheFrameThread`.
- `dotnet test tests/Economicon.Cli.Tests --filter "...BenchHostTraceOptionsTests|...InterfaceSceneBudgetTests"`:
  31 of 31 green.
- Falsified both measurements: with the hold removed,
  `Pass_WhileTheReportsCompletionWasHeld_WentOnDrawingTimedFrames` fails at 0 frames and the row reports the
  fault; with submit-to-complete timed from the press instead of the submit,
  `TheTwoLatencies_OfTheFirstReport_AreTimedApartWithTheTypingInNeither` fails (0.1847 s against a 0.0975 s
  span). Both reverted.

### The numbers on this PC (the owner was gaming; direct3d12, 2560x1440, hidden, 1,000,000 grid cells)

`econ bench presentation --only presentation:moment-report --pictures ... --json`, 10,240 measured frames:
median **43.0 µs**, 99th percentile **131.3 µs** — both far inside the 6.9 ms budget — and a maximum of
**73.5 ms**, which **misses the 13.9 ms budget**, so the row reports it as a failure. The single frame over
budget is the first press: `frame:pump` 61.4 ms (the picture is selected, the capture's slot and thread are
made on the first capture, and the note box's screen is built and laid out for the first time) plus
`frame:views` 10.9 ms (the box's first draw). The second, warm press costs about 1.2 ms. Per goal.md this is
reported with its evidence and its suspected cause, not fixed here (*Out of scope: Making anything faster*).

Both reports published. Cold report: evidence ready 203.4 ms after the press, bundle 24.1 ms after the
submit, screenshot at most 74.9 ms. Held report: 109.7 ms, 0.8 ms, at most 9.2 ms. 64 frames were drawn and
timed while completion was held, over a 2.7 ms hold. `frameThreadBytesOfIdleFrames 0` over 1,024 idle frames,
`frameThreadBytesOfFlowFrames 131,832`, `bytesTheCopyAllocatedOnTheSimulationThread 67,117,704`,
`bytesTheSaveWroteInTheBackground 1,083,552`, `copyOfTheWorldMicroseconds 8,056`,
`memoryStillHeldAfterTheLastFileClosed 48,979,728`. The second failure the row prints is the missing baseline
for this machine, which is T9's to record on the quiet PC.

I also looked at the row's picture (`--pictures`): the last frame shows the note box open over the sample's
figures, which is what the flow should be showing when the pass ends.

### Decision: where the moment reports are composed for the scene (T6, 2026-12-26)
**Options:** (a) compose them in econ over a `GameHost` through the public module API, the way
`ToolsOverAHost` already does for the developer tools; (b) reference `samples/SampleScene.Run` and use its
`TheMomentsOfTheSample`, as T5 referenced the idle game.
**Sources:** `samples/SampleScene.Run/SampleScene.Run.csproj` and its `extern alias` of `src/DrivenHost`
(referencing it from econ gives CS0436 on the duplicated host types); `src/Economicon.Cli/ToolsOverAHost.cs`,
which is the same composition done in econ; `Economicon.Moments.MomentReporting` and `Economicon.Reports`.
**Chosen:** (a). `TheMomentsOfTheSample` is internal to a program econ cannot reference without the alias
clash, and the scene has to own the save's `WriteTheState` delegate so it can hold background completion
inside the write, which a composition it does not own cannot give it. The cost is that econ now composes the
box itself (one file) and carries a project reference to `Economicon.Moments`, which also carries the
`economicon.moments` pack beside econ.

### Decision: what world the flow runs over (T6, 2026-12-26)
**Options:** (a) the sample's own world, whose copy is small; (b) the sample's world plus `AutosaveLoadModule`'s
1,000x1,000 grid, the world the snapshot and save budgets were set on.
**Sources:** `src/Economicon.Cli/AutosaveLoad*.cs` (the grid and its budgets); goal.md T6, "over the
representative snapshot world".
**Chosen:** (b). The picture stage stays the sample's, and the copy and save stages are the size the
snapshot budget was set at — 67 MB copied in 8.1 ms, 1.08 MB written — which is what makes the two latencies
mean anything.

### Decision: how the held frames are measured rather than asserted (T6, 2026-12-26)
**Options:** (a) block the report's completion inside the scene's own save-write delegate until the frame
thread has counted its frames, and report each frame's time; (b) read the host's frame counter before and
after the background work and report the difference.
**Chosen:** (a), one line: (b) would report a count the scene cannot pin to the window the hold was open, and
the acceptance asks for the frames' times, not only that frames ran. The hold gives up after 2 s and reports
a fault if the frames do not arrive, so the row cannot hang.

### Notes for review this change adds

- `src/Economicon.Host/PublicAPI.Unshipped.txt`: `GameHost.PicturesBeingWritten` is declared, because the
  screenshot stage cannot be timed from outside the capture thread any other way — the capture callback runs
  there and a row must read the stage from the frame thread.
- `tests/Economicon.Cli.Tests/PresentationSuiteTests.cs`:
  `Scenarios_OfThePresentationSuite_AreEveryDrawnSceneInTheOrderAPassRunsThem` lists the new row, because this
  task adds one to the suite.
- The `src/Economicon.UI/PublicAPI.Unshipped.txt` note the scan still reports is T1's, with its reason there.

### Follow-ups noticed

- The first press costs 73.5 ms because three first-time costs land in one frame (the capture's slot and
  thread, the box's screen build and layout, its first draw). Warming any of them during setup would take the
  row's maximum to about its second press, but goal.md puts making anything faster out of scope; T9 will
  record it as it stands.
- `MomentsOverAHost` duplicates the sample's composition of the box. Once a second scene needs it, the two
  should become one helper; today only this row does.
- The scene times the screenshot as "no picture still being written", an upper bound that includes the poll
  interval of one frame. A stage time from the capture itself would need the host to report when a capture
  ended, which nothing else needs yet.

## 2026-12-26 — T7: a jump to tick 9,000 of a 10,000-tick `core-load` recording

`main` had taken the replay scrubber while this goal ran, so the branch merged `main` first, as goal.md
directs. The merge was clean but not green: `idle-game-polish` had moved the idle game's yard screen into the
sample mod, so T5's row list named a screen the game's pack no longer declares. The yard row and its name in
`IdleFrameLoadTests` are gone; the game declares four screens and four rows measure them
(`fix: drop the idle game's yard row, whose screen moved into the sample mod`).

### What the scene is

`presentation:replay-scrub` (`ReplayScrubLoad.cs`, `.Recording.cs`, `.Setup.cs`, `.Report.cs`,
`ReplayScrubShape.cs`, `PlaybackTickTimes.cs`, row in `PresentationSuite.ReplayScrub.cs`).

Setup, none of it measured: a `ScenarioRun` of the shipped `core-load` scenario on a pool of eight writes a
10,000-tick recording and times every tick of it past the world's fill ticks and `core-load`'s own 300-tick
warm-up; the recording is read back and opened on a `ReplayScrub`; a `GameHost` is started with every
delegate of its session port a member of that playback, the development tools are composed over it through
`ToolsOverAHost` with their scrubber wired to the same playback, opened on the key their own pack binds, and
the playback is held by clicking the tools' own hold button by widget ID; a jump of the setup's own carries
the playback to tick 1,234 with frames drawn all through it, so every digit the panel writes a tick in is in
the glyph atlas, and then back to tick 0, which rebuilds its world.

Measured: at the first measured frame the scene orders `JumpTo(9000)` and the 10,240 frames that follow are
drawn while the jump re-simulates. The row's budget judges the frames; the scene times the playback's ticks
itself and faults the pass on the tenth.

### Evidence

- `pwsh -NoProfile -File scripts/check.ps1`: `[ok] build 16.6s`, `[ok] tests (fast) 66.5s`,
  `[ok] guard scan 6.3s` — green in 89.5s.
- `dotnet test tests/Economicon.Cli.Rendering.Tests --filter "FullyQualifiedName~ReplayScrubLoadTests"`:
  7 of 7 green in 3 s, over a 3,000-tick recording of a 4,000-entity `core-load` world, jumping to tick
  2,900 on the same eight threads. The ones that carry the acceptance:
  `Counts_OfThePass_HoldTheRecordingTheTickJumpedToAndTheThreads`,
  `Jump_OfThePass_ReachedTheTickItWasAskedFor`,
  `Pass_WhileTheJumpRan_DrewAndTimedEveryMeasuredFrame`,
  `Pass_OfTheJump_ReportsThePlaybacksTickMedianBesideTheRecordedRuns`,
  `Pass_WhileTheJumpRan_AllocatedNoByteOnAnyThreadOfTheScene`.
- `dotnet test tests/Economicon.Cli.Tests --filter "...InterfaceSceneBudgetTests|...PresentationSuiteTests"`:
  35 of 35 green.
- Falsified both measurements. With the panel's own warm jump removed,
  `Pass_WhileTheJumpRan_AllocatedNoByteOnAnyThreadOfTheScene` fails at 4,840 bytes on the glyph thread — the
  same 4,840 the measured row reported before the warm-up was added. With the measured jump shortened to one
  tick so it lands inside the window, four tests fail and the scene's own faults report all four conditions
  ("the jump was for tick 2900 and the playback stands at 1", "2 of the 6 measured frames were drawn while
  the jump ran", "the jump timed 1 of the playback's ticks, where a median needs at least 16", "the
  playback's tick median ... is over its limit of 110 %"). Both reverted.

### The numbers on this PC (direct3d12, 2560x1440, hidden, a playback on 8 threads)

`econ bench presentation --only presentation:replay-scrub --json`, 10,240 measured frames, Release:

| | median | 99th | maximum |
|---|---|---|---|
| frame | **0.070 ms** | **0.103 ms** | **1.576 ms** |
| the playback's tick | **1.663 ms** | 2.0 ms | — |
| the recorded run's tick | **1.712 ms** | 1.9 ms | — |

**No frame went over 13.9 ms** — 0 hitches, and the slowest frame is an eighth of the budget. The playback's
tick median is **97 %** of the median of the run that recorded it, inside the tenth the goal allows. Every
thread of the measured window allocated **0 bytes**: the frame thread, the pool the playback's chunks go to,
the host's loading threads, the glyph thread and the watch that times the ticks. The jump reached tick 9,000
of a 10,000-tick recording of 210,170 bytes, 9,000 of its ticks timed and none missed, 10,240 of 10,240
measured frames drawn while it ran. The row's one remaining failure is the missing baseline for this machine,
which is T9's to record.

Four runs in all. One of them, while the owner's game was running beside it, read a playback tick median of
2.073 ms against the recorded run's 1.769 ms — **117 %**, over the tenth — with a slowest playback tick of
470 ms. The three quieter runs read 94 %, 97 % and 98 %. The limit is a ratio of two medians measured minutes
apart in one pass, so a load that lands on the second half of the pass moves it; T9's quiet window settles it.

I looked at the row's picture (`--pictures`): the scrubber panel reads "recording : jumping to 9000, at tick
409 of 9999" with the time strip saying "Tick 0, held at speed 3", which is what the panel should be showing
on the last frame of a jump under a held run.

### Decision: what the playback's tick median is read against (T7, 2026-12-26)
**Options:** (a) the ticks of the `core-load` run that wrote the recording, timed in the same pass; (b) a
second, unrecorded `core-load` world built beside it, ticked for its own 300 + 1,001 ticks, as
`engine:core-load` measures itself.
**Sources:** `src/Economicon.Cli/EngineSuite.ReplayLoad.cs`, whose `MedianLimit` reads
`engine:core-load-replay` against `engine:core-load-run-report` at the same 110 % — the repo's existing
answer to this exact question; `src/Economicon.Cli/EngineSuite.CoreLoad.cs`
(`ACoreLoadWorldFilledToSize`), the ~30 lines a second world would duplicate.
**Chosen:** (a). It is the engine's own convention for a replay's tenth, the two medians are then of the same
world over the same ticks on the same threads in one pass and differ in the recording and the playback alone,
and it costs no duplicated world builder. Its known bias is that the reference carries the recording's own
per-tick cost, which `engine:core-load-run-report` holds to `econ bench`'s regression tolerances against
plain `core-load`, so the reference is at most a few percent high — the forgiving direction. Hitch capture is
off on the recording run, where `core-load-run-report` has it on, so nothing the goal does not ask for is in
the reference.

### Decision: how the playback's ticks are timed (T7, 2026-12-26)
**Options:** (a) a watch thread of the scene's own that reads the tick the playback publishes and times the
interval between two of them; (b) the per-system times the world already keeps, summed per tick
(`WorldSystemTimes`); (c) a fixture module in both the recorded world and the playback with a system at each
end of the tick.
**Sources:** `src/Economicon.Persistence/ReplayScrub.Playing.cs` — the jump runs on the playback's own thread
and publishes its tick per tick, and nothing it exposes reports what a tick took; `src/Economicon.Sim/World.cs`
(`GetSystemTime`, `TimedTickCapacity`); `src/Economicon.Persistence/ReplayRecordedElsewhereException.cs`,
which refuses a playback whose module list differs from the recording's.
**Chosen:** (a). (b) measures the span of the schedule and leaves the playback's own extra per-tick work -
reading the recording's commands and comparing its checkpoint - outside the number, which is exactly the cost
the tenth is about, so the ratio would read near 1 by construction. (c) would have to go into the recorded
world as well to keep the module lists equal, and still measures only the schedule. (a) measures the whole
tick, as published, which is what the goal's limit is a promise about. It costs one thread that yields rather
than spins, it counts the ticks it did not get between rather than timing them as one (`jumpTicksMissed`, 0
in every run here), and its own thread allocated 0 bytes.

### Notes for review this change adds

- `src/Economicon.Cli/ToolsOverAHost.cs` gains two optional arguments, the time controls and the playback the
  scrubber panel moves, because this scene holds the run through the tools' own controls and wires their
  scrubber to the playback its host is running. Both are null for every caller that had neither.
- The `src/Economicon.Host/PublicAPI.Unshipped.txt` and `src/Economicon.UI/PublicAPI.Unshipped.txt` notes the
  scan still reports are T6's and T1's, with their reasons there.

### Follow-ups noticed

- The scene counts every thread it can read exactly - the frame thread, the host's loading threads, the glyph
  thread, the playback's pool and the tick watch - and not the playback's own thread, whose byte counter no
  other thread can read. That a replayed tick allocates nothing on the thread that plays it is already
  measured by `engine:core-load-replay`, which runs the same `PlayTo` on its own tick thread and is held to
  zero there.
- `DevToolsInspectorLoadTests.RunTick_OnAFrameThatNeitherAsksForAPageNorIsAnsweredOne_AllocatesNothingOnTheFrameThread`
  (T3's) failed once at 1,816 bytes in a check run while other programs used 47 % of this PC, and passed
  alone, beside this task's fixture, and in the green check afterwards (15 % busy). An allocation count that
  moves with the load is worth a look; nothing else of T3 moved.
- The scene composes the tools over its host itself, as the console and inspector scenes do. Four scenes now
  share that composition through `ToolsOverAHost`; a fifth would be the point to fold the view opening and
  the atlas fill into it too.

## 2026-12-26, T8: one command that runs every scene of the goal

`econ bench speed-scenes` measures all fourteen of them. It measures nothing itself: it runs each group of
scenes as an `econ bench` of its own, in a process of its own, reads the JSON report that pass printed, and
leaves a result per scene saying whether every limit that scene names held. A scene that misses a limit, and a
pass that could not be measured at all, leave the scenes after them measured all the same.

New: `src/Economicon.Cli/SpeedScenes.cs` (the inventory, as three passes), `SpeedScenePass.cs` (one pass and
the words `econ bench` is asked for it), `SpeedScenesRun.cs` (the run, the gathering and the reading of each
pass's report), `SceneResult.cs` and `ScenesReport.cs` (what it leaves, as text and as JSON),
`EconLaunch.cs` (how econ starts another econ of this same build),
`tests/Economicon.Cli.Tests/SpeedScenesTests.cs`, and `benchmarks/speed-scenes.md`. `econ bench` itself gained
six lines that answer to the name and one more in the list of suites; two of its existing branches moved into
methods of their own so the dispatch stayed inside the 50-line limit.

The three passes: the seven hidden presentation scenes (the tree read, the tools open and closed, the
inspector, mod development mode off and on, the scrubber's jump); the report flow on its own, with the visible
window its task asks for; the game's six (a frame on each of its four screens, the autosave during play and
the eight-hour catch-up). The game's screens are read from the game's own suite, so a screen its pack gains is
measured without this list being touched.

Whatever the run is asked for is handed to every pass as it was written - `--record`, `--baselines`,
`--pictures`, `--hitch-over` - so one `--record` run records a run of all fourteen scenes and five of them
write the baselines. `--only` and `--against` are refused: a run that measured fewer than every scene, or
judged this build against another build, is not this command's answer.

### Evidence

- `pwsh -NoProfile -File scripts/check.ps1`: `[ok] build 6.0s`, `[ok] tests (fast) 110.4s`,
  `[ok] guard scan 6.6s` - GREEN in 123.1s.
- `dotnet test tests/Economicon.Cli.Tests --filter "FullyQualifiedName~SpeedScenesTests"`: 10 of 10 green in
  under a second. They run the command over short versions of its own scenes - the real scene names, measured
  through the real verb on the fake clock of `TestBench`, with a baseline recorded for each so that only the
  one scene given ticks over the rig's budget misses anything. The ones that carry the acceptance:
  `Passes_OfTheSpeedScenes_HoldEverySceneTheGoalAdded`,
  `Passes_OfTheSpeedScenes_NameOnlyScenariosTheirSuitesDeclare`,
  `Passes_OfTheSceneWhoseCostIsReadAgainstAnother_HoldBothInOneOfThem`,
  `Measured_OverShortVersionsOfTheScenes_LeavesAResultForEveryScene`,
  `Measured_WhenASceneMissesALimit_LeavesAResultForTheScenesAfterItToo`,
  `Measured_WhenAPassCouldNotBeMeasured_SaysSoOfItsScenesAndMeasuresTheRest`,
  `Json_OfTheReport_HoldsEverySceneWithItsVerdictAndWhatWasMeasuredForIt`,
  `Documentation_OfTheCommand_NamesEverySceneItRuns`.

### What I looked at, not only the tests

The Release `econ.exe` ran the whole inventory on this PC while another lane used it in full (the CPU read
100 % throughout): **14 scenes, 14 results, 0 could not be measured**, in about four minutes, exit 1. Every
scene's one expected failure is the baseline this machine has not recorded yet, which is T9's. Two scenes
reported more:

- `presentation:devtools-console` **missed the added cost**: its median added 59,300 ns over the closed row's
  146,400 ns, where it may add 50,000. The pair was measured in the same pass, which is the whole reason the
  scenes are grouped: the limit reads as a number rather than as "that scene did not run before it in this
  pass". On a machine at 100 % this is the load as much as the tools; T9's quiet window settles it.
- `presentation:moment-report`, measured in a visible window for the first time, read a frame median of
  13.86 ms and a 99th percentile of 15.51 ms against the 6.9 ms budget, where the same flow hidden read 43 us
  and 131 us (T6). Two numbers that close together around a 72 Hz cadence are the screen pacing the frames,
  not the work. Recorded as an assumption for the owner (questions.md, A7).

Also looked at: `econ bench nosuchsuite` now names `speed-scenes` among the suites, and
`econ bench speed-scenes --only presentation:tree-read` is refused with the reason and measures nothing
(exit 2).

### Decision: how one command gathers scenes that live in different suites (T8, 2026-12-26)

**Options:**
- (a) **A pass per group, each in a process of its own**, gathered by the parent. `BenchPass` and
  `BenchComparison` already run `econ bench --json` as a child and read its report, so the mechanism exists
  here. Keeps every scene's own row name, so the first baselines T9 records are the scenes' own. A pass that
  dies takes only its own scenes. Costs three process starts a run - seconds against the four minutes a run
  takes - and about 300 lines.
- (b) **An aggregating suite**, as `PresentationAcceptance` is for the drawn inventory: one process, one pass,
  least code. But `BenchCommand.ScenariosOfTheSuite` matches a row to a suite by the pack in its name
  (`BenchCommand.Scenarios.cs`), so an aggregating suite must rename every row it gathers, as
  `PresentationAcceptance.AcceptanceNameOf` does. Each scene would then have two identities and need two
  baselines, and the one T9 is about to record would be under the aggregate's name rather than the scene's.
- (c) **Two documented command lines**, one per suite. No code, but it is not one command, nothing reports the
  fourteen together, and nothing stops a scene added to a suite from being left out.
- All three were read against a fourth constraint found while measuring: `presentation:devtools-console`
  declares `AddedCostLimit = AtMost50MicrosecondsOverTheClosedTools`
  (`PresentationSuite.DevToolsConsole.cs:77`), and `ScenarioJudgement` fails such a row with "did not run
  before it in this pass, so nothing says whether it is within the limit" unless the other scene was measured
  earlier **in the same pass** (`ScenarioJudgement.cs:138`). So no option that measures one scene per process
  is open at all.

**Sources:** read this session - `src/Economicon.Cli/BenchCommand.Scenarios.cs` (a suite is the pack of its
rows); `src/Economicon.Cli/PresentationAcceptance.cs` (`AcceptanceNameOf`, and why its rows carry names of
their own: "the acceptance window is a different workload from the scene's own and the two must not share an
identity"); `src/Economicon.Cli/ScenarioJudgement.cs:130-140` and `AddedCost.cs` (a pair must be measured in
one pass); `src/Economicon.Cli/BenchPass.cs` and `BenchComparison.cs:189-195` (econ already runs econ and
reads its report, and how it finds the assembly to start); `benchmarks/README.md` (the launcher and
`dotnet econ.dll` read 10 to 15 % apart, so a child is started the way its parent was); and the measured run
above, which is the evidence that a pass of seven scenes with the pair inside it reads the added cost as a
number.

**Chosen:** (a). It is the only one that keeps each scene's own identity, which is what T9 records baselines
under, and the only one that survives a scene taking its own pass down in a window nobody is watching. Its
cost - three process starts and the parent reading three reports - is seconds in a four-minute run.

### Decision: whether the scenes of this goal become a verb or a name of `econ bench` (T8, 2026-12-26)

**Options:** (a) a verb of its own, `econ scenes`; (b) a name `econ bench` answers to,
`econ bench speed-scenes`.
**Sources:** the experiment. (a) was built first and failed the check:
`EveryExitCodeTests.EveryCodeAVerbDeclares_HasARowThatReachesIt_AndNoRowReachesACodeNoVerbDeclares` holds
every exit code every verb declares to an input that reaches it and runs that input for real
(`tests/Economicon.Cli.Tests/EveryExitCodeTests.cs:78`). A verb whose exit code 0 means "every scene of a
four-minute inventory held every limit" has no input that reaches it in the fast tier, and the project that
holds the table is headless, so the drawn scenes could not pass there at all.
**Chosen:** (b). The codes are then `econ bench`'s own - 0, 1, 2 and 3, each already reached by a row of that
table - the run inherits every option of the verb, and a reader finds it where the other inventory that spans
suites already lives (`presentation-acceptance`). What it does is measure benchmark scenarios and judge them
against this machine's baselines, which is that verb's whole job.

### Notes for review this change adds

- None of this change's own. The two the scan reports,
  `src/Economicon.Host/PublicAPI.Unshipped.txt` and `src/Economicon.UI/PublicAPI.Unshipped.txt`, are T6's and
  T1's and have their reasons in those entries.
- `src/Economicon.Cli/EconLaunch.cs` is a near-copy of the file of the same name on the unmerged
  `goal/speed-test-isolation`, which needs the same thing for the same reason and whose version has one extra
  condition this branch has no type for. Same name on purpose, so merging the two collapses them into one
  rather than leaving two types that start econ.

### Follow-ups noticed

- `ReplayScrubLoadTests.Pass_OfTheScene_HadNoFaultOfItsOwn` (T7's) failed twice in whole-project runs of
  `Economicon.Cli.Rendering.Tests` this session, on the playback-tick-median fault ("1409023 ns is over its
  limit of 110 % of the recorded run's median of 1155071 ns"), and passed three times out of three when its
  fixture ran alone with this PC at 100 %. So it is the heap and the order of the fixtures before it in the
  one process, not the load. That test's own summary says what it is for - the playback never failed, the
  jump reached its tick, the frames were the jump's, the glyphs reached the GPU - and the ratio of two medians
  is the measured row's verdict on a quiet machine, which
  `Pass_OfTheJump_ReportsThePlaybacksTickMedianBesideTheRecordedRuns` already reports. Separating the two
  would take a timing assertion out of a correctness test, which is the owner's call, so it is left here.
- The run reports nothing per scene until its pass ends, and nothing at all as JSON until the last pass ends.
  A long window that is cut short keeps the text and loses the object. A file per scene written as each pass
  ends would fix it; it needs an option of its own and `econ bench` refuses a word it does not know, so it is
  not added here.

### The JSON an agent reads

`econ bench speed-scenes --json` on the same PC, a second whole run: one object, **14 results, 0 that could
not be measured**, nothing on standard error, exit 1. Each result carries `scene`, `suite`, `passed`,
`couldNotBeMeasured` (null for all fourteen) and `measured`, whose `failures` are the limits that scene
missed. This run was taken while the machine was busier still, and every scene's numbers moved with it - the
four idle frames read 0.30 ms against 0.10 ms in the text run, and five scenes added a worst frame over the
13.9 ms maximum (139 ms, 118 ms, 61 ms, 29 ms) that the quieter run did not have. One number did not move:
`presentation:moment-report`'s median, 13.8702 ms against 13.8609 ms, which is 72.1 Hz twice over while
everything beside it slowed by three. That is the screen pacing those frames, and it is what A7 is about.


## T9 can run now: how to use the quiet window (orchestrator, 2026-12-26)

The owner has said the PC is free for tests. The other lanes are frozen for you while you measure:

1. First do everything that needs no quiet: build Release, publish nothing extra, and have the exact commands ready.
2. Then create the empty file `tmp/quiet-wanted` in this worktree and wait for `tmp/quiet-granted` to appear (poll it
   every few seconds; it can take some minutes while the machine settles). Build and test nothing while it is open.
3. The window lasts 40 minutes at most and closes early when you delete `tmp/quiet-wanted`; `tmp/quiet-granted` is
   removed when it closes. A run under way at that moment does not count. A whole run took about four minutes on a busy
   PC, so the plain run and the five `--record` runs fit in one window; the runs stay one after another, never side by side.
   A second window can be asked for in the same way if something has to be repeated.
4. Delete `tmp/quiet-wanted` as soon as the last run ends, before you write anything up.
5. Record first baselines only, for scenes inside all their limits. Nothing already stored is re-recorded and no limit is
   loosened; a miss is recorded as a miss with its suspected cause.

## 2026-12-26, T9: every scene run on the quiet PC, and the first baselines recorded

**The machine.** AMD Ryzen 9 9950X3D 16-Core Processor, x64, Windows, **16 logical processors** - the
processors `scripts/agent-job.ps1` gives agent work (16-31), which every `econ.exe` started from this session
inherits, and the same machine identity every stored baseline of this PC carries. Rendering shape:
`direct3d12, 2560x1440, 2 frames in flight, frame completion intervals`, and for the report flow that plus
`a visible window`. The quiet window the orchestrator arranges was open 22:04:22Z to 22:26:30Z; nothing else
of mine built or tested inside it, and `tmp/quiet-wanted` was deleted as the last run ended.

**The exact commands.** Built first, outside the window:
`dotnet build src/Economicon.Cli -c Release`. Then, inside it, seven runs of about three minutes each, one
after another, never side by side:

```
./src/Economicon.Cli/bin/Release/net10.0/econ.exe bench speed-scenes --record    # five times
./src/Economicon.Cli/bin/Release/net10.0/econ.exe bench speed-scenes             # the verdict run
./src/Economicon.Cli/bin/Release/net10.0/econ.exe bench speed-scenes --json      # the same as one object
```

The Release launcher, never `dotnet econ.dll` (benchmarks/README.md); the run starts each of its three passes
the same way it was started itself, so this holds for the passes too.

### The numbers, from the verdict run (every scene, judged against the baselines just recorded)

| Scene | median | 99th | slowest | bytes | verdict |
|-------|--------|------|---------|-------|---------|
| `presentation:tree-read` | 93.2 us | 128.9 us | 2.660 ms | 0 | held |
| `presentation:devtools-console-closed` | 136.3 us | 246.4 us | 0.963 ms | 0 | held |
| `presentation:devtools-console` | 182.7 us | 285.1 us | 1.426 ms | 0 | held |
| `presentation:devtools-inspector` | 362.6 us | 478.0 us | 2.459 ms | 724,080 | held |
| `presentation:mod-dev-mode-off` | 28.9 us | 59.2 us | 0.185 ms | 0 | held |
| `presentation:mod-dev-mode` | 28.0 us | 56.0 us | 5.193 ms | 2,293,296 | held |
| `presentation:replay-scrub` | 64.6 us | 88.1 us | 1.156 ms | 0 | held |
| `presentation:moment-report` | **13.8641 ms** | **14.1861 ms** | **54.915 ms** | 150,273,536 | **missed** |
| `idle:frame-workshops` | 91.5 us | 108.1 us | 0.886 ms | 0 | held |
| `idle:frame-market` | 99.3 us | 124.3 us | 1.399 ms | 0 | held |
| `idle:frame-upgrades` | 90.6 us | 102.2 us | 0.927 ms | 0 | held |
| `idle:frame-settings` | 92.1 us | 111.5 us | 0.820 ms | 0 | held |
| `idle:frame-saving` | 91.4 us | 105.1 us | 1.059 ms | 0 | held |
| `idle:catch-up` | 96.1 us | 105.5 us | 1.243 ms | 0 | held |

`14 scenes: 13 held every limit, 1 missed one, 0 could not be measured`, exit 1. The frame budgets every one
of these scenes is judged against are 6.9 ms for the median and the 99th percentile and 13.9 ms for the
slowest frame; the bytes a scene is allowed are its own (the inspector and mod development mode report theirs,
questions.md A4; the rest are held to none and allocated none).

**The numbers the acceptance names by hand.**

- The **added cost of the developer tools**: the open row's median is **46,400 ns over** the closed row's, of
  the 50,000 it may add (99th percentile +38,700 ns, slowest +463,400 ns). Both rows in one pass, as the limit
  needs. On the busy PC of T8 the same pair read +59,300 ns and missed; the quiet window settles it as held.
- The **metric-series memory**: **0 bytes over 1,000 ticks and 0 over 1,000,000**, which is the reading its
  task asks for - a series costs the same memory whatever the run - and the scene fails when the two differ
  (`DevToolsInspectorLoad.Report.cs:289`).
- The **report flow's visible 2560x1440 run**: 2 of 2 reports published over 10,752 frames; evidence ready
  **207.6 ms** after the press and the bundle **60.1 ms** after the submit for the plain report, 875.1 ms and
  34.7 ms for the one whose completion was held, with **64 frames drawn while it was held**; the screenshot at
  most 81.3 ms, inside its 1 s upstream bound; the copy of the world 6.196 ms and 67,117,704 bytes on the
  simulation thread, 1,083,552 bytes written in the background, 48,820,864 bytes still held after the last
  file closed.
- The **replay scrubber's jump**: to tick 9,000 of a 10,000-tick core-load recording on 8 threads, its 9,000
  played ticks at a median of **1,556,479 ns against the recording run's 1,441,791 ns** - **108 %**, inside
  the 110 % the row allows.
- **Mod development mode**: 3 of 3 saves reached the screen - layout 276.4 ms, theme 252.6 ms, text 252.1 ms -
  with the mode off reading 0 watches and 0 bytes a frame.
- The **idle game**: 1,000 workshops standing and drawn under each of the four screens, 1 autosave written
  inside its own frames, and the eight hours carried on as **574,000 of the 576,000 missed ticks in 2.775 s**
  (the rest during warm-up, none left to run).

### The one miss, and its suspected cause

`presentation:moment-report` missed four limits: the 6.9 ms median, the 6.9 ms 99th percentile, the 13.9 ms
slowest frame, and 96 bytes on the frame thread over its 9,627 idle frames.

- **The median and the 99th percentile are the screen pacing the frames, not the work.** Five runs on the
  quiet PC read medians of 13.8635, 13.8646, 13.8641, 13.8643 and 13.8649 ms - 72.1 Hz every time, inside a
  thousandth of a millisecond of each other and of the two busy-PC runs of T8 (13.8702 and 13.8609 ms), while
  every other scene got measurably faster when the machine went quiet. The same flow measured hidden reads
  43.0 us and 131.3 us (T6). A number that does not move when the load around it triples by a factor of three
  is a cadence, not a cost.
- **The slowest frame is the first press**, as T6 found hidden (73.5 ms there, 54.9 ms here): the picture is
  selected, the capture's slot and thread are made, and the note box's screen is built and laid out for the
  first time. The second, warm press costs about 1.2 ms.
- **The 96 bytes appear only in the visible window**: the same scene hidden reported 0 over 1,024 idle frames
  (T6), and 96 bytes is a single allocation over 9,627 frames, not a per-frame cost. The suspected cause is
  the real window's message pump, which the hidden run does not have.

Per goal.md (*Out of scope*) a missed limit is reported with its evidence and a suspected cause and not fixed
here. questions.md A7 said the quiet window would settle whether those frames are paced by the screen; it has,
and the note there now says so. No budget was loosened and no baseline was recorded for this scene.

### The first baselines

**Thirteen of the fourteen scenes got their first baseline**, each the median of five recorded runs, stored
under this machine and this shape in `benchmarks/baselines.jsonl`:
`presentation:tree-read`, `presentation:devtools-console-closed`, `presentation:devtools-console`,
`presentation:devtools-inspector`, `presentation:mod-dev-mode-off`, `presentation:mod-dev-mode`,
`presentation:replay-scrub`, `idle:frame-workshops`, `idle:frame-market`, `idle:frame-upgrades`,
`idle:frame-settings`, `idle:frame-saving`, `idle:catch-up`.

`presentation:moment-report` has none: `econ bench --record` stores a run only when the missing baseline is
the scene's **only** failure (`BenchCommand.cs:221`), so a scene that misses a real limit records nothing by
construction. That is the acceptance's "each scene inside all of its limits", enforced by the tool rather than
by hand. Nothing already stored was re-recorded - all fourteen were new on this machine, and
`BaselineRecording.Store` throws rather than overwrite one - and `baselines.recording.jsonl` is gone again,
which is how "nothing is being recorded" looks.

`idle:game-load`, which has a stored baseline from an earlier goal, is not among these scenes and was not
touched: each pass names its own scenes with `--only` (`SpeedScenePass.BenchArguments`).

### Evidence

- `pwsh -NoProfile -File scripts/check.ps1` before the window: `[ok] build 43.2s`, `[ok] tests (fast) 8.6s`,
  `[ok] guard scan 7.5s` - GREEN in 59.4s. After this entry, over every project:
  `[ok] build 68.3s`, `[ok] tests (fast) 163.5s`, `[ok] guard scan 8.8s` - GREEN in 240.7s.
- The seven runs above, in `tmp/t9/` (not committed): five `--record` runs, the verdict run and the JSON run,
  each exit 1 with nothing on standard error.
- The JSON run reports the same verdicts as an object: `passed 13, missed 1, couldNotBeMeasured 0`,
  `theExitCode 1`, with `couldNotBeMeasured` null for all fourteen, so an agent reads the whole outcome
  without the terminal.

### What I looked at, not only the tests

The verdict run's own report, scene by scene, and the JSON of the two scenes whose acceptance names counts
rather than times: the inspector's `counts` (16 of 1,000,000 rows shown over 643 pages, 32 of 32 plots in
3,392 points, 16 of 202 systems in the profiler, both metric-series readings 0) and the report flow's
`stages` (press, request, picture, evidence, note, submit, bundle, each with its own time) and `lastTick`
(both reports `Published`, the note box open over the sample's figures). Also `benchmarks/baselines.jsonl`
after the fifth run: thirteen new lines, each at 16 logical processors under this PC's own shape, sorted in
with the rest.

### Notes for review this change adds

- `benchmarks/baselines.jsonl`: thirteen new baseline lines, which is this task's whole purpose (goal.md,
  *Permissions*: "first baselines for rows that have none"). No existing line changed; `git diff` on the file
  is thirteen insertions and nothing else.

### Follow-ups noticed

- The report flow's frame times cannot be read from a visible window at all while the window paces frames at
  72 Hz (A7). What that part of `report-hotkey` T10 should be read from instead - the hidden run, a window
  with its pacing off, or the flow's own stage times - is the owner's call, and `even-frames` is the goal that
  owns windowed pacing.
- Each pass measures its scenes with `--only`, so these baselines were recorded in a group of seven, one or
  six rather than over a whole suite, which is not the convention `benchmarks/README.md` describes for the
  engine's own rows. It is the convention this command needs (the added cost needs its pair in one pass) and
  every future run of `econ bench speed-scenes` measures the same group the same way, so the rows stay
  comparable with themselves. Worth a line in that README when someone next edits it.

## 2026-12-26, finish: Adversary round 1

**Verdict: FIX FIRST**, over `goal/tool-speed-scenes` at f92cc8ab. Three findings, all of them accepted; three
tasks added (T10, T11, T12). The review ran its own `scripts/check.ps1` in a clean detached worktree and read
**RED in 604.2s** (build ok, 16 fast-test failures, guard scan ok with the two declared-API notes).

### The local full check, which this goal owed

The goal changed `src/Economicon.UI`, `src/Economicon.Host` and seven presentation benches, so the workflow
asks for one local `scripts/check.ps1 -Full` at finish. It had not been run; it was run here and is
**RED in 1,549.3s**: `[ok] build 139.2s`, `[FAIL] tests (all) 1,403.4s`, `[ok] guard scan 6.6s`. The failures
are the same ones the review found, independently reproduced:

- `TreeReadLoadTests.RunTick_FrameAfterFrameWhileAnAgentReadsTheTree_AllocatesNothing` (0 answers written),
  `TreeReadLoadTests.Faults_AfterARunInsideItsLimits_FindsNothingWrong` ("no answer was written over the
  pass's 20 frames") and `InterfaceSceneScenarioTests.TreeRead_AtASmallSize_AnswersTheWholeTreeFrameAfterFrame`
  ("no input was applied over the pass's 28 frames") - finding 2.
- Fifteen unrelated drawn fixtures failing their one-time setup with "SDL is already running in this process",
  which the review traced to `TreeReadLoad.Dispose()` hanging its 30 s patience and then throwing before the
  app is released - finding 1.
- `ReplayScrubLoadTests.Pass_OfTheScene_HadNoFaultOfItsOwn` on the playback's tick median (1,998,847 ns
  against 110 % of 1,703,935 ns), the load-sensitive assertion T7 and T8 already logged.

This run overlapped the review's own build, so its timings mean nothing, but the failures are not an artefact
of that: the review reproduced the first two in a clean worktree on its own, and its probe reproduces finding 1
deterministically.

### The findings, and what each became

1. **[bug] `TreeReadLoad.Dispose()` can hang 30 s and then throw, leaking the SDL app**
   (`src/Economicon.Cli/TreeReadLoad.cs:307-330` with `TreeReadLoad.Agent.cs:74-78`). `ReleaseTheAgent` sets
   `_stopping` before draining, so an agent that wakes after an ask was lodged returns without clearing
   `_askInFlight`; `ServeUntilTheAgentIsIdle` then spins out its patience and throws, and `_scene.Dispose()`
   never runs. Fifteen passing tests in three unrelated fixtures died of it in the check, and the same
   `Dispose` runs inside the bench (`PresentationSuite.cs:113,121`), where `presentation:tree-read` is the
   first of the pass's seven scenes - so a throw there takes the other six down with it. The review's probe
   reproduces it with every core busy. **Accepted: T10**, with that probe as its test.

2. **[untested] the scene's fast tests need a quiet PC and a wall clock**
   (`tests/Economicon.Cli.Rendering.Tests/TreeReadLoadTests.cs:137-166`,
   `InterfaceSceneScenarioTests.cs:151-177`). They assert that the agent was scheduled inside a 20 to 28 frame
   window and that an answer came inside 100 ms of wall clock, which is exactly what goal.md's *Done when*
   item 2 says a scene's test must not need. **Accepted: T11** - wait for the answer rather than assume it,
   and leave the 100 ms bound to the measured row, which still reports it.

3. **[visibility] `--visible-window` is a word of `econ bench` the CLI never names.** It is the switch behind
   the one reading the owner is being asked to decide about, and neither `econ bench`'s usage nor `econ help`
   nor `benchmarks/speed-scenes.md` mentions it; only this goal's own notes do. An agent reading the CLI
   cannot find it, which the repo's "agents must be able to see everything" rule does not allow.
   **Accepted: T12.**

### Notes the review raised, and what they are

Non-blocking; none was fixed in this session, each is a follow-up or already recorded:

- At full size `presentation:tree-read` reports `quietFrames: 0`, so the summary's "0 bytes over the frames
  nobody asked at" is a number over no frames. The row is really judged on 0 bytes over all 1,061 measured
  frames (`MayAllocate = false`), which does hold. **The summary will say that instead** when it is written
  after the fixes.
- The agent answers only part of the frames (823 of 1,061 in the review's pass, 514 of 1,061 on the quiet PC),
  so the row's median blends served and unserved frames; the maximum and the answer time, which are the limits
  the task names, still bind.
- The 13 new baselines are stored under 16 logical processors, the affinity `scripts/agent-job.ps1` gives
  agents, so they read back only from inside the agent job. This matches the repo's existing rows
  (`idle:game-load`); worth a line in `benchmarks/README.md`, with the `--only` grouping T9 already noted.
- `SceneResult`'s own doc says one is written per scene into a folder; nothing writes a file per scene. Stale
  sentence, a follow-up.
- `SpeedScenes.Passes` is a closed list in C#, so a game repo's own speed scene cannot join
  `econ bench speed-scenes` without editing the engine, and `IdleGameSuite.Screens` is a hard-coded list, so a
  mod-added screen is not measured. That was decision (c) of T5, taken for baseline stability; a follow-up for
  whoever makes the speed scenes extensible.
- `report-hotkey` T10's state-copy figures (6.196 ms, 67,117,704 bytes) are reported against no limit of this
  scene's own; they rest on the existing snapshot rows staying green.
- The two declared-API notes are both legitimate, with their reasons in T1 and T6, and the baselines diff is
  thirteen insertions and nothing else.

### Risks the review listed

`ReplayScrubLoadTests`, `ModDevModeLoadTests`'s one-second reload bound, `MomentReportLoadTests`'s screenshot
bound and T3's inspector allocation count are all fast-tier assertions that move with machine load; the replay
one has now failed three times. T11 fixes the tree-read pair the check went red on; whether the other three
should also leave the fast tier is a question for its session, and the follow-up stays logged either way.

## 2026-12-26, T10: the tree-read scene's release ends, and the app goes either way

The review's finding 1. `TreeReadLoad.Dispose()` could wait out its 30 s patience and then throw with SDL
still held, which killed fifteen passing tests in three unrelated drawn fixtures and would have taken the other
six scenes of `econ bench presentation` down with it.

**What was wrong.** `ReleaseTheAgent` waited for `_askInFlight` to come back to zero. An agent woken after the
stop was set returns without answering, so that flag never cleared, the wait ran out, and `_scene.Dispose()`
never ran.

**What it does now** (`src/Economicon.Cli/TreeReadLoad.Agent.cs`, `TreeReadLoad.cs`):

- The release wakes the agent *before* it serves frames, and then waits for the agent's **thread to end**
  rather than for the slot to clear. The thread ending is the one condition that holds whatever the agent was
  doing: an agent part way through an answer is served frames until it finishes, and one that was only waiting
  to be let go sees the stop and returns.
- `Dispose` releases the window and GPU device in a `finally`, so the App goes even when the agent could not
  be drained. The three things the agent itself writes into - its answer stream, the screen reads and the
  semaphore it waits on - are given up only once its thread has ended, because `ScreenReads.Dispose` gives up
  its writer "once no frame or agent is in flight" and the wait the agent comes back round to is outside its
  own catch. Both of those were found by running the check, not by reading: the first threw
  `ObjectDisposedException` out of `ScreenReads.Dispose`, the second crashed the test host outright.
- `TreeReadLoad.cs` went over the 400-line guard, so the agent's release moved into `TreeReadLoad.Agent.cs`,
  where the rest of that thread's life already is.

**Tests** (`tests/Economicon.Cli.Rendering.Tests/TreeReadLoadReleaseTests.cs`, new):

- `Dispose_WithAnAskLodgedAndEveryCoreBusy_ThrowsNothing` - the review's probe, every core of this PC spinning
  while the ask is lodged.
- `Dispose_WhenTheAgentCannotBeDrained_GivesUpOnItAndStillReleasesTheScene` and
  `AtSize_AfterASceneTheAgentCouldNotBeDrainedFrom_StartsASceneOfItsOwn` - the give-up path, reached with a
  test clock that jumps a minute at every reading (A8). Only one App may exist in a process, so the second
  scene starting is the proof that the first one's went.
- `InterfaceSceneScenarioTests.TreeRead_FollowedByAnotherInterfaceScene_LeavesTheSceneAfterItMeasurable` - the
  bench's release path, a tree-read pass then a widgets pass in one process.

All three new tests, and all fourteen of `TreeReadLoadTests` and `TreeReadLoadReleaseTests` together, fail on
the code before the fix with exactly the review's "SDL is already running in this process".

**Evidence.** `pwsh -NoProfile -File scripts/check.ps1 -Whole`: **GREEN in 119.9s** (`[ok] build 5.4s`,
`[ok] tests (fast) 108.1s`, `[ok] guard scan 6.4s`), with the two declared-API notes of T1 and T6 and nothing
new. `TypingLoadTests`, `WidgetsLoadTests`, `WidgetsLoadCountTests`, `TreeReadLoadTests`,
`TreeReadLoadReleaseTests` and `InterfaceSceneScenarioTests` in one run: 39 passed, 0 failed.

**What I looked at.** `econ bench presentation --only presentation:tree-read --only presentation:widgets-load
--json` and the same with `--only presentation:devtools-console-closed`: tree-read reports its 1,061 frames,
278 answers of 200 widgets and 0 bytes, and the scene after it in the same process then measures its own frames
(widgets-load 1,061, devtools-console-closed 10,288). Both rows read `passes: false` for the reason T9 logged -
the baselines are stored under the sixteen logical processors the agent job allows and this run saw all 32 -
and nothing else.

### Decision: what the release waits for (T10, 2026-12-26)
**Options:** (a) keep waiting for the ask in flight to be answered and have the agent clear the slot on its way
out - one line, but it leaves the release resting on two threads agreeing about a flag, and any future path
out of the agent has to remember to clear it; (b) wait for the agent's thread to end, which is true whatever
the agent was doing and needs no agreement about a flag. The warm-up still waits on the slot, because what it
wants is the answer, not the thread.
**Sources:** the review's probe and the failure it reproduces, and three runs of `scripts/check.ps1 -Whole` in
this session: RED on the ask-in-flight wait (16 fast-test failures), RED again when the release gave up the
agent's semaphore and stream while its thread still ran (test host crashed on an unhandled
`ObjectDisposedException`), GREEN once the release waited for the thread and gave those up only after it.
**Chosen:** (b). The one condition that cannot be raced is the thread having ended; the two reds above are
what a flag-based release costs when the agent outlives it.

**Notes for review added by this task:** none. The two declared-API notes are T1's and T6's, unchanged.

**Follow-ups noticed.** The busy-core probe cannot be made to reproduce the old race every time - the window is
the microseconds between the ask being lodged and the stop being set, and loading the cores only widens it.
The give-up test on the jumping clock is the deterministic half of the pair. Also: `ScreenReads.Dispose`'s
"once no frame or agent is in flight" is a rule no type enforces; a scene that gets it wrong crashes the
process rather than being told off, which is worth a guard inside `ScreenReads` for whoever next touches it.

## 2026-12-26, T11: the tree-read scene's fast tests wait for the answer instead of timing it

The review's finding 2. `TreeReadLoadTests` and the tree-read row of `InterfaceSceneScenarioTests` asserted
two things no test may: that the agent's thread was scheduled inside the twenty or twenty-eight frames the
test ran, and that an answer came inside 100 ms of wall clock. The second is what the check went red on.

**What the tests do now.**

- `TreeReadFrames` (new, `tests/Economicon.Cli.Rendering.Tests/TreeReadFrames.cs`) runs a frame and then the
  frames the answer it asked for needs, through the scene's own `ServeUntilTheAgentIsIdle`, which the scene's
  warm-up already waits with and which gives up after the 30 s patience the scene waits for its agent with.
  Every frame of `TreeReadLoadTests` goes through it, so "an answer was written", "an input was applied" and
  "the largest answer held the whole tree" are facts about what the agent wrote and not about scheduling.
  Production's only change is that the wait is now `internal` rather than `private`.
- The scenario fixture cannot wait inside its measured window - the row drives those frames - so it runs nine
  answered frames after it: one for whatever ask the window left in flight, then a full round of asks and one
  more, which at an input every seven asks leaves at least one read and one input in. `framesRun` is asserted
  against the longer count.
- Both fixtures leave the one fault the clock moves out of what they judge, the way `FrameLoadScenarioTests`
  already leaves out the atlas refill, and the report's verdict is asserted against the two times the report
  itself gives rather than against this PC's.

**What still judges the 100 ms** (acceptance item 2): the scene times every answer, faults a pass that went
past the limit and reports the span, the limit and the verdict, and the row's `Faults` is that same list.
`TreeReadAnswerLimitTests` (new) holds it: a clock sent past the limit while one answer was in flight, after a
read and an input have gone through, leaves exactly one fault, "past the 100 ms one is allowed", and a report
that says the limit did not hold. It is the test the old assertions were standing in for, and unlike them it
cannot pass or fail by what else the PC is doing.

**Tests.** `TreeReadAnswerLimitTests` (2, new), `TreeReadFrames` used by `TreeReadLoadTests` (14),
`TreeReadLoadReleaseTests` (3, whose own copy of the wait-for-the-agent helper moved into `TreeReadFrames`)
and `InterfaceSceneScenarioTests` (7). The new fixture fails on the code before this task in the only way that
matters: it is the proof that an answer past 100 ms makes `Faults()` non-empty and the verdict false, which is
exactly what the two assertions removed here were asserting could not happen.

**What I looked at.** `econ bench presentation --only presentation:tree-read --json` on the full-size scene:
1,061 frames, 305 whole-tree answers of 200 widgets, 3 inputs applied at most 0 frames after they were asked,
0 bytes over the measured window, and the row still carrying the limit and its verdict -
`longestAnswerMilliseconds: 2.2821`, `anAnswerIsAllowedMilliseconds: 100`, `everyAnswerInsideItsLimit: true`,
and in words "the longest taking 2.282 ms of the 100 ms allowed". Its one failure is the one T9 logged, the
baseline being stored under sixteen logical processors where this run saw thirty-two.

**Evidence.**

- `pwsh -NoProfile -File scripts/check.ps1`: **GREEN in 120.2s** (`[ok] build 35.6s`, `[ok] tests (fast)
  77.8s`, `[ok] guard scan 6.7s`), with T1's and T6's two declared-API notes and nothing new.
- Both fixtures with every core of this PC spinning (32 busy threads, the machine at 100 %): 26 tests of
  `TreeReadLoadTests`, `TreeReadLoadReleaseTests`, `TreeReadAnswerLimitTests` and
  `InterfaceSceneScenarioTests`, **0 failed** in 1 m 57 s. The same 26 take 7 s on the quiet PC, so the waits
  cost nothing when the agent is scheduled at once.
- The three failures the earlier full check and the review both read for this scene - "0 answers written",
  "no answer was written over the pass's 20 frames" and "no input was applied over the pass's 28 frames" -
  are gone from both full runs below.

**The full check (acceptance item 4): still red, on something else.** Two runs on this branch, with four other
agent sessions building and drawing on this PC at the same time:

- **RED in 1,603.2s** (`[ok] build 143.4s`, `[FAIL] tests (all) 1,452.2s`, `[ok] guard scan 7.5s`):
  `DevToolsInspectorLoadTests.RunTick_OnAFrameThatNeitherAsksForAPageNorIsAnsweredOne_AllocatesNothingOnTheFrameThread`
  (128 bytes on the frame thread) and `SampleScreenContentTests.SampleScreenProgram_BehindAHiddenWindow_DrawsTheScreenAndExitsZero`
  (the sample program's stderr: "Pixels of this 512 by 512 texture are still being carried to the GPU").
- **RED in 1,283.9s** (`[ok] build 67.7s`, `[FAIL] tests (all) 1,209.6s`, `[ok] guard scan 6.5s`): the
  inspector one again, 1,280 bytes this time. The sample-screen one did not come back.

Neither is this scene and neither is this task's: the inspector test is T3's, and before T10 it never ran at
all in a full check, because its fixture was one of the fifteen the tree-read release killed with "SDL is
already running in this process". It passes alone and in its own fixture in Release, three runs in a row, and
fails in the whole suite with a different number of bytes each time, which is a frame that allocates when the
machine is busy rather than a wrong count. That earns a task of its own (**T13**), because a frame of a scene
this goal built may allocate nothing; T11 is done on its own three items and the full check is T13's to make
green. The sample-screen one is logged as a follow-up below.

**Notes for review added by this task:** none. The two declared-API notes are T1's and T6's, unchanged. One
test was renamed, `Faults_AfterARunInsideItsLimits_FindsNothingWrong` to
`Faults_AfterARun_FindsNothingWrongBesidesTheTimeAnAnswerTook`, because the task changes what it judges.

**Follow-ups noticed.**

- `SampleScreenContentTests.SampleScreenProgram_BehindAHiddenWindow_DrawsTheScreenAndExitsZero` wrote
  "Pixels of this 512 by 512 texture are still being carried to the GPU" to stderr in the first full run and
  not the second. The sample program releases a texture whose upload is still in flight when the GPU is busy
  with other work; it should run frames until the upload is done, as the message itself says.
- The scenario fixture now runs frames of its own after a row's measured window. `BenchmarkScenario` has no
  hook for "once the window is over", so the test holds the scene the factory made. A row that wanted the
  same thing in the bench itself would need one.

## 2026-12-27 - T12: the visible-window option is named where an agent reads the CLI

`--visible-window` was a word `econ bench` parsed and nothing advertised: it appeared in no usage line, in no
`econ help` entry and in no document, only in this goal's own notes (the review's third blocking finding). It
is now in all three.

**What changed.**

- `Verbs.Worlds.cs`: the bench verb's option table gains `--visible-window`, saying what it does, that
  `presentation:moment-report` is the one scene that takes it, and that the window is part of the shape the
  row's baseline is stored under. `econ help` and `econ help --json` are built from that table, so both name
  it now.
- `BenchCommand.Usage`: `[--visible-window]` on the usage line, after `[--nightly]`.
- `benchmarks/speed-scenes.md`: a section of its own, *The window the report flow asks for* - which pass adds
  the option (the report flow's, and no other), what it does, the command line that measures that scene by
  hand, and that a hidden run is stored and judged under its own shape, so the two are never compared.

**Tests.** Two new in `SpeedScenesTests`, both driven from `SpeedScenes.Passes` rather than from a hard-coded
option name, so an option a future pass asks for is held to the same lists:

- `Usage_OfBench_NamesEveryOptionAPassOfTheScenesAsksFor` - every word a pass asks `econ bench` for beyond its
  scene names appears in the verb's own usage.
- `Documentation_OfTheCommand_NamesEveryOptionAPassAsksFor` - the same words appear in `speed-scenes.md`.

Both were red before the change (2 failed of 12 in the fixture) and green after. Acceptance item 3, "a test
fails when the option is dropped from either list", was checked by reverting each list on its own:

- dropped from the verb's option table alone: `HelpAgreesWithTheBinaryTests.Help_NamesEveryOptionTheVerbsOwnUsageWrites("bench")`
  fails (1 failed of 43), which is the test that holds help against the verb's usage in both directions, so
  acceptance item 1 is covered by it and not by a new copy of the list.
- dropped from the usage line alone: both that test and the new
  `Usage_OfBench_NamesEveryOptionAPassOfTheScenesAsksFor` fail (2 failed of 21 over the two names). The new
  one reads only the usage text, so it fails for a drop from both lists at once as well, which is the case
  the drift test cannot see.
- dropped from the document: `Documentation_OfTheCommand_NamesEveryOptionAPassAsksFor` fails, which is how
  both new tests were first seen red.

**What I looked at.** `econ bench` with no suite prints the usage line with `[--visible-window]` on it;
`econ help` prints the option under the bench verb with its full explanation; `econ help --json` lists it as
the ninth entry of the verb's `options` array.

**Chose a derived list over a named one:** both new tests read `SpeedScenePass.AlsoAsks` instead of naming
`--visible-window`, because the thing that must never go unadvertised is "a word a pass asks for", and a named
constant would let the next such option through.

**Settings and test changes:** the bench usage line is copied as a constant in two fixtures
(`BenchCommandTests.UsageLine`, `BenchJsonReportTests.UsageLine`); both were updated with the new word,
because the task changes the line those tests pin. No test was removed, skipped or loosened.

**Evidence.** `pwsh -NoProfile -File scripts/check.ps1`: **GREEN in 128.6s** (`[ok] build 13.8s`,
`[ok] tests (fast) 108.4s`, `[ok] guard scan 6.5s`), with T1's and T6's two declared-API notes and nothing
new. The first run of it was red only on the second copy of the usage line in `BenchJsonReportTests`, which
this entry's change to that constant fixed.

**Follow-ups noticed.**

- `--trace-fences` and `--frames-in-flight` are still words of `econ bench` that no usage line, help entry or
  document names (m4-frame-bench's own follow-up, still open). The invariant the new usage test holds is
  "every option a speed-scenes pass asks for"; a test over "every option `BenchOptions` parses" would catch
  those two as well, and is what would close that follow-up.

## 2026-12-27 - T14: the replay-scrub scene's fast test no longer judges a wall clock

Found while verifying T12: `scripts/check.ps1` came back red twice in a row on
`ReplayScrubLoadTests.Pass_OfTheScene_HadNoFaultOfItsOwn`, with "the playback's tick median of 1,449,983 ns is
over its limit of 110 % of the recorded run's median of 1,253,375 ns" and again at 1,335,295 against 1,138,687.
The fixture passes alone (7 of 7, 3 s) and fails in the whole suite with a different pair of numbers each
time, at 22 to 27 % other load. Nothing in T12's change can reach it - that change is two usage strings, a
verb's option table and a markdown file.

**What it is.** `ReplayScrubLoad.Faults()` carries one verdict that is wall clock against wall clock: the
playback's tick median against the median of the run that recorded it, a tenth allowed. Both medians are
measured in the same process, minutes apart: the recording runs early and the playback runs under whatever the
rest of the suite is doing by then, so on a busy PC the playback pays for contention the recording did not.
Asserting `Faults()` is empty in a fast test therefore needs a quiet PC, which goal.md's *Done when* item 2
says a scene's test must not. This is the same defect T11 fixed for the tree-read scene's 100 ms answer limit,
in the one other place the pattern appears, so it earned a task of its own rather than a follow-up.

**What changed.**

- `ReplayScrubLoad.Report.cs`: the comparison moved out of `WhatTheTickMediansSay` into
  `internal static string? TickMedianFault(long playbackNanoseconds, long recordedNanoseconds)`, which returns
  the fault or none. No behavior changed - the same two medians go in and the same strings come out; what is
  new is that the rule can be handed its numbers instead of having to be made to happen on a real playback.
- `ReplayScrubLoadTests.Pass_OfTheScene_HadNoFaultOfItsOwn` is renamed
  `Pass_OfTheScene_HadNoFaultOfItsOwnBesidesTheTickMedians` and leaves that one fault out of what it judges,
  exactly as `TreeReadLoadTests` leaves out the answer time (T11) and `FrameLoadScenarioTests` the atlas
  refill. Everything else the scene can find of its own pass is still held: a playback that stopped or failed,
  a jump that did not reach its tick, frames drawn outside the jump, too few ticks timed, glyphs that never
  reached the GPU, and the recorded run having timed no tick at all.

**The limit is still judged.** `ReplayScrubTickMedianTests` (new, 5 tests, 65 ms, no window and no clock):
a median at the recorded run's own, a nanosecond under the limit and exactly at it are no fault; a nanosecond
over it is, naming both medians and the percent; a recorded run that timed no tick says nothing judges the
playback. It fails if the comparison is inverted, if the limit is loosened or tightened by a nanosecond, or if
the zero case is dropped. The absolute numbers stay judged by the measured row on a quiet PC, as T9 recorded
them.

**Chose a seam over a driven clock:** the tree-read scene could be sent past its limit by moving its own fake
clock (T11, `TreeReadAnswerLimitTests`), but the replay-scrub medians come off a real watch over a real
playback with no clock to move, so the alternative to handing the rule its two numbers would have been a
window, a recording and a playback slowed on purpose. A pure comparison was the smaller change and the one
that cannot flake. Nothing was weakened: the fault is still produced, still reported and still fails the
measured row.

**Evidence.** `ReplayScrubLoadTests` and `ReplayScrubTickMedianTests` together: 12 tests, **0 failed**, 8 s.
The fast check's replay-scrub failure is gone from the run after this change; that run is red on the
inspector's allocation instead, which is T13's.

**Notes for review added by this task:** one test renamed,
`Pass_OfTheScene_HadNoFaultOfItsOwn` to `Pass_OfTheScene_HadNoFaultOfItsOwnBesidesTheTickMedians`, because the
task changes what it judges and the name has to say so.

## 2026-12-27 - T13: the inspector frame allocated a page turn's query parse on an unrelated frame

**What allocated** (acceptance item 1). The inspector reads its query off the query *text* every time it asks
the run: `StateQueries.Ask(string, int)` calls `StateQuery.ReasonItIsNotAQuery`, which splits the text and so
allocates - 128 bytes for this scene's store query, 120 for the tools' own fixture. That is a cost of a
developer turning a page, and on a quiet PC it falls on the frame the page was clicked on, which the scene's
measurement leaves out. It does not stay there. The tools carry one state query at a time, so a click that
lands while one of the thirty-two plots is being answered waits, and the query reaches the run on whichever
later frame the channel first comes free on (`Inspector.AskWhatWasClicked`). On a busy PC that is many frames
after the click - a frame of the scene that neither asked for a page nor was answered one, which is exactly
the frame the test holds to zero bytes.

**How it was found.** Reproduced by running the fixture in Release with twenty-eight threads of this PC
spinning: it fails 1 to 2 runs in 8. A temporary per-frame probe inside the measurement named the frame -
`frame 16: cost 128 B, asked 10 shown 9` - one frame with a page in flight, between the click on frame 8 and
the answer on frame 17, the only allocating frame of the run. The probe was deleted; what it found is the test
below.

**What changed** (acceptance item 2: the fix is at the source, not a narrowed measurement).
`Inspector` now reads the query when the click is taken rather than when the channel comes free: `Wants` keeps
the parsed `StateQuery` and the reason the text is none beside the text it was asked with, and `AskedFor` asks
with the parsed query through the overload that allocates nothing. That is how a plot already carries the
query it was added with (`MetricPlots.Add`), so the two tools now do the same thing. The parse happens on the
frame of the click, which is a frame a game may spend; every frame after it costs nothing.

An earlier attempt narrowed the scene's measurement instead, leaving out every frame with a page in flight.
It was reverted: on a busy PC a page is in flight on *every* frame of the measured window, so the test measured
0 frames and failed its own "at least 8 frames" guard. A measurement that disappears under load is worse than
the one it replaced. The scene's test and its predicate are unchanged by this task.

**Tests.** `ClicksWhileThePlotsPollTests.AClickTheBusyChannelMadeWait_OnTheFrameItReachesTheRun_AllocatesNothing`
(new): a page turned once with the channel held busy to warm the path, then a second turn whose click lands
with a plot's query in flight; the run is let answer, and the frame that reads that answer and sends the
waiting click is measured on the frame thread. It is 0 bytes with the fix and **120 bytes without it** - it
fails deterministically, with no load and no clock, when the parse moves back to the asking. That is the test
that fails when the allocation comes back.

**Evidence.**

- `DevToolsInspectorLoadTests` in Release with twenty-eight threads of this PC spinning: **12 runs of 12
  passed**. The same loop before the fix failed 2 of 8 and 1 of 3, and the captured failure was
  `RunTick_OnAFrameThatNeitherAsksForAPageNorIsAnsweredOne_AllocatesNothingOnTheFrameThread`.
- `Economicon.DevTools.Tests` whole suite: 164 tests, **0 failed**, 2 m 46 s.
- `pwsh -NoProfile -File scripts/check.ps1`: **GREEN in 265.9s** (`[ok] build 117.1s`, `[ok] tests (fast)
  141.1s`, `[ok] guard scan 7.6s`), with 53 % of this PC going to other programs.
- `pwsh -NoProfile -File scripts/check.ps1 -Full` (acceptance item 3): **GREEN in 1,740.2s**
  (`[ok] build 102.7s`, `[ok] tests (all) 1,627.5s`, `[ok] guard scan 10.1s`). The two failures the earlier
  full checks carried - this one and the replay scene's tick median (T14) - are both gone, and the sample
  screen's texture message did not come back.

**Notes for review added by this task:** none. The two declared-API notes are T1's and T6's, unchanged.

**Follow-ups noticed.**

- `Inspector.AskTheWorldItNowHoldsAgain` asks the page again after a playback move and so reads the query off
  its text once more. That is a scrubber jump and not a frame, so it is left as it is; if a scene ever measures
  frames across a jump, it is the same fix.

## 2026-12-27, finish: Adversary round 2

**Verdict: SHIP**, over `goal/tool-speed-scenes` at e4e88e85. A confirming round only: it read round 1's three
findings and the five tasks that answered them (T10, T11, T12 for the findings; T13 and T14 for two of the
risks round 1 listed), reverted each fix in its own worktree and showed the named test fail, then restored it.
**No findings.** Its own `scripts/check.ps1` in a clean detached worktree: **GREEN in 204.4s**
(`[ok] build 79.1s`, `[ok] tests (fast) 118.8s`, `[ok] guard scan 6.4s`), with the same two declared-API notes
and nothing new. It did not re-run the full check: no slow test is touched by the five fixes, and the only
commit after T13's green `-Full` run is documentation.

### The five fixes, each confirmed by a revert

1. **T10, the tree-read release** - CONFIRMED. With the pre-fix release restored,
   `TreeRead|InterfaceSceneScenarioTests` in Release read **14 failed, 12 passed**, every failure
   `OneTimeSetUp: SDL is already running in this process` - round 1's exact symptom, on the first run with no
   load, because the give-up test reaches the leak deterministically. Restored: 26 of 26 pass.
2. **T13, the inspector's query parse** - CONFIRMED. With `Inspector.cs` at `98ee2d2d^`,
   `AClickTheBusyChannelMadeWait_OnTheFrameItReachesTheRun_AllocatesNothing` fails `Expected: 0 / But was: 120`
   with no load and no clock. `DevToolsInspectorLoadTests` three times in Release with all 32 logical
   processors at 100 %: 9 of 9 each run.
3. **T11, the tree-read fast tests** - CONFIRMED two ways. Mutating the 100 ms verdict at its source
   (`TreeReadLoad.Report.cs:69,100`) fails both of `TreeReadAnswerLimitTests`, so the limit the fast tests
   stopped asserting is really guarded by a fixture that needs no window, no quiet PC and no clock. And the 38
   tree-read, replay-scrub and interface-scene tests all passed with 32 logical processors at 100 % (1 m 33 s
   against 10 s idle) - the three failures the earlier full checks read did not come back.
4. **T14, the replay scene's tick median** - CONFIRMED. Two mutations of `ReplayScrubLoad.TickMedianFault`
   (the limit tightened by a nanosecond; the zero-recorded-tick branch dropped) each fail their own test of the
   five, which run in 161 ms with no window and no clock. `Faults()` still calls it, so a real bench pass still
   judges it.
5. **T12, `--visible-window`** - CONFIRMED. Three separate reverts, each red on its own: the usage line fails
   `Usage_OfBench_NamesEveryOptionAPassOfTheScenesAsksFor` and `Help_NamesEveryOptionTheVerbsOwnUsageWrites`;
   the verb option table fails the drift test; the document fails
   `Documentation_OfTheCommand_NamesEveryOptionAPassAsksFor`. Restored: 105 of 105 pass. The review also ran
   the CLI itself and read the option in `econ bench`'s usage and in `econ help --json`.

### Notes it raised, and what each is

None blocks; each is recorded here and listed for the owner.

- T13 shifts one behaviour beside the allocation: a malformed inspector query now sets `Page` from
  `StateQuery.ReasonItIsNotAQuery` directly and no longer leaves `StateQueries.Refusal` set. Nothing in the
  164-test DevTools suite reads that; a tool showing "the last refusal" would stop seeing it. **Follow-up**, and
  agreed: the refusal reaches the developer either way, through the page.
- The T10 release still throws `TimeoutException` out of `Dispose()` when it gives up on the agent - the App
  goes first now, which is what round 1 asked for - so inside `econ bench presentation` a wedged agent surfaces
  as a bench failure rather than a skipped scene. That is the intended report of a fault; **no change**.
- Three tests were renamed or loosened by T11 and T14; each has its reason in progress.md and each limit has a
  new fixture that fails when the rule is mutated. They are listed in the summary.

### Risks it listed

- `Dispose_WithAnAskLodgedAndEveryCoreBusy_ThrowsNothing` (round 1's own probe) is not deterministic - the
  window it needs is microseconds wide, as T10's entry says. The deterministic guard is the give-up pair, which
  is what failed 14 tests on the review's revert. Agreed, and the probe stays as the finding's own test.
- `ModDevModeLoadTests`'s one-second reload bound, `MomentReportLoadTests`'s screenshot bound and T3's
  inspector allocation count are fast-tier assertions this stretch did not touch; they were green under load
  here and in the full check. **Follow-up**, already logged after round 1.
- `src/Economicon.Host/PublicAPI.Unshipped.txt` grew by 74 lines in the wider diff: that is the merged
  `even-frames` goal, not this one.
