// SPDX-License-Identifier: AGPL-3.0-only

using Mercator.Core;

namespace Mercator.Render;

public sealed class ShaderValues
{
    public ShaderValue<long[]>[]? Colours { get; init; }
    public ShaderValue<Fixed64>[]? Numbers { get; init; }
    public ShaderValue<string>[]? Textures { get; init; }
}
