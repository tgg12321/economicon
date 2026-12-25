// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using Economicon.Content;
using Economicon.Core;
using Economicon.Platform;
using Economicon.Render;
using Economicon.Reports;
using Economicon.Sim;
using Economicon.Testing;
using Economicon.UI;
using Economicon.UI.Tests;
using Microsoft.Extensions.Logging;
using NUnit.Framework;
using SampleBasePack;
using SampleScene.Presentation;

namespace Economicon.Host.Tests;

public partial class GameHostTests
{
    // Long enough that a loaded PC still gets the picture to the GPU, short enough that a run that never
    // will fails instead of hanging. The loop is bounded by the clock, not by a frame count.
    private static TimeSpan LongestUploadWait => TimeSpan.FromSeconds(10);

    // What the sample's own run gives its log and its crash guard (SampleScene.Run's Program and
    // SampleSceneRun), so a frame measured here costs what a frame of the sample costs.
    private const int LogLinesPerTick = 64;
    private const int RecentLogBytes = 64 * 1024;
    private const int RecentLogLines = 512;

    /// <summary>
    /// What the scene looks like is read back from an offscreen target: one sprite per published figure,
    /// at the place the figure published, tinted by the colour it published. Publishing is done here rather
    /// than by a session so the tick a frame draws is exact.
    /// </summary>
    [Test]
    public void SampleSceneView_DrawsOneTintedSpritePerPublishedFigure_AndFollowsTheValuesItPublishes()
    {
        using var log = new JsonLinesLog(Stream.Null, 0, LogLevel.Information);
        using var packs = PackSet.Open(SampleScenePacks);
        Assert.That(packs.Errors, Is.Empty);
        var view = new SceneView(figures: 2, PublicationHandover<PublishedSceneFigure>.MinimumBufferCount, TheSampleLook(packs, log));
        using var host = new GameHost(
            log,
            new RendererSettings(2, 2, RendererSettings.DefaultUploadBytesPerFrame),
            32,
            32,
            art: new PackArt(packs.Lookup).Open);
        view.Open(host, () => { }, () => { });

        Publish(view.Handover, tick: 0, east: 0, north: 0, tint: 1);
        var first = DrawUntilUploaded(host, sprites: 2, ground: 2);
        Assert.That(first.TexturesFailed, Is.Zero);
        Assert.That(first.SpritesDrawn, Is.EqualTo(2), "both figures of the published tick were drawn");
        Assert.That(view.ShownTick, Is.Zero);
        var tinted = Pixels(host);

        Publish(view.Handover, tick: 1, east: 1, north: 1, tint: 2);
        host.NextFrame(SampleSceneBackground);
        Assert.That(view.ShownTick, Is.EqualTo(1));
        var moved = Pixels(host);

        // The first figure stands at the published place, in the published colour. Tint multiplies the
        // picture's white, so the pixel is the colour and not a blend of it.
        Assert.That(PixelAt(tinted, 0, 0), Is.EqualTo(SceneView.ColourOf(1)));
        Assert.That(PixelAt(moved, 0, 0), Is.EqualTo(SampleSceneBackground), "the figure walked out of the corner");
        Assert.That(
            PixelAt(moved, SceneView.FigurePixels, SceneView.FigurePixels),
            Is.EqualTo(SceneView.ColourOf(2)),
            "and stands a whole unit away, in the colour it published");
    }

    /// <summary>
    /// The ground the sample's figures stand on, drawn as generated geometry rather than a picture: one
    /// patch per figure, all of them one batch of the same mesh and the same material, and the colour comes
    /// from the pack that holds the scene's look and from nowhere in code.
    /// </summary>
    [Test]
    public void SampleSceneView_DrawsTheGroundUnderEveryFigureInOneBatch_AndFollowsTheValuesItPublishes()
    {
        using var log = new JsonLinesLog(Stream.Null, 0, LogLevel.Information);
        using var packs = PackSet.Open(SampleScenePacks);
        Assert.That(packs.Errors, Is.Empty);
        var view = new SceneView(figures: 2, PublicationHandover<PublishedSceneFigure>.MinimumBufferCount, TheSampleLook(packs, log));
        using var host = new GameHost(
            log,
            new RendererSettings(2, 2, RendererSettings.DefaultUploadBytesPerFrame),
            32,
            32,
            art: new PackArt(packs.Lookup).Open);
        view.Open(host, () => { }, () => { });

        Publish(view.Handover, tick: 0, east: 0, north: 0, tint: 1);
        var report = DrawUntilUploaded(host, sprites: 2, ground: 2);
        var standing = Pixels(host);

        Publish(view.Handover, tick: 1, east: 1, north: 0, tint: 2);
        host.NextFrame(SampleSceneBackground);
        var moved = Pixels(host);

        Assert.That(report.MeshInstancesSkipped, Is.Zero);
        Assert.That(report.MeshInstancesDrawn, Is.EqualTo(2), "one patch of ground per published figure");
        Assert.That(report.MeshDrawCalls, Is.EqualTo(1), "and all of them in one batch");

        // A whole unit below the figure's own cell, so neither covers the other and both can be read back.
        Assert.That(PixelAt(standing, 4, SceneView.FigurePixels + 4), Is.EqualTo(SampleSceneGround));
        Assert.That(PixelAt(standing, 4, 4), Is.EqualTo(SceneView.ColourOf(1)), "the figure stands over its ground");
        Assert.That(
            PixelAt(moved, 4, SceneView.FigurePixels + 4),
            Is.EqualTo(SampleSceneBackground),
            "the ground went east with the figure");
        Assert.That(PixelAt(moved, SceneView.FigurePixels + 4, SceneView.FigurePixels + 4), Is.EqualTo(SampleSceneGround));
    }

    /// <summary>
    /// The tick the frame drew, written over the scene in a font a pack ships, in the pass overlays belong
    /// in. It is read back as pixels in the band below the figures: the digits are there, they change when
    /// the published tick changes, and the scene underneath is untouched by them. The sprite and the ground
    /// read back from the same frame are what show all three drawing paths reaching one picture.
    /// </summary>
    [Test]
    public void SampleSceneView_DrawsTheShownTickInPackFontTextOverTheScene_AndRewritesItWhenTheTickChanges()
    {
        using var log = new JsonLinesLog(Stream.Null, 0, LogLevel.Information);
        using var packs = PackSet.Open(SampleScenePacks);
        Assert.That(packs.Errors, Is.Empty);
        var view = new SceneView(
            figures: 2, PublicationHandover<PublishedSceneFigure>.MinimumBufferCount, TheSampleLook(packs, log));
        using var host = new GameHost(
            log,
            new RendererSettings(2, 2 + SceneView.MostTickCharacters, RendererSettings.DefaultUploadBytesPerFrame),
            32,
            TallEnoughForTheTick,
            art: new PackArt(packs.Lookup).Open);
        view.Open(host, () => { }, () => { });

        Publish(view.Handover, tick: 7, east: 0, north: 0, tint: 1);
        var seven = DrawUntilTheTickIsOnScreen(host, view);

        Publish(view.Handover, tick: 8, east: 0, north: 0, tint: 1);
        var eight = DrawUntilTheTickIsOnScreen(host, view);

        Assert.That(InkOfTheTick(seven), Is.GreaterThan(0), "the digits of tick 7 are on screen");
        Assert.That(InkOfTheTick(eight), Is.GreaterThan(0), "and so are the digits of tick 8");
        Assert.That(
            TheTickBand(eight),
            Is.Not.EqualTo(TheTickBand(seven)),
            "a different tick is a different picture, so the text follows what was published");
        Assert.That(
            PixelAt(eight, 4, 4),
            Is.EqualTo(SceneView.ColourOf(1)),
            "and the overlay left the scene below it alone");
        Assert.That(
            PixelAt(eight, 4, SceneView.FigurePixels + 4),
            Is.EqualTo(SampleSceneGround),
            "and the ground is in that same frame, so all three drawing paths drew into it");
    }

    /// <summary>
    /// The tick is written whole, inside the picture. A text drawing takes the top of its first line as the
    /// origin, not its baseline, so a pen put on the bottom edge pushes the digits out of the frame and
    /// leaves a sliver of their top rows behind. Every row the font gives a digit is counted in the picture.
    /// </summary>
    [Test]
    public void SampleSceneView_WritingTheTickUnderTheScene_DrawsEveryRowOfTheDigitsInsideThePicture()
    {
        using var log = new JsonLinesLog(Stream.Null, 0, LogLevel.Information);
        using var packs = PackSet.Open(SampleScenePacks);
        Assert.That(packs.Errors, Is.Empty);
        var look = TheSampleLook(packs, log);
        var view = new SceneView(
            figures: 2, PublicationHandover<PublishedSceneFigure>.MinimumBufferCount, look);
        using var host = new GameHost(
            log,
            new RendererSettings(2, 2 + SceneView.MostTickCharacters, RendererSettings.DefaultUploadBytesPerFrame),
            32,
            TallEnoughForTheTick,
            art: new PackArt(packs.Lookup).Open);
        view.Open(host, () => { }, () => { });

        Publish(view.Handover, tick: 7, east: 0, north: 0, tint: 1);
        var pixels = DrawUntilTheTickIsOnScreen(host, view);

        // A 7 has no part below the baseline, so the rows it covers are the rows the picture must hold.
        var seven = look.Face.MetricsOf(look.Face.GlyphFor('7'), SceneView.TickPixels);
        Assert.That(
            RowsTheTickInks(pixels),
            Is.EqualTo(seven.Height),
            "the digit is drawn over its whole height and none of it fell off the bottom edge");
    }

    /// <summary>
    /// A resource the frame asked for and has not been given yet costs the frame nothing: with no thread
    /// rasterizing its glyphs, the scene and its ground are still drawn in full, the tick's band stays
    /// empty, and the glyphs stay pending. The empty band is also what proves the frame thread rasterized
    /// nothing itself (design section 4.2).
    /// </summary>
    [Test]
    public void SampleSceneFrame_WithItsGlyphsStillPending_DrawsTheRestOfTheSceneWithoutWaitingForThem()
    {
        using var log = new JsonLinesLog(Stream.Null, 0, LogLevel.Information);
        using var packs = PackSet.Open(SampleScenePacks);
        Assert.That(packs.Errors, Is.Empty);
        var view = new SceneView(
            figures: 2, PublicationHandover<PublishedSceneFigure>.MinimumBufferCount, TheSampleLook(packs, log));
        using var host = new GameHost(
            log,
            new RendererSettings(2, 2 + SceneView.MostTickCharacters, RendererSettings.DefaultUploadBytesPerFrame),
            32,
            TallEnoughForTheTick,
            art: new PackArt(packs.Lookup).Open);
        view.Open(host, () => { }, () => { });

        Publish(view.Handover, tick: 7, east: 0, north: 0, tint: 1);
        var report = DrawUntilUploaded(host, sprites: 2, ground: 2);
        var pixels = Pixels(host);

        Assert.That(report.SpritesDrawn, Is.EqualTo(2), "the figures were drawn while the glyphs were pending");
        Assert.That(report.MeshInstancesDrawn, Is.EqualTo(2), "and so was the ground under them");
        Assert.That(view.TextReport.GlyphsPending, Is.GreaterThan(0), "the glyphs are asked for and not supplied");
        Assert.That(view.TextReport.GlyphsDrawn, Is.Zero, "so none of them reached the picture");
        Assert.That(InkOfTheTick(pixels), Is.Zero, "and no frame rasterized one on the thread that draws");

        // The same view, once the work it handed out is done elsewhere, draws them: the frames above were
        // short of a resource, not stuck waiting for one.
        var drawn = DrawUntilTheTickIsOnScreen(host, view);
        Assert.That(InkOfTheTick(drawn), Is.GreaterThan(0));
    }

    /// <summary>
    /// What a capture asks the scene before it keeps a picture: every resource the scene draws with, named
    /// while it is unfinished and reported ready once the frames have it all. The names are what a failed
    /// capture prints, so they are read back here rather than trusted.
    /// </summary>
    [Test]
    public void SampleSceneReadiness_FromTheFirstFrameToTheDrawnScene_NamesWhatIsMissingUntilNothingIs()
    {
        using var log = new JsonLinesLog(Stream.Null, 0, LogLevel.Information);
        using var packs = PackSet.Open(SampleScenePacks);
        Assert.That(packs.Errors, Is.Empty);
        var view = new SceneView(
            figures: 2, PublicationHandover<PublishedSceneFigure>.MinimumBufferCount, TheSampleLook(packs, log));
        using var host = new GameHost(
            log,
            new RendererSettings(2, 2 + SceneView.MostTickCharacters, RendererSettings.DefaultUploadBytesPerFrame),
            32,
            TallEnoughForTheTick,
            art: new PackArt(packs.Lookup).Open);
        view.Open(host, () => { }, () => { });
        Publish(view.Handover, tick: 7, east: 0, north: 0, tint: 1);

        var waiting = view.Readiness;
        DrawUntilUploaded(host, sprites: 2, ground: 2);
        DrawUntilTheTickIsOnScreen(host, view);
        var ready = view.Readiness;

        Assert.That(waiting.Ready, Is.False, "no frame had drawn the scene yet");
        Assert.That(
            waiting.Unfinished(),
            Does.Contain("picture").And.Contain("ground").And.Contain("tick"),
            "so every resource it waits for is named");
        Assert.That(ready.Ready, Is.True, "the drawn scene has its picture, its ground and its tick's glyphs");
        Assert.That(ready.Unfinished(), Is.Empty, "and nothing left to name");
    }

    /// <summary>
    /// A resource that failed, rather than one still arriving: the reason has to reach the message, because
    /// a capture that cannot draw the scene prints it and nothing else is watching.
    /// </summary>
    [Test]
    public void SceneReadiness_WithAFailedResource_NamesItAndWhyItFailed()
    {
        var readiness = new SceneReadiness(
            FigurePicture: false, Ground: true, TickText: true, Failure: new IOException("the file is not there"));

        Assert.That(readiness.Ready, Is.False);
        Assert.That(readiness.Unfinished(), Does.Contain("picture").And.Contain("the file is not there"));
        Assert.That(readiness.Unfinished(), Does.Not.Contain("ground"), "what is ready is not named");
    }

    /// <summary>
    /// What a frame of the drawn scene costs in managed memory once it is running: nothing. Laying the tick
    /// out again, submitting the ground, the figures and the text, reading the published figures and
    /// collecting both reports allocate no bytes at all on the thread that draws - with a crash guard
    /// installed and the log keeping its recent lines for it, which is how the sample runs (goal.md's budget).
    /// </summary>
    [Test]
    public void SampleSceneFrame_AfterTheSceneIsDrawnOnce_AllocatesNothingOnTheThreadThatDraws()
    {
        var reports = Directory.CreateTempSubdirectory("economicon-sample-frame-").FullName;
        try
        {
            TheSampleSceneFrameAllocatesNothing(reports);
        }
        finally
        {
            Directory.Delete(reports, recursive: true);
        }
    }

    private static void TheSampleSceneFrameAllocatesNothing(string reports)
    {
        // The ring and the line limit the sample's own run uses, so what is measured here is the frame the
        // sample draws and not a cheaper one.
        using var log = new JsonLinesLog(
            Stream.Null, 0, LogLevel.Information, LogLinesPerTick, new RecentLines(RecentLogBytes, RecentLogLines));
        using var packs = PackSet.Open(SampleScenePacks);
        Assert.That(packs.Errors, Is.Empty);
        var view = new SceneView(
            figures: 2, PublicationHandover<PublishedSceneFigure>.MinimumBufferCount, TheSampleLook(packs, log));
        using var host = new GameHost(
            log,
            new RendererSettings(2, 2 + SceneView.MostTickCharacters, RendererSettings.DefaultUploadBytesPerFrame),
            32,
            TallEnoughForTheTick,
            art: new PackArt(packs.Lookup).Open);
        using var guard = CrashGuard.Install(reports, TimeProvider.System, () => host.Tick);
        view.Open(host, () => { }, () => { });

        // A tick of all ten digits, so every glyph the measured frames lay out is already in the atlas: the
        // measured runs may not hand work to another thread, and a glyph first seen there would be the
        // rasterizer's cost, not the frame's.
        Publish(view.Handover, tick: FirstMeasuredTick - 1, east: 0, north: 0, tint: 1);
        DrawUntilUploaded(host, sprites: 2, ground: 2);
        Assert.That(InkOfTheTick(DrawUntilTheTickIsOnScreen(host, view)), Is.GreaterThan(0));

        // The entities are read from their text once: reading one allocates, and the measured runs must hold
        // nothing but what a frame of the running scene costs.
        var first = EntityId.Parse("0#1");
        var second = EntityId.Parse("1#1");

        var sprites = 0;
        var instances = 0;
        var glyphs = 0;
        var pumped = 0L;
        var shown = 0L;
        var ready = false;
        Assert.That(
            Allocation.Measure(10, 32, run =>
            {
                var rows = view.Handover.RowsToFill();
                rows[0] = new PublishedSceneFigure { Entity = first, East = 0, North = 0, Kind = 0, Tint = 1 };
                rows[1] = new PublishedSceneFigure { Entity = second, East = 1, North = 0, Kind = 1, Tint = 1 };
                view.Handover.Publish(FirstMeasuredTick + run, rows.Length);
                var frame = host.NextFrame(SampleSceneBackground);
                sprites = frame.SpritesDrawn;
                instances = frame.MeshInstancesDrawn;
                glyphs = view.TextReport.GlyphsDrawn;
                pumped = host.Report.HostFrame;
                shown = view.ShownTick ?? -1;
                ready = view.Readiness.Ready;
            }),
            Is.Zero);

        // Two figures and the ten digits of the tick, which are sprites of the atlas pages they live on.
        Assert.That(sprites, Is.EqualTo(2 + 10), "the measured frames were drawing the whole scene");
        Assert.That(instances, Is.EqualTo(2), "including a patch of ground under each figure");
        Assert.That(glyphs, Is.EqualTo(10), "and the digits of the tick it had laid out again");
        Assert.That(pumped, Is.GreaterThan(0), "and the host's own report was collected on each of them");
        Assert.That(shown, Is.EqualTo(FirstMeasuredTick + 41), "and reading what the world published");
        Assert.That(ready, Is.True, "and answering what a capture asks of them without allocating for it");
    }

    /// <summary>
    /// The tick before the measured frames: all ten digits, and high enough that every measured tick after
    /// it is a later tick, which is the only order the sim publishes in.
    /// </summary>
    private static long FirstMeasuredTick => 1234567891;

    private static Rgba SampleSceneBackground => new(12, 12, 12, 255);

    /// <summary>The colour the look pack's tile def declares, read back from the picture unchanged.</summary>
    private static Rgba SampleSceneGround => new(40, 90, 200, 255);

    /// <summary>
    /// The sample's own pack and the packs that hold its look and its sound, all shipped beside the binaries,
    /// with the engine's own audio pack under them where the sample's program puts it: the sound pack's defs
    /// name that pack's volume buses, so a load without it is a load the sample never makes.
    /// </summary>
    private static ImmutableArray<string> SampleScenePacks =>
    [
        Path.Combine(AppContext.BaseDirectory, "packs", "economicon.audio"),
        Path.Combine(AppContext.BaseDirectory, "samples", "SampleSoundPack"),
        Path.Combine(AppContext.BaseDirectory, "samples", "SampleBasePack", "pack"),
        Path.Combine(AppContext.BaseDirectory, "samples", "SampleScenePack"),
    ];

    /// <summary>
    /// What the committed packs give the scene: the bound material defs and the font a pack ships, read the
    /// way the sample's own program reads them. <paramref name="bindings"/> is given when the test presses
    /// something: the keys the scene answers are defs of the same packs, so they are read by the same load.
    /// </summary>
    private static SceneLook TheSampleLook(PackSet packs, JsonLinesLog log, InputBindings? bindings = null)
    {
        IModule[] modules = [new EngineDefsModule(), new SampleModule(), new SampleLookModule()];
        var materials = new PackMaterials();
        ContentCheck[] stages = bindings is null ? [materials.Load] : [materials.Load, bindings.Load];
        var load = ContentLoad.Of(packs, ModuleDefTypes.Of(modules), ModuleRuleValues.Of(modules), stages);
        Assert.That(load.Ok, Is.True, string.Join(", ", load.Errors));

        var fonts = new FontLibrary(TrueTypeFonts.Read, LargestFontBytes, log.CreateLogger("engine:text"));
        var registered = fonts.RegisterFromPacks(packs.Lookup, SceneView.TickFont);
        Assert.That(registered.Error, Is.Null, "the scene's font is read from a pack");

        // The library refuses to read a font on the thread that draws the frames, which this thread becomes
        // as soon as the host opens one (design section 4.2).
        new ThreadOfItsOwn(() => fonts.Load()).Join();
        Assert.That(fonts.TryFace(registered.Font, out var face), Is.True, "the font was read");
        var glyphs = new GlyphSupply(
            new GlyphAtlas(AtlasPageSize, pageCount: 1, padding: 1), fonts, GlyphPixelsPerFrame,
            log.CreateLogger("engine:text"));
        return new SceneLook(materials, glyphs, registered.Font, face!);
    }

    private static void Publish(PublicationHandover<PublishedSceneFigure> handover, long tick, float east, float north, long tint)
    {
        var rows = handover.RowsToFill();
        rows[0] = new PublishedSceneFigure { Entity = EntityId.Parse("0#1"), East = east, North = north, Kind = 0, Tint = tint };
        rows[1] = new PublishedSceneFigure
        {
            Entity = EntityId.Parse("1#1"),
            East = east + SampleSceneModule.DefaultFigures,
            North = north,
            Kind = 1,
            Tint = tint,
        };
        handover.Publish(tick, rows.Length);
    }

    private static FrameReport DrawUntilUploaded(GameHost host, int sprites, int ground)
    {
        var waited = System.Diagnostics.Stopwatch.StartNew();
        FrameReport report;
        do
        {
            report = host.NextFrame(SampleSceneBackground);
        }
        while ((report.SpritesDrawn < sprites || report.MeshInstancesDrawn < ground)
            && report.TexturesFailed == 0
            && waited.Elapsed < LongestUploadWait);

        return report;
    }

    /// <summary>
    /// Tall enough that the tick's text has a band of its own below the figures and the ground they stand
    /// on, so what the text drew can be read back without anything else in those rows.
    /// </summary>
    private static int TallEnoughForTheTick => 48;

    /// <summary>The rows the tick's text is drawn in: everything below the ground under a figure at north 0.</summary>
    private static int FirstRowOfTheTick => SceneView.FigurePixels * 2;

    /// <summary>Both tick tests publish the same scene, so a frame with all of it in holds two of each thing.</summary>
    private static int FiguresTheTickTestsPublish => 2;

    /// <summary>Room for a font file of any size a pack here ships; the sample's is far smaller.</summary>
    private static int LargestFontBytes => 1 << 20;

    /// <summary>One atlas page, wide enough for the digits of a tick at the size the scene draws them.</summary>
    private static int AtlasPageSize => 256;

    /// <summary>Enough coverage for every digit in one go, so a glyph never waits more than a frame.</summary>
    private static int GlyphPixelsPerFrame => 4096;

    /// <summary>
    /// Draws until the glyphs the frame asked for have been rasterized, sent and drawn, rasterizing and
    /// sending between frames where a game's loading thread would, and answers the picture.
    /// </summary>
    private static byte[] DrawUntilTheTickIsOnScreen(GameHost host, SceneView view)
    {
        var waited = System.Diagnostics.Stopwatch.StartNew();
        do
        {
            var frame = host.NextFrame(SampleSceneBackground);
            var report = view.TextReport;
            // The figures' picture and the ground's geometry are uploaded in the background, as the glyph
            // pages are, and on a loaded PC the text can reach the picture first. A frame that holds the
            // tick is not yet a frame that holds the scene, so both are waited for before pixels are read.
            if (report.GlyphsDrawn > 0 && report.GlyphsPending == 0 && report.PagesWaitingForTheGpu == 0
                && frame.MeshInstancesDrawn == FiguresTheTickTestsPublish
                && frame.SpritesDrawn - report.GlyphsDrawn == FiguresTheTickTestsPublish)
            {
                host.NextFrame(SampleSceneBackground);
                return Pixels(host);
            }

            new ThreadOfItsOwn(() => view.SendGlyphsToTheGpu()).Join();
        }
        while (waited.Elapsed < LongestUploadWait);

        Assert.Fail("The tick's glyphs never reached the picture.");
        return [];
    }

    /// <summary>How many pixels of the tick's band the text changed, which is what a reader of it sees.</summary>
    private static int InkOfTheTick(byte[] pixels)
    {
        var ink = 0;
        for (var y = FirstRowOfTheTick; y < TallEnoughForTheTick; y++)
        {
            ink += InkOfRow(pixels, y);
        }

        return ink;
    }

    /// <summary>How many rows of the tick's band the text reached, which is how tall what a reader sees is.</summary>
    private static int RowsTheTickInks(byte[] pixels)
    {
        var rows = 0;
        for (var y = FirstRowOfTheTick; y < TallEnoughForTheTick; y++)
        {
            rows += InkOfRow(pixels, y) > 0 ? 1 : 0;
        }

        return rows;
    }

    private static int InkOfRow(byte[] pixels, int y)
    {
        var ink = 0;
        for (var x = 0; x < 32; x++)
        {
            ink += PixelAt(pixels, x, y) == SampleSceneBackground ? 0 : 1;
        }

        return ink;
    }

    private static byte[] TheTickBand(byte[] pixels) =>
        pixels[(FirstRowOfTheTick * 32 * 4)..(TallEnoughForTheTick * 32 * 4)];

    private static byte[] Pixels(GameHost host)
    {
        var (width, height) = host.Size;
        var pixels = new byte[width * height * 4];
        host.ReadPixels(pixels);
        return pixels;
    }

    private static Rgba PixelAt(byte[] pixels, int x, int y)
    {
        var at = ((y * 32) + x) * 4;
        return new Rgba(pixels[at], pixels[at + 1], pixels[at + 2], pixels[at + 3]);
    }
}
