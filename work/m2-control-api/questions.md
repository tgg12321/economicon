# Questions for the owner

## Q1 (T8, 2026-12-15): Merge the finished looking-inside work before this goal needs it?
**Decision:** Shall the finished work that lets Claude look inside a world be merged before this goal reaches it?
**Why it matters:** Two of the things Claude must ask a running world for, reading its state and watching a value change, are finished but are not in the shared copy yet.
**Choices:**
- **Merge that finished work first** (recommended): the last two steps of this goal can be built, the whole promise is kept, and nothing is built twice.
- **Build this goal without those two requests**: Claude can start, step and change a world but cannot read its state or watch a value through the new command.
- **Build on a copy of the unmerged work**: work carries on now, but this goal's review would also cover work you have not approved yet.
**Recommendation:** That work is finished and passing on its own, so merging it costs nothing and keeps this goal whole. Everything else here is built meanwhile.
**Question:** The query and watch methods (T8) and the first *Done when* item's end-to-end drive (T9) need the state-query, watch and `econ inspect` code from `m2-queries-watches`, which is not on `main`. Should those two tasks wait for it on `main`, drop to what is on `main`, or merge `goal/m2-queries-watches` into this goal's branch?
**Context:** `src/Economicon.Cli/Verbs.cs:25` lists ten verbs and no `inspect`; `grep -rn "StoreQuery\|StateQuery" src/` finds nothing, and no watch type exists on this branch. Field images and snapshots *are* on `main` (`src/Economicon.Sim/GridStoreImage.cs`, `src/Economicon.Persistence/WorldSnapshot.cs`), so T5's field image and snapshot methods are unaffected. On `origin/goal/m2-queries-watches`, T1-T8 of that goal pass (queries, watches, `econ inspect`, snapshot queries, `--image`); only its bench baselines and mod proof are left, and it is itself parked on an owner question (`work/m2-queries-watches/status.md` there: Health `stuck`, 2026-12-12). The epic's sequencing line (`work/m2-commands-persistence/goal.md:536`) says this goal starts when the children it depends on are on `main`.
**Options:**
- **Wait for `main`** (recommended): the owner merges `goal/m2-queries-watches` (after answering its own parked question); T8 and T9 then merge `main` into this branch and build on reviewed code. Cost: T8 and T9 idle until then; T1-T7 cover the other six *Done when* items meanwhile.
- **Merge `goal/m2-queries-watches` into `goal/m2-control-api`**: unblocks immediately, but carries another goal's unreviewed, owner-unapproved work into this branch, so this goal's adversary round and pull request would cover both, and a later change to that work on `main` would have to be reconciled.
- **Drop query, watch and the `econ inspect` cross-check from this goal**: breaks the epic's item 13 and the goal's headline *Done when*, and the methods would need a follow-up goal. Not recommended.
**Answer:** Wait for main (recommended), decided by the orchestrator 2026-12-15 under the owner's order to decide and log rather than wait on him. m2-queries-watches is finishing now; the orchestrator merges it to main and then merges main into this branch. Keep T8/T9 blocked until main has it; work the other tasks meanwhile.
