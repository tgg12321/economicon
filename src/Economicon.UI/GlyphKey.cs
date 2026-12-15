// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;

namespace Economicon.UI;

/// <summary>
/// What a cached glyph is cached under. The size is the one the atlas keeps, not the one a caller asked for:
/// <see cref="GlyphAtlas.PixelSizeFor"/> has already rounded it.
/// </summary>
[StructLayout(LayoutKind.Auto)]
internal readonly record struct GlyphKey(int Font, int PixelSize, int Glyph);
