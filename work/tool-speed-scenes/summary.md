# The last speed measurements

## For the owner
**What changed for you:**
- Every speed promise left unmeasured now has a test that measures it
- One command runs all fourteen of them and reports each one
- Thirteen of the fourteen came in inside their limits

**Before you merge:**
- The one that missed is paced by the window, not by the work; where to read it is yours
- Nine choices I made are listed below, and you can reverse any of them

## Details

### What was built

Fourteen measured scenes, one command that runs them all, and the first recorded baselines for thirteen of
them. The scenes: the control screen's whole widget tree read every frame (`presentation:tree-read`); the
developer tools open over the drawn table with the console running a command a frame, and the same with the
tools closed (`presentation:devtools-console`, `-closed`); the inspector paging a 1,000,000-row store beside
32 plots and a 200-system profiler view (`presentation:devtools-inspector`); mod development mode reloading a
layout, a theme and a text file under a running screen, and the same with the mode off
(`presentation:mod-dev-mode`, `-off`); the idle game at 1,000 workshops on each of its screens, during an
autosave, and catching up on eight hours away (`idle:frame-*`, `idle:catch-up`); the report flow from the
press to the bundle written (`presentation:moment-report`); and a jump to tick 9,000 of a 10,000-tick
`core-load` recording (`presentation:replay-scrub`).

How to see it working:

```
dotnet build src/Economicon.Cli -c Release
./src/Economicon.Cli/bin/Release/net10.0/econ.exe bench speed-scenes            # every scene, verdict per scene
./src/Economicon.Cli/bin/Release/net10.0/econ.exe bench speed-scenes --json     # the same as one object
./src/Economicon.Cli/bin/Release/net10.0/econ.exe bench speed-scenes --record   # store a baseline run
econ bench presentation --only presentation:tree-read                           # one scene on its own
```

`benchmarks/speed-scenes.md` says how to run the command, what it leaves behind, and which open measurement
each scene answers. A scene that misses a limit does not stop the scenes after it; the run's exit code is 1
and every scene still gets a result.

### The seven open measurements, with their numbers (quiet-PC run, T9)

AMD Ryzen 9 9950X3D, 16 logical processors (the processors agent work is given), direct3d12, 2560x1440.

| Open task | Its limits | What it read | Met |
|-----------|-----------|--------------|-----|
| `m5-devtools-console` T9 | 99th 6.9 ms, max 13.9 ms, closed adds at most 0.05 ms to the median, 0 bytes a frame | open row 182.7 us / 285.1 us / 1.426 ms, closed 136.3 us / 246.4 us / 0.963 ms, added median **+46,400 ns of 50,000**, 0 bytes both rows | **yes** |
| `m5-inspector-profiler` T10 | 99th 6.9 ms, max 13.9 ms; metric-series memory after 1,000 and 1,000,000 ticks | 362.6 us / 478.0 us / 2.459 ms; the series costs **0 bytes at 1,000 ticks and 0 at 1,000,000**; 16 of 1,000,000 rows a page, 32 plots, 202 systems; 724,080 frame bytes reported, not bounded (A4) | **yes** |
| `m5-mod-dev-mode` T8 | each change on screen within 1 s, no frame over 13.9 ms; mode off 0 bytes a frame and no watcher | layout **276.4 ms**, theme 252.6 ms, text 252.1 ms, max frame 5.193 ms; mode off 0 watches, 0 bytes, max 0.185 ms | **yes** |
| `m5-ui-control` T9 | no frame over 13.9 ms, each answer within 100 ms, at most 200 widgets by default, each input answered the next frame, 0 bytes a frame unused | max **2.660 ms**, 200 widgets an answer, longest answer about 2.3 ms of 100, inputs answered the frame after they were asked, **0 bytes over all measured frames** | **yes** |
| `m7-idle-game` T10 | 99th 6.9 ms and max 13.9 ms on every screen and during the autosave; the catch-up reported, not bounded | five rows, medians 90.6-99.3 us, 99th at most 124.3 us, max at most 1.399 ms, 0 bytes; 1,000 workshops standing, 1 autosave inside its own frames; eight hours carried on as **574,000 ticks in 2.775 s** | **yes** |
| `report-hotkey` T10 | no frame over 13.9 ms, 99th 6.9 ms held, screenshot inside its 1 s upstream bound, the two spans apart, background and retained memory | **missed** in the visible window: median 13.8641 ms, 99th 14.1861 ms, max 54.915 ms, 96 bytes once. Evidence ready 207.6 ms after the press, bundle 60.1 ms after the submit, 64 frames drawn while completion was held, screenshot at most 81.3 ms, 1,083,552 bytes written in the background, 48,820,864 still held. The same flow hidden: 43.0 us median, 131.3 us 99th | **no, see below** |
| `m5-replay-scrubber` T8 | no frame over 13.9 ms, playback tick median within 10 % of `core-load`'s own at eight threads | max **1.156 ms**; 9,000 played ticks at 1,556,479 ns against the recording's 1,441,791 ns, **108 %** of it | **yes** |

**The one miss.** `presentation:moment-report`'s median did not move by a thousandth of a millisecond across
five quiet runs and two busy ones (13.8635 to 13.8702 ms, 72.1 Hz every time) while every other scene got
measurably faster when the machine went quiet, and the same flow measured hidden reads 43.0 us. That is the
window pacing the frames, not the work. The slowest frame is the first press (the picture, the capture's
thread and the note box's first layout; the second press costs about 1.2 ms), and the 96 bytes are one
allocation over 9,627 frames, absent from the hidden run. Per goal.md (*Out of scope*) a miss is reported with
its evidence and a suspected cause, not fixed here. No budget was loosened and no baseline was recorded for
this scene; the other thirteen each got a first baseline from five recorded runs, stored for this machine, and
nothing already stored was re-recorded.

### The final review

**Round 1: FIX FIRST**, at f92cc8ab - three findings, all accepted, all turned into tasks: the tree-read
scene's release could hang 30 s and then throw with the drawing app still held, which killed fifteen passing
tests in unrelated fixtures (T10); the scene's fast tests needed a quiet PC and a wall clock, which goal.md
forbids (T11); and `--visible-window` was a word of the command the CLI itself never named (T12). Two of the
risks it listed became T13 (the inspector frame allocated a page turn's query parse on an unrelated frame) and
T14 (the replay scene's fast test judged a wall-clock tick median).

**Round 2: SHIP**, at e4e88e85, with no findings. It reverted each of the five fixes in its own worktree and
showed the named test fail, then restored it: the pre-fix release read 14 failed of 26 with the same
"SDL is already running in this process"; the inspector's old parse reads 120 bytes on the frame the test
holds to zero; mutating the 100 ms verdict at its source fails both of its new tests; two mutations of the
replay median rule each fail their own test; and three separate reverts of the option's three lists each go
red on their own. All 38 tree-read, replay-scrub and interface-scene tests passed with 32 logical processors
at 100 %, and the inspector fixture 9 of 9 three times over under the same load.

**Disagreements:** none. Every finding of both rounds was accepted.

### The choices you can reverse (questions.md)

- **A1:** How the tree-read scene counts the frames an input waited - the frame loop waits until the input has
  reached the screen, which needed one new public reading a game's own loop gains too.
- **A2:** What the tools' 0.05 ms is added over - this scene's own two runs, open over closed; the bare table
  draws through a different mechanism and could not be compared.
- **A3:** Which "heaviest tick" the tools' scene runs over - the big table's own re-sort (0.392 ms against
  0.010 ms between sorts), not the engine's held-open simulation tick.
- **A4:** The inspector's row reports its frame bytes instead of being held to none - the engine's inspector
  reads a state answer as a document on the drawing thread, so every page a developer turns costs bytes there.
- **A5:** The reload scene runs a screen of its own shaped like the sample screen - neither shipped pack has a
  text file to edit, and a pass saves over these files.
- **A6:** One command measures the scenes as a benchmark pass per group, run as children - the added-cost
  limit needs its pair in one pass, and the report flow's pass wants a visible window.
- **A7 (owner review):** The report flow is measured in the visible window its task asks for, which is what
  missed. The quiet window has now settled that those frames are paced by the screen; which reading that
  task should be judged on - the hidden run, a window with its pacing off, or the flow's own stage times - is
  your call, and windowed pacing belongs to another goal.
- **A8:** The release's own tests judge it by what it threw, never by a wall clock.
- **A9:** The tree-read scene's fast tests wait for the answer and leave the 100 ms to the measured row, which
  still times every answer, still faults a pass that went past it and still says whether it held.

### Decisions recorded on the way (progress.md)

- How one metric series' memory is read: an exact count, not the process's memory, which moves with whatever
  else is held (T3).
- What screen the reload scene runs and out of which pack: a pack of the scene's own, because neither shipped
  pack has a wording a text edit could change on screen, and nothing committed may be saved over (T4).
- Which frames of a reloading pass are held to no byte: the frames with no edit in flight, so a game in this
  mode that is not being edited allocates nothing at all (T4).
- How the bench rows reach the idle game's drawing side: from inside, as its own test projects already do; a
  row that measured a differently assembled game would measure a game nobody plays (T5).
- The reference is aliased, rather than changing a decision another goal took on purpose (T5).
- A row per screen rather than one row drawing them all: one median over five screens would give the epic one
  number where it asked for five (T5).
- Where the moment reports are composed for the scene: in the sample, reached through the alias (T6).
- What world the flow runs over: the representative snapshot world, so the copy and save stages are the size
  the budget means (T6).
- How the held frames are measured rather than asserted: counted and timed inside the window the hold was
  open (T6).
- What the playback's tick median is read against: the recording run's own median at eight threads, the
  engine's convention for a replay's tenth (T7).
- How the playback's ticks are timed: per tick, so the playback's own extra per-tick work is in the number
  (T7).
- How one command gathers scenes from different suites: a child `econ bench --json` per pass, a mechanism the
  repo already uses (T8).
- The scenes become a name of `econ bench` rather than a verb of their own: the acceptance-run table is
  headless and the drawn scenes could not pass there at all (T8).
- What the release waits for: the agent's thread having ended, the one condition that cannot be raced (T10).

### Notes under "Notes for review" in the check output

- `src/Economicon.UI/PublicAPI.Unshipped.txt`: one line, the screen's new "somebody is waiting to read me"
  reading, which A1 explains and a game's own frame loop uses (T1).
- `src/Economicon.Host/PublicAPI.Unshipped.txt`: one line, the host's "pictures being written" reading, which
  the report flow's scene needs to know a capture is in flight (T6).
- `benchmarks/baselines.jsonl`: thirteen new baseline lines, which is T9's whole purpose and what goal.md's
  *Permissions* allows. No existing line changed; the diff is thirteen insertions and nothing else.
- Three tests renamed or loosened by T11 and T14: the tree-read pass's fault check now filters the
  "an answer took" fault, the replay pass's the "tick median" one, and the tree-read test's answer assertion
  became a self-consistency check. Each limit got a new fixture that fails when its rule is mutated, which
  round 2 proved by mutating them; the real bench row still judges the unfiltered faults.

### Still parked, and follow-ups

Nothing is parked: no `Q` entry is waiting on an answer. A7 is an assumption, not a question, but it is the
one reading that needs your call (above).

- The report flow's frame times cannot be read from a visible window while the window paces at 72 Hz; what
  that measurement should be read from instead is A7's open end.
- `ModDevModeLoadTests`'s one-second reload bound, `MomentReportLoadTests`'s screenshot bound and the
  inspector's allocation count are fast-tier assertions that still move with machine load. They were green
  under full load here and in the full check; whether they should leave the fast tier, as the tree-read and
  replay ones now have, is a follow-up.
- `SpeedScenes.Passes` and `IdleGameSuite.Screens` are closed lists in C#, so a game repo's own speed scene
  and a mod-added screen cannot join the command without editing the engine. That was T5's decision (c),
  taken for baseline stability.
- The baselines are stored under 16 logical processors, the affinity agent work is given, so they read back
  only from inside that job, and each pass measures its scenes with `--only`. Both match existing rows; worth a
  line in `benchmarks/README.md` when someone next edits it.
- `SceneResult`'s own doc says a file is written per scene into a folder; nothing writes one. A stale
  sentence.
- A malformed inspector query now sets the page from the reason directly and no longer leaves the last refusal
  set (T13). Nothing reads that; the reason still reaches the developer through the page.
- The agent answers only part of the tree-read scene's frames, so that row's median blends served and unserved
  frames. The maximum and the answer time, which are the limits the task names, still bind.
- The inspector asks its page again after a playback jump and reads the query off its text once more. A jump
  is not a frame; if a scene ever measures frames across one, it is the same fix.

### The checks

- `pwsh -NoProfile -File scripts/check.ps1 -Full` (T13, the local full check this goal owed, because it
  changed what the graphics card draws): **GREEN in 1,740.2s** - `[ok] build 102.7s`,
  `[ok] tests (all) 1,627.5s`, `[ok] guard scan 10.1s`.
- `pwsh -NoProfile -File scripts/check.ps1` at finish: **GREEN in 8.6s** (nothing changed since the last green
  check; guard scan with the two declared-API notes above). The round-2 review's own run in a clean detached
  worktree: **GREEN in 204.4s**.
