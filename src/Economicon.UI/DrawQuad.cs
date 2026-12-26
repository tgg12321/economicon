// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;
using Economicon.Render;

namespace Economicon.UI;

/// <summary>A filled rectangle of a UI draw list: a row's background, a cell's box.</summary>
/// <param name="Rectangle">Where it goes, in the tree's coordinates.</param>
/// <param name="Tint">The colour it is filled with, alpha premultiplied, as a sprite's tint is.</param>
/// <param name="Clip">Which of <see cref="UiDrawList.Clips"/> it is drawn under.</param>
/// <param name="Texture">
/// Which of <see cref="UiDrawList.Textures"/> it is drawn from, which for a filled rectangle is
/// <see cref="UiDrawList.NoTexture"/>.
/// </param>
/// <param name="SortKey">
/// Which layer of the frame it is drawn in: <see cref="UiDrawList.TheScreen"/>, or
/// <see cref="UiDrawList.OverTheWholeFrame"/> for what a kind draws over the whole frame. The renderer draws
/// a pass from the lowest key to the highest, so a layer covers every quad, line and glyph run of the one
/// below it however the drawer walked them.
/// </param>
[StructLayout(LayoutKind.Auto)]
public readonly record struct DrawQuad(
    LaidOutRect Rectangle, Rgba Tint, int Clip, int Texture, int SortKey);
