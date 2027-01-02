// SPDX-License-Identifier: AGPL-3.0-only

using System.Numerics;
using System.Runtime.InteropServices;
using Mercator.Platform;
using SDL;

namespace Mercator.Render;

// Only the staging worker advances the source cursor. The renderer counts completed bytes
// and exchanges drawable versions.
internal sealed unsafe class MeshVersion : BufferUpload, IDisposable
{
    private readonly Mesh _owner;
    private MeshGeometry? _source;
    private int _offset;
    private bool _indices;
    private bool _extra;
    private long _remaining;

    internal MeshBuffer<MeshVertex> Vertices { get; }
    internal MeshBuffer<Vector4>? Extra { get; }
    internal MeshBuffer<uint> Indices { get; }

    /// <summary>The highest cell number these vertices carry, or -1 where they carry none.</summary>
    internal int HighestCell { get; }

    internal int ExtraRows { get; }

    internal MeshVersion(App app, Mesh owner, MeshGeometry geometry)
    {
        _owner = owner;
        _source = geometry;
        HighestCell = geometry.HighestCell;
        ExtraRows = geometry.Extra.Length / geometry.Vertices.Length;
        _remaining = ((long)geometry.Vertices.Length * sizeof(MeshVertex)) + ((long)geometry.Indices.Length * sizeof(uint));
        Vertices = new(app, geometry.Vertices.Length, pool: owner.Owner.VertexBuffers);
        try
        {
            Indices = new(app, geometry.Indices.Length, pool: owner.Owner.IndexBuffers);
            if (!geometry.Extra.IsEmpty)
            {
                Extra = new(app, geometry.Extra.Length, pool: owner.Owner.VertexBuffers);
                _remaining += (long)geometry.Extra.Length * sizeof(Vector4);
            }
        }
        catch (PlatformException)
        {
            Vertices.Dispose();
            Indices?.Dispose();
            throw;
        }
    }

    // Displaced versions are linked through submission or cancellation by this, not by the link the upload
    // queue uses: a version is released only once it has been staged, but the two must never share a field.
    internal MeshVersion? NextToRelease { get; set; }

    internal override bool Staged => _source is null;

    internal override bool CarriesGeometry => true;

    internal override SDL_GPUBufferRegion Stage(Span<byte> block)
    {
        var source = _source!;
        var stream = _indices ? MemoryMarshal.AsBytes(source.Indices)
            : _extra ? MemoryMarshal.AsBytes(source.Extra) : MemoryMarshal.AsBytes(source.Vertices);
        var size = Math.Min(stream.Length - _offset, block.Length / sizeof(uint) * sizeof(uint));
        var start = _owner.Owner.StartTiming();
        stream.Slice(_offset, size).CopyTo(block);
        _owner.Owner.Timed(MeshPhase.Stage, start);
        var region = new SDL_GPUBufferRegion
        {
            buffer = _indices ? Indices.Buffer : _extra ? Extra!.Buffer : Vertices.Buffer,
            offset = (uint)_offset,
            size = (uint)size,
        };
        _offset += size;
        if (_offset == stream.Length)
        {
            _offset = 0;
            if (_indices)
            {
                _source = null;
                _owner.Owner.ReturnGeometry(source);
            }

            _indices = _extra || Extra is null;
            _extra = true;
        }

        return region;
    }

    internal override void Copied(int bytes)
    {
        _remaining -= bytes;
        if (_remaining == 0)
        {
            _owner.Publish(this);
        }
    }

    public void Dispose()
    {
        Vertices.Dispose();
        Indices.Dispose();
        Extra?.Dispose();
    }
}
