# Progress

## Orchestrator note (2026-12-22): what this builds on, and lanes beside it
**What this builds on.** `m6-mod-loader` is finished and reviewed, and this branch already holds it (73709adf) while
its merge to `main` waits on CI. Its summary (`work/m6-mod-loader/summary.md`) says where the loaded bytes stay in
hand for this goal. Merge `main` in once the loader is there, not before.

**Owner, 2026-12-22: do not stop on an open choice.** Take the option you would recommend, log it in questions.md
as an assumption headed "Owner review:", and keep going. The guardrails (never weaken a check, budget or test;
process files) still stand. Commits and pull requests carry no attribution lines.

**Performance.** This goal has no budget; report the load-time hashing cost and leave `econ bench` suites alone.
Another lane may be recording frame timings.

**Who owns what, so the lanes do not collide:**
- `m6-mod-sdk` (finished, merging next) owns the SDK package and its pack layout. `m5-widgets` owns the widget
  files. `m4-frame-bench` owns the presentation bench. `m4-sample-ci` is editing the CI workflow file: if the
  fingerprint comparison on CI needs a change there, do that task last, after merging `main`.
- `m7-idle-rules` owns the idle sample.
- Two heavy checks at once have caused a false red: before `check.ps1 -Full`, look for another one running and wait.
  If a timing limit fails while the PC is busy, re-run alone before treating it as a fault. Never loosen it.

## 2026-12-22, plan-goal: planned 7 tasks

Seven tasks, in the order each builds on the last: the hash itself and the loader surface that carries it
(T1), the fingerprint part and its difference text (T2), then the three formats that compare fingerprints -
saves (T3), replays and session claims (T4) - the single-machine report (T5), the CLI and run report output
(T6), and last the committed code pack with CI's cross-machine comparison (T7).

**What the code already gives this goal.** `PackAssemblyResult.Bytes` holds the exact bytes each assembly was
loaded from, kept for this goal by `m6-mod-loader` (T9 there). A pack's private libraries are read eagerly in
`PackCodeSet.CannotBeBuiltOn`, in reference order, before the host closes its packs - so every byte the hash
needs is in hand at load, in an order that is the same on every machine. `PackAssemblies.Take` is the one
place a file's bytes become an assembly, which is where a hash per loaded path can be taken once.

**Why the risk sits in T1 and T7.** Two risks could stop the goal. The first is whether the loaded bytes of a
pack's private libraries can be gathered deterministically at all; they can (above), so it is proved inside T1
rather than as a spike. The second is cross-machine equality: `quality/Economicon.props` sets `Deterministic`
but no `PathMap`, so two machines' builds of one mod are not expected to be byte-identical. T7 therefore opens
with the decision record for how CI compares a code pack across Windows, Linux and macOS, and it is the last
task because `m4-sample-ci` owns the workflow file (orchestrator note) and `.github/` is touched only there.

**Nothing moves without code mods.** Every existing fingerprint number must survive, so the code part has to
fold into `ContentFingerprint.Value` only where a code pack exists. That is T2's first acceptance criterion,
read off the goldens and recorded sample fingerprints rather than asserted in prose.

**Files the tasks change that are the agent's with a reason**, each to be given its one line in this log when
it happens: `.verified.*` goldens for the `econ content code`, run report and validate shapes (T5, T6),
`PublicAPI.Unshipped.txt` for the new fingerprint surface (T1, T2), `Economicon.slnx` and
`.github/macos-gate.slnf` for the second build of the stand-in mod (T1), `CommittedPackTests`' load order for
the new committed pack (T7), and `.github/` for the fingerprint comparison (T7 only). No process file is
needed by any task.

**Still open, decided inside its task:** whether `econ content validate` loads a code pack's assembly bytes so
its fingerprint matches a run's (T6) - it reverses part of `m6-mod-loader`'s A2, which held that code is shown
by `econ content code` alone; and how the save and replay heads carry the part while older files still read
(T3, T4).

**Gate note (planning session).** The fast check came back red before this plan was committed, on two
`SampleScene.Run.Tests` failures that nothing in this goal touches: an earlier interrupted run had left the
sample packs under that assembly's build output renamed to `samples-aside`, which is what
`SampleSceneFailureTests` does for the length of one test and restores in its `finally`. With the folder still
aside, that test's own `Directory.Move` is refused and every other run in the assembly loads no pack. Renaming
it back made the check green in 102.5s with no source change. A follow-up, not a task: the fixture leaves the
packs aside whenever its process is killed mid-test, and nothing puts them back on the next run.

## 2026-12-23, T1: a pack's loaded assemblies are hashed where their bytes are

Every file of a code pack whose bytes became an assembly is now hashed at the moment it is loaded, and a load
reports the list per pack. `PackAssemblies` keeps the hash beside the assembly it took (`_hashed`, one entry
per path, filled in the one place bytes become an assembly), `PackCodeSet.HashedIn` hands a pack's list out
sorted by path, and `LoadedCode.Of` fills `CodePack.Hashed` after the whole set has loaded - never pack by
pack, because a later pack built on an earlier pack's private library has that library read into the earlier
pack's context when the later one loads. New public surface: `HashedAssembly(string Path, ulong Hash)` and
`CodePack.Hashed`.

**Evidence.** `pwsh -NoProfile -File scripts/check.ps1` GREEN in 123.6s (build 55.5s, fast tests 62.5s, guard
scan 5.4s). New tests, all in `Economicon.Mods.Tests.CodeHashTests`:
`Of_APackCarryingCode_HashesTheBytesOfEveryAssemblyItLoaded`,
`Of_TwoPacksCarryingTwoBuildsOfOneMod_HashesThemDifferently`,
`Of_OnePackAsAFolderAndAsAZip_HashesBothTheSame`,
`Of_APackWhosePrivateLibraryItsCodeNeeds_HashesTheLibraryToo`,
`Of_TwoPacksShippingTwoBuildsOfOneLibrary_HashesEachPacksOwnBuild`,
`Of_APackNamingAPresentationAssembly_LeavesItOutOfTheHashedList`,
`Of_APackCarryingNoCode_HasNoPartAtAll`. Mutation check: hashing the path instead of the bytes fails exactly
the two tests that tell two builds apart, and nothing else - so those two are what carries the task.
`LoadedSystemAllocationTests.Advance_OfAWorldHoldingASystemLoadedFromAPackFolder_AllocatesNothingPerTick` was
extended rather than duplicated: it now also asserts the pack's code was hashed, so the 10,000 measured ticks
that allocate zero bytes are ticks of a world whose pack carries a hashed assembly. **Looked at:**
`econ content code <pack> --json` over a hand-built folder pack carrying `TestMod.Shelf`, which still lists
the pack, its assembly, its tier and `loaded: true` with the hashing in the load path. The hashes themselves
are not printed yet; that is T6.

### Decision: which hash, and what shape a pack's code part has (T1, 2026-12-23)
**Options:**
- *XXH3 through the engine's own `StateHash.Of`* (`System.IO.Hashing.XxHash3.HashToUInt64`). The .NET page
  describes the class as "Provides an implementation of the XXH3 hash algorithm for generating a 64-bit hash"
  and offers `HashToUInt64(ReadOnlySpan<byte>, long)`, so a span of bytes already in memory is hashed without
  a copy. The spec's introduction guarantees "a given variant shall produce exactly the same output,
  irrespective of the cpu / os used" and that "the result remains identical whatever the endianness and width
  of the cpu is"; XXH3 itself "reads it using little-endian convention" when it ingests multi-byte values.
  The spec is open that it "is labeled non-cryptographic, and is not meant to avoid intentional collisions".
  It is what `ContentFingerprint`, `WorldStateHashes` and every store hash in the engine already use, so one
  more 64-bit number folds into the fingerprint with no new concept and no new package.
- *SHA-256* (`System.Security.Cryptography.SHA256.HashData`). "Computes the hash of data using the SHA-256
  algorithm", with a span overload that writes into a caller's buffer; "The SHA-256 algorithm always produces
  a 256-bit hash, or 32 bytes". Neither page states throughput. Thirty-two bytes per assembly would have to be
  folded down to a `ulong` to reach `ContentFingerprint.Value` anyway, so its extra width buys nothing the
  comparison can use, and what it would buy - resistance to a deliberately collided build - is out of this
  goal's scope: goal.md puts "signing or trust (the hash identifies code, it does not vouch for it)" out.
- Sources: https://learn.microsoft.com/en-us/dotnet/api/system.io.hashing.xxhash3 ,
  https://github.com/Cyan4973/xxHash/blob/dev/doc/xxhash_spec.md ,
  https://learn.microsoft.com/en-us/dotnet/api/system.security.cryptography.sha256.hashdata
  (opened this session). The .NET page makes no cross-platform claim of its own; the spec's guarantee is the
  evidence for the same number on every machine, and T7 checks it on Windows, Linux and macOS rather than
  taking it on trust.

**Chosen:** XXH3 through `StateHash.Of`, and the part shaped as one `HashedAssembly(Path, Hash)` per loaded
file, sorted by path inside each pack. Determinism: the spec's cross-cpu guarantee plus a sort that depends
on neither the file system's listing order nor which thread asked for a file first. Zero allocation: the hash
is taken once per file at load, from a span of bytes already in hand, and nothing re-hashes per tick.
AOT: no new package, and a native build refuses a pack carrying code before any of this is reached.
Moddability: a modder gets it by rebuilding, and sees the file path he recognises beside each number.
The part is a list, not one folded number, because T2's difference text has to name the file that moved.

**What it cost, measured** (this PC, Windows 11, Debug engine build, Release measurement program, other
programs using a third of the machine - the owner games while agents work): hashing the 5,120 bytes of a
one-assembly pack settled at **0.14 us** on a quiet core (37.9 GB/s) and 2.2 to 4.2 us while the machine was
busy, against **77 to 152 ms** for `PackSet.Open` plus `LoadedCode.Of` of that same pack in a fresh process -
so under a twenty-thousandth of the load it sits inside, worst case. Over all eleven stand-in mod assemblies
(174,080 bytes) one pass settled at 3.4 us. A first-pass figure of ~2.5 ms is the runtime tiering up
`XxHash3` once per process, not a per-assembly cost. The measurement program was a throwaway in `tmp/`,
deleted after; it folds each hash into a sink, because a first version that discarded the result measured a
call the JIT had deleted and read twenty times too fast.

**Files changed with a reason** (each a "Notes for review" line):
- `src/Economicon.Mods/PublicAPI.Unshipped.txt`: declares `HashedAssembly` and `CodePack.Hashed`, the surface
  this task adds.
- `.github/macos-gate.slnf`: the filter must hold every project of the solution
  (`GateSolutionTests.MacGateFilter_HoldsEveryProjectOfTheSolution_ButTheTestsThatNeedAGpuDevice`), so the two
  new stand-in mod projects go in it as they go into `Economicon.slnx`.
- `tests/Economicon.Quality.Tests/PresentationArchitectureTests.cs`: the list of simulation assemblies held
  apart from presentation is written out on purpose, so a new one goes unchecked unless it is added; the two
  new stand-in mods are simulation assemblies.
- `tests/Economicon.Mods.Tests/LoadedSystemAllocationTests.cs`: one assertion added, no expectation loosened.

**The stand-in mod, built twice.** `testmods/TestMod.Rebuilt.One` and `.Two` both build `TestMod.Rebuilt.dll`
and both declare one module, `testrebuilt:count` 1.0.0; only a property's initializer differs. They follow
the `TestLibrary.One`/`.Two` pattern exactly, down to needing their own copy target
(`PutTheRebuiltStandInModsInFoldersOfTheirOwn`) because a destination named after the file would have the
second build overwrite the first.

**Follow-up, not a task:** `PackAssemblies.Hashed()` builds three arrays per pack to sort a handful of
entries. It runs once per pack at load and never on a tick, so it is not worth a sorted structure; if a pack
ever carried hundreds of libraries it would be.
