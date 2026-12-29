# The speed scenes of the tools, the sample game and the report flow

`econ bench speed-scenes` is the one command that measures all of them. It measures nothing itself: it runs
each pass below as an `econ bench` of its own, reads the report that pass printed, and leaves a result per
scene saying whether every limit that scene names held. A scene that misses a limit, and a pass that cannot be
measured at all, leave the scenes after them measured all the same.

```
econ bench speed-scenes                    # a line per scene as each pass ends
econ bench speed-scenes --json > scenes.json   # one object holding a result per scene
econ bench speed-scenes --record           # one run towards this machine's baselines
```

Run the Release `econ.exe`, never `dotnet econ.dll`: the two read 10 to 15 % apart and every stored baseline of
this PC was recorded through the launcher (`README.md`). The run starts each pass the same way it was started
itself, so this holds for the passes too.

Every other option `econ bench` takes is handed to each pass as it was written - `--record`, `--baselines`,
`--pictures`, `--frames-in-flight`, `--hitch-over`. Two are refused, because a run that measured fewer than
every scene, or judged this build against another build, is not this command's answer: `--only` (measure one
scene under its own suite instead) and `--against`.

## The window the report flow asks for

One option is not the run's to pass on: `--visible-window`. The command adds it to the one pass that needs it,
the report flow's (`presentation:moment-report`), and to no other. It makes the scenes that take a window draw
into a window the owner can see instead of the hidden one every scene draws into by default; only the report
flow takes it, because its own acceptance asks for the measurement over a real window the owner watches the
report being written in. It is a word of the whole pass, not of one scene, and part of the shape the row's
baseline is stored under, so a visible pass and a hidden one are never compared - which is why the report flow
is a pass of its own.

Measuring that scene by hand takes the option by hand:

```
econ bench presentation --only presentation:moment-report --visible-window
```

Without it the same scene is measured over a hidden window, which is what the fast tests and every build
machine do. That run still produces a `presentation:moment-report` measurement, but it is stored and judged
under the hidden shape, against a baseline of its own; the number this command records is the visible one.

## What it leaves behind

- **On the terminal**, without `--json`: the scenes of each pass as it starts, then a line per scene - the
  median, the 99th percentile, the slowest frame, the bytes, and whether every limit held - with each missed
  limit under it, and a count of the three outcomes at the end. Written as the run goes, so a window cut short
  has still said what it read.
- **One JSON object**, with `--json`: `scenes` holds one result per scene in the order they were measured,
  each with `scene`, `suite`, `passed`, `measured` (the whole of what `econ bench --json` reports for that
  scenario: times, bytes, failures, counts, what the pass produced) and `couldNotBeMeasured`; `passed`,
  `missed` and `couldNotBeMeasured` count them. One object cannot begin before the last pass has run, so take
  the text report instead of `--json` if the run may be interrupted.
- **Recorded runs**, with `--record`: each pass stores its numbers in `baselines.recording.jsonl` beside the
  baselines, and the fifth recorded run writes the baseline, exactly as `econ bench --record` does. Only a run
  inside its own budget that allocated nothing is stored.

Exit codes, which are `econ bench`'s own: `0` every scene held every limit, `1` a scene missed one, `2` the
command line was wrong, `3` a pass could not be measured at all.

Until a scene has a baseline on this machine, the missing baseline is itself a missed limit, so the first run
here exits `1` with every scene reporting it. `--record` five times is what settles that.

## The scenes, and the measurement each answers

| Scene | The measurement it answers |
|-------|----------------------------|
| `presentation:tree-read` | `m5-ui-control` T9: the control screen's widget tree read every frame - the frame, each answer's own time, the widgets in a default answer, an input answered in the frame after it, and no byte while nobody asks |
| `presentation:devtools-console-closed` | `m5-devtools-console` T9: the same scene with the tools closed, which the row below is read against |
| `presentation:devtools-console` | `m5-devtools-console` T9: the developer tools open over the drawn table with the console running one command a frame, and at most 0.05 ms over the closed row |
| `presentation:devtools-inspector` | `m5-inspector-profiler` T10: the inspector paging a million-row store, 32 plots and a profiler view of 200 systems over the table's heaviest tick, and the metric-series memory after 1,000 and after 1,000,000 ticks |
| `presentation:mod-dev-mode-off` | `m5-mod-dev-mode` T8: the same screen with mod development mode off - no byte a frame and no watcher |
| `presentation:mod-dev-mode` | `m5-mod-dev-mode` T8: a layout, a theme and a text file edited under the running screen, each change timed onto the screen |
| `presentation:replay-scrub` | `m5-replay-scrubber` T8: a jump to tick 9,000 of a 10,000-tick recording of the heaviest world on eight threads, with the playback's tick median read against the run that recorded it |
| `presentation:moment-report` | `report-hotkey` T10: the report flow from the hotkey press to the bundle written, over the representative snapshot world, in the visible window its acceptance asks for |
| `idle:frame-workshops` | `m7-idle-game` T10: the game's frame on the workshops screen at 1,000 workshops |
| `idle:frame-market` | `m7-idle-game` T10: the same on the market screen |
| `idle:frame-upgrades` | `m7-idle-game` T10: the same on the upgrades screen |
| `idle:frame-settings` | `m7-idle-game` T10: the same on the settings screen |
| `idle:frame-saving` | `m7-idle-game` T10: the game's frame while an autosave of its own timer is written during play |
| `idle:frame-catch-up` | `m7-idle-game` T10: the frames of a game put down for eight hours while it is carried on, reported against no limit; `idle:catch-up` is the row that judges the wait |

The scenes of the presentation epic's own drawn inventory are not here: `econ bench presentation-acceptance`
already measures those, over a window and beside a load of its own.

**The lit planet** joined that inventory with the goal that built it (`work/lit-planets`, T8), so it is
measured there and not by this command: `presentation:planet-load`, a 400,002-cell hex planet turning under
one sun while a full set of per-cell records is replaced over and over, at 2560x1440 with a median of 3 ms,
a 99th percentile of 6.9 ms and no frame over 13.9 ms. The acceptance measures it as
`presentation-acceptance:planet-load`. On its own, over the thousand frames its budget is stated across:

```
econ bench presentation --only presentation:planet-load --pictures <folder>
```

Its baseline is stored under the backend, the frame's size and the frames in flight, because all three move
its numbers: the frames in flight are what pace how often a full set of records reaches the GPU.

**The same planet with its records prepared off the frame** is a second measured shape beside it,
`presentation:planet-load-off-the-frame`, and the shape a game runs: a thread of the scene's own writes the
next full set of records while the planet turns, the engine checks and packs the set on a thread of the pool,
and the thread that draws only hands the finished set over and submits the frame
(`CellRecords.ReplaceOffTheFrame`). The planet, the cells, the size and the budget are the row above's,
because moving the per-cell work off the frame is what that budget was written for: a median of 3 ms, a 99th
percentile of 6.9 ms and no frame over 13.9 ms at 2560x1440. The two rows are read side by side, which is the
evidence that moving the work helped, and the row above goes on watching the path existing callers still use
(`work/cell-records-off-frame/questions.md`, A1). It is measured under this suite and not by the acceptance,
whose drawn inventory keeps the row above. On its own:

```
econ bench presentation --only presentation:planet-load-off-the-frame --pictures <folder>
```

Its baseline is stored under the same three things as the row above, and the bytes it reports count the
scene's own writing thread and the pool threads that packed beside the upload thread, because work pushed off
the frame is still work the scene does. The report's `produced` line says which of the two shapes really ran:
how many of the last set's records the thread that draws checked and packed itself, 0 for this row and every
record for the row above.

## Why passes and not one scene at a time

`presentation:devtools-console` may add only 0.05 ms to `presentation:devtools-console-closed`, and that limit
says nothing unless the closed row ran before it **in the same pass**, so the two are measured together. The
report flow is a pass of its own because it asks for a visible window, which is a word of the whole pass and
part of the shape its baseline is stored under. A pass in a process of its own is what keeps a scene whose
window or device fails from taking the scenes after it down with it.

## Measuring on this PC

Run it in the quiet window: the owner games and other agents build on this machine, and a pass measured beside
that load reads a slower tail. The scenes draw offscreen apart from the report flow, which takes a real window
for the length of its own pass.
