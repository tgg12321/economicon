// SPDX-License-Identifier: AGPL-3.0-only

using SDL;

namespace Mercator.Render;

internal sealed unsafe partial class SpriteQueue
{
    private readonly ScenePipelines _scene;
    private ScenePipelines? _brightScene;
    private BrightShowing? _showing;
    private ScenePipelines _drawnThrough;

    /// <summary>Makes what bright scenes are drawn with the first time one is asked for, and nothing after.</summary>
    internal void PrepareForBrightScenes(in SceneColour formats)
    {
        _brightScene ??= new ScenePipelines(_app, formats.Scene, _depthFormat);
        _showing ??= new BrightShowing(_app, formats.Bloom, _nearest, _linear);
    }

    internal void ShowTheBrightScene(
        SDL_GPUCommandBuffer* commands, OffscreenTarget target, in BrightScene look, ReadOnlySpan<TexelRect> views) =>
        _showing!.Draw(commands, target, target.BrightPicture!, look, views);
}
