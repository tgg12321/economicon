# A window that draws evenly: no skipped screen refresh when nothing asks for one

- **Status:** approved
- **Size:** feature
- **Created:** 2026-12-26, drafted by the orchestrator from the follow-up of `m4-control-screenshots` (T10); approved
  under the owner's standing instruction to work through the remaining items on the orchestrator's recommendations
- **Parent:** m4-platform-2d
- **Repo:** economicon

## For the owner
**Name:** Smooth drawing in a window
**Summary:** Now and then a game's window shows the same picture twice, even with nothing happening. After this it keeps an even pace, or the report says exactly what outside the engine got in the way.
**You'll get:**
- A window that keeps pace with your screen
- A report that says why a picture came late
- The last open limit on saved pictures measured again

## Why
Design section 9 asks for 144 pictures a second with no hitches. On the owner's PC the sample's window draws at
about 7 ms a frame, but in all 19 runs recorded in `work/m4-control-screenshots/progress.md` (the section on its
T10) the longest frame of a stretch with nothing asked for was 15.1 to 397.7 ms, and a window that has just opened
stutters up to 91.67 ms. The runs in the benchmark, which have no window, hold 13.9 ms. T10 of that goal is still
open because of it.

## What is already known
- The frame waits in `src/Economicon.Render/WindowTarget.cs` on `SDL_WaitAndAcquireGPUSwapchainTexture`. No present
  mode is chosen anywhere, so SDL's default (vsync) is used, with two frames in flight.
- The reported frame time is the interval between two frames finishing on the card, so one skipped refresh of a
  144 Hz screen reads as 13.89 ms and any jitter on top passes 14.5 ms.
- Taking a picture of the window adds nothing measurable; the misses are the window's own.
- Direct3D 12 is the default on Windows since 2026-12-20; Vulkan is the automatic backup.
- Other work on this PC makes it far worse, so a cause must be shown with runs that alternate, not one after another.

## Done when
- [ ] **The causes are named with evidence.** For the sample's window on the owner's PC, over at least 5,000 frames
      with nothing asked for, every frame over 14.5 ms is put down to one of: the engine's own work, waiting for the
      screen, a collection by the runtime, the thread not being given a processor, or not explained. The table is in
      progress.md, with the share each cause has at opening and once settled.
- [ ] **The engine's own causes are fixed.** No frame over 14.5 ms is put down to the engine's work, to a collection,
      or to the order the engine waits, draws and hands over in. Each fix has a test that needs no quiet PC and no
      wall clock where one can be written, and an alternating before-and-after measurement where one cannot.
- [ ] **Opening a window does not stutter from the engine's work.** What has to be built once (pipelines, atlas
      pages, first uploads) is built before the window shows its first game picture, or spread out.
- [ ] **A late frame says why.** The host's frame report and its JSON name the cause of the latest late frame and
      count them per cause, at 0 bytes allocated per frame, and `docs/` says how to read it. A mod's view that is
      slow is named as the view it is, as the profiler does.
- [ ] **Measured on a quiet PC.** In Release on Windows with the default backend: one settled run of 10,000 frames of
      the sample's window at 2560x1440, and the documented run of `m4-control-screenshots` T10 repeated. No frame over
      14.5 ms that is not put down to something outside the engine. A miss is recorded as a miss.
- [ ] **Gates and handoff**: checks green, final review passed, summary written.

## Out of scope
A present-mode or frame-rate setting for players, variable refresh screens, Mac and Linux tuning (their checks stay
green), and the time a simulation tick takes.

## Permissions
Public API additions, samples and docs of this repo. No change to `scripts/`, `.claude/`, workflow documents or other
goals' text. No budget is loosened, no existing performance baseline is recorded again. Choosing another present mode
as the default is allowed when the measurements show it is better and it does not tear; log it as `Owner review:`.

## How to work here
- A visible window appears on the owner's screen. Open one only when the PC has had no input for 10 minutes; otherwise
  use the hidden window, the tests and reading. The settled measurements wait for the quiet window the orchestrator
  arranges: give that task `blocked_by` that text and go on with the rest.
- Never stop another program to make the PC quieter.

## How the owner will check it
1. Start the sample in a window and let it run for a minute: it moves evenly.
2. Read the late frames in the report it prints when it closes: there are few or none, and each says why.
