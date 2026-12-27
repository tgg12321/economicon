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

**All re-recorded on 2026-12-27 (the owner approved replacing the whole set).** Each 16-processor row for this
PC is five quiet runs of the Release `econ.exe`, one econ per scenario, with nothing else working on the PC. No
budget changed. Of the 97 rows that had an earlier number, 46 read more than a tenth faster and one slower:
`engine:schedule-load`, 11.5 us to 13.5 us, which has timed each system since its old row was recorded and is far
inside its budget. Eleven scenes got their first row. The scenes that draw tables were measured after a fix this
work found: `presentation:widgets-load` had gone from 670 us to 790 us when a table began cutting every column's
text at the column's edge, and now cuts only a column holding a value too wide for it.

Not from that day:

- `presentation-acceptance:testmod-floor-frame` and the three `testmod:` rows, which `econ bench <suite>` does not
  reach, keep their older numbers;
- `presentation:devtools-console` is from the round before the table fix. In the round after it, its times read the
  same (185 us), but three of five runs allocated 19,088 bytes where its budget is zero, so they recorded nothing:
  three letters of the table were first drawn after the setup. The setup now draws every character, and five
  quiet runs since allocated nothing;
- `presentation:moment-report` was recorded later the same day, by five quiet runs in a visible window, once its
  first press was inside its budget (`work/moment-report-frame/`).
