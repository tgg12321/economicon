// SPDX-License-Identifier: AGPL-3.0-only

using SDL;
using static SDL.SDL3;

namespace Mercator.Render;

public sealed unsafe partial class Renderer
{
    internal delegate bool Supported(SDL_GPUTextureFormat format, SDL_GPUSampleCount count);

    internal SDL_GPUSampleCount SceneSamples { get; private set; }

    /// <inheritdoc/>
    public int SamplesPerPixel => 1 << (int)SceneSamples;

    /// <inheritdoc/>
    public void SetSamplesPerPixel(int samples)
    {
        ObjectDisposedException.ThrowIf(UploadsStopped, this);
        if (InFrame)
        {
            throw new InvalidOperationException("Change scene samples between frames.");
        }

        var count = ChooseSamples(samples);
        if (count == SceneSamples)
        {
            return;
        }

        var shaders = _report.Shaders;
        try
        {
            foreach (var shader in shaders)
            {
                shader.PreparePipelines(this, _app, count);
            }

            _sprites.ChangeSamples(count);
            foreach (var shader in shaders)
            {
                shader.ApplyPipelines();
            }

            SceneSamples = count;
        }
        catch
        {
            foreach (var shader in shaders)
            {
                shader.DiscardPending();
            }

            throw;
        }
    }

    private SDL_GPUSampleCount ChooseSamples(int samples) =>
        ChooseSamples(samples, SceneDepthFormat, _brightColour, Supports);

    private bool Supports(SDL_GPUTextureFormat format, SDL_GPUSampleCount count) =>
        SDL_GPUTextureSupportsSampleCount(_app.Device, format, count);

    internal static SDL_GPUSampleCount ChooseSamples(
        int samples, SDL_GPUTextureFormat depth, SDL_GPUTextureFormat? bright, Supported supports)
    {
        var count = samples switch
        {
            1 => SDL_GPUSampleCount.SDL_GPU_SAMPLECOUNT_1,
            2 => SDL_GPUSampleCount.SDL_GPU_SAMPLECOUNT_2,
            4 => SDL_GPUSampleCount.SDL_GPU_SAMPLECOUNT_4,
            8 => SDL_GPUSampleCount.SDL_GPU_SAMPLECOUNT_8,
            _ => throw new ArgumentOutOfRangeException(nameof(samples), samples, "Choose 1, 2, 4 or 8 samples per pixel."),
        };
        while (count > SDL_GPUSampleCount.SDL_GPU_SAMPLECOUNT_1
            && (!supports(OffscreenTarget.Format, count) || !supports(depth, count)
                || (bright.HasValue && !supports(bright.Value, count))))
        {
            count--;
        }

        return count;
    }
}
