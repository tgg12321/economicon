// SPDX-License-Identifier: AGPL-3.0-only

using System.Numerics;
using System.Runtime.InteropServices;

namespace Mercator.Render;

/// <summary>Scene colour, premultiplied and multiplied by each instance tint.</summary>
[StructLayout(LayoutKind.Auto)]
public readonly record struct MeshMaterial(Rgba Colour)
{
    /// <summary>Prepare a solid or point-sampled material. Opacity scales all four premultiplied channels.</summary>
    public MeshMaterial(Rgba colour, Texture? texture, float opacity)
        : this(colour)
    {
        ThrowIfTheOpacityIsNotAFraction(opacity);
        Texture = texture;
        Opacity = opacity;
    }

    private MeshMaterial(Rgba colour, float opacity, bool lit)
        : this(colour)
    {
        ThrowIfTheOpacityIsNotAFraction(opacity);
        Opacity = opacity;
        IsLit = lit;
    }

    /// <summary>
    /// Prepare a solid material shaded by the sun and the ambient light the pass was given
    /// (<see cref="SceneLight"/>), which carries no texture: the engine has no lit textured shader
    /// (questions.md, A1).
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The opacity is not a fraction from zero to one.</exception>
    public static MeshMaterial Lit(Rgba colour, float opacity) => new(colour, opacity, lit: true);

    public ShaderParameters? Parameters { get; internal init; }

    /// <summary>Point sampled with clamped UVs. Textured surfaces test depth without writing it.</summary>
    public Texture? Texture { get; }

    /// <summary>Fraction of the material visible, zero through one.</summary>
    public float Opacity { get; } = 1;

    /// <summary>
    /// Whether the scene's own light shades this material by the mesh's normals. A frame that draws one of
    /// these without having given the pass a light is refused.
    /// </summary>
    public bool IsLit { get; }

    /// <summary>
    /// How many times brighter an unlit material's colour, or the glow of a lit one's cells, is drawn: 0 to
    /// <see cref="MostGlow"/>. Only a bright scene shows what goes past white (<see cref="IRenderer.UseBrightScene"/>).
    /// </summary>
    public float Glow { get; init; } = 1;

    internal Vector4 Light => Colour.Fractions * Opacity * new Vector4(Glow, Glow, Glow, 1);

    /// <summary>The strongest <see cref="Glow"/>.</summary>
    public const int MostGlow = 1000;

    private static void ThrowIfTheOpacityIsNotAFraction(float opacity)
    {
        if (!(opacity >= 0 && opacity <= 1))
        {
            throw new ArgumentOutOfRangeException(nameof(opacity));
        }
    }
}
