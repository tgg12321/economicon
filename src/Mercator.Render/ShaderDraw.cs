// SPDX-License-Identifier: AGPL-3.0-only

using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace Mercator.Render;

[StructLayout(LayoutKind.Auto)]
internal struct ShaderDraw
{
    [InlineArray(ShaderInputs.RowsPerType * 2)]
    internal struct Rows
    {
        private Vector4 _first;
    }

    [InlineArray(ShaderInputs.MaxTextures)]
    internal struct Pictures
    {
        private Texture? _first;
    }

    internal Rows Values;
    internal Pictures Textures;
    internal Matrix4x4 Model;
}
