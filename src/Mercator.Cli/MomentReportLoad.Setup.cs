// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using Mercator.Content;
using Mercator.Core;
using Mercator.Core.Jobs;
using Mercator.Host;
using Mercator.Moments;
using Mercator.Platform;
using Mercator.Render;
using Mercator.Reports;
using Mercator.Sim;
using Mercator.UI;
using SampleBasePack;
using SampleScene.Presentation;

namespace Mercator.Cli;

/// <summary>
/// How the report-flow scene is put together and brought to the point where a frame can be measured: the
/// sample's packs with the report pack in the load order, its look, its world beside the representative
/// snapshot grid, the host and the two views, and the setup frames that carry the scene and the note box's
/// own glyphs to the GPU. None of it runs on a measured frame.
/// </summary>
internal sealed partial class MomentReportLoad
{
    /// <summary>
    /// The frames a pass draws before the measured ones, the drawn scenes' own: something of SDL's or the
    /// runtime's is paid once between the 64th and the 512th frame (<see cref="PresentationSuite"/>).
    /// </summary>
    internal const int Warmup = 512;

    /// <summary>
    /// The measured frames a pass runs before it asks whether the flow has finished: the 10,000 the
    /// acceptance asks of every drawn scene, rounded up to a whole power of two.
    /// </summary>
    internal const int Measured = 10_240;

    /// <summary>
    /// The most measured frames one pass may run. The window stays open until both reports have ended, which
    /// spans a capture, a copy of a million-row world, two saves of it and a held write; on the owner's PC a
    /// frame of this scene is tens of microseconds, which puts that span in the thousands of frames. This
    /// leaves room for a far slower machine and still ends a pass whose report never comes, which then faults
    /// rather than passing quietly (<see cref="Faults"/>).
    /// </summary>
    internal const int MostMeasured = Measured + MostExtraFrames;

    /// <summary>The frames a pass may run past its count while the flow is still going.</summary>
    internal const int MostExtraFrames = 200_000;

    /// <summary>The lines the scene's own log writes in one tick, the sample program's own bound.</summary>
    private const int LogLinesPerTick = 64;

    /// <summary>The scene's own folder for the reports a pass collects, under the temporary folder.</summary>
    internal static string TheReportsFolder(string name) =>
        Path.Combine(Path.GetTempPath(), "mercator-bench", name);

    /// <summary>
    /// Builds the world and the session, opens both views, and draws until every resource the scene needs is
    /// on the GPU and the session has published a tick.
    /// </summary>
    /// <exception cref="InvalidOperationException">The scene was never ready, naming what was unfinished.</exception>
    internal void StartTheSession(TimeProvider time)
    {
        if (!_host.Bindings.TryKey(MomentReporting.ReportAction, out _reportKey))
        {
            throw new InvalidOperationException(
                $"No loaded pack binds a key to {MomentReporting.ReportAction}, so there is none to press.");
        }

        _host.StartSimulation(
            Workers, OrderCapacity, OrderPayloadBytes, jobs => PlayTheSampleWorld(jobs, time));
        HostStart.Until(() => _host.Tick > 0);
        _host.QueueSpeed(Rate);
        HostStart.Until(() => _host.TryReadSpeed(out _appliedRate, out _));

        // The first frame is what makes the content's GPU resources, so the thread that rasterizes glyphs
        // exists only once there is a drawer for it to feed.
        var first = DrawTheHostsFrame();
        _work = new SceneWorkThread(SceneWorkThread.GlyphWork, this.GlyphsToTheGpu);
        DrawUntilTheSceneIsReady(first);

        // Once the box is built, bound and laid out, and before any frame draws it: the first write of its
        // draw list walks the whole widget drawing path, which the frame of the first press used to pay for
        // (MomentsOverAHost.WriteTheBoxsDrawListOnce).
        _moments.WriteTheBoxsDrawListOnce();

        // The parts of a press are read off the frame's own zones, so the scene draws with a profiler
        // whether or not a bench row gave it one. A pass replaces this with its own, which is where a hitch
        // capture keeps the zones of a slow frame too (FrameTick).
        _host.Profiler = new Profiler(time, FrameHitches.ZonesAFrame);

        // Read once the scene stands and before the first warm-up frame, so what the pass reports as still
        // held afterwards is measured against a run that had drawn its scene and collected no report.
        _memoryHeldBeforeTheFlow = GC.GetTotalMemory(forceFullCollection: true);
    }

    // What one pass draws with, built in the order it has to be: the view models the load checks a layout's
    // bindings against, the libraries the screens and the theme are published into, the look of the scene and
    // the note box over it. The host is handed in because the packs' binding defs are read into its own
    // bindings, as they are in the sample's own program.
    private Composed Compose(PackSet packs, GameHost host, MomentReportLimits limits)
    {
        var views = new ViewModelTypes();
        MomentsOverAHost.RegisterTheViewModel(views);
        var screens = new ScreenLibrary(new WidgetTypes(), views);
        var themes = new ThemeLibrary();
        var read = TheLookOfTheScene(packs, host.Bindings, screens, themes);
        return new Composed(
            new SceneView(
                SampleSceneModule.DefaultFigures,
                PublicationHandover<PublishedSceneFigure>.MinimumBufferCount,
                read.Look),
            MomentsOverAHost.Over(
                host,
                _log,
                screens,
                themes,
                read.Fonts,
                read.Font,
                read.Face,
                _shape.ReportsFolder,
                limits,
                _recentLog,
                TheFactsOfThisRun(packs, read.Content),
                this.CopyTheWorld),
            read.Content);
    }

    // The packs a run loads, in load order: the sample's own, then the report's, whose binding def is the key
    // a moment is collected on and whose layout and theme the note box is built out of.
    private static PackSet OpenThePacks()
    {
        ImmutableArray<string> roots =
            [.. SamplePacks.RootsFor(modded: false, SamplePacks.BesideTheProgram), MomentsOverAHost.ThePackItAdds];
        ImmutableArray<string> order =
            [.. SamplePacks.LoadOrderFor(modded: false), MomentsOverAHost.ThePackIdItAdds];
        var packs = PackSet.Open(roots, playerOrder: order);
        if (packs.Ok)
        {
            return packs;
        }

        var errors = string.Join("; ", packs.Errors.Select(error => error.Message));
        packs.Dispose();
        throw new InvalidOperationException(
            $"The sample's packs under '{string.Join("', '", roots)}' could not be loaded: {errors}");
    }

    // The host the scene draws through: the window the shape asked for, over the sample's own buffers, reading
    // the pictures its materials name out of the sample's packs. A title only for the visible window, because
    // a host given none renders offscreen (GameHost).
    private GameHost TheHost(PackSet packs) =>
        new(
            _log,
            new RendererSettings(
                _shape.FramesInFlight,
                SceneView.MostMarkers + SampleSceneModule.DefaultFigures + MomentsOverAHost.MostSpritesAFrame,
                RendererSettings.DefaultUploadBytesPerFrame)
            {
                SamplesPerPixel = 1,
            },
            _shape.Width,
            _shape.Height,
            windowTitle: _shape.VisibleWindow ? WindowTitle : null,
            visible: _shape.VisibleWindow,
            art: new PackArt(packs.Lookup).Open);

    /// <summary>What the owner sees in the title bar of the visible run the acceptance asks for.</summary>
    internal static string WindowTitle => "Mercator moment report scene";

    // The look of the sample's scene and of the note box, read out of the packs the way the sample's own
    // program reads them: the defs are bound and checked here, on the thread that opened the packs, and the
    // material table, the screens, the theme and the key the report is collected on all come out of that one
    // load.
    private SceneRead TheLookOfTheScene(
        PackSet packs, InputBindings bindings, ScreenLibrary screens, ThemeLibrary themes)
    {
        IModule[] modules =
        [
            new EngineDefsModule(), new AudioDefsModule(), new SampleModule(), new PresentationDefsModule(),
            new MomentReportLookModule(),
        ];
        var defTypes = ModuleDefTypes.Of(modules);
        var materials = new PackMaterials();
        var load = ContentLoad.Of(
            packs,
            defTypes,
            ModuleRuleValues.Of(modules),
            materials.Load,
            bindings.Load,
            themes.Load,
            screens.Load);
        if (!load.Ok)
        {
            throw new InvalidOperationException(
                "The look of the report scene could not be read: "
                + string.Join("; ", load.Errors.Select(error => error.Message)));
        }

        var fonts = new FontLibrary(TrueTypeFonts.Read, LargestFontBytes, _log.CreateLogger("bench:text"));
        var registered = fonts.RegisterFromPacks(packs.Lookup, SceneView.TickFont);
        if (registered.Error is { } error)
        {
            throw new InvalidOperationException($"The sample's font could not be found in its packs: {error}.");
        }

        fonts.Load();
        if (!fonts.TryFace(registered.Font, out var face))
        {
            throw new InvalidOperationException("The sample's font was registered but never read.");
        }

        return new SceneRead(
            new SceneLook(
                materials,
                new GlyphSupply(
                    new GlyphAtlas(SceneAtlasPageSize, pageCount: 1, padding: 1),
                    fonts,
                    SceneGlyphPixelsPerFrame,
                    _log.CreateLogger("bench:scene-text")),
                registered.Font,
                face),
            fonts,
            registered.Font,
            face,
            ContentFingerprint.Of(load, packs, defTypes, [], []));
    }

    // What the run says of itself in every report it writes: the game, the packs it loaded in order and the
    // fingerprint of the content they came to, which is what a reader of a bundle compares against his own.
    private static RunFacts TheFactsOfThisRun(PackSet packs, ContentFingerprint content) =>
        new()
        {
            Game = "mercator bench: the report flow over the sample",
            Packs = [.. packs.Packs.Select(
                pack => new Mercator.Reports.VersionedId(
                    pack.Manifest.Id, pack.Manifest.Version.ToString()))],
            ContentFingerprint = content.ToString(),
        };

    // The sample's world and session, built on the pool the host made, with both views opened on the thread
    // that owns the world: the sample's first, because it gives the scene and interface passes their cameras,
    // and the note box's after it, so the box lands over everything the frame already holds. The grid beside
    // the sample's own module is the representative snapshot world the report's save copies
    // (work/report-hotkey/goal.md, Performance).
    private SessionPort PlayTheSampleWorld(JobScheduler jobs, TimeProvider time)
    {
        _world = new WorldBuilder([new SampleSceneModule(), _grid])
        {
            Seed = new WorldSeed(1),
            Time = time,
            Log = _log,
            Metrics = _metrics,
            Jobs = jobs,
            Profiler = new Profiler(time, capacity: 8),
            ChunkSize = 16,
            MaximumLiveEntityIds = SampleSceneModule.DefaultFigures,
            TimedTickCapacity = 1,
        }.Build();
        _view.Open(_host, _world);
        _moments.DrawOverWhateverIsShowing();
        _host.InputStep = _moments.WhatTheReportTook;
        _session = OnePlayerSession.Over(_world, null);
        return new SessionPort(
            _session.TryAdvance, _session.Submit, () => _session.Tick, _world.StateHashNow);
    }

    // Frames and glyph passes in turn until the scene holds every resource it draws with and the session has
    // published a tick. No frame waits for a resource: each draws what has arrived and asks the glyph thread
    // for the rest, which is the policy a game keeps (design section 4.2).
    private void DrawUntilTheSceneIsReady(FrameReport report)
    {
        for (var frame = 0; frame < MostSetupFrames; frame++)
        {
            if (WhatTheSceneIsMissing(report) is { Length: 0 })
            {
                _setupFrames = frame;
                return;
            }

            if (_work!.Failure is { } failure)
            {
                throw new InvalidOperationException("The report scene could not rasterize its glyphs.", failure);
            }

            report = DrawTheHostsFrame();
            _work.Wake();
        }

        throw new InvalidOperationException(
            $"The report scene was not ready after {MostSetupFrames} frames: " + WhatTheSceneIsMissing(report));
    }

    // What a setup frame is still waiting for, in the words its failure prints. Empty once the frame holds
    // the whole scene.
    private string WhatTheSceneIsMissing(FrameReport report)
    {
        var missing = new List<string>(4);
        if (_view.Readiness is { Ready: false } readiness)
        {
            missing.Add($"the sample's scene was unfinished: {readiness.Unfinished()}");
        }

        // The frame step makes one piece of what a press needs a frame, so the scene stands up over as many
        // frames as there are pieces: a run that began measuring before the last of them would be measuring
        // the preparation instead of the warmed path (MomentReporting.PrepareOnePieceOfWhatAPressNeeds).
        if (!_moments.ThePressIsPreparedFor)
        {
            missing.Add("the one-time work the report's first press needs was still being prepared");
        }

        // The preparation takes one picture and lets it go, and that picture is written on the capture's own
        // thread over the frames that follow. A press that landed while it was still being written would
        // share the capture with it, and the flow would be timing two pictures where it means to time one
        // (MomentReporting.TakeOnePictureAhead).
        if (_host.PicturesBeingWritten > 0)
        {
            missing.Add("the picture taken before the first press was still being written");
        }

        if (_host.Report.PublicationTick is null)
        {
            missing.Add("the sample's session had published no tick");
        }

        if (report.SpritesSkipped > 0)
        {
            missing.Add(FormattableString.Invariant(
                $"the frame skipped {report.SpritesSkipped} sprites for want of a picture"));
        }

        return string.Join("; ", missing);
    }

    // The glyphs one pass of the loading thread carries to the GPU: the scene's own tick digits and the note
    // box's words, which arrive when the box first opens.
    private void GlyphsToTheGpu() => _ = _view.SendGlyphsToTheGpu() + _moments.SendGlyphsToTheGpu();

    // The renderer carries an atlas page's rows to the GPU over the frames that follow and refuses to release
    // the texture while it is still writing to it, so a scene thrown away before its copies landed draws empty
    // frames until they have.
    private void DrawUntilTheGpuHasEverything()
    {
        for (var frame = 0; frame < MostSetupFrames && _moments?.PagesWaitingForTheGpu > 0; frame++)
        {
            _ = DrawTheHostsFrame();
        }
    }

    // What one load of the scene's content came to: the look a frame draws through, the fonts and face the
    // note box is built on, and the fingerprint every report names.
    /// <summary>What one composition of the scene came to, which the constructor keeps.</summary>
    private readonly record struct Composed(SceneView View, MomentsOverAHost Moments, ContentFingerprint Content);

    private readonly record struct SceneRead(
        SceneLook Look, FontLibrary Fonts, int Font, IFontFace Face, ContentFingerprint Content);
}
