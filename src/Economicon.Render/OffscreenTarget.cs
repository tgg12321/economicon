// SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics;
using Economicon.Platform;
using SDL;
using static SDL.SDL3;

namespace Economicon.Render;

/// <summary>
/// A picture on the GPU with no window: it can be cleared to a colour and its pixels read back to memory.
/// Dispose it before its <see cref="App"/>.
/// </summary>
public sealed unsafe class OffscreenTarget : IDisposable
{
    /// <summary>Red, green, blue and alpha, one byte each, in that order.</summary>
    public const int BytesPerPixel = 4;

    // Plain 8-bit RGBA, which every backend can draw to: the bytes read back are the colour's own, in the
    // order a picture file keeps them, with no sRGB curve in between.
    internal const SDL_GPUTextureFormat Format = SDL_GPUTextureFormat.SDL_GPU_TEXTUREFORMAT_R8G8B8A8_UNORM;

    // The largest value of a colour channel, which the GPU takes as a fraction of it.
    private const float ChannelMax = byte.MaxValue;

    private readonly App _app;
    private readonly int _byteCount;
    private SDL_GPUTexture* _texture;
    private SDL_GPUTransferBuffer* _download;

    /// <summary>Creates the target on the App's GPU device, its pixels undefined until it is cleared.</summary>
    /// <exception cref="PlatformException">SDL could not create the target on the GPU.</exception>
    public OffscreenTarget(App app, int width, int height)
    {
        ArgumentNullException.ThrowIfNull(app);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(height);
        _app = app;
        Width = width;
        Height = height;
        _byteCount = checked(width * height * BytesPerPixel);

        var texture = new SDL_GPUTextureCreateInfo
        {
            type = SDL_GPUTextureType.SDL_GPU_TEXTURETYPE_2D,
            format = Format,
            usage = SDL_GPUTextureUsageFlags.SDL_GPU_TEXTUREUSAGE_COLOR_TARGET,
            width = (uint)width,
            height = (uint)height,
            layer_count_or_depth = 1,
            num_levels = 1,
        };
        _texture = SDL_CreateGPUTexture(app.Device, &texture);
        if (_texture is null)
        {
            throw Failure($"create a {width} by {height} colour target");
        }

        // One buffer for every read: creating one per frame would be work on the frame path.
        var download = new SDL_GPUTransferBufferCreateInfo
        {
            usage = SDL_GPUTransferBufferUsage.SDL_GPU_TRANSFERBUFFERUSAGE_DOWNLOAD,
            size = (uint)_byteCount,
        };
        _download = SDL_CreateGPUTransferBuffer(app.Device, &download);
        if (_download is null)
        {
            var failure = Failure($"create a download buffer of {_byteCount} bytes");
            Dispose();
            throw failure;
        }
    }

    public int Width { get; }

    public int Height { get; }

    /// <summary>Sets every pixel to one colour.</summary>
    /// <exception cref="PlatformException">SDL could not hand the clear to the GPU.</exception>
    public void Clear(byte red, byte green, byte blue, byte alpha)
    {
        ObjectDisposedException.ThrowIf(_texture is null, this);
        var commands = AcquireCommands();
        RecordClear(commands, red, green, blue, alpha);
        if (!SDL_SubmitGPUCommandBuffer(commands))
        {
            throw Failure("submit the clear");
        }
    }

    /// <summary>
    /// Copies the target's pixels, top row first, into a buffer of exactly its size, waiting for the GPU to
    /// finish what it was given first.
    /// </summary>
    /// <exception cref="PlatformException">SDL could not download the pixels.</exception>
    public void ReadPixels(Span<byte> pixels)
    {
        ObjectDisposedException.ThrowIf(_texture is null, this);
        ThrowIfNotTheTargetsSize(pixels);

        WaitFor(SubmitWithDownload(AcquireCommands()));
        CopyDownloaded(pixels);
    }

    /// <summary>
    /// One frame, timed where the GPU finishes it: clears the target <paramref name="clears"/> times and
    /// downloads it, all in one submission, waits for the GPU to finish that, then copies the pixels out as
    /// <see cref="ReadPixels"/> does. Each further clear is work for the GPU and next to none for the CPU.
    /// </summary>
    /// <exception cref="PlatformException">SDL could not hand the frame to the GPU or download the pixels.</exception>
    public FrameStamps ClearAndReadFrame(byte red, byte green, byte blue, byte alpha, int clears, Span<byte> pixels)
    {
        ObjectDisposedException.ThrowIf(_texture is null, this);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(clears);
        ThrowIfNotTheTargetsSize(pixels);

        var started = Stopwatch.GetTimestamp();
        var commands = AcquireCommands();
        for (var clear = 0; clear < clears; clear++)
        {
            RecordClear(commands, red, green, blue, alpha);
        }

        var fence = SubmitWithDownload(commands);
        var submitted = Stopwatch.GetTimestamp();
        WaitFor(fence);
        var finished = Stopwatch.GetTimestamp();

        CopyDownloaded(pixels);
        return new(started, submitted, finished);
    }

    /// <summary>
    /// One frame, timed as <see cref="ClearAndReadFrame"/> times its own: clears the target to a colour, draws
    /// the quad over it and downloads the result, all in one submission, then copies the pixels out.
    /// </summary>
    /// <exception cref="PlatformException">SDL could not hand the frame to the GPU or download the pixels.</exception>
    public FrameStamps DrawQuadAndReadFrame(byte red, byte green, byte blue, byte alpha, TexturedQuad quad, Span<byte> pixels)
    {
        ObjectDisposedException.ThrowIf(_texture is null, this);
        ArgumentNullException.ThrowIfNull(quad);
        quad.ThrowIfDisposed();
        ThrowIfNotTheTargetsSize(pixels);

        var started = Stopwatch.GetTimestamp();
        var commands = AcquireCommands();
        var pass = BeginClearedPass(commands, red, green, blue, alpha);
        quad.Draw(pass);
        SDL_EndGPURenderPass(pass);

        var fence = SubmitWithDownload(commands);
        var submitted = Stopwatch.GetTimestamp();
        WaitFor(fence);
        var finished = Stopwatch.GetTimestamp();

        CopyDownloaded(pixels);
        return new(started, submitted, finished);
    }

    public void Dispose()
    {
        if (_download is not null)
        {
            SDL_ReleaseGPUTransferBuffer(_app.Device, _download);
            _download = null;
        }

        if (_texture is not null)
        {
            SDL_ReleaseGPUTexture(_app.Device, _texture);
            _texture = null;
        }
    }

    private void ThrowIfNotTheTargetsSize(Span<byte> pixels)
    {
        if (pixels.Length != _byteCount)
        {
            throw new ArgumentException(
                $"A {Width} by {Height} target reads back into {_byteCount} bytes, not {pixels.Length}.",
                nameof(pixels));
        }
    }

    // A render pass with nothing drawn in it: the clear is what the pass does when it begins.
    private void RecordClear(SDL_GPUCommandBuffer* commands, byte red, byte green, byte blue, byte alpha) =>
        SDL_EndGPURenderPass(BeginClearedPass(commands, red, green, blue, alpha));

    private SDL_GPURenderPass* BeginClearedPass(SDL_GPUCommandBuffer* commands, byte red, byte green, byte blue, byte alpha)
    {
        var target = new SDL_GPUColorTargetInfo
        {
            texture = _texture,
            clear_color = new SDL_FColor
            {
                r = red / ChannelMax,
                g = green / ChannelMax,
                b = blue / ChannelMax,
                a = alpha / ChannelMax,
            },
            load_op = SDL_GPULoadOp.SDL_GPU_LOADOP_CLEAR,
            store_op = SDL_GPUStoreOp.SDL_GPU_STOREOP_STORE,
        };
        return SDL_BeginGPURenderPass(commands, &target, 1, null);
    }

    // Ends the commands with the download of the target and hands them to the GPU.
    private SDL_GPUFence* SubmitWithDownload(SDL_GPUCommandBuffer* commands)
    {
        var copy = SDL_BeginGPUCopyPass(commands);
        var source = new SDL_GPUTextureRegion { texture = _texture, w = (uint)Width, h = (uint)Height, d = 1 };
        var destination = new SDL_GPUTextureTransferInfo { transfer_buffer = _download };
        SDL_DownloadFromGPUTexture(copy, &source, &destination);
        SDL_EndGPUCopyPass(copy);

        var fence = SDL_SubmitGPUCommandBufferAndAcquireFence(commands);
        return fence is not null ? fence : throw Failure("submit the download");
    }

    private void CopyDownloaded(Span<byte> pixels)
    {
        var downloaded = SDL_MapGPUTransferBuffer(_app.Device, _download, cycle: false);
        if (downloaded == 0)
        {
            throw Failure("map the download buffer");
        }

        new ReadOnlySpan<byte>((void*)downloaded, _byteCount).CopyTo(pixels);
        SDL_UnmapGPUTransferBuffer(_app.Device, _download);
    }

    // The download buffer holds the pixels only once the GPU has run the copy, which the fence tells.
    private void WaitFor(SDL_GPUFence* fence)
    {
        var finished = SDL_WaitForGPUFences(_app.Device, wait_all: true, &fence, 1);
        SDL_ReleaseGPUFence(_app.Device, fence);
        if (!finished)
        {
            throw Failure("wait for the GPU to finish the download");
        }
    }

    private SDL_GPUCommandBuffer* AcquireCommands()
    {
        var commands = SDL_AcquireGPUCommandBuffer(_app.Device);
        return commands is not null ? commands : throw Failure("acquire a command buffer");
    }

    private static PlatformException Failure(string action) => new($"SDL could not {action}: {SDL_GetError()}");
}
