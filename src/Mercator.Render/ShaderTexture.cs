// SPDX-License-Identifier: AGPL-3.0-only

namespace Mercator.Render;

/// <summary>A picture a pack shader reads, and how it is read. Only the shader's own defaults say how.</summary>
public sealed class ShaderTexture : ShaderValue<string>
{
    /// <summary><c>nearest</c>, the default, or <c>smooth</c>.</summary>
    public string? Filter { get; init; }

    /// <summary><c>clamp</c>, the default, or <c>repeat</c>.</summary>
    public string? Edges { get; init; }

    /// <summary><c>off</c>, the default, or <c>on</c> to read smaller copies of the picture from afar.</summary>
    public string? Mipmaps { get; init; }
}
