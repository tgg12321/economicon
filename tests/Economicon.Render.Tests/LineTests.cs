// SPDX-License-Identifier: AGPL-3.0-only

using System.Numerics;
using Economicon.Core;
using Economicon.Platform;
using Microsoft.Extensions.Logging;
using NUnit.Framework;

namespace Economicon.Render.Tests;

// One App at a time in a process, so this fixture never runs beside another.
[NonParallelizable]
public class LineTests
{
    private const int TargetWidth = 64;
    private const int TargetHeight = 48;
    private const int SegmentsPerFrame = 256;

    private App _app;
    private JsonLinesLog _log;
    private Renderer _renderer;
    private OffscreenTarget _target;
    private byte[] _pixels;

    [OneTimeSetUp]
    public void CreateTheAppAndTheTarget()
    {
        try
        {
            _app = new App();
            _log = new JsonLinesLog(Stream.Null, world: 0, LogLevel.Information);
            _renderer = new Renderer(
                _app,
                new RendererSettings(
                    RendererSettings.DefaultFramesInFlight,
                    SpritesPerFrame: 16,
                    RendererSettings.DefaultUploadBytesPerFrame)
                {
                    LineSegmentsPerFrame = SegmentsPerFrame,
                },
                _log);
            _target = _renderer.CreateOffscreenTarget(TargetWidth, TargetHeight);
            _pixels = new byte[TargetWidth * TargetHeight * OffscreenTarget.BytesPerPixel];
            Uploads.Finish(_renderer, _target, _renderer.RectangleTexel);
        }
        catch
        {
            DisposeTheTargetAndTheApp();
            throw;
        }
    }

    [OneTimeTearDown]
    public void DisposeTheTargetAndTheApp()
    {
        try
        {
            try
            {
                _target?.Dispose();
            }
            finally
            {
                try
                {
                    _renderer?.Dispose();
                }
                finally
                {
                    _log?.Dispose();
                }
            }
        }
        finally
        {
            _app?.Dispose();
        }
    }

    private static Rgba Ink => new(255, 0, 0, 255);

    [Test]
    public void DrawLine_ThroughThreePoints_DrawsTwoSegmentsInOneDrawCall()
    {
        var report = Draw(frame =>
            frame.DrawLine(
                RenderPass.Ui,
                [new Vector2(8, 8), new Vector2(24, 8), new Vector2(24, 24)],
                width: 2,
                Ink));

        Assert.Multiple(() =>
        {
            Assert.That(report.LineSegmentsDrawn, Is.EqualTo(2), "line segments drawn");
            Assert.That(report.LineDrawCalls, Is.EqualTo(1), "line draw calls");
        });
    }

    private FrameReport Draw(Action<IRenderer> drawing)
    {
        _renderer.BeginFrame(_target, new Rgba(0, 0, 0, 255), clears: 1);
        _renderer.UseCamera(RenderPass.Ui, OrthographicCamera.OverPixels(TargetWidth, TargetHeight));
        drawing(_renderer);
        var report = _renderer.EndFrame();
        _target.ReadPixels(_pixels);
        return report;
    }
}
