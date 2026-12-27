// SPDX-License-Identifier: AGPL-3.0-only

using System.Numerics;
using System.Text.Json;
using Economicon.Core;
using Economicon.Render;
using Microsoft.Extensions.Logging;
using NUnit.Framework;

namespace Economicon.Host.Tests;

/// <summary>
/// What the engine has built by the time a host can show its first picture. A renderer's own one-off work -
/// the pictures every frame draws from, the pipelines and the buffers - is built before any frame is begun,
/// so the first picture a window shows is a whole one and not one with its filled shapes missing
/// (work/even-frames/goal.md, <i>Opening a window does not stutter from the engine's work</i>).
/// </summary>
public partial class GameHostTests
{
    [Test]
    public void NextFrame_TheFirstOfAHost_PutsTheRectangleItsViewDrewInThePicture()
    {
        // A filled rectangle is drawn from the one texel the renderer owns, and a sprite whose texture has
        // not reached the GPU is skipped. Carried over the frames after the renderer was made, as every
        // other texture is, that texel is not there for the first picture: the first thing a player sees is
        // a window with none of its filled shapes in it, and three places in this repo used to run frames of
        // their own to get past it before they drew anything.
        using var log = new JsonLinesLog(Stream.Null, 0, LogLevel.Information);
        using var host = new GameHost(
            log, new RendererSettings(2, 1, RendererSettings.DefaultUploadBytesPerFrame), 8, 8);
        host.OpenView(Panel, frame =>
        {
            var (width, height) = frame.SizeInPixels;
            frame.Renderer.UseCamera(RenderPass.Ui, OrthographicCamera.OverPixels(width, height));
            frame.Renderer.DrawRectangle(RenderPass.Ui, Vector2.Zero, new Vector2(width, height), Red);
        });

        var first = host.NextFrame(Window);
        host.WaitForFrame();

        var pixels = new byte[8 * 8 * OffscreenTarget.BytesPerPixel];
        host.ReadPixels(pixels);
        Assert.Multiple(() =>
        {
            Assert.That(first.SubmittedFrame, Is.EqualTo(1), "the first picture of the run");
            Assert.That(first.SpritesSkipped, Is.Zero, "nothing it drew was waiting for the GPU");
            Assert.That(first.SpritesDrawn, Is.EqualTo(1));
            Assert.That(pixels[0], Is.EqualTo(Red.Red), "and the rectangle really reached the picture");
        });
    }

    [Test]
    public void FirstPicture_OfARunThatDrewOne_SaysNothingWasStillReachingTheGpuWhenItWasShown()
    {
        // An agent with no window to look at reads, at any point of a run, how the window's first picture
        // came out: what frame it was, how many sprites it drew of the ones it was given, how many it had to
        // skip and what was still on its way to the GPU (.claude/rules/visibility.md;
        // work/even-frames/plan.json, T6). What it drew is beside what it skipped because a skipped count on
        // its own does not say how much of the picture that was (T9).
        using var log = new JsonLinesLog(Stream.Null, 0, LogLevel.Information);
        using var host = new GameHost(
            log, new RendererSettings(2, 1, RendererSettings.DefaultUploadBytesPerFrame), 8, 8);
        host.OpenView(Panel, frame =>
        {
            var (width, height) = frame.SizeInPixels;
            frame.Renderer.UseCamera(RenderPass.Ui, OrthographicCamera.OverPixels(width, height));
            frame.Renderer.DrawRectangle(RenderPass.Ui, Vector2.Zero, new Vector2(width, height), Red);
        });

        host.NextFrame(Window);
        host.NextFrame(Window);

        using var document = JsonDocument.Parse(host.Report.ToJson());
        var first = document.RootElement.GetProperty("firstPicture");
        Assert.Multiple(() =>
        {
            Assert.That(host.Report.FirstPicture?.Frame, Is.EqualTo(1), "and it is still the first one");
            Assert.That(first.GetProperty("frame").GetInt64(), Is.EqualTo(1));
            Assert.That(
                first.GetProperty("spritesDrawn").GetInt32(),
                Is.EqualTo(1),
                "the one filled rectangle the view drew, from the texel the renderer already holds");
            Assert.That(first.GetProperty("spritesSkipped").GetInt32(), Is.Zero);
            Assert.That(first.GetProperty("texturesStillToReachTheGpu").GetInt32(), Is.Zero);
            Assert.That(first.GetProperty("meshesStillToReachTheGpu").GetInt32(), Is.Zero);
        });
    }
}
