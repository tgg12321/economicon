# Questions for the owner

No question is open. Q1 was parked by the final review and is answered below as **A5**, under the owner's
standing rule that a late trade-off is decided and logged rather than left waiting; the owner may reverse it.
The other technical items this goal leaves open were decided while planning, with the evidence in progress.md,
and are listed below as assumptions.

## A1 (T2, 2026-12-19): The reload speed limit is the one you set on 2026-12-18, not the one in this goal

**Question:** This goal's *Performance* table asks for no tick over 13.9 ms while content reloads under load,
but on 2026-12-18 the owner answered m3-hot-reload's Q1 by giving `engine:reload-under-load` its own maximum of
roughly 100 ms and a baseline line to match. Which figure does acceptance hold the scenario to?
**Options:** Hold it to the 13.9 ms in this goal's table, which would fail a scenario the owner has already
seen, measured and ruled on, and would make acceptance red for a known accepted hitch; or hold it to the
~100 ms maximum the owner set, and say in the record that it supersedes the table's figure.
**Chosen:** The ~100 ms maximum from the owner's 2026-12-18 answer. It is the later and more specific
decision, made with ten Release passes of evidence in front of him, and the goal's table was written before he
answered. Every other scenario keeps the 13.9 ms tick limit. T2 records the supersession beside the
measurement so nobody reads the table and thinks the budget was quietly loosened.
**To change it later:** One line in `benchmarks/baselines.jsonl` and one budget figure; the measurement itself
does not change. Reverting would make the scenario red again until the loader allocates less.

## A2 (T1, 2026-12-19): What proves each part of this milestone is written down and checked automatically

**Question:** Where does the consolidated record live that maps every epic *Done when* item to the test, CI job
or script that proves it, and how is it kept from going stale?
**Options:** A section inside summary.md, which the owner reads but nothing can check and which only exists at
the end; a generated report from a CLI verb, which would need a new command and a content model for evidence
that is mostly prose; or `work/m3-acceptance/acceptance.md`, one row per item, with a test in
`tests/Economicon.Quality.Tests` that reads the rows and fails when a named test class, CI job or script is
gone.
**Chosen:** `work/m3-acceptance/acceptance.md` with the Quality test. It is the cheapest thing that cannot
rot silently: the record is prose the owner can read, and the names inside it are checked by the gate, so a
later goal that deletes a named proof turns the check red instead of leaving a false claim behind.
`FullSizeAcceptanceVerdictTests` is the precedent for a Quality test that judges a file outside src.
**To change it later:** The rows are plain text; moving them into a summary section or a generated report is a
copy and a test rewrite, and nothing outside the Quality test reads them.

## A3 (T8, 2026-12-19): The game's check is recorded against the engine version it really built, not the usual one

**Question:** The last epic item needs the game's CI to have passed against the engine's `main`. How does the
record identify which engine revision that run tested?
**Options:** Record the game repository's `engine-version.txt` at the time of the run, which is the pinned
version its ordinary PR runs use and is exactly not what a run against `main` builds; or read the engine
commit out of the scheduled run itself, from the step that checks the engine out, and record the run id beside
it.
**Chosen:** Read it from the run. The nightly run exists precisely because the pin can lag `main`, so quoting
the pin would prove the opposite of what the item asks. The scheduled `check` runs on the game's `main`
(for example 50484991570 on 2026-12-19) are the runs to read.
**To change it later:** Nothing in either repository changes; it is which number the record copies. If the
game's workflow stops printing the engine commit, the record would fall back to the engine commit that was
`main` at the run's timestamp, which is weaker evidence.

## A4 (T7, 2026-12-19): This part itself is counted among the twelve, on the rule that no file may name the stand-in add-on
**Question:** The milestone's add-on item lists eleven parts, but this task is to account for twelve. What is
the twelfth row, and what is it accepted on?
**Options:** (a) Eleven rows only, and say in the prose that the twelfth part has no add-on bullet of its own.
(b) Twelve rows, the twelfth standing for this goal's own *Moddability* requirement - that no engine file, no
test helper and no base-pack file names either sample add-on - accepted on the tests that prove it.
**Chosen:** (b). The requirement is real, it is this goal's, and it is the one add-on requirement no other row
covers; leaving it out would be the only *Moddability* line of the goal with no row. The look-inside table
keeps eleven rows: this part prescribes no command of its own, which the prose says.
**To change it later:** Delete the last row of the add-on table and drop `m3-acceptance` from the children the
test expects; nothing else reads it.

## Q1 (T9, 2026-12-19): A drawing check goes red on your PC when the machine is busy

**Decision:** Should the drawing check read its quietest frame, or should it ask for a smaller gap?
**Why it matters:** It is the check proving a frame's time is really measured on the graphics card and not
guessed from the processor. When other work crowds your PC it reads the processor's share too high, and the
whole run goes red with nothing wrong.
**Choices:**
- **Read the quietest of several frames** (recommended): the check still demands the same gap, and other work
  running on your PC stops turning the run red.
- **Ask for a smaller gap**: a one-line change, but the check would then accept a frame barely slower than the
  processor's own share, which is close to what it exists to rule out.
- **Leave it and rerun when it goes red**: nothing changes, and every red run needs someone to tell noise from
  a real fault before it can be trusted.
**Recommendation:** You game on this PC while the work runs, so a check that only holds on an idle machine is
the wrong check. Reading the quietest frame keeps exactly what it proves and drops the noise.

**Question:** `EndFrame_OfAFrameWhoseGpuWorkIsHeavy_ReportsAFrameTimeFarAboveItsCpuTime`
(`tests/Economicon.Render.Tests/FrameReportTests.cs:275`) asserts `FrameTime > 8 * CpuTimeToSubmit` for one
overdrawn frame. May that measurement be taken as the best of several frames, or should the factor of 8 move,
or should neither change?
**Context:** The frame time is not what drifts. Three failures are on record, all on the owner's 9950X3D with
the session inside the agent job: `2.1543` against `2.612` (this goal, T1), `2.1694` against `2.3888` (the
adversary's first full gate) and the earlier note the orchestrator carries. Dividing the expected value back
out gives `CpuTimeToSubmit` of 0.327 ms and 0.299 ms against the 0.14 ms that `work/m4-render-core`, T5
measured when the factor was chosen; the frame itself stayed at 2.15-2.17 ms against 2.56 ms. So the graphics
card's part is intact and the processor's part doubled under contention, which is exactly what the workflow
doc's "never assume a quiet machine" warns about. Re-running the test alone passes every time (nine in 301 ms
in T1; three of three in Release for the adversary).
**Options:**
- *Take the best of several overdrawn frames* (recommended): draw the overdrawn frame, say, five times and
  assert the factor on the sample with the smallest `CpuTimeToSubmit`. The assertion and its constant are
  untouched, and the minimum is the standard estimator for a time inflated by contention. Costs four more
  overdrawn frames in a `[Category("Slow")]` test. Reversible: delete the loop.
- *Lower the factor from 8*: the measured frame clears 2.1694 / 0.2986 = 7.3 even on the worst recorded run, so
  5 would be green on all three failures. But the constant carries the reasoning that a frame time taken from
  the submit or the CPU clock alone could not be 8 times the CPU's own part, and the owner's rule is that a
  loosened check is his decision, not an agent's.
- *Change nothing*: the test is correct about an idle machine and this goal's acceptance verdict carries the
  flake as a stated exception. A red gate then always needs a human to read which test failed.
**Blocks:** nothing. T9 fixes the separate overflow and qualifies the record either way; the answer only
decides whether the gate stops flaking on this PC.

**Answer:** Take the best of several overdrawn frames (the recommendation); keep the factor of 8. Decided by the orchestrator under the owner's standing rule (2026-12-19) and logged as an Owner review assumption; the owner may revisit it.

## A5 (T9, 2026-12-19): Owner review: the drawing check now reads its quietest frame, and the factor stays at 8
**Question:** Q1 above, answered under the owner's standing rule that a trade-off decided late is taken, not
parked: may the heavy-frame measurement be taken as the best of several overdrawn frames instead of one?
**Options:** The three in Q1: best of several frames, a lower factor, or no change. The evidence is Q1's
*Context*: across three recorded failures the frame itself held at 2.15-2.17 ms while `CpuTimeToSubmit` read
0.299 and 0.327 ms against the 0.14 ms the factor was chosen on, so contention moved the processor's part and
not the graphics card's, and the test passed every time it was re-run alone.
**Chosen:** Best of several frames. `FrameReportTests` now draws the overdrawn frame once as a warm-up and
five more times, and asserts the factor on the reading with the smallest `CpuTimeToSubmit`; the minimum is the
standard estimator for a time inflated by other work. The factor of 8 and the assertion are untouched, so
nothing about the check was loosened. Measured in Release on the owner's PC: 0.024 ms quietest of five idle
(frame 1.804 ms, factor 75) and 0.025 ms quietest of five under 24 competing spinners (frame 1.803 ms, factor
72), where single readings in the same runs reached 0.168 ms. Every reading is written to the test output, so
a future failure shows the whole sample.
**To change it later:** Delete `TheQuietestOverdrawnFrame` and read `EndFrame` once again, or change
`OverdrawnReadings`; the constant the test asserts does not move either way.
