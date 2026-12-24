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

## 2026-12-23 - T2: the code part in the fingerprint and in its difference text

`ContentFingerprint` grew a fourth part, `Code`: one `FingerprintedCode(PackId, Path, Hash)` per assembly a
pack of the run brought, held by pack, then file, then hash (`FingerprintedCode.CompareTo`, all three compared
ordinally). `ValueOf` writes a `code <pack> <path> 0x...` line per entry between the modules and the content
hash, so an empty part writes nothing and a run without code mods hashes exactly the bytes it hashed before -
which is what the two pinned fingerprints in the goldens (`0x870B98A4495C5AB3`, `0x2E3C2E0D486B35BD`) say,
unedited. `WithItsParts()` names the part only where there is code (questions.md, A1). The comparison walks
packs, modules, code, then the content hash: a rebuilt mod usually carries edited defs too, and the rebuild is
the thing its player did, so that is what the refusal names. `ContentDifference.ThePackCode` is the new part
name. The walk first reports a pack that brought code on one side alone ("the code of pack 'x'" against "no
code from pack 'x'"), then merges the two lists by pack and file, so one added code pack reads as that pack
and not as every file after it moving.

`LoadedCode.Fingerprinted` turns a load into that part, and `econ run` carries it: `ScenarioCode.AddedTo` now
hands back the hashes beside the catalog it built from the same load, `ScenarioModules` holds them,
`RunCommand` passes them to `ScenarioRun.Start`, and `ScenarioContent.LoadedFor` folds them into the number.
Every other caller of `ContentFingerprint.Of` passes an explicit empty list (questions.md, A2); the ones that
will fill it in carry a one-line comment naming the task that does (`econ content validate` and the run report
are T6, a peered start is T5, the save and replay formats are T3 and T4). `ReplayedRun.TheContentHere` takes
the host's own code part, since the packs and the content hash there are the host's too.

**Evidence.** `pwsh -NoProfile -File scripts/check.ps1` GREEN in 164.7s (build 69.8s, fast tests 86.5s, guard
scan 8.4s; other programs used 42% of the PC). New tests: nine in
`Economicon.Sim.Tests.ContentFingerprintPartsTests` -
`FirstDifferenceFrom_AModRebuiltUnderTheSameVersion_NamesThePackAndItsFileOnBothSides`,
`..._ACodePackTheOtherDidNotLoad_NamesThatPackAndNotTheFilesAfterIt`,
`..._ACodePackThisOneDidNotLoad_NamesItAsNoCodeHere`,
`..._AFileOnePackGainedWithinTheSamePack_NamesTheFileAndSaysTheOtherHasItNot`,
`..._TheCodeAndTheContentHashBothChanged_NamesTheCode`, `Of_TheCodeInAnotherOrder_IsTheSameFingerprint`,
`WithItsParts_AFingerprintOfAPackThatBroughtCode_NamesTheCodeBesideTheOtherParts`,
`WithItsParts_AFingerprintOfPacksThatBroughtNoCode_LeavesTheCodeOut`,
`Of_ACodePartAddedToTheSamePacksAndModules_IsADifferentNumber`; three in
`Economicon.Mods.Tests.CodeFingerprintTests` over real loads -
`Of_TwoLoadsOfOnePackRebuiltUnderTheSameVersion_AreDifferentFingerprints` (one pack ID under two folders, so
the pack lists and content hashes are equal and only the code moved),
`Of_TheCodePartOfALoadRebuiltFromItsPartsAlone_IsTheSameNumber`,
`Of_ALoadOfAPackCarryingNoCode_HasAnEmptyCodePart`; and one over the `econ run` path,
`Economicon.Cli.Tests.ScenarioModPackTests.Start_OfAScenarioWhosePackCarriesCode_TakesAFingerprintNamingThatPacksAssembly`.
Mutation check: making `ScenarioCode` hand back an empty list instead of `code.Fingerprinted` fails exactly
that last test, so it is what carries the wiring.

**Looked at.** Two pack folders built by hand in `tmp/`, each carrying one of the two builds of the stand-in
rebuilt mod under one pack ID and one module version, run through `dotnet run --project src/Economicon.Cli --
run <scenario>`: both ran ("Ran 'test:code-fingerprint-look': 2 of 2 ticks of 1 systems, seed 7. Pass."), and
a save made with one build loaded back into a run of the same build ("Save made with 1 pack: testrebuilt
1.0.0") - so nothing of this task refuses a run or a save that should load. The run's own number is not
printed anywhere yet: the run report holds no fingerprint field and the replay head records only the packs,
the modules and the content hash, so `econ replay` prints `0x4A61505D5FF3F01B (packs: 'testrebuilt' 1.0.0;
modules: 'testrebuilt:count' 1.0.0; content 0x7A99888859D714EF)` for both builds. Making the number a reader
can see carry the code is T6 (the run report and `econ content`) and T3/T4 (the save and replay formats).

### Decision: where the code part sits, and in what order it is compared (T2, 2026-12-23)
**Options:**
- *A flat list of (pack, file, hash), sorted.* Keeps `FingerprintedCode` a `record struct` whose value
  equality works, so the comparison can be one merge walk like the module list's, and a difference can name
  both the pack and the file. The sort makes the number independent of the packs' load order, which the pack
  list already carries.
- *A list per pack (`FingerprintedPack` gaining its assemblies).* Reads closer to how a player thinks about
  it, but an `ImmutableArray` field inside a record struct compares by reference, which would silently break
  `Packs[at] != other.Packs[at]` - the comparison the pack part already does
  (`ContentFingerprint.Differences.cs`).
- *One folded hash per code pack.* Smallest part, and the difference could still name the pack; but it could
  not name the file, which T2's own acceptance asks for, and T1 already shaped the load's output as a file
  list for that reason (progress.md, T1 decision).
**Sources:** the repo itself - `ContentFingerprint.ById` and `TheModuleDifferenceFrom` are the merge walk this
copies, `ThePackOutOfPlaceIn` is the reference-equality comparison a nested array would break, and T1's
decision record above is where the file list came from. No external source: this is a layout inside one type,
and the engine's own two existing parts are the evidence.
**Chosen:** the flat sorted list, compared after the modules and before the content hash. Determinism: the
order is a total order over (pack, file, hash) compared ordinally, so neither the file system's listing, nor
which thread read a file first, nor the order a save wrote its entries in can move the number. Zero
allocation: nothing here runs on a tick; `ContentFingerprintLoad`'s per-tick fingerprint has an empty part and
sorts nothing. Moddability: a modder reads his own file path beside the number. Readability: one more list
beside the two the type already holds, walked the same way.

**Why a `Comparison<T>` delegate was not used.** The first version sorted with
`Array.Sort(sorted, static (one, other) => ...)`, which made the compiler cache the delegate in a static field
and turned `SimStaticStateTests.EconomiconSim_HoldsNoStaticStateAWorldCouldReachOrChange` red - a static field
is shared by every world in the process (.claude/rules/determinism.md). `FingerprintedCode` implements
`IComparable<FingerprintedCode>` instead and `Array.Sort(sorted)` needs no delegate, which is what
`NamespacedId` already does, operators and all (CA1036 requires them).

**Files changed with a reason** (each a "Notes for review" line):
- `src/Economicon.Sim/PublicAPI.Unshipped.txt`: declares `FingerprintedCode`, `ContentFingerprint.Code`,
  `ContentDifference.ThePackCode` and the two `Of` overloads' new parameter - the surface this task adds.
- `src/Economicon.Mods/PublicAPI.Unshipped.txt`: declares `LoadedCode.Fingerprinted`, the one call that turns
  a load into the part.

No test expectation was loosened, removed or skipped; 29 call sites gained an explicit `[]` argument
(questions.md, A2), and `ContentFingerprint.cs` was split at 513 lines (the guard's limit is 400) into itself
and `ContentFingerprint.Differences.cs`, which holds the whole comparison and nothing else.

**Follow-up, not a task:** a hot reload of a world whose packs brought code loses the code part -
`ReloadPreparation` fingerprints the reloaded content with an empty one, and nothing threads the running
world's code through to it. No task of this goal reaches it (`econ`'s reload paths run on worlds with no code
pack), and the fix is one field on `ReloadPreparation` set where it is constructed.

## 2026-12-23 - T3: Record the code part in saves and say what changed when a mod was rebuilt

A save's head now carries the code its packs brought, and a run that loads a save says which pack's code is
not the code the save was made with. `SaveWriter` writes the part after the pack list and `SaveMetadata`
reads it back into the fingerprint, so a save's number is the number its run took and a save browser names
the mod code a save needs before a byte of its world is read. `ContentFingerprint.TheCodeDifferenceFrom` is
now public (it was the private step of `FirstDifferenceFrom`): the CLI needs the code difference on its own,
because a pack the save had and this run has not would otherwise hide a rebuilt mod behind a pack-list
difference. `econ run` prints one line from it when a loaded save's code differs.

Nothing refuses a rebuilt mod: the engine's existing rule refuses a save for a module the world has not got,
or has at another version, and a mod rebuilt under its old version is neither (questions.md, A3, an "Owner
review:" entry).

**Evidence.** `pwsh -NoProfile -File scripts/check.ps1` GREEN in 141.7s (build 16.7s, fast tests 106.3s,
guard scan 18.6s; other programs used 43% of the PC). New tests, all in
`Economicon.Persistence.Tests.SaveContentTests`:
`ReadMetadata_OfASaveWrittenOverPacksThatBroughtCode_NamesEveryAssemblyWithTheHashItWasLoadedFrom`,
`ReadMetadata_OfASaveOverPacksThatBroughtNoCode_IsOfTheFormatVersionFromBeforeTheCodePart`,
`Load_OfASaveWhoseModWasRebuiltUnderTheSameVersion_LoadsTheWorldAndNamesThePackWhoseCodeChanged`,
`Load_OfASaveWhoseCodeModIsGone_IsRefusedByTheModuleListNamingTheModuleTheWorldHasNot`,
`ReadMetadata_OfASaveNamingMoreCodeFilesThanTheCallerAllows_IsRefusedNamingTheLimit`.
Mutation checks: writing version 2 for every save that names content fails
`..._IsOfTheFormatVersionFromBeforeTheCodePart` and three older fingerprint tests; a writer that carries no
code at all (the file as `main` has it) fails the four code tests above and the limit test. The golden
`Save.Bytes.verified.txt` and every other save fixture passed unedited, which is the *Nothing moves without
code mods* item: a save of packs that brought no code is byte for byte the save this repo wrote before.

**Looked at.** Two pack folders under one pack ID and one module version, each carrying one of the two builds
of the stand-in rebuilt mod, run through `dotnet run --project src/Economicon.Cli -- run <scenario>`:

- a save made with build one has `02` as its version byte, and a save of a scenario with no pack has `01`;
- loading that save into a run of build one prints nothing beyond "Save made with 1 pack: testrebuilt 1.0.0";
- loading it into a run of build two runs to Pass and prints "The mod code changed since the save was made:
  pack 'testrebuilt' file 'code/TestMod.Rebuilt.dll' 0x0A77196A8F3F31F7 in the save, pack 'testrebuilt' file
  'code/TestMod.Rebuilt.dll' 0x8899459E4853F7C3 in this run";
- loading it into a run that does not name the mod's module at all is refused with the list that was always
  there: "The save is not of this world's modules: 'testrebuilt:count' 1.0.0 is in the save and not in this
  world; 'diag:load' 1.0.0 is in this world and not in the save."

### Decision: how a save carries the code part while every save written before it still reads (T3, 2026-12-23)
**Options:**
- *A new chunk kind beside the snapshot's and the session's.* The format already says a reader steps over a
  kind it does not know, so no version moves and a save with no code is unchanged. But the code would then
  sit behind the head, and `SaveReader.ReadMetadata` - the call a save browser lists a folder with, and the
  call that builds `SaveMetadata.Content` - reads the head and stops. A browser would report a fingerprint
  that says no code was loaded for a save made entirely of code mods, which is a wrong number in the one type
  whose job is to be exactly right.
- *The head, with the format version raised to 2 for every save.* Identity stays in the head, where the
  format's own promise puts it ("identity comes first"). But the version byte is the fifth byte of every
  save, so every save of a game with no code mods would be written differently than before, against this
  task's own second item and the goal's *Nothing moves without code mods*.
- *The head, written at the lowest version that can hold the save (chosen).* Version 1 when the packs brought
  no code, which is that save in every byte, and version 2 when they did; this build reads both.

**Sources:** PKWARE's ZIP APPNOTE 6.3.11, section 4.4.3.1, "version needed to extract": "This value is based
on the specific format features a ZIP program MUST support to be able to extract the file", with "If multiple
features are applied to a file, the minimum version MUST be set to the feature having the highest value", and
the table of 4.4.3.2 giving feature-dependent values ("1.0 - Default value", "4.5 - File uses ZIP64 format
extensions") - https://pkware.cachefly.net/webdocs/casestudies/APPNOTE.TXT. The rejected chunk option is
PNG's rule for the same problem, which works because a PNG decoder may ignore what it does not know: "A
decoder encountering an unknown chunk in which the ancillary bit is 1 can safely ignore the chunk and proceed
to display the image" - http://www.libpng.org/pub/png/spec/1.2/PNG-Structure.html, section 3.3. A save's code
part is not ignorable in that way: the fingerprint it belongs to is what a replay and a session start refuse
on.

**Chosen:** the head, at the lowest version that can hold the save. It is the only one of the three that
keeps both of this task's first two items: identity stays in bytes a reader refuses on without reading the
world, and a save of a game with no code mods keeps its bytes. What it costs is that a build of the format
version before this one refuses a save carrying code, which is right - it could not tell one build of a mod
from another - and one more branch in the reader. To change it later: the reader's version check and the
writer's choice of byte, with every save written at version 2 refused by a build that dropped the branch.

**Files changed with a reason** (each a "Notes for review" line):
- `src/Economicon.Sim/PublicAPI.Unshipped.txt` declares `ContentFingerprint.TheCodeDifferenceFrom`, the code
  comparison on its own, which `econ run` needs to name a rebuilt mod whatever else differs.
- `src/Economicon.Persistence/PublicAPI.Unshipped.txt` declares `SaveReadLimits.MaxCodeFiles` and moves
  `SaveWriter.Format` to 2.

Two test expectations were changed, both because this task changes exactly that behaviour: the two
assertions that a save's head is written at `SaveWriter.Format` (`SaveTests` and `SaveReaderTests`) now
expect `SaveFormat.VersionBeforeCode`, which is what a save of no content is written at. No test was removed,
skipped or loosened.

**Follow-ups, not tasks:**
- The printed line has no counterpart in `report.json` or `econ run --json`; the run report's code hashes are
  T6, which is where that field belongs.
- The end-to-end proof of the printed line through a pack folder in the test suite is T7's: the CLI test
  project does not build the two builds of the rebuilt mod, and wiring that in would duplicate the committed
  pack folder T7 is for. T3's own proof of it is the run above, by hand.
- `SayWhetherTheSavesCodeChanged` asks only about the code part, so a run whose pack list also moved still
  names the rebuilt mod; the pack difference is already the two pack lines above it.

## 2026-12-23 - T4: Refuse a replay and a session start whose code differs

A replay's head and a session start claim now carry the code their packs brought, so the two checks that
hold a run to the content it was recorded or started on hold it to the build of each mod as well.

**The replay.** `ReplayWriter` writes the code part right after the pack list and before the content hash,
and `Replay` reads it back into the fingerprint; `ReplayedRun.TheContentHere` already took the host's
`Code`, so the refusal came for free once the file carried the part. A replay whose packs brought no code
is written at `ReplayFormat.VersionBeforeCode` (3) and is that replay in every byte; one that carries code
is written at version 4, and this build reads both. That follows T3's decision for the save, for the same
reason and with the same sources (see its record above): the head is positional, so a reader of version 3
would take the count of files for the first bytes of the content hash, and raising the version for every
replay would move the fifth byte of a run with no code mods, against *Nothing moves without code mods*.
`ReplayReadLimits.MaxCodeFiles` bounds the part at 1,024, as a save's does.

**The claim.** `SessionStartClaim` writes the code part after the module list; the bounded reader reads it
under `MostCodeFiles` (256) and a path length of `ContentLimits.MaxPathLength`, and refuses a count past
that, a pack ID that is not one, a path longer than a pack allows, and anything that runs past
`MostBytes`, each as it already refused a bad pack or module. The largest claim a peer may send is now
120,853 bytes against the 163,853 a default session's transport carries, which the claim's own test pins.
256 rather than the 1,024 a save and a replay allow, because a claim has to fit one message
(questions.md, A4). A game that loaded more is refused where the claim is written, not where it is read.

`Replay.cs` passed the guard's 400-line limit once the code reader was in it, so the head reading
(the version check, the opening bytes, the modules, the content, the code, the world inputs) moved to
`Replay.Head.cs` and the chunk reading stayed; nothing changed but which file holds it.

**Evidence.** `pwsh -NoProfile -File scripts/check.ps1` GREEN in 224.6s (build 115.2s, fast tests 98.4s,
guard scan 11.0s; other programs used 45% of the PC). New tests:
`ReplayContentTests.ReadFrom_ARecordingOverAPackThatBroughtCode_ReadsBackEveryAssemblyWithTheHashItWasLoadedFrom`,
`ReplayContentTests.ReadFrom_ARecordingOverPacksThatBroughtNoCode_IsOfTheFormatVersionFromBeforeTheCodePart`,
`ReplayContentTests.Of_ARecordingOfAModRebuiltSince_PlayedBackOnTheOtherBuild_RefusesNamingThePackAndBothHashes`,
`BadReplayTests.ReadFrom_OfAReplayNamingMoreCodeFilesThanTheCallersLimit_IsRefusedNamingTheLimitAndTheCode`,
`SessionStartClaimTests.Read_AClaimOfAPeerWhosePacksBroughtCode_ReadsBackEveryAssemblyWithTheHashItWasLoadedFrom`,
`SessionStartClaimTests.Read_AClaimWhoseCodeCountWasChanged_RefusesItNamingThePeerAndTheTick`,
`SessionStartClaimTests.Read_AClaimWhoseCodeNamesAPackIdThatIsNotOne_RefusesItNamingThePeerAndTheTick`,
`SessionStartClaimTests.Read_AClaimWhoseCodePathIsLongerThanAPackAllows_RefusesItNamingThePeerAndTheTick`,
`SessionStartCheckTests.Build_APeerRunningAnotherBuildOfAModsCode_RefusesTheGroupNamingTheModAndBothHashes`.
`Replays.Shapes` gained a replay recorded over packs that brought code, so every replay fuzz case now
damages that shape too. Mutation checks: a writer that always writes the newest version fails
`..._IsOfTheFormatVersionFromBeforeTheCodePart`; a writer that carries no code at all fails the three code
tests above and the limit test; a claim writer that writes no code part fails the four claim tests and the
two-peer refusal. The golden `Replay.Bytes.verified.txt`, `Replay.SnapshotBytes.verified.txt` and every
other replay fixture passed unedited, which is the *Nothing moves without code mods* item.

**Looked at.** Two pack folders under one pack ID, one module version and one file name, each holding one
of the two builds of the stand-in rebuilt mod, run through
`dotnet run --project src/Economicon.Cli -- run <scenario>`:

- the replay of a run over build one has `04` as its version byte and carries
  `code/TestMod.Rebuilt.dll 0xF12D43DBA943A373` in its head; the replay of the same scenario over build two
  carries `0x008B68DD2C8F9934` for the same pack, version, module and file name;
- the replay of `scenarios/core-load.json`, which names no pack, has `03` as its version byte;
- `econ run <scenario> --peers 2` over the code pack starts and runs: "Compared 5 checkpoints of every
  peer's state: they agree", so a claim that carries the code part still fits one message of a default
  session and no peer is refused for having loaded the same code as the other.

**A new task, T8.** `econ replay --pack <folder>` cannot play a code pack's recording back: the catalog it
plays on is `ModuleCatalog.OfTheEngine` and `NamedPacks.Read` loads no pack code at all, so the playback
has neither the mod's module nor its code. `econ run` is the one verb that loads a pack's assembly
(`ScenarioCode`). Before this task that showed up as a module the catalog has not; now the content
fingerprint refuses first, with "It records the code of pack 'testrebuilt', and the playback has no code
from pack 'testrebuilt'" - the right refusal for what the CLI gathered, and the wrong thing to tell a
player. It earns a task rather than a follow-up because the goal's last *Done when* item is a test mod
proving each item through a pack folder, and the replay item cannot be proved that way until the verb loads
the code. T8 is after T7 in the plan, whose own items are content, run, save and CI.

**Files changed with a reason** (each a "Notes for review" line):
- `src/Economicon.Persistence/PublicAPI.Unshipped.txt` declares `ReplayReadLimits.MaxCodeFiles` and moves
  `ReplayWriter.Format` to 4, the newest version this build writes.

One test expectation was changed, because this task changes exactly that behaviour: the assertion in
`ReplayTests.ReadFrom_OfTheReplayOfARun_GivesBackEveryPartAsItWasRecorded` that a replay's head is written
at `ReplayWriter.Format` now expects `ReplayFormat.VersionBeforeCode`, which is what a recording of a run
that read no pack is written at. No test was removed, skipped or loosened.

**Follow-up, not a task:** a refused playback carries the code difference only inside the fingerprint parts
its message already prints; `econ replay --json` has no field of its own for it, which is where T6 puts the
code hashes.

## 2026-12-23 - T5: Refuse a loaded tier A mod's world for two peers and report it as single-machine

A mod of the authority tier now reaches a world through a pack's own code in the test suite, which is what
proves the two-peer refusal holds for a loaded mod and not only for one compiled in; and every run's report
says whether no two peers of a lockstep game could run its world, with the reason.

**The refusal was already right, and nothing had shown it.** `PeerGroup.RefuseWorldsRunningAnAuthorityTierSystem`
reads the tier off the assembly the system's type lives in (`World.GetSystemTier`), so it covers a mod's code
as it covers the engine's - but every test of it built the module from a compile-time reference
(`SessionStartCheckTests.Build_AWorldRunningAnAuthorityTierSystem_RefusesTheGroupNamingTheSystem`), and the
loader opens a pack's assembly into a context of its own. Had that context resolved `SimAssemblyAttribute` to
a type of its own, `GetCustomAttribute<SimAssemblyAttribute>()` would have answered null and two peers would
have started a world whose results hold on one machine alone. `LoadedAuthorityModTests` is that case end to
end: a pack folder carrying the authority-tier stand-in mod, `econ run --peers 2` over it, the refusal naming
`authority:warming`. No engine code changed for it.

**The report.** `singleMachine` is a new section of `report.json`: `is` (whether a session start would refuse
the world), `why` (the first cause as a sentence, null where there is none) and `systems` (every
authority-tier system in the world's run order, by `pack:name`). `is` is true for either cause a start
refuses on, the tier of a system or a store of decimal numbers, so a world that is single-machine by what it
holds alone still says so; `why` names them in the order `PeerGroup` checks them, the tier before the store,
so the report and a refusal never disagree. `storesOfDecimalNumbers` beside it stays the list for the other
cause, so nothing is said twice. The section is written for every run, like the stores list, so no reader has
to tell a lockstep world from a report that predates the field. `RunReport.cs` passed the guard's 400-line
limit once it was in, so both sections moved to `RunReport.SingleMachine.cs` - what a report says about where
a run's results hold; nothing changed but which file holds it.

Chose a section of its own over a `tier` field on each entry of `systems`: a reader wants the verdict without
walking every system of a world of two hundred, and `systems` is in the format's list of what two runs of one
scenario may differ in (its times), where a result field does not belong.

**Evidence.** `pwsh -NoProfile -File scripts/check.ps1` GREEN in 78.8s (build 29.7s, fast tests 45.0s, guard
scan 4.1s; other programs used 18% of this PC). New tests:
`LoadedAuthorityModTests.Run_OfAPackWhoseCodeBringsAnAuthorityTierSystem_AsPeers_IsRefusedNamingTheModsSystem`,
`LoadedAuthorityModTests.Report_OfARunOfAPackWhoseCodeBringsAnAuthorityTierSystem_SaysItIsSingleMachine_NamingThatSystem`,
`RunReportTests.Report_OfARunOfAWorldOfDecimalStoresOnly_SaysItIsSingleMachine_NamingTheStoreAndNoSystem`,
`RunReportTests.Report_OfARunOfALockstepWorld_SaysItIsNotSingleMachine_WithNoReasonAndNoSystem`,
`DecimalLoadTests.Run_OfTheShippedDecimalScenario_SaysItIsSingleMachine_NamingItsAuthorityTierSystem` (the one
world of the repo that is single-machine twice over, which pins the order of the two causes).
`RunReportTests.WhatMayNotDiffer` gained `singleMachine`, so two runs of one scenario are compared on it.
Mutation checks: a report that always writes `is` false fails the three tests that expect it true; one that
never finds an authority-tier system fails the two that name a system and leaves the decimal-store one green,
which is what says the two causes are told apart; a `PeerGroup` whose tier check never matches fails the
two-peer refusal.

**Looked at.** A pack folder built by hand, carrying the authority-tier stand-in mod as `code/mod.dll` under
pack ID `authority`, run through `dotnet run --project src/Economicon.Cli -- run <scenario>`:

- the report of the run says `"is": true`, `"systems": ["authority:warming"]` and "The world runs system
  'authority:warming' of the authority tier: its results hold on one machine.", with
  `storesOfDecimalNumbers` empty - the tier alone, with nothing of the world's state decimal;
- the same scenario at `--peers 2 --json` exits 3 with `"what": "a system of the authority tier"` and
  `"found": "authority:warming"`, and the line a person reads names the system and the tier;
- `scenarios/core-load.json`, a lockstep world of 13 systems, reports `{"is": false, "why": null, "systems": []}`.

**File changed with a reason:**
- `tests/Economicon.Cli.Tests/Economicon.Cli.Tests.csproj` references the authority-tier stand-in mod with
  `ReferenceOutputAssembly="false"` and stages it under `authoritytier`, as it already does for the
  late-library mod: a copy beside the tests is one the pack's copy would never be read for, and then the
  tier a session read would say nothing about the assembly the loader opened. The guard lists no note for it.

**Follow-ups, not tasks:**
- `econ run` prints nothing about it for a person; neither does it print `storesOfDecimalNumbers`, so the
  printed summary stays as it was. A line there is worth a task only if the owner asks for one.
- `ScenarioPeers.Start` hands `ScenarioContent.LoadedFor` an empty code part though the catalog it is given
  does carry the modules a pack's code brought (`RunCommand` builds it with `ScenarioCode.AddedTo`), so a
  peered run's fingerprint omits the code it loaded. Every peer of a CLI run loads that code once, in one
  process, so no peer can differ from another and nothing is refused wrongly; the comment at
  `ScenarioPeers.cs:142` saying a peered run loads no pack code is stale. T7 is where the fingerprint of a
  run over a pack folder is proved.
- `GameHostTests.FaultStaysVisibleUntilStopAndJobsAreJoined` failed once at the start of this session on a
  1,000 ms driver join while other programs used 23% of the PC, and passed alone and in every later run of
  the whole fast suite. A timing flake under load, not this task's code.

## 2026-12-23 - T6: Print the code hashes from econ content and the run report

The two places an agent looks at a run without a window now say which build of which mod it was made with:
`econ content code` prints the hash of every file of a pack whose bytes became an assembly, and a run's
report lists the same thing per code pack beside what reading that code cost.

**`econ content code`.** Each code pack gained a second paged list, `hashed`: the files of that pack whose
bytes became an assembly, by path, each with `0x` and sixteen hexadecimal digits. It is the code part of the
fingerprint verbatim, which is why it is a list of its own rather than a field on each entry of `assemblies`:
`assemblies` answers what became of each assembly the manifest names, and `hashed` answers which bytes ran. A
private library a pack's code turned out to need is only in `hashed` (no manifest names it) and a presentation
assembly is only in `assemblies` (its file was never opened, so there are no bytes of it to hash). Both lists
page on the same `--limit` and `--skip` the verb already had.

Chose `0x{hash:X16}` over the sixteen lower-case digits `ReportJson.Hash` writes for a world hash: every
message about a fingerprint already writes a code hash that way (`ContentFingerprint.WithItsParts`), so a hash
read off a refusal and one read off this listing are the same word.

### Decision: where `econ content validate` gets the code it fingerprints (T6, 2026-12-23)
**Options:** (a) `LoadedCode.Of(packs)`, the load that opens and hashes a pack's assemblies and makes no
module - the code part is then exactly a run's, and the modules part stays the host's catalog; (b) that plus
`PackModules.Of(code)`, so the modules part holds the pack's own modules and the whole number equals a run's
for any host - at the cost of constructing one module of every mod's code to read its identity
(`PackModules.cs:108` calls `declaration.New()`), which is mod code running inside the verb that reports on
content *before* that happens; (c) keep printing no code part, which is the bug this goal is about.
**Sources:** `src/Economicon.Mods/LoadedCode.cs` ("Loads the simulation assemblies ... No module is made and
no declared type is resolved here") against `src/Economicon.Mods/PackModules.cs:100-110`; the line
work/m6-mod-loader drew, that a host lists a pack's code before a line of it runs
(`docs/formats/pack-code.md`, "What a host can see first"). Measured by hand: `econ content validate` over a
pack carrying a mod and its library prints `0x248CB6C02661BFBF` with the engine's own modules, and the run of
a scenario over the same pack records `0x540AC15AB9D5283D (packs: 'testlatelibrary' 1.0.0; modules:
'testlatelibrary:shelf' 1.0.0; code: 'testlatelibrary' 'code/TestLibrary.dll' 0x850B78EB460F7831,
'testlatelibrary' 'code/mod.dll' 0xF3959D6BEFB2A7B2; ...)` - the same two code hashes, and a modules part the
verb has no way to know without making a module.
**Chosen:** (a), recorded as A5. The code part of the number is a run's; a host whose catalog carries the
mod's module prints the run's whole number, which is what
`ContentValidate_APackCarryingAMod_PrintsTheValueTakenOverTheCodeThatPackLoaded` pins. The hashes themselves
are readable off `econ content code` either way, so nothing is hidden by the modules part staying the host's.
The code is loaded only where a fingerprint is taken, so a verb handed no def types opens no assembly.

**The run report.** `code` is a new field of the `run` section, beside `codeLoadNanoseconds`: one entry per
code pack, by pack, each with the files of that pack whose bytes became an assembly and the hash of each,
taken from the fingerprint the run's start took (`fingerprint.Code`), so the report and the replay's head can
never disagree. Written for every run and `[]` where its packs brought none, like the other sections T5 added,
so no reader has to tell a run with no mods from a report that predates the field. `RunReport.cs` passed the
guard's 400-line limit once it was in, so the section moved to `RunReport.Code.cs`; nothing changed but which
file holds it.

**Evidence.** `pwsh -NoProfile -File scripts/check.ps1` GREEN in 105.4s (build 36.5s, fast tests 63.4s, guard
scan 5.4s; other programs used 30% of this PC). New tests:
`ContentCodeTests.ContentCode_APackCarryingAModAndItsOwnLibrary_HashesEveryFileItsBytesBecameAnAssembly`,
`ContentCodeTests.ContentCode_APackWhoseScreensWereLeftAlone_HashesTheSimulationHalfAlone`,
`ContentCodeTests.ContentCode_WithoutJson_PrintsTheHashOfEveryFileItsBytesBecameAnAssembly`,
`ContentValidateFingerprintTests.ContentValidate_APackCarryingAMod_PrintsTheValueTakenOverTheCodeThatPackLoaded`,
`ScenarioModPackTests.Report_OfARunWhosePackCarriesAModAndItsLibrary_ListsBothFilesWithTheirHashes`,
`ScenarioModPackTests.Report_OfARunWhoseScenarioNamesNoPack_ListsNoCode`.
`RunReportTests.WhatMayNotDiffer` gained the `run.code` list, so two runs of one scenario are compared on it.
Mutation checks: a listing that leaves the hashed list out fails the three content tests; one that lists only
the manifest's assemblies fails the library test and leaves the screens one green, which is what says the two
lists are told apart; a validate that passes an empty code part fails the fingerprint test's second assertion;
a report that writes no `code` fails both report tests.

**Looked at.** A pack folder carrying the late-library stand-in mod as `code/mod.dll` with its library beside
it, under pack ID `testlatelibrary`, through `dotnet run --project src/Economicon.Cli --`:

- `content code <pack>` prints `1 assembly / code/mod.dll@simulation L loaded` and `2 hashed files /
  code/TestLibrary.dll 0x850B78EB460F7831 / code/mod.dll 0xF3959D6BEFB2A7B2`, and `--json` the same two under
  `code.shown[0].hashed` with `total` 2 and the default limit;
- `content validate <pack>` prints `fingerprint: 0x248CB6C02661BFBF` and no faults;
- `run <scenario>` over it writes `"code": [{"pack": "testlatelibrary", "assemblies": [{"path":
  "code/TestLibrary.dll", "hash": "0x850B78EB460F7831"}, {"path": "code/mod.dll", "hash":
  "0xF3959D6BEFB2A7B2"}]}]` beside `codeLoadNanoseconds` - the same two hashes the content verb printed, and
  the same two the replay of that run records.

**No golden changed.** The two shapes this task touched have no committed golden between them that holds a
code pack: `ContentValidate.SampleBasePack*.verified.txt` is of a pack that carries no code, and validate's
JSON gained no field (only the code verb lists the hashes), so both files passed unedited; the run report has
no golden. That is also the *Nothing moves without code mods* item holding for this task.

**One test fixture changed, with its reason.** `ContentCommandTests.ContentValidate_AWholePackSet_...` built a
zip pack whose manifest said it carried code and whose named assembly was a line of text; validate now loads
that code for its fingerprint, so the set has a fault. The pack carries the stand-in mod's real assembly
instead (`PackFolder.ZipCarrying`, new), which leaves the test testing what it is named for: the load order,
the reason for each place and the assemblies each pack names. No assertion was loosened and no test removed.
The behaviour change itself is A6.

**Follow-ups, not tasks:**
- `econ content validate --json` has no `code` field of its own in its fingerprint block; the hashes are under
  `econ content code`. A reader comparing two machines by the validate output alone compares the one number.
- `econ run` prints nothing about the code hashes for a person, as it prints nothing about the other two
  sections of the report; the printed summary stays as it was.

## 2026-12-23 - T7: Prove every item through a committed code pack folder and compare it across machines

The repo now holds a pack a player could have installed: `testmods/packs/testpack-rebuilt-code`, whose
`code/TestMod.Rebuilt.dll` is the first build of the stand-in rebuilt mod, committed as bytes. It loads
through `econ content code`, `econ content validate` and `econ run`, the committed-pack sweep places it in
the load order like any other pack, and CI compares the hash of its assembly between machines.

### Decision: how a pack carrying code gives one hash on Windows, Linux and macOS (T7, 2026-12-23)
**Options:**
- *Commit the assembly's bytes (chosen).* The same file on every machine, so the only thing a comparison can
  still find is a hash that is not of the bytes alone - which is the engine's half and the only half this
  goal is about. It costs one 5 KB binary in a public repo (its source is the mod project beside it, so the
  licence is met) and a fixture that has to be rebuilt by hand if the engine API it was built against moves.
- *Build the mod on each machine, with the build made reproducible.* Measured here: a default build of
  `testmods/TestMod.Rebuilt.One` carries
  `C:\Users\Trenton\source\repos\economicon--m6-code-fingerprint\testmods\TestMod.Rebuilt.One\obj\Debug\net10.0\TestMod.Rebuilt.pdb`
  in its own bytes - one machine's folder layout, so three machines could never agree. With
  `-p:DebugType=none` that string is gone (5,120 bytes against 5,632, no absolute path left in the file), so
  the option is not impossible; what is left is that the bytes then depend on the compiler, the reference
  assemblies and the build path, none of which this engine controls. CI would be testing the .NET SDK's
  reproducibility, and a red comparison would say nothing about the fingerprint.
- *Leave the comparison to packs of files alone,* which is the hole this task exists to close.

**Sources:** the experiment above, run in this session (`dotnet build testmods/TestMod.Rebuilt.One -c Debug`
against the same project with `-p:DebugType=none`, both scanned for printable strings); `PackCode.cs:50-59`,
where a build that cannot compile code at run time refuses a pack that carries any; `docs/formats/pack-code.md`
("A native build loads no mod code at all").
**Chosen:** commit the bytes, with the rebuild command and its reason in the pack's own README, and pin the
hash in a test (`CommittedCodePackTests`). The pinned hash is what a rebuilt fixture fails on first, and it
is also what proves the number is machine-independent on every machine the gate runs on, which is more than
a cross-machine comparison can say by itself. Nothing records the hash anywhere else, so a deliberate
rebuild costs one constant.

### Decision: where the code pack's fingerprint is compared in CI (T7, 2026-12-23)
**Options:** (a) a third line in the file every build writes - which the NativeAOT job cannot write at all:
the native build refuses a pack that carries code (`host-loads-no-code`), so `econ content validate` over it
exits 1 there and the step would fail, and a line it wrote differently would redden the comparison for a
reason that is not a disagreement; (b) a file of its own, written by every build that loads mod code and
compared over those machines (chosen); (c) no comparison, leaving the pinned hash as the only evidence.
**Sources:** `src/Economicon.Mods/PackCode.cs:50-59` and `docs/formats/pack-code.md`, *What the loader does*,
item 6; `.github/workflows/ci.yml`, the native build's own fingerprint step.
**Chosen:** (b). `sample-fingerprints.ps1` gained `-CodeOut`: given a file, it takes the code pack's line and
writes it there; not given one, it reads no pack that carries code at all, which is exactly what the native
build needs. `ci-machines.ps1` gained a `codetrails` output - one file per machine and none from the native
build - so the new comparison waits for the files that exist. To change it later: one producing step, one
upload, one download and one comparison, all beside their sample counterparts.

**What the line carries.** The whole fingerprint and its parts, as the sample lines do, and then the code
part spelled out per file: `code=testrebuilt/code/TestMod.Rebuilt.dll/0xB5AE85EE3F186417`. Without it a
machine that hashed the file differently would show up only as a different `value`, with the pack, module and
content-hash parts all equal and nothing in the line saying which part moved.

**Evidence.** `pwsh -NoProfile -File scripts/check.ps1` GREEN in 190.8s (build 124.5s, fast tests 61.0s, guard
scan 5.2s; other programs used 30% of this PC). New tests:
`CommittedCodePackTests.Code_OfTheCommittedCodePack_IsTheHashOfTheBytesCommitted` (fast),
`CommittedCodePackTests.ContentCode_OverTheCommittedCodePack_PrintsThatHash`,
`CommittedCodePackTests.Run_OfAScenarioNamingTheCommittedCodePack_PlaysItsModule_AndReportsThatHash`,
`SampleFingerprintsTests.SampleFingerprints_WithACodeFileAsked_WritesTheCodePacksLineThereWithTheHashOfItsAssembly`,
`SampleFingerprintsTests.SampleFingerprints_WithNoCodeFileAsked_WritesTheSampleLinesAlone`,
`CiWorkflowTests.CheckWorkflow_HoldsTheCodePacksComparisonToItsLineOnEveryMachineThatLoadsModCode`,
`CiWorkflowTests.Workflows_AskForTheCodePacksFingerprintOnEveryBuildButTheNativeOne`.
`CommittedPackTests` and `TestPackNamesTests` gained the new pack; `CiMachinesTests` the new count.
Mutation checks: a pinned hash one digit off fails all three of the pack's own tests, which is what says each
of them reads the bytes and not only the shape; a script that writes the code line into `-Out` fails the
sample file's length assertion and the code file's; a `-Required` without the code line leaves the workflow
test red.

**The full check and the comparison, on real machines.** CI's full check of this branch at
`fix: compare the code pack over the builds that load mod code` is green (run 51298043660, 43m47s), and its
comparing job reads: "Trails in codefingerprints: codefingerprint-linux-arm64.txt 445 bytes sha256
E8DFA725EB4B05E0..., codefingerprint-linux-x64.txt 445 bytes sha256 E8DFA725EB4B05E0...,
codefingerprint-windows-x64.txt 445 bytes sha256 E8DFA725EB4B05E0... / All 3 trails are the same bytes and
carry every line that was required." That is the goal's own item: Windows, Linux x64 and Linux ARM64 hashed
the committed assembly to the same number, and macOS joins the comparison on main. The native build's own
fingerprint step is green beside it, which is what says `-CodeOut` left that build's file as it was.

`pwsh -NoProfile -File scripts/check.ps1 -Full` on this PC was RED in 2,087.8s, on eight tests of three
fixtures that build a copy of the repo in Release or run the gate in one: every one failed on its own child
timeout ("Making a base build took longer than 00:02:00 and was stopped", "check.ps1 was stopped after
00:05:00") while the owner's launchers and this session's own builds were on the machine. Run again:
`PublicApiGateTests` and `PassBaselinesTests` passed, and `BaseBuildCacheTests` passed 8 of 8 in 15m46s on
its own with the PC at 2% - the load, not the code. None of the eight touches a pack, a fingerprint or a CI
file; the build and the guard scan of that run were green, and CI's full check of the same commit is green
above.

**The trail comparison, by hand.** `.github/sample-fingerprints.ps1` run over the Debug build wrote the two
sample lines to `-Out` and one line to `-CodeOut`; four copies of that code file, named as the four machines'
artifacts, through `.github/compare-trails.ps1 -Expected 4 -Required testmods:code-pack`: "All 4 trails are
the same bytes and carry every line that was required." One copy's code hash changed to
`0x1111111111111111` and the same comparison reads "The hash trails do not hold up: fingerprint-windows-x64.txt
differs from fingerprint-linux-x64.txt at line 3, byte 1219", printing both lines - the file named, the part
named.

**The owner's check, walked by hand.** `dotnet run --project src/Economicon.Cli -- run <scenario>` over the
committed pack, saving with `--save` and loading with `--load`, then the same scenario over a pack folder
carrying the mod's *second* build (`dotnet build testmods/TestMod.Rebuilt.Two -c Release -p:DebugType=none`,
hash `0xDAE3CC3471B59744`):

- the save is made with the committed pack and loads back into it saying only "World built from 1 pack:
  testrebuilt 1.0.0" and "Save made with 1 pack: testrebuilt 1.0.0";
- loaded into the run of the other build, the run still passes and prints "The mod code changed since the
  save was made: pack 'testrebuilt' file 'code/TestMod.Rebuilt.dll' 0xB5AE85EE3F186417 in the save, pack
  'testrebuilt' file 'code/TestMod.Rebuilt.dll' 0xDAE3CC3471B59744 in this run" - the mod named, its file
  named, and both builds' hashes.

**Looked at.** The committed folder itself, through `dotnet src/Economicon.Cli/bin/Debug/net10.0/econ.dll`:
`content code <pack>` prints "1 assembly / code/TestMod.Rebuilt.dll@simulation L loaded" and "1 hashed file /
code/TestMod.Rebuilt.dll 0xB5AE85EE3F186417"; `content validate <pack> --json` prints
`"value":"0x7495F5211D39CA15"` with no fault; a run of a scenario naming it writes `"code": [{"pack":
"testrebuilt", "assemblies": [{"path": "code/TestMod.Rebuilt.dll", "hash": "0xB5AE85EE3F186417"}]}]` - the
same number from all three.

**One sweep fixed on the way.** `CommittedPackTests` read every `pack.json` under the worktree but `bin/` and
`obj/`, so the pack folder this task's own by-hand check built under `tmp/` read as a second pack calling
itself `testrebuilt` and the sweep was red over a pack nobody committed. It now skips `tmp/` too, which is
where `ScratchFolder` and every by-hand command put their packs.

**Files changed with a reason** (each a "Notes for review" line):
- `.github/sample-fingerprints.ps1`: `-CodeOut`, the code pack's line and the file it goes in (the decision
  above).
- `.github/ci-machines.ps1`: the `codetrails` output, how many of those files the comparison waits for.
- `.github/workflows/ci.yml`: the code fingerprint written, uploaded, downloaded and compared; one line
  replaced, the call to `sample-fingerprints.ps1`, which now also names `-CodeOut`.

**Follow-ups, not tasks:**
- `.github/sample-validation.ps1` reads the rest of the report for the shipped sample packs and not for the
  code pack, so what CI checks of that pack beyond its number is the validate exit code the fingerprint
  script already fails on.
- `Economicon.Render.Tests.MeshSceneTests.MixedScene_OrdersInstancesAndClearsDepth` failed once mid-session on
  a mesh upload that had not finished, and passed alone and in every later run of the whole fast suite. A
  timing flake under load, not this task's code (the same shape of flake as T5's).
- The three fixtures that build a copy of the repo (`BaseBuildCacheTests`, `PublicApiGateTests`,
  `PassBaselinesTests`) cannot hold their child timeouts when the full check runs them beside each other on a
  PC that is also gaming: `BaseBuildCache`'s two minutes went to 2m05s on one build here, and the same class
  alone took 15m46s for eight tests. CI scales those timeouts threefold and is green. Worth the owner's
  judgement one day, not a task: the fix is a budget, which is his.

## 2026-12-23 - T8: Play a recorded run of a code pack back through econ replay

`econ replay` and `econ bisect` now load the code of the packs their command line names, so a recorded run of
a mod plays back on the module that mod's assembly declares and is held to the very build the recording was
made on. Before this, those verbs read the packs for their defs alone (`NamedPacks.Read` went straight to
`ScenarioContent.LoadedFrom`), so a recording of a code pack could not play at all: the playback had neither
the mod's module nor its code, and the refusal read "the playback has no code from pack 'testrebuilt'" - the
right answer for what the CLI had gathered and the wrong thing to tell a player (T4's own note).

**One path, three verbs.** The loading sits in `NamedPacks.Read`, which is the one call `replay`, `bisect` and
`inspect` read their named packs through, so all three get it at once rather than two of them growing a copy.
It now takes the host's `ModuleCatalog` instead of the def types and rule values pulled off it, loads the
packs' code (`PackSet.Open`, then `LoadedCode.Of`, then `PackModules.Of` - the public calls a game's host
uses), hands back the catalog with whatever modules that code brought, and passes the hashed assemblies into
the content read so the fingerprint carries the code part. The def types come off the extended catalog, so a
mod's own def types are in place before its defs are read. `econ inspect` gets the same: a snapshot of a
world a mod took part in is restored into a world of that mod's module, which it could not find before.

Chose extending `NamedPacks.Read` over a second loader beside it: the three verbs already share that one
call, and the run path's own loader (`ScenarioCode`) stays where it is because a scenario's packs come from
the scenario file, not from a command line. The check for a pack's module hitting one the host already has is
`ScenarioCode.AlreadyHeldBy`, now internal and called from both, so that fault has one definition and one
wording.

**Evidence.** `pwsh -NoProfile -File scripts/check.ps1` GREEN in 99.5s (build 30.2s, fast tests 62.7s, guard
scan 6.6s; other programs used 36% of this PC). New tests, all in `CodePackReplayTests`:
`Replay_OfARecordingOverAPackCarryingCode_GivenThatPack_ReachesEveryCheckpoint`,
`Replay_OfThatRecording_GivenTheOtherBuildOfTheMod_IsRefusedNamingThePackAndBothHashes`,
`Bisect_OverTwoRunsOfAPackCarryingCode_ReSimulatesBothOnThatCode_AndFindsNoParting`,
`Bisect_OverTwoRunsOfAPackCarryingCode_GivenTheOtherBuild_SaysItCannotCompareThem`,
`Replay_OfARecordingOverAPackThatCarriesNoCode_OpensNothingUnderItsCodeFolder`.
The mod built twice under one assembly name is staged into `rebuilds/one` and `rebuilds/two` beside the CLI
tests, referenced for neither its types nor its output, exactly as `Economicon.Mods.Tests` stages it: the only
copy a playback can load is the one the pack carries.

Mutation checks: with the code loading taken back out, four of the five fail (the fifth is the no-code pack,
which is the one that must not move). The two bisect tests use runs of different lengths on purpose - two
runs of one scenario agree at every checkpoint, so the trails answer and no world is ever built, which would
have made the test pass whether or not the code was loaded; the longer run's tail forces a re-simulation of
each, and the test pins `reSimulations` at 2. The no-code test puts a file that is no assembly under a pack's
`code/` folder with `carriesCode` false: the playback passes, which it could not if anything had opened it.

**Looked at.** The committed code pack through `dotnet src/Economicon.Cli/bin/Debug/net10.0/econ.dll`, against
a pack folder carrying the mod's second build (`dotnet build testmods/TestMod.Rebuilt.Two -c Release
-p:DebugType=none`, hash `0x51F917B952FECEC2` against the committed `0xB5AE85EE3F186417`):

- `run` over a scenario naming the committed pack: "Ran ... 4 of 4 ticks of 1 systems. Pass.", "World built
  from 1 pack: testrebuilt 1.0.0";
- `replay <recording> --pack <the committed pack>`: "Played the replay back: 4 of 4 checkpoints over 4 ticks.
  Pass." and the final hash, exit 0;
- `replay <recording> --pack <the other build>`: exit 3 and "The replay was recorded over other content: the
  pack code differs. It records pack 'testrebuilt' file 'code/TestMod.Rebuilt.dll' 0xB5AE85EE3F186417, and
  the playback has pack 'testrebuilt' file 'code/TestMod.Rebuilt.dll' 0x51F917B952FECEC2." - the mod named,
  its file named, both builds' hashes;
- `bisect <a 4-tick run> <a 6-tick run> --pack <the committed pack> --json`: tick null, reSimulations 2,
  exit 0 - both runs really re-simulated on the module the pack's code brought;
- `bisect` of those same two runs over the other build: "Cannot compare the two runs: ..." with the same two
  hashes, exit 3.

**Two test call sites changed, and no expectation between them:** `ScenarioContent.LoadedFrom(folders,
defTypes, values)` now also takes the packs' hashed code, so the two tests that call it for a pack carrying
none (`InspectRuleBindingsTests.TheSnapshot`, `ScenarioPackReplayTests.TheContentOfTheSamplePack`) pass an
empty list. No assertion of either moved. Every other replay, bisect and inspect test is green unedited, and
so are the replay goldens.

**A consequence worth naming:** on a build that cannot load mod code at all (NativeAOT), `econ inspect`,
`replay` and `bisect` over a pack that carries code now fault with "this pack carries code, and a native
build loads no mod code" where `inspect` used to answer def queries from such a pack. That is the honest
answer - a snapshot of a modded world cannot be restored there either way - and a pack carrying no code is
untouched, which is what the sample packs CI's native job reads are.

**Follow-ups, not tasks:**
- `econ replay --json` still has no field of its own for a code difference (T4's follow-up stands): the
  hashes reach a tool through the fingerprint parts the refusal prints.
- `econ inspect` loading a pack's code has no test of its own; it comes along the shared path and that path's
  existing tests are green. Worth one when a snapshot of a modded world is taken for something else.

## Adversary round 1 (2026-12-23, commit f718f045)

**Verdict: FIX FIRST.** Two findings, both real and both about the save path's last mile; everything else the
adversary probed held, including the committed pack's pinned hash through four surfaces, folder-vs-zip
equality, `--threads 1` against `--threads 8` giving byte-identical saves, the replay refusal in text and
JSON, zero bytes per tick with a hashed code pack, and a code pack of the adversary's own loaded, rebuilt and
stripped through pack folders alone.

**Finding 1 (untested, becomes T9).** The one behaviour goal.md names as the owner's check - a save loaded
after the mod was rebuilt saying so - has no automated test. `RunCommand.Say.cs:74`
(`SayWhetherTheSavesCodeChanged`) can be disabled and the whole CLI suite still passes; the adversary proved
it with a mutation (early `return` on the difference) that left `Failed: 0, Passed: 1895`.
`grep -rn "since the save was made"` matches the write site and nothing in `tests/`. The engine-level test
proves `TheCodeDifferenceFrom`, not that the CLI prints it. T3 and T7 made this a by-hand proof on purpose;
that was the wrong call for the item the owner will check first.

**Finding 2 (visibility, becomes T10).** The state this goal added to a save - which mod code it was made
with - is inspectable from no verb as JSON. `econ run --load --json` prints `savedWith` (the save's packs)
with no code beside it, `report.json` carries only the run's own `run.code`, `econ inspect` cannot read a
save file, and in `--json` mode the changed-code line is printed nowhere at all. So an agent on the
documented JSON path can see neither the save's recorded hashes nor that they moved, which the repo's
"agents must be able to see everything" rule does not allow. The replay path already does this right
(`"what":"the pack code"` with `recorded`/`here`), so the shape to copy exists.

**The local full check was red on contention, not on the work.** Two full gates ran on this PC at once (this
session's and the adversary's); eight cases failed, every one a `TimeoutException` on a 2-minute `dotnet
build` or 5-minute `check.ps1` child in `BaseBuildCacheTests`, `PassBaselinesTests` and the Release
`Economicon.Quality.Tests` setups - no assertion about this goal's behaviour. What was measured afterwards:

- `dotnet test tests/Economicon.Quality.Tests -c Release` alone on a quiet machine: still
  `Failed: 7, Passed: 364` in 19m31s, every failure the same child-process timeout. That fixture spawns many
  `dotnet build` children in parallel, so running all 371 of its cases is itself the load.
- The failing fixtures alone, same filter on both branches:
  `--filter "FullyQualifiedName~BaseBuildCacheTests|FullyQualifiedName~PassBaselinesTests"` gives
  `Passed: 10, Failed: 0` on `main` (ed12dca9, 2m2s) **and** on this branch (10m13s). So the cases pass on the
  goal branch when they are not competing for the machine, and nothing this goal changed is under them: the
  branch touches no file in `BaseBuildCache.cs`, `ChildProcess.cs` or either fixture.
- CI's full check at the branch head f718f045 is green on all 12 jobs - including `quality (windows-latest)`,
  which runs that same fixture, and `compare-trails`, whose new code-pack line compared three machines byte
  for byte (run 51321876121).

So the local red is this PC under two gates and a 371-case fixture, not a fault in the work. The full gate
still has to come back green locally on a quiet machine before the goal is handed over; that run belongs to
the session that finishes T9 and T10.

**Notes the adversary cleared.** Every "Notes for review" line from the gate (three `PublicAPI.Unshipped.txt`
files, four `.github/` files, the one replaced CI line) has its reason here; no process file, goal.md, test
or budget was touched and no check was weakened.

**Follow-ups it raised, not tasks (the goal's own use does not reach them):**
- `ScenarioPeers.cs:142` hands the fingerprint an empty code part though the run did load the packs' code, so
  a peered run's claims omit it. Harmless today (one process, no fingerprint printed, `--load`/`--save`/
  `--snapshot` refused with `--peers`) and already logged under T4 - but the comment there, "a peered run
  loads no pack code", is now false and is corrected in this session.
- `ReloadPreparation` fingerprints reloaded content with an empty code part, so `reloads.last.fingerprint`
  of a world whose packs brought code reads as no code loaded (already logged under T2).
- `econ content validate --json` prints a `fingerprint` block with no `code` field, and for a pack whose code
  will not load prints a number with an empty code part beside `ok:false` - honest only through the exit code.
- `SessionStartClaim.Write`'s refusal above 256 assemblies has no test of its own; it matches the
  `PeerGroup.Build` pattern and 257 assemblies is far past anything the repo reaches.
- A save written between `m6-mod-loader` and this goal over a code pack (format version 1, packs recorded, no
  code) now loads and says the mod code changed even when the mod is untouched. No released build can have
  written such a file, so this stays a follow-up.
- A6 - `econ content validate` now reporting a fault for a pack whose code will not load - is a plain
  assumption rather than an `Owner review:` one; it is listed in the summary either way.

**Nothing disagreed with.** Both findings are accepted as tasks; the rest are accepted as follow-ups above.

## T9 (2026-12-23): the CLI's changed-code line, tested

The behaviour goal.md names as the owner's own check - a save loaded after the mod was rebuilt saying so -
now has a test. `tests/Economicon.Cli.Tests/CodePackSaveTests.cs` holds two cases of the shape
`CodePackReplayTests` holds the replay refusal to: the mod built twice under one assembly name, one module ID
and one version, each build written into a pack folder of its own, neither referenced for its types.

- `Run_LoadingASaveMadeOnTheOtherBuildOfItsMod_SaysWhichPacksCodeChanged`: the run passes (the save is not
  refused for the changed code alone) and prints the pack, the file and both builds' hashes, each hash read
  back through `PackSet.Open` and `LoadedCode.Of` rather than written into the test.
- `Run_LoadingASaveMadeOnTheBuildItIsRunningOn_SaysNothingAboutTheCode`: the packs line is printed as always
  and nothing claims the code moved.

**The mutation.** Taking `SayWhetherTheSavesCodeChanged` out of `Say` and deleting the method - the adversary's
finding, which left the whole CLI suite at `Failed: 0, Passed: 1895` - now turns
`..._SaysWhichPacksCodeChanged` red: `Failed: 1, Passed: 1` over the filter. Restored with
`git checkout -- src/Economicon.Cli/RunCommand.Say.cs`.

**The packs it uses.** The two staged rebuilds (`rebuilds/one`, `rebuilds/two` beside the test build), not the
committed pack folder: the committed bytes are what three machines are compared over, and the tests that read
them where they lie are slow-tier child-process runs in `Economicon.Quality.Tests`. What this test is about is
the line the verb prints, which the pack's path says nothing about, so it stays in the fast tier. The
committed pack is what the by-hand look below used.

**Evidence.** `pwsh -NoProfile -File scripts/check.ps1` GREEN in 102.0s (build 26.7s, fast tests 62.2s, guard
scan 12.9s; other programs used 35% of this PC). No new "Notes for review" lines.

**Looked at.** The committed code pack (`testmods/packs/testpack-rebuilt-code`, build one, hash
`0xB5AE85EE3F186417`) and a second folder under the same pack ID and version carrying build two
(`0x6493565E79CDC7EF`), through `dotnet src/Economicon.Cli/bin/Debug/net10.0/econ.dll`. A save made over the
first, then loaded into a run of each:

```
=== LOAD ON THE SAME BUILD ===
Ran 'test:a-rebuilt-mods-save': 2 of 2 ticks of 1 systems, seed 3. Pass.
Run 20261223-142118-a430cb written to ...\tmp\t9\runs\20261223-142118-a430cb
World built from 1 pack: testrebuilt 1.0.0
Save made with 1 pack: testrebuilt 1.0.0
=== LOAD ON THE OTHER BUILD ===
Ran 'test:a-rebuilt-mods-save': 2 of 2 ticks of 1 systems, seed 3. Pass.
Run 20261223-142119-9190c4 written to ...\tmp\t9\runs\20261223-142119-9190c4
World built from 1 pack: testrebuilt 1.0.0
Save made with 1 pack: testrebuilt 1.0.0
The mod code changed since the save was made: pack 'testrebuilt' file 'code/TestMod.Rebuilt.dll' 0xB5AE85EE3F186417 in the save, pack 'testrebuilt' file 'code/TestMod.Rebuilt.dll' 0x6493565E79CDC7EF in this run
```

Both runs left exit code 0 and an empty error stream.

**Worth knowing for the next by-hand look.** The first pass of this one was read off a stale `econ.dll`: the
mutation check above rebuilt the CLI without the line, and restoring the source does not rebuild the binary,
so the "other build" load looked silent until `dotnet build src/Economicon.Cli` was run again. Rebuild after
reverting a mutation before believing anything a hand-run verb prints.

## T10 (2026-12-23): a save's recorded code, and what moved, as JSON

`econ run --load --json` now carries two fields beside `savedWith`, so an agent on the documented JSON path
reads which build of which mod the state came from without parsing the line a person reads
(.claude/rules/visibility.md, the adversary's second finding):

- `savedCode`: the code part of the save's content fingerprint, paged and totalled the way `savedWith` is
  (`total`, `skipped`, `limit`, `shown`), each entry the pack, the file and the hash. Flat rather than grouped
  by pack - unlike `report.json`'s `run.code` - so one page bounds the answer however many files one pack
  brought, which is what paging is for.
- `codeChanged`: the verdict, with the same three fields `ReplayRefusal` reports a refused playback by
  (`what`, `recorded`, `here`), so a tool branching on a rebuilt mod reads one shape for a replay and a save
  alike. Null where the save's code is this run's code.

Both are null for a run that loaded no save. For a save whose packs brought no code, `savedCode` is a list of
none (`total: 0`) rather than null: the save does say what it was made with, and a reader that saw null there
could not tell it from a run that loaded nothing.

New files: `src/Economicon.Cli/SavedCodeListing.cs`, `SavedCodeListed.cs`, `SavedCodeChanged.cs`.

**Chose a flat page of files over `report.json`'s grouping by pack:** `savedWith` is one flat page of packs
and this reads beside it; grouping would put a second, unbounded list inside each entry of a bounded one,
which is the shape the visibility rule exists to prevent. Cheap to change later - nothing reads it yet.

**Evidence.** `pwsh -NoProfile -File scripts/check.ps1` GREEN in 60.8s (build 10.2s, fast tests 46.1s, guard
scan 4.5s; other programs used 19% of this PC). Four new cases in `Economicon.Cli.Tests.CodePackSaveTests`:
`Run_LoadingASaveMadeOnTheOtherBuildOfItsMod_AsJson_CarriesTheSavesCodeAndWhatMoved`,
`Run_LoadingASaveMadeOnTheBuildItIsRunningOn_AsJson_CarriesThatCodeAndNoVerdict`,
`Run_WithNoSaveToLoad_LeavesTheRecordedCodeAndTheVerdictOutOfItsAnswer`,
`Run_LoadingASaveOfPacksThatBroughtNoCode_ReportsNoRecordedCodeAndNoVerdict`. `RunSaveTests` and
`SampleDataModSaveTests` pass unedited, which is the item that the JSON of a save with no code pack and of a
run with no `--load` did not move.

**No golden was re-recorded.** Nothing committed goldens the run summary: `RunPeersJson.verified.txt` and
`RunRefusedJson.verified.txt` are a peered run and a refusal, neither of which carries these fields, and the
fast and full suites are green with every `.verified.*` file as it stands. No "Notes for review" line was
added.

**Looked at.** The committed code pack as build one and a folder under the same pack ID and version carrying
build two, through `dotnet src/Economicon.Cli/bin/Debug/net10.0/econ.dll run ... --load ... --json`. The
three fields of the answer for a save whose mod was rebuilt:

```json
{
  "savedWith": { "total": 1, "skipped": 0, "limit": 20,
                 "shown": [ { "id": "testrebuilt", "version": "1.0.0" } ] },
  "savedCode": { "total": 1, "skipped": 0, "limit": 20,
                 "shown": [ { "pack": "testrebuilt",
                              "path": "code/TestMod.Rebuilt.dll",
                              "hash": "0xB5AE85EE3F186417" } ] },
  "codeChanged": {
    "what": "the pack code",
    "recorded": "pack 'testrebuilt' file 'code/TestMod.Rebuilt.dll' 0xB5AE85EE3F186417",
    "here": "pack 'testrebuilt' file 'code/TestMod.Rebuilt.dll' 0x8FCC7774901E23EE"
  }
}
```

And a save of the sample base pack, which carries no code, loaded back into a run of it:

```json
{"savedWith":{"total":1,"skipped":0,"limit":20,"shown":[{"id":"sample","version":"1.0.0"}]},
 "savedCode":{"total":0,"skipped":0,"limit":20,"shown":[]},
 "codeChanged":null}
```

The number for build two differs from the one T9's entry quotes (`0x6493565E79CDC7EF`): that build is not
committed, and a debug build of it is new bytes every time the repo is rebuilt. Only the committed pack's
`0xB5AE85EE3F186417` is the same number everywhere, which is why it is the one CI compares.

**Follow-up, not a task.** `econ replay --json` still has no field of its own for a code difference (T4's
follow-up, raised again here): a playback's refusal carries the hashes, but a playback that holds says nothing
about which build held it. The save path now does both; the replay path does one.

## Adversary round 2 (2026-12-23, commit 9bc4cdc6)

**Verdict: SHIP.** No findings. Round 2 was the confirm round the workflow allows: it re-checked only round
1's two findings, each with a mutation that turns a named test red, and swept nothing new.

**Finding 1 (the CLI's changed-code line) - confirmed fixed.** Guarded by
`CodePackSaveTests.Run_LoadingASaveMadeOnTheOtherBuildOfItsMod_SaysWhichPacksCodeChanged`. Baseline over the
fixture: `Failed: 0, Passed: 6`. Round 1's own mutation - the call deleted from `Say` and
`SayWhetherTheSavesCodeChanged` deleted - gives `Failed: 1, Passed: 5`, that test. An early
`if (loaded is not null) { return; }` at the top of the method gives the same. (Two other spellings of the
early return do not compile here: a bare `return;` trips `IDE0060` on the unused parameters, and a guard on
`output` narrows it to null and trips `CS8602`.)

**Finding 2 (the save's code in JSON) - confirmed fixed, on the documented path and under test.** The
adversary built `econ` in its own worktree, staged a second build of the committed code pack and ran
`econ run <scenario> --load state.esav --json` for real: `savedCode` carries the recorded hash, paged, and
`codeChanged` carries `what`/`recorded`/`here`; on the build the save was made on `codeChanged` is null with
the hashes still listed; with no `--load` all three fields are null, which is distinct from the `total: 0` a
code-free save gives. Each half is covered separately: emptying `SavedCodeListing`'s page gives
`Failed: 2, Passed: 4` (both JSON cases), suppressing `SavedCodeChanged`'s verdict gives `Failed: 1,
Passed: 5`. All mutations restored to `Failed: 0, Passed: 6`.

**Nothing round 1 cleared was broken.** `RunSaveTests` and `SampleDataModSaveTests` are unedited in
`git diff f718f045..HEAD` and pass beside the new cases (`Failed: 0, Passed: 19` over the three fixtures). The
diff since round 1 removes, skips or loosens no test, raises no budget, re-records no golden and touches no
process file; the `src` side is additive (two nullable fields on `RunSummary`, three new internal records, so
no public API moved) plus the corrected `ScenarioPeers.cs` comment.

**The local full gate went red on contention again, and this time we caused it on purpose to find out.** The
run at HEAD came back `RED in 1,554.8s` with build and guard scan green and five failures, every one a
child-process `TimeoutException` (`EconsReleaseBuild_*` setup, `BaseBuildCacheTests`,
`SampleSceneProgram_...`) - the signature round 1 diagnosed. The adversary's 32-minute `Economicon.Cli.Tests`
pass ran beside it. No assertion about this goal's behaviour failed. The gate was re-run alone afterwards on a
quiet machine; its result is the check summary line in summary.md.

**Notes it raised, none blocking.**
- T9's acceptance says the test "runs a scenario over the committed code pack"; it uses two staged debug
  rebuilds instead, for the reason T9's entry records (the committed-pack cases are slow-tier child-process
  runs). The adversary walked the committed pack by hand through the real binary, so this is plan.json wording
  against the same behaviour, not a gap.
- T10's acceptance item about re-recording goldens had nothing to do: no committed golden carries the run
  summary, as T10's entry says.
- Pre-existing, outside this goal:
  `PatchedContentLoadTests.Profile_PatchedLoad_StaysWithinTheMeasuredLiveMemoryCeiling` breaches its ceiling
  in Debug (46,970,440 against 33,400,000) and passes in Release, which is what the gate and CI run. The file
  is untouched on this branch. Anyone running that project without `-c Release` sees red for a reason that is
  not theirs.
- Pre-existing, outside this goal: a scenario's relative `packs` entries resolve against the process's working
  directory rather than the scenario file, so a scenario outside the repo root fails as a missing module
  rather than a missing pack.

**Nothing disagreed with.**

## 2026-12-23, finish-goal: the full check, and one commit taken from main

**`pwsh -NoProfile -File scripts/check.ps1 -Full` GREEN in 1,469.2s** at `90bc0bba` (build 66.5s, tests (all)
1,397.4s, guard scan 5.3s), on a quiet machine with nothing else of ours running. Three runs were needed to
get there and the first two are worth recording, because neither was this goal's work:

1. `RED in 1,554.8s` at `9bc4cdc6` - five child-process `TimeoutException`s, the contention signature round 1
   diagnosed; the adversary's 32-minute test pass was running beside it.
2. `RED in 1,721.7s` - one failure, `BaseBuildCacheTests.Of_ACommit_LeavesNothingInTheWorktreeItRanIn`, and it
   was ours in the dullest way: this session wrote `summary.md` into the worktree while the gate was running,
   so the `git status` that fixture takes before and after its run did not match. The gate log is now written
   outside the repo and the goal files were committed before the next run.
3. `RED in 1,666.3s` - one failure,
   `PublicApiGateTests.Check_WithAPublicApiChangeAndTheDeclaredApiUntouched_IsRedNamingTheSymbolUntilItIsReverted`,
   whose nested gate was red on `Economicon.Render.Tests.MeshSceneTests.MixedScene_OrdersInstancesAndClearsDepth`
   (`meshUploadedBytes` 0 against 128, then a dispose while the replacement was still in flight). That is the
   test T7 already logged as a load-sensitive flake, and it is also what reddened CI's `quality (ubuntu-latest)`
   job at `9bc4cdc6`.

**Decision: cherry-pick main's own fix for that render test rather than merge main.** `main` fixed it three
days later in `d454473c` ("test: finish the renderer's own texel before counting a mesh's chunks"), three
lines in `tests/Economicon.Render.Tests/MeshSceneTests.cs` that finish the renderer's own texel before the
mesh's chunks are counted. The options were

- *(a) merge `origin/main` into the branch.* It brings the fix and every other main change. Against it: main's
  own scheduled CI is red on macOS right now and main knows it (`ecd355b3`, "docs: say in the summary that one
  check is still red"), and main has since reshaped `ci.yml` into `check-part` jobs, which this branch's own
  `ci.yml` change (T7's code-fingerprint comparison) would have to be merged against. A large, conflict-prone
  change to a CI file, for a three-line test fix.
- *(b) cherry-pick `d454473c` alone (chosen).* `git cherry-pick -x` applied it clean; the branch touches no
  render file, so there is nothing to conflict with, and the merge into main will be a no-op for that file.
  Recorded here as the reason for a test-file change outside this goal: it is main's commit, unmodified, and
  it is what took the full check from red to green.

The branch stays behind main otherwise, which is the owner's merge to resolve.

**What the gate's own notes say.** The nine "Notes for review" lines are unchanged from round 1 and each has
its reason above (three `PublicAPI.Unshipped.txt`, four `.github/` files, `Economicon.slnx`, and the one
replaced `ci.yml` line). No test was removed, skipped or loosened and no budget moved in this session.

## 2026-12-23, finish-goal: CI at the branch head

**Run 51396823747 at `9e9455db`: 11 of 12 jobs green, one red.** Both `quality` jobs are green now - the
render flake that reddened `quality (ubuntu-latest)` at `9bc4cdc6` was the one `d454473c` fixes, and the
cherry-pick above took it out on CI as well as locally.

The red one is `check (windows-latest, windows-x64, Engine)`, on a single test:
`Folder_TheLoadEveryPassMeasures_IsOneFixedFolderUnderTheMachinesTemporaryFolder`, with
`System.IO.IOException : The process cannot access the file
'C:\Users\runneradmin\AppData\Local\Temp\economicon-bench-content-read\defs\span.json' because it is being
used by another process` at `BenchPackFixture.AlreadyThere` (`src/Economicon.Cli/BenchPackFixture.cs:68`).
`[ok ] guard scan 5.3s`; nothing else failed.

**Why it is not this goal's.** The fixture stages its pack into one fixed folder under the machine's
temporary folder - which is what that very test asserts - so two classes reaching it at once collide on the
file. `BenchPackFixture.cs` is untouched on the whole branch
(`git diff $(git merge-base HEAD origin/main)..HEAD` does not list it), the same job was green at `f718f045`
and at `9bc4cdc6`, and the test passes in the local full check that went green at `90bc0bba`. `main`'s
`quality (windows-latest)` hit the sibling of this at `9bc4cdc6`
(`economicon-bench-pack-order`, `DirectoryNotFoundException`), and `main` is recording this family as
load-sensitive tests (`e65544ed`, `031c2193`).

**It is handed over red rather than re-run.** `gh run rerun` is outside the set an agent may use here and goes
to the owner, so this session did not re-run the job and did not push anything whose purpose was to start a
fresh run. The summary says so under *Before you merge*. This was the second adversary round, so by the
workflow no task is added for it.

## 2026-12-23, finish-goal: CI green at the branch head

**Run 51408371957 at `49556088`: all twelve jobs green**, `compare-trails` among them, so the committed code
pack's hash is the same on Windows, Linux and macOS. The `check (windows-latest, windows-x64, Engine)` job
that was red one run earlier is green here with nothing changed under it but the doc commit, which settles the
`BenchPackFixture` shared-temp-folder `IOException` as the load wobble the entry above called it. No job was
re-run to get this: the run came from pushing the summary, which the workflow asks for anyway.

summary.md now records the green run, and the "press run again" line is out of *Before you merge*.

## Merge with main before the pull request (2026-12-23, orchestrator)

Conflicts were both sides adding in one place: the CI machine list keeps `parts` and `codetrails`, the quality
tests keep both sides' cases. `TestMod.Rebuilt.One` and `.Two` joined the three gate filters main added, and
the idle game's test says it loaded no mod code (`code: []`), the argument this goal added.

**The pull request's first run (51420778630) was red once, not on this goal's work:** on Linux
`WidgetsLoadTests.RunTick_FrameAfterFrameOverTooltipOpenings_AllocatesNothing` counted 24 bytes on another thread. It
read that count ahead of the warm-up frames, so a background thread's one-off first use fell on it. It now measures
like the drawn-table and layout scenes' tests, after the warm-up (`Allocation.MeasureEveryThread`); the budget is
still 0 bytes on every thread.

**A second steady-up from the same merge:** `SampleSceneFailureTests.Run_WithNoPacksBesideIt_...` renamed the `samples`
folder in its own output, which Windows refuses while any program holds a file in it; it turned the fast check red three
times on 2026-12-23 on unchanged code. `Program.Run` can be handed the folder of packs and the test hands it an empty
one. The same change is on `goal/m4-control-screenshots` (fbca3f41).
