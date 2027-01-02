// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using System.Diagnostics;
using Mercator.Content;
using Mercator.Core;
using Mercator.Core.Jobs;
using Mercator.Host;
using Mercator.DrivenHost;
using Mercator.Moments;
using Mercator.Net;
using Mercator.Persistence;
using Mercator.Platform;
using Mercator.Render;
using Mercator.Reports;
using Mercator.Samples;
using Mercator.Session;
using Mercator.Sim;
using Mercator.UI;
using Microsoft.Extensions.Logging;
using SampleBasePack;
using SampleScene.Presentation;
#if MERCATOR_DEVELOPMENT_TOOLS
using Mercator.DevTools;
#endif

namespace SampleScene.Run;

/// <summary>
/// The sample game, composed the way a game's own executable composes one: the packs beside the program, a
/// world holding the sample's scene module, a session the sim advances through, and a host whose view draws
/// the figures the scene publishes as sprites out of those packs. One composition serves both ways of running
/// it: a window the owner watches, and a picture written to a file.
/// </summary>
internal static partial class SampleSceneRun
{
    // What a run's development tools add to the control it serves: the methods of their own screen, and what
    // tells their console which of the run's methods it may run. Both are null in a release build, which
    // composes no tools at all, so the record is declared whether or not the tools are compiled in.
    private readonly record struct ControlTheToolsAdd(
        Func<DrivenTicks, IReadOnlyList<(string Name, ControlMethod Method)>>? ScreenMethods,
        Action<IReadOnlyList<(string Name, ControlMethod Method)>>? ConsoleMethods,
        Func<int>? PagesWaitingForTheGpu,
        Action? TheRunDrewItsLastFrame);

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

    // How many ticks of its own systems' times a world of this program keeps, which the profiler view reads.
    private const int TheProfilersTicks = 8;

    // What the run's own logger calls itself in a line, beside the engine's own categories.
    private const string RunCategory = "sample:run";

    // A picture read back off the GPU is red, green, blue and the transparency the frame left behind.
    private const int BytesAPixel = 4;

    // How many frames the glyphs drawn last are given to reach the GPU before the run lets go of the drawer
    // (TheLastGlyphsLanded). A box of text or a console line takes a pass or two of the rasterizer; this is
    // many times that, and an atlas still carrying a write after it is the renderer's own refusal to answer
    // for.
    private const int MostFramesTheLastGlyphsTake = 64;

    // The report a capture leaves beside its picture, under the picture's own name.
    private const string ReportExtension = ".json";

    /// <summary>What the picture is painted over where no figure stands.</summary>
    public static Rgba Background => new(12, 12, 12, 255);

    /// <summary>The view a run asked to fail on the frame thread fails from.</summary>
    private static NamespacedId TheFailingView => new("sample:failing-on-purpose");

    /// <summary>What a run that watched no pack folder answers about its reloads, which is nothing.</summary>
    // A property and not a static field, as a presentation assembly keeps none of its own
    // (PresentationArchitectureTests). The lambda itself holds nothing and the compiler caches it.
    private static Func<ReloadsSeen> NoReloads => static () => default;

    /// <summary>What the owner sees in the title bar of a windowed run.</summary>
    public static string WindowTitle => "Mercator sample scene";

    /// <inheritdoc cref="SamplePacks.BesideTheProgram"/>
    public static string BesideTheProgram => SamplePacks.BesideTheProgram;

    /// <summary>
    /// The packs a run loads out of <paramref name="content"/>, in load order: the sample's own
    /// (<see cref="SamplePacks.RootsFor"/>), the moment report's, then whatever this run's development tools
    /// bring. The report's pack is in every run, because the key a moment is collected on is a binding def of
    /// it and a player's or a mod's pack moves that key by patching it.
    /// </summary>
    private static ImmutableArray<string> RootsFor(bool modded, string content, bool inModDevelopment) =>
    [
        .. SamplePacks.RootsFor(modded, content),
        TheMomentsOfTheSample.ThePackItAdds,
        .. ThePacksTheToolsAdd(inModDevelopment),
        .. modded && inModDevelopment ? new[] { SamplePacks.ToolsModIn(content) } : [],
    ];

    /// <summary>
    /// The modules whose def types and rule values those packs are read with, which is every pack this run
    /// loads: a pack of a type nothing here registered would be a fault of the load.
    /// </summary>
    internal static IModule[] TheModulesItsPacksAreReadWith =>
        [new EngineDefsModule(), new SampleModule(), new SampleLookModule(), new ScreenDefsModule()];

    /// <summary>
    /// The order those packs are named in, with the sample's own order kept as it is. The half of the data
    /// mod that patches the tools is named last of all, after the pack it patches, as the rest of that mod
    /// is named after the packs it changes.
    /// </summary>
    private static ImmutableArray<string> LoadOrderFor(bool modded, bool inModDevelopment) =>
    [
        .. SamplePacks.LoadOrderFor(modded),
        TheMomentsOfTheSample.ThePackIdItAdds,
        .. ThePackIdsTheToolsAdd(inModDevelopment),
        .. modded && inModDevelopment ? new[] { SamplePacks.ToolsModId } : [],
    ];

    /// <summary>
    /// The pack folders the development tools bring with them, which is nothing at all in a run that is not
    /// in mod-development mode, and nothing in a build of the program that left the tools out: neither
    /// composes tools, so neither has a pack of theirs to read.
    /// </summary>
    /// <remarks>
    /// The two gates are kept in one place on purpose. A build that left the tools out compiles no line that
    /// names their assembly; a build that kept them calls into this only where the mode is on, so a run with
    /// the mode off never reaches a method body that names one of their types and never loads the assembly
    /// (work/m5-mod-dev-mode/progress.md, T1, the decision record).
    /// </remarks>
    private static ImmutableArray<string> ThePacksTheToolsAdd(bool inModDevelopment) =>
#if MERCATOR_DEVELOPMENT_TOOLS
        inModDevelopment ? DevelopmentToolsOverTheScene.ThePacksItAdds : [];
#else
        [];
#endif

    /// <inheritdoc cref="ThePacksTheToolsAdd"/>
    private static ImmutableArray<string> ThePackIdsTheToolsAdd(bool inModDevelopment) =>
#if MERCATOR_DEVELOPMENT_TOOLS
        inModDevelopment ? DevelopmentToolsOverTheScene.ThePackIdsItAdds : [];
#else
        [];
#endif

    /// <summary>
    /// Runs the sample as <paramref name="arguments"/> asks for and says what it drew. It draws at least
    /// <paramref name="frames"/> frames and on until the scene has every resource it is drawn with and shows
    /// the tick that was asked for, giving up after <paramref name="longestWait"/>. A windowed run then draws
    /// on until the window is closed. A capture is given a clock of its own, so the simulation stops on the
    /// tick it asked for, and keeps the frame drawn after the scene was ready: two runs of the same seed and
    /// tick therefore write the same picture. The packs come out of <paramref name="content"/>. The engine's
    /// development tools are drawn over the scene where <paramref name="mode"/> is on, and nothing of them is
    /// composed where it is off or where the caller composed no settings registry to read it from.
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
        RecentLines? recentLog = null,
        ModDevelopmentMode? mode = null)
    {
        RefuseWhatNoRunCanDraw(arguments, frames, error);

        // Written to nowhere and kept in the ring the run gave its guard, which is what a report holds of it.
        using var log = new JsonLinesLog(Stream.Null, 0, LogLevel.Information, LogLinesPerTick, recentLog);
        using var metrics = new MetricSampler(8);
        // Read once, here, where the program composes (questions.md, A1). No mode is the game as it ships.
        var inModDevelopment = mode?.IsOn == true;
        using var packs = OpenPacks(arguments.Modded, content, inModDevelopment);
        SayThatThePacksAreOpen(log, arguments.Variant);

        // Before the host, so the device stops taking samples before the files the track streams from are
        // closed. Null unless the line asked for sound, and then nothing is loaded and no device is opened.
        using var sounds = arguments.Sound ? new SceneSounds(packs.Lookup) : null;
        using var scrubbed = TheRecordingToScrub(arguments, log);
        using var host = TheHost(log, arguments, packs, windowed: arguments.Capture is null, inModDevelopment);
        var (ui, view, loaded) = ThePresentationOfTheScene(packs, log, host.Bindings, sounds, inModDevelopment);
        using var moments = TheMomentsOf(host, packs, log, ui, arguments, recentLog, loaded.Fingerprint);
#if MERCATOR_DEVELOPMENT_TOOLS
        using var tools = TheToolsOverTheScene(inModDevelopment, arguments, content, host, packs, log, ui, scrubbed);
        var control = TheControlTheToolsAdd(tools);
        using var loading = new GlyphWorkThread(() => GlyphsToTheGpu(view, moments, tools));
#else
        var control = default(ControlTheToolsAdd);
        using var loading = new GlyphWorkThread(() => GlyphsToTheGpu(view, moments));
#endif
        TheCrashGuardOfTheSample.WhatThisRunIs(guard, ticks, packs, host, loaded.Fingerprint);
        var clock = TheClockFor(arguments);
#if MERCATOR_DEVELOPMENT_TOOLS
        StartTheSimulation(
            host, view, log, metrics, arguments, loaded, clock, guard, moments, scrubbed, TheToolsStepOf(tools));
        TheInterfaceOverTheScene(host, moments, tools);
#else
        StartTheSimulation(host, view, log, metrics, arguments, loaded, clock, guard, moments, scrubbed);
        TheInterfaceOverTheScene(host, moments);
#endif
        StartTheSound(host, sounds);
        var ready = DrawUntilTheSceneIsReady(
            host, view, loading, frames, arguments.Tick, longestWait, drawsItsOwnScene: scrubbed is null);
#if MERCATOR_DEVELOPMENT_TOOLS
        var (shown, drawn, tunables, reloads) = WhatTheToolsShowed(host, tools, loading, arguments, longestWait, ready);
#else
        var (shown, drawn, tunables, reloads) = (ready, default(ToolsDrawn), default(string), NoReloads);
#endif
        var steady = SteadyFramesDrawn(host, frames);
        var frame = TheFrameTheRunKeeps(
            host, view, loading, arguments, clock, moments, shown, longestWait, error, control);
        return ThePictureOfACompleteRun(host, arguments, ReportOf(
            arguments, content, packs, frames, frame, view, host, inModDevelopment, drawn, tunables, reloads(), steady,
            moments, scrubbed));
    }

    /// <summary>
    /// How many sprites one frame of the development tools may put on the GPU on top of the scene's own,
    /// which is none at all in a release build of the program.
    /// </summary>
    private static int MostSpritesTheToolsDraw(bool inModDevelopment) =>
#if MERCATOR_DEVELOPMENT_TOOLS
        inModDevelopment ? DevelopmentToolsOverTheScene.MostSpritesAFrame : 0;
#else
        0;
#endif

    /// <summary>
    /// Everything the run draws the scene through: the screen and theme libraries this run's interface is
    /// published into, the view the scene's figures are drawn as, and the fingerprint of the content they
    /// were loaded from. Built before the loading thread, whose passes carry their glyphs to the GPU.
    /// </summary>
    private static (SceneInterface Ui, SceneView View, SceneContent Content) ThePresentationOfTheScene(
        PackSet packs,
        JsonLinesLog log,
        InputBindings bindings,
        SceneSounds? sounds,
        bool inModDevelopment)
    {
        var ui = TheInterfaceThisRunDraws(log, inModDevelopment);
        var (look, content) = TheLookOfTheScene(packs, log, bindings, ui, sounds);
        return (ui, TheViewOf(look, sounds), content);
    }

    /// <summary>
    /// The screens, the theme and the wording of whatever this run draws on the engine's own interface: the
    /// note box a moment's report is typed into in every run, and the development tools' own screens in a run
    /// that is in mod-development mode.
    /// </summary>
    /// <remarks>
    /// The wording library is the one a reload switches the look and the wording of the running game with,
    /// so a run that has no tools to reload has no use for one and makes none.
    /// </remarks>
    private static SceneInterface TheInterfaceThisRunDraws(JsonLinesLog log, bool inModDevelopment)
    {
        var views = new ViewModelTypes();
        TheMomentsOfTheSample.RegisterTheViewModel(views);
#if MERCATOR_DEVELOPMENT_TOOLS
        if (inModDevelopment)
        {
            DevelopmentToolsOverTheScene.RegisterTheViewModel(views);
        }
#endif
        return new SceneInterface(
            new ScreenLibrary(new WidgetTypes(), views),
            new ThemeLibrary(),
            inModDevelopment ? new TextLibrary(log.CreateLogger("engine:text")) : null);
    }

    // What the run logs once its packs are open, which a crash report's recent lines hold: whoever reads the
    // report sees that the run got its content before it broke.
    private static void SayThatThePacksAreOpen(JsonLinesLog log, string variant) =>
        log.CreateLogger(RunCategory).Write(
            LogLevel.Information, ItsPacksAreOpen + "{Variant} scene", variant);

    // The picture the line asked for, written only for a run that drew the whole scene, so nothing that
    // failed to render is ever read as a scene that happened to be empty.
    private static SampleSceneReport ThePictureOfACompleteRun(
        GameHost host, SampleSceneArguments arguments, SampleSceneReport report)
    {
        if (arguments.Capture is { } file && report.Complete)
        {
            Write(host, file, arguments, report);
        }

        return report;
    }

    // The report surface composed over the run, or none where the line named no reports folder: a run that
    // asks for no report writes none, notices no key and behaves exactly as it did before. Before the
    // loading thread, whose passes carry the note box's glyphs to the GPU beside the scene's.
    private static TheMomentsOfTheSample? TheMomentsOf(
        GameHost host,
        PackSet packs,
        JsonLinesLog log,
        SceneInterface ui,
        SampleSceneArguments arguments,
        RecentLines? recentLog,
        ContentFingerprint loaded) =>
        arguments.Reports is { } reports
            ? TheMomentsOfTheSample.Over(
                host,
                packs,
                log,
                ui.Screens,
                ui.Themes,
                reports,
                recentLog,
                TheFactsOfThisRun.Of(packs, loaded),
                loaded)
            : null;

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
#if MERCATOR_DEVELOPMENT_TOOLS
        ,
        DevelopmentToolsOverTheScene? tools
#endif
        )
    {
#if MERCATOR_DEVELOPMENT_TOOLS
        if (tools is { } composed)
        {
            composed.DrawOverWhateverIsShowing(host);
            host.InputStep = composed.WhatTheToolsTookOfTheFrame;
            if (moments is { } above)
            {
                host.InputStep = input => TheBoxOverTheTools(above, composed, input);
                above.DrawOverWhateverIsShowing(host);
            }

            return;
        }

#endif
        if (moments is { } reporting)
        {
            host.InputStep = reporting.WhatTheReportTook;
            reporting.DrawOverWhateverIsShowing(host);
        }
    }

#if MERCATOR_DEVELOPMENT_TOOLS
    // One frame's input with both surfaces composed: the box's while it is up, and otherwise whatever the
    // tools are using, or the report's own key where they use nothing.
    private static TakenInput TheBoxOverTheTools(
        TheMomentsOfTheSample moments, DevelopmentToolsOverTheScene tools, InputState input)
    {
        var box = moments.WhatTheReportTook(input);
        if (moments.TheBoxIsOpen)
        {
            return box;
        }

        var taken = tools.WhatTheToolsTookOfTheFrame(input);
        return taken.PointerIsTaken || taken.TextIsBeingTyped || taken.KeysTaken?.Any == true
            ? taken
            : box;
    }

#endif
    // The whole report flow a player's own press takes, driven from the line for a run nobody is watching:
    // the key the report's pack bound, the note typed as the system sends typed text, and the box's submit
    // control clicked. A run that asked for no moment draws nothing of this.
    private static FrameReport TheMomentThisRunReports(
        GameHost host,
        TheMomentsOfTheSample? moments,
        GlyphWorkThread loading,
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
        GlyphWorkThread loading,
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
    private static FrameReport Drawn(GameHost host, GlyphWorkThread loading)
    {
        var frame = host.NextFrame(Background);
        loading.Wake();
        return frame;
    }

    // The glyphs one pass of the loading thread carries to the GPU: the scene's own, and the note box's where
    // the run composed one.
    private static void GlyphsToTheGpu(SceneView view, TheMomentsOfTheSample? moments) =>
        _ = view.SendGlyphsToTheGpu() + (moments?.SendGlyphsToTheGpu() ?? 0);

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
        GlyphWorkThread loading,
        SampleSceneArguments arguments,
        CaptureClock? clock,
        TheMomentsOfTheSample? moments,
        FrameReport frame,
        TimeSpan longestWait,
        TextWriter error,
        ControlTheToolsAdd control = default)
    {
        frame = TheMomentThisRunReports(host, moments, loading, arguments, frame, longestWait);
        frame = clock is not { } held
            ? DrawUntilClosed(host, loading, frame)
            : arguments.Control is { } runFolder
                ? ServeUntilStopped(
                    host, view, loading, runFolder, error, frame, longestWait, held, arguments.Press,
                    control.ScreenMethods, control.ConsoleMethods)
                : TheCapturedFrame(host, view, loading, held, frame, arguments, longestWait);
        return TheLastGlyphsLanded(host, moments, control, loading, frame);
    }

    // Draws on until every atlas page the text drawn last asked for has reached the GPU - the note box's
    // pages and the development tools' alike. A frame asks for glyphs, a pass of the loading thread gives
    // the atlas page a write and the frame after it submits that write, so a box opened or a console line
    // answered near the end of a run leaves pages in flight; the drawer refuses to be given up while one of
    // them has not landed, which it says in so many words. Each pass is waited for here, which no frame of a
    // run ever does: this is the teardown, and what is outstanding has to be read after the pass that would
    // add to it, not before.
    private static FrameReport TheLastGlyphsLanded(
        GameHost host,
        TheMomentsOfTheSample? moments,
        ControlTheToolsAdd control,
        GlyphWorkThread loading,
        FrameReport frame)
    {
        if (moments is null && control.PagesWaitingForTheGpu is null)
        {
            return frame;
        }

        var waiting = 1;
        for (var more = 0; more < MostFramesTheLastGlyphsTake && waiting > 0 && loading.Failure is null; more++)
        {
            frame = host.NextFrame(Background);
            loading.WakeAndWait();
            waiting = (moments?.PagesWaitingForTheGpu ?? 0) + (control.PagesWaitingForTheGpu?.Invoke() ?? 0);
        }

        ThrowIfTheGlyphsFailed(loading);

        // Only here, so a run that failed before this lets go of no page: one of them may still be read by the
        // upload thread, and its refusal would be reported in place of what failed.
        if (waiting == 0)
        {
            moments?.TheRunDrewItsLastFrame();
            control.TheRunDrewItsLastFrame?.Invoke();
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
        SceneContent content,
        CaptureClock? clock,
        CrashGuard? guard,
        TheMomentsOfTheSample? moments,
        TheRecordingTheSampleScrubs? scrubbed,
        Func<World, SubmitOrder, Action<long>?>? whileTheWorldIsBuilt = null)
    {
        // Here, where the run is about to start: the recording is of this program's own world, and the
        // playback of it is what the host is about to be given instead of a world of its own.
        scrubbed?.RecordTheRun(content, arguments.Seed);
        var crash = arguments.Crash is { } kind ? new CrashOnPurpose(kind) : null;
        TheViewThatFails(host, crash);
        host.StartSimulation(
            WorkersFor(crash),
            16,
            128,
            jobs => scrubbed is null
                ? Start(
                    host, view, log, metrics, jobs, arguments.Seed, content, clock, crash, guard,
                    arguments.Reports, moments, whileTheWorldIsBuilt)
                : ThePlaybackOf(scrubbed, host, view, jobs, clock),
            clock,
            guard: guard);
        log.CreateLogger(RunCategory).Write(
            LogLevel.Information, ItsSimulationStarted + "{Seed}", arguments.Seed);

        // The scene's recolour goes on the action the packs bound, so pressing that key plays the sample
        // the way a game would, in a window or on the one frame a capture presses it for.
        SceneView.MapTheRecolour(host.Commands);
    }

    // The recording a scrubbing run plays back instead of a world of its own, made before the host because
    // the host's simulation is this playback and has to stop before it does, and its folder made here, before
    // a device is opened, so that a path the line named which cannot be written is refused with nothing else
    // started. Nothing is recorded or opened until the run's content has been read.
    private static TheRecordingTheSampleScrubs? TheRecordingToScrub(
        SampleSceneArguments arguments, JsonLinesLog log) =>
        arguments.Scrub is { } runFolder ? new TheRecordingTheSampleScrubs(runFolder, log) : null;

    // The simulation's threads: one is all the sample's own work needs, and a run asked to fail on a job
    // worker needs a second, because a chunk can only fail on a worker where there is one to take it.
    private static int WorkersFor(CrashOnPurpose? crash) => crash?.NeedsAWorker == true ? 2 : 1;

    // A capture and a controlled run are both taken at one named tick: the clock stops the simulation on it,
    // so a client reaches a run that is where its line said and goes nowhere until it is driven. A run asked
    // to fail takes none: it has to reach the tick it fails on, and the picture it was going to write is
    // never written, because the process ends first.
    private static CaptureClock? TheClockFor(SampleSceneArguments arguments) =>
        arguments.Crash is not null || (arguments.Capture is null && arguments.Control is null)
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
        JsonLinesLog log,
        SampleSceneArguments arguments,
        PackSet packs,
        bool windowed,
        bool inModDevelopment) =>
        WatchedFrames.Of(new(
            log,
            new RendererSettings(
                FramesInFlight: 2,
                SpritesPerFrame:
                    SampleSceneModule.DefaultFigures + SceneView.MostTickCharacters + SceneView.MostMarkers
                    + MostSpritesTheToolsDraw(inModDevelopment) + TheMomentsOfTheSample.MostSpritesAFrame,
                RendererSettings.DefaultUploadBytesPerFrame)
            {
                SamplesPerPixel = 1,
            },
            arguments.Width,
            arguments.Height,
            windowTitle: windowed ? WindowTitle : null,
            visible: arguments.Window,
            art: new PackArt(packs.Lookup).Open,
            playsSound: arguments.Sound), onlyTakesAPicture: arguments.Capture is not null);

    // The packs the run draws from, or a failure naming where they were looked for and what was wrong with
    // them: nothing else the run does makes sense without its content.
    internal static PackSet OpenPacks(bool modded, string content, bool inModDevelopment)
    {
        var roots = RootsFor(modded, content, inModDevelopment);
        var packs = PackSet.Open(roots, playerOrder: LoadOrderFor(modded, inModDevelopment));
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
        bool inModDevelopment,
        ToolsDrawn toolsDrawn,
        string? tunablesListed,
        ReloadsSeen reloads,
        SteadyFrames steady,
        TheMomentsOfTheSample? moments,
        TheRecordingTheSampleScrubs? scrubbed) =>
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
            inModDevelopment,
            toolsDrawn,
            tunablesListed,
            reloads,
            steady.Frames,
            steady.Bytes,
            host.GpuBackend,
            host.Report.ToJson(),
            moments?.TheReport?.Folder,
            scrubbed?.Report);

    // A host whose simulation is a playback of a recording rather than a world of its own: every delegate of
    // the port is the playback's, so the time controls play, hold and step the recording's own ticks, every
    // command submitted is refused and both the state hash and a state query answer from the world the
    // playback holds.
    //
    // The scene's view is opened over it but subscribed to no world of it, so it draws no figure: a view
    // reads the ticks a world publishes, and a reader never takes a tick behind the one it took
    // (PublicationHandover), while a jump backward builds the world again and plays the recording from its
    // first tick. It is opened all the same because it gives both passes of a frame their camera, and what a
    // scrubbing run draws into them is the engine's development tools, whose inspector, plots and profiler
    // follow every jump by asking the run again (questions.md, A6 and A8).
    private static SessionPort ThePlaybackOf(
        TheRecordingTheSampleScrubs scrubbed, GameHost host, SceneView view, JobScheduler jobs,
        CaptureClock? clock)
    {
        view.Open(host, static () => { }, static () => { });
        var port = scrubbed.PlayItOn(jobs);

        // As for a world of the run's own, and for the same reason: on the thread that starts the simulation,
        // before the thread that reads the clock exists.
        clock?.Follows(() => scrubbed.NextTick);
        return port;
    }

    // The view is opened where the world is built, on the thread that owns it, which is where a module's own
    // connect hook runs: the subscription has to be in place before the world's first publish.
    private static SessionPort Start(
        GameHost host,
        SceneView view,
        JsonLinesLog log,
        MetricSampler metrics,
        JobScheduler jobs,
        int seed,
        SceneContent content,
        CaptureClock? clock,
        CrashOnPurpose? crash,
        CrashGuard? guard,
        string? reportsFolder,
        TheMomentsOfTheSample? moments,
        Func<World, SubmitOrder, Action<long>?>? whileTheWorldIsBuilt)
    {
        var world = TheWorldOfTheScene(
            content, seed, log, metrics, jobs, new Profiler(TimeProvider.System, TheProfilersTicks)).Build();
        view.Open(host, world);

        var session = TheSessionOver(world);

        // Here, on the thread that built the world and before the thread that advances it exists: whatever
        // else reads what the world registered - the tools' tunables panel - reads it while nothing is
        // running, because the frame thread may not read a world another thread is advancing. What it
        // answers is the step the simulation thread runs after every tick that closed.
        var afterTick = whileTheWorldIsBuilt?.Invoke(world, session.Submit);
        // Here, and not after the simulation has started: this runs on the thread that starts it, before the
        // thread that reads the clock exists, so the session the clock follows is in place before its first
        // tick and neither thread shares it with the other.
        clock?.Follows(() => session.Tick);

        // Here too, for the same reason: a report's copy is taken on the thread that advances this world.
        moments?.TheRunPlays(world, session);
        var advance = crash is null || guard is null || reportsFolder is null
            ? session.TryAdvance
            : crash.Instead(
                () => session.Tick,
                session.TryAdvance,
                jobs,
                () => TheWayBack.SaveIt(world, session, reportsFolder, guard));
        return new SessionPort(
            advance, session.Submit, () => session.Tick, world.StateHashNow, afterTick,
            writeState: (query, page, output) =>
                WorldStateJson.Write(world, query, page, output, DecimalNumberPrinter.Text));
    }

    /// <summary>
    /// The world of the sample's scene, built as every run of this program builds it: both modules of its
    /// own packs - the scene's figures, and the base pack's own store, whose rows the defs this world was
    /// built on belong to - over the content the run loaded, on the seed the line named. The base pack's
    /// module has to be there: a world holding a def whose rule names a value no module of it bound is
    /// refused when it is built, and the data mod writes such a rule over the base pack's things
    /// (WorldRules.RefuseAValueNoModuleBound).
    /// </summary>
    /// <remarks>
    /// The builder and not the world, because what a run records of itself is what its world was built from
    /// (<c>ReplayWorldInputs.Of</c>), and a playback of that recording builds its world from exactly those
    /// numbers. One place for them, so a recording of this program always plays back in the world this
    /// program plays (<see cref="TheRecordingTheSampleScrubs"/>).
    /// </remarks>
    internal static WorldBuilder TheWorldOfTheScene(
        SceneContent content,
        int seed,
        JsonLinesLog log,
        MetricSampler metrics,
        JobScheduler jobs,
        Profiler profiler) =>
        new(TheModulesOfItsWorld())
        {
            // The content the run's packs hold, read once for the world and the look alike: a world built
            // from a pack runs on that pack's own numbers, and a reload of those folders is comparable with
            // the content in use (.claude/rules/moddability.md).
            Defs = content.Defs,
            Rules = content.Rules,
            // A line names a seed as a whole number; the world takes the whole range, of which that is part.
            Seed = new WorldSeed((ulong)seed),
            Time = TimeProvider.System,
            Log = log,
            Metrics = metrics,
            Jobs = jobs,
            Profiler = profiler,
            ChunkSize = 16,
            MaximumLiveEntityIds = SampleSceneModule.DefaultFigures,
            TimedTickCapacity = 1,
        };

    /// <summary>
    /// The modules a world of this program is built with, fresh every time it is asked for: a module holds
    /// the state of the one world it registered into, so two worlds never share a pair of them.
    /// </summary>
    internal static IModule[] TheModulesOfItsWorld() => [new SampleModule(), new SampleSceneModule()];

    /// <summary>
    /// What a playback answers for each module its recording names: one of this program's own under that id,
    /// and nothing for an id this program has no module for, which is what refuses a recording made
    /// elsewhere (<c>ReplayedRun.Of</c>).
    /// </summary>
    internal static IModule? TheModuleNamed(NamespacedId id) =>
        TheModulesOfItsWorld().FirstOrDefault(module => module.Id == id);

    /// <summary>
    /// The command types every order of a run of this program arrives as, which a session carries and a
    /// recording's command log names. The engine's own reload command is in the list of every run, mode or
    /// no mode: a session that relayed it in one build and not the other would not replay the other's
    /// commands.
    /// </summary>
    internal static NamespacedId[] TheCommandTypesOfItsWorld =>
    [
        SampleSceneModule.Recolour,
        new NamespacedId(Tunables.CommandType),
        new NamespacedId(ContentReloads.CommandType),
    ];

    /// <summary>
    /// The session the run's one player plays through: a loopback of one peer, because a sample run is one
    /// machine. <paramref name="commandLog"/> is where every command of every turn is recorded, or null for
    /// a run that records nothing, and <paramref name="commandPayloadByteLimit"/> is how many payload bytes
    /// one of its commands carries - a recording run hands in its world's own, which is what the log it
    /// writes into takes, so a command over the log's limit cannot be refused in the middle of a run.
    /// </summary>
    internal static PlaySession TheSessionOver(
        World world,
        CommandLogWriter? commandLog = null,
        int commandPayloadByteLimit = PlaySessionBuilder.DefaultCommandPayloadByteLimit) =>
        new PlaySessionBuilder(
            world,
            new LoopbackNetwork(
                1,
                PlaySessionBuilder.DefaultMessageByteLimit,
                LoopbackNetwork.DefaultInboxByteCapacity).PeerAt(0))
        {
            SlotCount = 1,
            TurnDelay = 1,
            CommandTypes = TheCommandTypesOfItsWorld,
            CommandLog = commandLog,
            CommandPayloadByteLimit = commandPayloadByteLimit,
        }.Build();

    // Reads the look of the scene out of the packs, as any game reads its content: the defs are bound and
    // checked here, on the thread that opened the packs, and the table a frame resolves a material from comes
    // out of that. The pictures a def names are asked for later, on the view's first frame; the font file is
    // read now, because the layout cannot measure the tick without the face it gives.
    private static (SceneLook Look, SceneContent Content) TheLookOfTheScene(
        PackSet packs,
        JsonLinesLog log,
        InputBindings bindings,
        SceneInterface ui,
        SceneSounds? sounds)
    {
        var modules = TheModulesItsPacksAreReadWith;
        var defTypes = ModuleDefTypes.Of(modules);
        var materials = new PackMaterials();
        ContentCheck[] stages = ui.Texts is null
            ? [materials.Load, bindings.Load, ui.Themes.Load, ui.Screens.Load]
            : [materials.Load, bindings.Load, ui.Themes.Load, ui.Screens.Load, ui.Texts.Load];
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

        GlyphWorkThread.Once(() => fonts.Load());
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
            new SceneContent(load.Database!, load.Rules, loaded));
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
        GlyphWorkThread loading,
        CaptureClock clock,
        FrameReport frame,
        SampleSceneArguments arguments,
        TimeSpan longestWait)
    {
        // A scrubbing run draws no scene of its own, so it has none to be missing (ThePlaybackOf): the
        // picture it writes is of the development tools over its playback.
        if (arguments.Scrub is null
            && WhatTheSceneIsMissing(view, frame, arguments.Tick) is { Length: > 0 } missing)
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
        GameHost host, SceneView view, GlyphWorkThread loading, CaptureClock clock, TimeSpan longestWait)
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
        var frame = DrawUntilTheSceneIsReady(
            host, view, loading, frames: 1, scheduled, longestWait, drawsItsOwnScene: true);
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
        GameHost host,
        SceneView view,
        GlyphWorkThread loading,
        int frames,
        long tick,
        TimeSpan longestWait,
        bool drawsItsOwnScene)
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
        // A scrubbing run draws no scene of its own (ThePlaybackOf), so the frames it was asked for are all
        // it waits for: what it draws is the tools, and they are drawn ready after this.
        while (!(drawn >= frames && (!drawsItsOwnScene || TheWholeSceneIsDrawn(view, report, tick)))
            && view.Readiness.Failure is null
            && loading.Failure is null
            && !host.StopRequested
            && waited.Elapsed < longestWait);

        ThrowIfTheGlyphsFailed(loading);
        return report;
    }

    // With what the pass threw in the sentence itself, because the sentence is all the program prints.
    private static void ThrowIfTheGlyphsFailed(GlyphWorkThread loading)
    {
        if (loading.Failure is { } failure)
        {
            throw new InvalidOperationException(
                $"The sample's glyphs could not be sent to the GPU: {failure.Message}", failure);
        }
    }

    // The steady frames a run draws before it keeps one: the scene is whole and nothing is left to load, so
    // what one of them allocates is what every frame of a game allocates. The first is not counted, because
    // a frame's one-off work (a pass's first buffers) would read as an allocation of every frame, which is
    // how an allocation test warms up too (Mercator.Testing.Allocation).
    private static SteadyFrames SteadyFramesDrawn(GameHost host, int frames)
    {
        // A window closed while the scene was still loading leaves nothing to draw steadily and nothing to
        // count, and the host is not asked for another frame after it was told to stop.
        if (host.StopRequested)
        {
            return new SteadyFrames(0, null);
        }

        _ = host.NextFrame(Background);
        var before = GC.GetAllocatedBytesForCurrentThread();
        var drawn = 0;
        while (drawn < frames && !host.StopRequested)
        {
            _ = host.NextFrame(Background);
            drawn++;
        }

        return new SteadyFrames(drawn, drawn > 0 ? GC.GetAllocatedBytesForCurrentThread() - before : null);
    }

    // Whether this frame drew the whole scene: the tick that was asked for, every figure of it, and every
    // resource the view is drawn with. The frames after the first such one are the steady frames a game
    // spends its life drawing, which is why they are the ones whose bytes the run counts.
    private static bool TheWholeSceneIsDrawn(SceneView view, FrameReport frame, long tick) =>
        view.ShownTick is { } shown
        && shown >= tick
        && FiguresDrawn(frame) >= SampleSceneModule.DefaultFigures
        && view.Readiness.Ready;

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
        GlyphWorkThread loading,
        string runFolder,
        TextWriter error,
        FrameReport drawn,
        TimeSpan longestWait,
        CaptureClock clock,
        bool press,
        Func<DrivenTicks, IReadOnlyList<(string Name, ControlMethod Method)>>? screenMethods,
        Action<IReadOnlyList<(string Name, ControlMethod Method)>>? tellTheConsole)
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
            runFolder,
            folder => TheMethodsServed(ticks, host, folder, screenMethods, tellTheConsole),
            error)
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

    // What the run serves its clients: the host's own methods, the tools' screen methods where a run composed
    // tools, and the console told which of the host's methods it may run from inside a frame. The console is
    // told here because this is where the run's own methods first exist, and a line typed before the serve
    // opened would have nothing to run.
    private static IReadOnlyList<(string Name, ControlMethod Method)> TheMethodsServed(
        DrivenTicks ticks,
        GameHost host,
        string folder,
        Func<DrivenTicks, IReadOnlyList<(string Name, ControlMethod Method)>>? screenMethods,
        Action<IReadOnlyList<(string Name, ControlMethod Method)>>? tellTheConsole)
    {
        var methods = HostControl.MethodsFor(ticks, host.RequestStop, folder);
        tellTheConsole?.Invoke(HostControl.TheMethodsAFrameAnswers(methods));
        return screenMethods is null ? methods : [.. methods, .. screenMethods(ticks)];
    }

    // A client can stop a run between the frame that asked a glyph for and the frame that draws it, and the
    // report the run leaves is of the scene it last drew. Those frames are drawn here, after the serve has
    // ended: the world stays where the client left it, no tick runs, and only what was already asked for
    // arrives. Without them a run stopped on a tick whose digits were new reads as a scene it never drew.
    private static FrameReport SettleWhatTheLastFrameAskedFor(
        GameHost host, SceneView view, GlyphWorkThread loading, FrameReport drawn, TimeSpan longestWait)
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

#if MERCATOR_DEVELOPMENT_TOOLS
    // The tools over the scene, or none at all where the mode is off. This call is the only one of the run
    // that reaches their assembly, and its body is the only one that names a type of theirs, so a run with
    // the mode off never loads it (progress.md, T1, the decision record).
    private static DevelopmentToolsOverTheScene? TheToolsOverTheScene(
        bool inModDevelopment,
        SampleSceneArguments arguments,
        string content,
        GameHost host,
        PackSet packs,
        JsonLinesLog log,
        SceneInterface ui,
        TheRecordingTheSampleScrubs? scrubbed) =>
        inModDevelopment
            ? DevelopmentToolsOverTheScene.Over(
                host,
                packs,
                RootsFor(arguments.Modded, content, inModDevelopment: true),
                TheModulesItsPacksAreReadWith,
                LoadOrderFor(arguments.Modded, inModDevelopment: true),
                log,
                ui.Screens,
                ui.Themes,
                ui.Texts ?? throw new InvalidOperationException(
                    "A run in mod-development mode reads its wording, which this one has no library for."),
                scrubbed)
            : null;

    // The glyphs one pass of the loading thread carries to the GPU: the scene's and the note box's, and the
    // tools' where the run composed any.
    private static void GlyphsToTheGpu(
        SceneView view, TheMomentsOfTheSample? moments, DevelopmentToolsOverTheScene? tools)
    {
        GlyphsToTheGpu(view, moments);
        tools?.SendGlyphsToTheGpu();
    }

    // What a client may ask the tools' own screen over the control API, and nothing for a run that composed
    // no tools: their widget tree read as JSON and driven by widget ID, which is how an agent sees a modder's
    // saved layout arrive without a window being opened (.claude/rules/visibility.md). The reads are served
    // by the frame the tools draw, so a request is answered the tree that frame laid out.
    private static Func<DrivenTicks, IReadOnlyList<(string Name, ControlMethod Method)>>?
        TheToolsScreenMethodsOf(DevelopmentToolsOverTheScene? tools) =>
        tools is null
            ? null
            : ticks => ScreenControl.MethodsFor(
                () => tools.ReadsWhileTheToolsAreOpen,
                () => tools.AtMilliseconds,
                () => ticks.Draw(Background),
                tools.ClickAndGiveWhatIsBound);

    // What the tools add to the control a run serves, and nothing of any of it for a run that composed none:
    // their screen's own methods, the console being told which of the run's methods it may run from inside
    // the frame it is drawn in (DevelopmentToolsOverTheScene.RunsTheseFromItsConsole), and how many of their
    // atlas pages the teardown still has to wait for (TheLastGlyphsLanded).
    private static ControlTheToolsAdd TheControlTheToolsAdd(DevelopmentToolsOverTheScene? tools) =>
        tools is null
            ? default
            : new ControlTheToolsAdd(
                TheToolsScreenMethodsOf(tools),
                tools.RunsTheseFromItsConsole,
                () => tools.PagesWaitingForTheGpu,
                tools.TheRunDrewItsLastFrame);

    // What the tools read off the world the run builds, for the panel that lists its tunables, and nothing
    // for a run that composed no tools.
    private static Func<World, SubmitOrder, Action<long>?>? TheToolsStepOf(
        DevelopmentToolsOverTheScene? tools) =>
        tools is not null ? tools.WhileTheWorldIsBuilt : null;

    // What the tools showed over the scene: the frame the run reached after the line's own key press opened
    // them, what that frame drew of them, and what their panel listed. A run that composed no tools drew the
    // scene alone, whatever its line asked for, which is what a release build of a game does.
    private static (FrameReport Frame, ToolsDrawn Drawn, string? Tunables, Func<ReloadsSeen> Reloads)
        WhatTheToolsShowed(
        GameHost host,
        DevelopmentToolsOverTheScene? tools,
        GlyphWorkThread loading,
        SampleSceneArguments arguments,
        TimeSpan longestWait,
        FrameReport frame)
    {
        if (tools is null)
        {
            return (frame, default, null, NoReloads);
        }

        var drawn = arguments.OpenTheTools
            ? OpenTheToolsAndDrawUntilTheyAre(host, tools, loading, longestWait)
            : frame;
        return (drawn, tools.Drawn, tools.TunablesListed, () => tools.Reloads);
    }

    // Presses the key the tools' own pack binds, pumps the frame that answers it, lets the key go again, and
    // draws on until every glyph the tools asked for is on the GPU and written: a picture of them is a
    // picture of the whole panel and not of the frame their first characters were asked for. The key is
    // asked of the bindings rather than named here, so a pack that rebinds the tools moves this press too.
    private static FrameReport OpenTheToolsAndDrawUntilTheyAre(
        GameHost host,
        DevelopmentToolsOverTheScene tools,
        GlyphWorkThread loading,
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

        ThrowIfTheGlyphsFailed(loading);
        if (!tools.AreOpen)
        {
            throw new InvalidOperationException(
                "The key the tools' pack binds was pressed, but the tools did not open.");
        }

        if (!tools.Ready)
        {
            throw new InvalidOperationException(
                host.StopRequested
                    ? "The run was told to stop before the text of the tools it opened was drawn."
                    : $"The tools were opened, but their text was not drawn within {longestWait}.");
        }

        return drawn;
    }

#endif
    // A windowed run draws on until the window is closed. NextFrame pumps the events, so closing and resizing
    // are the host's own lifetime handling and nothing this program repeats.
    private static FrameReport DrawUntilClosed(GameHost host, GlyphWorkThread loading, FrameReport drawn)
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
