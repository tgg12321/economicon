// SPDX-License-Identifier: AGPL-3.0-only

using Mercator.Core;
using Microsoft.Extensions.Logging;
using SDL;

namespace Mercator.Render;

public sealed unsafe partial class Renderer
{
    private readonly SDL_GPUTextureFormat? _brightColour;
    private BrightScene? _brightScene;
    private TexelRect[] _bloomViews = new TexelRect[MostViews];
    private int _bloomViewCount;
    private Rgba _clearColour;
    private bool _saidThereIsNoBrightScene;

    /// <inheritdoc/>
    public void UseBrightScene(in BrightScene scene, ReadOnlySpan<TexelRect> views = default)
    {
        var target = ThrowIfNoFrameIsRunning();
        if (_brightScene is not null)
        {
            throw new InvalidOperationException("This frame was already given its bright scene: a frame has one.");
        }

        if (scene.Fault is var (field, message))
        {
            throw new ArgumentOutOfRangeException(nameof(scene), scene, $"{field}: {message}");
        }

        CheckTheViews(views, target);
        if (_brightColour is not { } format)
        {
            if (!_saidThereIsNoBrightScene)
            {
                NoBrightScene(_logger, SceneColour.SceneName);
                _saidThereIsNoBrightScene = true;
            }

            return;
        }

        _sprites.PrepareForBrightScenes(format);
        KeepTheViews(views);
        _brightScene = scene;
    }

    private void KeepTheViews(ReadOnlySpan<TexelRect> views)
    {
        if (_bloomViews.Length < views.Length)
        {
            _bloomViews = new TexelRect[views.Length];
        }

        views.CopyTo(_bloomViews);
        _bloomViewCount = views.Length;
    }

    private void BloomInTheFramesOwnViews(ReadOnlySpan<FrameView> views)
    {
        if (_bloomViewCount != 0)
        {
            return;
        }

        foreach (var view in views)
        {
            _bloomViews[_bloomViewCount++] = view.Where;
        }
    }

    private static void CheckTheViews(ReadOnlySpan<TexelRect> views, OffscreenTarget target)
    {
        for (var at = 0; at < views.Length; at++)
        {
            var view = views[at];
            ThrowIfOutside(target, view, at);
            for (var other = 0; other < at; other++)
            {
                if (Overlap(view, views[other]))
                {
                    throw new ArgumentException($"Views {other} and {at} of a bright scene overlap.", nameof(views));
                }
            }
        }
    }

    private static void ThrowIfOutside(OffscreenTarget target, in TexelRect view, int at)
    {
        if (view.Left < 0 || view.Top < 0 || view.Width < 1 || view.Height < 1
            || view.Width > target.Width - view.Left || view.Height > target.Height - view.Top)
        {
            throw new ArgumentOutOfRangeException(
                nameof(view), view, $"View {at} is not inside the {target.Width} by {target.Height} picture.");
        }
    }

    private static bool Overlap(in TexelRect one, in TexelRect other) =>
        one.Left < other.Left + other.Width && other.Left < one.Left + one.Width
        && one.Top < other.Top + other.Height && other.Top < one.Top + one.Height;

    private SDL_GPURenderPass* BeginTheScene(SDL_GPUCommandBuffer* commands, OffscreenTarget target)
    {
        if (_brightScene is not null)
        {
            return target.BeginBrightScene(commands, _brightColour!.Value, _clearColour, SceneSamples, _sprites.ReadsSamples);
        }

        return target.BeginScene(commands, SceneSamples, _clearColour);
    }

    private bool IsBright(RenderPass pass) => pass == RenderPass.Scene && _brightScene is not null;

    private void EndThePass(
        SDL_GPURenderPass* recording, SDL_GPUCommandBuffer* commands, OffscreenTarget target, RenderPass pass)
    {
        SDL3.SDL_EndGPURenderPass(recording);
        if (IsBright(pass) && _brightScene is { } look)
        {
            _sprites.ShowTheBrightScene(commands, target, look, _bloomViews.AsSpan(0, _bloomViewCount));
        }
    }

    [LogMessage(
        LogLevel.Warning,
        "This GPU device cannot draw into a {Format} picture, so bright scenes are drawn as ordinary ones: nothing is brighter than white, and there is no bloom, exposure or tone curve")]
    private static partial void NoBrightScene(JsonLinesLogger logger, string format);
}
