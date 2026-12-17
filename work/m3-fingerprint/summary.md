# Spotting when two setups' mods differ

## For the owner
**What changed for you:**
- One code now sums up the loaded mods, their order and content
- The same code comes out on Windows, Linux, Mac and the shipped build
- Loaded content writes back out as files that load exactly the same

**Before you merge:**
- The content check's speed was set from measurement at 60 thousandths of a second, not the guessed 50
- Thirteen choices made along the way are listed below; you can reverse any of them

## Details

### What was built

The engine gained a canonical form for a loaded defs database, a public writer that writes that form out as
def files, and a content fingerprint with three comparable parts (the pack list with versions in load order,
the module list with versions, and an xxHash3 content hash over the canonical form of every registered def
type's resolved defs). `econ content validate` prints the fingerprint in its text output and the fingerprint
with all three parts under `--json`. `econ content write --out <folder>` writes a loaded database out. CI's
four machines (Windows x64, Linux x64, macOS ARM64 and the NativeAOT build) each write the sample base pack's
fingerprint, with and without the sample data mod, into their trail artifact, and the comparison job fails
unless all four are byte-identical and fails on a missing or empty value. `econ bench` has the
`engine:content-fingerprint` scenario with its first baseline for the owner's PC, and it runs in the nightly
job.

How to see it working:

```
dotnet run --project src/Economicon.Cli -- content validate samples/SampleBasePack/pack --json
dotnet run --project src/Economicon.Cli -- content validate samples/SampleBasePack/pack samples/SampleDataMod/pack --json
dotnet run --project src/Economicon.Cli -- content write --out tmp/out samples/SampleBasePack/pack --json
dotnet run -c Release --project src/Economicon.Cli -- bench engine --only engine:content-fingerprint --json
pwsh -NoProfile -File .github/sample-fingerprints.ps1 -Out tmp/fp.txt
```

The sample base pack's fingerprint is `0x1C6B718E74CE60AF`; with the sample data mod it is
`0x8EFD20665B4C915A`. Those are the two values CI compares across the four machines.

### The adversarial review

Round 1 (commit `34a58f5e`) returned **FIX FIRST** with four findings: the full gate was red after the `main`
merge, the fingerprint bench was over its 70 ms budget, the canonical writer could write outside the folder it
was given when a pack id was `..`, and CI fingerprinted the CLI's generated fixtures rather than the sample
packs the goal names. Each became a task (T10-T13) and all four were fixed.

Round 2 (commit `cf43d388`) returned **SHIP** with no findings. Every fix is guarded by a test that fails when
the fix is reverted, and the round swept the diff for weakened checks and found none. No finding was
disagreed with in either round.

### Assumptions made (each reversible; the full record is in questions.md)

- **A1:** the canonical bytes are written in `Economicon.Content`, the fingerprint value in `Economicon.Sim`,
  where the xxHash3 helper and the module versions already live - no new reference or package.
- **A2:** the written form is one folder per pack of the load, each def under the pack its own id names.
- **A3 / A8:** the writer is reachable from `econ` as a verb of its own, `econ content write --out <folder>`,
  rather than only through the public API.
- **A4:** a rule is written as its own text, not as the columns a file happened to use, so the spelling a pack
  chose is not part of the form.
- **A5:** everything a def type declares is in the hash; when unsure whether a field affects the sim, include it.
- **A6:** a def is written under the pack whose file declared it, not under the pack that last patched it.
- **A7:** a version range is written as the text the pack declared.
- **A9:** what a round trip is judged by lives as a test helper, not as engine API.
- **A10:** the fingerprint's tests live with the host's tests, in the CLI test project.
- **A12:** corrected by T13 - its two premises (that `econ` gets no def-type registry and that the CLI does not
  reference the samples) were false, so CI now fingerprints the sample packs the goal names.
- **A13:** the sample packs' fingerprints are written into each machine's artifact by a small CI script rather
  than by the engine's trail writer.

Q11 was the one question that went to the owner and he answered it on 2026-12-12: the content check's budget
is set from the measured number, median 70 ms, rather than held at the planned 50 ms.

### Decisions recorded in progress.md

- **What the canonical bytes are** (T1): fields in their def type's declared record order rather than RFC
  8785's sorted order, defs in the database's slot order, lists in file order, two-space indent, `\n` line
  ends, UTF-8 with no byte order mark, numbers as bare JSON numbers in the engine's own grammar.
- **Who lays out the text** (T1): a 140-line `CanonicalText` over a `StringBuilder` rather than
  `Utf8JsonWriter`, which cannot write `Fixed64` text of our own without breaking its own indentation.
- **Where an unwritable def type is refused** (T2): once per def type in `Of`, before any text is built,
  rather than per value written - no per-field cost in the fingerprint's hot path.
- **How TestMod's def type is covered** (T2): through the CLI test project, which already has it, rather than
  by referencing TestMod from the content tests.
- **Closing the fingerprint's time gap** (T4): work a def type's fields out once per write rather than per
  def, which took the form from 67.8 to 56.3 ms and the fingerprint from 66.6 to 59.7 ms; a byte-level
  rewrite was rejected as a different writer that would move the form the goldens pin.
- **An unwritable def type is not caught in the verb** (T5): no registry the CLI can be handed holds one, and
  `econ content write` lets the same exception go, so both verbs behave the same.
- **The validate goldens run on one fixed module** (T5), not the engine's catalog, so they move only when the
  sample content, the fingerprint or the report shape moves.
- **Two steps on the existing comparison job** (T6) rather than a second job that copies its `needs` and
  checkout.
- **The bench tail** (T7): 99th percentile and maximum at 157.5 ms, 2.25x the median, the same ratio the two
  content-load scenarios already use.
- **The bench scenario may allocate** (T7): a fingerprint materialises 59 MB of text per call and is taken at
  a save, a replay and a join, never inside a tick.
- **Streaming the def-file split** (T11): one builder with recorded def ends rather than a string per def,
  which put allocation back at 948.5 MB from 2.01 GB and the median back inside budget.

### Notes for review in `check.ps1 -Full`, with their reasons

- `src/Economicon.Content/PublicAPI.Unshipped.txt` - the public canonical writer and its values (T1, T2).
- `src/Economicon.Sim/PublicAPI.Unshipped.txt` - the public fingerprint value and its two part types (T4).
- `tests/Economicon.Content.Tests/CanonicalContent.SampleBasePack.verified.txt` - new golden, the sample base
  pack's written form (T1).
- `tests/Economicon.Content.Tests/SampleDataMod.CanonicalForm.verified.txt` - new golden, the written form
  with the data mod loaded, read by hand before it was committed (T2).
- `tests/Economicon.Cli.Tests/ContentValidate.SampleBasePack.verified.txt`,
  `ContentValidate.SampleBasePack.Json.verified.txt`, `SampleDataMod.Validate.verified.txt` and
  `SampleDataMod.ValidateJson.verified.txt` - four new goldens, the verb's output for both pack sets in both
  forms (T5).
- `.github/workflows/ci.yml : changed (CI)` - the fingerprint comparison steps, and one line added to each of
  the two steps that already write a fingerprint file. No step removed, none allowed to fail (T6, T13).
- `.github/sample-fingerprints.ps1 : changed (CI)` - new file, the two sample lines of every machine's
  fingerprint artifact (T13).

No test was removed, skipped or loosened; no suppression was added; no budget was changed and no baseline
re-recorded. The one baseline line committed is the fingerprint scenario's first recording for the owner's PC.

### Parked questions and follow-ups

No question is still parked: Q11 is answered.

Follow-ups, none of which the goal's own use reaches:

- `PackVersionRange.ToString()` returns the text the manifest declared, so `[1.0.0]` and `[1.0.0,1.0.0]` write
  differently though they mean one range.
- The `fingerprint` block in `econ content validate --json` prints `packs` and `modules` in full and ignores
  `--limit`, unlike every other section.
- `ContentFingerprint.ById` uses an unstable `Array.Sort`; harmless while `ModuleCatalog` refuses duplicate ids.
- A single def whose canonical text exceeds the 64 MiB load limit is written as one file that cannot reload,
  with no clear error.
- A pack id ending in a dot (`mod.`), made only of dots (`...`), or a Windows reserved device name (`con`) is
  a plain segment by the new rule but not a folder name Windows keeps. Nothing is written outside the folder
  asked for; worth refusing when the mod loader lands.
- The bench reports `allocatedBytes` for every scenario but has no allowance to hold it to; one would have
  caught T11's doubling on the first run.
- `sample-fingerprints.ps1`'s "econ exited 0 but printed no fingerprint value" branch has no test.
- The two sample fingerprint values are pinned only by the four machines agreeing; nothing fails if the sample
  content changes, which is intended while the samples still move.
- Pre-existing, not this goal: `Economicon.Quality.Tests.CommittedPackTests` scans the working folder rather
  than tracked files, so leftover pack folders under a worktree's `tmp/` turn it red. Separately, with a game
  running on this PC six fast tests that start a child `econ` process trip the 3 s per-test limit; what they
  measure under load is process start, not their own work.

### The check

```
pwsh -NoProfile -File scripts/check.ps1 -Full
  -> GREEN in 1,020.3s   ([ok] build 45.1s, [ok] tests (all) 970.6s, [ok] guard scan 4.5s)
```

`check.ps1 -Full` is also green in `../tradegame-game` built against this worktree, with no file in that repo
changed (T10 re-ran it after the `main` merge: `GREEN in 8.7s`, `git status --porcelain` empty).
`git grep` finds no engine file, test helper or base-pack file naming the sample data mod or TestMod.
