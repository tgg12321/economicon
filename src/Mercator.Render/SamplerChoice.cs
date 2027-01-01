// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;

namespace Mercator.Render;

[StructLayout(LayoutKind.Auto)]
internal readonly record struct SamplerChoice(bool Smooth, bool Repeats, bool Mipmaps)
{
    internal const int Count = 8;

    internal int Index => (Smooth ? 1 : 0) + (Repeats ? 2 : 0) + (Mipmaps ? 4 : 0);

    internal static SamplerChoice At(int index) => new((index & 1) != 0, (index & 2) != 0, (index & 4) != 0);

    internal static SamplerChoice Of(ShaderTexture texture) => new(
        string.Equals(texture.Filter, "smooth", StringComparison.Ordinal),
        string.Equals(texture.Edges, "repeat", StringComparison.Ordinal),
        string.Equals(texture.Mipmaps, "on", StringComparison.Ordinal));
}
