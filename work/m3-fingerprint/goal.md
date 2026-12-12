# Spotting when two setups' mods differ: the canonical def form and writer, the round trip, the content fingerprint and its parts in `econ content validate --json`, the cross-machine fingerprint check and the fingerprint bench

- **Status:** approved
- **Size:** feature
- **Created:** 2026-12-12, drafted by Claude under the owner's approval of 2026-12-12 (he reviews decisions after the fact), from the approved epic's Breakdown (child 5). The epic names no choice for this child for the owner in advance, and no choice here clears the owner's bar (workflow doc, *Stop for the owner*), so *Owner decides* holds the guardrails only
- **Parent:** m3-content-data-mods
- **Repo:** economicon

## For the owner
**Name:** Spotting when two setups' mods differ
**Summary:** The engine gets one short code that sums up the loaded mods, their versions and order, and the content they produce. It comes out the same on every machine, so two setups can be compared at a glance, and content written back out to files loads to the same code.
**You'll get:**
- One code that changes whenever the mods or their content change
- The same code on Windows, Linux, Mac and the build games ship as
- Loaded content written back out as files that load exactly the same
- The code and what went into it shown by the content check

## Why
Design §7 says the content fingerprint must match in replays and at multi-peer session start, so two setups
that would simulate differently are refused before they diverge. The epic's **Round trip** item asks that the
loaded sample base pack be written back out as def files that load to an equal database with the same
fingerprint, and that CI fail unless the sample pack's fingerprint is byte-identical on every machine and in
the build games ship as. Today `econ content validate` loads, validates and prints defs (`m3-content-packs`,
`m3-defs-binding`, `m3-defs-database`, `m3-inheritance-patching`), but nothing in `src/` computes a content
fingerprint and nothing writes defs back out as files.

`m3-schema-session-checks` compares this fingerprint at session start and in replays; `m3-hot-reload` and
`m3-save-pack-changes` build on it too.

## Done when
Items and clauses marked **[waits]** need work that is not on `main` when this goal starts. Their tasks are
planned after every task not marked [waits] (see *Approach*, step 0). Everything else this goal uses is on
`main`: all of M1 (with `m1-table-stores-hashing`'s xxHash3 helper, `m1-world-schedule`'s module list and
`m1-ci-hash-compare`'s comparison job), `m3-content-packs`, `m3-pack-dependency-versions`, `m3-defs-binding`,
`m3-defs-database` and `m3-inheritance-patching` (the sample data mod and `engine:patched-content-load`).
- [ ] **The canonical form and writer.** A public call writes a loaded defs database back out as def files in
      one canonical form (the choice and its rules documented beside the content format). The form is the
      same bytes on every machine for the same database: fields in their def type's declared order, numbers
      in one exact text form, no dependence on the order a dictionary, a file system or a thread gives. A
      golden file records the sample base pack's written form.
- [ ] **The round trip.** The sample base pack loads; the writer writes its defs out; those files load to a
      defs database equal to the first, def by def and field by field, with the same content fingerprint. The
      same holds for the base pack with the sample data mod loaded after it, and for TestMod's def type. The
      test runs in `check.ps1 -Full` and in CI on all three operating systems.
- [ ] **The fingerprint.** A public value holds the fingerprint and its three parts: the pack list with
      versions in load order, the module list with versions, and the content hash, an xxHash3 through the
      engine's existing helper over the canonical form of the resolved content that affects the sim, every
      def type's defs included. Two fingerprints can be compared part by part, so a later refusal can name
      what differs. Tests show it changes when a pack is added or removed, when two packs swap order, when a
      pack's or module's version changes, and when one field of one def changes, and that it does not
      change when the same packs are read from a copy of their folders elsewhere on disk or with their files
      listed in another order.
- [ ] **Visible in the content check.** `econ content validate --json` prints the fingerprint and its parts
      (pack list with versions in load order, module list with versions, content hash); the text output
      prints the fingerprint. A golden file records the sample packs' output.
- [ ] **The same fingerprint on every machine.** CI's cross-machine comparison collects the sample base pack's
      fingerprint (with and without the sample data mod) from Windows x64, Linux x64, macOS ARM64 and the
      NativeAOT build and fails unless all are byte-identical; it fails too if a value is missing.
- [ ] **The fingerprint budget.** `econ bench` has the fingerprint scenario in *Performance*. On the owner's PC
      in Release it exits 0 within budget, with a newly committed baseline for that PC; the numbers are in
      progress.md. The scenario joins the nightly CI benchmark job.
- [ ] **A mod can use it.** Tests run in-process with TestMod in the module catalog, through the public API
      alone, and show:
      - adding the sample data mod changes the fingerprint, and the round trip keeps it;
      - TestMod's def type is written, read back and fingerprinted with no code beyond its registration, and
        TestMod's version appears in the module list part;
      - **[waits]** patching one world setting in the data mod changes the fingerprint (world settings become
        base-pack defs in `m3-world-content`; until then the clause above on one field of one def covers the
        mechanism).

      No engine file, test helper or base-pack file names the data mod or TestMod (`git grep` in the summary).
- [ ] **Gates.** `pwsh scripts/check.ps1 -Full` is green here. It is green in `../tradegame-game` built against
      this worktree, with no file in that repo changed. CI on the goal branch is green: the three OS jobs, the
      NativeAOT job and the hash comparison job with the fingerprint check.

## Scope
**In:**
- The canonical def form, the public writer and its documentation.
- The round trip of the sample base pack, the sample data mod and TestMod's def type.
- The fingerprint as a public value with three comparable parts; its computation through the existing xxHash3
  helper.
- The fingerprint and its parts in `econ content validate` (text and `--json`).
- The cross-machine fingerprint check in CI, NativeAOT included.
- The fingerprint bench scenario, its first baseline and the nightly job.

**Out:**
- Checking the fingerprint at session start or in replays, and the refusals that name a pack or module
  (`m3-schema-session-checks`).
- Recording it in saves and the remap (`m3-save-pack-changes`); refusing a hot reload (`m3-hot-reload`).
- World settings and tunable defaults as defs (`m3-world-content`); this goal hashes them once they are defs,
  like any other.
- Mod assembly hashes in the fingerprint (M6, epic *Out*).
- Any change to `tradegame-game`.

## Decisions already made
- **What the fingerprint hashes** (epic): the resolved content that affects the sim (world settings included,
  since chunk size decides the per-chunk random streams), the pack list with versions in load order, and the
  module list with versions, with xxHash3 through the helper `m1-table-stores-hashing` added.
- **Where it must match** (epic): in replays and at multi-peer session start. Saves record it but do not
  require it.
- **Def values are tier L inputs**, not in snapshots or the hash trail; the fingerprint is how a difference in
  them is caught (epic).
- **Module versions match exactly** (`m2-run-reports`, Claude 2026-12-09).
- **Decimal numbers round by the owner's 2026-12-07 rule**; the canonical form writes the value the database
  holds, so reading it back gives the same value.
- **No new packages.** `System.IO.Hashing` is already referenced by `Economicon.Sim`.

## Approach
0. **Blocking rule.**
   - The epic starts this child when `m3-inheritance-patching` is on `main`; it is, as are its M1 needs.
   - The world-setting clause of **A mod can use it** needs `m3-world-content`. If it is not on `main`, that
     task is blocked "waits on `m3-world-content` reaching main".
   - A task that needs other work merges `origin/main` first. A blocked task is not an owner question; the
     orchestrating session restarts the autopilot when the work lands.
   - Waiting work is planned after every task that needs nothing new.
1. **The canonical form**: a short research spike (how established tools write a canonical JSON form and pin
   number text), the decision record, the documentation.
2. **The canonical writer** and its golden file.
3. **The round trip**: base pack, base pack with the data mod, TestMod's def type.
4. **The fingerprint value and its parts**: the change and no-change tests.
5. **`econ content validate`**: text and `--json`, golden files.
6. **The cross-machine check** in CI's comparison job and the NativeAOT job.
7. **The fingerprint bench**, its baseline and the nightly job.
8. **[waits] The world-setting clause** (`m3-world-content`).

About 8 tasks.

**Rejected:**
- **Hashing the def files as they are on disk.** Two pack sets that resolve to the same content would differ,
  and whitespace or comments would change the fingerprint; the epic hashes the resolved content.
- **Hashing an in-memory layout directly.** Field order, padding and number layout can differ between the
  regular and native builds; the canonical form is one byte sequence both builds produce.
- **One opaque number with no parts.** A refusal could not say what differs; the epic asks for the parts.

## Performance
| Scenario | Budget | Where the number comes from |
|----------|--------|-----------------------------|
| the fingerprint of the patched `content-load` (`engine:patched-content-load` loaded) | median ≤ 70 ms | the owner, 2026-12-12, from the measured 59.7 ms |

The fingerprint is computed when content loads, never per tick, so it adds no per-tick work and no per-tick
allocation. The budget is measured early (with task 4); a met budget stands and is tightened, never loosened;
a miss is parked as an owner question with the numbers. The first baseline for the owner's PC is committed; no
existing baseline is re-recorded. Fast tests stay within the gate's per-test limit; the cross-machine and
full-size runs go in the slow tier.

## Moddability
A data mod's defs, a module-registered def type's defs (TestMod's today) and every pack's version and place in
the load order count in the fingerprint with no extra code. A mod sees the same fingerprint value and parts
through the public API that the engine's tools print.

## Visibility
`econ content validate --json` prints the fingerprint and its three parts; the text output prints the
fingerprint. The canonical writer's output is plain def files a person or agent can read and diff.

## Agents decide / owner decides
**Agents decide (record the choice in progress.md):**
- the canonical form written back and hashed (epic *Agents decide*): field order, number text, how lists,
  records, references, rules and absent fields are written, file layout of the written pack;
- what "affects the sim" leaves out (for example a text field no system reads), documented, with the default
  to include when unsure;
- the fingerprint's text form (width, prefix) and how the three parts combine into one value;
- where the fingerprint is computed (`Economicon.Sim` already holds the xxHash3 helper and module versions,
  and `Economicon.Content` sits below it);
- whether the writer is reachable from `econ` (for example a `content write` verb) or only through the public
  API and tests;
- the bench scenario's name, `--json` field names, internal naming and file layout.

**Owner decides (park in questions.md):**
- loosening any budget, provisional or not;
- re-recording an existing baseline;
- any package;
- anything that weakens a check (a machine left out of the comparison, a CI step allowed to fail);
- any departure from the design or the epic, such as leaving world settings or the module list out of the
  fingerprint, or making saves require it.

## Owner files this goal may change
These are marked open in `quality/protected-paths.txt`. Each change is as narrow as the work needs, with a
one-line reason in progress.md.
- `src/**/PublicAPI.*.txt`: declare the canonical writer and the fingerprint value.
- `benchmarks/baselines.jsonl`: the first baseline of the fingerprint scenario for the owner's PC only.
- `.verified.*` golden files for the written sample pack and `econ content validate --json`.
- `.github/workflows/ci.yml` and `nightly.yml`: the fingerprint in the cross-machine comparison and the NativeAOT
  job, and the bench in the nightly job. No existing step is removed or allowed to fail.

## Dependencies and blocked work
- **On `main` now:** all of M1, `m3-content-packs`, `m3-pack-dependency-versions`, `m3-defs-binding`,
  `m3-defs-database` and `m3-inheritance-patching`.
- **Not on `main`:** `m3-world-content`, for the world-setting clause only. That task is blocked "waits on
  `m3-world-content` reaching main".
- **Waiting on this goal:**
  - `m3-schema-session-checks`' session-start and replay refusals, which compare this goal's value part by part;
  - `m3-hot-reload` and `m3-save-pack-changes`;
  - `m3-acceptance`'s cross-machine fingerprint gate.

## Risks and unknowns
- **Number text across machines.** A decimal written through a culture- or runtime-dependent formatter would
  break the byte-identical check; the canonical form writes `Fixed64` exactly and the cross-machine check is the
  proof.
- **The helper sits in `Economicon.Sim`, not Core.** The epic says Core; the code has `StateHash` in Sim, which
  references Content. Computing the fingerprint in Sim uses it with no new reference; the choice is recorded.
- **Round-trip equality for every field kind.** Rules, modifiers and effects (`m3-rules-compile`) are def
  field kinds too; each kind the sample packs use is covered, and a kind the writer cannot write fails with a
  clear message and a test.
- **Context size.** Plan the form, the writer, the fingerprint, the verb and the CI check as separate tasks.

## How the owner will check it
1. `pwsh scripts/check.ps1 -Full`: green.
2. `dotnet run --project src/Economicon.Cli -- content validate samples/SampleBasePack/pack --json`: exit code 0,
   with the fingerprint and its three parts; run it again with `samples/SampleDataMod/pack` added: exit code 0,
   a different fingerprint.
3. `dotnet run -c Release --project src/Economicon.Cli -- bench <the suite named in the summary> --json`: exit
   code 0, with the fingerprint scenario listed with its median (70 ms or under) and its baseline.
4. GitHub Actions on the goal branch: the three OS jobs, the NativeAOT job and the hash comparison with the
   fingerprint check, all green.
