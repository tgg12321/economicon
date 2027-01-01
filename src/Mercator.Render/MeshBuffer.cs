// SPDX-License-Identifier: AGPL-3.0-only

using Mercator.Platform;
using SDL;
using static SDL.SDL3;

namespace Mercator.Render;

/// <summary>One typed GPU stream, replaced as a whole without overwriting a frame in flight.</summary>
internal sealed unsafe class MeshBuffer<T> : IDisposable
    where T : unmanaged
{
    private readonly App _app;
    private readonly int _capacity;
    private SDL_GPUTransferBuffer* _staging;

    internal SDL_GPUBuffer* Buffer { get; private set; }

    internal uint Count { get; private set; }

    internal MeshBuffer(App app, int capacity, bool stagedExternally = false, MeshBufferPool? pool = null)
    {
        _app = app;
        _capacity = capacity;
        var bytes = checked((uint)(capacity * sizeof(T)));
        var info = new SDL_GPUBufferCreateInfo
        {
            size = bytes,
            // What the stream is read as decides what it is made for: a mesh's indices, the per-cell
            // records the lit vertex shader looks up, or a vertex or instance stream.
            usage = typeof(T) == typeof(uint) ? SDL_GPUBufferUsageFlags.SDL_GPU_BUFFERUSAGE_INDEX
                : typeof(T) == typeof(PackedCellRecord) ? SDL_GPUBufferUsageFlags.SDL_GPU_BUFFERUSAGE_GRAPHICS_STORAGE_READ
                : SDL_GPUBufferUsageFlags.SDL_GPU_BUFFERUSAGE_VERTEX,
        };
        Buffer = pool is null ? SDL_CreateGPUBuffer(app.Device, &info) : pool.Take(info);
        if (Buffer is null)
        {
            throw GpuCommands.Failure("create a mesh buffer");
        }

        if (stagedExternally || pool is not null)
        {
            Count = (uint)capacity;
            return;
        }

        var upload = new SDL_GPUTransferBufferCreateInfo
        {
            size = bytes,
            usage = SDL_GPUTransferBufferUsage.SDL_GPU_TRANSFERBUFFERUSAGE_UPLOAD,
        };
        _staging = SDL_CreateGPUTransferBuffer(app.Device, &upload);
        if (_staging is null)
        {
            Dispose();
            throw GpuCommands.Failure("create a mesh staging buffer");
        }
    }

    internal void Retire(MeshBufferPool pool, long lastFrame)
    {
        pool.Return(Buffer, (uint)(_capacity * sizeof(T)), lastFrame);
        Buffer = null;
    }

    internal void Upload(SDL_GPUCommandBuffer* commands, ReadOnlySpan<T> records)
    {
        ArgumentOutOfRangeException.ThrowIfGreaterThan(records.Length, _capacity, nameof(records));
        var mapped = SDL_MapGPUTransferBuffer(_app.Device, _staging, cycle: true);
        if (mapped == 0)
        {
            throw GpuCommands.Failure("map a mesh staging buffer");
        }

        records.CopyTo(new Span<T>((void*)mapped, records.Length));
        SDL_UnmapGPUTransferBuffer(_app.Device, _staging);
        var copy = SDL_BeginGPUCopyPass(commands);
        if (copy is null)
        {
            throw GpuCommands.Failure("begin a mesh copy");
        }

        var source = new SDL_GPUTransferBufferLocation { transfer_buffer = _staging };
        var destination = new SDL_GPUBufferRegion { buffer = Buffer, size = (uint)(records.Length * sizeof(T)) };
        SDL_UploadToGPUBuffer(copy, &source, &destination, cycle: true);
        SDL_EndGPUCopyPass(copy);
        Count = (uint)records.Length;
    }

    public void Dispose()
    {
        if (_staging is not null)
        {
            SDL_ReleaseGPUTransferBuffer(_app.Device, _staging);
            _staging = null;
        }

        if (Buffer is not null)
        {
            SDL_ReleaseGPUBuffer(_app.Device, Buffer);
            Buffer = null;
        }
    }
}
