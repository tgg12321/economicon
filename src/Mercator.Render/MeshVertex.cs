// SPDX-License-Identifier: AGPL-3.0-only

using System.Numerics;
using System.Runtime.InteropServices;

namespace Mercator.Render;

// Cell is the record a lit surface reads for this vertex (CellRecords), and 0 on a mesh that carries no cell
// numbers, where the engine binds one identity record for every draw to read.
[StructLayout(LayoutKind.Sequential)]
internal readonly record struct MeshVertex(Vector3 Position, Vector3 Normal, Vector2 Uv, uint Cell);
