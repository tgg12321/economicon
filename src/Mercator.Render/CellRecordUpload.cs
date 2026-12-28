// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;
using SDL;

namespace Mercator.Render;

// One set of per-cell records on its way to the GPU, carried in the frames' shared upload allowance beside
// textures and meshes. Only the staging worker advances the source cursor; only the renderer counts the bytes
// a finished frame copied.
internal sealed unsafe class CellRecordUpload(CellRecords owner, PackedCellRecord[] records) : BufferUpload
{
    private PackedCellRecord[]? _source = records;
    private int _offset;
    private long _remaining = (long)records.Length * sizeof(PackedCellRecord);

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
            buffer = owner.Buffer.Buffer,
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
