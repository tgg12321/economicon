# Sample C# mod: a store, a system, a def type and a screen, proved on three systems

- **Status:** approved
- **Size:** feature
- **Created:** 2026-12-22, drafted by Claude under the owner's approval of 2026-12-22
- **Parent:** m6-code-mods
- **Repo:** economicon

## For the owner
**Name:** A sample mod, proved everywhere
**Summary:** A small example mod with its own code, built the way a modder would build one. It adds something new to track, a rule that runs every step, a new kind of content and a screen. It doubles as the starting point for real modders, with a short guide.
**You'll get:**
- A working example mod to copy from
- A short guide from an empty folder to a running mod
- Proof that it works on Windows, Linux and Mac

## Why
Design §13 accepts M6 on this mod, and §12 asks for a sample C# mod that the tests load. The other three goals
prove their own parts with test mods; this one proves them together, as a modder meets them.

## Done when
- [ ] `samples/SampleCodeMod` builds from the SDK package only, outside the engine's solution, and comes out as a
      pack folder.
- [ ] Loaded beside the sample base pack through the mod loader, it adds a store, a system that writes it, and a
      def type with defs of its own; `econ inspect` shows the store changing and `econ content` shows the defs.
- [ ] A data-only pack patches one of its defs, so a mod can be modded.
- [ ] No file under `src/` and none in `samples/SampleBasePack` names it (test).
- [ ] The run gives the same state hash at 1, 2, 8 and 32 threads, on all three systems in CI, and when replayed;
      a save made with it loads; two in-process peers with it stay equal.
- [ ] A tick with the mod allocates 0 bytes after warm-up.
- [ ] A tier A variant is refused at a two-peer session start and runs alone; a variant with a banned call fails
      its own build.
- [ ] `docs/modding/code-mods.md` goes from an empty folder to a running mod; a test runs its commands. It says
      plainly that mod code is not sandboxed.
- [ ] **Screen.** The mod adds a screen that shows its store, opened from the sample screen; its widgets are in the
      UI tree and a screenshot matches its reference on all three systems. [waits: `m5-layout-files`,
      `m5-sample-screen`]

## Scope
**In:** the sample mod, its tests and CI steps, the guide, each remaining item of the epic's *Done when*.
**Out:** gameplay; new engine features beyond the smallest public member the mod proves is missing (listed in the
summary); publishing.

## Decisions already made
- Synthetic content with no game meaning, as in `SampleBasePack`.
- The screen is its own last task, so the rest is done and reviewable before the UI milestone ends.

## Approach
Write the guide's steps first as the failing test, then the mod. **Rejected:** growing `testmods/TestMod` into
the sample (it references engine projects directly and holds many special cases a modder should not copy).

## Performance
0 bytes per tick after warm-up. No time budget: the sample is small.

## Moddability
The goal is the proof.

## Agents decide / owner decides
**Agents decide (record the choice in progress.md):** names within the synthetic style, arithmetic, file layout,
the guide's structure.
**Owner decides:** nothing expected; take the recommendation and log it as "Owner review:" (owner, 2026-12-22).

## Risks and unknowns
The first real use of the package and the loader together will find gaps: fix those the *Done when* items need,
and list the rest as follow-ups.

## Dependencies
`m6-mod-loader`, `m6-mod-sdk` and `m6-code-fingerprint` on `main`.

## How the owner will check it
Follow the guide, or run `econ run` on the sample scenario with the mod's folder.
