// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using System.Diagnostics;
using Economicon.Content;
using Economicon.Core;
using Economicon.Core.Jobs;
using Economicon.Host;
using Economicon.DrivenHost;
using Economicon.Moments;
using Economicon.Net;
using Economicon.Platform;
using Economicon.Render;
using Economicon.Reports;
using Economicon.Session;
using Economicon.Sim;
using Economicon.UI;
using Microsoft.Extensions.Logging;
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

    /// <summary>
    /// What the run logs once its packs are open. A crash report's recent log holds it, so whoever reads the
    /// report sees that the run got its content before it broke.
    /// </summary>
    public const string ItsPacksAreOpen = "The sample opened its packs for the ";

    /// <summary>What the run logs once its simulation is advancing, the last step of a start.</summary>
    public const string ItsSimulationStarted = "The sample started its simulation on seed ";

    /// <summary>
    /// How many lines the run's log writes while one tick lasts, from every logger and thread together. A
    /// limit rather than none, because the lines a crash report keeps come out of a ring of a fixed size: a
    /// tick that said more than this would push the start of the run out of it.
    /// </summary>
    private const int LogLinesPerTick = 64;

    // What the run's own logger calls itself in a line, beside the engine's own categories.
    private const string RunCategory = "sample:run";

    // A picture read back off the GPU is red, green, blue and the transparency the frame left behind.
    private const int BytesAPixel = 4;

    // How many frames the glyphs the note box asked for are given to reach the GPU before the run lets go of
    // the drawer (TheNoteBoxsGlyphsLanded). A box of text takes a pass or two of the rasterizer; this is many
    // times that, and an atlas still carrying a write after it is the renderer's own refusal to answer for.
    private const int MostFramesTheBoxsGlyphsTake = 64;

    // The report a capture leaves beside its picture, under the picture's own name.
    private const string ReportExtension = ".json";

    /// <summary>What the picture is painted over where no figure stands.</summary>
    public static Rgba Background => new(12, 12, 12, 255);

    /// <summary>The view a run asked to fail on the frame thread fails from.</summary>
    private static NamespacedId TheFailingView => new("sample:failing-on-purpose");

    /// <summary>What the owner sees in the title bar of a windowed run.</summary>
    public static string WindowTitle => "Economicon sample scene";

    /// <inheritdoc cref="SamplePacks.BesideTheProgram"/>
    public static string BesideTheProgram => SamplePacks.BesideTheProgram;

    /// <summary>
    /// The packs a run loads out of <paramref name="content"/>, in load order: the sample's own
    /// (<see cref="SamplePacks.RootsFor"/>), the moment report's, then whatever this build's development
    /// tools bring. The report's pack is in every build, because the key a moment is collected on is a
    /// binding def of it and a player's or a mod's pack moves that key by patching it.
    /// </summary>
    private static ImmutableArray<string> RootsFor(bool modded, string content) =>
        [.. SamplePacks.RootsFor(modded, content), TheMomentsOfTheSample.ThePackItAdds, .. ThePacksTheToolsAdd];

    /// <summary>
    /// The modules whose def types and rule values those packs are read with, which is every pack this build
    /// loads: a pack of a type nothing here registered would be a fault of the load.
    /// </summary>
    internal static IModule[] TheModulesItsPacksAreReadWith =>
        [new EngineDefsModule(), new SampleModule(), new SampleLookModule(), new ScreenDefsModule()];

    /// <summary>The order those packs are named in, with the sample's own order kept as it is.</summary>
    private static ImmutableArray<string> LoadOrderFor(bool modded) =>
        [.. SamplePacks.LoadOrderFor(modded), TheMomentsOfTheSample.ThePackIdItAdds, .. ThePackIdsTheToolsAdd];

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
        SampleSceneArguments arguments,
        int frames,
        TimeSpan longestWait,
        TextWriter error,
        string content,
        CrashGuard? guard = null,
        TheTickTheRunReached? ticks = null,
        RecentLines? recentLog = null)
    {
        RefuseWhatNoRunCanDraw(arguments, frames, error);

        // The log writes to nowhere, as it did before reports existed, and keeps its recent lines in the ring
        // the run gave its guard: what a report holds of the log came from memory, not from a file on disk.
        using var log = new JsonLinesLog(Stream.Null, 0, LogLevel.Information, LogLinesPerTick, recentLog);
        using var metrics = new MetricSampler(8);
        using var packs = OpenPacks(arguments.Modded, content);
        log.CreateLogger(RunCategory).Write(
            LogLevel.Information, ItsPacksAreOpen + "{Variant} scene", arguments.Variant);

        // Before the host, so the host goes first and its device stops taking samples before the files the
        // track streams from are closed. Null unless the line asked for sound, and then nothing is loaded,
        // no device is opened and no frame plays anything.
        using var sounds = arguments.Sound ? new SceneSounds(packs.Lookup) : null;
        using var host = TheHost(log, arguments, packs, windowed: arguments.Capture is null);
        var (screens, themes) = TheInterfaceThisBuildDraws();
        var (look, loaded) = TheLookOfTheScene(packs, log, host.Bindings, screens, themes, sounds);
        var view = TheViewOf(look, sounds);
        using var moments = TheMomentsOf(host, packs, log, screens, themes, arguments, recentLog, loaded);
#if ECONOMICON_DEVELOPMENT_TOOLS
        using var tools = DevelopmentToolsOverTheScene.Over(host, packs, log, screens, themes);
        using var loading = TheLoadingThread(view, moments, tools);
#else
        using var loading = TheLoadingThread(view, moments);
#endif
        TheCrashGuardOfTheSample.WhatThisRunIs(guard, ticks, packs, host, loaded);
        var crash = arguments.Crash is { } kind ? new CrashOnPurpose(kind) : null;
        var clock = TheClockFor(arguments, crash);
        TheViewThatFails(host, crash);
#if ECONOMICON_DEVELOPMENT_TOOLS
        StartTheSimulation(host, view, log, metrics, arguments, clock, crash, guard, moments, tools.ReadTheTunablesOf);
        TheInterfaceOverTheScene(host, moments, tools);
#else
        StartTheSimulation(host, view, log, metrics, arguments, clock, crash, guard, moments);
        TheInterfaceOverTheScene(host, moments);
#endif
        StartTheSound(host, sounds);
        var frame = DrawUntilTheSceneIsReady(host, view, loading, frames, arguments.Tick, longestWait);
#if ECONOMICON_DEVELOPMENT_TOOLS
        frame = arguments.OpenTheTools ? OpenTheToolsAndDrawUntilTheyAre(host, tools, loading, longestWait) : frame;
        var (drawn, tunables) = (tools.Drawn, tools.TunablesListed);
#else
        var (drawn, tunables) = (default(ToolsDrawn), default(string));
#endif
        frame = TheFrameTheRunKeeps(host, view, loading, arguments, clock, moments, frame, longestWait, error);
        var report = ReportOf(arguments, content, packs, frames, frame, view, host, drawn, tunables, moments);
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
    /// The screens and the theme of whatever this build draws on the engine's own interface: the note box a
    /// moment's report is typed into in every build, and the development tools' own screens in a build that
    /// has them.
    /// </summary>
    private static (ScreenLibrary Screens, ThemeLibrary Themes) TheInterfaceThisBuildDraws()
    {
        var views = new ViewModelTypes();
        TheMomentsOfTheSample.RegisterTheViewModel(views);
#if ECONOMICON_DEVELOPMENT_TOOLS
        DevelopmentToolsOverTheScene.RegisterTheViewModel(views);
#endif
        return (new ScreenLibrary(new WidgetTypes(), views), new ThemeLibrary());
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

    // The report surface composed over the run, or none where the line named no reports folder: a run that
    // asks for no report writes none, notices no key and behaves exactly as it did before. Before the
    // loading thread, whose passes carry the note box's glyphs to the GPU beside the scene's.
    private static TheMomentsOfTheSample? TheMomentsOf(
        GameHost host,
        PackSet packs,
        JsonLinesLog log,
        ScreenLibrary screens,
        ThemeLibrary themes,
        SampleSceneArguments arguments,
        RecentLines? recentLog,
        ContentFingerprint loaded) =>
        arguments.Reports is { } reports
            ? TheMomentsOfTheSample.Over(
                host,
                packs,
                log,
                screens,
                themes,
                reports,
                recentLog,
                TheFactsOfThisRun.Of(packs, loaded),
                loaded)
            : null;

    // The thread that rasterizes whatever the frames asked for and carries it to the GPU, for everything
    // this build draws. After the host, so it stops before the renderer whose atlas pages its passes write
    // to goes.
    private static SceneLoadingThread TheLoadingThread(
        SceneView view,
        TheMomentsOfTheSample? moments
#if ECONOMICON_DEVELOPMENT_TOOLS
        ,
        DevelopmentToolsOverTheScene tools
#endif
        ) =>
#if ECONOMICON_DEVELOPMENT_TOOLS
        new(() => _ = view.SendGlyphsToTheGpu() + tools.SendGlyphsToTheGpu() + (moments?.SendGlyphsToTheGpu() ?? 0));
#else
        new(() => _ = view.SendGlyphsToTheGpu() + (moments?.SendGlyphsToTheGpu() ?? 0));
#endif

    // What this build draws over the scene and what it takes of a frame's input, in the order the frames
    // need it: the views after the scene's own, so the note box lands over everything the frame holds, and
    // one interface step for the host. The report surface runs every frame, open box or not - that is where
    // a press is read, where a copy of the world and a finished report are taken, and where the box closes.
    // While the box is up it is the whole of the interface, holding the keyboard so nothing else may read
    // it; while it is down the tools answer for whatever they are using, the report's own key being the only
    // key it holds then.
    private static void TheInterfaceOverTheScene(
        GameHost host,
        TheMomentsOfTheSample? moments
#if ECONOMICON_DEVELOPMENT_TOOLS
        ,
        DevelopmentToolsOverTheScene tools
#endif
        )
    {
#if ECONOMICON_DEVELOPMENT_TOOLS
        tools.DrawOverWhateverIsShowing(host);
        host.InputStep = moments is not { } reporting
            ? tools.WhatTheToolsTook
            : input =>
            {
                var box = reporting.WhatTheReportTook(input);
                if (reporting.TheBoxIsOpen)
                {
                    return box;
                }

                var taken = tools.WhatTheToolsTook(input);
                return taken.PointerIsTaken || taken.TextIsBeingTyped || taken.KeysTaken?.Any == true
                    ? taken
                    : box;
            };
#else
        if (moments is { } reporting)
        {
            host.InputStep = reporting.WhatTheReportTook;
        }
#endif
        moments?.DrawOverWhateverIsShowing(host);
    }

    // The whole report flow a player's own press takes, driven from the line for a run nobody is watching:
    // the key the report's pack bound, the note typed as the system sends typed text, and the box's submit
    // control clicked. A run that asked for no moment draws nothing of this.
    private static FrameReport TheMomentThisRunReports(
        GameHost host,
        TheMomentsOfTheSample? moments,
        SceneLoadingThread loading,
        SampleSceneArguments arguments,
        FrameReport frame,
        TimeSpan longestWait)
    {
        if (arguments.ReportAMoment is not { } note || moments is not { } reporting)
        {
            return frame;
        }

        if (!host.Bindings.TryKey(MomentReporting.ReportAction, out var key))
        {
            throw new InvalidOperationException(
                $"No loaded pack binds a key to {MomentReporting.ReportAction}, so there is none to press.");
        }

        host.Injection.PressKey(key);
        _ = Drawn(host, loading);
        host.Injection.ReleaseKey(key);
        if (!reporting.TheBoxIsOpen)
        {
            throw new InvalidOperationException(
                $"The key bound to {MomentReporting.ReportAction} was pressed and no note box opened.");
        }

        host.Injection.TypeText(note);
        _ = Drawn(host, loading);
        var (x, y, width, height) = reporting.WhereTheBoxsControlIs(NoteBox.Submit);
        var (overX, overY) = (x + (width / 2), y + (height / 2));
        host.Injection.MoveMouse(overX, overY, 0, 0);
        _ = Drawn(host, loading);
        host.Injection.PressMouseButton(MouseButton.Left, overX, overY);
        frame = Drawn(host, loading);
        host.Injection.ReleaseMouseButton(MouseButton.Left, overX, overY);
        return DrawUntilTheReportHasEnded(host, reporting, loading, frame, longestWait);
    }

    // Draws on until the report's own thread has published the bundle or given it up, which is the frame the
    // run may be read on: every file of a published report is closed by then.
    private static FrameReport DrawUntilTheReportHasEnded(
        GameHost host,
        TheMomentsOfTheSample reporting,
        SceneLoadingThread loading,
        FrameReport frame,
        TimeSpan longestWait)
    {
        var waited = Stopwatch.StartNew();
        while (reporting.TheReport?.Ended is null && waited.Elapsed < longestWait && !host.StopRequested)
        {
            frame = Drawn(host, loading);
        }

        return reporting.TheReport switch
        {
            { Ended: not null } => frame,
            _ => throw new InvalidOperationException(
                $"The moment report did not end within {longestWait}: {reporting.TheReport?.Stage ?? "nothing began"}."),
        };
    }

    // One frame drawn and the loading thread woken for whatever it asked for, which is how every frame of a
    // run is drawn (DrawUntilTheSceneIsReady says why no frame waits).
    private static FrameReport Drawn(GameHost host, SceneLoadingThread loading)
    {
        var frame = host.NextFrame(Background);
        loading.Wake();
        return frame;
    }

    private static SceneView TheViewOf(SceneLook look, SceneSounds? sounds) =>
        new(SampleSceneModule.DefaultFigures,
            PublicationHandover<PublishedSceneFigure>.MinimumBufferCount,
            look,
            sounds);

    // The frame a run ends on: the moment it was asked to report collected first, then a windowed run draws
    // until its window is closed, a served one until a client stops it, and a capture keeps the frame after
    // the scene was ready. Which it is was settled by the line.
    private static FrameReport TheFrameTheRunKeeps(
        GameHost host,
        SceneView view,
        SceneLoadingThread loading,
        SampleSceneArguments arguments,
        CaptureClock? clock,
        TheMomentsOfTheSample? moments,
        FrameReport frame,
        TimeSpan longestWait,
        TextWriter error)
    {
        frame = TheMomentThisRunReports(host, moments, loading, arguments, frame, longestWait);
        frame = clock is not { } held
            ? DrawUntilClosed(host, loading, frame)
            : arguments.Control is { } runFolder
                ? ServeUntilStopped(
                    host, view, loading, runFolder, error, frame, longestWait, held, arguments.Press)
                : TheCapturedFrame(host, view, loading, held, frame, arguments, longestWait);
        return TheNoteBoxsGlyphsLanded(host, moments, loading, frame);
    }

    // Draws on until every atlas page the note box's text asked for has reached the GPU. A frame asks for
    // glyphs, a pass of the loading thread gives the atlas page a write and the frame after it submits that
    // write, so a box opened near the end of a run leaves pages in flight; the drawer refuses to be given up
    // while one of them has not landed, which it says in so many words. Each pass is waited for here, which
    // no frame of a run ever does: this is the teardown, and what is outstanding has to be read after the
    // pass that would add to it, not before.
    private static FrameReport TheNoteBoxsGlyphsLanded(
        GameHost host, TheMomentsOfTheSample? moments, SceneLoadingThread loading, FrameReport frame)
    {
        if (moments is not { } reporting)
        {
            return frame;
        }

        for (var more = 0; more < MostFramesTheBoxsGlyphsTake && loading.Failure is null; more++)
        {
            frame = host.NextFrame(Background);
            loading.WakeAndWait();
            if (reporting.PagesWaitingForTheGpu == 0)
            {
                return frame;
            }
        }

        return frame;
    }

    // What is wrong with the run itself, before a device or a world is spent on it.
    private static void RefuseWhatNoRunCanDraw(
        SampleSceneArguments arguments, int frames, TextWriter error)
    {
        ArgumentNullException.ThrowIfNull(arguments);
        ArgumentNullException.ThrowIfNull(error);
        ArgumentOutOfRangeException.ThrowIfLessThan(frames, 1);
        RefuseADestinationItCannotWrite(arguments.Capture);
    }

    // The simulation this run advances, with the guard its thread tells when the world breaks. A run asked
    // to fail on purpose puts its failure in the advance, which is where the simulation thread and the job
    // workers of the parallel calls it makes are. Whatever reads what the world registered - the tools' panel,
    // in a development build - is handed the world while it is being built.
    private static void StartTheSimulation(
        GameHost host,
        SceneView view,
        JsonLinesLog log,
        MetricSampler metrics,
        SampleSceneArguments arguments,
        CaptureClock? clock,
        CrashOnPurpose? crash,
        CrashGuard? guard,
        TheMomentsOfTheSample? moments,
        Action<World>? readTheWorld = null)
    {
        host.StartSimulation(
            WorkersFor(crash),
            16,
            128,
            jobs => Start(
                host, view, log, metrics, jobs, arguments.Seed, clock, crash, guard, arguments.Reports,
                moments, readTheWorld),
            clock,
            guard: guard);
        log.CreateLogger(RunCategory).Write(
            LogLevel.Information, ItsSimulationStarted + "{Seed}", arguments.Seed);

        // The scene's recolour goes on the action the packs bound, so pressing that key plays the sample
        // the way a game would, in a window or on the one frame a capture presses it for.
        SceneView.MapTheRecolour(host.Commands);
    }

    // The simulation's threads: one is all the sample's own work needs, and a run asked to fail on a job
    // worker needs a second, because a chunk can only fail on a worker where there is one to take it.
    private static int WorkersFor(CrashOnPurpose? crash) => crash?.NeedsAWorker == true ? 2 : 1;

    // A capture and a controlled run are both taken at one named tick: the clock stops the simulation on it,
    // so a client reaches a run that is where its line said and goes nowhere until it is driven. A run asked
    // to fail takes none: it has to reach the tick it fails on, and the picture it was going to write is
    // never written, because the process ends first.
    private static CaptureClock? TheClockFor(SampleSceneArguments arguments, CrashOnPurpose? crash) =>
        crash is not null || (arguments.Capture is null && arguments.Control is null)
            ? null
            : new CaptureClock(arguments.Tick);

    // Opens the view a run asked to fail on the frame thread fails from, and nothing at all for a run that
    // was not. Last of the views, so that everything the scene draws is drawn before the frame fails: a
    // report of a game that crashed with a frame half drawn is what the switch is here to leave.
    private static void TheViewThatFails(GameHost host, CrashOnPurpose? crash)
    {
        if (crash is not null)
        {
            host.OpenView(TheFailingView, _ => crash.IfTheFrameWasAskedTo(host.Tick));
        }
    }

    // Opens the machine's own sound device and starts the track, for a run whose line asked for sound. No
    // device is not a failure: the log says so once and the run goes on drawing in silence.
    private static void StartTheSound(GameHost host, SceneSounds? sounds)
    {
        if (sounds is null)
        {
            return;
        }

        host.OpenSound(sounds.Mixer);
        sounds.PlayTheTheme();
    }

    // A run spends a device, a simulation and a few seconds before it has a picture to write, so a destination
    // it can already tell it cannot write is refused before any of that, with no frame drawn and nothing
    // touched on disk. What only the write itself can discover is reported there instead (Program).
    private static void RefuseADestinationItCannotWrite(string? file)
    {
        if (file is null)
        {
            return;
        }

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
                    + MostSpritesTheToolsDraw + TheMomentsOfTheSample.MostSpritesAFrame,
                RendererSettings.DefaultUploadBytesPerFrame),
            arguments.Width,
            arguments.Height,
            windowTitle: windowed ? WindowTitle : null,
            visible: arguments.Window,
            art: new PackArt(packs.Lookup).Open,
            playsSound: arguments.Sound);

    // The packs the run draws from, or a failure naming where they were looked for and what was wrong with
    // them: nothing else the run does makes sense without its content.
    internal static PackSet OpenPacks(bool modded, string content)
    {
        var roots = RootsFor(modded, content);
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
        ToolsDrawn toolsDrawn,
        string? tunablesListed,
        TheMomentsOfTheSample? moments) =>
        new(SamplePacks.BasePackIn(content),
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
            TheToolsAreBuilt,
            toolsDrawn,
            tunablesListed,
            host.GpuBackend,
            host.Report.ToJson(),
            moments?.TheReport?.Folder);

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
        CrashOnPurpose? crash,
        CrashGuard? guard,
        string? reportsFolder,
        TheMomentsOfTheSample? moments,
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

        // Here too, and for the same reason: the copy a report carries is taken on the thread that advances
        // this world, so the surface is told which world and session it is before that thread exists.
        moments?.TheRunPlays(world, session);
        var advance = crash is null || guard is null || reportsFolder is null
            ? session.TryAdvance
            : crash.Instead(
                () => session.Tick,
                session.TryAdvance,
                jobs,
                () => TheWayBack.SaveIt(world, session, reportsFolder, guard));
        return new SessionPort(
            advance,
            session.Submit,
            () => session.Tick,
            world.StateHashNow,
            writeState: (query, page, output) =>
                WorldStateJson.Write(world, query, page, output, DecimalNumberPrinter.Text));
    }

    // Reads the look of the scene out of the packs, as any game reads its content: the defs are bound and
    // checked here, on the thread that opened the packs, and the table a frame resolves a material from comes
    // out of that. The pictures a def names are asked for later, on the view's first frame; the font file is
    // read now, because the layout cannot measure the tick without the face it gives.
    private static (SceneLook Look, ContentFingerprint Loaded) TheLookOfTheScene(
        PackSet packs,
        JsonLinesLog log,
        InputBindings bindings,
        ScreenLibrary screens,
        ThemeLibrary themes,
        SceneSounds? sounds)
    {
        var modules = TheModulesItsPacksAreReadWith;
        var defTypes = ModuleDefTypes.Of(modules);
        var materials = new PackMaterials();
        ContentCheck[] stages = [materials.Load, bindings.Load, themes.Load, screens.Load];
        var load = ContentLoad.Of(
            packs,
            defTypes,
            ModuleRuleValues.Of(modules),
            sounds is null ? stages : [.. stages, sounds.Load]);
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

        // The fingerprint of exactly this load: the modules whose def types resolved it, the packs in load
        // order and the hash of every def that came out, which is what a save or a joining client compares.
        // No code part: a pack of the sample brings no assembly of its own.
        var loaded = ContentFingerprint.Of(load, packs, defTypes, FingerprintedModulesOf(modules), []);
        return (
            new SceneLook(
                materials,
                new GlyphSupply(
                    new GlyphAtlas(AtlasPageSize, pageCount: 1, padding: 1),
                    fonts,
                    GlyphPixelsPerFrame,
                    log.CreateLogger("engine:text")),
                registered.Font,
                face),
            loaded);
    }

    private static FingerprintedModule[] FingerprintedModulesOf(IReadOnlyList<IModule> modules) =>
        [.. modules.Select(module => new FingerprintedModule(module.Id, module.Version))];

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
