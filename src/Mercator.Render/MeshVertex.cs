// SPDX-License-Identifier: AGPL-3.0-only

using System.Numerics;
using System.Runtime.InteropServices;

namespace Mercator.Render;

[StructLayout(LayoutKind.Sequential)]
internal readonly record struct MeshVertex(Vector3 Position, Vector3 Normal, Vector2 Uv);
