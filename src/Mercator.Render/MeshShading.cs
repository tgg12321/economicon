// SPDX-License-Identifier: AGPL-3.0-only

namespace Mercator.Render;

internal enum MeshShading
{
    /// <summary>Unlit solid colour.</summary>
    Solid,

    /// <summary>Unlit, point sampled from a texture.</summary>
    Textured,

    /// <summary>Solid, shaded by the pass's sun and ambient light (<see cref="SceneLight"/>).</summary>
    Lit,

    Pack,
}
