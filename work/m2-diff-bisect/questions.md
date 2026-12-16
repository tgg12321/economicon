# Questions for the owner

## A1 (T2, 2026-12-16): A diff that found differences ends with the same code as a failed check

**Question.** Which exit code does `econ diff` give when it lists differences, and which does `econ bisect`
give when it finds a divergence? goal.md leaves both to the agents.

**Options.** A new code of their own (the CLI already has 4 for "nothing of that name"), or the existing
check-failure code 1 that the design doc gives for a check that did not pass.

**Chosen.** Code 1 for both. The design doc's CLI section fixes 0 ok, 1 check failure, 2 usage, 3 engine
error, and a diff that lists differences or a bisect that found a divergence is a check failure, not a tool
failure. Both stay documented in `econ help --json` with a test per code.

**Cost to change.** Small: one constant and the help golden, plus the exit-code tests.

## A2 (T2, 2026-12-16): The diff lists twenty differences a page by default

**Question.** What is the diff listing's default page size and largest page?

**Chosen.** The same limits the state query already uses in the CLI (default 20), so paging through a diff
behaves like paging through a store and no new number appears in the output.

**Cost to change.** One line, and the `--json` golden.

## A3 (T3, 2026-12-16): The desync demo's setting rides in the scenario file's settings

**Question.** Scenario files carry no per-module settings today (only a module id and version), so the demo's
one setting with three values needs somewhere to live.

**Options.** A new scenario setting beside the existing ones (checkpoint interval, page size and the rest), a
scenario command queued for a tick, or a tunable set at start.

**Chosen (to be recorded with its evidence in T3).** A scenario setting, because the three shipped files must
differ only in that setting and a setting is the one field a file can differ in without also differing in its
command log. T3 compares it against the command and tunable routes before the code is kept.

**Cost to change.** Moderate: the setting record, its JSON and the three shipped files.
