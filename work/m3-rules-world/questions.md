# Questions for the owner

## A1 (T8, 2026-12-17): The same-on-every-machine check rides the one that already runs

**Question:** How does CI prove the data mod's rules give the same result on Windows, Linux and macOS?
**Options:** (a) Add a section to the engine hash trail (`EngineTrail.Sections()`), which the `check` matrix
already produces on windows-x64, linux-x64 and macos-arm64 and the NativeAOT job produces a fourth time;
`.github/compare-trails.ps1 -Expected 4 -Reference "trail-linux-x64.txt"` then compares them with no workflow
change. `EngineTrail.cs` says in its own doc comment that the trail's name is the only input, "so a later goal
adds a section here and changes nothing in CI". (b) Add a scenario to the content fingerprint trail
(`ContentTrail.Sections()`), which CI compares the same way, but which writes fingerprints rather than world
hashes after ticking - it would prove the pack set, not the rules' results. (c) A new CI job that runs the
scenario on the three systems and uploads its hash: another workflow step to keep green, for what (a) already
gives.
**Chosen:** (a), with one section holding two lines, the base pack alone and the base pack with the data mod
over it, so the same section also proves that adding the mod changes the trail. The trail step has a 60-second
budget in CI, so T8 records the section's own cost.
**To change it later:** Moving the proof to its own job means a workflow edit and a second artifact to
compare; the section itself and its test would be reused as the body of that job.

## A2 (T6, 2026-12-17): Run-time rule failures go in the report a run already writes

**Question:** Which existing report carries bounded run-time rule failures, rather than a new command?
**Options:** (a) The run report: the printed summary already bounds broken invariants as
`RunBrokenRules(Total, Limit, Listed)` against the scenario's own `pageSize`, and `RunReport.Rules.cs` already
writes every one into `report.json` beside it - exactly the "bounded, with a total and paging" the epic asks
for, and the shape `.claude/rules/visibility.md` requires. (b) A new `econ rules failures` verb: more surface,
and it could not see a run that has already finished. (c) The structured log alone: not bounded, and the owner
checks a run by its report.
**Chosen:** (a). T6's first criterion still records the decision with the research behind how a repeated
failure of one rule is represented (a count against one entry, rather than one entry per row, so a rule that
fails on 100,000 rows cannot flood the page); the shape is pinned by a golden file.
**To change it later:** A separate verb would read the same report, so the failure collection itself would not
move; only its presentation.

## A3 (T4, 2026-12-17): A condition that cannot be worked out abandons its row, not applies as false

**Question:** A modifier's condition that overflows or divides by zero on a row: is that row rejected (the
modifier simply does not apply) or abandoned (the row keeps its value and every later modifier leaves it
alone)?
**Options:** (a) Abandon the row and report the failure against the condition's own line. goal.md's
*Conditions and effects* decision says "failure abandons that evaluation, never wraps and never crashes the
world", and the amount rule already behaves that way, so a modifier has one failure story however its two
rules fail. The row is reported with the condition's line, which is what a pack writer has to fix. (b) Treat
an unworkable condition as false: no failure is reported, so a condition that is wrong on every row looks
exactly like one the content meant to switch off, and the pack writer sees nothing. (c) Report the failure but
still let later modifiers apply: two kinds of abandonment, and a row's value would then depend on where in the
order the broken condition sits.
**Chosen:** (a). The failure carries which of the two rules failed, so reading it names the condition's line
rather than the amount's, and a row the condition merely rejects stays a plain untouched row with no failure.
**To change it later:** The gate already writes 0 for both cases; (b) would mean dropping the failure the gate
records and the flag that tells the two rules apart, and rewriting the tests that read the condition's line.
