# Questions for the owner

Nothing is parked: no choice this plan had to make clears the bar in the workflow doc, *Stop for the owner*.
Everything under *Agents decide* is assigned to the task that needs it, as that task's first acceptance
criterion (a decision record in progress.md).

## A1 (planning, 2026-12-09): Three steps wait for other work to land, so they come last

**Question:** Should the steps that need work still being built elsewhere be planned now and left waiting, or
left out of the plan until that work lands?
**Options:** Plan them now and mark them waiting - the plan shows the whole goal, and a step unblocks the
moment its lane lands, with nothing to re-plan. Leave them out - a shorter plan, but the goal's own
*Done when* items would have no step behind them, and `plan.json` is a contract an implementing agent may only
append to, so they would come back as appended tasks with no planning behind them.
**Chosen:** Planned now. T8 (entity selectors), T9 (sweeps, the worker-thread setting and a zone's thread) and
T10 (the shipped scenario, the two bench scenarios and the NativeAOT check) carry `blocked_by` with the lane
they wait on, exactly as *Approach* step 0 words it. The seven other tasks run meanwhile.
**To change it later:** Clearing a `blocked_by` line is a one-line edit by the session that finds the lane
landed; dropping a task would need the owner, since its acceptance criteria trace to a *Done when* item.
