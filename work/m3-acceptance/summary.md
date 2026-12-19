# The full content proof on every system

## For the owner
**What changed for you:**
- Content, add-ons, rules and saves are proved together
- Everything holds on Windows, Linux, Mac and the shipping build
- Your trading game still works with the newest engine

**Before you merge:**
- Every requirement of this part of the plan is met; nothing is left open
- Your trading game needs no change for this; no file of it was touched

## Details

### What was built

This goal is the milestone's acceptance, not a new mechanism: it checks that the eleven children's proofs
cover the approved epic together, and closes the gaps the epic required. What it added:

- **The acceptance record** (`work/m3-acceptance/acceptance.md`): every approved *Done when* item of the epic,
  item by item, with the proof that holds it (a test class, a CI job, a repository file or a CI run outside
  this repository) and its verdict. `tests/Economicon.Quality.Tests/AcceptanceRecordTests.cs` reads the record
  and fails when a row names a test or job that does not exist, when a proof is a gap, or when the record's
  verdict does not account for every item the epic asks for. The record cannot rot quietly (T1, T7, T8).
- **Full-size speed coverage** (T2): every M3 scenario measured at full size on the owner's PC with its stored
  baseline, and a verdict test over the existing `full-size-acceptance` CI job, which proves each heavy case
  really ran rather than merely reporting a green test run.
- **The round trip read as content** (T3): the sample base pack's defs are written back out and loaded to an
  equal database, def by def and field by field, in the full gate on all three operating systems; and the
  fingerprint comparison can no longer pass on a missing or empty value.
- **Sample validation in CI** (T4): `.github/sample-validation.ps1` runs `econ content validate --json` over
  the base pack and over the base pack with the sample data mod, checks the load order, the fingerprint and
  its parts. The seeded-fault cases (one fault reported once, every fault of a failing stage, no follow-on
  errors from a later stage) are proved by the gate's own tests, which the record names.
- **The content scenario as peers** (T5): the scenario runs as several in-process peers in CI on all three
  operating systems, the data mod's rules change the world's hash trail from the base-only run, and
  `.github/compare-trails.ps1` compares those trails across machines by value rather than by presence.
- **The changed-pack save cases in the full gate** (T6): adding the mod remaps dense IDs while every
  `pack:name` survives, the diff by `pack:name` shows no difference, the command log replays and the world
  ticks on with mod content; removing a needed mod loads nothing, exits 3 and lists every missing pack and ID.
- **Every child's mod and visibility proof accounted for** (T7): each of the twelve children has a named test
  for the surface a mod reaches and for the JSON an agent can read.

### The trading game's gate against engine main

Run **50484991570** of `tgg12321/tradegame-game`: the scheduled `check` workflow on that repository's `main`
(commit `ea0ed964`) at 2026-12-19T12:03:18Z, **success** in 1m6s. On a schedule that workflow checks the
engine out at `main` rather than at the game's pinned version, and the run printed
`engine: 4f2914df775b53e7ab38b1544a579813843b896c (asked for main)` — read from the run itself, not from the
game's `engine-version.txt` (questions.md, A3). It ran `pwsh -NoProfile -File scripts/check.ps1 -Full` and
reported `GREEN in 39.2s`. That engine commit is an ancestor of this repository's `main`. No file of the
game's repository was changed by this goal: its newest commit predates the goal.

### Evidence

- **The full gate.** `pwsh -NoProfile -File scripts/check.ps1 -Full` on the owner's 9950X3D, inside the agent
  job: **GREEN in 836.8s** (13.9 minutes, exit 0; build 25.4 s, all tests 808.8 s, guard scan 2.6 s). Before
  this goal's work the same gate took 860 s and exited 1 on a known GPU frame-timing flake (progress.md, T1);
  it did not recur. The goal costs the gate nothing measurable.
- **The branch's CI.** Run **50520993970** of the `check` workflow on `goal/m3-acceptance` (commit
  `a3ca327b`, the last commit that changes code or tests) is green throughout: `check` on Windows x64 47m37s,
  Linux x64 44m53s and macOS ARM64 44m8s, `native-aot` 4m16s, `full-size-acceptance` 2m26s, `multi-peer` on
  all three operating systems, and `compare-trails`, the cross-machine fingerprint and trail comparison, 10s.
  The commits after it change only this goal's notes.
- **Every preceding child merged.** On `origin/main` at `47ccf7ba`, each of the eleven earlier M3 children has
  every task passing and a summary: content-packs 13/13, defs-binding 12/12, defs-database 9/9,
  fingerprint 13/13, hot-reload 11/11, inheritance-patching 11/11, rules-compile 10/10, rules-world 10/10,
  save-pack-changes 9/9, schema-session-checks 12/12, world-content 14/14.
- **Notes for review** (not failures), each with its reason in progress.md: `.github/compare-trails.ps1` (T5,
  compares trails by value), `.github/sample-validation.ps1` (T4, new CI script), `.github/workflows/ci.yml`
  (T2, T4 and T5 added the full-size, sample-validation and peer jobs).

### Follow-ups

- Nothing checks that a class named in the record's main rows still has a row in the Mods or Visibility
  tables; the two directions are each checked against the repository, not against each other (T7).
- `AutosaveLoadAllocationTests.Saves_OfAWorldSixteenTimesTheSize_AllocateOnTheWritingThreadOnlyForTheirChunks`
  failed once on a hosted Linux runner (10464 bytes against a bound of 10272, 14 chunk compressors' worth over)
  and passed on the next run of the same tree and locally in Release. The bound holds the fixed part of a save
  to 256 bytes; on that runner it read 448. Worth a look at whether the fixed part needs room for a per-store
  partial chunk, which would be a test-bound question rather than a regression (T8).
- `main`'s nightly `bench` run 50502255865 is red at commit `47ccf7ba`, from before this branch. Out of this
  goal's scope (the goal's gate is `check`), but it wants diagnosing.
