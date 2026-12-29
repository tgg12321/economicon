// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;
using SDL;

namespace Mercator.Render;

// One set of per-cell records on its way to the GPU, carried in the frames' shared upload allowance beside
// textures and meshes. One of these serves a set for its whole life: a replacement points it at the records
// and the buffer again, so replacing allocates nothing. Only the staging worker advances the source cursor;
// only the renderer counts the bytes a finished frame copied.
internal sealed unsafe class CellRecordUpload(CellRecords owner) : BufferUpload
{
    private PackedCellRecord[]? _source;
    private MeshBuffer<PackedCellRecord>? _into;
    private int _offset;
    private long _remaining;

    // Points it at the records to carry and the buffer they belong in. Called on the renderer's thread, or on
    // the thread of the pool that packed a hand-over, while the upload thread holds nothing of it; the
    // interlocked handoff that follows publishes these fields.
    internal void Carry(PackedCellRecord[] records, MeshBuffer<PackedCellRecord> into)
    {
        _source = records;
        _into = into;
        _offset = 0;
        _remaining = (long)records.Length * sizeof(PackedCellRecord);
    }

    internal override bool Staged => _source is null;

    internal override bool CarriesGeometry => false;

    internal override SDL_GPUBufferRegion Stage(Span<byte> block)
    {
        var stream = MemoryMarshal.AsBytes(_source!.AsSpan());

        // Whole four-byte words, which is what a record's own fields are made of, so no field is ever split
        // across the word boundary a GPU buffer copy works in.
        var size = Math.Min(stream.Length - _offset, block.Length / sizeof(uint) * sizeof(uint));
        stream.Slice(_offset, size).CopyTo(block);
        var region = new SDL_GPUBufferRegion
        {
            buffer = _into!.Buffer,
            offset = (uint)_offset,
            size = (uint)size,
        };
        _offset += size;
        if (_offset == stream.Length)
        {
            _source = null;
        }

        return region;
    }

    internal override void Copied(int bytes)
    {
        _remaining -= bytes;
        if (_remaining == 0)
        {
            owner.Arrived();
        }
    }
}
