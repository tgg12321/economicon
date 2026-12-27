# Stored speed baselines

`baselines.jsonl` holds one line per scenario and machine: the last recorded times `econ bench <suite>` reports
against. Budgets live in the scenarios' code, not here; a time over its baseline is a report, not a failure.

**How a 16-processor row for this PC is measured**, so two numbers can be compared:

- the Release `econ.exe`, never `dotnet econ.dll`. The two differ on the same code: 2.0 ms against 1.75 ms on
  `engine:core-load`, and 10-15 % on most tick loads;
- the whole suite, without `--only`. A row reads differently on its own: `engine:jobs-load-8-threads` takes
  0.44 ms alone and 0.85 ms late in the full suite, on the same build. Every row below was recorded this way,
  in one process holding the whole suite; a suite run now starts one econ per scenario instead (see *Which
  process a row was measured in*);
- on processors 16-31 through `scripts/agent-job.ps1`, on an otherwise idle PC. Check that the run agrees:
  it prints `processors this run may use` and the count of logical processors it stores a row under. A
  session's agent job may carry the priority limit without the affinity one, and a child does not inherit a
  plain affinity mask, so a measurement that wants these 16 puts its shell in a job of its own that limits
  them; a run on all 32 is a different machine and reads no row here (2026-12-26).

`econ bench <suite> --against <commit>` stays the way to judge a slowdown. It runs both builds the same way.

**Which process a row was measured in.** `econ bench <suite>` starts one econ per scenario, so nothing an
earlier scenario left in the runtime is in a later one's numbers. A scenario measured in a process of its own
is stored and looked up under its name and machine alone, which is what every row here is, so the rows keep
their meaning. A run that measures the whole suite in one process - a build that cannot start a child of
itself, scenarios handed in by code, a comparison of two builds - stores its rows under
`measured under beside the rest of its suite` instead, so a number that carries the rest of the suite is never
read against one that does not. Each scenario of a report says which of the two it was: `measured in a process
of its own` in the text report, `measuredIn` in `--json`.

**Read on 2026-12-26, nothing re-recorded.** A quiet run of the engine suite with one econ per scenario
passed 52 of its 53 rows against the baselines below; the 53rd was a defect, since fixed. Thirty-two of the
53 read more than a tenth away from the row stored for them, thirty of them faster -
`engine:content-load` at half its row, `engine:defs-lookup` at half, the core-load family at about three
quarters - which is engine work merged to `main` in December rather than anything about how they are now
measured. Whether to record them again is parked for the owner
(`work/speed-test-isolation/questions.md`, Q4). The same suite measured in one process matches none of
these rows at all, by design: it is stored under a shape of its own.

**Re-recorded 2026-12-22 (the owner approved these rows only).** `autosave-load`, `core-load-in-session`,
`core-load-run-report`, `sweep-load`, `sweep-load-solo`, `jobs-load-1-thread`, `peers-load` and
`core-load-4-worlds` had been recorded through `dotnet econ.dll`. Each now holds the middle of three full-suite
`econ.exe` runs. No budget changed.

**Known to differ for the second reason, and left as they were:** `jobs-load-8-threads`, `snapshot-query`,
`core-load-served` and `save-remap` read 1.35 to 1.95 times their stored medians in today's full suite. Timed in
the same small group of rows, the current build agrees within about 5 % with an older one (1fe6eda9 for the first,
7a9caa2d for the rest), so the code did not slow down.
`table-load` and `live-query` are a few microseconds and vary by more than half between runs.

**One possible small change:** `schedule-load` alone takes 13.4 us, against 11.0 us in the short suite of the commit
that recorded it (9610077e). It is far inside its budget.
