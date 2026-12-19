# Progress

## 2026-12-19 - Planned 7 tasks

The goal is planned in seven tasks: two that measure (T1, T2), three that cut (T3, T4, T5), one that confirms
the cut and the loading speed (T6), and one that proves the reload tick over ten Release passes and settles
the allowance (T7). Each leaves the repo green; T3 to T5 are sequential because they change the same loading
pipeline.

**Why measurement is two tasks.** *Done when* item 1 asks for peak live memory, retained objects and roots by
stage, allocated bytes, promoted bytes and collection pauses, separately, with stated boundaries. T1 builds
the measurement and takes the whole-load figures plus the before-side benchmark numbers; T2 attributes the
peak to roots and sets the target from it. Splitting them keeps each session's reading small and means the
target is set from attribution rather than from one total.

**Why the cuts are measurement-gated.** The investigation at `econ-watch/codex/loadmem.out` is an unprofiled
hypothesis (goal.md, *Risks and unknowns*), so T3's share, and whether T4 and T5 are needed at all, come from
T2's attribution. T4 and T5 each begin by re-measuring against the target: if the target is already met, the
task records the numbers and leaves the change out rather than making a change nothing measured asks for
(workflow doc, *Keep the goal the size it was approved at*). T3 is first because the read stage's retention -
every def file's value table and source alive until the last pack is read (`DefSet.Of`, `entries` holding
`ContentValue` bodies into the resolving stage) - is the largest estimated contributor and the one the
hot-reload goal named as the real fix.

**Ordering of the risky parts.** Everything under *Risks and unknowns* is settled before the work that
depends on it: the unverified ranking in T2, source fidelity and error ordering in every cut task's criteria,
inheritance and patch order in T4, speed trade-offs in T6, and "memory is not a pause guarantee" in T7, whose
criteria cover both outcomes.

**Files these tasks are expected to change, with reasons due at the time:**

- `benchmarks/baselines.jsonl`, T7, the `engine:reload-under-load` line only, and only after the ten-pass
  proof succeeds (goal.md authorizes this one re-recording).
- a declared public API file (`PublicAPI.Unshipped.txt`), T5, only if compacting provenance changes a public
  signature while keeping observable behavior.

No task needs a process file.

**Planning-time facts checked in the repo, for the sessions that follow:**

- The fixture is `PatchedContentLoad` over `ContentReadLoad`'s pack: 24,500 defs bound per tick
  (`ContentReadLoad.Defs` less 500 removes plus 5,000 added), two references per def.
- The reload allowance lives in `EngineSuite.ReloadUnderLoad.cs` as `MaximumMilliseconds = 100`, with the
  median and 99th percentile at `TimeSpan.MaxValue`; the baseline line for it is `benchmarks/baselines.jsonl`
  line 40, `engine:reload-under-load`.
- One scenario runs with `econ bench --only <scenario> --json`; `--record` writes the baseline file.
- The repository has no heap-profiling tool installed and no local tool manifest, so T1's method decision
  starts from what the runtime itself offers.
- `econ content validate --json` carries the load fingerprint, its three parts and the content hash, which is
  the cheapest witness that a change left the result byte-identical.
