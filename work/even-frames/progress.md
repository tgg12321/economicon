# Progress

## 2026-12-26 — Planned 7 tasks

Planned from `goal.md` (approved), design section 9, the T10 record in
`work/m4-control-screenshots/progress.md:1571-1700`, and the frame path itself:
`src/Economicon.Render/Renderer.cs:144-190` (BeginFrame), `src/Economicon.Render/Renderer.Frames.cs:104-130`
(the wait that frees a slot in flight), `src/Economicon.Render/WindowTarget.cs:113-131` (Present),
`src/Economicon.Host/GameHost.Frames.cs` (the host frame and how a hitch is judged),
`src/Economicon.Host/CapturedHitches.cs`, `src/Economicon.Host/HostFrameReport.cs`.

**What the code already gives the goal.** The host already captures over-budget frames with their profiler
zones (`CapturedHitches`), already takes the wait for a frame in flight out of what it judges
(`FrameReport.WaitedForAFrameInFlight`), and the sample's development build already arms that capture at
13.9 ms (`samples/SampleScene.Run/WatchedFrames.cs`). So the goal is not a new capture: it is a cause beside
the zones, the engine's own causes removed, and the opening of a window made quiet.

**The one thing already visible in the code, which T1 starts from.** The window's next image is waited for in
`WindowTarget.Present`, which runs inside `Renderer.EndFrame`, and that wait is in the host's `frame:submit`
zone. `CapturedHitches.FrameClosed` subtracts only `WaitedForAFrameInFlight`, so a frame that blocked on the
display reads today as slow engine work. Nothing can be put down to a cause until that wait is timed on its
own, which is why T1 comes first and everything else depends on it.

**Why 7 tasks, not 6 to 8 with a spike.** The risk the goal names is not whether a mechanism can be built but
what the misses actually are, and that can only be answered once a frame's numbers separate the display from
the engine. T1 to T4 build the instrument (one wait timed apart, one judgement, the report and its JSON, the
view named); T5 and T6 are the two fixes the goal asks for; T7 is the settled measurement on the quiet PC.
No task is only a test or only a doc: the allocation test and the `docs/` page sit in the tasks whose
behaviour they prove.

**T7 is blocked from the start**, with the text `goal.md` asks for under *How to work here*: the settled runs
need a visible window on a quiet PC that the orchestrator arranges. Every other task runs against the hidden
window, the tests and short runs taken when the PC has had no input for 10 minutes, so the goal is not
waiting on it.

**Two choices left to the task that makes them, not decided here.** How the frame thread's processor time is
read (no project in `src/` uses `DllImport` or `LibraryImport` today, so a platform call is a real decision
with a real alternative) and whether the one-off opening work is built up front or spread out. Each is the
first acceptance criterion of its task, with the decision record the workflow doc asks for.

**Follow-up noticed while planning, not a task.** `GameHost.CaptureHitchesOver` requires a profiler, so a
shipped build with zones compiled out can still count hitches but captures no zones; the goal's cause does
not need zones, so the cause will be available in a shipped build while the zones are not. T3 records that in
`docs/`.
