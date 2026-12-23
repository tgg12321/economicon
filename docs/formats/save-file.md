# The save file

A save is a world as it stood at a tick boundary, with everything a build has to have to go on from there:
the world snapshot itself, what the world was built from (the engine behaviour, the modules and their
versions, the content packs and their fingerprint, every store's version), and the state of the session that
was playing it (design section 6). A game writes `save.esav`; the name is the player's, the extension is the
format's.

One file, not a folder: a save is copied, kept for years and sent to someone else, and a file that points at
its snapshot beside it is half a save. So `save.esav` carries the snapshot's own bytes inside it, exactly as
a saved world holds them and exactly as `replay.erpl` carries them (see `replay-file.md`), and one reader
reads the snapshot out of either file.

Identity comes first, before anything that costs: the opening bytes, the format version, the engine
behaviour, the content and the modules are all in the head, so a build can refuse a save it cannot load
without decompressing a byte of the world.

A save is versioned twice. The format version covers the layout of the file itself and is raised only when a
change breaks a reader of this version. Each store carries the version its module declares it at, so a save
outlives an update through the migrations of the stores whose version moved, rather than one number standing
for the whole file.

## The bytes

Little-endian throughout, as every byte form of this engine is. `u32 + bytes` is a count of bytes and then
that many, which is how the byte format writes a string.

```
head, once, identity first so a refusal needs only the opening bytes
  bytes  "ESAV", the four bytes a save starts with
  u8     format version, 2 when the head carries the code its packs brought, 1 when it does not
  u32    simulation version, the engine behaviour the world ran on
  i64    the tick the world was at, so listing a folder of saves costs only their heads
  u32 + bytes  the hash over the defs of the content; no bytes names no content at all
  u32    how many content packs, then that many in the order they were loaded in
    u32 + bytes  the pack's ID
    i32          version major
    i32          version minor
    i32          version patch
  u32    how many assembly files the packs brought, at format version 2 only, then that many
    u32 + bytes  the ID of the pack that carried the file
    u32 + bytes  the file's path inside that pack
    u64          the hash of the bytes it was loaded from
  u32    how many modules the world loaded, then that many in registration order
    u32 + bytes  the module as pack:name
    i32          version major
    i32          version minor
    i32          version patch
  u32    how many stores the world holds, then that many in the world's store order
    u32 + bytes  the store as pack:name
    i32          the version its module declares it at
then chunks to the end of the file, each
  u8     kind: 1 a stretch of the world snapshot, 2 the session's state
  u32 + bytes  the chunk's bytes
```

A snapshot chunk carries a stretch of the world snapshot, and the snapshot chunks of a save, joined in the
order they appear, are the bytes a saved world reads from: a version, then each of the snapshot's chunks as
its uncompressed byte count, its compressed byte count, the hash of its uncompressed bytes and that many
compressed bytes, then an end marker of no uncompressed bytes whose hash is the hash of every chunk hash
before it. The writer puts them directly after the head and writes them at a chunk size of its own (256 KiB
of the snapshot's bytes), so every save of this version carries a snapshot the same way. The snapshot holds
the tick, the seed, the ID table that maps the run's dense integers back to string IDs, every store's bytes
and whatever the world's command queue holds; the save does not name any of them a second time.

The session chunk carries the state the session playing the world keeps outside it, as one chunk:

```
  u32    how many player slots, then that many
    i64  the sequence number that slot's next command will carry
  u32 + bytes  the turn as the session hands it over, given back unread
  u32    how many commands it was sent for ticks that have not come, then each
    u32 + ASCII  the command type's string ID
    i32          the player slot that sent it
    i64          the tick it is for
    i64          its sequence number in that slot
    u32 + bytes  its payload
```

Those commands are not a second naming of the world's queue. A turn puts every command of a tick into the
queue at that tick, so a world played in a session never has one for a tick to come in its queue, while the
peer that gathers holds every one already sent for a tick that has not arrived. A command that has left a
player's session and not yet reached that peer is in neither, and no save holds it; a host saves between
ticks, where it has none in flight.

A save written outside a session has no session chunk, and a reader gives nothing back for one rather than
refusing the file.

## A later section

A chunk says its kind and its length before its own bytes, so a reader steps over a kind it does not know. A
later build may add a kind the way this version added the session's, and a build of this version reads such a
file and gets every part it does know. Only a change that breaks a reader of this version raises the format
version, and then this build refuses the file, naming its version and the one the build reads.

The head has no such room: it is positional and read in one pass, so a build reads the head of a format
version it knows and nothing else. The fingerprint and the pack count were written as a block of no bytes and
a count of zero before any content was loaded, and filling them in kept the format version where it was: a
save that names no content is still that block and that count, so the saves written before carry what a
reader of this version expects.

The code its packs brought is the one part the head had no room for at all: a reader of version 1 would take
the count of files for a chunk kind, so the version is what says the part is there. A save is written at the
lowest version that can hold it - version 1 when the packs brought no code, which is that save in every byte,
and version 2 when they did - and this build reads both. It is the rule a zip entry's "version needed to
extract" follows: the number says what a reader must understand to read this file, not what its writer knew.

## Writing one

`Economicon.Persistence.SaveWriter.Write` writes a save of a `SaveContents`: a `WorldSnapshot`, the module
list with versions, every store's version, and the session's state as a `SaveSession` the session hands in.
Nothing in it starts a thread or touches a world. The world's own thread takes the snapshot at a tick
boundary, and the host calls the writer on the thread it keeps for saving, where the compressing and the
writing happen - the same division the snapshot writer is built on, so an autosave never takes time from a
tick.

## Reading one

A save is a file, so it is untrusted input however it was made. Every number is read with
`Economicon.Core`'s bounds-checked `ByteReader`, and anything else - the wrong four opening bytes, a version
this build does not read, a module, store or chunk list longer than the file, a chunk cut short, bytes after
the last chunk that cannot open a chunk of their own - is a `ByteFormatException` naming the byte it was
refused at, never another exception and never a crash.

The sizes it accepts are the caller's, handed in, never constants of this build: a host reading a save from
somewhere it trusts less hands over tighter numbers. A save's snapshot is the part that can come to more
than the bytes that carry it, because it is compressed, so it is read under the same two numbers a replay's
snapshot start is: how many bytes one chunk may carry, and how many bytes the snapshot may come to once
uncompressed.

## Loading one

A save means nothing on a build that cannot rebuild the world it holds. A build refuses a save whose
simulation version is not its own, whose modules it has not or has at another version, or whose stores it
cannot migrate to the versions it declares, and it refuses it from the head, before the world is built and
before a tick of it runs. From a verb that is **exit code 3**, an engine error: the save is a file the engine
cannot work with, not a command line the caller got wrong.

Reading a save's metadata reads the head and stops there: the format version, the simulation version, the
tick, the content fingerprint with every pack it names in load order, the modules with their versions and
the stores with theirs,
with no world built and no snapshot decompressed. A save browser lists a folder for the cost of each file's
first bytes. Loading one restores it into a world the caller built of the same modules; the world is left
exactly as it was when the save cannot be restored, because the stores are checked before any of them is
written. The tick is the one number the head and the snapshot both carry, so a load compares them and refuses
a save whose two ticks disagree, naming both.

## What it promises

- **The same world gives the same bytes.** Nothing about timing, the machine or the thread count reaches
  them, past the compressor's own choice of how to pack a chunk.
- **A tick costs it nothing.** Taking the snapshot copies the world's stores on its own thread; the head, the
  compressing and the writing all happen on the saving thread.
- **A save says what it needs.** Every part a build has to have to load the world - the engine behaviour, the
  modules, the packs, the code those packs brought, the stores and their versions - and the tick it was taken
  at are in the head, in bytes a reader can refuse on without reading the world.
- **A save knows which build of a mod made it.** The code part hashes the bytes every assembly of a pack was
  loaded from, so a mod rebuilt under the version it already had is a different fingerprint. It is not a
  changed module and does not refuse the save; a build that loads such a save says which pack's code moved.
