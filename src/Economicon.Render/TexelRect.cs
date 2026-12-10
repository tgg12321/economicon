// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;

namespace Economicon.Render;

/// <summary>
/// A rectangle of a texture's own texels, from its left top texel, which is the part of the texture a sprite
/// draws.
/// </summary>
[StructLayout(LayoutKind.Auto)]
public readonly record struct TexelRect(int Left, int Top, int Width, int Height);
