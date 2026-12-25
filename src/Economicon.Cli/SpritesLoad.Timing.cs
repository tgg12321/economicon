// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Platform;
using Economicon.Render;

namespace Economicon.Cli;

public sealed partial class SpritesLoad
{
    private FrameReport? _lastFrame;

    internal int PeakUnfinishedFrames { get; private set; }

    internal Action<long> FrameTick(TimeProvider time) => FramePass.Bind(RunTick, () => _lastFrame!, _renderer, time);

    /// <summary>Moves every sprite and submits one frame of them.</summary>
    /// <exception cref="PlatformException">SDL would not draw the frame.</exception>
    public void RunTick()
    {
        _renderer.BeginFrame(_target, ClearColour, clears: 1);
        _renderer.UseCamera(RenderPass.Scene, OrthographicCamera.OverPixels(_width, _height));
        _field.MoveAndDraw(_renderer);
        DrawTheArt();
        var report = _renderer.EndFrame();
        _lastFrame = report;
        PeakUnfinishedFrames = Math.Max(PeakUnfinishedFrames, report.UnfinishedFrames);
        NoteWhereTheFrameSatAroundTheLoad(report);
        FramesRun++;
        SpritesDrawn += report.SpritesDrawn;
    }
}
