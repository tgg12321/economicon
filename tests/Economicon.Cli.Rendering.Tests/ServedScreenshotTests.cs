// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Numerics;
using System.Text.Json;
using Economicon.Cli.Tests;
using Economicon.Core;
using Economicon.Core.Tests;
using Economicon.Render;
using NUnit.Framework;
using TestMod;

namespace Economicon.Cli.Rendering.Tests;

/// <summary>
/// A picture of a presentation view out of <c>econ serve</c>: a caller hands its views in beside the world's
/// modules, and a client asks for one of them by ID at the size it wants. The serve has no window and draws
/// no frames of its own, so the only frame drawn is the one the request asks for.
/// </summary>
// One GPU device to a process (Economicon.Platform, App), and every fixture here builds its own.
[NonParallelizable]
public class ServedScreenshotTests
{
    private const int Ok = 0;
    private const string OneThread = "1";

    // Not square, so a picture laid out for the host's own size or for the other side cannot pass for this one.
    private const int PictureWidth = 6;
    private const int PictureHeight = 5;

    // The stand-in mod's world, so the serve holds a world a mod built through the public module API; the
    // view below draws none of it, because what is under test here is the picture, not what is in it.
    private const string FloorWorld = """
        {
          "formatVersion": 2,
          "name": "test:workshop-floor",
          "modules": [{ "id": "testmod:workshop-floor", "version": "1.0.0" }],
          "seed": 7,
          "ticks": 3
        }
        """;

    private static readonly NamespacedId Panel = new("test:panel");
    private static readonly Rgba Red = new(255, 0, 0, 255);
    private static readonly DateTimeOffset Now = new(2026, 12, 22, 12, 0, 0, TimeSpan.Zero);

    private RunsFolder _runs = null!;

    [SetUp]
    public void MakeTheRunsFolder() => _runs = RunsFolder.Create();

    [TearDown]
    public void RemoveTheRunsFolder() => _runs.Dispose();

    // A served world draws nothing by itself, so without this a client could only look at a grid store's
    // cells, never at what a game actually shows. The picture must be of the view asked for, at the size
    // asked for, drawn for that size, and the answer must name a file that is already complete on disk.
    [Test]
    public void Screenshot_OfARegisteredView_WritesThatViewsPictureIntoTheRunFolder_AtTheSizeAsked()
    {
        using var scenarios = ScenarioFolder.Create();
        using var serving = StartServing(scenarios.Write(FloorWorld), APanelPaintedRed());

        var answered = TheAnswerTo(
            "call", "world:screenshot", "--view", Panel.ToString(), "--width", Pixels(PictureWidth),
            "--height", Pixels(PictureHeight), "--runs", _runs.Path);

        using var parsed = JsonDocument.Parse(answered);
        var result = parsed.RootElement.GetProperty("result");
        var path = result.GetProperty("path").GetString()!;
        var picture = PngFile.Read(File.ReadAllBytes(path));
        Assert.Multiple(() =>
        {
            Assert.That(Path.GetDirectoryName(path), Is.EqualTo(serving.Folder));
            Assert.That(result.GetProperty("view").GetString(), Is.EqualTo(Panel.ToString()));
            Assert.That(result.GetProperty("width").GetInt32(), Is.EqualTo(PictureWidth));
            Assert.That(result.GetProperty("height").GetInt32(), Is.EqualTo(PictureHeight));
            Assert.That(result.GetProperty("bytes").GetInt64(), Is.Positive, "the picture on disk");
            Assert.That(result.GetProperty("frame").GetInt64(), Is.Positive, "the frame it was drawn in");
            Assert.That((picture.Width, picture.Height), Is.EqualTo((PictureWidth, PictureHeight)));
            Assert.That(At(picture, 0, 0), Is.EqualTo(Red), "the first pixel the view painted");
            Assert.That(
                At(picture, PictureWidth - 1, PictureHeight - 1), Is.EqualTo(Red), "the last pixel it painted");
            Assert.That(StopAndWaitFor(serving), Is.EqualTo(Ok), serving.Problems);
        });
    }

    // A view registered as a mod's is - through the host's own public API, closing over nothing of the
    // engine's insides - which paints every pixel of whatever picture it is given. Laid out from the frame's
    // own size, so a capture that drew it for another size leaves pixels unpainted.
    private static OpenViews APanelPaintedRed() =>
        (host, _) =>
        {
            // Created on the first draw, because a texture is made through a frame's renderer and this host
            // runs a frame only when a picture is asked for. The GPU memory goes with the device the serve
            // shuts down, as a view's own textures do.
            Texture? white = null;
            host.OpenView(Panel, frame =>
            {
                white ??= frame.Renderer.CreateTexture(1, 1, new byte[] { 255, 255, 255, 255 });
                var (width, height) = frame.Size;
                frame.Renderer.UseCamera(RenderPass.Scene, OrthographicCamera.OverPixels(width, height));
                frame.Renderer.DrawSprite(
                    RenderPass.Scene,
                    white,
                    new Material(TextureFilter.Nearest),
                    new Sprite(Vector2.Zero, new Vector2(width, height), new TexelRect(0, 0, 1, 1), Red));
            });
        };

    private static string Pixels(int side) => side.ToString(CultureInfo.InvariantCulture);

    private static Rgba At(PngFile picture, int x, int y)
    {
        var pixels = picture.Pixels;
        var at = ((y * picture.Width) + x) * 4;
        return new Rgba(pixels[at], pixels[at + 1], pixels[at + 2], pixels[at + 3]);
    }

    // Asked the way an agent asks, through the verb itself, so what the test reads is what a shell would
    // print (.claude/rules/visibility.md).
    private static string TheAnswerTo(params string[] options)
    {
        using var written = new StringWriter();
        using var problems = new StringWriter();
        var exitCode = Program.Run(options, written, problems, new FakeClock(Now), TheMod);
        Assert.That(exitCode, Is.EqualTo(Ok), problems.ToString());
        return written.ToString();
    }

    private int StopAndWaitFor(Serving serving)
    {
        TheAnswerTo("call", "host:stop", "--runs", _runs.Path);
        return serving.WaitForItToEnd();
    }

    private Serving StartServing(string scenario, params OpenViews[] views) => Serving.Start(
        ["serve", scenario, "--runs", _runs.Path, "--threads", OneThread],
        _runs,
        new FakeClock(Now),
        TheMod,
        views);

    private static ModuleCatalog TheMod => new(() => new FloorModule());
}
