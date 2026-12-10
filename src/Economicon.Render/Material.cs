// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;

namespace Economicon.Render;

/// <summary>
/// An engine-provided shader and the parameters it draws with, held as a value (design section 10). There is
/// one engine shader today, the sprite shader, so a material is its parameters alone; the shader's own
/// identity arrives with the engine's shader list, which a later goal owns. Sprites of one texture and one
/// material are drawn in one batch.
/// </summary>
[StructLayout(LayoutKind.Auto)]
public readonly record struct Material(TextureFilter Filter);
