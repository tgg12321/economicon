# Questions for the owner

## A1 (T9, 2026-12-15): The speed check's starting point is recorded once, after all the functions work
**Question:** The goal's plan says the bench task follows the first working function, but the two scenarios
call every function, so a scenario built early would have its recorded starting point rewritten by each later
function. Which comes first?
**Options:** (a) Build the scenarios early and re-record their starting point as functions are added: matches
the plan's order literally, but re-recording a recorded baseline is the owner's decision, so every later task
would have to ask him. (b) Measure each function's own time in its own task, in Release on the owner's PC, and
build the scenarios and record their starting point once, when all 18 functions exist: the measurements still
arrive as early as (a) - from the fourth task on, including `Pow`, the one the budget risk is about - and
nothing is ever re-recorded.
**Chosen:** (b). Every function task from T4 on reports its per-call time in progress.md against the
provisional 63 ns a call, so a function that presses the budget shows up as soon as it is written; T9 then
builds both scenarios and commits their first baselines. This keeps "measure early" and leaves
`benchmarks/baselines.jsonl` with exactly the one write goal.md grants ("the first baselines of the two
scenarios for the owner's PC only").
**To change it later:** nothing built is thrown away; the scenarios would simply be written earlier and their
baseline committed again at the end, which needs the owner.
