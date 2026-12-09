# Progress

## 2026-12-09 - Planned 9 tasks

Planned `work/m3-defs-binding/plan.json` from goal.md: 10 outcomes, copied verbatim from *Done when*, and
nine tasks.

**Why nine rather than the six to eight the planning skill asks for.** goal.md *Approach* names eight steps,
and two of them hold two deliverables each that no single session finishes: step 6 carries both the five
stage-(b) fault kinds with the stage pipeline and the boundary errors with the binder's limits, and step 8
carries both TestMod's def type and the `content-read` scenario with its baseline. Splitting those along the
line the work already falls on (T6/T7 and T8/T9) keeps every task inside five acceptance criteria and keeps
each one a vertical slice: the stage pipeline is useless without the errors that flow through it, and the
limits belong with the fuzz tests that prove them. goal.md *Risks* ("Context size") also asks for the spikes
and their implementations as separate tasks, which is why T3 stands apart from T4.

**What is blocked and why.** The empty `Economicon.Content` project is already on `main`, so the registry is
not blocked: T1 to T4 (the number parser, its fuzz and cross-machine constant, the binding spike, the registry
with the sample def types and files) can all run now. `m3-content-packs` is not on `main` - its folder holds
only goal.md - so T5 to T9 are marked `blocked_by` "waits on `m3-content-packs` reaching main", which goal.md
says is not an owner question. The orchestrating session restarts the autopilot when it lands; each of those
tasks merges `origin/main` first.

**Risks planned first.** The two risks that could change the shape of the work are proved before anything
stands on them: exact rounding over long digit strings and its cost on the `content-read` shape is T1's first
acceptance criterion (a measured number, so a method that would sink the 300 ms budget is caught before the
parser ships), and positions through System.Text.Json's source generation is T3, a spike of its own, before
the registry's public surface is fixed in T4. T3's notes carry the one escape to the owner: if no way of using
System.Text.Json's source generation keeps every position, a binder generator of our own departs from the
design (goal.md *Rejected*, *Owner decides*), so that becomes a parked question and T4 to T9 wait on it.

**Owner files the tasks expect to change.** `src/Economicon.Core/PublicAPI.Unshipped.txt` (T1, the parser if
it is public), `src/Economicon.Content/PublicAPI.Unshipped.txt` (T4, the registry and the types the loader
returns; T5 and T6 for the bound-def and error types), and `src/**/PublicAPI.*.txt` in T9 for anything the
benchmark scenario needs - all granted by goal.md *Owner files this goal may change*, each with a one-line
reason here when it happens. `Economicon.slnx` is not a protected path, so T4 adding the `samples/` project
needs nobody. No task needs a process file.

**Assumption recorded at planning time.** A1 in questions.md: the exact decimal parser lives in
`Economicon.Core` beside `Fixed64`, which is goal.md's own default under *Agents decide* and the only choice
that lets T1 and T2 start before anything reaches `main`. Every other open choice goal.md leaves to agents
(the number grammar, the def file layout and reserved names, the limits, the fault-kind names, how the verb is
handed non-engine def types) is decided inside the task that needs it, with its decision record here.
