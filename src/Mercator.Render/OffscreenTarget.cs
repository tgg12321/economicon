// SPDX-License-Identifier: AGPL-3.0-only

using Mercator.Platform;
using SDL;
using static SDL.SDL3;

namespace Mercator.Render;

/// <summary>
/// A picture on the GPU with no window, which a frame draws into and whose pixels can be read back to
/// memory. Made by <see cref="IRenderer.CreateOffscreenTarget"/>; dispose it before its <see cref="App"/>.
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
    private readonly SDL_GPUTextureFormat _depthFormat;
    private readonly int _byteCount;
    private SDL_GPUTexture* _texture;
    private SDL_GPUTexture* _depth;
    private SDL_GPUTexture* _colourSamples;
    private SDL_GPUTexture* _lightSamples;
    private SDL_GPUSampleCount _samples;

    internal SDL_GPUTexture* LightSamples => _lightSamples;
    private SDL_GPUTransferBuffer* _download;

    /// <summary>
    /// Creates the target on the App's GPU device, its pixels undefined until a frame clears it. The
    /// renderer has already judged the size against its limit. A target that is <paramref name="copiedOn"/>
    /// can also be the source of a blit, which a window target needs to put the frame on its swapchain. The
    /// scene's depth texture, made on the first scene pass, takes the <paramref name="depthFormat"/> the
    /// renderer's device offered.
    /// </summary>
    /// <exception cref="PlatformException">SDL could not create the target on the GPU.</exception>
    internal OffscreenTarget(App app, int width, int height, bool copiedOn, SDL_GPUTextureFormat depthFormat)
    {
        _app = app;
        _depthFormat = depthFormat;
        Width = width;
        Height = height;
        _byteCount = checked(width * height * BytesPerPixel);

        // A blit is a draw that samples its source, so the source needs the sampler usage as well.
        var usage = SDL_GPUTextureUsageFlags.SDL_GPU_TEXTUREUSAGE_COLOR_TARGET;
        if (copiedOn)
        {
            usage |= SDL_GPUTextureUsageFlags.SDL_GPU_TEXTUREUSAGE_SAMPLER;
        }

        var texture = new SDL_GPUTextureCreateInfo
        {
            type = SDL_GPUTextureType.SDL_GPU_TEXTURETYPE_2D,
            format = Format,
            usage = usage,
            width = (uint)width,
            height = (uint)height,
            layer_count_or_depth = 1,
            num_levels = 1,
        };
        _texture = SDL_CreateGPUTexture(app.Device, &texture);
        if (_texture is null)
        {
            throw GpuCommands.Failure($"create a {width} by {height} colour target");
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
            var failure = GpuCommands.Failure($"create a download buffer of {_byteCount} bytes");
            Dispose();
            throw failure;
        }
    }

    internal BrightPicture? BrightPicture { get; private set; }

    public int Width { get; }

    public int Height { get; }

    /// <summary>
    /// Copies the target's pixels, top row first, into a buffer of exactly its size, waiting for the GPU to
    /// finish what it was given first.
    /// </summary>
    /// <exception cref="ArgumentException">The buffer is not the target's size.</exception>
    /// <exception cref="PlatformException">SDL could not download the pixels.</exception>
    public void ReadPixels(Span<byte> pixels)
    {
        ThrowIfDisposed();
        if (pixels.Length != _byteCount)
        {
            throw new ArgumentException(
                $"A {Width} by {Height} target reads back into {_byteCount} bytes, not {pixels.Length}.",
                nameof(pixels));
        }

        var commands = GpuCommands.Acquire(_app);
        var copy = SDL_BeginGPUCopyPass(commands);
        var source = new SDL_GPUTextureRegion { texture = _texture, w = (uint)Width, h = (uint)Height, d = 1 };
        var destination = new SDL_GPUTextureTransferInfo { transfer_buffer = _download };
        SDL_DownloadFromGPUTexture(copy, &source, &destination);
        SDL_EndGPUCopyPass(copy);

        // The download buffer holds the pixels only once the GPU has run the copy, which the fence tells.
        var fence = GpuCommands.SubmitWithFence(commands, "the download");
        GpuCommands.WaitForAndRelease(_app, fence, "the download");

        var downloaded = SDL_MapGPUTransferBuffer(_app.Device, _download, cycle: false);
        if (downloaded == 0)
        {
            throw GpuCommands.Failure("map the download buffer");
        }

        new ReadOnlySpan<byte>((void*)downloaded, _byteCount).CopyTo(pixels);
        SDL_UnmapGPUTransferBuffer(_app.Device, _download);
    }

    public void Dispose()
    {
        if (_download is not null)
        {
            SDL_ReleaseGPUTransferBuffer(_app.Device, _download);
            _download = null;
        }

        BrightPicture?.Dispose();
        BrightPicture = null;
        ReleaseSamples();

        if (_texture is not null)
        {
            SDL_ReleaseGPUTexture(_app.Device, _texture);
            _texture = null;
        }
    }

    /// <summary>The device the target was made on, which a capture acquires its command buffer from.</summary>
    internal SDL_GPUDevice* Device => _app.Device;

    /// <summary>The colour texture a capture copies its pixels out of.</summary>
    internal SDL_GPUTexture* Texture => _texture;

    internal void ThrowIfDisposed() => ObjectDisposedException.ThrowIf(_texture is null, this);

    /// <summary>A pass that starts by setting every pixel of the target to one colour.</summary>
    internal SDL_GPURenderPass* BeginClearedPass(SDL_GPUCommandBuffer* commands, Rgba colour) =>
        BeginPass(commands, _texture, SDL_GPULoadOp.SDL_GPU_LOADOP_CLEAR, colour);

    /// <summary>A pass that draws over what the target already holds.</summary>
    internal SDL_GPURenderPass* BeginLoadedPass(SDL_GPUCommandBuffer* commands) =>
        BeginPass(commands, _texture, SDL_GPULoadOp.SDL_GPU_LOADOP_LOAD, default);

    /// <summary>
    /// Copies the whole target onto another texture of the given size, scaling it if the sizes differ. Must
    /// not be called inside a pass.
    /// </summary>
    internal void BlitOnto(SDL_GPUCommandBuffer* commands, SDL_GPUTexture* destination, int width, int height)
    {
        var blit = new SDL_GPUBlitInfo
        {
            source = new SDL_GPUBlitRegion
            {
                texture = _texture,
                w = (uint)Width,
                h = (uint)Height,
            },
            destination = new SDL_GPUBlitRegion
            {
                texture = destination,
                w = (uint)width,
                h = (uint)height,
            },

            // The blit covers the whole destination, so what it held before does not have to be loaded.
            load_op = SDL_GPULoadOp.SDL_GPU_LOADOP_DONT_CARE,
            filter = SDL_GPUFilter.SDL_GPU_FILTER_NEAREST,
        };
        SDL_BlitGPUTexture(commands, &blit);
    }

    /// <summary>Scales this picture onto another, whole and in its own shape, with black where it does not reach.</summary>
    internal void ScaleOnto(SDL_GPUCommandBuffer* commands, OffscreenTarget onto)
    {
        var scale = Math.Min((double)onto.Width / Width, (double)onto.Height / Height);
        var width = Math.Clamp((int)Math.Round(Width * scale), 1, onto.Width);
        var height = Math.Clamp((int)Math.Round(Height * scale), 1, onto.Height);
        var blit = new SDL_GPUBlitInfo
        {
            source = new SDL_GPUBlitRegion { texture = _texture, w = (uint)Width, h = (uint)Height },
            destination = new SDL_GPUBlitRegion
            {
                texture = onto._texture,
                x = (uint)((onto.Width - width) / 2),
                y = (uint)((onto.Height - height) / 2),
                w = (uint)width,
                h = (uint)height,
            },
            load_op = SDL_GPULoadOp.SDL_GPU_LOADOP_CLEAR,
            clear_color = new SDL_FColor { a = 1 },
            filter = SDL_GPUFilter.SDL_GPU_FILTER_LINEAR,
        };
        SDL_BlitGPUTexture(commands, &blit);
    }

    internal SDL_GPURenderPass* BeginScene(
        SDL_GPUCommandBuffer* commands, SDL_GPUSampleCount samples = default, Rgba colour = default)
    {
        var depth = ClearedDepth(samples);
        if (samples == SDL_GPUSampleCount.SDL_GPU_SAMPLECOUNT_1)
        {
            return BeginPass(commands, _texture, SDL_GPULoadOp.SDL_GPU_LOADOP_LOAD, default, &depth);
        }

        EnsureTexture(ref _colourSamples, Format, SDL_GPUTextureUsageFlags.SDL_GPU_TEXTUREUSAGE_COLOR_TARGET);
        return BeginPass(commands, _colourSamples, SDL_GPULoadOp.SDL_GPU_LOADOP_CLEAR, colour, &depth, _texture);
    }

    internal SDL_GPURenderPass* BeginBrightScene(
        SDL_GPUCommandBuffer* commands, SDL_GPUTextureFormat format, Rgba colour, SDL_GPUSampleCount samples, bool read)
    {
        BrightPicture ??= new BrightPicture(_app, format, Width, Height);
        var depth = ClearedDepth(samples);
        if (samples == SDL_GPUSampleCount.SDL_GPU_SAMPLECOUNT_1)
        {
            return BeginPass(commands, BrightPicture.Scene, SDL_GPULoadOp.SDL_GPU_LOADOP_CLEAR, colour, &depth);
        }

        var usage = SDL_GPUTextureUsageFlags.SDL_GPU_TEXTUREUSAGE_COLOR_TARGET;
        if (read)
        {
            usage |= SDL_GPUTextureUsageFlags.SDL_GPU_TEXTUREUSAGE_GRAPHICS_STORAGE_READ;
        }

        EnsureTexture(ref _lightSamples, format, usage);
        return BeginPass(commands, _lightSamples, SDL_GPULoadOp.SDL_GPU_LOADOP_CLEAR, colour, &depth, BrightPicture.Scene, keep: true);
    }

    internal SDL_GPURenderPass* BeginCapping(SDL_GPUCommandBuffer* commands) =>
        BeginPass(commands, _lightSamples, SDL_GPULoadOp.SDL_GPU_LOADOP_LOAD, default, resolve: BrightPicture!.Capped);

    private void ReleaseSamples()
    {
        Release(ref _depth);
        Release(ref _colourSamples);
        Release(ref _lightSamples);
    }

    private void Release(ref SDL_GPUTexture* texture)
    {
        if (texture is not null)
        {
            SDL_ReleaseGPUTexture(_app.Device, texture);
            texture = null;
        }
    }

    private void EnsureTexture(ref SDL_GPUTexture* texture, SDL_GPUTextureFormat format, SDL_GPUTextureUsageFlags usage)
    {
        if (texture is not null)
        {
            return;
        }

        var info = new SDL_GPUTextureCreateInfo
        {
            type = SDL_GPUTextureType.SDL_GPU_TEXTURETYPE_2D,
            format = format,
            usage = usage,
            width = (uint)Width,
            height = (uint)Height,
            layer_count_or_depth = 1,
            num_levels = 1,
            sample_count = _samples,
        };
        texture = SDL_CreateGPUTexture(_app.Device, &info);
        if (texture is null)
        {
            throw GpuCommands.Failure($"create the scene target for {format} with {_samples}");
        }
    }

    private SDL_GPUDepthStencilTargetInfo ClearedDepth(SDL_GPUSampleCount samples)
    {
        if (samples != _samples)
        {
            ReleaseSamples();
            _samples = samples;
        }

        EnsureTexture(ref _depth, _depthFormat, SDL_GPUTextureUsageFlags.SDL_GPU_TEXTUREUSAGE_DEPTH_STENCIL_TARGET);
        return new SDL_GPUDepthStencilTargetInfo
        {
            texture = _depth,
            clear_depth = 1,
            load_op = SDL_GPULoadOp.SDL_GPU_LOADOP_CLEAR,
            store_op = SDL_GPUStoreOp.SDL_GPU_STOREOP_DONT_CARE,
            stencil_load_op = SDL_GPULoadOp.SDL_GPU_LOADOP_DONT_CARE,
            stencil_store_op = SDL_GPUStoreOp.SDL_GPU_STOREOP_DONT_CARE,
        };
    }

    private static SDL_GPURenderPass* BeginPass(
        SDL_GPUCommandBuffer* commands, SDL_GPUTexture* picture, SDL_GPULoadOp load, Rgba colour,
        SDL_GPUDepthStencilTargetInfo* depth = null, SDL_GPUTexture* resolve = null, bool keep = false)
    {
        var target = new SDL_GPUColorTargetInfo
        {
            texture = picture,
            clear_color = new SDL_FColor
            {
                r = colour.Red / ChannelMax,
                g = colour.Green / ChannelMax,
                b = colour.Blue / ChannelMax,
                a = colour.Alpha / ChannelMax,
            },
            load_op = load,
            resolve_texture = resolve,
            store_op = resolve is null ? SDL_GPUStoreOp.SDL_GPU_STOREOP_STORE
                : keep ? SDL_GPUStoreOp.SDL_GPU_STOREOP_RESOLVE_AND_STORE : SDL_GPUStoreOp.SDL_GPU_STOREOP_RESOLVE,
        };
        return SDL_BeginGPURenderPass(commands, &target, 1, depth);
    }
}
