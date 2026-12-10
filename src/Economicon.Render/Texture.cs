// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Platform;
using SDL;
using static SDL.SDL3;

namespace Economicon.Render;

/// <summary>
/// A picture on the GPU that sprites draw parts of, made from RGBA pixels given in code by
/// <see cref="IRenderer.CreateTexture"/>. Dispose it before its <see cref="App"/>.
/// </summary>
public sealed unsafe class Texture : IDisposable
{
    private readonly App _app;
    private SDL_GPUTexture* _texture;

    /// <summary>
    /// Creates the texture on the App's GPU device and uploads the pixels, top row first. The renderer has
    /// already judged the size against its limit.
    /// </summary>
    /// <exception cref="PlatformException">SDL could not create the texture or upload its pixels.</exception>
    internal Texture(App app, int width, int height, ReadOnlySpan<byte> pixels)
    {
        _app = app;
        Width = width;
        Height = height;

        var texture = new SDL_GPUTextureCreateInfo
        {
            type = SDL_GPUTextureType.SDL_GPU_TEXTURETYPE_2D,
            format = OffscreenTarget.Format,
            usage = SDL_GPUTextureUsageFlags.SDL_GPU_TEXTUREUSAGE_SAMPLER,
            width = (uint)width,
            height = (uint)height,
            layer_count_or_depth = 1,
            num_levels = 1,
        };
        _texture = SDL_CreateGPUTexture(app.Device, &texture);
        if (_texture is null)
        {
            throw GpuCommands.Failure($"create a {width} by {height} texture");
        }

        try
        {
            Upload(pixels);
        }
        catch (PlatformException)
        {
            Dispose();
            throw;
        }
    }

    public int Width { get; }

    public int Height { get; }

    public void Dispose()
    {
        if (_texture is not null)
        {
            SDL_ReleaseGPUTexture(_app.Device, _texture);
            _texture = null;
        }
    }

    internal SDL_GPUTexture* Handle => _texture;

    internal void ThrowIfDisposed() => ObjectDisposedException.ThrowIf(_texture is null, this);

    /// <summary>Whether the rectangle lies inside the texture and covers at least one texel.</summary>
    internal bool Holds(TexelRect rect) =>
        rect.Left >= 0 && rect.Top >= 0 && rect.Width > 0 && rect.Height > 0
        && rect.Left + rect.Width <= Width && rect.Top + rect.Height <= Height;

    // The pixels go through a staging buffer of their own, which SDL keeps until the copy has run. A later
    // task (T7) moves this copy off the thread that runs frames; here it is one-off work at creation.
    private void Upload(ReadOnlySpan<byte> pixels)
    {
        var upload = new SDL_GPUTransferBufferCreateInfo
        {
            usage = SDL_GPUTransferBufferUsage.SDL_GPU_TRANSFERBUFFERUSAGE_UPLOAD,
            size = (uint)pixels.Length,
        };
        var staging = SDL_CreateGPUTransferBuffer(_app.Device, &upload);
        if (staging is null)
        {
            throw GpuCommands.Failure($"create an upload buffer of {pixels.Length} bytes");
        }

        try
        {
            var mapped = SDL_MapGPUTransferBuffer(_app.Device, staging, cycle: false);
            if (mapped == 0)
            {
                throw GpuCommands.Failure("map the upload buffer");
            }

            pixels.CopyTo(new Span<byte>((void*)mapped, pixels.Length));
            SDL_UnmapGPUTransferBuffer(_app.Device, staging);

            var commands = GpuCommands.Acquire(_app.Device);
            var copy = SDL_BeginGPUCopyPass(commands);
            var source = new SDL_GPUTextureTransferInfo { transfer_buffer = staging };
            var destination = new SDL_GPUTextureRegion { texture = _texture, w = (uint)Width, h = (uint)Height, d = 1 };
            SDL_UploadToGPUTexture(copy, &source, &destination, cycle: false);
            SDL_EndGPUCopyPass(copy);
            if (!SDL_SubmitGPUCommandBuffer(commands))
            {
                throw GpuCommands.Failure($"submit the upload of a {Width} by {Height} texture");
            }
        }
        finally
        {
            SDL_ReleaseGPUTransferBuffer(_app.Device, staging);
        }
    }
}
