// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;

namespace Economicon.Render;

/// <summary>One sprite as a frame was given it, before it is ordered into its pass.</summary>
[StructLayout(LayoutKind.Auto)]
internal readonly record struct Submission(RenderPass Pass, Texture Texture, Material Material, Sprite Sprite);
