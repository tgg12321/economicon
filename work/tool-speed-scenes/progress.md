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
