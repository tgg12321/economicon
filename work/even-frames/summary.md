# Smooth drawing in a window

## For the owner
**What changed for you:**
- The window keeps pace with your screen: no picture shown twice
- A picture that comes late now says what got in the way
- The last open limit on saved pictures is measured and closed

**Before you merge:**
- Your screen is set to 85 pictures a second; measuring needed 144, and it was put back
- Two choices are marked for your review in the questions list; either can be reversed

## Details

**What was built.** A frame now times the wait for the window's next image apart from its own work, reads the
runtime's collection pause and how much processor time its thread was actually given, and turns those numbers
into exactly one cause for a late frame: the engine's own work, waiting for the screen, a collection by the
runtime, the thread not being given a processor, or not explained. The judgement is a pure function of the
frame's own numbers, tested across its whole table with no clock. The host's frame report and its JSON carry
the latest late frame's cause, a count per cause over the run, and the view that took the longest of the
frame's drawing, named by that view's own `pack:name` id - the same way the profiler names a mod's system, so
a mod's slow view is named as that view. The host also opens a profiler zone per view, compiled out of a
shipped build. Everything is 0 bytes allocated a frame, with allocation tests in the fast tier.

On the engine's side: the renderer's own one-off picture is now carried to the GPU as the renderer is made,
which removed three hand-rolled warm-up waits and made the window's first picture a whole one; the order the
frame waits, draws and hands over in is pinned by a test against the calls a fake target records; and the
first picture reports how many sprites it drew as well as how many it skipped, with the docs saying what that
count does and does not claim.

**How to see it working.**
- `dotnet run --project samples/SampleScene.Run -- --window` (Release), let it run a minute, read the late
  frames in the report it prints when it closes.
- `dotnet run --project src/Economicon.Cli -- call host:frame --run <folder>` against a live run: the JSON
  carries `whereTheFrameWent`, `slowestView`, `firstPicture` and `lateFrames`.
- `docs/formats/late-frames.md` says which field is which and what each cause does not claim.
- `dotnet run --project src/Economicon.Cli -- bench presentation` for the frame budget and the byte count.

**The measurement.** 25 Release runs of the sample's visible window at 2560x1440 on this PC, Direct3D 12,
two quiet windows granted by the orchestrator. Over **316,131 settled frames** (nothing asked of the run), on
both builds and at both refresh rates, **not one frame went over 14.5 ms** and the longest interval between
two finished pictures was 7.25 to 7.81 ms at 144 Hz - no skipped refresh at all. At opening, on the build a
game ships, 9 late frames in 7,569 split 44 % waiting for the screen and 56 % the thread not being given a
processor, **none of them the engine's**; on a development build, 13 more are frame 1 of the run, which is the
runtime compiling the frame path. A collection by the runtime caused 0 late frames in any run, and nothing at
all read as "not explained". The documented run of `m4-control-screenshots` T10 was repeated 10 times on the
same build: every run 19 requests answered, exit 0, the same picture bytes as the committed references. That
closes its T10.

**The final review.** Adversary round 1: **SHIP, no findings.** It reviewed commit `292f5956` from its own
worktree, re-ran the gate and the Release slow tier of everything the goal touched, planted four mutations on
the goal's own fixes (all four caught by tests that went red and green again), ran 64 views at once for 0
bytes, and read every new field off a live 17,081-frame run through the control API with no window. No
disagreements: nothing it raised was rejected. Its non-blocking notes are the follow-ups below, except one
fixed in that session: the docs illustrated the slowest view with a view id that exists nowhere in the repo.

**Assumptions made (the `A` entries in questions.md), any of which you can reverse.**
- **A1 (owner review): a late frame says why on Windows and nowhere else.** How much processor time the frame
  thread was given is read by calling Windows directly - the first such call in the engine; Mac and Linux say
  "not explained" rather than guessing, so they never blame the engine for the operating system.
- **A2: the window was measured at 144 Hz, the screen's mode set for the run and put back.** Your screen was
  on 85 Hz, which the whole budget does not describe; six settled runs at 144 Hz and three at 85 Hz were
  taken, and the mode was set back to 85 Hz. Waking the display also reset the PC's own idle timer.
- **A3: the renderer's own picture is carried to the GPU as the renderer is made, not spread over later
  frames.** The frame path is untouched, the first picture is whole, three hand-rolled waits are gone.
- **A4: what is left of the window's opening is the runtime compiling the frame path.** Nothing was built to
  warm that up: it exists only in a development build, and the build a game ships measured clean over six runs.
- **A5 (owner review): the first picture reports what it held and promises no count is zero.** The scene's own
  art can still be in flight when the first picture is drawn, so the test asserts what the engine actually
  promises; the picture now also reports how many sprites it drew, and the docs say so.

**Decision records in progress.md, one line each.**
- *Where a frame waits for the window's next image, and how that wait is timed* (T1): the blocking acquire
  stays where it is, timed around the call with two counter reads, over acquiring at the frame's start (which
  would stop the CPU work overlapping the display's wait) or a non-blocking acquire paced by frames in flight.
- *How a collection and a thread left off a processor are told apart* (T2): `GC.GetTotalPauseDuration()`
  stepped per frame (1.5 ns a call, 0 bytes) over `GetGCMemoryInfo().PauseDurations`; the thread's processor
  time by platform call over inferring it from what is left over, which cannot separate the two causes at all.
- *Arming the counting rather than always on* (T3): a game arms it, as it already arms the hitch capture, and
  separately from that capture, because the two cannot share one budget or one switch.
- *Kebab-case cause names in the JSON* (T3): the convention `ContentError.NameOf` already uses, written from a
  switch because a presentation assembly holds no static field of its own.
- *The view's timing has a time source of its own, `GameHost.ViewClock`* (T4), internal and set at
  construction, so a slow view is nameable without a wall clock; the view's zone is named by the bare id, with
  no prefix, exactly as a module's system is named.
- *The order the frame waits, draws and hands over in was pinned rather than changed* (T5): the measurements
  show it is already right, so a test against a fake target guards it instead of a rewrite.
- *Where the host pass gets its first finished frame* (T8): the pass fills its queue at start, bounded by the
  10 s guard already there and outside both the measured window and the byte count, over moving the invariant
  into one test; nothing went back onto the frame path.

**The three notes `check.ps1` lists, with their reasons.**
- *A test renamed:* `FrameClosed_WithAFrameThatBlockedOnAFrameInFlight_JudgesItsOwnWorkAlone` became
  `...BlockedOnTheGpuOrTheDisplay...` and grew from 3 cases to 5; the review read both sides of the diff and
  nothing was dropped.
- *`src/Economicon.Render/PublicAPI.Unshipped.txt` changed:* the frame's new window-image wait is public, so a
  game and an agent can read it.
- *`src/Economicon.Host/PublicAPI.Unshipped.txt` changed:* the late-frame cause, the per-cause counts, the
  slowest view and `FirstPicture.SpritesDrawn` are public, which is how a game and an agent read them.
No budget was loosened, no baseline recorded again, no test skipped or ignored; `benchmarks/baselines.jsonl`
is untouched.

**Questions still parked for you.** None.

**Follow-ups, not tasks.**
- The sample's window shows nothing of the game in its first picture on a quiet PC, and shows it with the
  figures missing on a busy one. Both are allowed and neither is the engine's fault, but the sample is the
  pattern a game copies and has no loading screen of its own.
- The renderer still burns a whole processor core waiting for the GPU (`Renderer.Watch` spins).
- The renderer's constructor has no failure path; `IdleGame.Run` arms no late-frame counting.
- `HeaviestWorldLoad` lost T6's warm-up and did not get T8's fix, so a reader given one tick of it would see no
  completed frame; nothing reads it that way today.
- A frame never waits for an upload is still only true by construction, not by a test (design section 4.2).
- The host suite never sees a non-zero window-image wait reach the frame's report (every host test draws
  offscreen); the renderer's own slow test covers the reading.
- Arming the late-frame counting twice silently freezes the first reader's object; nothing in the repo does.
- The per-cause counts are indexed by the enum's own values, so a new cause must be appended, not inserted.
- A fourth hand-rolled texel warm-up survives in the test mod's floor benchmark, made redundant by T6.
- A window Windows is not showing still reads as "waiting for the screen".
- On a 60 Hz screen the sample's fixed 14.5 ms budget makes every frame read as late under "waiting for the
  screen"; a player-facing frame-rate setting is out of this goal's scope.

**The checks.** `pwsh -NoProfile -File scripts/check.ps1`: **GREEN in 174.9s** at T9 (28 of 40 test projects)
and **GREEN in 178.4s** in the adversary's own worktree at the reviewed commit; `check.ps1 -Full`:
**GREEN in 1,280.6s** (Release, every test, the slow tier included), the run the goal's window work requires.
