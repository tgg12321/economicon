# The command log

Every world is played inside a session (principle 6), and every session a run builds records its commands:
`econ run` leaves `commands.ecmd` in its run folder, and every world of `econ sweep` leaves one in its own
folder under the sweep's. The log holds every command of every turn the session gathered, in the order the
ticks applied them, the ones the game's checks rejected among them, because a rejection is a deterministic
no-op inside the tick and not a reason to forget the order was given (design section 4.7). A replay is a
snapshot or a seed, plus this log, plus the checkpoint hashes of `report.json` (design section 6).

A run of a world nobody gave an order to leaves the header alone: a record carries its own tick, so the log
says what every tick applied without a frame for the ticks that applied nothing.

## The bytes

Little-endian throughout, as every byte form of this engine is. `u32 + bytes` is a count of bytes and then
that many, which is how the byte format writes a string.

```
header, once
  bytes  "ECMD", the four bytes a command log starts with
  u8     format version, 1
  u32    the most payload bytes a command of this run could carry
  u32    how many command types the run carried, then that many
    u32 + bytes  the type as pack:name
then one record a command, in the order the ticks applied them, to the end of the file
  i64    tick
  i32    player slot
  i64    sequence
  u64    command type key
  u32 + bytes  payload
```

The end of the log is the end of its last record. The header names the command types the run's modules
registered because a record names its type by its key, a number: with the table in the file, a tool, a mod's
own type and a later replay all read a type as `pack:name` without the run's module list
(`.claude/rules/moddability.md`). The payload limit is in the header so that a reader bounds a record's
payload by what the run that wrote it allowed rather than by a constant of the build reading it.

## Reading one

`Economicon.Persistence.CommandLogReader` reads a log back: the command types, then every command through
`TryReadNext`. A log is a file, so it is untrusted input however it was made. Every number is read with
`Economicon.Core`'s bounds-checked `ByteReader` and judged against the log's own header, and anything else -
the wrong four opening bytes, a version this build does not read, a type the header does not name, a record
cut short, bytes where a record should start - is a `ByteFormatException` naming the byte it was refused at,
never another exception and never a crash.

## What it promises

- **Two runs of one scenario give byte-identical logs.** Nothing about timing, the machine or the thread
  count reaches the bytes.
- **The writer holds a bounded buffer.** It puts its bytes on the stream when the next record would not fit,
  on the tick's own thread, so a run of a million commands holds no more than a run of ten and no tick waits
  for a file.
- **A tick costs it nothing.** Recording a tick's commands allocates no bytes.
