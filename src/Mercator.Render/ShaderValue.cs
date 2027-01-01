// SPDX-License-Identifier: AGPL-3.0-only

namespace Mercator.Render;

public sealed class ShaderValue<T>
{
    public required string Name { get; init; }
    public required T Value { get; init; }
}
