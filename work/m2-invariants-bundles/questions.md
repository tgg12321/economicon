# Questions for the owner

## A1 (plan, 2026-12-09): The waiting tasks say what must be true, not which code they will call
**Question:** Five *Done when* items wait on children that are not on `main` yet
(`m1-table-stores-hashing`, `m1-jobs`, `m1-acceptance`, `m2-run-reports`, `m2-replays` with `m2-snapshots` and
`m2-binary-format`). Their tasks have to be planned now, before those children's public shapes exist. How
should their acceptance criteria be written?
**Options:** (a) name the types and members those children are expected to ship, which reads precisely but
would be wrong wherever a sibling lane chooses differently, and a wrong criterion is an owner question to fix
(`plan-goal`: implementing agents never edit a criterion); (b) write each criterion as the behavior that must
be observable (the switch M1's access check uses, the run's report says fail, the bundle's reader refuses a
truncated file) and let the shipped shapes decide the code, which goal.md already requires: "For children not
yet on `main`, use the names and shapes they ship, not the ones guessed here".
**Chosen:** (b). T5 to T9's criteria name behavior, files that already exist, and the children they wait on,
and each of those tasks starts by merging `origin/main`. Each carries `blocked_by` "waits on `<child>` reaching
main" from planning, since none of that work is on `main` today (`main` is at the M2-M4 goal drafts, with
`m1-world-schedule` the newest engine child on it).
**To change it later:** nothing to redo in code. If a child ships a shape that makes one of those criteria
unobservable, that criterion becomes a question for you rather than something an agent rewrites.
