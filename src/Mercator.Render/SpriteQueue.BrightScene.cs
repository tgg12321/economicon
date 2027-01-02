// SPDX-License-Identifier: AGPL-3.0-only

using SDL;

namespace Mercator.Render;

internal sealed unsafe partial class SpriteQueue
{
    private ScenePipelines _scene;
    private ScenePipelines? _brightScene;
    private BrightShowing? _showing;
    private ScenePipelines _drawnThrough;
    private readonly bool _mayReadSamples;

    /// <summary>Makes what bright scenes are drawn with the first time one is asked for, and nothing after.</summary>
    internal void PrepareForBrightScenes(SDL_GPUTextureFormat format)
    {
        _brightScene ??= new ScenePipelines(_app, format, _depthFormat, _scene.Samples);
        _showing ??= new BrightShowing(_app, format, _nearest, _linear, _scene.Samples, _mayReadSamples);
    }

    internal void ChangeSamples(SDL_GPUSampleCount samples)
    {
        var scene = new ScenePipelines(_app, OffscreenTarget.Format, _depthFormat, samples);
        _scene.Dispose();
        _scene = _drawnThrough = scene;
        _brightScene?.Dispose();
        _brightScene = null;
        _showing?.Dispose();
        _showing = null;
    }

    internal bool ReadsSamples => _showing!.ReadsSamples;

    internal void ShowTheBrightScene(
        SDL_GPUCommandBuffer* commands, OffscreenTarget target, in BrightScene look, ReadOnlySpan<TexelRect> views) =>
        _showing!.Draw(commands, target, target.BrightPicture!, look, views);
}
