// SPDX-License-Identifier: AGPL-3.0-only

using System.Numerics;
using System.Runtime.InteropServices;

namespace Economicon.Render;

/// <summary>
/// The rectangle a pass's later sprites are cut to, in the same world units as <see cref="Sprite.Position"/>:
/// a sprite keeps the part of itself inside it, with its texture coordinates cut to match, and a sprite wholly
/// outside it is not drawn. Each pass holds the clip it was last given for the rest of the frame
/// (<see cref="IRenderer.ClipTo"/>).
/// </summary>
[StructLayout(LayoutKind.Auto)]
public readonly record struct ClipRect(Vector2 Position, Vector2 Size);
