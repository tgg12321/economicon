// SPDX-License-Identifier: AGPL-3.0-only

using SDL;
using static SDL.SDL3;

namespace Mercator.Render;

internal sealed unsafe partial class TextureUploads
{
    private void Record(SDL_GPUCommandBuffer* commands, Batch batch)
    {
        var copy = SDL_BeginGPUCopyPass(commands);
        if (copy is null)
        {
            throw GpuCommands.Failure("begin the shared texture, mesh and cell record upload pass");
        }

        for (var taken = 0; taken < batch.Count; taken++)
        {
            var chunk = batch.Chunks[taken];
            if (chunk.Stream is not null)
            {
                var from = new SDL_GPUTransferBufferLocation { transfer_buffer = (SDL_GPUTransferBuffer*)_blocks[chunk.Block] };
                var to = chunk.Region;
                SDL_UploadToGPUBuffer(copy, &from, &to, cycle: false);
                continue;
            }

            var source = new SDL_GPUTextureTransferInfo
            {
                transfer_buffer = (SDL_GPUTransferBuffer*)_blocks[chunk.Block],
            };
            var destination = new SDL_GPUTextureRegion
            {
                texture = chunk.Texture!.Handle,
                y = (uint)chunk.FirstRow,
                w = (uint)chunk.Texture.Width,
                h = (uint)chunk.Rows,
                d = 1,
            };

            // A block holds one chunk, from its first byte, so the offset SDL's Direct3D 12 backend wants
            // aligned is always 0 and no realignment copy is made for it (progress.md, T7).
            SDL_UploadToGPUTexture(copy, &source, &destination, cycle: false);
        }

        SDL_EndGPUCopyPass(copy);
        MakeSmallerCopies(commands, batch);
    }

    private static void MakeSmallerCopies(SDL_GPUCommandBuffer* commands, Batch batch)
    {
        for (var taken = 0; taken < batch.Count; taken++)
        {
            var chunk = batch.Chunks[taken];
            if (chunk.Texture is { HasMipmaps: true } texture && texture.IsLastToCarry(chunk.FirstRow + chunk.Rows))
            {
                SDL_GenerateMipmapsForGPUTexture(commands, texture.Handle);
            }
        }
    }

    // Only the frame thread touches a batch. Its slot stays reserved from recording through
    // cancellation or fence retirement, even if other submissions finish in the meantime.
    private sealed class Batch(int capacity)
    {
        internal Chunk[] Chunks { get; } = new Chunk[capacity];

        internal int Count { get; set; }
    }

    private readonly record struct Chunk(
        int Block, Texture? Texture, int FirstRow, int Rows, BufferUpload? Stream, SDL_GPUBufferRegion Region)
    {
        internal int Bytes => Texture is null ? (int)Region.size : Rows * Texture.BytesPerRow;
    }
}
