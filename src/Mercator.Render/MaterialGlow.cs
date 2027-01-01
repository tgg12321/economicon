// SPDX-License-Identifier: AGPL-3.0-only

using Mercator.Core;

namespace Mercator.Render;

/// <summary>Pack fields of how brightly a material shines.</summary>
public sealed class MaterialGlow
{
    /// <inheritdoc cref="MeshMaterial.Glow"/>
    public required Fixed64 Strength { get; init; }
}
