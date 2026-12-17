// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Render;

/// <summary>How a sprite's pixels take their colour from the texels under them.</summary>
public enum TextureFilter
{
    /// <summary>
    /// The one texel under the pixel's centre, so a pixel's colour is that texel's own bytes. The engine's
    /// default, and what every pixel test reads back (work/m4-render-core/progress.md, T1).
    /// </summary>
    Nearest,

    /// <summary>The texels around the pixel's centre, mixed by how near each is.</summary>
    Linear,
}
