// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;

namespace Economicon.Render;

/// <summary>
/// What a sprite is batched by: sprites next to each other in the drawing order that share a texture and a
/// material are drawn in one call (work/m4-render-core/progress.md, T6).
/// </summary>
[StructLayout(LayoutKind.Auto)]
internal readonly record struct Batched(Texture Texture, Material Material);
