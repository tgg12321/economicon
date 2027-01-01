// SPDX-License-Identifier: AGPL-3.0-only

using Mercator.Core;

namespace Mercator.Render;

public sealed class ShaderDef
{
    public static NamespacedId DefType => new("engine:shader");

    public string? Extra { get; init; }
    public required long Layout { get; init; }
    public required ShaderFiles Vertex { get; init; }
    public required ShaderFiles Fragment { get; init; }
    public required ShaderValues Defaults { get; init; }
}
