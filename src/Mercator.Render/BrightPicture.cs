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
    private SDL_GPUTexture* _scene;

    internal BrightPicture(App app, in SceneColour formats, int width, int height)
    {
        _app = app;
        _levels = new nint[BloomLevels.MostIn(width, height)];
        try
        {
            _scene = Create(formats.Scene, width, height);
            for (var level = 0; level < _levels.Length; level++)
            {
                var area = BloomLevels.AreaOf(new TexelRect(0, 0, width, height), level);
                _levels[level] = (nint)Create(formats.Bloom, area.Width, area.Height);
            }
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    internal SDL_GPUTexture* Scene => _scene;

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
