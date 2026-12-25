// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using Economicon.Content;
using Economicon.Core;
using Economicon.Host;
using Economicon.Render;
using Economicon.Sim;
using Economicon.Testing;
using IdleGame.Presentation;
using IdleGame.Run;
using Microsoft.Extensions.Logging;
using NUnit.Framework;

namespace IdleGame.Rendering.Tests;

/// <summary>
/// What the game's workshops look like when a frame draws them: a patch of the pack's yard under each one
/// and the workshop's own picture on it, in the colour of the kind it is. The rows are published here rather
/// than by a session, so the tick a frame draws and the workshops it holds are exact.
/// </summary>
/// <remarks>Each test opens a GPU device and reads the allocation counter, so the fixture runs on its own.</remarks>
[TestFixture]
[NonParallelizable]
public class WorkshopsViewTests
{
    /// <summary>Room for the thousand workshops of a normal game, laid out as the view lays them out.</summary>
    private const int YardWidth = 1280;
    private const int YardHeight = 720;

    /// <summary>Long enough that a loaded PC still gets the picture to the GPU, short enough to fail fast.</summary>
    private static TimeSpan LongestUploadWait => TimeSpan.FromSeconds(10);

    /// <summary>What a frame is painted over where nothing of the game is drawn.</summary>
    private static Rgba Background => new(16, 16, 20, 255);

    /// <summary>The colour the look pack's yard def declares, read back from the picture unchanged.</summary>
    private static Rgba Yard => new(60, 50, 40, 255);

    /// <summary>
    /// One workshop, ten, and the thousand a normal game stands: every one of them is a patch of yard and a
    /// workshop on it, and all of them reach the GPU in one batch each however many they are.
    /// </summary>
    [TestCase(1)]
    [TestCase(10)]
    [TestCase(1_000)]
    public void View_OfTheWorkshopsItWasPublished_DrawsOneYardPatchAndOnePictureForEachOfThem(int workshops)
    {
        using var log = new JsonLinesLog(Stream.Null, 0, LogLevel.Information);
        using var packs = PackSet.Open(ThePacks);
        Assert.That(packs.Errors, Is.Empty);
        var view = new WorkshopsView(
            workshops, PublicationHandover<long>.MinimumBufferCount, TheLook(packs));
        using var host = TheYard(log, packs, workshops, YardWidth, YardHeight);
        view.Open(host, () => { }, () => { });

        Publish(view, tick: 7, workshops, kinds: 3);
        var frame = DrawUntilDrawn(host, workshops);

        Assert.Multiple(() =>
        {
            Assert.That(frame.TexturesFailed, Is.Zero, view.Failure?.Message);
            Assert.That(view.Drawn, Is.EqualTo(workshops), "the view drew what the game published");
            Assert.That(view.ShownTick, Is.EqualTo(7));
            Assert.That(frame.SpritesDrawn, Is.EqualTo(workshops), "one workshop picture each");
            Assert.That(frame.MeshInstancesDrawn, Is.EqualTo(workshops), "standing on a patch of yard each");
            Assert.That(frame.MeshInstancesSkipped, Is.Zero);
            Assert.That(frame.MeshDrawCalls, Is.EqualTo(1), "all the yard in one batch");
            Assert.That(
                frame.DrawCalls - frame.MeshDrawCalls - frame.LineDrawCalls,
                Is.EqualTo(1),
                "and all the workshops in one more, whatever kinds they are");
            Assert.That(view.Ready, Is.True);
        });
    }

    /// <summary>
    /// What the picture shows: the yard in the colour its def declares, and on each patch a workshop in the
    /// colour of its kind. Read back as pixels, which is what shows the sprites and the mesh reaching one
    /// picture and the pack's own colour reaching the yard.
    /// </summary>
    [Test]
    public void View_OfTwoKindsOfWorkshop_DrawsEachInTheColourOfItsKindOverThePacksYard()
    {
        using var log = new JsonLinesLog(Stream.Null, 0, LogLevel.Information);
        using var packs = PackSet.Open(ThePacks);
        Assert.That(packs.Errors, Is.Empty);
        var view = new WorkshopsView(
            workshops: 2, PublicationHandover<long>.MinimumBufferCount, TheLook(packs));

        // Two cells across and one down, with a band below them that nothing of the yard reaches.
        using var host = TheYard(
            log, packs, sprites: 2, WorkshopsView.CellPixels * 2, WorkshopsView.CellPixels * 2);
        view.Open(host, () => { }, () => { });

        Publish(view, tick: 1, workshops: 2, kinds: 2);
        Assert.That(DrawUntilDrawn(host, drawn: 2).TexturesFailed, Is.Zero, view.Failure?.Message);
        var picture = Pixels(host, WorkshopsView.CellPixels * 2);

        Assert.Multiple(() =>
        {
            Assert.That(picture.At(1, 1), Is.EqualTo(Yard), "the yard is the colour its def declares");
            Assert.That(
                picture.At(Middle(cell: 0), Middle(cell: 0)),
                Is.EqualTo(WorkshopsView.ColourOf(0)),
                "the first workshop stands on its own patch, in the colour of its kind");
            Assert.That(
                picture.At(Middle(cell: 1), Middle(cell: 0)),
                Is.EqualTo(WorkshopsView.ColourOf(1)),
                "and the second, of another kind, in another colour beside it");
            Assert.That(
                picture.At(1, WorkshopsView.CellPixels + 1),
                Is.EqualTo(Background),
                "and no yard is drawn where no workshop stands");
        });
    }

    /// <summary>
    /// What a frame of the drawn workshops costs in managed memory once it is running: nothing. Reading the
    /// published rows, placing a thousand patches of yard and a thousand workshops and collecting both
    /// reports allocate no bytes at all on the thread that draws (.claude/rules/performance.md).
    /// </summary>
    [Test]
    public void Frame_OfAWarmedViewAtAThousandWorkshops_AllocatesNoBytesOnTheThreadThatDraws()
    {
        const int workshops = 1_000;
        using var log = new JsonLinesLog(Stream.Null, 0, LogLevel.Information);
        using var packs = PackSet.Open(ThePacks);
        Assert.That(packs.Errors, Is.Empty);
        var view = new WorkshopsView(
            workshops, PublicationHandover<long>.MinimumBufferCount, TheLook(packs));
        using var host = TheYard(log, packs, workshops, YardWidth, YardHeight);
        view.Open(host, () => { }, () => { });

        // Drawn once before the measured frames, so the picture and the yard's geometry are already on the
        // GPU: a resource first asked for inside them would be the loader's cost and not the frame's.
        Publish(view, tick: 0, workshops, kinds: 3);
        Assert.That(DrawUntilDrawn(host, workshops).TexturesFailed, Is.Zero, view.Failure?.Message);

        var sprites = 0;
        var instances = 0;
        var shown = 0L;
        Assert.That(
            Allocation.Measure(warmUpRuns: 10, measuredRuns: 32, run =>
            {
                Publish(view, tick: run + 1, workshops, kinds: 3);
                var frame = host.NextFrame(Background);
                sprites = frame.SpritesDrawn;
                instances = frame.MeshInstancesDrawn;
                shown = view.ShownTick ?? -1;
            }),
            Is.Zero);

        Assert.Multiple(() =>
        {
            Assert.That(sprites, Is.EqualTo(workshops), "the measured frames were drawing every workshop");
            Assert.That(instances, Is.EqualTo(workshops), "each on its own patch of yard");
            Assert.That(shown, Is.EqualTo(42), "and reading what was published for each of them");
        });
    }

    /// <summary>
    /// A picture of the thousand-workshop yard, written as a PNG a human can open. The test reads it back to
    /// show the file holds the view and not an empty frame, and prints where it was written.
    /// </summary>
    [Test]
    public void Picture_OfAThousandWorkshops_IsWrittenAsAPngAHumanCanLookAt()
    {
        const int workshops = 1_000;
        var file = Path.Combine(
            TestContext.CurrentContext.WorkDirectory, $"idle-workshops-{Guid.NewGuid():N}.png");
        using var log = new JsonLinesLog(Stream.Null, 0, LogLevel.Information);
        using var packs = PackSet.Open(ThePacks);
        Assert.That(packs.Errors, Is.Empty);
        var view = new WorkshopsView(
            workshops, PublicationHandover<long>.MinimumBufferCount, TheLook(packs));
        using var host = TheYard(log, packs, workshops, YardWidth, YardHeight);
        view.Open(host, () => { }, () => { });
        Publish(view, tick: 11, workshops, kinds: 3);
        Assert.That(DrawUntilDrawn(host, workshops).TexturesFailed, Is.Zero, view.Failure?.Message);

        var taken = host.TryCaptureView(
            IdleModule.StandingWorkshops, YardWidth, YardHeight, Background, file, _ => { },
            out _, out var shownTick);
        host.WaitForEveryPicture();

        var written = new PngDecoder().Read(File.ReadAllBytes(file), file);
        TestContext.Out.WriteLine($"A picture of {workshops} workshops: {file}");
        Assert.Multiple(() =>
        {
            Assert.That(taken, Is.True);
            Assert.That(shownTick, Is.EqualTo(11));
            Assert.That(written.Width, Is.EqualTo(YardWidth));
            Assert.That(written.Height, Is.EqualTo(YardHeight));
            Assert.That(
                PixelOf(written.Pixels.Span, YardWidth, Middle(cell: 0), Middle(cell: 0)),
                Is.EqualTo(WorkshopsView.ColourOf(0)),
                "the picture holds the workshops and not an empty frame");
        });
    }

    /// <summary>The middle of a cell across the yard, where a workshop's own picture is drawn.</summary>
    private static int Middle(int cell) => (cell * WorkshopsView.CellPixels) + (WorkshopsView.CellPixels / 2);

    /// <summary>
    /// The game's own pack and the pack that holds the look of its workshops, both shipped beside the
    /// binaries, in load order.
    /// </summary>
    private static ImmutableArray<string> ThePacks =>
    [
        Path.Combine(IdleGameRun.BesideTheProgram, "IdleGame", "pack"),
        Path.Combine(IdleGameRun.BesideTheProgram, "IdleGameLook"),
    ];

    /// <summary>
    /// What the committed packs give the workshops: the bound material defs, read the way the game's own
    /// program reads them, on the thread that opened the packs and never on the thread that draws.
    /// </summary>
    private static PackMaterials TheLook(PackSet packs)
    {
        IModule[] modules = [new IdleModule(), new IdleLookModule()];
        var materials = new PackMaterials();
        var load = ContentLoad.Of(
            packs, ModuleDefTypes.Of(modules), ModuleRuleValues.Of(modules), materials.Load);
        Assert.That(load.Ok, Is.True, string.Join("; ", load.Errors.Select(error => error.Message)));
        return materials;
    }

    private static GameHost TheYard(JsonLinesLog log, PackSet packs, int sprites, int width, int height) =>
        new(log,
            new RendererSettings(
                FramesInFlight: 2, sprites, RendererSettings.DefaultUploadBytesPerFrame),
            width,
            height,
            art: new PackArt(packs.Lookup).Open);

    /// <summary>
    /// Publishes <paramref name="workshops"/> workshops spread over <paramref name="kinds"/> kinds, as a
    /// tick of the game would: the kinds run in turn, so neighbouring cells hold different kinds.
    /// </summary>
    private static void Publish(WorkshopsView view, long tick, int workshops, int kinds)
    {
        var rows = view.Handover.RowsToFill();
        for (var row = 0; row < workshops; row++)
        {
            rows[row] = row % kinds;
        }

        view.Handover.Publish(tick, workshops);
    }

    private static FrameReport DrawUntilDrawn(GameHost host, int drawn)
    {
        var waited = System.Diagnostics.Stopwatch.StartNew();
        FrameReport report;
        do
        {
            report = host.NextFrame(Background);
        }
        while ((report.SpritesDrawn < drawn || report.MeshInstancesDrawn < drawn)
            && report.TexturesFailed == 0
            && waited.Elapsed < LongestUploadWait);

        return report;
    }

    private static Picture Pixels(GameHost host, int width)
    {
        var (wide, tall) = host.Size;
        var pixels = new byte[wide * tall * 4];
        host.ReadPixels(pixels);
        return new Picture(pixels, width);
    }

    private static Rgba PixelOf(ReadOnlySpan<byte> pixels, int width, int x, int y)
    {
        var at = ((y * width) + x) * 4;
        return new Rgba(pixels[at], pixels[at + 1], pixels[at + 2], pixels[at + 3]);
    }

    /// <summary>The pixels a frame left, read back by where they sit in the picture.</summary>
    private readonly struct Picture(byte[] pixels, int width)
    {
        internal Rgba At(int x, int y) => PixelOf(pixels, width, x, y);
    }
}
