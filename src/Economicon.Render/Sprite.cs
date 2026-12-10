// SPDX-License-Identifier: AGPL-3.0-only

using System.Numerics;
using System.Runtime.InteropServices;

namespace Economicon.Render;

/// <summary>
/// A rectangle with part of a texture on it. Its position and size are in world units, which are a target's
/// pixels at a camera's zoom of 1, with x to the right and y down; where they land on the target is the
/// pass's camera (<see cref="OrthographicCamera"/>, work/m4-render-core/progress.md, T1 and T4).
/// </summary>
/// <param name="Position">The sprite's left top corner.</param>
/// <param name="Size">How wide and how tall the sprite is.</param>
/// <param name="Source">The part of the texture that is drawn on it.</param>
/// <param name="Tint">
/// What the texture's colour is multiplied by, each channel a fraction of 255. Premultiplied, as every colour
/// here is (<see cref="Rgba"/>), so half-transparent white is 128 in every channel.
/// </param>
/// <param name="SortKey">
/// Where in its pass the sprite is drawn: a pass draws its sprites from the lowest key to the highest, so a
/// higher key is drawn over a lower one, and sprites of equal keys are drawn in the order they were given.
/// Sprites that leave it at 0 are drawn in the order they were given.
/// </param>
[StructLayout(LayoutKind.Auto)]
public readonly record struct Sprite(
    Vector2 Position, Vector2 Size, TexelRect Source, Rgba Tint, int SortKey = 0);
