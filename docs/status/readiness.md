# Where the engine stands

_Maintained by the orchestrator. Last updated 2026-12-14._

A short, plain-words picture of what works on `main` today, what is being built, and what is missing.
Sources: each goal's `summary.md` and `plan.json` on `main`, the goal worktrees' plans, and the engine audit
of 2026-12-13. "Goal" means a folder under `work/`; a name like `m2-saves` is that folder. "Tested" means its
checks run in the full gate and on CI. Ranked follow-ups are in [follow-ups.md](follow-ups.md).

## Simulation core (milestone 1: all 10 goals finished)
**Works and is tested**
- Exact numbers for money, prices and rates (`Fixed64`, maths in `DMath`): bit-identical on Windows, Linux
  and Mac; an amount that does not fit stops with a clear error.
- Random numbers and names (`RandomSource`; IDs written `pack:name`): the same draws on every PC and run.
- The world and its tick (`World`, the schedule): modules register their systems with ordering rules; per-
  system cost is visible. Entities and table stores: 100,000 things updated in about 2 ms.
- Fingerprints of the world each tick (state hashes) that agree on all three systems and the shipped build.
- Background work split over cores (jobs) with the same result on 1 to 32 threads.
- Orders from outside (commands) are checked; a refused order changes nothing and leaves a reason.

**Known gaps**
- A tick that fails halfway leaves a partly changed world that can be retried and saved (audit finding 2);
  `m2-faulted-world` (approved, not started) makes such a world stop until a save is loaded.
- Some registrations accept an empty or duplicate ID. No floating-point ("tier A") store path is public yet,
  which the trading game's planet code needs (audit finding 6).
- The slowest-tick budget breaks on a busy PC.

## Saves and replays (milestone 2: 7 of 14 goals finished)
**Works and is tested**
- A checked binary format for everything written to disk (`ByteFormat`), the same bytes on every system.
- Snapshots: a large world copies itself in the background in 1.5 ms with nothing allocated on the sim side.
- Play sessions: every world runs through a one-machine session shaped like multiplayer, every order logged.
- Replays: every run can be played back exactly and names the first point where it differs.
- Run reports (`econ run`, `econ sweep`) and grid stores as pictures (field images).

**In progress**
- `m2-queries-watches` (8 of 10 tasks): looking inside a running world from the command line (`econ inspect`).
- `m2-invariants-bundles` (7 of 9): rules a world must keep, and a bundle of files when one breaks.

**Approved, not started:** `m2-faulted-world` (a failed world stops), `m2-saves` (real save files that load after updates), `m2-diff-bisect` (finding
the first tick two runs differ), `m2-multi-peer-checks` (two simulated players agreeing).

**Missing:** the control API (an agent driving a running game), a save that restores a whole session.

## Content and mods (milestone 3: 6 of 12 goals finished, 3 in progress)
**Works and is tested**
- Content packs from folders or zips, ordered by what they need, with errors naming mod, file and line;
  200 mods load in under a seventh of a second. Mods can ask for version ranges.
- Defs (typed content records) bound from JSON with every error reported in one pass; one shared database
  of defs with fast lookups by number.
- Mods can add, replace, patch or remove any def, and inherit from a parent def.
- Rules written in content files compile to fast, same-everywhere code.

**In progress:** `m3-world-content` (1 of 9: a world built from the defs database), `m3-fingerprint` (7 of 8:
the content fingerprint saves and replays carry), `m3-schema-session-checks` (6 of 9).

**Missing:** rules running inside a world, hot reload, save remapping after a mod changes, a mod loader for
C# mods (milestone 6). The command line cannot check a pack's defs yet (it reports "not checked").

## Rendering (milestone 4: 5 of 12 child goals finished)
**Works and is tested**
- Drawing through SDL's GPU layer (`SDL_gpu`) on all three systems and in the shipped build.
- The renderer (`IRenderer`): 100,000 moving pictures at 1440p in about 3.5 ms against a 4 ms limit, with
  nothing allocated per frame; hidden images read back to pixels so tests and Claude can check them.
- Publication: the sim hands 100,000 rows to the screen in about 0.4 ms and neither side waits.

- Pictures from content packs: mods replace or add pictures by name, loaded in the background with no
  stutter; any drawn image saves as a picture file (`m4-pack-art`).

**New:** `m4-frame-pacing` (the
next frame starts while the graphics card draws the last; today the two take turns).

**Missing:** the game host (the loop a real game runs), meshes and materials, the sample, the full frame
benchmark, screenshots of a running game. The sprites budget has little room left on a busy PC.

## Text
**On main:** nothing yet.
**In progress:** `m4-text` (9 of 10): fonts from packs, our own glyph atlas and layout, drawn through the
renderer; one speed task left.

## Platform and input
**Works and is tested:** a window that opens, resizes and closes on all three systems; keyboard, mouse and
gamepad ready for the next frame in microseconds; key bindings as content that players and mods change;
injected input for tests.
**Missing:** key combinations ("Shift and S"), display scaling above 1 is untested; the game loop that feeds
input to the sim is the game host's.

## Tooling and CI
**Works and is tested**
- The gate (`check.ps1`): a fast check in seconds and a full check that CI runs on every push.
- Logs, metrics and a timeline viewable in a browser (diagnostics), usable by mods.
- `econ bench`: speed and memory budgets, plus a paired before-and-after comparison that holds while the
  owner plays.
- Build-time rules for determinism (analyzers) and for public API changes.
- CI compares world fingerprints across Windows, Mac, Linux and the shipped build.

**Known gaps:** some tests are flaky under load; CI jobs have no time limit; benchmarks share fixed temp
folders; `econ bench` cannot run one scenario alone; the trading game has no CI job of its own.

**New:** `example-consumer`, a small program using only the public API end to end, run on CI (starts once
saves, queries, world content, fingerprint, schema checks, pack art and text have merged).

## Waiting on the owner
- `m3-defs-binding`: may generated code for a mod's own def types skip two determinism checks?
- The older questions on test time limits (`m1-ci-hash-compare`, `m4-platform-input`, `m4-publication`) are
  settled by later fixes on `main` but are not yet marked answered in their files.
