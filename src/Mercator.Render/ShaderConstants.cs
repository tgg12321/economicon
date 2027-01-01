// SPDX-License-Identifier: AGPL-3.0-only

using System.Numerics;
using System.Runtime.InteropServices;

namespace Mercator.Render;

[StructLayout(LayoutKind.Sequential)]
internal readonly record struct ShaderConstants(ShaderView View, Matrix4x4 Model, Vector4 Tint);
