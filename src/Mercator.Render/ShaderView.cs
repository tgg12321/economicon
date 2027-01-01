// SPDX-License-Identifier: AGPL-3.0-only

using System.Numerics;
using System.Runtime.InteropServices;

namespace Mercator.Render;

[StructLayout(LayoutKind.Sequential)]
internal readonly record struct ShaderView(
    SceneLightConstants Light, Vector4 EyeTime, Vector4 Target, Matrix4x4 View,
    Matrix4x4 Projection, Matrix4x4 WorldToClip, Matrix4x4 ClipToWorld);
