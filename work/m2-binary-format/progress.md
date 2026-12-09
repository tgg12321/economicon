# Progress

## Planned 9 tasks (plan, 2026-12-09)

`plan.json` holds the plan: the ten *Done when* items of goal.md as outcomes, copied verbatim, and 9 tasks
whose acceptance criteria trace back to them.

**Why 9 and not 6 to 8.** goal.md asks for two spikes and asks that each be a task apart from its
implementation (*Risks and unknowns*, "Context size"). Folding either into the work it decides would put a
measurement, three decision records and a public surface in one session.

Order and why (goal.md, *Approach*):

1. **T1** is the spike of step 1: two integer encodings and two reader and writer shapes timed on the
   `serialize-load` shape with hand-written record code, before any public surface exists. It also settles
   the format exception, since every later task throws it. Risk "canonical bytes against speed" is answered
   here.
2. **T2** builds the fixed-size kinds, the exception and the first golden file. It merges `origin/main` first:
   no golden helper is on `main` today (`git grep -i verified` finds only rules and docs), but another lane
   may land one. Risks "bound checks that overflow" and "making IDs from bytes" start here.
3. **T3** adds the variable-length kinds, the limits and a refusal per reason, including the prefix edge
   values and the 2 GB claim.
4. **T4** is the fuzz run, and records the first CI run with the golden test green on the three systems.
5. **T5 to T9 wait on `m1-determinism-analyzers` reaching main** (goal.md, *Approach*, step 0). On 2026-12-09
   that branch has its project, five analyzers' worth of files and tasks T1 to T3 passing; its generator
   (its T6) is not built and nothing of it is on `main`. T5 is the generator spike, T6 the generator, T7 its
   compile errors, caching proof and the fuzz run over a generated reader, T8 `serialize-load` with its first
   baseline and the native run in CI, T9 TestMod's struct and the last recorded evidence.

**How the wait works.** The waiting tasks are planned with `blocked_by: null`, so nothing has to be cleared
if the analyzers land while T1 to T4 are built. T5 merges `origin/main` first; if `src/Economicon.Analyzers`
is not there, its session sets `blocked_by` to "waits on `m1-determinism-analyzers` reaching main" and stops
(T6 to T9 depend on T5, so none of them can start). A later session that finds that reason on T5 runs
`git fetch origin` and, if `src/Economicon.Analyzers` is on `origin/main`, clears it and does the task. This
is not an owner question. The cross-machine hash comparison counts for the *Gates* item only once
`m1-ci-hash-compare` is on main; its absence blocks nothing.

**Settings and owner files the tasks expect to change, each with a one-line reason when it happens:**
`src/Economicon.Core/PublicAPI.Unshipped.txt` (T2, T3, T6), new `.verified.*` files (T2, T3, T6, T7, T9),
`src/Economicon.Analyzers`' release-tracking files (T7), `.github/workflows/ci.yml` (T8),
`benchmarks/baselines.jsonl` (T8, a first baseline only), and `quality/Economicon.props` only if T5 finds the
generator does not reach the projects that declare marked structs. No task needs a process file.

**Notes for whoever works the tasks.**
- goal.md, *How the owner will check it*, step 3 names `work/binary-format/progress.md`; this file,
  `work/m2-binary-format/progress.md`, is the one meant.
- `EntityId`'s constructor is internal and takes `(int slot, uint reuse)`; the reader lives in
  `Economicon.Core` and uses it as it is (`src/Economicon.Core/EntityId.cs:21`).
- `NamespacedId.ReasonItIsNotAnId` is internal and returns the reason as text without throwing
  (`src/Economicon.Core/NamespacedId.cs:125`), so a read can refuse a bad ID with the format exception and
  not by catching `ArgumentException`.
- `.gitattributes` sets `* text=auto eol=lf` and marks `*.bin` binary; the golden format's record (T2) says
  how its files keep the same bytes on all three systems.
- The engine's bench scenarios are declared in `src/Economicon.Cli/EngineSuite.cs`; the NativeAOT job
  publishes `benchmarks/Economicon.Benchmarks` for `diag-load` (`.github/workflows/ci.yml:70`).
