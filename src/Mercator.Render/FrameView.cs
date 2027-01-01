// SPDX-License-Identifier: AGPL-3.0-only

using System.Numerics;

namespace Mercator.Render;

internal sealed class FrameView
{
    internal TexelRect Where { get; set; }
    internal Vector3 Eye { get; set; }
    internal Matrix4x4 FlatToClip { get; set; }
    internal SceneLight? Light { get; set; }
    internal SceneLightConstants LightConstants { get; set; }
    internal ShaderView Shader { get; set; }
}
