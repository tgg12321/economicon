// SPDX-License-Identifier: AGPL-3.0-only

using Mercator.Core;

namespace Mercator.Render;

public sealed class ShaderDef
{
    public static NamespacedId DefType => new("engine:shader");

    /// <summary>
    /// <c>opaque</c>, the default, hides what is behind it. <c>translucent</c> does not, so draw it from back to front.
    /// </summary>
    public string? Blend { get; init; }

    /// <summary><c>float4</c>, <c>float4x2</c> or <c>float4x3</c>: what each vertex carries besides its own numbers.</summary>
    public string? Extra { get; init; }

    public required long Layout { get; init; }
    public required ShaderFiles Vertex { get; init; }
    public required ShaderFiles Fragment { get; init; }
    public required ShaderValues Defaults { get; init; }
}
