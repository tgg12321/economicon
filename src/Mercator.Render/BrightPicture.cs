// SPDX-License-Identifier: AGPL-3.0-only

using Mercator.Platform;
using SDL;
using static SDL.SDL3;

namespace Mercator.Render;

/// <summary>The textures one target's bright scene is drawn and blurred in, at that target's size.</summary>
internal sealed unsafe class BrightPicture : IDisposable
{
    private readonly App _app;
    private readonly nint[] _levels;
    private readonly SDL_GPUTextureFormat _format;
    private readonly int _width;
    private readonly int _height;
    private SDL_GPUTexture* _scene;
    private SDL_GPUTexture* _capped;

    internal BrightPicture(App app, SDL_GPUTextureFormat format, int width, int height)
    {
        _app = app;
        (_format, _width, _height) = (format, width, height);
        _levels = new nint[BloomLevels.MostIn(width, height)];
        try
        {
            _scene = Create(format, width, height);
            for (var level = 0; level < _levels.Length; level++)
            {
                var area = BloomLevels.AreaOf(new TexelRect(0, 0, width, height), level);
                _levels[level] = (nint)Create(format, area.Width, area.Height);
            }
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    internal SDL_GPUTexture* Scene => _scene;

    /// <summary>The mean of the scene's samples, each capped where the tone curve starts. Made when first asked for.</summary>
    internal SDL_GPUTexture* Capped => _capped is null ? _capped = Create(_format, _width, _height) : _capped;

    internal SDL_GPUTexture* Level(int level) => (SDL_GPUTexture*)_levels[level];

    public void Dispose()
    {
        foreach (ref var level in _levels.AsSpan())
        {
            if (level != 0)
            {
                SDL_ReleaseGPUTexture(_app.Device, (SDL_GPUTexture*)level);
                level = 0;
            }
        }

        if (_capped is not null)
        {
            SDL_ReleaseGPUTexture(_app.Device, _capped);
            _capped = null;
        }

        if (_scene is not null)
        {
            SDL_ReleaseGPUTexture(_app.Device, _scene);
            _scene = null;
        }
    }

    private SDL_GPUTexture* Create(SDL_GPUTextureFormat format, int width, int height)
    {
        var info = new SDL_GPUTextureCreateInfo
        {
            type = SDL_GPUTextureType.SDL_GPU_TEXTURETYPE_2D,
            format = format,
            usage = SDL_GPUTextureUsageFlags.SDL_GPU_TEXTUREUSAGE_COLOR_TARGET | SDL_GPUTextureUsageFlags.SDL_GPU_TEXTUREUSAGE_SAMPLER,
            width = (uint)width,
            height = (uint)height,
            layer_count_or_depth = 1,
            num_levels = 1,
        };
        var texture = SDL_CreateGPUTexture(_app.Device, &info);
        return texture is not null
            ? texture
            : throw GpuCommands.Failure($"create a {width} by {height} picture for a bright scene");
    }
}
