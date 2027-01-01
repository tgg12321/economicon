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
