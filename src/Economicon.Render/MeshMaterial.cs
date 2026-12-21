// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;

namespace Economicon.Render;

/// <summary>Unlit scene colour, premultiplied and multiplied by each instance tint.</summary>
[StructLayout(LayoutKind.Auto)]
public readonly record struct MeshMaterial(Rgba Colour)
{
    /// <summary>Prepare a solid or point-sampled material. Opacity scales all four premultiplied channels.</summary>
    public MeshMaterial(Rgba colour, Texture? texture, float opacity)
        : this(colour)
    {
        if (!(opacity >= 0 && opacity <= 1))
        {
            throw new ArgumentOutOfRangeException(nameof(opacity));
        }

        Texture = texture;
        Opacity = opacity;
    }

    /// <summary>Point sampled with clamped UVs. Textured surfaces test depth without writing it.</summary>
    public Texture? Texture { get; }

    /// <summary>Fraction of the material visible, zero through one.</summary>
    public float Opacity { get; } = 1;
}
