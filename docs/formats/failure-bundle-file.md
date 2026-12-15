# The failure bundle file

A failure bundle is everything needed to look at a failed tick again, in one file beside the report: the
run's replay, the world as it stood before the failing tick, the last of the run's log and the hash trail
the run recorded (design section 9). A run of `econ run` that fails in a tick - a rule the world broke, a
claim that did not hold, an overflow or an engine error - leaves `failure.ebun` in its run folder, and
`report.json` names it. A run every tick of which held leaves none.

One bundle a run, for the run's first failure: the lowest tick that failed, and within a tick a failed
claim before a broken rule before an engine error. The report lists every failure the run met; the bundle is
the one a reader starts at. Each world of `econ sweep` is a run of its own, so each failed world leaves a
bundle in its own folder, and the sweep's report and its listing name them.

One file, not a folder, for the same reason a replay is one: a bug report is passed around and kept, and a
file that points at the replay beside it is half a bundle. So the bundle carries the replay's own bytes
inside it, exactly as `replay.erpl` holds them, and the snapshot's own bytes the way a saved world holds
them.

## The world it carries is re-simulated, not kept

The snapshot in a bundle is not one the run took as it ran. It is made at bundle time: the run's own replay
is read back and a fresh world is played from the run's start to the tick before the failure. A run that
holds therefore pays nothing at all for bundling - no snapshot, no copy, no tick played twice - and a run
that fails plays its ticks again exactly once. `report.json`'s `bundle.reSimulations` is that count, `0` or
`1`, so a reader can see what a run paid.

The playback has its check interval set to never: the run itself got past every tick before the failure,
under whatever check interval its scenario asked for, so a playback that checked more often could stop at a
tick the run did not, and there would be no world to bundle. It compares hashes instead, against every
checkpoint the run recorded up to the failure, and `bundle.checkpointsCompared` says how many it reached and
matched.

Where the world played again does not reach a hash the run recorded, the bundle says so: the tick they
parted at and both hashes, the run's and the playback's, in a difference chunk, and the same three in
`report.json` under `bundle.difference`. That is a run whose world is not a function of its inputs, which is
what a replay exists to catch, and the bundle still carries the world the playback reached - a bundle that
does not reproduce the run is the evidence of that, not a reason to write nothing. It does not change the
run's exit code: the run failed in the way it failed, and finding drift while bundling does not turn a failed
scenario into an engine error.

A failure in tick 0 has no tick before it. Its bundle carries the world as the run's modules built it, no
tick played, and `checkpointsCompared` is `0`.

## The bytes

Little-endian throughout, as every byte form of this engine is. `u32 + bytes` is a count of bytes and then
that many, which is how the byte format writes a string.

```
head, once, identity first so a refusal needs only the opening bytes
  bytes  "EBUN", the four bytes a bundle starts with
  u8     format version, 1
  u32    simulation version, the engine behaviour the run was recorded on
  u32 + bytes  the run's ID, which is the name of the folder it wrote
  u32 + bytes  the scenario the run played, as pack:name
  u32 + bytes  the kind of failure: "invariant", "claim" or "error"
  i64    the tick the failure happened in
  u32 + bytes  the rule, the claim's selector or the system that failed
  u32 + bytes  where it was registered
  u32 + bytes  the module it belongs to
  u32 + bytes  what the failure said
  i64    how many lines the run's log held in all, of which the bundle carries the last
  i32    how often the run checked its rules: 0 never, n every nth tick
  i64    how many ticks the run played, the last of them the tick the failure is in
then chunks to the end of the file, each
  u8     kind: 1 a stretch of the replay, 2 a stretch of the snapshot, 3 one log line,
         4 one checkpoint, 5 the difference a re-simulation found
  u32 + bytes  the chunk's bytes
```

The failure's kind is a string and not a closed set, so a later kind of failure needs no new format. The
three names a kind has - the rule, its source and its module - are empty where the kind has none.

The check interval and the tick count are in the head because a replay records neither, and a playback
needs both to meet the same failure: one that checks oftener than the run did breaks a rule at a tick the run
got past, one that never checks breaks none at all, and a claim about a tick the run never reached is only
recognisable from how far the run got. `econ replay` of a bundle reads them and plays the run back exactly as
it ran.

A replay chunk carries a stretch of the run's own `replay.erpl`, and the replay chunks of a bundle, joined in
the order they appear, are that file byte for byte: one reader reads both. A snapshot chunk carries a
stretch of the world snapshot of the tick before the failure, written the way a save writes one, so the
snapshot chunks joined in order are the bytes a saved world reads from. A log chunk carries one line of the
run's log without its newline, in the order the run wrote them; the scenario's `bundleLogLines` setting is
how many the bundle keeps, the last of them, and the head's count says how many there were. A checkpoint
chunk carries an `i64` tick and the `u64` state hash the run recorded for it, one chunk a checkpoint, in tick
order. A difference chunk carries an `i64` tick and two `u64` hashes, the run's then the re-simulation's, and
is written only where they parted.

The writer copies the replay and the snapshot at 256 KiB a chunk, a size of its own and not the caller's, so
every bundle of this format carries them the same way. A bundle with no snapshot chunk carries no world, which a
reader has to allow for: its replay, its log and its trail are still there, and the replay is a world a
reader can play itself.

## A later section

A chunk says its kind and its length before its own bytes, so a reader steps over a kind it does not know. A
later build may add a kind - the run's metrics, a tick's events - and a build of this version reads such a
file and gets every part it does know. Only a change that breaks a reader of this version raises the format
version, and then this build refuses the file, naming its version and the one the build reads.

## Reading one

`Economicon.Persistence.FailureBundle.ReadFrom` reads a bundle back: its versions, the run and the scenario,
the failure, the replay as one span for `Replay.ReadFrom`, the snapshot as a `SavedWorld`, the log lines with
the total, the hash trail and the difference. A bundle comes out of a bug report, which is untrusted input
however it was made (design section 8). Every number is read with `Economicon.Core`'s bounds-checked
`ByteReader`, and anything else - the wrong four opening bytes, a version this build does not read, a chunk
longer than the file, a chunk cut short, bytes after the last chunk that cannot open a chunk of their own -
is a `ByteFormatException` naming the byte it was refused at, never another exception and never a crash.

The sizes it accepts are the caller's, in a `FailureBundleReadLimits` it passes in, never constants of this
build. There are four, with the defaults a game gets:

| Limit | Default | What it bounds |
|-------|---------|----------------|
| `MaxBundleBytes` | 256 MiB | The whole file, counted as the bytes arrive, so a stream that reports its length wrongly gets no byte past it. A bundle carries a whole replay (64 MiB) and a compressed snapshot beside it, and this leaves room for both at their largest |
| `MaxChunkBytes` | 4 MiB | How many bytes one chunk may carry, which is also the longest log line a bundle may hold |
| `MaxSnapshotBytes` | 150 MB | How many bytes the snapshot may come to once uncompressed, the number a save is read under |
| `MaxTextBytes` | 64 KiB | How long the run's ID, the scenario and the failure's names and message may each be |

Nothing else needs a number: the log lines, the hash trail and the replay are all read out of the file's own
bytes, so none can come to more than the file was allowed to be. The snapshot is the one part that can come
to more than the bytes that carry it, because it is compressed, which is why it has a number of its own.

## Playing one back

`econ replay <bundle>` plays the bundled failure back. The verb takes a replay or a bundle at the same place
and tells them apart by the four bytes the file opens with, so nothing on the command line says which it was
handed. It rebuilds the world from the replay chunks, not from the snapshot: the snapshot is there to be
looked at, and a playback that starts where the run started re-checks every rule and compares every
checkpoint the trail holds on the way. The head's check interval and tick count make the playback check its
rules as the run did and stop where the run stopped.

The answer, as `--json` prints it, opens with `matched`: whether the failure that came back is the failure the
bundle records. Where it is not, `differed` says what came back instead, in one line, and the rest of the
answer is the failure actually met. The exit codes are the verb's own:

| Exit | When |
|------|------|
| 1 | The bundled failure came back, or it did not come back the same way: either is a run that did not hold |
| 2 | The bundle was refused: it is not a bundle, it is of another format version, it is cut short or over the caller's limit, or it was recorded on another engine version or another module list, which means nothing here |
| 3 | The bundled engine error came back as it was recorded |

A refusal names the file and the byte it was refused at, and with `--json` a bundle recorded elsewhere prints
the same fields a refused replay does: `what`, `recorded` and `here`. No bundle, however damaged, leaves 0
behind.

## What it promises

- **A run that holds pays nothing.** No snapshot is taken, no world is played again, and no file is written.
- **A run that fails plays its ticks again exactly once**, and the report says so.
- **The world in the bundle is the world the failing tick was handed.** In a run hashed every tick it is the
  state the run's own trail holds for the tick before the failure.
- **A bundle that does not reproduce the run says so**, with both hashes, and leaves the run's exit code
  alone.
