// SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics;
using Economicon.Core;
using Economicon.Platform;
using Economicon.Testing;
using Microsoft.Extensions.Logging;
using NUnit.Framework;

namespace Economicon.Render.Tests;

// One App at a time in a process, and allocation is measured here: never beside another fixture.
[NonParallelizable]
public class TexturedQuadTests
{
    // The quad fills the middle of its target, a quarter in from each edge. In a 64 by 32 target that is
    // pixels 16 to 48 across and 8 to 24 down, so each texel of a 4 by 2 texture covers a block of 8 by 8
    // pixels and no pixel's centre lies on an edge of the quad or of a texel: every pixel has one right colour
    // on any GPU.
    private const int TargetWidth = 64;
    private const int TargetHeight = 32;
    private const int QuadLeft = 16;
    private const int QuadTop = 8;
    private const int TextureWidth = 4;
    private const int TextureHeight = 2;
    private const int TexelSize = 8;

    private App _app;
    private JsonLinesLog _log;
    private Renderer _renderer;
    private OffscreenTarget _target;
    private TexturedQuad _quad;
    private byte[] _pixels;

    [OneTimeSetUp]
    public void CreateTheAppTheTargetAndTheQuad()
    {
        _app = new App();
        _log = new JsonLinesLog(Stream.Null, world: 0, LogLevel.Information);
        _renderer = new Renderer(_app, new RendererSettings(RendererSettings.DefaultFramesInFlight), _log);
        _target = _renderer.CreateOffscreenTarget(TargetWidth, TargetHeight);
        _quad = new TexturedQuad(_app, TextureWidth, TextureHeight, Checkerboard());
        _pixels = new byte[TargetWidth * TargetHeight * OffscreenTarget.BytesPerPixel];
    }

    [OneTimeTearDown]
    public void DisposeTheQuadTheTargetAndTheApp()
    {
        _quad.Dispose();
        _target.Dispose();
        _log.Dispose();
        _app.Dispose();
    }

    // Every texel in turn: a texture drawn mirrored, turned or with its rows out of step cannot pass.
    [Test]
    public void DrawQuad_UnderEachTexel_GivesThatTexelsColourInEveryPixel(
        [Range(0, TextureWidth - 1)] int texelX,
        [Range(0, TextureHeight - 1)] int texelY)
    {
        TestContext.Out.WriteLine($"GPU backend: {_app.GpuBackend}, device: {_app.GpuDevice}");

        DrawQuadOverAClearedTarget(blue: 128);

        var block = new PixelBlock(QuadLeft + (texelX * TexelSize), QuadTop + (texelY * TexelSize), TexelSize, TexelSize);
        Assert.That(
            Pixels.CountOtherThan(_pixels, TargetWidth, block, TexelRed(texelX), TexelGreen(texelY), TexelBlue(texelX, texelY), 255),
            Is.Zero);
    }

    // The four bands around the quad, which together are every pixel outside it.
    [TestCase(0, 0, 64, 8, TestName = "{m}(above)")]
    [TestCase(0, 24, 64, 8, TestName = "{m}(below)")]
    [TestCase(0, 8, 16, 16, TestName = "{m}(left)")]
    [TestCase(48, 8, 16, 16, TestName = "{m}(right)")]
    public void DrawQuad_OutsideTheQuad_GivesTheClearColourInEveryPixel(int left, int top, int width, int height)
    {
        // Another colour first: a frame that did not clear cannot pass.
        _renderer.BeginFrame(_target, new Rgba(200, 100, 50, 25), clears: 1);
        _renderer.EndFrame();

        DrawQuadOverAClearedTarget(blue: 128);

        Assert.That(
            Pixels.CountOtherThan(_pixels, TargetWidth, new PixelBlock(left, top, width, height), 32, 64, 128, 255),
            Is.Zero);
    }

    [Test]
    public void DrawQuad_FrameAfterFrame_AllocatesNothing()
    {
        // As few frames as the clear's loop (OffscreenTargetTests), for the same reason.
        const int WarmUpFrames = 4;
        const int MeasuredFrames = 16;

        // The frame's number is the clear colour's blue, so every frame's pixels differ from the frame before.
        var allocated = Allocation.Measure(
            WarmUpFrames,
            MeasuredFrames,
            frame => DrawQuadOverAClearedTarget((byte)frame));

        Assert.That(allocated, Is.Zero);

        // The last frame's pixels, outside the quad and under its first texel: the measured loop really drew.
        Assert.That(
            Pixels.CountOtherThan(
                _pixels, TargetWidth, new PixelBlock(0, 0, TargetWidth, QuadTop), 32, 64, WarmUpFrames + MeasuredFrames - 1, 255),
            Is.Zero);
        Assert.That(
            Pixels.CountOtherThan(
                _pixels, TargetWidth, new PixelBlock(QuadLeft, QuadTop, TexelSize, TexelSize), TexelRed(0), TexelGreen(0), TexelBlue(0, 0), 255),
            Is.Zero);
    }

    [Test]
    public void DrawQuad_InAFrame_StampsItsStartThenItsSubmitThenTheGpuFinishing()
    {
        var before = Stopwatch.GetTimestamp();
        var frame = DrawQuadOverAClearedTarget(blue: 128);
        var after = Stopwatch.GetTimestamp();

        Assert.That(new[] { before, frame.Started, frame.Submitted, frame.Finished, after }, Is.Ordered);
    }

    [Test]
    public void DrawQuad_WithADisposedQuad_ThrowsObjectDisposed()
    {
        var quad = new TexturedQuad(_app, TextureWidth, TextureHeight, Checkerboard());
        quad.Dispose();
        _renderer.BeginFrame(_target, new Rgba(32, 64, 128, 255), clears: 1);

        try
        {
            Assert.That(() => _renderer.DrawQuad(quad), Throws.InstanceOf<ObjectDisposedException>());
        }
        finally
        {
            _renderer.EndFrame();
        }
    }

    [Test]
    public void Create_WithPixelsThatAreNotTheTexturesSize_ThrowsNamingTheSizeItNeeds()
    {
        var tooFew = new byte[(TextureWidth * TextureHeight * OffscreenTarget.BytesPerPixel) - 1];

        Assert.That(
            () => new TexturedQuad(_app, TextureWidth, TextureHeight, tooFew),
            Throws.ArgumentException.With.Message.Contains("32 bytes"));
    }

    [TestCase(0, 2)]
    [TestCase(4, 0)]
    public void Create_WithATextureSizeOfZero_ThrowsArgumentOutOfRange(int textureWidth, int textureHeight)
    {
        Assert.That(
            () => new TexturedQuad(_app, textureWidth, textureHeight, Checkerboard()),
            Throws.InstanceOf<ArgumentOutOfRangeException>());
    }

    // One frame: the target cleared, the quad drawn over it, then the pixels read back. The clear colour's
    // blue is the caller's, so frame after frame the pixels differ.
    private FrameStamps DrawQuadOverAClearedTarget(byte blue)
    {
        _renderer.BeginFrame(_target, new Rgba(32, 64, blue, 255), clears: 1);
        _renderer.DrawQuad(_quad);
        var stamps = _renderer.EndFrame();
        _target.ReadPixels(_pixels);
        return stamps;
    }

    // Generated test art: a checkerboard in blue, with each texel's column in its red and its row in its
    // green, so every texel has a colour of its own.
    private static byte[] Checkerboard()
    {
        var texels = new byte[TextureWidth * TextureHeight * OffscreenTarget.BytesPerPixel];
        for (var y = 0; y < TextureHeight; y++)
        {
            for (var x = 0; x < TextureWidth; x++)
            {
                var texel = texels.AsSpan(((y * TextureWidth) + x) * OffscreenTarget.BytesPerPixel);
                texel[0] = TexelRed(x);
                texel[1] = TexelGreen(y);
                texel[2] = TexelBlue(x, y);
                texel[3] = 255;
            }
        }

        return texels;
    }

    private static byte TexelRed(int x) => (byte)(40 + (x * 50));

    private static byte TexelGreen(int y) => (byte)(40 + (y * 100));

    private static byte TexelBlue(int x, int y) => (x + y) % 2 == 0 ? byte.MaxValue : byte.MinValue;
}
