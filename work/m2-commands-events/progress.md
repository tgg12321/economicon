# Progress

## Planned 10 tasks (plan, 2026-12-09)

`plan.json` holds the plan: the nine *Done when* items of goal.md as outcomes, copied verbatim, and 10 tasks
whose acceptance criteria trace back to them. `origin/main` at planning is `f706ea8`: `m1-world-schedule` and
`m1-table-stores-hashing` (the start gate) are on it; `m1-jobs`, `m1-entities`, `m1-acceptance` and
`m2-binary-format` are not.

**Why 10 and not goal.md's 8.** The order is *Approach*'s, step for step; two steps are split in two because
each holds more separately tested behavior than five acceptance criteria take:

- Item 2 (step 3) is T3 and T4: verdicts, rejection, duplicate IDs, unknown types, the log lines and the
  metric series; then systems calling actions directly, the three access checks (goal.md, *Risks*: M1's check
  may need an extension) and TestMod's command.
- Item 3 (step 4) is T5 and T6: the sim event mechanism itself; then the rejection event, outbound events and
  TestMod's event.

Ten is the skill's ceiling. From here only a *Done when* item that is not met earns a new task.

Order and why:

1. **T1** is *Approach* step 1 as a task of its own (goal.md, *Risks*, context size): the research and the
   decision record for the queue and event buffer layouts, and a throwaway prototype timed at 1,000 commands and
   10,000 events a tick, the early read on the provisional 1 ms. It also records the full gate's time before
   the goal changes anything.
2. **T2** is item 1 whole. It registers the least of actions and command types that lets a command change a
   store, because the ordering proof is "identical store values and hash trails" (questions.md, A3).
3. **T3**, **T4**: item 2, and TestMod's command and action (item 5's first clause).
4. **T5**, **T6**: item 3, and TestMod's event with the test-only reader (item 5's second clause).
5. **T7**: item 4, TestMod's tunable, item 5's `git grep`, and item 9's sibling-repo gate and analyzer
   clause for everything that does not wait.
6. **T8**, **T9**, **T10** are the [waits] items 6, 7 and 8, last and in that order. Each starts by merging
   `origin/main` and marks itself blocked with "waits on `<child>` reaching main" when its child is missing
   (goal.md, *Approach*, step 0); that is not an owner question. T9 follows T8 because entity IDs in payloads
   need the format. T10 follows both so its baseline is recorded once, on the final payload path
   (questions.md, A4), and carries the closing evidence of item 9.

Item 9 has no task of its own (questions.md, A5). Files the tasks will change that the guard lists as `open`:
`src/Economicon.Sim/PublicAPI.Unshipped.txt` (every task from T2 to T9: new public members), the CLI's JSON
report goldens and public API file and the baseline file for the owner's PC (T10: the new scenario and its
report fields). No task needs a process file or a package.
