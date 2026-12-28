# 3D planets lit by a sun

## For the owner
**What changed for you:**
- A planet of 400,000 hexes draws in 3D, lit by a sun
- Its colours and heights change as it turns, with no stutter
- Mods can draw a lit planet and change how it is coloured

**Before you merge:**
- Look at the planet picture in the details: a day side, a night side, raised land
- Answer the question waiting for you: take the planet's speed reading again?

## Details

### What was built

The scene pass can now be given a perspective camera (position, target, up, field of view, near and far),
drawing against a 32-bit float depth target instead of 16-bit, so a planet's sea and land a ten-thousandth of
a radius apart no longer flicker through each other at four radii. A lit mesh material shades per pixel from
one sun (direction, colour) plus an ambient colour given to the pass once a frame. A mesh vertex may carry a
cell number, and a public `CellRecords` set holds a colour, a height along the normal and a glow per cell,
read in the vertex shader from a graphics storage buffer: the shape stays on the card and only the records
flow. A whole set can be replaced inside the same per-frame upload allowance as textures and meshes, never
half-drawn (three buffers in rotation), and the scene can blend between two sets by a factor from 0 to 1.
`src/Mercator.Cli/HexPlanet.cs` cuts the 400,002-cell planet - a stitched, closed surface, so cells raised to
different heights leave no holes - and `PlanetLoad.cs` turns it while replacing a full set of records again
and again.

**How to see it working:**

- `dotnet run -c Release --project src/Mercator.Cli -- bench presentation --only presentation:planet-load --pictures <folder>`
  writes `presentation-planet-load.png` and prints the frame times.
- `dotnet run --project src/Mercator.Cli -- bench presentation --only presentation:planet-load --json` reports
  the sun, the ambient, the cells held and the record bytes carried, as JSON.
- `pwsh -NoProfile -File scripts/check.ps1` for the fast gate; `-Full` for Release and the slow tiers.

**The measurement** (this PC, Release, 2560x1440, 1,061 frames, the adversary's own run of the shipped scene):
median 1.058 ms, 99th percentile 1.976 ms, slowest frame 2.086 ms, 0 bytes a frame, 0 hitches, against the
goal's 3 / 6.9 / 13.9 ms and 0 bytes. 400,002 cells, 4,799,996 triangles, 214 full replacements of 4,800,024
bytes each. The picture is a lit sphere: a day side, a terminator, a night side lit by the ambient alone,
green land standing in a cut step above blue sea.

**Done when:** every item is met. The last one - the full check green here and online - is green on this PC
(see the check line below); online is the pull request's own run.

### The review

**Adversary round 1 (at `7fcfabb6`): FIX FIRST**, one blocking finding - the skip that holds a lit mesh back
while its records are still on their way was untested (deleting it left all 432 render tests green). Taken as
T11, which added the two tests and proved both fail when the skip is reverted.

**Adversary round 2 (at `c63d38fb`): SHIP**, no findings. It re-ran the reversion check itself: with the
clause deleted exactly those two tests fail, on the drawn count, the skipped count and the frame report's
JSON; restored, all 41 per-cell tests and all 434 render tests pass. It confirmed the fix is test-only and
that nothing else came in with it.

**Disagreements:** none, in either round.

### Assumptions (reverse any of them)

- **A1** (T4): should the engine also gain a lit material that samples a texture? Chose the lit solid material
  alone; a lit textured mesh is refused with a reason rather than drawn unlit.
- **A2** (T5): which materials may read a per-cell record set? Chose the lit material alone; a set handed to an
  unlit material is refused.
- **A3** (T6, marked for your review): how many copies of a record set does the card keep? Chose three in
  rotation - 14.4 MB for the planet instead of 4.8 MB - so no frame can draw a set that is part old, part new.
- **A4** (T8): how often does the bench scene hand over a whole set? Chose two frames pending, the arrangement
  a game ships with: a whole set every 1.9 ms.

### Decisions (progress.md holds the evidence for each)

- **Per-cell records** (T1): a graphics storage buffer indexed by a cell number the vertex carries, over a
  texture read or duplicating the values per vertex - one record a cell, no padding, no repacking.
- **Camera conventions** (T2): .NET's left-handed view and projection, `view * projection` as row vectors,
  depth 0 to 1 - the convention SDL documents and converts for every backend.
- **Sprites and lines under a camera** (T2): the folded plane, the only option that leaves every pixel a flat
  camera draws today exactly where it was (128 pixel tests).
- **Depth format** (T3): ask the device for `D32_FLOAT`, fall back to `D16_UNORM` - 37 times the separation the
  goal needs, and the only format SDL guarantees everywhere underneath it.
- **The light** (T4): one sun and one ambient, given to a pass once a frame in a constant buffer of its own,
  shaded per pixel from the interpolated normal.
- **Normals to world space** (T4): the model-to-world rotation carried on the instance.
- **The cell number** (T5): inside `MeshVertex`, over a third vertex stream through the whole upload path.
- **The record** (T5): 12 bytes with the colour packed - the smallest record with no padding and no repacking.
- **No half-drawn replacement** (T6): three buffers in rotation, resting on the ordering the renderer's fences
  already guarantee.
- **Blending** (T6): two storage buffers and the fraction in a vertex uniform - one shader, one pipeline pair.
- **Frames in flight for the bench scene** (T8): two, what a game runs under.
- **Closing the holes** (T9): stitch walls and corner triangles out of corners the caps already hold - closed
  for any heights, and nothing a mod could not reach.

### Notes for review from the check (nothing to act on)

- `src/Mercator.Render/PublicAPI.Unshipped.txt` - the declared public API gained the perspective camera and
  its overload (T2), the light and lit material types (T4), the record set and the mesh overload (T5), the
  blend and replacement API (T6) and the bench scene's needs (T8). Each task's entry gives the reason.
- `testmods/TestMod.Presentation/PublicAPI.Unshipped.txt` - the test mod's own declared API for the lit mesh
  it draws (T7).

Both predate the review and both rounds cleared them. No suppression, no skipped or removed test, no changed
analysis setting, no package change, no CI change in the branch.

### Still parked for you

- **Q1** (T9): the planet draws three times as much now that its holes are closed, so its stored speed reading
  describes a surface that is no longer drawn and every run reports it as 181 % slower than that old reading.
  Re-recording a stored reading is yours. Nothing is red for it: the scene holds every limit with room over.
  T9's acceptance item asking for the reading to be taken again is therefore deferred, not met.

### Follow-ups (not this goal's; none reached by its own use)

- `Mesh.BytesPerVertex` and `CellRecords.BytesPerCell` are public `const`s, so a mod compiled outside this repo
  bakes the numbers into its binary; `static readonly` would hold.
- A cell record with an alpha below 255 would draw through the opaque pipeline: a lit draw is classified from
  the material and instance tint alone. No public path in this goal asks for a translucent cell.
- `PerspectiveCamera`'s near-parallel tolerance (`1e-3f`) is untested as a threshold; the matrix is finite
  inside the margin.
- `SceneLight` accepts a sun direction whose squared length overflows float, normalising to a silently sunless
  scene - visible in the frame report as `"toTheSun":[0,0,0]`.
- `presentation-acceptance:planet-load` has no stored reading on this PC and has not been measured since the
  stitching tripled its triangles (T8's follow-up, same quiet window as Q1).
- Extensibility, all low friction: a lit textured variant is one shading case plus a catalogue entry; a second
  light would change the light constants' fixed layout and the lit fragment shader; a surface whose cell count
  changes needs a new record set and mesh.

### The check

`pwsh -NoProfile -File scripts/check.ps1 -Full` on this PC, Release, at `ff9e5d53`: **GREEN in 1,160.7s**
(build 99.6 s, tests (all) 1,054.6 s, guard scan 6.4 s). The two notes for review are the two declared public
API files above. The adversary's own fast gate at `c63d38fb` was `GREEN in 283.3s`. Online is the pull
request's own run.
