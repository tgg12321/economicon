# Questions for the owner

## A1 (T4, 2026-12-27): A lit mesh is solid-coloured; one with a picture on it waits for a game that needs one
**Question:** Should the engine also gain a lit mesh material that samples a texture, beside the lit solid one?
**Options:** Add both now - four compiled shader variants instead of three, a second set of pixel tests, and a
combination nothing in scope draws: the planet's surface is coloured per cell, not from a picture. Add the lit
solid one only and keep the unlit textured one as it is - the goal's *Scope* names "the engine shaders these
need" and *Out* names "anything only one game would want".
**Chosen:** The lit solid material only. A mod or a game that asks for a lit textured mesh is refused with a
reason that names the fault, rather than drawn unlit and silently wrong.
**To change it later:** One more compiled shader variant beside the three that exist, its pipeline, its entry
in the shader catalogue and its own pixel tests. Nothing already built would be redone.

## A2 (T5, 2026-12-27): Per-cell colours, heights and glows are read by the lit material only
**Question:** Which materials may read a per-cell record set?
**Options:** Every mesh material, lit and unlit - each shader then needs the lookup, the binding and the cell
number attribute, and the unlit ones gain a cost and a failure mode for a case nothing in the repo reaches.
The lit material alone - the records carry a height along the normal and a glow, both of which only mean
something once a surface is shaded.
**Chosen:** The lit material alone. A record set handed to an unlit material is refused with a reason that
names the fault.
**To change it later:** The lookup and the cell-number attribute added to the unlit shaders, and the
refusal replaced by a test of the new behaviour. The record set's own layout and upload path would not change.

## A3 (T6, 2026-12-28): Owner review: a surface's records are kept three times over on the graphics card
**Question:** How many copies of a set of per-cell records does the engine keep on the GPU, so that a frame
never draws a set that is part old and part new?
**Options:** One copy, written in place and left to SDL's own cycling - SDL's documentation says a cycled
resource's data is undefined until it is written again, so a replacement spread over several frames would be
exactly the half-drawn frame this forbids. Two copies, swapped on arrival - the frames still in flight when
one arrives are reading the copy it displaces, which is the very copy the next replacement would write. Three
copies in rotation - the copy next in line was displaced one arrival earlier, and every frame that read it
has retired by then, which the renderer's own fences already guarantee.
**Chosen:** Three copies. For the goal's 400,002-cell planet that is 14.4 MB on the card instead of 4.8 MB,
carried once and never resent, against a replacement stream the goal is built to keep flowing.
**To change it later:** The rotation's length is one constant in the record set, with the ordering argument
beside it. No caller, no shader and no part of the upload path would change.

## A4 (T8, 2026-12-28): A full set of records reaches the planet about every fifth frame, not every frame
**Question:** How often can the bench scene hand the graphics card a whole new set of 400,002 records, and
which arrangement of the frame queue should it be measured under?
**Options:** One frame pending at a time - a full set lands every third frame, and the frame costs 0.68 ms,
because nothing overlaps. Two frames pending, which is what the engine ships with and what a game runs - a
full set lands about every fifth frame and the frame costs 0.38 ms. Three, the most the engine allows and
what the older mesh scenes use - a full set lands about every seventh frame and the frame costs 0.38 ms with
the steadiest tail of the three. Measured here, 1,001 frames each: 355, 215 and 156 full replacements, which
is a whole set every 2.0 ms, 1.9 ms and 2.6 ms. A set cannot land every single frame
under any of them: the engine only lets one replacement be on its way at a time (A3), and a replacement
arrives when the frame carrying it retires, which is never the frame that armed it.
**Chosen:** Two frames pending, the arrangement a game ships with, and a replacement armed the instant the
last one lands, so the scene is always carrying one. That is a whole set of records every 1.9 ms, the
shortest of the three in time, and every measured frame is paying for the stream.
**To change it later:** One line of the scene. A set landing in the same frame that armed it would be a
change to the engine's upload path, not to this scene.

## Q1 (T9, 2026-12-28): Take the planet's stored speed reading again, now it draws three times as much?
**Decision:** The planet draws three times as much to close the holes in it. Take its stored speed reading again?
**Why it matters:** Until it is taken again, every run of the planet reports it as much slower than last time, though it runs at about a third of the speed it has to hold.
**Choices:**
- **Take it again** (recommended): one quiet round replaces the old reading, and later runs are compared against what the planet really draws now.
- **Leave the old reading**: runs keep reporting the planet as slower than before, and whoever reads one has to know why each time.
**Recommendation:** The old reading was taken when the planet had holes in it, so it describes a planet that is no longer drawn. Nothing was made slower, and every speed limit it has to hold held in all five runs.
**Question:** Should `presentation:planet-load`'s row in `benchmarks/baselines.jsonl` be removed and recorded again, now the scene draws 4,799,996 triangles where it drew 1,599,996?
**Context:** The row at `benchmarks/baselines.jsonl:104` was recorded in T8 (median 380,300 ns, 99th 2,938,800 ns, maximum 3,746,500 ns) from the surface before the stitching. Five runs of the Release `econ.exe` on this PC now read a median of 1.062 ms, a 99th percentile of 1.938 ms and a slowest frame of 2.012 ms against limits of 3 / 6.9 / 13.9 ms, 0 bytes and 0 hitches (progress.md, T9). The run reports `+181.2 % against its baseline`, which `econ bench` prints as information: the scenario still passes and no check is red for it. `BenchCommand.Baselines.cs:40-52` refuses to write over a stored row by design, so recording it again means removing that line from the file first. Re-recording a baseline is on the owner's list in `docs/agents/workflow.md` (*Stop for the owner*) whatever the reason, and this session's permission check refused the removal for the same reason, so nothing in the file was touched.
**Options:** **Remove the row and record again** (recommended): `econ bench presentation --only presentation:planet-load --record` five times in a quiet window writes the median of five, as `benchmarks/README.md` describes; the row then describes the stitched surface and a later slowdown shows against it. **Leave it**: no change, and every future run of the scene carries a note that reads like a 181 % regression, which is the kind of noise that gets ignored and hides a real one. **Record it as part of a wider round**: the owner re-recorded the whole set on 2026-12-27 and `presentation-acceptance:planet-load` still has no row at all (T8's follow-up), so both could be taken in the same quiet window.
**Answer:** _(owner)_
