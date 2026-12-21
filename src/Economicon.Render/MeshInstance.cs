// SPDX-License-Identifier: AGPL-3.0-only

using System.Numerics;
using System.Runtime.InteropServices;

namespace Economicon.Render;

[StructLayout(LayoutKind.Sequential)]
internal readonly record struct MeshInstance(Matrix4x4 Transform, Vector4 Tint);
