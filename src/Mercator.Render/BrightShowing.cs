// SPDX-License-Identifier: AGPL-3.0-only

using System.Numerics;
using System.Runtime.InteropServices;
using Mercator.Platform;
using SDL;
using static SDL.SDL3;

namespace Mercator.Render;

/// <summary>Blurs what is brighter than white in a bright scene and shows the scene on the target.</summary>
internal sealed unsafe class BrightShowing : IDisposable
{
    private const uint Corners = 4;

    private readonly App _app;
    private readonly SDL_GPUSampleCount _samples;
    private readonly SDL_GPUSampler* _nearest;
    private readonly SDL_GPUSampler* _linear;
    private SDL_GPUGraphicsPipeline* _pick;
    private SDL_GPUGraphicsPipeline* _shrink;
    private SDL_GPUGraphicsPipeline* _spread;
    private SDL_GPUGraphicsPipeline* _show;
    private SDL_GPUGraphicsPipeline* _resolve;
    private SDL_GPUGraphicsPipeline* _cap;
    private SDL_GPUGraphicsPipeline* _capped;

    /// <summary>Whether the last shader reads every sample, rather than two means of them.</summary>
    internal bool ReadsSamples => _resolve is not null;

    // SDL's Vulkan backend moves samples a shader reads to the general layout, where a card may have to unpack them.
    internal static bool ReadsSamplesCheaply(App app) =>
        !string.Equals(app.DeviceBackend, "vulkan", StringComparison.Ordinal);

    /// <summary>The samplers stay the caller's.</summary>
    internal BrightShowing(
        App app, SDL_GPUTextureFormat bloom, SDL_GPUSampler* nearest, SDL_GPUSampler* linear,
        SDL_GPUSampleCount samples, bool mayReadSamples)
    {
        _app = app;
        _samples = samples;
        _nearest = nearest;
        _linear = linear;
        try
        {
            var replacing = new SDL_GPUColorTargetDescription { format = bloom };
            _pick = Create("BloomPick.frag", samplers: 1, replacing);
            _shrink = Create("BloomShrink.frag", samplers: 1, replacing);
            _spread = Create("BloomSpread.frag", samplers: 1, SpriteQueue.PremultipliedAlphaTarget(bloom));
            _show = Create("BrightShow.frag", samplers: 2, new() { format = OffscreenTarget.Format });
            if (samples == SDL_GPUSampleCount.SDL_GPU_SAMPLECOUNT_1)
            {
                return;
            }

            if (mayReadSamples && SDL_GPUTextureSupportsFormat(
                app.Device, bloom, SDL_GPUTextureType.SDL_GPU_TEXTURETYPE_2D,
                SDL_GPUTextureUsageFlags.SDL_GPU_TEXTUREUSAGE_COLOR_TARGET
                    | SDL_GPUTextureUsageFlags.SDL_GPU_TEXTUREUSAGE_GRAPHICS_STORAGE_READ))
            {
                _resolve = Create("BrightResolve.frag", samplers: 1, new() { format = OffscreenTarget.Format }, storageTextures: 1);
                return;
            }

            _cap = Create("BrightCap.frag", samplers: 1, KeepingTheSmaller(bloom), samples: samples);
            _capped = Create("BrightCapped.frag", samplers: 3, new() { format = OffscreenTarget.Format });
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private readonly record struct Area(Vector2 Corner, Vector2 Size, Vector2 Texel)
    {
        internal static Area Of(in TexelRect inside, int width, int height) => new(
            new Vector2(inside.Left, inside.Top),
            new Vector2(inside.Width, inside.Height),
            new Vector2(1f / width, 1f / height));
    }

    [StructLayout(LayoutKind.Sequential)]
    private readonly record struct Pick(Area From, float Exposure, float Threshold, float Shrink);

    [StructLayout(LayoutKind.Sequential)]
    private readonly record struct Blur(Area From, float Share);

    [StructLayout(LayoutKind.Sequential)]
    private readonly record struct Show(Area From, Vector2 SceneTexel, float Exposure, float Strength, float Samples);

    /// <summary>Must not be called inside a pass. The views do not overlap.</summary>
    internal void Draw(
        SDL_GPUCommandBuffer* commands, OffscreenTarget target, BrightPicture picture, in BrightScene look,
        ReadOnlySpan<TexelRect> views)
    {
        var whole = new TexelRect(0, 0, target.Width, target.Height);
        if (look.BloomStrength > 0)
        {
            DrawTheBloom(commands, picture, whole, look, views);
        }

        if (_cap is not null)
        {
            var capping = target.BeginCapping(commands);
            SDL_BindGPUGraphicsPipeline(capping, _cap);
            ShowEvery(commands, capping, picture, whole, look, views);
            SDL_EndGPURenderPass(capping);
        }

        var pass = Begin(commands, target.Texture, SDL_GPULoadOp.SDL_GPU_LOADOP_DONT_CARE);
        BindTheScene(pass, target, picture);
        ShowEvery(commands, pass, picture, whole, look, views);
        SDL_EndGPURenderPass(pass);
    }

    private void BindTheScene(SDL_GPURenderPass* pass, OffscreenTarget target, BrightPicture picture)
    {
        if (_resolve is not null)
        {
            var samples = target.LightSamples;
            SDL_BindGPUGraphicsPipeline(pass, _resolve);
            SDL_BindGPUFragmentStorageTextures(pass, 0, &samples, 1);
            return;
        }

        SDL_BindGPUGraphicsPipeline(pass, _capped is null ? _show : _capped);
        var means = stackalloc SDL_GPUTextureSamplerBinding[]
        {
            new() { texture = picture.Scene, sampler = _nearest },
            new() { texture = _capped is null ? null : picture.Capped, sampler = _nearest },
        };
        SDL_BindGPUFragmentSamplers(pass, 1, means, _capped is null ? 1u : 2u);
    }

    private void ShowEvery(
        SDL_GPUCommandBuffer* commands, SDL_GPURenderPass* pass, BrightPicture picture, in TexelRect whole,
        in BrightScene look, ReadOnlySpan<TexelRect> views)
    {
        var covered = 0L;
        foreach (ref readonly var view in views)
        {
            covered += (long)view.Width * view.Height;
        }

        if (covered < (long)whole.Width * whole.Height)
        {
            ShowOne(commands, pass, picture, whole, look with { BloomStrength = 0 }, whole);
        }

        foreach (ref readonly var view in views)
        {
            ShowOne(commands, pass, picture, whole, look, view);
        }
    }

    private void DrawTheBloom(
        SDL_GPUCommandBuffer* commands, BrightPicture picture, in TexelRect whole, in BrightScene look,
        ReadOnlySpan<TexelRect> views)
    {
        var (first, end) = (int.MaxValue, 0);
        foreach (ref readonly var view in views)
        {
            var levels = BloomLevels.Of(look, view);
            first = Math.Min(first, levels.First);
            end = Math.Max(end, levels.End);
        }

        for (var level = first; level < end; level++)
        {
            var pass = Begin(commands, picture.Level(level), SDL_GPULoadOp.SDL_GPU_LOADOP_DONT_CARE);
            foreach (ref readonly var view in views)
            {
                var levels = BloomLevels.Of(look, view);
                if (level == levels.First && levels.Hold(view))
                {
                    PickOne(commands, pass, picture, whole, look, view, level);
                }
                else if (level > levels.First && level < levels.End)
                {
                    BlurOne(commands, pass, _shrink, picture, whole, view, level - 1, level, share: 1);
                }
            }

            SDL_EndGPURenderPass(pass);
        }

        for (var level = end - 2; level >= first; level--)
        {
            var pass = Begin(commands, picture.Level(level), SDL_GPULoadOp.SDL_GPU_LOADOP_LOAD);
            foreach (ref readonly var view in views)
            {
                var levels = BloomLevels.Of(look, view);
                if (level >= levels.First && level < levels.End - 1)
                {
                    BlurOne(commands, pass, _spread, picture, whole, view, level + 1, level, levels.CoarserShare(level));
                }
            }

            SDL_EndGPURenderPass(pass);
        }
    }

    private void PickOne(
        SDL_GPUCommandBuffer* commands, SDL_GPURenderPass* pass, BrightPicture picture, in TexelRect whole,
        in BrightScene look, in TexelRect view, int level)
    {
        var pick = new Pick(
            Area.Of(view, whole.Width, whole.Height), look.Exposure, look.BloomThreshold, BloomLevels.Shrink(level));
        SDL_BindGPUGraphicsPipeline(pass, _pick);
        SDL_PushGPUFragmentUniformData(commands, 0, (nint)(&pick), (uint)sizeof(Pick));
        Fill(pass, picture.Scene, _linear, BloomLevels.AreaOf(view, level));
    }

    private void BlurOne(
        SDL_GPUCommandBuffer* commands, SDL_GPURenderPass* pass, SDL_GPUGraphicsPipeline* pipeline,
        BrightPicture picture, in TexelRect whole, in TexelRect view, int from, int to, float share)
    {
        var source = BloomLevels.AreaOf(whole, from);
        var blur = new Blur(Area.Of(BloomLevels.AreaOf(view, from), source.Width, source.Height), share);
        SDL_BindGPUGraphicsPipeline(pass, pipeline);
        SDL_PushGPUFragmentUniformData(commands, 0, (nint)(&blur), (uint)sizeof(Blur));
        Fill(pass, picture.Level(from), _linear, BloomLevels.AreaOf(view, to));
    }

    private void ShowOne(
        SDL_GPUCommandBuffer* commands, SDL_GPURenderPass* pass, BrightPicture picture, in TexelRect whole,
        in BrightScene look, in TexelRect view)
    {
        var levels = BloomLevels.Of(look, view);
        var level = levels.First;
        var bloom = BloomLevels.AreaOf(whole, level);
        var show = new Show(
            Area.Of(BloomLevels.AreaOf(view, level), bloom.Width, bloom.Height),
            new Vector2(1f / whole.Width, 1f / whole.Height),
            look.Exposure,
            levels.Hold(view) ? look.BloomStrength : 0,
            1 << (int)_samples);
        SDL_PushGPUFragmentUniformData(commands, 0, (nint)(&show), (uint)sizeof(Show));
        Fill(pass, picture.Level(level), _linear, view);
    }

    private static void Fill(
        SDL_GPURenderPass* pass, SDL_GPUTexture* from, SDL_GPUSampler* sampler, in TexelRect area)
    {
        var source = new SDL_GPUTextureSamplerBinding { texture = from, sampler = sampler };
        SDL_BindGPUFragmentSamplers(pass, 0, &source, 1);
        var viewport = new SDL_GPUViewport
        {
            x = area.Left,
            y = area.Top,
            w = area.Width,
            h = area.Height,
            max_depth = 1,
        };
        SDL_SetGPUViewport(pass, &viewport);
        SDL_DrawGPUPrimitives(pass, Corners, 1, 0, 0);
    }

    private static SDL_GPUColorTargetDescription KeepingTheSmaller(SDL_GPUTextureFormat format) => new()
    {
        format = format,
        blend_state = new()
        {
            enable_blend = true,
            src_color_blendfactor = SDL_GPUBlendFactor.SDL_GPU_BLENDFACTOR_ONE,
            dst_color_blendfactor = SDL_GPUBlendFactor.SDL_GPU_BLENDFACTOR_ONE,
            color_blend_op = SDL_GPUBlendOp.SDL_GPU_BLENDOP_MIN,
            src_alpha_blendfactor = SDL_GPUBlendFactor.SDL_GPU_BLENDFACTOR_ONE,
            dst_alpha_blendfactor = SDL_GPUBlendFactor.SDL_GPU_BLENDFACTOR_ONE,
            alpha_blend_op = SDL_GPUBlendOp.SDL_GPU_BLENDOP_MIN,
        },
    };

    private static SDL_GPURenderPass* Begin(SDL_GPUCommandBuffer* commands, SDL_GPUTexture* onto, SDL_GPULoadOp load)
    {
        var target = new SDL_GPUColorTargetInfo
        {
            texture = onto,
            load_op = load,
            store_op = SDL_GPUStoreOp.SDL_GPU_STOREOP_STORE,
        };
        return SDL_BeginGPURenderPass(commands, &target, 1, null);
    }

    private SDL_GPUGraphicsPipeline* Create(string name, uint samplers, SDL_GPUColorTargetDescription target, uint storageTextures = 0,
        SDL_GPUSampleCount samples = default)
    {
        var vertex = GpuCommands.CreateShader(_app, "BrightArea.vert", SDL_GPUShaderStage.SDL_GPU_SHADERSTAGE_VERTEX, 0, 0);
        try
        {
            var fragment = GpuCommands.CreateShader(
                _app, name, SDL_GPUShaderStage.SDL_GPU_SHADERSTAGE_FRAGMENT, samplers, 1, storageTextures: storageTextures);
            var info = new SDL_GPUGraphicsPipelineCreateInfo
            {
                vertex_shader = vertex,
                fragment_shader = fragment,
                primitive_type = SDL_GPUPrimitiveType.SDL_GPU_PRIMITIVETYPE_TRIANGLESTRIP,
                multisample_state = new() { sample_count = samples },
                target_info = new() { color_target_descriptions = &target, num_color_targets = 1 },
            };
            var pipeline = SDL_CreateGPUGraphicsPipeline(_app.Device, &info);
            SDL_ReleaseGPUShader(_app.Device, fragment);
            return pipeline is not null ? pipeline : throw GpuCommands.Failure($"create the pipeline of {name}");
        }
        finally
        {
            SDL_ReleaseGPUShader(_app.Device, vertex);
        }
    }

    public void Dispose()
    {
        Release(ref _pick);
        Release(ref _shrink);
        Release(ref _spread);
        Release(ref _show);
        Release(ref _resolve);
        Release(ref _cap);
        Release(ref _capped);
    }

    private void Release(ref SDL_GPUGraphicsPipeline* pipeline)
    {
        if (pipeline is not null)
        {
            SDL_ReleaseGPUGraphicsPipeline(_app.Device, pipeline);
            pipeline = null;
        }
    }
}
