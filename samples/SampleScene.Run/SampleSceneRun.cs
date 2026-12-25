// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using System.Diagnostics;
using Economicon.Content;
using Economicon.Core;
using Economicon.Core.Jobs;
using Economicon.Host;
using Economicon.DrivenHost;
using Economicon.Net;
using Economicon.Platform;
using Economicon.Render;
using Economicon.Session;
using Economicon.Sim;
using Economicon.UI;
using SampleBasePack;
using SampleScene.Presentation;
#if ECONOMICON_DEVELOPMENT_TOOLS
using Economicon.DevTools;
#endif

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

    // The report a capture leaves beside its picture, under the picture's own name.
    private const string ReportExtension = ".json";

    // What the packs call themselves, which is how a load order names them.
    private const string SamplePackId = "sample";
    private const string SceneLookPackId = "sample.scene";
    private const string DataModId = "sample.mod";
    private const string SceneModId = "sample.scene.mod";

    /// <summary>What the picture is painted over where no figure stands.</summary>
    public static Rgba Background => new(12, 12, 12, 255);

    /// <summary>What the owner sees in the title bar of a windowed run.</summary>
    public static string WindowTitle => "Economicon sample scene";

    /// <summary>
    /// Where the program's content sits: beside the program itself, never relative to the folder it was
    /// started from, so a run from anywhere finds the same packs.
    /// </summary>
    public static string BesideTheProgram => Path.Combine(AppContext.BaseDirectory, "samples");

    /// <summary>
    /// The packs a run loads, in load order: the sample's own, then the one holding the look of the scene,
    /// which patches nothing of the first and only says how the ground under a figure is drawn. A modded run
    /// loads the sample's data mod last, so what it changes lands over both. The mod comes in two folders
    /// because the scene's look does: each half changes the defs and files of the pack beside it.
    /// </summary>
    private static ImmutableArray<string> ContentRootsFor(bool modded, string content)
    {
        var sceneLook = Path.Combine(content, "SampleScenePack");
        return modded
            ? [
                ContentRootOf(content), sceneLook, Path.Combine(content, "SampleDataMod", "pack"),
                Path.Combine(content, "SampleSceneModPack"), .. ThePacksTheToolsAdd,
            ]
            : [ContentRootOf(content), sceneLook, .. ThePacksTheToolsAdd];
    }

    /// <summary>
    /// The pack folders the development tools bring with them, which is nothing at all in a release build of
    /// the program: it composes no tools, so it has no pack of theirs to read.
    /// </summary>
    private static ImmutableArray<string> ThePacksTheToolsAdd =>
#if ECONOMICON_DEVELOPMENT_TOOLS
        DevelopmentToolsOverTheScene.ThePacksItAdds;
#else
        [];
#endif

    /// <inheritdoc cref="ThePacksTheToolsAdd"/>
    private static ImmutableArray<string> ThePackIdsTheToolsAdd =>
#if ECONOMICON_DEVELOPMENT_TOOLS
        DevelopmentToolsOverTheScene.ThePackIdsItAdds;
#else
        [];
#endif

    /// <summary>
    /// The def types the tools' own packs are read against, which a release build of the program needs none
    /// of: whoever draws a pack's screens is who registers the types they are written in.
    /// </summary>
    private static ImmutableArray<IModule> TheToolsDefTypes =>
#if ECONOMICON_DEVELOPMENT_TOOLS
        [DevelopmentToolsOverTheScene.TheDefTypesItNeeds];
#else
        [];
#endif

    private static string ContentRootOf(string content) => Path.Combine(content, "SampleBasePack", "pack");

    /// <summary>
    /// The order a run loads its packs in. Dependencies alone leave the mod and the look of the scene equal,
    /// and a run that asked for the mod wants what the mod replaces, so the mod is named last of all.
    /// </summary>
    private static ImmutableArray<string> LoadOrderFor(bool modded) =>
        modded
            ? [SamplePackId, SceneLookPackId, DataModId, SceneModId, .. ThePackIdsTheToolsAdd]
            : [SamplePackId, SceneLookPackId, .. ThePackIdsTheToolsAdd];

    /// <summary>
    /// Runs the sample as <paramref name="arguments"/> asks for and says what it drew. It draws at least
    /// <paramref name="frames"/> frames and on until the scene has every resource it is drawn with and shows
    /// the tick that was asked for, giving up after <paramref name="longestWait"/>. A windowed run then draws
    /// on until the window is closed. A capture is given a clock of its own, so the simulation stops on the
    /// tick it asked for, and keeps the frame drawn after the scene was ready: two runs of the same seed and
    /// tick therefore write the same picture. The packs come out of <paramref name="content"/>.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">Fewer than one frame.</exception>
    /// <exception cref="InvalidOperationException">
    /// The packs in that folder could not be loaded, the glyphs could not be sent to the GPU, or a
    /// capture's scene was not ready in time, in which case the message names what was unfinished or failed.
    /// </exception>
    public static SampleSceneReport Draw(
        SampleSceneArguments arguments, int frames, TimeSpan longestWait, TextWriter error, string content)
    {
        RefuseWhatNoRunCanDraw(arguments, frames, error);
        using var log = new JsonLinesLog(Stream.Null, 0, Microsoft.Extensions.Logging.LogLevel.Information);
        using var metrics = new MetricSampler(8);
        using var packs = OpenPacks(arguments.Modded, content);
        using var host = TheHost(log, arguments, packs, windowed: arguments.Capture is null);
        var (screens, themes) = TheInterfaceThisBuildDraws();

        // After the host, whose bindings the packs' binding defs are read into: which key and which button
        // the scene answers is the packs' business, so the content load is what tells the host.
        var view = new SceneView(
            SampleSceneModule.DefaultFigures,
            PublicationHandover<PublishedSceneFigure>.MinimumBufferCount,
            TheLookOfTheScene(packs, log, host.Bindings, screens, themes));
#if ECONOMICON_DEVELOPMENT_TOOLS

        // After the scene's view, so the tools' widgets are drawn over its figures, and before the loading
        // thread, whose passes carry their glyphs to the GPU beside the scene's.
        using var tools = DevelopmentToolsOverTheScene.Over(host, packs, log, screens, themes);
        using var loading = new SceneLoadingThread(
            () => _ = view.SendGlyphsToTheGpu() + tools.SendGlyphsToTheGpu());
#else
        // After the host, so it stops before the renderer whose atlas pages its passes write to goes.
        using var loading = new SceneLoadingThread(() => view.SendGlyphsToTheGpu());
#endif
        var clock = TheClockOf(arguments);
#if ECONOMICON_DEVELOPMENT_TOOLS
        StartTheSimulationUnderTheTools(host, view, log, metrics, arguments.Seed, clock, tools);
#else
        StartTheSimulation(host, view, log, metrics, arguments.Seed, clock);
#endif
        var frame = DrawUntilTheSceneIsReady(host, view, loading, frames, arguments.Tick, longestWait);
#if ECONOMICON_DEVELOPMENT_TOOLS
        if (arguments.OpenTheTools)
        {
            frame = OpenTheToolsAndDrawUntilTheyAre(host, tools, loading, longestWait);
        }

        var drawn = tools.Drawn;
        var tunables = tools.TunablesListed;
#else
        var drawn = default(ToolsDrawn);
        string? tunables = null;
#endif
        frame = TheFrameTheRunEndsOn(host, view, loading, arguments, error, clock, frame, longestWait);
        var report = ReportOf(
            arguments, content, packs, frames, frame, view, host, TheToolsAreBuilt, drawn, tunables);
        WriteThePictureOfACompleteRun(host, arguments, report);
        return report;
    }

    /// <summary>
    /// How many sprites one frame of the development tools may put on the GPU on top of the scene's own,
    /// which is none at all in a release build of the program.
    /// </summary>
    private static int MostSpritesTheToolsDraw =>
#if ECONOMICON_DEVELOPMENT_TOOLS
        DevelopmentToolsOverTheScene.MostSpritesAFrame;
#else
        0;
#endif

    /// <summary>
    /// Whether this build of the program composed the development tools at all, which is what its report
    /// says of itself: false is a release build of it, holding neither their assembly nor their pack.
    /// </summary>
    internal static bool TheToolsAreBuilt =>
#if ECONOMICON_DEVELOPMENT_TOOLS
        true;
#else
        false;
#endif

    /// <summary>
    /// The screens and the theme of whatever this build draws on the engine's own interface. A release build
    /// of the program publishes none into them: no pack of its load order declares a screen, there being no
    /// development tools to draw.
    /// </summary>
    private static (ScreenLibrary Screens, ThemeLibrary Themes) TheInterfaceThisBuildDraws()
    {
        var views = new ViewModelTypes();
#if ECONOMICON_DEVELOPMENT_TOOLS
        DevelopmentToolsOverTheScene.RegisterTheViewModel(views);
#endif
        return (new ScreenLibrary(new WidgetTypes(), views), new ThemeLibrary());
    }

    // The simulation the frames draw from, and the one command the scene has: the recolour goes on the
    // action the packs bound, so pressing that key plays the sample the way a game would, in a window or on
    // the one frame a capture presses it for.
#if ECONOMICON_DEVELOPMENT_TOOLS

    // The simulation started with the tools over it: the panel reads what the world registered while it is
    // being built, the host's own actions take the panel's sets once the simulation is running, and the
    // tools' widgets are drawn over the scene's view, which the start is what opens.
    private static void StartTheSimulationUnderTheTools(
        GameHost host,
        SceneView view,
        JsonLinesLog log,
        MetricSampler metrics,
        int seed,
        CaptureClock? clock,
        DevelopmentToolsOverTheScene tools)
    {
        StartTheSimulation(host, view, log, metrics, seed, clock, tools.ReadTheTunablesOf);
        tools.TakeChangesFrom(host.Commands);
        tools.DrawOverWhateverIsShowing(host);
    }
#endif

    private static void StartTheSimulation(
        GameHost host,
        SceneView view,
        JsonLinesLog log,
        MetricSampler metrics,
        int seed,
        CaptureClock? clock,
        Action<World>? readTheWorld = null)
    {
        host.StartSimulation(
            1, 16, 128, jobs => Start(host, view, log, metrics, jobs, seed, clock, readTheWorld), clock);
        SceneView.MapTheRecolour(host.Commands);
    }

    // The picture the line asked for, written only for a run that drew the whole scene, so nothing that
    // failed to render is ever read as a scene that happened to be empty.
    private static void WriteThePictureOfACompleteRun(
        GameHost host, SampleSceneArguments arguments, SampleSceneReport report)
    {
        if (arguments.Capture is { } file && report.Complete)
        {
            Write(host, file, arguments, report);
        }
    }

    // A capture and a controlled run are both taken at one named tick: the clock stops the simulation on it,
    // so a client reaches a run that is where its line said and goes nowhere until it is driven. A windowed
    // run has no clock of its own and runs on the host's.
    private static CaptureClock? TheClockOf(SampleSceneArguments arguments) =>
        arguments.Capture is null && arguments.Control is null ? null : new CaptureClock(arguments.Tick);

    // The frame whose report the run answers with, which is the last one of whichever way it was run: a
    // window drawing until it is closed, a serve handed to a client, or the one frame a capture keeps.
    private static FrameReport TheFrameTheRunEndsOn(
        GameHost host,
        SceneView view,
        SceneLoadingThread loading,
        SampleSceneArguments arguments,
        TextWriter error,
        CaptureClock? clock,
        FrameReport frame,
        TimeSpan longestWait) =>
        clock is not { } held
            ? DrawUntilClosed(host, loading, frame)
            : arguments.Control is { } runFolder
                ? ServeUntilStopped(
                    host, view, loading, runFolder, error, frame, longestWait, held, arguments.Press)
                : TheCapturedFrame(host, view, loading, held, frame, arguments, longestWait);

    // What is wrong with the run itself, before a device or a world is spent on it.
    private static void RefuseWhatNoRunCanDraw(
        SampleSceneArguments arguments, int frames, TextWriter error)
    {
        ArgumentNullException.ThrowIfNull(arguments);
        ArgumentNullException.ThrowIfNull(error);
        ArgumentOutOfRangeException.ThrowIfLessThan(frames, 1);
        if (arguments.Capture is { } destination)
        {
            RefuseADestinationItCannotWrite(destination);
        }
    }

    // A run spends a device, a simulation and a few seconds before it has a picture to write, so a destination
    // it can already tell it cannot write is refused before any of that, with no frame drawn and nothing
    // touched on disk. What only the write itself can discover is reported there instead (Program).
    private static void RefuseADestinationItCannotWrite(string file)
    {
        var full = Path.GetFullPath(file);
        if (Directory.Exists(full))
        {
            throw new InvalidOperationException(
                $"The sample cannot write its picture to '{file}': that path is a folder.");
        }

        if (File.Exists(full) && (File.GetAttributes(full) & FileAttributes.ReadOnly) != FileAttributes.None)
        {
            throw new InvalidOperationException(
                $"The sample cannot write its picture to '{file}': that file is read-only.");
        }
    }

    // The host a run draws through: a window of the size that was asked for when one was, and an invisible
    // one of that size when a picture was, so both draw the same frame through the same renderer.
    private static GameHost TheHost(
        JsonLinesLog log, SampleSceneArguments arguments, PackSet packs, bool windowed) =>
        new(
            log,
            new RendererSettings(
                FramesInFlight: 2,
                SpritesPerFrame:
                    SampleSceneModule.DefaultFigures + SceneView.MostTickCharacters + SceneView.MostMarkers
                    + MostSpritesTheToolsDraw,
                RendererSettings.DefaultUploadBytesPerFrame),
            arguments.Width,
            arguments.Height,
            windowTitle: windowed ? WindowTitle : null,
            visible: arguments.Window,
            art: new PackArt(packs.Lookup).Open);

    // The packs the run draws from, or a failure naming where they were looked for and what was wrong with
    // them: nothing else the run does makes sense without its content.
    private static PackSet OpenPacks(bool modded, string content)
    {
        var roots = ContentRootsFor(modded, content);
        var packs = PackSet.Open(roots, playerOrder: LoadOrderFor(modded));
        if (packs.Ok)
        {
            return packs;
        }

        var errors = string.Join("; ", packs.Errors.Select(error => error.Message));
        packs.Dispose();
        throw new InvalidOperationException(
            $"The sample's packs under '{string.Join("', '", roots)}' could not be loaded: {errors}");
    }

    private static SampleSceneReport ReportOf(
        SampleSceneArguments arguments,
        string content,
        PackSet packs,
        int frames,
        FrameReport frame,
        SceneView view,
        GameHost host,
        bool developmentTools,
        ToolsDrawn toolsDrawn,
        string? tunablesListed) =>
        new(ContentRootOf(content),
            [.. packs.Packs.Select(pack => pack.Manifest.Id)],
            arguments.Variant,
            arguments.Seed,
            arguments.Capture,
            arguments.Width,
            arguments.Height,
            frames,
            arguments.Tick,
            view.ShownTick,
            frame.SpritesDrawn,
            frame.SpritesSkipped,
            FiguresDrawn(frame),
            view.TextReport.GlyphsDrawn,
            view.TextReport.GlyphsPending,
            developmentTools,
            toolsDrawn,
            tunablesListed,
            host.GpuBackend,
            host.Report.ToJson());

    // The view is opened where the world is built, on the thread that owns it, which is where a module's own
    // connect hook runs: the subscription has to be in place before the world's first publish.
    private static SessionPort Start(
        GameHost host,
        SceneView view,
        JsonLinesLog log,
        MetricSampler metrics,
        JobScheduler jobs,
        int seed,
        CaptureClock? clock,
        Action<World>? readTheWorld)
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

        // Here, on the thread that built the world and before the thread that advances it exists: whatever
        // else reads what the world registered - the tools' tunables panel - reads it while nothing is
        // running, because the frame thread may not read a world another thread is advancing.
        readTheWorld?.Invoke(world);
        var network = new LoopbackNetwork(
            1, PlaySessionBuilder.DefaultMessageByteLimit, LoopbackNetwork.DefaultInboxByteCapacity);
        var session = new PlaySessionBuilder(world, network.PeerAt(0))
        {
            SlotCount = 1,
            TurnDelay = 1,
            CommandTypes = [SampleSceneModule.Recolour, new NamespacedId(Tunables.CommandType)],
        }.Build();
        // Here, and not after the simulation has started: this runs on the thread that starts it, before the
        // thread that reads the clock exists, so the session the clock follows is in place before its first
        // tick and neither thread shares it with the other.
        clock?.Follows(() => session.Tick);
        return new SessionPort(session.TryAdvance, session.Submit, () => session.Tick, world.StateHashNow);
    }

    // Reads the look of the scene out of the packs, as any game reads its content: the defs are bound and
    // checked here, on the thread that opened the packs, and the table a frame resolves a material from comes
    // out of that. The pictures a def names are asked for later, on the view's first frame; the font file is
    // read now, because the layout cannot measure the tick without the face it gives.
    private static SceneLook TheLookOfTheScene(
        PackSet packs, JsonLinesLog log, InputBindings bindings, ScreenLibrary screens, ThemeLibrary themes)
    {
        IModule[] modules =
            [new EngineDefsModule(), new SampleModule(), new SampleLookModule(), .. TheToolsDefTypes];
        var materials = new PackMaterials();
        var load = ContentLoad.Of(
            packs,
            ModuleDefTypes.Of(modules),
            ModuleRuleValues.Of(modules),
            materials.Load,
            bindings.Load,
            themes.Load,
            screens.Load);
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

    // The frame a capture keeps: the one after the scene was ready, not the frame that made it ready. A glyph
    // added to a settled atlas page is drawn from it straight away, so that page's write can reach the GPU
    // after the draws that sampled it; this frame's draws are submitted behind every write the frames before
    // it asked for, which is what makes the picture the same every run.
    private static FrameReport TheCapturedFrame(
        GameHost host,
        SceneView view,
        SceneLoadingThread loading,
        CaptureClock clock,
        FrameReport frame,
        SampleSceneArguments arguments,
        TimeSpan longestWait)
    {
        if (WhatTheSceneIsMissing(view, frame, arguments.Tick) is { Length: > 0 } missing)
        {
            throw new InvalidOperationException(
                $"The sample's scene was not ready to be captured within {longestWait}: {missing}.");
        }

        if (arguments.Press)
        {
            DrawUntilTheBoundKeysCommandHasRun(host, view, loading, clock, longestWait);
            PressTheBoundKey(host);
        }

        var captured = host.NextFrame(Background);

        // The picture is read off the GPU after this frame, so the capture waits for that frame to finish
        // and its report describes a finished frame: the same frame the picture came from, and, when a press
        // was answered in it, how long the whole answer from the key to the finished picture took.
        host.WaitForFrame();
        return captured;
    }

    // Presses the bound key, lets the simulation run on to the tick its command was scheduled for, and draws
    // the scene that tick published, so the picture a press is asked for shows what the press did and not
    // only the mark of the press. Which tick that is can be known only after a frame has pumped the press,
    // because the view turns the action into the command there and the simulation answers with the tick it
    // scheduled it for. The key is then pressed again for the captured frame: an action is pressed for the
    // one frame its key arrived in, so one press cannot both be marked and have been ticked in the same
    // picture.
    private static void DrawUntilTheBoundKeysCommandHasRun(
        GameHost host, SceneView view, SceneLoadingThread loading, CaptureClock clock, TimeSpan longestWait)
    {
        var key = TheBoundKey(host);
        host.Injection.PressKey(key);
        var waited = Stopwatch.StartNew();
        long scheduled;
        while (!host.TryReadTarget(out scheduled) && waited.Elapsed < longestWait && !host.StopRequested)
        {
            host.NextFrame(Background);
            loading.Wake();
        }

        if (scheduled < 0)
        {
            throw new InvalidOperationException(
                $"The key the packs bound was pressed, but no tick was scheduled for its command within {longestWait}.");
        }

        // Let go of the key, and let the frames below pump that: the press the captured frame makes has to be
        // a key arriving again, and an action is not pressed by a key the scene has held down all along.
        host.Injection.ReleaseKey(key);
        clock.RunOnTo(scheduled);
        var frame = DrawUntilTheSceneIsReady(host, view, loading, frames: 1, scheduled, longestWait);
        if (WhatTheSceneIsMissing(view, frame, scheduled) is { Length: > 0 } missing)
        {
            throw new InvalidOperationException(
                $"The scene never reached tick {scheduled}, which the pressed key's command was scheduled for, "
                + $"within {longestWait}: {missing}.");
        }
    }

    // The key the packs bound, pressed just before the captured frame is begun, so that frame pumps the
    // press, marks it and answers it in the picture. Asking the bindings rather than naming a key here keeps
    // the program following the data: a mod that rebinds the recolour moves this press with it.
    private static void PressTheBoundKey(GameHost host) => host.Injection.PressKey(TheBoundKey(host));

    private static Key TheBoundKey(GameHost host) =>
        host.Bindings.TryKey(SampleSceneModule.Recolour, out var key)
            ? key
            : throw new InvalidOperationException(
                $"No loaded pack binds a key to {SampleSceneModule.Recolour}, so there is none to press.");

    // The picture, and the report beside it under the picture's own name, so a run leaves the two together
    // however it was started while stdout still carries the report for whoever watches the program itself.
    // Both are read off the GPU and written here, after the last frame, and never on the frame path.
    private static void Write(GameHost host, string file, SampleSceneArguments arguments, SampleSceneReport report)
    {
        Save(host, file, arguments.Width, arguments.Height);
        File.WriteAllText(Path.ChangeExtension(file, ReportExtension), report.ToJson());
    }

    // Draws until the scene has every resource it is drawn with and shows the tick that was asked for. No
    // frame waits for a resource: each draws what has arrived and asks the loading thread for the rest, which
    // is the policy a windowed run keeps too (design section 4.2). The wait is bounded by the clock, and a
    // resource that failed ends it at once rather than after the whole wait.
    private static FrameReport DrawUntilTheSceneIsReady(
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
                || FiguresDrawn(report) < SampleSceneModule.DefaultFigures
                || !view.Readiness.Ready)
            && view.Readiness.Failure is null
            && loading.Failure is null
            && !host.StopRequested
            && waited.Elapsed < longestWait);

        if (loading.Failure is { } failure)
        {
            throw new InvalidOperationException("The sample's glyphs could not be sent to the GPU.", failure);
        }

        return report;
    }

    // What a capture was still waiting for, in the words its failure prints: the resources the frames have
    // not got or could not get, the tick the simulation reached against the one asked for, and the figures
    // that reached the picture. Empty when the scene is there to be captured.
    private static string WhatTheSceneIsMissing(SceneView view, FrameReport frame, long tick)
    {
        var missing = new List<string>(3);
        if (view.Readiness.Unfinished() is { Length: > 0 } unfinished)
        {
            missing.Add(unfinished);
        }

        if (view.ShownTick is not { } shown)
        {
            missing.Add($"no tick had been published, and tick {tick} was asked for");
        }
        else if (shown < tick)
        {
            missing.Add($"the scene showed tick {shown} and not the tick {tick} that was asked for");
        }

        var figures = FiguresDrawn(frame);
        if (figures < SampleSceneModule.DefaultFigures)
        {
            missing.Add($"{figures} of the scene's {SampleSceneModule.DefaultFigures} figures were drawn");
        }

        return string.Join("; ", missing);
    }

    // A controlled run hands its frames to a client. The scene is drawn ready before the serve opens, so the
    // first picture a client asks for shows the whole scene; from there every tick and every picture is the
    // client's to ask for. Each request runs between two frames on this thread, so nothing reads live
    // simulation state and no second loop advances the world.
    private static FrameReport ServeUntilStopped(
        GameHost host,
        SceneView view,
        SceneLoadingThread loading,
        string runFolder,
        TextWriter error,
        FrameReport drawn,
        TimeSpan longestWait,
        CaptureClock clock,
        bool press)
    {
        // A controlled run is handed to its client at the same specification a capture is taken at, the
        // press included: the command the bound key asked for has run and the run is held on its own tick
        // before any client reaches it, so a picture of it is the picture a capture of that line writes.
        if (press)
        {
            DrawUntilTheBoundKeysCommandHasRun(host, view, loading, clock, longestWait);
        }

        var ticks = new DrivenTicks(host, Background, loading.Wake, clock.RunsOnRealTime);
        using var control = HostControl.AskedFor(
            runFolder, folder => HostControl.MethodsFor(ticks, host.RequestStop, folder), error)
            ?? throw new InvalidOperationException($"The sample could not serve control from '{runFolder}'.");
        while (!host.StopRequested && control.Failed is null)
        {
            // Through the run and not the host: a client is told how many frames the run has drawn, and a
            // loop drawing behind its back would leave its own out of that count.
            drawn = ticks.Draw(Background);
            control.RunWhatArrived();
        }

        return control.Failed is null
            ? SettleWhatTheLastFrameAskedFor(host, view, loading, drawn, longestWait)
            : throw new InvalidOperationException(control.Failed);
    }

    // A client can stop a run between the frame that asked a glyph for and the frame that draws it, and the
    // report the run leaves is of the scene it last drew. Those frames are drawn here, after the serve has
    // ended: the world stays where the client left it, no tick runs, and only what was already asked for
    // arrives. Without them a run stopped on a tick whose digits were new reads as a scene it never drew.
    private static FrameReport SettleWhatTheLastFrameAskedFor(
        GameHost host, SceneView view, SceneLoadingThread loading, FrameReport drawn, TimeSpan longestWait)
    {
        var waited = Stopwatch.StartNew();
        while ((view.TextReport.GlyphsPending > 0 || view.TextReport.GlyphsDrawn == 0)
            && view.Readiness.Failure is null
            && loading.Failure is null
            && waited.Elapsed < longestWait)
        {
            drawn = host.NextFrame(Background);
            loading.Wake();
        }

        return drawn;
    }

#if ECONOMICON_DEVELOPMENT_TOOLS
    // Presses the key the tools' own pack binds, pumps the frame that answers it, lets the key go again, and
    // draws on until every glyph the tools asked for is on the GPU and written: a picture of them is a
    // picture of the whole panel and not of the frame their first characters were asked for. The key is
    // asked of the bindings rather than named here, so a pack that rebinds the tools moves this press too.
    private static FrameReport OpenTheToolsAndDrawUntilTheyAre(
        GameHost host,
        DevelopmentToolsOverTheScene tools,
        SceneLoadingThread loading,
        TimeSpan longestWait)
    {
        if (!host.Bindings.TryKey(DevelopmentTools.OpenAction, out var key))
        {
            throw new InvalidOperationException(
                $"No loaded pack binds a key to {DevelopmentTools.OpenAction}, so the tools cannot be opened.");
        }

        host.Injection.PressKey(key);
        var drawn = host.NextFrame(Background);
        loading.Wake();
        host.Injection.ReleaseKey(key);
        var waited = Stopwatch.StartNew();
        while (!tools.Ready && loading.Failure is null && !host.StopRequested && waited.Elapsed < longestWait)
        {
            drawn = host.NextFrame(Background);
            loading.Wake();
        }

        if (!tools.AreOpen)
        {
            throw new InvalidOperationException(
                "The key the tools' pack binds was pressed, but the tools did not open.");
        }

        if (!tools.Ready)
        {
            throw new InvalidOperationException(
                $"The tools were opened, but their text was not drawn within {longestWait}.");
        }

        return drawn;
    }

#endif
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

    // The figures are the scene pass's own sprites. The tick's glyphs and the press and click markers are
    // drawn in the interface pass, so none of them can stand in for a figure the frame has not drawn yet: a
    // frame that drew the tick over a scene whose figures have not arrived is early, not done.
    private static int FiguresDrawn(FrameReport report) => report.Passes[(int)RenderPass.Scene].SpritesDrawn;
}
