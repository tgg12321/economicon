// SPDX-License-Identifier: AGPL-3.0-only

namespace Mercator.Render;

public sealed unsafe partial class Renderer
{
    /// <summary>The most views one frame's Scene pass is split into.</summary>
    public const int MostViews = 16;

    private readonly FrameView[] _sceneViews = [.. Enumerable.Range(0, MostViews).Select(_ => new FrameView())];
    private int _view;
    private bool _isSplit;

    /// <inheritdoc/>
    public void BeginView(in TexelRect view)
    {
        var target = ThrowIfNoFrameIsRunning();
        if (!_isSplit && (_cameras.Has(RenderPass.Scene) || _lights.Has(RenderPass.Scene)))
        {
            throw new InvalidOperationException("Begin the first view before giving Scene its camera or its light.");
        }

        var next = _isSplit ? _view + 1 : 0;
        if (next == MostViews)
        {
            throw new InvalidOperationException($"A frame has at most {MostViews} views.");
        }

        ThrowIfOutside(target, view, next);
        for (var other = 0; other < next; other++)
        {
            if (Overlap(view, _sceneViews[other].Where))
            {
                throw new ArgumentException($"This view overlaps view {other} of the same frame.", nameof(view));
            }
        }

        if (_isSplit)
        {
            FinishTheView();
            _cameras.Forget(RenderPass.Scene);
            _lights.Forget(RenderPass.Scene);
            _sprites.BeginTheNextView();
        }

        _isSplit = true;
        _view = next;
        _sceneViews[next].Where = view;
    }

    private void StartWithOneView(OffscreenTarget target)
    {
        _isSplit = false;
        _view = 0;
        _sceneViews[0].Where = new TexelRect(0, 0, target.Width, target.Height);
    }

    private TexelRect AreaOf(RenderPass pass, OffscreenTarget target) => pass == RenderPass.Scene
        ? _sceneViews[_view].Where
        : new TexelRect(0, 0, target.Width, target.Height);

    private void FinishTheView()
    {
        var view = _sceneViews[_view];
        view.Eye = _cameras.Has(RenderPass.Scene) ? _cameras.Eye : default;
        view.FlatToClip = _cameras.FlatToClip(RenderPass.Scene);
        view.Light = _lights.Of(RenderPass.Scene);
        view.LightConstants = _lights.ConstantsOf(RenderPass.Scene);
        view.Shader = _sprites.ViewDrawsShaders ? _cameras.ShaderView(view.LightConstants, view.Where) : default;
    }

    private ReadOnlySpan<FrameView> FinishedViews()
    {
        FinishTheView();
        var views = _sceneViews.AsSpan(0, _view + 1);
        foreach (var view in views)
        {
            view.Shader = view.Shader with { EyeTime = view.Shader.EyeTime with { W = _seconds } };
        }

        BloomInTheFramesOwnViews(views);
        _report.Views(views, _sprites);
        return views;
    }
}
