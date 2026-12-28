# Lit planets: a perspective camera, sunlight and per-cell values for large generated meshes

- **Status:** approved
- **Size:** feature
- **Created:** 2026-12-27, from stage 1 of the owner's world simulation plan (`tradegame-game`, `docs/design/2026-12-27-world-sim-port-plan.md`)
- **Repo:** mercator

## For the owner
**Name:** 3D planets lit by a sun
**Summary:** The engine learns to draw a large planet in real 3D, lit by a sun, and to recolor or raise hundreds of thousands of hexes smoothly. This is what the trade game's globe needs, and the engine's first real 3D.
**You'll get:**
- A 3D camera you can move around and toward a planet
- Sunlight, with a day side and a night side
- A 400,000-hex planet that changes without stutter
- Mods can change how a planet's surface is colored

## Why
Design section 13 puts lit 3D off until a game needs it; the trade game's planet view is that game. Today the scene has
only a flat camera, meshes are unlit, scene depth is 16-bit, and changing a mesh means sending all of it again. A
400,000-cell hex planet is about 90 MB of vertices against a default upload of 2 MB a frame, so its shape has to stay on
the graphics card while small per-cell values change.

## Done when
- [ ] The scene pass can be given a perspective camera (position, target, up, field of view, near and far). Pixel tests
      prove that nearer things look larger, hide farther ones, and that sprites, overlays and the interface still draw
      as before.
- [ ] Scene depth is precise enough that a planet's sea and land surfaces, 1/10,000 of its radius apart, don't flicker
      through each other from a distance of 4 radii; a pixel test proves it.
- [ ] A lit material shades a mesh by its normals from one sun (direction, color) plus an ambient light. Pixel tests prove
      the lit side, the dark side and the unlit material unchanged.
- [ ] A mesh can carry a cell number per vertex and read a small record per cell (a color, a height along the normal, a
      glow). Replacing the records changes the picture without sending the mesh again, is bounded per frame like every
      other upload, and never shows half of an update. Tests prove all three.
- [ ] The picture can blend between two sets of records, so a world recorded in steps moves smoothly.
- [ ] A test mod draws a lit mesh with per-cell values, and a data mod changes a lit material, through public APIs alone.
- [ ] A bench scene of a 400,002-cell planet holds the budget below; its picture is opened and looks like a lit planet.
- [ ] The full check is green on this PC and online.

## Scope
**In:** perspective camera, one sun and ambient light, finer depth, per-cell records and their blending, the engine
shaders these need, reports and a bench scene.

**Out:** shadows, local lights, atmosphere and water effects, mesh files, shaders supplied by mods, GPU compute, picking,
and anything only one game would want.

## Decisions already made
- Build on `Mercator.Render`'s existing meshes, uploads and materials; no second renderer.
- The public API shows no SDL types. Shaders are HLSL, compiled ahead with SDL_shadercross and committed.
- Presentation only: nothing here touches simulation state.

## Approach
Keep the shape still and stream per-cell records that the vertex shader looks up. Rejected: resending the mesh (45 frames
an update at the default limit) and one instance per hex (it can't close the gaps between raised neighbors).

## Performance
On the owner's PC, Release, 2560x1440, at least 1,000 frames: the 400,002-cell planet turning while a full set of records
is replaced again and again. Median at most 3 ms, 99th percentile at most 6.9 ms, no frame over 13.9 ms, 0 bytes allocated
per frame after warm-up.

## Moddability
Lit materials are defs like today's, so a data mod can patch or add one. Meshes, cameras and per-cell records are public
API that a mod with code uses as the game does.

## Agents decide / owner decides
**Agents decide (record the choice in progress.md):** depth format, how records are laid out and bound, camera
conventions, light parameters, API names, the bench scene.
**Owner decides (park in questions.md):** nothing expected beyond the workflow's guardrails.

## Risks and unknowns
- Reading per-cell records in the vertex shader on all three graphics systems: prove it first, with a small pixel test.
- The shader compiler is not installed; how it was built is in `work/m4-gpu-spike/progress.md`.
- Changing the depth format touches every scene pipeline: sprites, lines and meshes.

## How the owner will check it
Open the bench scene's picture named in the summary; then the trade game's globe, which is built on this.
