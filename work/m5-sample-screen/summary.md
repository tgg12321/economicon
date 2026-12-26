# A sample screen full of menus

## For the owner
**What changed for you:**
- A screen you can run and click through: tabs, a table and a chart
- The same screen at 1080p, 1440p and 4K, checked against stored pictures
- A mod that restyles it and adds a screen, with no code at all

**Before you merge:**
- The three machines draw the screen on this request; wait for their checks before merging
- Thirteen decisions are listed below for you; reverse any one and the work follows
- With the interface scaled up one chart shows as a sliver; correct, but worth a look

## Details

### What was built

A second sample program, `samples/SampleScreen.Run`, beside the scene sample. It opens one screen declared
entirely in pack data (`samples/SampleScreenPack/pack`) and draws it with engine UI only: tabs with two tabs, a
heading, a list and a 10,000-row table over published simulation data, a line chart of a published history,
a toolbar whose buttons submit simulation commands, a tooltip and a text field. The sample's presentation
assembly holds no renderer call of its own (an architecture test proves it by adding one and watching the
build go red), and the sample's own simulation module publishes everything the screen shows.

The screen lays out identically at 1920x1080 scale 1, 2560x1440 scale 4/3 and 3840x2160 scale 2, with bounds
matching within a pixel, and reflows at a player scale of 1.25. Five cases (those three, the player-scaled one
and the modded one) are captured and compared against an exact-pixel reference per system on Windows x64,
Linux x64 and macOS ARM64 in CI, each with provenance beside it. A data-only mod patches the colours and the
font, moves a widget to another container and opens a second screen from a button it adds. Five injected
inputs each land in the first frame begun after them, running and paused. The program publishes with NativeAOT
with trim and AOT warnings as errors and writes the same report as the regular-runtime build. A warmed frame
allocates 0 bytes at reduced size while the table scrolls, sorts and takes changed rows, with the chart and the
glyph work in place. With `--window --show` a person drives the whole screen with a real mouse and keyboard
through the engine's own window-input connection.

### How to see it working

- Draw it offscreen and read the report: `dotnet run --project samples/SampleScreen.Run -- --capture out.png --size 1920x1080 --tick 60`
  (reports the packs loaded, the screen, 16 widgets, the publication tick and the frame costs as one line of JSON).
- With the mod on top: add `--variant modded` (18 widgets, the mod's pack third in the load).
- In a window you can click: `dotnet run --project samples/SampleScreen.Run -- --window --show`.
- Point it at any folder of packs: `--content <folder>`.
- Check the pack as content: `dotnet run --project src/Economicon.Cli -- content validate samples/SampleScreenPack/pack`
  (exits 0 and names every widget and binding with its file and line; the mod alone exits 1 on its missing dependency).
- The CI steps are `.github/sample-screen-capture.ps1`, `-comparison.ps1`, `-control.ps1` and `-builds.ps1`.

### Review

Adversary round 1 (2026-12-25, commit `67d82f45`): **FIX FIRST**, three blocking findings - a red full gate
over the packs a run loads, a data-only mod crashing the sample when it adds a chart series, and T13's guard
not going red without T13's fix. They became T14, T15 and T16 and are done.

Adversary round 2 (2026-12-26, commit `b5945ccd`): **SHIP**, no finding. Each of the three fixes was confirmed
by reverting it and watching its test go red, and the diff since round 1 was swept for a weakened check (none:
no test removed, skipped or loosened, no budget raised, no suppression, no golden or baseline re-recorded).

No disagreements with either round are recorded.

### Decisions for your review (questions.md)

- **A1:** the menu screen is its own sample program with its own pack, beside the scene sample, rather than a
  second mode of it.
- **A2:** its pictures are kept the way the scene sample's are, reused unchanged.
- **A3:** the big table reads a second set of published data of its own, so the table and the list each show
  what the goal describes.
- **A4:** the run is told the display's scale and the player's scale as two separate options.
- **A5:** the screen keeps its own size when the player scales the interface up; the limit of the reflow is
  recorded.
- **A6:** keyboard moves are asked for over the control API by what they do ("move to the next widget"), never
  by which key.
- **A7:** a captured picture is of one tick, with the chart's whole history, which costs a capture about six
  seconds of waiting.
- **A8:** a button's own file can name the screen a press on it opens.
- **A9:** the mod replaces the screen's font with its own file, through pack layering.
- **A10:** a capture can be told to start drawing late, so a fast machine draws as a slow one.
- **A11:** the engine's navigation keys load as a pack beside the sample's own.
- **A12:** the window's keys are read into the load's own bindings, not the host's.
- **A13:** a run can be pointed at any folder of packs, not only the sample's own.

### Decision records (progress.md)

- How a tab is chosen by widget ID (T2): the tabs widget answers for its own tabs rather than a new seam.
- How a click reaches the simulation (T3): the engine's existing action-command path, which is what a game ships.
- How the 10,000 rows reach the screen (T4): every row every publication, measured against changed-rows-only
  and an on-demand generation.
- Where the chart's published value comes from (T5): a value the sample's own module publishes.
- How the spread is worked out given the world's first tick (T5): the pack's own existing rule for where a
  reading comes from.
- A chart's first publication, when the value is the one it started at (T5): recorded, with both guards and a
  test each.
- Where the reflow stops, and why no share was added to the layout file (T6): a golden for the layout beside
  the tolerance comparison.
- How an agent asks for a key press over the control API (T9): by what the press does, not by the key.
- How a capture is made the same picture every time (T7): the tick the line asks for, stepped one tick at a
  time, measured over nine captures.
- Whether the chart keeps what the frames missed, or the run does not let the world past them (T13): step the
  simulation, where the capture already decided this belongs.
- Make the heavy build fixture wait for cores, or let it wait longer (T14): run it on its own worker, measured
  at 33 s alone against a >180 s wait inside the suite.
- How a test puts a third-party pack in front of the program (T15): the new `--content` option (A13).

### Notes for review in the check output, each with its reason

- `test removed or renamed: Take_ALineChartHoldingPoints_ReportsItsSeriesAndThePointsTheyHoldBetweenThem` -
  renamed by T5 to `Take_ALineChartHoldingPointsItHasNotDrawnYet_...`, which says which of the two chart states
  it is about. The behaviour is unchanged and still tested.
- `.github/gate-cli.slnf`, `gate-rest.slnf`, `gate-values.slnf`, `macos-gate.slnf` changed (CI) - the goal's
  three new projects added to every filter, with a test over the solution and the filters proving it (T1).
- `.github/sample-screen-capture.ps1`, `-comparison.ps1`, `-control.ps1`, `-builds.ps1` changed (CI) - the
  capture, comparison, input-driving and build-comparison steps this goal adds (T7, T9, T10, T14).
- `.github/workflows/ci.yml` changed (CI) - those steps wired into the three systems' jobs and the NativeAOT
  job, with a test over the workflow proving each step is there (T7, T9, T10).
- The fifteen `.github/sample-screen-references/*.png` and `*.provenance.json` files changed (CI) - the five
  cases' reference pictures per system, each committed with the system, architecture, GPU, backend, revision,
  capture arguments and sha256 that produced it (T7, T8).
- `samples/SampleScreen.Presentation/PublicAPI.*.txt` and `samples/SampleScreen.Run/PublicAPI.*.txt` changed
  (the declared public API) - the declared surface of two new projects (T1 onwards).
- `src/Economicon.UI/PublicAPI.Unshipped.txt` changed (the declared public API) - additions only, for the
  widget field that names the screen a press opens (A8), the navigation pack (A11) and the screen view's press.
- `tests/SampleScreen.Run.Tests/SampleScreenLayout.verified.txt` changed (golden files) - the layout golden
  this goal records, checked line by line when it was written and when a merge moved one edge (T6, T7).

### Questions still parked

None. Q1 (how the three machines are made to draw the screen) was settled as the work went and its answer is
recorded in questions.md.

### Follow-ups (not tasks; nothing the goal's own use reaches)

- The table and list room in the sample's draw list is still sized for one table and one list; a mod putting a
  second table where it is really drawn would reach the shortage message rather than a picture.
- `Program.cs`'s `catch (ArgumentException)` is broad, so an argument fault from anywhere inside a run reads as
  a pack problem. Still a message and a nonzero code, never a stack trace.
- A failed frame leaves its atlas pages to the renderer; right for a process that is exiting, worth
  remembering if the sample ever draws two screens in one process.
- Redirecting the run's standard output to the same path as its report makes the run fail on the file being in
  use.
- `BoundValues` never clears a reopened screen's chart series, so navigating back to a chart screen leaves the
  old series registered. The first thing a screen stack would have to fix.
- `SampleScreen.Run.csproj` declares internals visible to a test project that does not exist.
- The committed mod pack carries no font file; the build injects it, so content validation over the checkout
  never sees the font A9 describes.
- `GlyphWorkThread.cs:39` writes its failure on the worker thread where the frame thread reads it with no
  volatile or interlock. Shared with the scene sample, so it predates this goal.
- The base pack keeps its labels inline in the screen file rather than in a text table (still patchable data).
- `--variant` takes only `base` and `modded`; a third-party pack now reaches the program through `--content`.
- At a player scale of 1.25 the right-hand chart is clipped to a sliver (segments fall 219 -> 149 -> 2 at
  scales 105/110/125, so it is plot width, not lost history).
- Two of the engine's audio memory assertions go red when other sessions load this PC and pass on their
  own moments later (`Render_ToTheEndOfATrackOfAWholeMinute...` and `Ready_OverATrackFarLongerThanItsRing...`).
  Main's tests over main's audio code, untouched here; worth a look in the engine.
- The fast gate's 3 s test limit is judged only when this PC is quiet; a quiet run could be red where busy runs
  are green. Worth finding which fast test sits nearest 3 s.
- One `check.ps1` run during T16 came back red with no capture of the failing test and could not be
  reproduced in four other runs of byte-identical source; recorded as a follow-up, not a cause.

### Checks

`pwsh -NoProfile -File scripts/check.ps1 -Full` on `b5945ccd`, this PC: **GREEN in 1,182.9s** (build 107.4s,
tests (all) 1,058.1s, guard scan 16.8s). The review's own fast gate at the same commit: GREEN in 195.0s; the
slow quality cases over this screen 96 passed, 0 failed; `tests/SampleScreen.Run.Tests` 130 passed, 0 failed.

CI has not run on this tip: the two runs on the branch are dispatches of `af7740f4` (T8), the run whose Mac
chart failure became T13 and whose pack-list failure became T14; both are fixed and both guards were confirmed
in round 2. A push to a goal branch starts nothing, so this pull request brings the branch its own run on all
three systems, and a failure there comes back as a task.

`tradegame-game`'s own gate was not run from this session: that repo is outside this one and a session does not
write outside its repo. The engine surface this goal touched is additions only, and a search of that repo
during T2 found no use of the one member this goal renamed.
