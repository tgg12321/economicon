# The replay file

A replay is what a run has to be played again: the seed and the world inputs the run was built from, the
engine behaviour and the modules it ran on, every command of every tick, and the state hash of every
checkpoint tick (design section 6). `econ run` leaves `replay.erpl` in its run folder, beside the
`commands.ecmd` of the same run and the `report.json` that reports it.

One file, not a folder: a replay is passed around, kept and compared, and a file that points at its command
log beside it is half a replay. So `replay.erpl` carries the command log's own bytes inside it, exactly as
`commands.ecmd` holds them (see `command-log-file.md`), and a replay whose start is a snapshot carries the
snapshot's own bytes inside it the same way, exactly as a saved world holds them.

A replay is valid only on the engine behaviour, the module list and the content it names. The simulation
version in its head is raised by hand whenever a change moves a result, so a build reading a replay says
which engine ran it rather than guessing from a result that does not match. The content is not in the file -
a replay carries no pack - so the head records the fingerprint of the content the run read, and whoever
plays the replay back loads the packs and hands the database in.

The fingerprint has three parts: the packs with their versions, the modules with theirs, and one hash over
every def those packs resolved to. The head writes the packs and the hash of its own; its module list, which
is the one the world is built from, is the fingerprint's third part, so a replay holds one list of modules
and not two that could disagree. The fingerprint as one number is worked out from the parts when the file is
read, never stored, so no file can claim a number its own parts do not come to. A peer's claim at the start
of a multiplayer session carries the same three parts in the same order.

## The bytes

Little-endian throughout, as every byte form of this engine is. `u32 + bytes` is a count of bytes and then
that many, which is how the byte format writes a string.

```
head, once, identity first so a refusal needs only the opening bytes
  bytes  "ERPL", the four bytes a replay starts with
  u8     format version, 4 when the head carries the code its packs brought, 3 when it does not
  u32    simulation version, the engine behaviour the run was recorded on
  u32    how many modules the run loaded, then that many in registration order
    u32 + bytes  the module as pack:name
    i32          version major
    i32          version minor
    i32          version patch
  u32    how many packs the run loaded, then that many in load order
    u32 + bytes  the pack's ID
    i32          version major
    i32          version minor
    i32          version patch
  u32    how many assembly files the packs brought, at format version 4 only, then that many
    u32 + bytes  the ID of the pack that carried the file
    u32 + bytes  the file's path inside that pack
    u64          the hash of the bytes it was loaded from
  u64    content hash, the hash over every def those packs resolved to
  u64    seed, then the world inputs the run was built from, in this fixed order
  i32    chunk size
  i32    maximum live entity IDs
  i32    starting entity rows
  i32    starting entity commands
  i32    checkpoint interval
  i32    command capacity
  i32    command payload byte capacity
  i32    command payload byte limit
  i32    event capacity
  i32    def count, how many defs the content the world was built over came to
then chunks to the end of the file, each
  u8     kind: 1 a stretch of the command log, 2 one checkpoint,
         3 a stretch of the snapshot the run started from
  u32 + bytes  the chunk's bytes
```

A command-log chunk carries a stretch of the command log's own bytes, and the command-log chunks of a
replay, joined in the order they appear, are the bytes of that run's `commands.ecmd`, byte for byte: one
reader reads both, and the log's header is simply the first chunk. A checkpoint chunk carries an `i64` tick
and the `u64` state hash of that tick, one chunk a checkpoint.

A snapshot chunk carries a stretch of the world snapshot the recording started from, and the snapshot
chunks of a replay, joined in the order they appear, are the bytes a saved world reads from: a version,
then each of the snapshot's chunks as its uncompressed byte count, its compressed byte count, the hash of
its uncompressed bytes and that many compressed bytes, then an end marker of no uncompressed bytes whose
hash is the hash of every chunk hash before it. The writer puts them directly after the head, before any
other chunk, so a replay cannot say its start is a state the middle of its run reached, and it writes them
at a chunk size of its own (256 KiB of the snapshot's bytes) so every replay of this version carries a
snapshot the same way. A replay with no snapshot chunk starts from its seed, at tick 0.

The command-log and checkpoint kinds interleave as the command log's buffer happens to fill, and chunks of
one kind are in the order the run produced them. A replay does not say how many ticks it holds: it ends at
its last checkpoint's tick plus one, which is why a run records a checkpoint at the tick it stops on,
including the tick it failed on, and it begins at tick 0 or, where its start is a snapshot, at that
snapshot's tick. The ticks before a snapshot start are not in the replay at all, so its first checkpoint is
of the snapshot's tick or later; a replay whose first checkpoint is of a tick the snapshot has already run
is refused, because a playback could compare nothing and would read as a pass.

The world inputs are the settings a result depends on. What a host wires in (the clock, the log, the metric
sampler, the profiler, the job scheduler) is not in a replay because a run gives the same result whatever
they are, and neither is what is only observed (the hash-trail capacities, the store-hash cadence, the tick
timing capacity) or the development-time store-access check. The sizing bounds are in it: a world's entity
slots grow only up to its maximum and the slot arrays are hashed, and the command and event capacities
decide whether a command is taken at all.

The code its packs brought is the one part the head had no room for at all: a reader of version 3 would take
the count of files for the first bytes of the content hash, so the version is what says the part is there. A
replay is written at the lowest version that can hold it - version 3 when the packs brought no code, which is
that replay in every byte, and version 4 when they did - and this build reads both, as a save does. It is the
rule a zip entry's "version needed to extract" follows: the number says what a reader must understand to read
this file, not what its writer knew.

**A replay knows which build of a mod recorded it.** The code part hashes the bytes every assembly of a pack
was loaded from, so a mod rebuilt under its old version fingerprints differently and a playback on the other
build is refused before a tick runs, naming the pack whose code moved and both hashes. Without it such a
playback would run and report a drifted state hash at the first checkpoint, which says nothing about why.

## A later section

A chunk says its kind and its length before its own bytes, so a reader steps over a kind it does not know.
A later build may add a kind - a tick's events, a run's metrics - the way the snapshot start was added to
this version, and a build of this version reads such a file and gets every part it does know. Only a change
that breaks a reader of this version raises the format version, and then this build refuses the file, naming
its version and the one the build reads.

## Reading one

`Economicon.Persistence.Replay.ReadFrom` reads a replay back: its versions, its modules, the world inputs,
the command log as one span for `CommandLogReader`, and the checkpoints. A replay is a file, so it is
untrusted input however it was made. Every number is read with `Economicon.Core`'s bounds-checked
`ByteReader`, and anything else - the wrong four opening bytes, a version this build does not read, a
module list or a chunk longer than the file, a chunk cut short, bytes after the last chunk that cannot open
a chunk of their own - is a `ByteFormatException` naming the byte it was refused at, never another exception
and never a crash.

The sizes it accepts are the caller's, in a `ReplayReadLimits` it passes in, never constants of this build: a
host reading a replay from somewhere it trusts less hands over tighter numbers. There are five, with the
defaults a game gets:

| Limit | Default | What it bounds |
|-------|---------|----------------|
| `MaxReplayBytes` | 64 MiB | The whole file, counted as the bytes arrive, so a stream that reports its length wrongly gets no byte past it |
| `MaxModules` | 256 | How many modules the head may name |
| `MaxPacks` | 256 | How many packs the head may name, the number a session's start claim carries too |
| `MaxChunkBytes` | 4 MiB | How many bytes one chunk may carry, and how many uncompressed bytes one chunk of a snapshot start may hold |
| `MaxSnapshotBytes` | 150 MB | How many bytes a snapshot start may come to once uncompressed |

`MaxReplayBytes` is also how long a run a replay can hold. A tick of the `core-load` scenario comes to
about 21 bytes, so the 64 MiB default stops a recording at roughly three million ticks; a host that
records longer runs than that hands over a larger number.

Nothing else needs a number: the command log and the checkpoints are read out of the file's own bytes, so
neither can come to more than the file was allowed to be. A snapshot start is the one part that can come to
more than the bytes that carry it, because it is compressed, which is why it has a number of its own; it is
the same number a save is read under. Both arrays are sized by a counting pass over the chunks before either
is made, so reading a replay holds the file and one copy of its command log.

## Playing one back

`Economicon.Persistence.ReplayedRun.Of` rebuilds the world from the replay and plays it, and `econ replay`
is that call from a command line. Where the replay's start is a snapshot it is restored into that world
before a tick runs, and a snapshot that does not restore into the world the replay's modules build is
refused as a saved world is, naming what differs. A replay means nothing on a build that is not the one it
names, so both refuse it before the world is built, and no tick of it ever runs:

- the replay's simulation version is not this build's, or
- the content fingerprint the head records is not the fingerprint of the content the playback loaded: a pack
  the recording had and the playback has not, a pack at another version or in another load order, defs
  that hash to another number, which is a pack edited between the recording and the playback, or an assembly
  a pack brought whose bytes are not the bytes the recording loaded, which is a mod rebuilt since, or
- the def count the head records is not the number of defs the playback was handed, which catches a host
  that hands defs without a fingerprint of the load they came from, or
- a module the head names is one the playback has not, or has at another version, or - where the caller
  declares the list it is playing on - the playback has a module the head does not name.

The fingerprint is compared whole, so a playback over different defs that happen to come to the same number
is refused where a count alone would let it through. Its module list is not compared here: the world of a
playback is built from the module list the replay itself records, so both sides hold the same modules by
construction and a module at another version is refused once, by the module check above, in its own wording.

The refusal is a `ReplayRecordedElsewhereException`: its message names what differs and both values, and
`What`, `Recorded` and `Here` carry the same three apart, so a tool branches on them without reading
English. `RecordedContent` and `ContentHere` carry both fingerprints with their parts - the packs, the
modules and the content hash - so a refusal says what the run had and what is here, whatever differed. From `econ replay` it is **exit code 2**, a usage error: the replay handed to the verb is wrong
with the build, as an unreadable file is. The message goes to the error output in both modes, and with
`--json` the three parts and the message go to the output as one line opening with `"pass": false`, the
field a playback's own summary opens with.

Playing a replay back on the engine version and modules it names is the only case that reaches a tick; a
difference between a played hash and a recorded one is a result, not a refusal, and leaves exit code 1.

A recording that holds no checkpoint is refused the same way, with **exit code 2** and `"pass": false`: there
is nothing in it to hold a playback to, so no playback of it can pass, however cleanly it ran. Two files read
as that: the replay a run that failed in its first tick left, and a file cut off at the end of its command
log, which is a whole replay to the reader.

## What it promises

- **Two runs of one scenario give byte-identical replays.** Nothing about timing, the machine or the thread
  count reaches the bytes.
- **A crashed run leaves the replay it got to.** Every length is written as its chunk is produced and nothing
  is written at close, so the file is whole up to the failure.
- **A tick costs it nothing.** Recording a tick's commands and its checkpoint allocates no bytes, and the
  command log's bounded buffer is the only buffer between a command and the file.
