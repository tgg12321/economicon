# A frame hands pictures and meshes over without ever waiting

- **Status:** approved
- **Size:** feature
- **Created:** 2026-12-26, drafted by the orchestrator under the owner's standing instruction to work through the
  remaining items on its recommendation; the owner reviews decisions after the fact
- **Parent:** m4-frame-bench
- **Repo:** economicon

## For the owner
**Name:** No waiting for pictures
**Summary:** Very rarely, a frame has to wait a moment for the part of the engine that loads pictures. This removes that wait completely.
**You'll get:**
- Frames that never wait for a picture or shape to load
- One less test that fails by chance

## Why
CI run 51996645728 (Windows) failed on
`FrameLoad_OverItsMeasuredWindow_LoadsItsArtReadsAFontAndRefillsTheAtlasWithoutWaiting`: `timesAFrameWaitedForALoad`
was 1. A texture asked for during a frame takes the lock of `TextureUploads` (`TakeTheGateForAFrame`), which the upload
thread holds for its index work. That is short, but a thread put aside while holding it makes the frame wait as long as
it is aside. `Add(MeshVersion)` takes the same lock and is not counted at all.

## Done when
- [ ] The frame thread hands a texture or a mesh to the upload thread without taking a lock the upload thread, or any
  other thread, can hold. A test holds that lock across a whole frame that creates a texture, writes one and changes a
  mesh, and the frame finishes while it is still held; it fails on today's code.
- [ ] What is handed over is staged in the order it was asked for within each kind, nothing is lost or staged twice, and
  a renderer disposed with work still waiting ends cleanly. Tests cover each, with other threads asking at the same time.
- [ ] No allocation per frame, and none on the upload thread beyond today's.
- [ ] `timesAFrameWaitedForALoad` stays a true measurement: it counts every lock a frame can still wait on in this
  handoff. If none is left, say so in questions.md headed "Owner review:" with what replaces the check, and do not leave
  a count that can only be zero.
- [ ] The failing test passes 50 times in a row while the PC is kept busy.
- [ ] `scripts/check.ps1 -Full` and CI are green; no budget or limit is loosened.

## Scope
**In:** the handoff from the frame thread to the upload thread, its count and its tests.
**Out:** the renderer's frame watcher (a separate follow-up), the staging blocks, the per-frame upload limit.

## How to work here
Up to four agents share the PC. No timing or baseline is needed. Stop only processes you started. Verify a recursive
delete's absolute target and list its contents first; never a bare glob, an empty variable, or after a `cd`.

## Agents decide / owner decides
**Agents decide:** the structure used (for example a lock-free list the upload thread drains), recorded in progress.md.
**Owner decides:** loosening a budget, weakening a check, a process file.
