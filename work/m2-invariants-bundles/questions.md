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

## A2 (T1, 2026-12-09): An invariant that crashes gets its own error, kept apart from a broken rule
**Question:** goal.md says an invariant that throws anything other than an overflow "escapes `Advance` as an
engine error, not an invariant failure, with a message naming the invariant and its module". Naming the
invariant means the engine has to wrap the exception, so something has to be thrown. Which type?
**Options:** (a) wrap it in a general runtime type such as `InvalidOperationException`, which adds no public
API but tells a caller nothing and reads as if the engine itself were misused; (b) let it escape unwrapped,
which names neither the invariant nor its module and so does not meet the item; (c) a second public exception
type of this goal's own, `InvariantThrewException`, carrying the invariant's ID, its module and the original
exception as the inner one.
**Chosen:** (c). It keeps `catch (InvariantFailedException)` meaning exactly "a rule the world was given was
broken", which is what `econ run` has to exit 1 on, while a bug inside an invariant stays an engine error
(exit 3) and still says which invariant and which module to go and look at. The cost is one more public type
in `Economicon.Sim`, declared in `PublicAPI.Unshipped.txt` in T3.
**To change it later:** the type is only thrown and never caught by engine code, so dropping it would mean
deleting the type, changing the one throw site in the tick and the test that reads it. `m2-run-reports`'
exit-code mapping would not change: anything that is not `InvariantFailedException` is an engine error either
way.
