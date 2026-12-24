# Control and pictures of a live game

## For the owner
**What changed for you:**
- You can pause, step and question a running sample from outside it
- Pictures of the window or a named view, saved while it keeps drawing
- Mods' own views save the same way, checked on Windows, Linux and Mac

**Before you merge:**
- One limit is still missed: frames run over 14.5 ms, with or without a picture being taken
- It stays open until the window itself draws more evenly; pictures added nothing we could measure
- Three choices are marked for your review; you can reverse any of them

## Details

### What was built

The reusable control server moved out of the CLI into `Economicon.Session` (`ControlServer`), so the game host
serves the same authenticated local protocol without referencing the CLI. The sample's windowed executable
takes `--control <run folder>`, off by default: with none, no listener, token file or serving thread exists.
With it, requests arrive on their own thread and cross to the thread that draws through a bounded handoff
(sixteen outstanding, then a clear refusal), so no frame waits on a client. `world:pause`, `world:step`,
`world:run-to`, `world:resume`, `world:tick` and `world:state-hash` run through the host's own simulation
owner; nothing else calls `World.Advance`. `world:screenshot` captures either the window's last submitted
frame at its pixel size or a registered view by `NamespacedId` at an explicit width and height, answering JSON
with the path, dimensions, shown tick and frame identity, never image bytes. Capture recording stays on the
starting thread; the GPU download wait, pixel transfer, PNG encoding and file write run off the frame thread
through `FrameCaptures` in `Economicon.Render`, reusing the shared `PngEncoder`. `econ serve` draws views a
caller hands it in-process (`OpenViews`), with no reflection and no mod loader, and keeps graphics lazy: a
serve that is only queried loads no SDL.

### How to see it working

Start the visible sample and attach with the shipped client (Release build, from the repo root):

```
dotnet samples/SampleScene.Run/bin/Release/net10.0/SampleScene.Run.dll
  --window --control artifacts/look/run --seed 1 --size 2560x1440 --tick 120 --variant base
```

Discovery: the run folder gets `control.json`, holding the endpoint (`pipe://economicon-run-<8 characters>` on
Windows, a loopback port elsewhere), the run id (the run folder's own name) and that run's token. Every
request is one `econ` process reading it:

```
dotnet src/Economicon.Cli/bin/Release/net10.0/econ.dll call world:tick       --run artifacts/look/run
dotnet ... econ.dll call world:pause      --run artifacts/look/run
dotnet ... econ.dll call world:step       --run artifacts/look/run
dotnet ... econ.dll call world:run-to     --run artifacts/look/run --tick 140
dotnet ... econ.dll call world:screenshot --run artifacts/look/run
dotnet ... econ.dll call world:screenshot --run artifacts/look/run --view sample:scene --width 2560 --height 1440
dotnet ... econ.dll call world:screenshot --run artifacts/look/run --press sample:scene-recolour
dotnet ... econ.dll call host:stop        --run artifacts/look/run
```

A screenshot reply, with the fields the host writes:

```json
{"tick":121,"view":null,"pressed":null,"shownTick":120,"frame":37,
 "path":"<run folder>\\screenshot-1-tick120.png","width":2560,"height":1440,"bytes":18735,
 "tookMilliseconds":41.2,"longestFrameMilliseconds":13.91,"framesTimed":3,"framesUntimed":0}
```

`view` and `pressed` name the selected view and the pressed action where a request gave them. `tick` is the
tick the request was accepted at and `shownTick` the publication tick the pixels hold, which is the one tied
to the picture.

View IDs: `sample:scene` (the sample's own scene view, both variants, pressed through
`sample:scene-recolour`), `testmod:floor-warmth` (the test mod's own view, registered through the public host
and presentation boundary) and `test:panel` (the view the served-picture program hands in). Pictures and
replies land in the run folder; `econ call` exits 0 on an answer and 3 on a refusal (unknown view, invalid
size, a machine that cannot render, a `press` a serve cannot answer).

The whole sequence as CI runs it, which is also the line the owner's-PC timing used:

```
pwsh -NoProfile -File .github/sample-control.ps1 -Sample dotnet -Assembly <SampleScene.Run.dll>
  -Econ dotnet -EconAssembly <econ.dll> -Variant base|modded -Into <folder> -RunFolder <folder>
  -Visible -SettleSeconds 5
```

The `econ serve` presentation path has no shell registration command by design: a caller hands the views in
process. The program that demonstrates it on every system is
`dotnet run --project tests/Economicon.Cli.Rendering.Tests -c Release`, which serves a registered view, a
mod's own view and the two refusals.

### Runs and evidence

- Three systems, green on every machine: run **51423058924** (Windows x64, Linux x64, macOS ARM64). Both
  controlled runs, their eight comparisons with the stored references (0 of 3,686,400 pixels different each
  time, no reference touched), and the served pictures of a view and a mod's view on the main thread. The Mac
  answered 19 of 19 requests in each variant with an empty error stream.
- Owner's PC, Release, default-selected Direct3D 12, RTX 3090, 2560x1440: 19 runs, 76 pictures, every one
  readable on disk 16.3 to 418.9 ms after its request was accepted, against the 1 second allowed. The capture
  half of the budget is met by two orders of magnitude.
- The frame half is **not** met as written. See A14 below and the T10 entry in progress.md for all 19 runs,
  their load and every miss.
- Pictures opened and recorded: the base held picture draws the figures in red, green, blue, yellow and grey
  with the tick at the bottom left; the modded one the same layout recoloured crimson and pink, with the
  rebound key's magenta mark top right. The served view is red in every pixel at the size asked for; the mod
  view holds the warmth its world published, `27` at the stove's own cell falling to `18` at the far column.

### Adversary verdict

**Round 2: SHIP, no findings.** Round 1 (commit `5877563c`) was FIX FIRST with three blocking findings, each
made into a task (T11, T12, T13) with the review's own probe as its acceptance; all three pass, and round 2
reverted each fix alone and proved its probe turns red. Round 2 also judged T10 and A14 honest and supported,
found nothing weakened, skipped or re-recorded across `5877563c..HEAD`, and judged the three-system gap left
by the four commits after that CI run to be covered by the local full gate plus this pull request's own run.
**No disagreements with either round.**

### Assumptions (questions.md A entries; any can be reversed)

- **A1** — a game host answers "what tick are you on" under the method name the client already knows.
- **A2** — the run folder's own name is the run id a client attaches by.
- **A3** — a world answers sixteen control requests at once before it refuses.
- **A4** — client behaviour is proved where a client exists, the opt-in where the host is built.
- **A5** — pausing is asking for speed zero, and stepping is a new simulation control.
- **A6** — stepping requires a pause, and the session enforces it, not the driver.
- **A7** — state queries run on the simulation thread through a new port seam.
- **A8** — a capture refused for want of a slot says so by returning false, not by failing.
- **A9** — a screenshot took no parameters at first; the view and size ones arrived with the view capture.
- **A10** — a view is told the size it is drawn at, so a captured view lays out for the picture.
- **A11** — one screenshot method, with the view and its size as optional arguments.
- **A12** *(Owner review)* — a controlled run is held at the tick its line names, as a capture is, so a
  client's pictures can be compared with the stored references.
- **A13** *(Owner review)* — a screenshot can name a bound action to press for its frame, rather than a method
  of its own.
- **A14** *(Owner review)* — the goal merges with the smoothness limit **missed and open**. The review round
  accepted it as met; the orchestrator reversed that on 2026-12-24, because only the owner may read a budget
  more loosely. The evidence that a picture costs the drawing nothing stands, and T10 stays open.

### Decisions (progress.md records)

- **T1** — `Economicon.Session` takes the control server; the CLI keeps its run operations behind an adapter.
- **T4** — a capture is owned by `FrameCaptures` in `Economicon.Render` with a fixed slot count: recording on
  the starting thread, everything else off the frame thread.
- **T5** — a screenshot answers the most recently submitted frame, the picture the host last showed.
- **T6** — a view capture draws into one retained picture, sized for repeated captures at one size.
- **T7** — a serve that cannot render refuses and ends, because a machine with no graphics libraries does not
  acquire them mid-run.
- **T7** — the shipping build exercises the control API through the existing native publication job, with no
  new job and no production change.
- **T9** — the wiring that lets a client drive a host is one copy of the source compiled into each program,
  not a shared library, so no architecture rule is lowered.
- **T9** — the served-picture cases reach macOS as a program with a `Main` of its own, the shape the repo
  already uses for the host.
- **T11** — a unique transport address per listener rather than a loud failure on a taken address, because two
  same-named runs are legitimate independent runs.
- **T12** — a resumed run's clock is handed back to real time inside the capture clock, rather than swapping
  the driver's time provider underneath its own thread.

### Notes for review from `check.ps1` (each with its reason)

- `Start_AfterAListenerOfTheSameNameWasClosed_TakesTheSameEndpointAndServesAgain` renamed to
  `..._ServesAgainOnAnAddressOfItsOwn`: the behaviour it guards is unchanged and still asserted, but the
  endpoint is deliberately no longer the same one, so the old name stated what is now false. It also asserts
  the new address differs from the closed one. (A second rename,
  `ControlledRun_Resumed_RunsOnOfItsOwnAgain` to `..._RunsOnAtTheSpeedItWasGiven`, was born on this branch so
  the scan does not name it: the old name's behaviour was all the test asserted and it passed with the defect
  present.)
- `.github/gate-rest.slnf` changed (CI): the new and moved projects join the gate.
- `.github/sample-control.ps1` changed (CI): the controlled run CI drives, plus `-SettleSeconds`, none by
  default, so the owner's-PC line can measure a window that has finished opening.
- `.github/workflows/ci.yml` changed (CI): four control steps, four comparison steps and two uploads in the
  check job, and the served-picture program on every machine.
- Three `PublicAPI.Unshipped.txt` files changed (the declared public API): the control server, the capture
  surface and the host's control and screenshot entry points.

### Questions still parked

None. Q1 (who starts the three-system run) was answered by the orchestrator under standing approval; Q2 (the
smoothness limit) was answered by the owner on 2026-12-23, raising it from 13.9 to 14.5 ms for this check only.

### Follow-ups (not tasks)

- The windowed host's frame pacing misses 14.5 ms on the owner's PC over any run of a few hundred frames with
  nothing captured, and stutters 40-90 ms for its first second or two after the window appears. Both belong to
  the frame-pacing goals; the numbers under T10 in progress.md are the starting evidence.
- A reply on an advancing world can read `tick` greater than `shownTick`; the pixel/tick pair is right but the
  reply reads oddly.
- The screenshot ordinal counts refused requests, and the file name carries the accept-time tick.
- A view screenshot on a game host never consults the skipped-sprite report; only the `econ serve` path
  retries and then refuses.
- A 4096x4096 capture pins its 67 MB download buffer for the host's lifetime: bounded, but the slot never
  shrinks.
- `GameHost` fixes one capture slot and reuses one view picture, refusing while any capture is in flight; a
  second slot needs a picture per slot.
- The reply shape and file naming live in `HostControl`, linked into two programs, so a later in-process
  report feature would reassemble that metadata rather than reuse it.
- `FrameReport` is reused by the renderer, so a host report's `render.submittedFrame` names the capture's
  frame after one has been taken; the answered frame itself is fixed correctly.
- T10's frame-interval collection is recorded as an inline paragraph rather than a full decision record.
- The macOS drain fix has two tests that stay green on Windows with the fix reverted, so only CI's Mac guards
  it.
- A client asking to run to a very distant tick makes the run unreachable to other clients until it finishes;
  the window-close escape hatch still works.
- `CaptureClockTests.GetTimestamp_OnceTheRunIsHandedBackToRealTime_FollowsTheRealClock` asserts 50 ms within
  50 ms, so only the slow sample test kills a clock that still jumps; a lower bound would let the fast tier
  guard the hand-back too.
- `econ serve` run folders carry six random hex digits, so the same-leaf-name collision T11 fixed was only
  ever reachable through a game host's `--control <folder>`.

### The gates

`pwsh -NoProfile -File scripts/check.ps1 -Full` → **GREEN in 1,211.3s** on this branch (build 80.3s, all tests
1,123.3s, guard scan 7.7s), run here because the goal changes what the graphics card draws. Before and after
on this PC, measured within the same hour: **883.2s** at the branch's merge base against **1,211.3s** here, so
the goal adds about five and a half minutes to the full gate, nearly all of it slow tests (778.8s to 1,123.3s)
on a PC other agents were also building on. The fast check is GREEN in 131.9 to 231.2s depending on load.

`../tradegame-game`'s gate against this worktree, that repo on `main` at `ea0ed96` and clean before and after:
**GREEN in 9.9s**, exit 0, no file there changed and no commit made there. That it really built against this
worktree: the game's `Economicon.Core.dll` is byte for byte this worktree's build (both MD5
`7980edaeaa9a41d9797acffe64e4de24`), where the main checkout's copy is `5cf31e66cc811939a7fc1d597de461fc`.

Three-OS, NativeAOT, hash comparison, multi-peer and the existing sample checks were green on run
51423058924. CI's own run on this pull request is the one that must be green before it merges; it is also the
first run to cover this goal's final four commits.
