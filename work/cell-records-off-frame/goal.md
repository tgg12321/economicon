# Changing a planet's cells without holding up a frame

- **Status:** approved
- **Size:** tweak
- **Created:** 2026-12-28, by the orchestrator under the owner's standing instruction to work on through the world
  simulation; the need was measured by the trade game's globe
- **Repo:** mercator

## For the owner
**Name:** Smooth planets while their history plays
**Summary:** When a planet of 400,000 hexes changes, the engine prepares all of them on the thread that draws, and now and then that holds a frame up long enough to see. This moves that work off it.
**You'll get:**
- A planet's history that plays without the rare visible hitch
- More room in every frame for the game itself

## Why
`CellRecords.Replace` checks and packs every record on the frame's thread before the upload thread sees them. Measured by
the game's globe at 400,002 cells on the owner's PC, in use, while a recording played: packing took 2.81 ms at the median,
8.11 ms at the 99th percentile and 46.99 ms at the worst, and the worst frame was 64.59 ms. The same globe paused, over
16,000 frames, had a worst frame of 3.47 ms. In another run packing was 42.1 ms of a 57.6 ms worst frame. The budget is no
frame over 13.9 ms.

Why packing sometimes takes twenty times its median is **not known**. Reading memory another thread has just written, the
frame's thread losing its core in the middle of a long loop, and the memory being paged in are all possible. Find out by
measuring before choosing a design.

## Done when
- [ ] progress.md says, with numbers, where the time of a worst frame goes while 400,002 records are replaced again and
      again, on this PC while it is in use, and what part of it is the packing.
- [ ] A game can hand over a full replacement of 400,002 records with the frame's thread doing no work that grows with
      the number of cells. A test holds that by counting or by where the work runs, not by a clock alone.
- [ ] What `Replace` promises still holds: a record that cannot be drawn is refused with the cell named, before any of it
      is seen; no frame draws half a replacement; the upload allowance per frame is kept; steady replacing allocates
      nothing; disposing at any moment, a replacement under way included, neither crashes nor leaks. Each has a test.
- [ ] The caller cannot corrupt a picture by reusing its own memory too early: the API makes the moment its memory is free
      again plain, and a wrong use is refused rather than drawn.
- [ ] The bench scene of the 400,002-cell planet has a measured shape in which another thread prepares the records while
      the planet turns, as a game does, and it meets the budget below.
- [ ] The guide for games shows how to use it, in an example that is compiled by a test.
- [ ] The full check is green on this PC.

## Scope
**In:** how a full set of cell records gets from the caller to the upload thread; the API for it; tests, bench shape and
guide.

**Out:** the record's layout and the shaders, partial replacements, meshes and textures, GPU compute, and the game's own
code, which lives in another repo and takes the change up afterwards.

## Decisions already made
- Existing callers of `CreateCellRecords` and `Replace` keep working. A new way beside them is fine; if the old one can be
  made good by itself, better.
- No SDL type in the public API. Presentation only: nothing here touches simulation state.

## Performance
On the owner's PC, Release, 2560x1440, at least 1,000 frames after warm-up, the planet turning while full replacements
prepared on another thread follow each other: median at most 3 ms, 99th percentile at most 6.9 ms, no frame over 13.9 ms,
0 bytes allocated a frame. The PC is used for games while agents work, so report several runs and what else was running. If
a worst frame still misses with the packing gone from the frame's thread, say what caused it, with evidence. Never loosen
the number, and never record an existing baseline again: a baseline that ought to change is a question for the owner.

## Moddability
A mod with code uses the same public API as the game.

## Agents decide / owner decides
**Agents decide (record the choice in progress.md):** the shape of the API, where packing runs, how memory is handed over.
**Owner decides (park in questions.md):** nothing expected beyond the workflow's guardrails.

## Risks and unknowns
- The upload thread also carries textures and meshes: packing there must not hold those up.
- Three buffers are in rotation for a reason written in `CellRecords.cs`; a shortcut there can draw a torn planet.

## How the owner will check it
The trade game's globe, playing a recorded planet at full size, once the game has moved to this engine.
