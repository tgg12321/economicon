// SPDX-License-Identifier: AGPL-3.0-only

using System.Numerics;

namespace Economicon.Render;

internal sealed record MeshGeometry(MeshVertex[] Vertices, uint[] Indices)
{
    internal static MeshGeometry Prepare(
        int maxVertices, int maxIndices, ReadOnlySpan<Vector3> positions,
        ReadOnlySpan<Vector3> normals, ReadOnlySpan<Vector2> uvs, ReadOnlySpan<uint> indices)
    {
        CheckCount(nameof(positions), positions.Length, 1, maxVertices);
        CheckCount(nameof(normals), normals.Length, positions.Length, positions.Length);
        CheckCount(nameof(uvs), uvs.Length, positions.Length, positions.Length);
        CheckCount(nameof(indices), indices.Length, 3, maxIndices);
        if (indices.Length % 3 != 0)
        {
            throw new ArgumentException($"Triangle index count {indices.Length} must be divisible by 3.", nameof(indices));
        }

        // Check the owned snapshot, so even a concurrent caller write cannot slip an unchecked index to the GPU.
        var elements = indices.ToArray();
        foreach (var index in elements)
        {
            ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(index, (uint)positions.Length, nameof(indices));
        }

        var vertices = new MeshVertex[positions.Length];
        for (var i = 0; i < vertices.Length; i++)
        {
            var vertex = new MeshVertex(positions[i], normals[i], uvs[i]);
            if (!Finite(vertex.Position) || !Finite(vertex.Normal) || !Finite(new Vector3(vertex.Uv, 0)))
            {
                var name = !Finite(vertex.Position) ? nameof(positions) : !Finite(vertex.Normal) ? nameof(normals) : nameof(uvs);
                throw new ArgumentException($"Vertex {i} must have finite components: {vertex}.", name);
            }

            vertices[i] = vertex;
        }

        return new(vertices, elements);
    }

    private static bool Finite(Vector3 v) => float.IsFinite(v.X) && float.IsFinite(v.Y) && float.IsFinite(v.Z);

    internal static void CheckCount(string name, int count, int min, int max)
    {
        if (count < min || count > max)
        {
            throw new ArgumentOutOfRangeException(name, count, $"Expected {min} to {max} entries.");
        }
    }
}
