# Questions for the owner

No question is open. The technical items this goal leaves open were decided while planning, with the evidence
in progress.md, and are listed below as assumptions. Later sessions add their own as they decide them.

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
