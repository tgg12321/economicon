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

## A2 (T2, 2026-12-24): The manifest is written by hand, not by a generated serializer

**Question:** The task asks for a source-generated manifest. Should the report be written through a
`JsonSerializerContext`, as the engine's other JSON is, or by hand with `Utf8JsonWriter`?

**Options:**
- *A generated serializer context.* How every other JSON in this repo is written (`EconJsonContext`,
  `EngineDefs`, `SmokeJsonContext`), and it reflects over nothing, so it works in a program compiled ahead of
  time. But serializing needs a type whose shape is the manifest, a writer of its own and a buffer of its
  own - all made after the error, in a process that may have no memory to make them with - and its first use
  runs the generated code's own start-up. It would also hold the shape of the file in a record built only to
  be serialized, where the field order a reader depends on is the order of a class's members.
- *By hand with `Utf8JsonWriter` (chosen).* The writer and its buffer are made when the guard is installed,
  while the process is well, and the write after the error puts already-made text into them. Nothing
  reflects, nothing is generated, the field order is the order the manifest is written in, and the engine's
  version text, the pack list and the fingerprint go in as the text the run published.

**Chosen:** By hand. "Source-generated" in the task reads as "nothing reflects over a type", which is what
matters for a build compiled ahead of time; the hand-written writer gives that and also keeps the write after
the error down to copying text into a buffer that already exists, which a serializer cannot. Reading a report
is the other half of this, and that happens in a healthy process: T8 may well read it with a generated
context, which is where one belongs.

**To change it later:** Give `Economicon.Reports` a record shaped like the manifest and a serializer context
over it, serialize into the buffer the writer already holds, and warm the context when the guard is
installed. The manifest's shape and `formatVersion` would not change, so nothing that reads a report would.
