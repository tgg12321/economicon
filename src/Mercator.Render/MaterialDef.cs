// SPDX-License-Identifier: AGPL-3.0-only

using Mercator.Core;

namespace Mercator.Render;

/// <summary>Pack fields of an unlit mesh material.</summary>
public sealed class MaterialDef
{
    /// <summary>Engine mesh shader ID.</summary>
    public required string Shader { get; init; }

    /// <summary>Straight RGBA channels, each from 0 to 255.</summary>
    public required long[] Colour { get; init; }

    /// <summary>Opacity from zero to one.</summary>
    public required Fixed64 Opacity { get; init; }

    /// <summary><see cref="MeshMaterial.Glow"/>, one when left out.</summary>
    public MaterialGlow? Glow { get; init; }

    /// <summary>Pack art ID, required only for a textured mesh.</summary>
    public string? Texture { get; init; }
}
