// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using System.Diagnostics;
using Economicon.Content;
using Economicon.Core;
using Economicon.Core.Jobs;
using Economicon.Host;
using Economicon.Net;
using Economicon.Render;
using Economicon.Session;
using Economicon.Sim;
using Economicon.UI;
using SampleBasePack;
using SampleScene.Presentation;

namespace SampleScene.Run;

/// <summary>
/// The sample game, composed the way a game's own executable composes one: the packs beside the program, a
/// world holding the sample's scene module, a session the sim advances through, and a host whose view draws
/// the figures the scene publishes as sprites out of those packs. One composition serves both ways of running
/// it: a window the owner watches, and a picture written to a file.
/// </summary>
internal static class SampleSceneRun
{
    /// <summary>Room for a font file of any size a pack beside this program ships.</summary>
    public const int LargestFontBytes = 1 << 20;

    /// <summary>How wide and tall one page of the glyph atlas is, in pixels: enough for the tick's digits.</summary>
    public const int AtlasPageSize = 256;

    /// <summary>How much glyph coverage one pass may rasterize, in pixels: every digit of a tick in one go.</summary>
    public const int GlyphPixelsPerFrame = 4096;

    // A picture read back off the GPU is red, green, blue and the transparency the frame left behind.
    private const int BytesAPixel = 4;

    // What the three packs call themselves, which is how a load order names them.
    private const string SamplePackId = "sample";
    private const string SceneLookPackId = "sample.scene";
    private const string DataModId = "sample.mod";

    /// <summary>What the picture is painted over where no figure stands.</summary>
    public static Rgba Background => new(12, 12, 12, 255);

    /// <summary>What the owner sees in the title bar of a windowed run.</summary>
    public static string WindowTitle => "Economicon sample scene";

    /// <summary>
    /// Where the program's content sits: beside the program itself, never relative to the folder it was
    /// started from, so a run from anywhere finds the same packs.
    /// </summary>
    public static string ContentRoot => Path.Combine(AppContext.BaseDirectory, "samples", "SampleBasePack", "pack");

    /// <summary>
    /// The packs a run loads, in load order: the sample's own, then the one holding the look of the scene,
    /// which patches nothing of the first and only says how the ground under a figure is drawn. A modded run
    /// loads the sample's data mod last, so what it changes lands over both.
    /// </summary>
    public static ImmutableArray<string> ContentRootsFor(bool modded) =>
        modded
            ? [ContentRoot, SceneLookPack, DataMod]
            : [ContentRoot, SceneLookPack];

    private static string SceneLookPack => Path.Combine(AppContext.BaseDirectory, "samples", "SampleScenePack");

    private static string DataMod => Path.Combine(AppContext.BaseDirectory, "samples", "SampleDataMod", "pack");

    /// <summary>
    /// The order a run loads its packs in. Dependencies alone leave the mod and the look of the scene equal,
    /// and a run that asked for the mod wants what the mod replaces, so the mod is named last of all.
    /// </summary>
    private static ImmutableArray<string> LoadOrderFor(bool modded) =>
        modded
            ? [SamplePackId, SceneLookPackId, DataModId]
            : [SamplePackId, SceneLookPackId];

    /// <summary>
    /// Runs the sample as <paramref name="arguments"/> asks for and says what it drew. It draws at least
    /// <paramref name="frames"/> frames and on until the scene has reached the GPU at the tick that was asked
    /// for or <paramref name="longestWait"/> has passed, so a report of no figures means the picture never
    /// arrived and not that the frame was early. A windowed run then draws on until the window is closed; a
    /// capture writes its picture, but only once the whole scene is in it.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">Fewer than one frame.</exception>
    /// <exception cref="InvalidOperationException">The packs beside the program could not be loaded.</exception>
    public static SampleSceneReport Draw(SampleSceneArguments arguments, int frames, TimeSpan longestWait)
    {
        ArgumentNullException.ThrowIfNull(arguments);
        ArgumentOutOfRangeException.ThrowIfLessThan(frames, 1);
        using var log = new JsonLinesLog(Stream.Null, 0, Microsoft.Extensions.Logging.LogLevel.Information);
        using var metrics = new MetricSampler(8);
        var roots = ContentRootsFor(arguments.Modded);
        using var packs = PackSet.Open(roots, playerOrder: LoadOrderFor(arguments.Modded));
        if (!packs.Ok)
        {
            throw new InvalidOperationException(
                $"The sample's packs under '{string.Join("', '", roots)}' could not be loaded: "
                + string.Join("; ", packs.Errors.Select(error => error.Message)));
        }

        var view = new SceneView(
            SampleSceneModule.DefaultFigures,
            PublicationHandover<PublishedSceneFigure>.MinimumBufferCount,
            TheLookOfTheScene(packs, log));
        var windowed = arguments.Capture is null;
        using var host = new GameHost(
            log,
            new RendererSettings(
                FramesInFlight: 2,
                SpritesPerFrame: SampleSceneModule.DefaultFigures + SceneView.MostTickCharacters,
                RendererSettings.DefaultUploadBytesPerFrame),
            arguments.Width,
            arguments.Height,
            windowTitle: windowed ? WindowTitle : null,
            visible: windowed,
            art: new PackArt(packs.Lookup).Open);

        // After the host, so it stops before the renderer whose atlas pages its passes write to goes.
        using var loading = new SceneLoadingThread(() => view.SendGlyphsToTheGpu());
        host.StartSimulation(1, 16, 128, jobs => Start(host, view, log, metrics, jobs, arguments.Seed));
        var frame = DrawUntilDrawn(host, view, loading, frames, arguments.Tick, longestWait);
        if (windowed)
        {
            frame = DrawUntilClosed(host, loading, frame);
        }

        var report = ReportOf(arguments, packs, frames, frame, view);
        if (arguments.Capture is { } file && report.Complete)
        {
            Save(host, file, arguments.Width, arguments.Height);
        }

        return report;
    }

    private static SampleSceneReport ReportOf(
        SampleSceneArguments arguments, PackSet packs, int frames, FrameReport frame, SceneView view) =>
        new(ContentRoot,
            [.. packs.Packs.Select(pack => pack.Manifest.Id)],
            arguments.Variant,
            arguments.Seed,
            arguments.Width,
            arguments.Height,
            frames,
            arguments.Tick,
            view.ShownTick,
            frame.SpritesDrawn,
            frame.SpritesSkipped,
            FiguresDrawn(frame, view),
            view.TextReport.GlyphsDrawn,
            view.TextReport.GlyphsPending);

    // The view is opened where the world is built, on the thread that owns it, which is where a module's own
    // connect hook runs: the subscription has to be in place before the world's first publish.
    private static SessionPort Start(
        GameHost host, SceneView view, JsonLinesLog log, MetricSampler metrics, JobScheduler jobs, int seed)
    {
        var world = new WorldBuilder([new SampleSceneModule()])
        {
            // A line names a seed as a whole number; the world takes the whole range, of which that is part.
            Seed = new WorldSeed((ulong)seed),
            Time = TimeProvider.System,
            Log = log,
            Metrics = metrics,
            Jobs = jobs,
            Profiler = new Profiler(TimeProvider.System, 8),
            ChunkSize = 16,
            MaximumLiveEntityIds = SampleSceneModule.DefaultFigures,
            TimedTickCapacity = 1,
        }.Build();
        view.Open(host, world);
        var network = new LoopbackNetwork(
            1, PlaySessionBuilder.DefaultMessageByteLimit, LoopbackNetwork.DefaultInboxByteCapacity);
        var session = new PlaySessionBuilder(world, network.PeerAt(0))
        {
            SlotCount = 1,
            TurnDelay = 1,
            CommandTypes = [SampleSceneModule.Recolour],
        }.Build();
        return new SessionPort(session.TryAdvance, session.Submit, () => session.Tick);
    }

    // Reads the look of the scene out of the packs, as any game reads its content: the defs are bound and
    // checked here, on the thread that opened the packs, and the table a frame resolves a material from comes
    // out of that. The pictures a def names are asked for later, on the view's first frame; the font file is
    // read now, because the layout cannot measure the tick without the face it gives.
    private static SceneLook TheLookOfTheScene(PackSet packs, JsonLinesLog log)
    {
        IModule[] modules = [new EngineDefsModule(), new SampleModule(), new SampleLookModule()];
        var materials = new PackMaterials();
        var load = ContentLoad.Of(packs, ModuleDefTypes.Of(modules), ModuleRuleValues.Of(modules), materials.Load);
        if (!load.Ok)
        {
            throw new InvalidOperationException(
                "The look of the sample's scene could not be read: "
                + string.Join("; ", load.Errors.Select(error => error.Message)));
        }

        var fonts = new FontLibrary(TrueTypeFonts.Read, LargestFontBytes, log.CreateLogger("engine:text"));
        var registered = fonts.RegisterFromPacks(packs.Lookup, SceneView.TickFont);
        if (registered.Error is { } error)
        {
            throw new InvalidOperationException($"The sample's font could not be found in its packs: {error}.");
        }

        SceneLoadingThread.Once(() => fonts.Load());
        if (!fonts.TryFace(registered.Font, out var face))
        {
            throw new InvalidOperationException("The sample's font was registered but never read.");
        }

        return new SceneLook(
            materials,
            new GlyphSupply(
                new GlyphAtlas(AtlasPageSize, pageCount: 1, padding: 1),
                fonts,
                GlyphPixelsPerFrame,
                log.CreateLogger("engine:text")),
            registered.Font,
            face);
    }

    private static FrameReport DrawUntilDrawn(
        GameHost host, SceneView view, SceneLoadingThread loading, int frames, long tick, TimeSpan longestWait)
    {
        var waited = Stopwatch.StartNew();
        FrameReport report;
        var drawn = 0;
        do
        {
            report = host.NextFrame(Background);
            drawn++;

            // The frame asks for the glyphs it could not draw and goes on; the next frames draw them once
            // the thread that rasterizes them has caught up.
            loading.Wake();
        }
        while ((drawn < frames
                || view.ShownTick is not { } shown
                || shown < tick
                || FiguresDrawn(report, view) < SampleSceneModule.DefaultFigures
                || !TheTickIsDrawn(view))
            && report.TexturesFailed == 0
            && loading.Failure is null
            && !host.StopRequested
            && waited.Elapsed < longestWait);

        if (loading.Failure is { } failure)
        {
            throw new InvalidOperationException("The sample's glyphs could not be sent to the GPU.", failure);
        }

        return report;
    }

    // A windowed run draws on until the window is closed. NextFrame pumps the events, so closing and resizing
    // are the host's own lifetime handling and nothing this program repeats.
    private static FrameReport DrawUntilClosed(GameHost host, SceneLoadingThread loading, FrameReport drawn)
    {
        while (!host.StopRequested)
        {
            drawn = host.NextFrame(Background);
            loading.Wake();
        }

        return drawn;
    }

    // The picture the frames drew, read back off the GPU and written where the run was asked to put it. The
    // buffer is as large as the picture, which is why a capture is the last thing a run does and never part
    // of the frames it drew: nothing here runs on the frame path.
    private static void Save(GameHost host, string file, int width, int height)
    {
        var pixels = new byte[width * height * BytesAPixel];
        host.ReadPixels(pixels);
        if (Path.GetDirectoryName(Path.GetFullPath(file)) is { Length: > 0 } folder)
        {
            Directory.CreateDirectory(folder);
        }

        using var destination = File.Create(file);
        new PngEncoder().WriteRgba(destination, width, height, pixels);
    }

    // The glyphs of the tick go through the same sprite pass as the figures, so one frame count holds both:
    // a frame that drew the tick over a scene whose figures have not arrived is early, not done.
    private static int FiguresDrawn(FrameReport report, SceneView view) =>
        report.SpritesDrawn - view.TextReport.GlyphsDrawn;

    // Every glyph the tick asked for is in the atlas and the pages holding them are on the GPU, so what the
    // picture shows is the text and not a frame that was early.
    private static bool TheTickIsDrawn(SceneView view) =>
        view.TextReport.GlyphsDrawn > 0
        && view.TextReport.GlyphsPending == 0
        && view.TextReport.PagesWaitingForTheGpu == 0;
}
