// SPDX-License-Identifier: AGPL-3.0-only

using System.Numerics;
using System.Runtime.InteropServices;
using Mercator.Platform;
using SDL;
using static SDL.SDL3;

namespace Mercator.Render;

internal sealed unsafe class MeshBufferPool(App app, Renderer renderer) : IDisposable
{
    private const int LargestPower = 24;
    private const uint LargestBytes = 1u << LargestPower;
    private const int PerSize = 2;

    [StructLayout(LayoutKind.Auto)]
    private struct Slot
    {
        internal nint Buffer;
        internal long LastFrame;
    }

    private readonly Slot[] _slots = new Slot[(LargestPower + 1) * PerSize];
    private readonly Lock _readers = new();

    internal delegate SDL_GPUBuffer* CreateBuffer(SDL_GPUDevice* device, SDL_GPUBufferCreateInfo* info);

    internal CreateBuffer Create { get; set; } = SDL_CreateGPUBuffer;

    private Span<Slot> Slots(uint bytes) => bytes > LargestBytes ? [] :
        _slots.AsSpan(BitOperations.Log2(BitOperations.RoundUpToPowerOf2(bytes)) * PerSize, PerSize);

    internal SDL_GPUBuffer* Take(SDL_GPUBufferCreateInfo info)
    {
        // Only workers compete to take a handle. The frame thread publishes LastFrame before the handle.
        lock (_readers)
        {
            foreach (ref var slot in Slots(info.size))
            {
                var buffer = Volatile.Read(ref slot.Buffer);
                if (buffer != 0 && slot.LastFrame <= renderer.RetiredFrame)
                {
                    Volatile.Write(ref slot.Buffer, 0);
                    return (SDL_GPUBuffer*)buffer;
                }
            }
        }

        if (info.size <= LargestBytes)
        {
            info.size = BitOperations.RoundUpToPowerOf2(info.size);
        }

        var start = renderer.StartTiming();
        var created = Create(app.Device, &info);
        renderer.Timed(MeshPhase.Create, start);
        return created;
    }

    internal void Return(SDL_GPUBuffer* buffer, uint bytes, long lastFrame)
    {
        foreach (ref var slot in Slots(bytes))
        {
            if (Volatile.Read(ref slot.Buffer) == 0)
            {
                slot.LastFrame = lastFrame;
                Volatile.Write(ref slot.Buffer, (nint)buffer);
                return;
            }
        }

        SDL_ReleaseGPUBuffer(app.Device, buffer);
    }

    public void Dispose()
    {
        foreach (ref var slot in _slots.AsSpan())
        {
            if (slot.Buffer != 0)
            {
                SDL_ReleaseGPUBuffer(app.Device, (SDL_GPUBuffer*)slot.Buffer);
                slot = default;
            }
        }
    }
}
