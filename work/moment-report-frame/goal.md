# The first press of the report key costs no more than any other frame

- **Status:** approved
- **Size:** feature
- **Created:** 2026-12-26, drafted by the orchestrator under the owner's standing instruction to work through the
  remaining items on its recommendation; the owner reviews decisions after the fact
- **Parent:** report-hotkey
- **Repo:** economicon

## For the owner
**Name:** A report key without a hitch
**Summary:** Pressing the report key the first time makes the game stutter for a moment. This removes that stutter.
**You'll get:**
- No visible hitch when a player reports a problem
- A speed record for the report screen, like every other screen has

## Why
`presentation:moment-report` is the one scene of `econ bench speed-scenes` that misses its limits, so `report-hotkey` T10
is still open. Five quiet runs on the owner's PC in a visible 2560x1440 window (work/tool-speed-scenes/progress.md, T9;
its summary, "The one miss") read:
- the slowest frame is the first press, 54.915 ms against 13.9 ms. The second press costs about 1.2 ms. Suspected: the
  picture, the start of the capture's thread and the note box's first layout, all in one frame;
- 96 bytes allocated once over 9,627 frames, absent from the hidden run;
- a median of 13.86 ms and a 99th of 14.19 ms, the same to a thousandth on busy and quiet runs. The window paces the
  frames at 72.1 Hz; the same flow hidden reads 43.0 us and 131.3 us.

## Done when
- [ ] What the first press spends its time on is measured and recorded in progress.md, part by part, before anything is
  changed.
- [ ] No frame of the report flow, the first press included, takes over 13.9 ms of the engine's own time: the window's
  wait for the screen is left out and everything else is in. Work that has to happen once is prepared before the press
  or spread over frames, never moved into the start of a game as a longer wait without saying what it costs there.
- [ ] A test fails when the first press does its one-time work in one frame again, judged by what was done in the frame
  rather than by a clock.
- [ ] The 96 bytes are found and removed, or shown to belong to Windows or the graphics driver with the evidence.
- [ ] The scene reports the window's pace apart from the engine's own time, and the 6.9 ms 99th limit reads the engine's
  own time in the visible window. This is a change to how the scene is judged: write it in questions.md headed
  "Owner review:" with both readings, before and after. Neither number of the limit changes.
- [ ] The report still holds the picture and the state of the frame the key was pressed on. The existing tests of the
  report flow pass unchanged.
- [ ] `scripts/check.ps1 -Full` and CI are green; no budget is loosened and no stored baseline is replaced.

## Scope
**In:** the report flow (`src/Economicon.Moments` and what it calls on a press), its scene and its tests.
**Out:** the report key's binding and the look of the note box, which are placeholders for the owner; every other scene.

## How to work here
Up to four agents share the PC. For the final reading, write `tmp/quiet-wanted`, wait for `tmp/quiet-granted`, measure
with the Release `econ.exe` in the agent job, then delete `tmp/quiet-wanted`. A first baseline is five `--record` runs and
is allowed once the scene is inside every limit. Nobody waits for online runs. Stop only processes you started. Verify a
recursive delete's absolute target and list its contents first; never a bare glob, an empty variable, or after a `cd`.

## Agents decide / owner decides
**Agents decide:** how the one-time work is prepared or spread, recorded in progress.md.
**Owner decides:** loosening a budget, weakening a check, a process file.
