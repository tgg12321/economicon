# Pack shaders

## A1 (loading, 2026-12-31): Pack authors declare the order of their inputs

**Decision:** Use a versioned order for colours, numbers and textures.
**Why it matters:** An author can add a shader without installing a compiler on the player's machine.
**Choices:**
- **Fixed order (recommended)** keeps loading small and gives every graphics card the same inputs.
- **Per-file layouts** would require reading and reconciling three compiled formats.

The evidence is in [progress](progress.md). Changes to the fixed rows require a new layout version.
Hosts explicitly opt in to running GPU code. A load replaces the renderer's pack shaders as a unit.
A rejected load publishes its errors and no shaders. Existing engine materials keep their original path.

## A2 (review, 2026-12-31): A picture can be split into views, each with its own sky and light

**Decision:** Let a game start a view and draw into it, up to 16 in one picture?
**Why it matters:** A split screen or an inset can show two places, each lit by its own sun.
**Choices:**
- **Start a view, then draw** (recommended): one new call, and games that never use it change nothing.
- **Name the view on every draw**: nothing to forget, but every drawing call in every game changes.
**Recommendation:** The first. It can be changed later without touching a single shader.

## A3 (review, 2026-12-31): Shaders that do not match their description are refused when they load

**Decision:** Refuse a shader that asks for something its description does not offer?
**Why it matters:** Such a shader used to draw rubbish on some graphics cards and look right on others.
**Choices:**
- **Refuse it with the reason** (recommended): the author sees what to fix before any player does.
- **Draw it anyway**: nothing is turned away, but the same mod looks different on different machines.
**Recommendation:** The first. The message names the line to change.
