# Same results checked on every system

## For the owner
**What changed for you:**
- Windows, Mac, Linux and the shipping build now agree on every exact answer
- When they differ, the check names the system and the first answer that moved
- A nightly speed check fails when the engine gets slower than a day before

**Before you merge:**
- Delete three leftover branches, made only to prove the checks go red: throwaway/m1-trail-drift,
  nightly-try/doubled-fixed-math and nightly-try/m1-ci-hash-compare
- The latest check reads red only because Mac waited 42 minutes for a machine and never got one
- One question waits for you: does the quick check's one-second rule hold inside the full check?

## Details

### What was built

A new `econ` verb, `econ hash-trail <trail> --out <file> [--json]`, writes a deterministic trail of exact
results to a path it is given. The `engine` trail is 410,715 bytes over five sections - `engine:fixed64`,
`engine:dmath`, `engine:rng-draws`, `engine:id-keys` and `engine:entity-ids` - holding every `Fixed64` operation
and `DMath` function that `Fixed64FingerprintTests` folds (except "to double"), every `RandomSource` draw kind
on the `ForEntity` and `ForChunk` streams, `NamespacedId.Key` for a fixed ID list and the IDs an
`EntityIdAllocator` hands out over a fixed script. Overflow, divide-by-zero and refusal are written as
outcomes; no `float` or `double` value is written. Each row writes the raw results for the edge inputs plus
one 64-bit fold over the rest, so one changed result changes the line or lines that name the operation. Every
line ends with `\n` alone, written by the program; `econ info --json` now does too (the M0 follow-up). The
sections are declared through a public type in `Economicon.Core`, so a mod declares one the same way - proved
by `testmods/TestMod`, whose `testmod:widgets` section writes after every engine section and changes no engine
byte.

In `.github/workflows/ci.yml` each of the three OS legs of `check` and the `native-aot` job builds the
branch's own code in Release, writes the trail and uploads it as `trail-<platform-and-build>`. The
`compare-trails` job downloads all four, fails unless exactly four non-empty files arrive, and compares raw
bytes against the Linux x64 regular build's file, naming each differing file and its first differing line. It
holds no list of sections or files, and no step uses `continue-on-error`. What gets produced is chosen by one
input, `TRAIL`, set in one place in the workflow. `.github/workflows/nightly.yml` runs at 09:20 UTC, by hand,
or on a push to `nightly-try/**`; it checks out with `fetch-depth: 0`, builds the head in Release and runs
`econ bench engine --against <commit> --json` against the newest `origin/main` commit at least 24 hours old,
found from history, printing the commit it resolved and skipping the benchmark when that commit is the head's
own. It records no baseline and uploads its report.

**How to see it working.**
- `pwsh -NoProfile -File scripts/check.ps1 -Full`
- `dotnet run -c Release --project src/Economicon.Cli -- hash-trail engine --out trail.txt --json`
  (exit 0, five sections with a line count and a fingerprint each, and the file's path)
- `dotnet run -c Release --project src/Economicon.Cli -- hash-trail nope --out trail.txt` (exit 2),
  `... --out .` (exit 3)
- `dotnet run --project src/Economicon.Cli -- info --json | Format-Hex | Select-Object -First 4` (no `\r`)
- GitHub Actions on the branch: the three OS legs, `native-aot` and `compare-trails`; the four trail files
  download from the run.

### CI runs

- **Green on the goal branch:** run 48312887069 on `6780e30` -
  https://github.com/tgg12321/economicon/actions/runs/48312887069 - all five jobs green on the merged tree,
  including `compare-trails` with four byte-identical files. Earlier all-green runs on the branch: 48279993394
  (`892a453`), 48294199059 and 48295997567.
- **Red on purpose, the trail:** run 48288804655 on `throwaway/m1-trail-drift` at `4f30047` -
  https://github.com/tgg12321/economicon/actions/runs/48288804655 - all four producing steps and main's full
  gate green on all three OS legs, `compare-trails` red, its log naming the differing files and each one's
  first differing line (the per-OS line first for the two OS files, the build line for the native file). Its
  two deliberate lines live in `Economicon.Cli`, which sets no sim tier.
- **Nightly, complete:** run 48299847715 - the `bench` job green in 1m22s on `5df342e`, resolving
  `840363b` (2026-12-08T05:56:53-06:00).
- **Nightly, red on purpose:** run 48304544019 - the `bench` job red in 4m27s on `9aa3d5d`, resolving
  `07d7961`, the report naming `engine:fixed-math` at a median ratio of 83.673 against the 5 % tolerance.
- **The head's own runs** (`b6a119a`, `c6c485b`) are red for one reason that is not this work: the hosted
  macOS queue cancelled their macOS legs after 42 minutes without ever starting one (twelve runs from four
  other lanes were queued at the time), so `compare-trails` correctly refused three files - "Expected 4 trail
  files, 3 arrived". Windows, Linux and the native build are green on both. Re-running a cancelled job is
  outside the agent's command set, and the second push was cancelled the same way; progress.md has the table.
- The trail-writing step's own time, against the 60 s budget: Windows 11.4 s, Linux 5.7 s, macOS 7.9 s,
  native 2.5 s. `compare-trails` itself takes about 20 s.

### The final review

**Adversary round 2: SHIP.** Round 1 was FIX FIRST on one finding - the branch had not merged `origin/main`
and `testmods/TestMod` did not build under the determinism analyzers that landed there - which became T10 and
is closed. Round 2 re-probed it: `origin/main` is fully merged, the public-API conflict was resolved as the
exact union of both sides, the tier L fix is held by the analyzer (reverting it turns the build red again) and
not by any suppression, and the whole goal diff changes nothing under `quality/`, no `.editorconfig`, no
`Directory.Build.*` and no `global.json`. The merge moved no trail byte: 410,715 bytes and sha256
`6210feb7…ad582fc6` before it, after it, and on all four CI platforms. No disagreements with either round are
recorded; round 1's five non-blocking items were re-judged as follow-ups and are listed below.

### Assumptions the owner can reverse

- **A1** A new `econ` verb, not an `econ bench` mode: bench output is built of measured times.
- **A2** Plain UTF-8 text, the edge results written out plus one fold per row, not binary and not a fold alone.
- **A3** The fingerprint tests' own input recipes, 250,000 inputs a row (a quarter of theirs) and 128 written
  sample lines a row; a test takes a prefix of the same set.
- **A4** Sections named like engine content (`engine:fixed64`), one FNV-1a 64-bit fold per section in `--json`.
- **A5** One input chooses the trail (`TRAIL` in the workflow); `m1-acceptance` adds one section and changes
  that word, and no line of the comparing job.
- **A6** A row's fold covers the text the row would have written, not the raw bits.
- **A7** The writer is a public declaration in `Economicon.Core`, not private to the tool, so a mod reaches it.
- **A8** The culture tests use a made-up culture as well as the four named ones, because `InvariantGlobalization`
  makes every named culture format as the invariant one.
- **A9** The four producing steps sit in the `check` matrix and `native-aot` jobs, not in jobs of their own;
  the bytes travel by `actions/upload-artifact` and `actions/download-artifact`.
- **A10** The comparing job's verdict lives in `.github/compare-trails.ps1`, a file the repo's tests run, not
  inline in the workflow.
- **A11** The `NextLong` rows draw from the input pair itself, so both ends of the span are on the line.
- **A12** The allocator's two actions are folded apart, as the number rows are.
- **A13** The `EntityId` overload of `RandomSource.ForEntity` gets no row of its own; it casts to the `long` one.
- **A14** The trail-drift throwaway branches from `main`, not from this goal, so main's gate stays green on it.
- **A15** The `--json` summary's counts and fingerprints are read back from the written file.
- **A16** A mod's sections are written after every engine section, and the stand-in mod writes rows of its own.
- **A17** The nightly comparison commit is found with `git rev-list -1 --before=<cutoff> origin/main`, never
  from the reflog.
- **A18** The nightly job is tried before merge on `nightly-try/**` alone, with no `paths` filter beside it.
- **A19** The deliberate slowdown replaces `Fixed64`'s multiply with a shift-and-add product, the one engine
  path the compared scenario is made of; turning off inlining measured only 1.36x on the runner.

### Decision records in progress.md

- A new `econ` verb, or an `econ bench` mode that writes what each scenario `Produced`? (T1) - a verb.
- What form does the trail take? (T1) - text, edge results plus a fold per row.
- Which inputs, how many, and how is the fast tier's set reduced? (T1) - the fingerprint tests' recipes,
  250,000 a row, a prefix of the same set for a fast test.
- The section names, the `--json` fingerprint, and the one input `m1-acceptance` changes (T1).
- Where the producing steps sit, how the bytes travel, and how a mismatch is reported (T4).
- How the commit to judge against is found (T8) - from history, with the cutoff printed.
- When and where the nightly job runs, and how it is seen before merge (T8) - 09:20 UTC on
  `ubuntu-latest`, by hand, and on `nightly-try/**`.
- Which engine path carries the deliberate slowdown (T9) - the multiply, by construction, not by the JIT.

### Notes for review, with their reasons

- `.github/workflows/ci.yml` (CI): the four producing steps, the four uploads and the `compare-trails` job -
  this goal's own work; `.github/` is open to agents.
- `.github/compare-trails.ps1` (CI, new): the comparing job's verdict in a file so its own failures can be
  tested (A10).
- `.github/comparison-commit.ps1` (CI, new): the nightly job's comparison commit, in a file the tests run.
- `.github/workflows/nightly.yml` (CI, new): the nightly benchmark job itself.
- `src/Economicon.Core/PublicAPI.Unshipped.txt` (the declared public API): the section declaration a mod uses
  is a new public type, which goal.md's *Owner files* allows with a reason.
- Four tests in `tests/Economicon.Cli.Tests/EngineTrailTests.cs` moved to the slow tier and the trail cached,
  for runner contention. Nothing was deleted, skipped or loosened; each still runs in `check.ps1 -Full` and in
  every CI job.

### Still parked for the owner

- **Q1 (T4):** should the quick check's one-second-per-test rule apply while the whole check runs?
  `PublicApiGateTests` runs the fast gate six times inside the full gate, and on a loaded hosted runner an
  arbitrary fast test - never one of this goal's - exceeds the inner limit and takes the leg red with it. It is
  about a process file and about a time limit, the two kinds this goal may not answer. It blocks no task, but
  it is what makes a goal branch's CI runs unreliable: it cost this goal several re-pushes, and it has now
  appeared on all four legs.

### Follow-ups (not tasks; no *Done when* item needs them)

- `econ hash-trail engine --out ""` dies on an unhandled `ArgumentException` (exit 127) instead of an
  `ExitCode`; one `catch (ArgumentException)` closes it. `econ diag --runs` has the same pre-existing hole.
- `src/Economicon.Cli/IdKeys.cs` and `RandomRows.cs` carry the literal `testmod:pricing` as a fixed hash
  input. It creates no dependency on the mod, but it reads against "No engine file names the mod" and is
  cheapest to change now: changing it moves the trail's bytes and the recorded hash.
- `HashTrailCommand.Run` takes exactly one trail name, so a second trail would mean editing the verb's usage
  text. `m1-acceptance`'s recorded path (one more section) needs no such change.
- A declared section that writes no lines vanishes from `--json` with no error; reachable once the mod loader
  lands (M6).
- `HashTrail.Write` does not refuse two sections of the same name, and the writer it hands a section mislabels
  lines written after `Write` returns. Mod misuse only; no engine path reaches either.
- The engine now answers the new mutable-static rule two ways (an immutable array for its own tables, a
  read-only span property for a mod that cannot take that reference). A line in the moddability docs would
  save a mod author the search.
- `compare-trails.ps1` reports each file against the reference, so a per-OS difference is listed twice; one
  extra line saying "these two agree with each other" would read better.
- The nightly job will report the four newer scenarios as not compared until this branch has been on `main`
  for a day, and `engine:fixed-math`'s absolute budgets can break on a noisy runner even with no slowdown -
  the ratio is what judges. Any false alarm is parked with its numbers, never tuned away.
- Three smaller ones carried from earlier tasks: a row per draw kind on `ForEntity`'s `EntityId` overload, the
  allocator's two refusals as outcomes, and `diag --json` and `bench --json` still ending with the writer's
  newline.

### The gate

`pwsh -NoProfile -File scripts/check.ps1 -Full` at the branch head: **`GREEN in 153.0s`** (build 37.8s, all
tests 113.3s, guard scan 1.9s), with the five notes above. The adversary ran it itself in a clean worktree:
`GREEN in 145.0s`. Before any of the goal's code (`f098850`): `GREEN in 80.5s`. After all of it, measured with
nothing else running (`55fbf0e`): `GREEN in 184.9s` - so the goal adds about **1 minute 45 seconds**, all of
it in the slow tier. The fast gate, which a session runs between steps, is unchanged at about 7 seconds. The
game repo `../tradegame-game`, built against this worktree with no file of its own changed: `GREEN in 7.4s`,
exit 0.
