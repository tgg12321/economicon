// SPDX-License-Identifier: AGPL-3.0-only

using Mercator.Platform;
using SDL;
using static SDL.SDL3;

namespace Mercator.Render;

/// <summary>Every pipeline the scene pass draws through, for a picture of one colour format.</summary>
internal sealed unsafe class ScenePipelines : IDisposable
{
    private readonly App _app;
    private readonly MeshPipeline _opaque;
    private readonly MeshPipeline _transparent;
    private readonly MeshPipeline _textured;
    private readonly MeshPipeline _litOpaque;
    private readonly MeshPipeline _litTransparent;

    internal ScenePipelines(App app, SDL_GPUTextureFormat colour, SDL_GPUTextureFormat depth, SDL_GPUSampleCount samples)
    {
        _app = app;
        Samples = samples;
        try
        {
            Sprites = SpriteQueue.CreatePipeline(app, colour, depth, scene: true, samples);
            Lines = SpriteQueue.CreateLinePipeline(app, colour, depth, scene: true, samples);
            _opaque = new MeshPipeline(app, colour, depth, MeshShading.Solid, opaque: true, samples);
            _transparent = new MeshPipeline(app, colour, depth, MeshShading.Solid, opaque: false, samples);
            _textured = new MeshPipeline(app, colour, depth, MeshShading.Textured, opaque: false, samples);
            _litOpaque = new MeshPipeline(app, colour, depth, MeshShading.Lit, opaque: true, samples);
            _litTransparent = new MeshPipeline(app, colour, depth, MeshShading.Lit, opaque: false, samples);
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    internal SDL_GPUSampleCount Samples { get; }

    internal SDL_GPUGraphicsPipeline* Sprites { get; private set; }

    internal SDL_GPUGraphicsPipeline* Lines { get; private set; }

    internal MeshPipeline Of(in MeshMaterial material, bool opaque) =>
        material.Texture is not null ? _textured
        : material.IsLit ? (opaque ? _litOpaque : _litTransparent)
        : opaque ? _opaque : _transparent;

    public void Dispose()
    {
        _opaque?.Dispose();
        _transparent?.Dispose();
        _textured?.Dispose();
        _litOpaque?.Dispose();
        _litTransparent?.Dispose();
        if (Lines is not null)
        {
            SDL_ReleaseGPUGraphicsPipeline(_app.Device, Lines);
            Lines = null;
        }

        if (Sprites is not null)
        {
            SDL_ReleaseGPUGraphicsPipeline(_app.Device, Sprites);
            Sprites = null;
        }
    }
}
