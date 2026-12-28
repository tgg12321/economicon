// SPDX-License-Identifier: AGPL-3.0-only

namespace Mercator.Render;

/// <summary>
/// Which of the engine's compiled mesh shaders a pipeline draws through. The engine ships these three and a
/// mod supplies none of its own (goal.md, Scope), so a pipeline chooses among them rather than from content.
/// </summary>
internal enum MeshShading
{
    /// <summary>Unlit solid colour.</summary>
    Solid,

    /// <summary>Unlit, point sampled from a texture.</summary>
    Textured,

    /// <summary>Solid, shaded by the pass's sun and ambient light (<see cref="SceneLight"/>).</summary>
    Lit,
}
