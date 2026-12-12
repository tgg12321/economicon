# Progress

## 2026-12-12 — Planned 10 tasks

Planned from `goal.md` (approved, feature, parent `m2-commands-persistence`). The ten *Done when* items are
copied verbatim into `plan.json`'s `outcomes`; every task's acceptance criteria trace back to one of them.

**Why 10 tasks and not 8.** goal.md's *Approach* sketches eight steps and its *Risks and unknowns* asks for the
research spike, the format, the verb, the refusals and the CI check as separate tasks for context size. Three
*Approach* steps carry more checkable behaviour than one 30–45 minute session can hold:

- step 2 (the format) splits into the spike plus the engine-version and exit-code decisions (T2), the writer,
  reader, document, golden and listing (T3), and the bounded, fuzzed reader with its three refusals (T4), which
  is a whole *Done when* item of its own;
- step 7 (the budget and TestMod) splits into the three TestMod proofs (T8) and the bench scenario with its
  baseline and the nightly job (T10);
- the NativeAOT CI replay check (step 6) is small on its own and needs the same verb and run-folder replay as
  the bench scenario, so it rides with T10 rather than taking a session to add one workflow step.

That keeps every task at five acceptance criteria or fewer, each a vertical slice that leaves the repo green.

**`m2-snapshots` is on `main`, so nothing in this goal is blocked.** goal.md was written while it was still on
its branch and marks the snapshot-start item **[waits]**. Checked this session:
`git log --oneline main -1 -- src/Economicon.Persistence/WorldSnapshot.cs` gives `a1c8481 feat: write a snapshot
as compressed chunks and read it back`, and `git merge-base --is-ancestor a1c8481 main` succeeds; no
`goal/m2-snapshots` branch remains locally or on origin, and `work/m2-snapshots/plan.json` has all 12 tasks
passing. T9 is therefore planned as an ordinary task with `blocked_by: null`, still ordered late because it
builds on the format (T3) and the replay call (T6), per *Approach* step 0's "waiting work is planned after
every task that needs nothing new".

**Risks placed early.** The two risks that could change the shape of everything else sit in T1 and T2: the
hash-interval split (today `WorldBuilder.HashInterval` is one number, set from the scenario's checkpoint
interval and read at `World.Tick.cs:75`, so separating debug hashing from the checkpoint trail must move no
committed hash trail — T1's last criterion lists anything it does move) and what identifies the engine version,
which decides how often a committed replay golden goes stale. Thread-count leakage is proved in T6 (1 and 8 in
both directions) and again in T8 for a mod; the tight 1.1 × budget is measured in T10, which reports both parts
so a miss shows where.

**Owner files the plan expects to change**, each narrow and with a one-line reason here when it happens:
`PublicAPI.Unshipped.txt` in `Economicon.Sim` (T1), `Economicon.Core` (T2) and `Economicon.Persistence`
(T3, T6); `.verified.*` goldens for `econ info --json` (T2), the replay byte form and the `econ help --json`
format listing (T3, T7, T9), `econ run --json` and `report.json` (T5) and `econ replay --json` (T6);
`benchmarks/baselines.jsonl` for the replay scenario's first baseline on the owner's PC, and `ci.yml` /
`nightly.yml` for the native replay check and the nightly bench (T10). No process file is touched.

No question is parked: every choice this goal leaves open is listed under *Agents decide*, and each one is the
first acceptance criterion of the task that makes it (T1, T2, T4, T5, T6, T9).
