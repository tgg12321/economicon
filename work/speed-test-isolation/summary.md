# Fairer speed tests

## For the owner
**What changed for you:**
- A speed test now reads the same alone or in the full set
- One crashed speed test no longer hides the others
- No limit and no stored number was changed

**Before you merge:**
- The full set now takes about a sixth longer: 53 fresh starts instead of one
- On a quiet PC the unfairness this fixes barely shows; it shows when the PC is busy
- Most stored numbers no longer fit and need measuring again, as you decided, after this

## Details

### What was built

`econ bench <suite>` now measures every scenario in a child `econ` of its own, one at a time and never two at
once, and puts the children's reports back together in the suite's order. A child is started the same way the
parent itself was started (`econ.exe` against `dotnet econ.dll`), so its numbers are comparable with the rows
this PC has stored. Every option of the run reaches each child (`--baselines` as the absolute path the parent
resolved, `--pictures`, `--hitch-over`, `--nightly`, `--frames-in-flight`, `--trace-fences`, `--record`), and a
limit that names another scenario is handed what that scenario measured earlier in the same pass, so a ratio or
an added cost reads the same across two processes as within one.

A child that crashes, exits with anything but 0 or 1, prints no report or prints a report for the wrong
scenario is one failed scenario: its name and both its streams are in the report and in the text, the scenarios
after it still run, and the run exits with the code that says a scenario failed. A child that sticks is stopped
at a time limit read off that one scenario, with everything it started, through a Windows job object that also
guarantees a stopped parent leaves no child of its own behind. Nothing econ did not start is ever stopped.

Three cases still measure in the process they were started in, and each row of the report and the JSON says
which way it was measured: a run that selects exactly one scenario, a scenario handed in by code that has no
program of its own to start, and a build with no `econ.dll` beside it. Only a run *asked* to share one process
(`ECONOMICON_BENCH_IN_ONE_PROCESS`, which is how a two-build comparison measures both sides alike) is stored
and looked up under an identity of its own; every other pass keeps the plain identity the 82 committed rows are
stored under, so no committed row was rewritten by this goal.

To see it working:

```
pwsh -NoProfile -File scripts/check.ps1
dotnet run -c Release --project src/Economicon.Cli -- bench engine-render --json
dotnet run -c Release --project src/Economicon.Cli -- bench presentation --only presentation:text-load-refill
```

Each row's `measuredIn` says `a process of its own` or `one process with the rest of its suite`. Measure on the
16-processor BelowNormal agent job (`scripts/agent-job.ps1`) or every row reports its baseline missing: a row's
identity carries the machine's logical-processor count and the stored rows carry 16.

### The final review

**Adversary round 2: SHIP**, with no findings. Round 1 returned FIX FIRST with three findings, all three real
and all three reached by the goal's own use, so all three became tasks (T10, T11, T12) and all three passed.
Round 2 reverted each fix in its own throwaway worktree and showed a test go red with it:

- The refilling text scene that drew nothing: the old atlas gate fails the probe 3 of 3; five fresh runs of the
  scene alone drew about 3.1 million glyphs each, where round 1 saw none in four of six.
- The handed-in suite that could not find its committed rows: the old predicate fails 9 fast tests, including
  `--record`'s early refusal, the test round 1 said that line was missing; dropping the clause no longer
  compiles, so round 1's surviving mutation is dead both ways.
- The four suites never read against their baselines: no baseline file changed, 30 of 31 stored rows of those
  four suites were compared, and the 23 rows Q4 lists are exactly the rows more than a tenth off.

No disagreements were recorded with either round: every finding of round 1 was accepted.

### Assumptions (reverse any of them)

- **A2 (T3):** should `--against` isolate too? Chosen: both builds measure the whole suite in one process,
  asked for in the environment, so a base build from before this change is measured the same way as this one
  and a comparison's ratios carry no 10-to-15 % difference of measuring shape.
- **A3 (T4):** how does a stored row say which way it was measured? Chosen: the plain identity for a pass
  measured alone (which is what all 82 committed rows are), a mark only for a pass that shared a process, so
  no row had to be re-recorded. Amended by T11: the mark now follows the *ask* to share a process, not the
  mere absence of a child, because a pass that could never have been isolated measures what an isolated one
  measures and its rows belong with the rest of this machine's history.

### Decisions recorded in progress.md

- **How a child is started (T1):** the same launch econ itself was started with, over one fixed
  `dotnet econ.dll`, because the two measure 10 to 15 % apart and every stored row of this PC was recorded
  through the launcher.
- **A limit that names another scenario (T5):** hand the child what that scenario measured earlier in the
  pass, over measuring the pair in one child; it is the only option that keeps both halves of a ratio isolated
  and keeps one place that judges a limit.
- **Tying a child to its parent (T7):** a Windows job object, over the child watching its parent; the PC is
  Windows and the job covers more of it. Off Windows nothing ties them yet (follow-up).
- **Which scenarios to A/B (T8):** the four `benchmarks/README.md` names as reading differently, measured six
  rounds three ways on a quiet PC.
- **What the refilling atlas must hold first (T10):** one glyph on the GPU, over waiting for a fuller page; its
  128-pixel page holds about half the glyphs the screen asks for, so there is no full state to wait for.
- **What marks a crowded row (T11):** the ask to share a process, over "could a child have been started".

### Measured on the owner's PC

Six rounds of four scenarios, each alone, in one process and a child each, on a PC at 1 to 8 %: the three
quiet rounds read within noise of each other all three ways, and the readings that looked like an ordering
effect track what else was running, appearing either way. A whole 53-scenario suite takes 93.4 s in one process
against 108.6 s a child each on the quietest round, so the isolation costs about 16 % of wall time, which is
the 53 process starts.

The four suites Q4 had not read were then read against their stored rows on the 16-processor BelowNormal job:
`engine-render` 2 of 2 rows, `idle` 1 of 1, `presentation` 19 of 19 stored and `presentation-acceptance` 8 of
9 compared, and every row more than a tenth off is in Q4 with both numbers. `benchmarks/baselines.jsonl` is
unchanged against `main`.

### Notes for review

The fast gate is green on this branch with **no "Notes for review" entries at all**, and the adversary's own
gate in a throwaway worktree found none either. Nothing in the diff touches a process file, a golden file or a
declared public API file. Two settings-level changes were made and are listed here for the record:

- `benchmarks/README.md` now says how a row is measured and what a row of the old way means; the follow-up 38
  line in `docs/status/follow-ups.md` says what this goal settled and what is left.
- Baseline setups in 15 test files moved from the crowded-row mark to the plain identity, because that is what
  the pass they set up is now judged against (T11). No test was removed, skipped or loosened; the round-2 diff
  adds 6 tests and no `Ignore` or `Explicit`.

### Still parked

Nothing. Q1 (may the check accept a goal statement written in two steps?) and Q4 (shall the stored numbers be
measured again?) are both answered: Q4's answer is to measure them all again on a quiet PC after this merges,
as a change of its own.

### Follow-ups (not tasks)

- Whether the sixth of wall time the isolation costs is worth keeping, now that the effect it protects against
  is unproven on a quiet PC (follow-up 38).
- Off Windows nothing ties a child to its parent; a child watching its parent would cover a Linux runner.
- `ECONOMICON_BENCH_IN_ONE_PROCESS` switches the whole feature off for any run under a shell that exports it,
  and is documented only in code comments and `benchmarks/README.md`.
- An `econ.exe` copied to another name beside `econ.dll` is read as a `dotnet` launch, so its children would
  fail to start. Nothing in the repo reaches it.
- `econ bench` prints a baseline difference that fails a row twice, once in each list. Cosmetic, pre-existing.
- `econ bench presentation-acceptance --only <scene>` is refused outright, so there is no way to read one
  acceptance row without paying for all eight. Correct for an acceptance; it makes a single row a ten-minute
  run.
- The acceptance now builds the heaviest world and a GPU device once per scene, eight of each instead of one:
  17 s to 45 s here on the nightly window. Each child also carries a per-scenario time limit a plain
  `econ bench` never had (~141 s per scene for the nightly acceptance), untested on a software-rasterizing
  runner.
- `ChildProcess` does not set `StandardOutputEncoding`, so a child's report round-trips only because both ends
  use the same code page.
- In the one-process acceptance, `text-load-refill` allocated 912 MB and `frame-load` 432 MB over their passes
  without failing the run. Pre-existing, worth a look when the acceptance is next measured.
- Splitting "which scenes can be childed" per scene rather than per suite would give a caller-handed scene
  isolation for the engine's scenes beside it.
- `presentation-acceptance:testmod-floor-frame` and the `testmod:*` rows are reachable only through code that
  hands scenarios in, so their identity is guarded by tests rather than by any command line in this repo.
- **Not this branch's:** `Profile_PatchedLoad_StaysWithinTheMeasuredLiveMemoryCeiling` fails here at
  46,971,720 bytes against a 33,400,000 ceiling, and fails on `main` at the same byte count; nothing in this
  goal touches content loading. Two dev-tools plot tests sit on the 3 s fast limit when the whole fast suite
  runs beside them and pass on their own; this branch changes nothing under `src/Economicon.DevTools`.

### The check

`pwsh -NoProfile -File scripts/check.ps1` on `86d7289e`: **GREEN in 71.0s** (build 53.0s, fast tests 9.7s,
guard scan 8.2s), with no "Notes for review" entries.

The goal changed a presentation bench, so the full check ran locally too (workflow doc, *Review once per
goal*): `pwsh -NoProfile -File scripts/check.ps1 -Full` **GREEN in 1,625.3s** (build 329.4s, all tests
1,290.1s, guard scan 5.7s), with no "Notes for review" entries. An earlier attempt at the full check went RED
with about sixteen failures, every one of them the same `dotnet build ... was stopped after 00:06:00` in a
test's setup: three other agent lanes were running Release test suites on this PC at the time and that run's
own build took 604 s against 329 s on the clean re-run. No failure was in a drawing test, and the adversary's
independent Release slow tiers passed whole at the same commit (583 of 583 and 263 of 263).
