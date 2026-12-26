// SPDX-License-Identifier: AGPL-3.0-only

using System.Numerics;
using Economicon.Core;
using Economicon.Platform;
using Microsoft.Extensions.Logging;
using NUnit.Framework;

namespace Economicon.Render.Tests;

// One App at a time in a process, so this fixture never runs beside another.
[NonParallelizable]
public class ClipTests
{
    private const int TargetWidth = 64;
    private const int TargetHeight = 32;

    // The grid of the many-clip frame the clip mechanisms were compared on (progress.md, T7): every cell is
    // clipped to itself, so the frame holds as many clips as cells and two sprites under each of them.
    private const int CellsAcross = 8;
    private const int CellsDown = 8;
    private const int CellWidth = TargetWidth / CellsAcross;
    private const int CellHeight = TargetHeight / CellsDown;
    private const int Cells = CellsAcross * CellsDown;

    private App _app;
    private JsonLinesLog _log;
    private Renderer _renderer;
    private OffscreenTarget _target;
    private Texture _halves;
    private byte[] _pixels;

    [OneTimeSetUp]
    public void CreateTheAppTheTargetAndTheTexture()
    {
        try
        {
            _app = new App();
            _log = new JsonLinesLog(Stream.Null, world: 0, LogLevel.Information);
            _renderer = new Renderer(
                _app,
                new RendererSettings(
                    RendererSettings.DefaultFramesInFlight,
                    SpritesPerFrame: Cells * 2,
                    RendererSettings.DefaultUploadBytesPerFrame),
                _log);
            _target = _renderer.CreateOffscreenTarget(TargetWidth, TargetHeight);

            // Two texels side by side, red then green: a sprite stretched over both shows which texels a cut
            // kept, so the texture coordinates are tested and not only the rectangle.
            _halves = _renderer.CreateTexture(2, 1, new byte[] { 255, 0, 0, 255, 0, 255, 0, 255 });
            _pixels = new byte[TargetWidth * TargetHeight * OffscreenTarget.BytesPerPixel];

            // The frames that carry the test's texture to the GPU, so nothing below is skipped for being
            // unready. The renderer's own texel is on the GPU from the moment the renderer exists.
            Uploads.Finish(_renderer, _target, _halves);
        }
        catch
        {
            DisposeTheTextureTheTargetAndTheApp();
            throw;
        }
    }

    [OneTimeTearDown]
    public void DisposeTheTextureTheTargetAndTheApp()
    {
        try
        {
            try
            {
                _halves?.Dispose();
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

    private static Rgba Background => new(0, 0, 0, 255);

    private static Rgba Fill => new(255, 0, 0, 255);

    // A rectangle is given in the pass's world units, which the interface camera makes the target's pixels.
    [Test]
    public void DrawRectangle_FillsExactlyThatBlockOfPixels()
    {
        Draw(frame =>
            frame.DrawRectangle(RenderPass.Ui, new Vector2(10, 5), new Vector2(8, 4), Fill));

        AssertOnlyThisBlockIsFilled(new PixelBlock(10, 5, 8, 4));
    }

    // The clip cuts the rectangle itself, not whole sprites: the part inside stays and the part outside goes.
    [Test]
    public void ClipTo_ARectangleCrossingItsEdge_DrawsOnlyThePartInside()
    {
        Draw(frame =>
        {
            frame.ClipTo(RenderPass.Ui, new ClipRect(new Vector2(10, 5), new Vector2(4, 4)));
            frame.DrawRectangle(RenderPass.Ui, new Vector2(8, 3), new Vector2(8, 8), Fill);
        });

        AssertOnlyThisBlockIsFilled(new PixelBlock(10, 5, 4, 4));
    }

    [Test]
    public void ClipTo_ARectangleWhollyOutsideIt_DrawsNothing()
    {
        var report = Draw(frame =>
        {
            frame.ClipTo(RenderPass.Ui, new ClipRect(new Vector2(10, 5), new Vector2(4, 4)));
            frame.DrawRectangle(RenderPass.Ui, new Vector2(40, 20), new Vector2(8, 8), Fill);
        });

        Assert.That(report.SpritesDrawn, Is.Zero);
        Assert.That(Pixels.CountOtherThan(_pixels, 0, 0, 0, 255), Is.Zero);
    }

    // A cut sprite shows the texels under the part that was kept, so its texture coordinates were cut with it.
    [Test]
    public void ClipTo_ASpriteCrossingItsEdge_ShowsOnlyTheTexelsInside()
    {
        Draw(frame =>
        {
            frame.ClipTo(RenderPass.Ui, new ClipRect(new Vector2(10, 5), new Vector2(1, 4)));
            frame.DrawSprite(
                RenderPass.Ui,
                _halves,
                new Material(TextureFilter.Nearest),
                new Sprite(new Vector2(10, 5), new Vector2(2, 4), new TexelRect(0, 0, 2, 1), new Rgba(255, 255, 255, 255)));
        });

        AssertOnlyThisBlockIsFilled(new PixelBlock(10, 5, 1, 4));
    }

    // A clip belongs to the pass it was given to: the pass drawn after it starts the frame unclipped.
    [Test]
    public void ClipTo_InOnePass_LeavesTheNextPassUnclipped()
    {
        Draw(frame =>
        {
            frame.ClipTo(RenderPass.Overlays, new ClipRect(new Vector2(10, 5), new Vector2(4, 4)));
            frame.DrawRectangle(RenderPass.Ui, new Vector2(10, 5), new Vector2(8, 4), Fill);
        });

        AssertOnlyThisBlockIsFilled(new PixelBlock(10, 5, 8, 4));
    }

    // A clip belongs to the frame it was given in, so the next frame draws the same call whole.
    [Test]
    public void ClipTo_InOneFrame_LeavesTheNextFrameUnclipped()
    {
        Draw(frame =>
        {
            frame.ClipTo(RenderPass.Ui, new ClipRect(new Vector2(10, 5), new Vector2(4, 4)));
            frame.DrawRectangle(RenderPass.Ui, new Vector2(10, 5), new Vector2(8, 4), Fill);
        });

        Draw(frame =>
            frame.DrawRectangle(RenderPass.Ui, new Vector2(10, 5), new Vector2(8, 4), Fill));

        AssertOnlyThisBlockIsFilled(new PixelBlock(10, 5, 8, 4));
    }

    // A clip is not part of what a sprite is batched by, so a frame of many small clips costs one batch and one
    // draw call for each texture it draws from, however many clips it holds (progress.md, T7).
    [Test]
    public void ClipTo_OnceForEveryCellOfAGrid_IsOneBatchPerTexture()
    {
        var report = Draw(DrawEveryCellClipped);

        Assert.Multiple(() =>
        {
            Assert.That(report.SpritesDrawn, Is.EqualTo(Cells * 2), "sprites drawn");
            Assert.That(report.Batches, Is.EqualTo(2), "batches");
            Assert.That(report.DrawCalls, Is.EqualTo(2), "draw calls");
        });
    }

    // The many-clip frame: every cell filled under its own clip, then every cell drawn over from a texture
    // under its own clip again, which is the order a draw list writes (every quad, then every glyph run).
    private void DrawEveryCellClipped(IRenderer frame)
    {
        for (var cell = 0; cell < Cells; cell++)
        {
            frame.ClipTo(RenderPass.Ui, ClipOf(cell));
            frame.DrawRectangle(RenderPass.Ui, PositionOf(cell), new Vector2(CellWidth, CellHeight), Fill);
        }

        for (var cell = 0; cell < Cells; cell++)
        {
            frame.ClipTo(RenderPass.Ui, ClipOf(cell));
            frame.DrawSprite(
                RenderPass.Ui,
                _halves,
                new Material(TextureFilter.Nearest),
                new Sprite(
                    PositionOf(cell),
                    new Vector2(CellWidth, CellHeight),
                    new TexelRect(0, 0, 2, 1),
                    new Rgba(255, 255, 255, 255)));
        }
    }

    private static Vector2 PositionOf(int cell) =>
        new((cell % CellsAcross) * CellWidth, (cell / CellsAcross) * CellHeight);

    private static ClipRect ClipOf(int cell) => new(PositionOf(cell), new Vector2(CellWidth, CellHeight));

    // One frame with a camera on every pass that draws, answering what the interface pass reported.
    private PassReport Draw(Action<IRenderer> draw)
    {
        _renderer.BeginFrame(_target, Background, clears: 1);
        foreach (var pass in new[] { RenderPass.Scene, RenderPass.Overlays, RenderPass.Ui })
        {
            _renderer.UseCamera(pass, OrthographicCamera.OverPixels(TargetWidth, TargetHeight));
        }

        draw(_renderer);
        var frame = _renderer.EndFrame();
        var report = frame.Passes[(int)RenderPass.Ui];
        _renderer.WaitForSubmittedFrames();
        _target.ReadPixels(_pixels);
        return report;
    }

    private void AssertOnlyThisBlockIsFilled(PixelBlock block)
    {
        Assert.Multiple(() =>
        {
            Assert.That(
                Pixels.CountOtherThan(_pixels, TargetWidth, block, Fill.Red, Fill.Green, Fill.Blue, Fill.Alpha),
                Is.Zero,
                "pixels inside the block that are not the fill");
            Assert.That(
                Pixels.CountOtherThan(_pixels, 0, 0, 0, 255) - (block.Width * block.Height),
                Is.Zero,
                "pixels outside the block that are not the background");
        });
    }
}
