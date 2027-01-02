// SPDX-License-Identifier: AGPL-3.0-only

using System.Numerics;

namespace Mercator.Render;

internal sealed class MeshGeometry
{
    private MeshVertex[] _vertices = [];
    private uint[] _indices = [];
    private Vector4[] _extra = [];
    private int _extraCount;
    private int _vertexCount;
    private int _indexCount;

    internal ReadOnlySpan<MeshVertex> Vertices => _vertices.AsSpan(0, _vertexCount);
    internal ReadOnlySpan<uint> Indices => _indices.AsSpan(0, _indexCount);
    internal ReadOnlySpan<Vector4> Extra => _extra.AsSpan(0, _extraCount);
    internal int HighestCell { get; private set; }
    internal long CapacityBytes => (long)_vertices.Length * Mesh.BytesPerVertex + (long)_indices.Length * sizeof(uint)
        + (long)_extra.Length * System.Runtime.CompilerServices.Unsafe.SizeOf<Vector4>();

    /// <summary>A mesh that carries no cell numbers, which reads no record set.</summary>
    internal const int NoCells = -1;

    internal static MeshGeometry Prepare(
        int maxVertices, int maxIndices, int maxCells, ReadOnlySpan<Vector3> positions,
        ReadOnlySpan<Vector3> normals, ReadOnlySpan<Vector2> uvs, ReadOnlySpan<uint> indices,
        ReadOnlySpan<uint> cells, MeshGeometry? spare = null, ReadOnlySpan<Vector4> extra = default)
    {
        CheckCount(nameof(positions), positions.Length, 1, maxVertices);
        CheckCount(nameof(normals), normals.Length, positions.Length, positions.Length);
        CheckCount(nameof(uvs), uvs.Length, positions.Length, positions.Length);
        CheckCount(nameof(indices), indices.Length, 3, maxIndices);

        // A mesh made with no cells takes no cell numbers, and one made with cells takes one for every vertex:
        // a vertex with no record to read would be shaded by whatever record 0 happened to hold.
        CheckCount(nameof(cells), cells.Length, maxCells == 0 ? 0 : positions.Length, maxCells == 0 ? 0 : positions.Length);
        if (indices.Length % 3 != 0)
        {
            throw new ArgumentException($"Triangle index count {indices.Length} must be divisible by 3.", nameof(indices));
        }

        // Check the owned snapshot, so even a concurrent caller write cannot slip an unchecked index to the GPU.
        var geometry = spare ?? new MeshGeometry();
        var elements = Reserve(ref geometry._indices, indices.Length);
        indices.CopyTo(elements);
        foreach (var index in elements)
        {
            ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(index, (uint)positions.Length, nameof(indices));
        }

        var highest = NoCells;
        var vertices = Reserve(ref geometry._vertices, positions.Length);
        for (var i = 0; i < vertices.Length; i++)
        {
            var cell = cells.IsEmpty ? 0u : cells[i];
            if (!cells.IsEmpty)
            {
                ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(cell, (uint)maxCells, nameof(cells));
                highest = Math.Max(highest, (int)cell);
            }

            var vertex = new MeshVertex(positions[i], normals[i], uvs[i], cell);
            if (!Finite(vertex.Position) || !Finite(vertex.Normal) || !Finite(new Vector3(vertex.Uv, 0)))
            {
                var name = !Finite(vertex.Position) ? nameof(positions) : !Finite(vertex.Normal) ? nameof(normals) : nameof(uvs);
                throw new ArgumentException($"Vertex {i} must have finite components: {vertex}.", name);
            }

            vertices[i] = vertex;
        }

        geometry.TakeExtra(extra, vertices.Length);
        geometry._vertexCount = vertices.Length;
        geometry._indexCount = elements.Length;
        geometry.HighestCell = highest;
        return geometry;
    }

    private void TakeExtra(ReadOnlySpan<Vector4> extra, int count)
    {
        if (!extra.IsEmpty)
        {
            CheckCount(nameof(extra), extra.Length, count, count * ShaderInputs.MaxExtraRows);
            if (extra.Length % count != 0)
            {
                throw new ArgumentException($"{extra.Length} extra float4s are not as many for each of {count} vertices.", nameof(extra));
            }

            extra.CopyTo(Reserve(ref _extra, extra.Length));
            for (var i = 0; i < extra.Length; i++)
            {
                if (!Finite(_extra[i].AsVector3()) || !float.IsFinite(_extra[i].W))
                {
                    throw new ArgumentException($"Vertex {i / (extra.Length / count)} must have four finite extra components.", nameof(extra));
                }
            }
        }

        _extraCount = extra.Length;
    }

    private static Span<T> Reserve<T>(ref T[] storage, int count)
    {
        if (storage.Length < count)
        {
            storage = new T[count];
        }

        return storage.AsSpan(0, count);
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
