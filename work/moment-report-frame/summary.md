# A report key without a hitch

## For the owner
**What changed for you:**
- The report key no longer stutters, the first press included
- The report screen now has a speed record, like the others
- Three faults in the report flow were found and fixed on the way

**Before you merge:**
- Two decisions marked for your review change how this screen's speed is judged
- Agents are sharing your game's cores again; one parked question asks whether to stop that
- This branch needs newer work merged into it first: one speed-record file clashes

## Details

### What was built

The first press of the report key cost 54.9 ms of a frame that may take 13.9 ms, because it did all of its
one-time work at once: the note box's screen built and laid out, the capture's thread and a window-sized
download buffer made, the request's folder opened and three paths walked for the first time. The report
surface now makes those twelve pieces one a frame over the frames before any press, from its own frame step,
and counts them, so a press frame that makes anything for the first time fails a test by what it did rather
than by a clock. The press itself only puts the prepared box on view and focuses its field. The scene's
judged time is now the engine's own CPU frame with the window's wait for the screen and the span inside the
driver's submission taken out, with the window's pace reported beside it, and a baseline's identity names the
clock so a visible run is never read against a hidden one. The 96 bytes the visible window allocated were the
engine's: `ScreenLibrary.Close` was boxing its screen into an interface call once per close.

Three defects this goal had left behind were found by the thorough round and fixed, each with a test that
fails when the fix is reverted: a warm-up picture holding the run's only capture slot, the development tools'
last glyphs outliving the drawer that wrote them, and a press landing in two frames of the preparation that
walked the box's focus path back and so lost the typed note.

**How to see it working.**
- `dotnet run -c Release --project src/Economicon.Cli -- bench presentation --json --only presentation:moment-report`
  reports `oneTimePiecesBeforeTheFirstPress` 12, `framesThatPrepared` 12, `thePressMadeForTheFirstTime` 0 and 0,
  `theBoxsDrawingWasWarmedBeforeTheFirstPress` 1, `frameThreadBytesOfIdleFrames` 0, every one of the twelve
  `thePressNanoseconds.<part>` parts of the press frame, both waits and `measuredCompletions`.
- Add `--visible-window` for the judged reading in a window, with the window's pace beside it.
- `pwsh -NoProfile -File scripts/check.ps1 -Full` runs the whole gate, this goal having changed what the
  graphics card draws.

**What it reads now**, five quiet runs on the owner's PC in a visible 2560x1440 window, against 6.9 / 6.9 /
13.9 ms: median 0.0491 ms, 99th percentile 0.1031 ms, slowest frame 11.9324 ms, 0 hitches, nothing allocated
on an idle frame, 2 of 2 reports published with their pictures. The same flow hidden reads 0.0373 ms and
0.1005 ms. The first press came from 54.915 ms to 12.130 ms; its box's screen is 73 times cheaper, its layout
5,000 times, its capture 11 times, and what is left of a first press over a warmed one is about 3 ms of
just-in-time compilation that a game shipped compiled ahead of time never pays. The scene's first stored
baseline is the median of those five runs; no stored line was replaced and no budget was loosened.

### Adversary verdict

**Round 1: SHIP**, no findings. It reverted each fix in turn and watched the named test fail, pressed the key
on every one of the thirteen frames of the preparation (the box came up, kept the keyboard, kept the note and
carried its picture each time), and ran the slow suites and the two that caught this goal's late defects
green in Release. Nothing is disagreed with. Its two red quick rounds were the 3 s fast-test lottery the
parked question below describes, each on a different untouched test.

### Assumptions, each the owner's to reverse

- The guard flagged the last goal's statement while its pull request was open; the owner merged it, and the
  check went green with no exception written (A1).
- **Owner review:** the report scene is judged on the engine's own frame, declared by the scene rather than
  by a switch on the run, with the window's pace reported beside it. Before: 13.86 ms median, 14.19 ms 99th.
  After, the same run: 0.0494 ms and 0.1155 ms, against a hidden 0.0373 and 0.1005. Neither limit moved (A2).
- **Owner review:** two slow tests of other screens moved to the thorough round, which runs before any merge;
  no assertion weakened (A3).
- **Owner review:** the judged frame now also leaves out the call the driver holds a frame for, about 20 us
  of engine work with it, which every hidden run still counts in full (A4).
- **Owner review:** six plots-screen tests moved to the thorough round for the same reason as A3 (A5).

### Decisions recorded

- Where a visible scene's clock is chosen: a declaration on the scenario, over a switch on the run or the
  window option deciding for every drawn row - the scene knows what a command line does not, and a mod's
  scene reaches it (T2).
- Where a press's one-time work is made: over the frames before a press, from the surface's own frame step,
  over the surface's construction or a call a game must remember (T3).
- The box: built, bound, restyled and laid out ahead, the press only showing it - the only option a press can
  be judged on by what it did (T4).
- The two gaps left in the press frame: each path walked ahead and counted, rather than left to the press (T7).
- Where the display's pacing is taken out: the whole submission call, over a per-frame processor-time
  correction, judging on processor time, or waiting on the swapchain, which SDL does not expose (T6).

### Notes for review, with their reasons

- `Build_OfTheHost_HoldsTheFramesZoneNamesOnlyWhereZonesAreCompiledIn` renamed to
  `Build_OfAnAssemblyThatOpensZones_HoldsItsZoneNamesOnlyWhereZonesAreCompiledIn`: the same assertions, now
  over every assembly that opens zones rather than the host alone (T1).
- `PublicAPI.Unshipped.txt` changed in five projects: the parts a press reports, the pieces a frame made, the
  scene's clock declaration and `FrameReport.SpentInsideTheSubmission`, the number a judging run takes out.
- Seven slow-marked tests (one whole fixture, six of the plots screen): A3 and A5 above; no assertion
  weakened, all still run before a merge.
- Two tests' expected piece counts moved from 11 to 12, because the warm-up picture's own capture slot is one
  more piece made ahead. Each still fails when a piece it names is not prepared.

### Still parked

- Whether the limit keeping agents off the owner's game cores should be put back: the shared job stopped
  applying it, a game measured about seven times slower without it, and the fix is in a script only the owner
  may change. The stored baseline was recorded under the limit, so until it is back the scene reports its
  baseline as missing rather than as a worse reading (Q2).

### Follow-ups, not tasks

- A press that builds its own box does not raise the pieces count, so the count alone would not fault a bench
  run that lost the box's preparation; a hand-written count of 12 catches it today.
- A window made larger before the first press leaves that press re-making the download buffer, 6.1 ms at
  1440p and inside the frame's budget; the resize case is not in T3's record.
- Only the bench scene warms the box's drawing; the sample run still makes its text drawer on the first frame
  the box is open, 10.9 ms, and a game or mod must warm it through the public tree itself.
- One preparation piece, the box's first layout, has read 18.5 ms on a busy PC - over a frame's budget, in
  the scene's setup frames.
- Composing reports now raises the host's picture count by one, so a game that sets it afterwards is ignored,
  and a run carries one more window-sized buffer (14.7 MB at 1440p).
- A thirteenth piece means editing three hand-written counts and the branch that is also the latch.
- The longest preparation piece is reported as a number without saying which piece it was.
- The hidden shape of the scene still has no stored baseline; the host's own late-frame reasons still do not
  know about the submission's span.
- A reports folder that cannot be made at all now fails at the preparation's capture rather than refusing the
  press; nothing in the repo reaches one.
- `origin/main` is 77 commits ahead and `benchmarks/baselines.jsonl` conflicts: main re-recorded many scenes
  while this branch added the one line this scene never had. The union was tried here and the check is red
  for main's own reasons - the guard stops on an owner-controlled goal statement main added, which a goal
  branch may not carry, and one of main's fast tests reads 3.5 s against the 3 s limit - so the merge was
  aborted and the branch left green.

### The check

`pwsh -NoProfile -File scripts/check.ps1`: **GREEN in 35.1s**, build, fast tests and guard scan, with the six
notes above. `scripts/check.ps1 -Full`: **GREEN in 1,141.6s**, run locally because the goal changed what the
graphics card draws. No CI run has started on the branch; the pull request's own run is what gates the merge.
