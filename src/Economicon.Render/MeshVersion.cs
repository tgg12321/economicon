// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;
using Economicon.Platform;
using SDL;

namespace Economicon.Render;

// A private pair until every byte has retired. Only the staging worker advances the source
// cursor. Only the renderer advances the completed byte count and exchanges drawable versions.
internal sealed unsafe class MeshVersion : IDisposable, IWaitingToUpload<MeshVersion>
{
    private readonly Mesh _owner;
    private MeshGeometry? _source;
    private int _offset;
    private bool _indices;
    private long _remaining;

    internal MeshBuffer<MeshVertex> Vertices { get; }
    internal MeshBuffer<uint> Indices { get; }

    internal MeshVersion(App app, Mesh owner, MeshGeometry geometry)
    {
        _owner = owner;
        _source = geometry;
        _remaining = ((long)geometry.Vertices.Length * sizeof(MeshVertex)) + ((long)geometry.Indices.Length * sizeof(uint));
        Vertices = new(app, geometry.Vertices.Length, stagedExternally: true);
        try
        {
            Indices = new(app, geometry.Indices.Length, stagedExternally: true);
        }
        catch (PlatformException)
        {
            Vertices.Dispose();
            throw;
        }
    }

    internal MeshVersion? NextToRelease { get; set; }

    // The next version waiting for the upload thread, which queues them without allocating. Its own link, not
    // NextToRelease: a version is released only once it has been staged, but the two must never share a field.
    MeshVersion? IWaitingToUpload<MeshVersion>.NextWaitingToUpload { get; set; }

    internal bool Staged => _source is null;

    internal SDL_GPUBufferRegion Stage(Span<byte> block)
    {
        var source = _source!;
        var stream = _indices ? MemoryMarshal.AsBytes(source.Indices.AsSpan()) : MemoryMarshal.AsBytes(source.Vertices.AsSpan());
        var size = Math.Min(stream.Length - _offset, block.Length / sizeof(uint) * sizeof(uint));
        stream.Slice(_offset, size).CopyTo(block);
        var region = new SDL_GPUBufferRegion
        {
            buffer = _indices ? Indices.Buffer : Vertices.Buffer,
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
            }

            _indices = true;
        }

        return region;
    }

    internal void Copied(int bytes)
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
    }
}
