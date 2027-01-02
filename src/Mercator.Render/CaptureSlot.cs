// SPDX-License-Identifier: AGPL-3.0-only

using Mercator.Platform;
using SDL;
using static SDL.SDL3;

namespace Mercator.Render;

/// <summary>
/// One capture's place in <see cref="FrameCaptures"/>: the download buffer its pixels come back through, kept
/// between captures so capturing the same size again creates nothing, and what the capture in flight is.
/// </summary>
/// <remarks>
/// <see cref="Download"/> runs on the thread running frames and the rest on the capture thread, which is the
/// split SDL_gpu asks for: a command buffer may only be used on the thread that acquired it (SDL_gpu.h:541),
/// while mapping a transfer buffer and waiting a fence are free of that rule (SDL_gpu.h:4214 and 4807).
/// </remarks>
internal sealed unsafe class CaptureSlot
{
    private SDL_GPUTransferBuffer* _buffer;
    private uint _bytes;
    private SDL_GPUFence* _fence;

    /// <summary>Where this capture is being written, as the caller gave it.</summary>
    internal string Path { get; set; } = string.Empty;

    internal int Width { get; set; }

    internal int Height { get; set; }

    /// <summary>Who to tell once the capture is readable, or null when nobody asked.</summary>
    internal FrameCaptured? Captured { get; set; }

    internal FramePixelsArrived? Arrived { get; set; }

    internal long Number { get; set; }

    /// <summary>Whether a capture holds this slot, from being reserved until its file is written.</summary>
    internal bool Busy { get; set; }

    internal void ForgetWhoAsked()
    {
        Captured = null;
        Arrived = null;
    }

    /// <summary>Whether this slot's buffer already takes <paramref name="bytes"/> of pixels.</summary>
    internal bool HasRoomFor(uint bytes) => _bytes >= bytes;

    /// <summary>
    /// Makes the buffer <paramref name="bytes"/> of pixels would come back through, before any capture is
    /// recorded into it. The buffer is a whole picture's worth of pixels, so making it in the frame a
    /// capture is asked for is a hitch in that frame.
    /// </summary>
    /// <exception cref="PlatformException">SDL could not create the buffer.</exception>
    internal void MakeRoomFor(OffscreenTarget target, uint bytes) => _ = Grow(target.Device, bytes);

    /// <summary>
    /// Records the copy of <paramref name="target"/>'s pixels into this slot's buffer, growing it to
    /// <paramref name="bytes"/> first, and hands the copy to the GPU with the fence
    /// <see cref="WaitForTheCopy"/> waits on. Answers whether it had to make that buffer, which is work that
    /// happens once for a size and belongs in a frame nobody is waiting on.
    /// </summary>
    /// <exception cref="PlatformException">SDL could not create the buffer or submit the copy.</exception>
    internal bool Download(OffscreenTarget target, uint bytes, OffscreenTarget? scaledFrom = null)
    {
        var made = Grow(target.Device, bytes);
        var commands = GpuCommands.Acquire(target.Device);
        scaledFrom?.ScaleOnto(commands, target);
        var copy = SDL_BeginGPUCopyPass(commands);
        var source = new SDL_GPUTextureRegion
        {
            texture = target.Texture,
            w = (uint)target.Width,
            h = (uint)target.Height,
            d = 1,
        };
        var destination = new SDL_GPUTextureTransferInfo { transfer_buffer = _buffer };
        SDL_DownloadFromGPUTexture(copy, &source, &destination);
        SDL_EndGPUCopyPass(copy);
        _fence = GpuCommands.SubmitWithFence(commands, "a capture's download");
        return made;
    }

    /// <summary>Waits for the GPU to finish this capture's copy.</summary>
    /// <remarks>
    /// The fence is let go of first: the wait releases it however it ends, so nothing must be able to release
    /// it twice.
    /// </remarks>
    internal void WaitForTheCopy(App app)
    {
        var fence = _fence;
        _fence = null;
        GpuCommands.WaitForAndRelease(app, fence, "a capture's download");
    }

    /// <summary>
    /// The downloaded pixels, or null where SDL could not map them. Never cycling: with cycle set every
    /// backend rotates the buffer's own ring, which belongs to the thread that records copies, not to the one
    /// reading here (SDL_gpu_d3d12.c:5873 and the other two backends).
    /// </summary>
    internal byte* Map(SDL_GPUDevice* device) =>
        (byte*)SDL_MapGPUTransferBuffer(device, _buffer, cycle: false);

    internal void Unmap(SDL_GPUDevice* device) => SDL_UnmapGPUTransferBuffer(device, _buffer);

    /// <summary>
    /// Frees the download buffer. Only safe once the capture thread has stopped: SDL frees a transfer buffer
    /// as soon as it is safe to, not once a mapping is given back (SDL_gpu.h:3428).
    /// </summary>
    internal void Release(App app) => ReleaseOn(app.Device);

    private void ReleaseOn(SDL_GPUDevice* device)
    {
        if (_buffer is null)
        {
            return;
        }

        SDL_ReleaseGPUTransferBuffer(device, _buffer);
        _buffer = null;
        _bytes = 0;
    }

    // The slot is not busy when this runs, so nothing is reading the buffer being replaced. Answers whether
    // a buffer had to be made, which is what tells a frame that did one-time work from one that did not.
    private bool Grow(SDL_GPUDevice* device, uint bytes)
    {
        if (_bytes >= bytes)
        {
            return false;
        }

        ReleaseOn(device);
        var download = new SDL_GPUTransferBufferCreateInfo
        {
            usage = SDL_GPUTransferBufferUsage.SDL_GPU_TRANSFERBUFFERUSAGE_DOWNLOAD,
            size = bytes,
        };
        _buffer = SDL_CreateGPUTransferBuffer(device, &download);
        if (_buffer is null)
        {
            throw GpuCommands.Failure($"create a download buffer of {bytes} bytes");
        }

        _bytes = bytes;
        return true;
    }
}
