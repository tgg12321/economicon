# Questions for the owner

Nothing is waiting on you.

Technical assumptions agents make and carry on with are added here as `A` entries as the work goes on; the ones
worth a look from you start with "Owner review:".

## A1 (T1, 2026-12-24): A failure in work nobody is waiting on is reported by the work itself

**Question:** Should the guard also catch a task whose failure nobody ever looks at, through the runtime's
unobserved-task event?

**Options:**
- *Install it.* The event is the only notice the runtime gives for a task nobody awaited - but it comes only
  when the task is collected, which may be long after the failure or never in a short run, and the runtime's
  documentation says the process does not end by itself in .NET Core. Proving it works needs a forced
  collection, and `GC.Collect` is banned in every project of this repo (`quality/BannedSymbols.txt`: "Never
  force garbage collection"), so a test for it cannot be written without changing that ban.
- *Leave it out (chosen).* Every piece of background work the engine starts runs through
  `CrashGuard.OnThread`, which catches where the work is and reports at once. The process-wide
  unhandled-error handler stays as the backstop for threads, so the only thing uncovered is a task started
  outside the engine whose failure nobody reads.

**Chosen:** Left out. The four kinds of thread the goal names are all covered and all tested with a real
process; adding a handler that cannot be tested here would be behaviour nothing proves.

**To change it later:** Install the handler in `CrashGuard.Install`, end the process from a thread of its own
rather than from the finalizer the event runs on, and either lift the forced-collection ban for the smoke
program or find another way to make the runtime raise the event.
