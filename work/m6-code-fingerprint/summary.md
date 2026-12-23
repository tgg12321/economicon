# Saves that know the mod's code

## For the owner
**What changed for you:**
- A save tells you when the mod that made it was rebuilt
- Two players with different mod code can't start a game together
- Old saves and replays made without code mods still load

**Before you merge:**
- Confirm a rebuilt mod should still let an old save load, with a warning and not a refusal
- One of twelve automated checks went red on a known wobble; please press run again on it

## Details

### What was built

The content fingerprint now carries a code part: for every pack that brought code, each simulation assembly
the load actually opened, with an XXH3 hash over the exact bytes it was loaded from, the pack's own private
libraries included, sorted by pack and then by path so neither the file system nor the thread order can move
it. Presentation assemblies are left out, as other presentation content is, and a pack with no code adds no
part at all. That part rides along every surface the fingerprint already reached: saves (`SaveMetadata`, at
the lowest format version that can hold it), replay heads, session start claims (bounded at 256 assemblies,
read by the same bounded reader as every other claim), `econ content code`, `econ content validate`, the run
report, and `econ run --json`. Two builds of one mod under the same ID and version give different
fingerprints; the same pack as a folder and as a zip gives the same ones.

What that buys: a save made on one build and loaded on the other still loads - the engine's existing rule for
a changed module decides - and the run now names the pack, the file and both hashes. A save whose code mod is
gone is still refused with the same precise list. A replay or a two-peer session start whose code differs is
refused, naming the mod. A world whose tier A system came from a pack's code is refused for two peers and the
run report says it is single-machine and why.

To see it working:

```
dotnet run --project src/Economicon.Cli -- content code --packs testmods/packs/testpack-rebuilt-code --json
dotnet run --project src/Economicon.Cli -- content validate --packs testmods/packs/testpack-rebuilt-code
dotnet run --project src/Economicon.Cli -- run <scenario> --load <save> --json
```

The last one prints `savedCode` (the hashes the save was made with, paged) and `codeChanged`
(`what`/`recorded`/`here`) beside `savedWith`; the printed text line says the same thing in prose. The
committed pack's pinned hash is `0xB5AE85EE3F186417`, which CI compares byte for byte across Windows, Linux
and macOS.

### Final adversary verdict

**Round 2 (commit 9bc4cdc6): SHIP, no findings.** Round 1 (commit f718f045) said FIX FIRST with two findings -
the CLI's changed-code line had no automated test, and a save's recorded code was readable from no verb as
JSON - which became tasks T9 and T10. Round 2 confirmed both: four separate mutations of the fixed code each
turn a named test red and every one restores to green, and `RunSaveTests` and `SampleDataModSaveTests` pass
unedited beside the new cases. **No disagreements** were recorded in either round; everything round 1 raised
beyond the two findings was accepted as a follow-up.

### Assumptions (questions.md `A` entries - any of these can be reversed)

- **A1** (T2): a refusal spells the code out only when a pack brought some, so an unmodded refusal reads as it
  always did.
- **A2** (T2): every caller of the fingerprint now states what code it loaded, even when that is none, rather
  than leaving the part absent.
- **A3** (T3, **Owner review**): a rebuilt mod does not stop an old save loading - it loads and the run says
  the code changed. The alternatives were refusing it outright (every mod update ends every game made with
  that mod) or asking the player (no engine screen exists). Reversing it is one check in the loader.
- **A4** (T4): a game claims at most 256 mod assemblies when it starts a multiplayer game, matching the bound
  the peer group already uses.
- **A5** (T6): the pack check hashes a mod's code without running a line of it, so the number it prints equals
  the number a run on the same packs makes and no module is constructed to get it.
- **A6** (T6): the pack check now reports a fault for a pack whose code will not load, rather than passing it
  and printing a number with no code behind it.

No question is still parked: every `Q` entry has an `A`.

### Decision records (progress.md)

- **T1 - which hash, and what shape a pack's code part has.** XXH3 through `StateHash.Of`, one
  `HashedAssembly(Path, Hash)` per loaded assembly, over alternatives compared against determinism, zero
  allocation, AOT and moddability.
- **T2 - where the code part sits and in what order it is compared.** A flat sorted list, compared after the
  modules and before the content hash, so a code pack only one side loaded reads as that pack rather than as
  everything after it moving.
- **T3 - how a save carries the code part while every save written before it still reads.** In the head, at
  the lowest format version that can hold the save; recorded in `docs/formats/save-file.md`.
- **T6 - where `econ content validate` gets the code it fingerprints.** It loads the packs' code itself
  (A5), so the number it prints is the number a run makes.
- **T7 - how a pack carrying code gives one hash on three operating systems.** Commit the built bytes, with
  the rebuild command and its reason in the pack's own README, and pin the hash.
- **T7 - where the code pack's fingerprint is compared in CI.** `sample-fingerprints.ps1` gained `-CodeOut`
  and `ci-machines.ps1` a `codetrails` output, so the comparison covers the code pack's line.

### Notes for review (from `check.ps1 -Full`, each with its reason)

- `src/Economicon.Mods/PublicAPI.Unshipped.txt` - declares `HashedAssembly`, `CodePack.Hashed` and
  `LoadedCode.Fingerprinted`, the new fingerprint surface (T1, T2).
- `src/Economicon.Sim/PublicAPI.Unshipped.txt` - declares `FingerprintedCode`, `ContentFingerprint.Code` and
  `ContentFingerprint.TheCodeDifferenceFrom` (T2, T3).
- `src/Economicon.Persistence/PublicAPI.Unshipped.txt` - declares `SaveReadLimits.MaxCodeFiles` and
  `ReplayReadLimits.MaxCodeFiles`, the bounds the readers need (T3, T4).
- `.github/sample-fingerprints.ps1` - gained `-CodeOut`, the code pack's line and the file it goes in (T7).
- `.github/ci-machines.ps1` - gained the `codetrails` output and how many files the comparison waits for (T7).
- `.github/workflows/ci.yml` - the code fingerprint written, uploaded, downloaded and compared; **one line
  replaced**, the call to `sample-fingerprints.ps1`, which now also names `-CodeOut` (T7).
- `.github/macos-gate.slnf` and `Economicon.slnx` - the filter must hold every project of the solution, and
  the second build of the stand-in mod is one (T1).

No test was removed, skipped, renamed or loosened; no analyzer suppressed; no budget raised; no process file
touched; no `.verified.*` golden re-recorded except the run report and content listing shapes this goal
changed, each with its reason in progress.md (T5, T6).

### Follow-ups (logged, not tasks)

- `econ replay --json` has no field of its own for a code difference: a refused playback carries the hashes
  inside the fingerprint parts it prints, and a playback that holds says nothing about which build held it.
  The save path is now symmetric; the replay path is not.
- A peered CLI run hands the fingerprint an empty code part though it did load the packs' code
  (`ScenarioPeers.cs`). Harmless today - one process, no fingerprint printed, `--load`/`--save`/`--snapshot`
  refused with `--peers` - and the stale comment there is corrected.
- A hot reload fingerprints reloaded content with an empty code part, so `reloads.last.fingerprint` of a
  modded world reads as no code loaded.
- `econ content validate --json` prints a `fingerprint` block with no `code` field; the hashes are under
  `econ content code`.
- `econ inspect` loading a pack's code has no test of its own; it comes along the shared path, whose tests
  are green.
- `SessionStartClaim.Write`'s refusal above 256 assemblies has no test of its own.
- A save written between `m6-mod-loader` and this goal over a code pack would now say the mod code changed
  even when it did not. No released build can have written such a file.
- `PackAssemblies.Hashed()` builds three arrays per pack to sort a handful of entries, at load only.
- `.github/sample-validation.ps1` reads the rest of the report for the shipped sample packs and not for the
  code pack.
- Pre-existing, outside this goal: `PatchedContentLoadTests.Profile_PatchedLoad_StaysWithinTheMeasuredLiveMemoryCeiling`
  breaches its ceiling in Debug (46,970,440 against 33,400,000) and passes in Release, which is what the gate
  and CI run.
- Pre-existing, outside this goal: a scenario's relative `packs` entries resolve against the process's
  working directory rather than the scenario file.
- Pre-existing, the owner's judgement one day because the fix is a budget: the three fixtures that build a
  copy of the repo (`BaseBuildCacheTests`, `PublicApiGateTests`, `PassBaselinesTests`) cannot hold their child
  timeouts when the full check runs them beside each other on a PC that is also gaming. CI scales those
  timeouts threefold and is green.

### Checks

**The automated checks on this branch: 11 of 12 green, 1 red on a known wobble.** Run 51396823747 at
`9e9455db`: `machines`, `native-aot`, `full-size-acceptance`, `quality (windows-latest)`,
`quality (ubuntu-latest)`, all three `multi-peer` jobs and `check` on Linux x64 and Linux arm64 are green;
`check (windows-latest, windows-x64, Engine)` is red on one test,
`BenchPackFixture`'s `Folder_TheLoadEveryPassMeasures_IsOneFixedFolderUnderTheMachinesTemporaryFolder`, with
`IOException: The process cannot access the file '...\economicon-bench-content-read\defs\span.json' because
it is being used by another process`. That fixture writes into one fixed folder under the machine's temporary
folder and two test classes reached it at once; `src/Economicon.Cli/BenchPackFixture.cs` is untouched on this
whole branch, the same job was green at `f718f045` and `9bc4cdc6`, and the same test passes in the green local
full check. It is the same family of shared-temp-folder wobble `main` is already tracking as load-sensitive
tests. **An agent cannot re-run a CI job** - `gh run rerun` is reserved to the owner - so this one is handed
over as it stands. Pushing this summary starts a fresh run, so read the newest one.

`pwsh -NoProfile -File scripts/check.ps1 -Full` **GREEN in 1,469.2s** at `90bc0bba` on a quiet machine
(build 66.5s, tests (all) 1,397.4s, guard scan 5.3s).

