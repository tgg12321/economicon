// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;

namespace Economicon.Render;

/// <summary>
/// What one pass of a frame drew. Draw calls and batches are two numbers because only the sprite path makes
/// one draw call per batch; a pass that later draws meshes or text will not.
/// </summary>
/// <param name="Pass">Which pass of the frame's fixed sequence this is.</param>
/// <param name="DrawCalls">How many times the pass told the GPU to draw.</param>
/// <param name="Batches">How many runs of sprites sharing a texture and a material the pass drew.</param>
/// <param name="SpritesDrawn">How many sprites the pass drew.</param>
[StructLayout(LayoutKind.Auto)]
public readonly record struct PassReport(RenderPass Pass, int DrawCalls, int Batches, int SpritesDrawn);
