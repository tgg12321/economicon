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
using TestMod.Presentation;

namespace Economicon.Cli.Rendering.Tests;

/// <summary>
/// A picture of a presentation view out of <c>econ serve</c>: a caller hands its views in beside the world's
/// modules, and a client asks for one of them by ID at the size it wants. The serve has no window and draws
/// no frames of its own, so the only frame drawn is the one the request asks for.
/// </summary>
// One GPU device to a process (Economicon.Platform, App), and every fixture here builds its own.
[NonParallelizable]
public partial class ServedScreenshotTests
{
    private const int Ok = 0;

    // Design section 9: 3 is an engine error, which is what a refused request leaves a shell.
    private const int EngineError = 3;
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

    // Three buffers, as a mod's own view of a world keeps: one being filled, one being drawn and one spare.
    private const int BuffersOfTheFloor = 3;

    // Enough ticks that no two rings of the stove's warmth share a colour, and few enough that the warmest
    // cell is still under the 255 a byte holds, so every pixel asserted is the mod's own number.
    private const int TicksOfHeating = 3;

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

    // A mod's own view, registered by the mod's presentation assembly through the public host API and
    // drawing what the mod's module published, must come back as a picture through the same request any
    // other view does: no engine knowledge of the mod, no screenshot path of its own (goal.md, Moddability).
    // The decoded pixels are the proof - the floor's stove cell is the warmest and its far corner the
    // coolest - so a black picture, a picture of the wrong view or one laid out for the host's own size
    // cannot pass for it.
    [Test]
    public void Screenshot_OfAModsOwnView_HoldsTheWarmthTheModsWorldPublished()
    {
        using var scenarios = ScenarioFolder.Create();
        var floor = new FloorView(BuffersOfTheFloor);
        // As a lambda, not as the method itself: the mod's own view also takes the watch a game may give it
        // of what the floor was drawn at, and a run that reports no moments gives it none.
        using var serving = StartServing(scenarios.Write(FloorWorld), (host, world) => floor.Open(host, world));

        // The view subscribes when the first picture builds the host, and a world publishes only to readers
        // already listening, so the warmth it draws is that of the ticks asked for after this one.
        TheAnswerTo(
            "call", "world:screenshot", "--view", FloorModule.WarmthView.ToString(),
            "--width", Pixels(FloorModule.Width), "--height", Pixels(FloorModule.Height), "--runs", _runs.Path);
        TheAnswerTo("call", "world:run-to", "--tick",
            TicksOfHeating.ToString(CultureInfo.InvariantCulture), "--runs", _runs.Path);
        var answered = TheAnswerTo(
            "call", "world:screenshot", "--view", FloorModule.WarmthView.ToString(),
            "--width", Pixels(FloorModule.Width), "--height", Pixels(FloorModule.Height), "--runs", _runs.Path);

        using var parsed = JsonDocument.Parse(answered);
        var result = parsed.RootElement.GetProperty("result");
        var picture = PngFile.Read(File.ReadAllBytes(result.GetProperty("path").GetString()!));
        Assert.Multiple(() =>
        {
            Assert.That(result.GetProperty("view").GetString(), Is.EqualTo(FloorModule.WarmthView.ToString()));
            Assert.That(result.GetProperty("tick").GetInt64(), Is.EqualTo(TicksOfHeating), "ticks run");
            Assert.That(
                result.GetProperty("shownTick").GetInt64(),
                Is.EqualTo(TicksOfHeating - 1),
                "the tick the picture shows, which a world counts from zero");
            Assert.That((picture.Width, picture.Height), Is.EqualTo((FloorModule.Width, FloorModule.Height)));
            Assert.That(At(picture, 5, 1), Is.EqualTo(WarmthAt(5, 1)), "the stove's own cell");
            Assert.That(At(picture, 0, 4), Is.EqualTo(WarmthAt(0, 4)), "the floor's far corner");
            Assert.That(At(picture, 7, 0), Is.EqualTo(WarmthAt(7, 0)), "a cell two away from the stove");
            Assert.That(StopAndWaitFor(serving), Is.EqualTo(Ok), serving.Problems);
        });
    }

    // A client naming a view nobody opened must be told what is open and leave a failing exit code behind,
    // rather than a picture of nothing; and the serve must go on answering, because a mistyped view ID is the
    // client's mistake and not the world's (T7, criterion 4).
    [Test]
    public void Screenshot_OfAViewNobodyOpened_RefusesWithWhatIsOpenAndLeavesAnEngineError()
    {
        using var scenarios = ScenarioFolder.Create();
        using var serving = StartServing(scenarios.Write(FloorWorld), APanelPaintedRed());

        var refused = TheRefusalOf(
            "call", "world:screenshot", "--view", "test:no-such-view", "--width", Pixels(PictureWidth),
            "--height", Pixels(PictureHeight), "--runs", _runs.Path);

        Assert.Multiple(() =>
        {
            Assert.That(refused, Does.Contain("test:no-such-view").And.Contain(Panel.ToString()));
            Assert.That(refused, Does.Not.Contain("Parameter"), "the refusal reads as a sentence");
            Assert.That(
                TheAnswerTo("call", "world:tick", "--runs", _runs.Path),
                Does.Contain("tick"),
                "the serve answers on");
            Assert.That(StopAndWaitFor(serving), Is.EqualTo(Ok), serving.Problems);
            Assert.That(Directory.GetFiles(serving.Folder, "*.png"), Is.Empty, "pictures written");
        });
    }

    // A served world has no window, no frame loop and no input: the press a game host answers in the frame it
    // pictures has nothing here to arrive at, so it is refused by name rather than quietly ignored and left
    // to read as a picture of a run answering an input (T9).
    [Test]
    public void Screenshot_AskedToPressAnAction_RefusesBecauseAServedWorldHasNoInput()
    {
        using var scenarios = ScenarioFolder.Create();
        using var serving = StartServing(scenarios.Write(FloorWorld), APanelPaintedRed());

        var refused = TheRefusalOf(
            "call", "world:screenshot", "--view", Panel.ToString(), "--width", Pixels(PictureWidth),
            "--height", Pixels(PictureHeight), "--press", "test:anything", "--runs", _runs.Path);

        Assert.Multiple(() =>
        {
            Assert.That(refused, Does.Contain("press"), "the refusal names the argument a serve cannot take");
            Assert.That(refused, Does.Not.Contain("Parameter"), "the refusal reads as a sentence");
            Assert.That(
                TheAnswerTo("call", "world:tick", "--runs", _runs.Path),
                Does.Contain("tick"),
                "the serve answers on");
            Assert.That(StopAndWaitFor(serving), Is.EqualTo(Ok), serving.Problems);
            Assert.That(Directory.GetFiles(serving.Folder, "*.png"), Is.Empty, "pictures written");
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
                var (width, height) = frame.SizeInPixels;
                frame.Renderer.UseCamera(RenderPass.Scene, OrthographicCamera.OverPixels(width, height));
                frame.Renderer.DrawSprite(
                    RenderPass.Scene,
                    white,
                    new Material(TextureFilter.Nearest),
                    new Sprite(Vector2.Zero, new Vector2(width, height), new TexelRect(0, 0, 1, 1), Red));
            });
        };

    // What the mod's own arithmetic says a cell holds after the heating, in the red its view paints with.
    private static Rgba WarmthAt(int x, int y) => new(
        byte.CreateSaturating(FloorModule.WarmthAfter(TicksOfHeating)[(y * FloorModule.Width) + x]), 0, 0, 255);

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

    // What the shell is told when the world refuses, and the code it leaves behind: a refusal is an answer,
    // so the JSON goes to output and the sentence to error (CallCommand).
    private static string TheRefusalOf(params string[] options)
    {
        using var written = new StringWriter();
        using var problems = new StringWriter();
        var exitCode = Program.Run(options, written, problems, new FakeClock(Now), TheMod);
        Assert.That(exitCode, Is.EqualTo(EngineError), written.ToString());
        return problems.ToString();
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
