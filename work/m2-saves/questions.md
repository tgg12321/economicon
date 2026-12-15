# Questions for the owner

## A1 (T2, 2026-12-15): The tick is written in the save's head as well as inside the world it holds
**Question:** How does a reader give a save's tick without restoring anything, when the tick lives inside the
compressed world snapshot?
**Options:**
- **Write the tick in the head too.** Reading a save's metadata becomes a parse of its first 151 bytes: no
  decompression, no snapshot machinery, and nothing of the world is touched. Costs 8 bytes per save and one
  number written twice, so the load has to compare the two and refuse when they disagree.
- **Un-frame the snapshot chunks and read the snapshot's opening.** Exact, nothing written twice, but a
  metadata read costs reading and copying the whole file: listing a folder of twenty 36 MB saves would read
  720 MB to show twenty ticks. `SnapshotChunkIndex` also cannot be pointed at a save, because it assumes the
  snapshot runs to the end of the stream, while a save re-frames the snapshot's bytes into its own chunks and
  may put a session chunk after them.
- **A seekable stream that un-frames the save's snapshot chunks on the fly.** Would also drop the one whole-file
  copy the load makes today, but it is 80 to 100 lines of new machinery, and the replay reader next to it
  already does the simple two-pass copy. The code-quality rule says not to optimize without a measurement;
  T10's bench is what would produce one.
**Chosen:** The tick in the head. Every other number a reader has to refuse on is already in the head (the
format version, the simulation version, the modules, the packs, the stores), and the save's own documentation
promises that a refusal needs only the opening bytes; the tick is what a save browser shows beside them. The
load compares the head's tick against the snapshot's and refuses naming both, with its own test.
**To change it later:** Drop the field from the head and the cross-check with it, re-record the byte golden,
move the head length back to 143, and give the metadata reader one of the other two options. The format
version has not shipped, so nothing in the wild would have to be migrated.

## A2 (T2, 2026-12-15): Reading a save's metadata and loading one are `SaveReader.ReadMetadata` and `SaveReader.Load`
**Question:** What is the public shape of reading a save: one type per call, a method on `Save`, or one reader
with two calls?
**Options:** `Save` is internal and stays the one place that parses a whole save; a reader type next to
`SaveWriter` mirrors how the writer is reached (`SaveWriter.Write`) and reads as the pair of it. The
alternative, a public `Save` with two static methods, would make the parse result itself public API and fix
its shape before T3 to T8 have added migrations, remapping and session state to it.
**Chosen:** `public static class SaveReader` with `ReadMetadata(Stream, SaveReadLimits)` and
`Load(Stream, World, SaveReadLimits)`; `SaveMetadata` is the head a browser lists; `LoadedSave` is what a load
gives back. `Save` stays internal.
**To change it later:** Renaming any of the four is a public API change: the four names in
`PublicAPI.Unshipped.txt` and the callers, none outside this repo yet.

## A3 (T2, 2026-12-15): A load gives back the session's state as well as the save's head
**Question:** Should `Load` return only the metadata, or the session part of the save too?
**Options:** Returning only metadata would make T8 (the session's own state) either add a second call that
reads the file again, or change this one's return type. Returning the session costs nothing: the save format
already holds it and the load already reads it on the way to the world.
**Chosen:** `Load` gives back a `LoadedSave` holding the metadata and the session part, which is null for a
save written without one.
**To change it later:** Drop the property; it is declared public API, and T7 and T8 are expected to use it.

## A4 (T2, 2026-12-15): The read limits a save is read under, and the numbers they default to
**Question:** Which limits does a caller hand a save reader, and what does each default to?
**Options:** Follow `ReplayReadLimits`, which the replay reader next to it already takes: a public record of
`init` numbers, each documented with what it allows. The numbers have to leave room for the save the goal
names, about 36 MB, without letting a file of any size be read.
**Chosen:** `SaveReadLimits` with `MaxSaveBytes` 512 MiB, `MaxModules` 256, `MaxStores` 4096, `MaxChunkBytes`
the byte format's default block size, and `MaxSnapshotBytes` 150 MB, each with the reason for the number in its
own documentation.
**To change it later:** The numbers are defaults of a record a caller overrides, so changing one is a one-line
change here. T6 owns bounding and fuzzing the reader and records the limits it settles on, so it may move
them.

## A5 (T2, 2026-12-15): Reading a save's metadata does not look at the world the save holds
**Question:** Should reading metadata notice that the world part of the file is damaged?
**Options:** Checking it would mean reading the whole file, which is the cost the metadata read exists to
avoid; a save browser would pay it for every file in a folder. Not checking it means a file whose head is
sound and whose world is damaged lists like any other, and is refused when it is loaded.
**Chosen:** The metadata read stops where the world's bytes begin. A damaged world is a refusal of the load,
not of the listing.
**To change it later:** Nothing would have to be undone: a caller that wants both already has the load.

## A6 (T3, 2026-12-15): A module declares a store's version and registers one step per version it migrates
**Question:** Which public calls does a module use to give a store a version and to register its migrations?
**Options:** A version argument on the store-adding call with a single migration callback that branches on the
old version (Realm's shape), or a separate version declaration plus one registered step per version (Room's
shape). The first is one call but threads a version through four overloads and leaves every mod writing the
same version-walking branch; the second lets the engine walk the chain and own the refusals, so a mod's step
only knows the one shape change it makes. The full comparison and sources are the decision record in
progress.md.
**Chosen:** `VersionStore(store, version)` and `MigrateStore(store, fromVersion, migration)` on the module
builder, beside `HashEvery`. A store nobody versions is at version 1, and the engine runs the steps oldest
first.
**To change it later:** Both calls are declared public API, so reshaping either is a public API change. The
save format would not change: the head records the version each store was saved at, not the path it took to
come up to date.

## A7 (T3, 2026-12-15): A migration step takes the saved table and gives back the next version's table
**Question:** What does a migration step receive and return?
**Options:** Bytes in and bytes out would make every mod hand-parse the store's byte form. Handing the step the
old table and the world's own store would let it write straight into the destination, but then a store two
versions behind cannot be expressed, because the middle version has no store to write into. Handing it the old
table and taking a table back lets steps chain, and the engine builds the first table from the saved bytes'
self-describing header.
**Chosen:** `TableStore StoreMigration(TableStore from)`. Each step's returned table is handed to the next, and
the world's own store reads the last one's bytes, so the store itself is the final shape check and names itself
when a step gives back the wrong shape. A step that gives back nothing is refused naming the store and the
step.
**To change it later:** The delegate is public API. The parameter is `TableStore` rather than `IStateStore`, so
widening it to another kind of store later is a compatible change; narrowing it would not be.

## A8 (T3, 2026-12-15): Migrations run inside the world's restore, behind a new restore call
**Question:** Where do the saved versions reach the migration, given a snapshot's byte form carries none?
**Options:** A member on the saved-state interface would mean every snapshot carries versions, and the snapshot
reader is public and used by the CLI with no save head to read them from. A wrapper in the persistence assembly
that migrated the bytes before handing them on would put the refusals outside the world, which is where every
other store refusal lives and which has to refuse before any store changes.
**Chosen:** A second public `World.Restore` overload that also takes one version per saved store; the one-argument
call means the saved stores are at this world's own versions. The migration and its refusals live with the
stores, so a refused restore still leaves the world exactly as it was.
**To change it later:** The overload is public API. A snapshot file alone still carries no versions, so only a
save migrates; adding them to the snapshot form would bump that format and re-record its goldens.

## A9 (T3, 2026-12-15): A save's head is checked against the stores of the world it holds
**Question:** How is a recorded version kept attached to the store it was saved beside?
**Options:** The version list and the snapshot's store list are two lists written side by side, matched by
position. Either a reader trusts the positions, or it checks the two lists against each other before using
them.
**Chosen:** Reading a save refuses a head whose store list disagrees with the stores of the world the save
holds, by count or by position, naming both stores or both counts. The versions are only used after that
check, so a version can never be applied to the store beside the one it belongs to.
**To change it later:** Nothing would have to be undone; the check is one method of the save reader with its
own two tests.
