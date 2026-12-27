// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;
using Economicon.Core;
using Economicon.Core.Jobs;
using Economicon.Host;
using System.Collections.Immutable;
using Economicon.Net;
using Economicon.Platform;
using Economicon.Render;
using Economicon.Session;
using Economicon.Sim;
using Economicon.UI;
using IdleGame;
using IdleGame.Presentation;
using Microsoft.Extensions.Logging;

namespace Economicon.Cli;

/// <summary>
/// The frame the idle game really draws, measured at the size its budget is a promise about: a normal game of
/// a thousand workshops at 2560x1440, its yard and one of its own screens drawn from the publications its
/// simulation hands over, at design section 9's frame (work/m7-sample-game/goal.md, <c>Performance</c>).
/// Every part of the game here is the game's own - the module its world is built from, the view that draws its
/// workshops, the screens its packs declare and the look and wording those packs give them - reached through
/// the public host, renderer, content and interface API a game in a repository of its own reaches them by.
/// The composition is this scene's, as <see cref="FrameLoad"/>'s is of the sample scene: a benchmark composes
/// a game rather than starting its program.
/// </summary>
internal sealed partial class IdleGameFrameLoad : IDisposable
{
    /// <summary>The frame's width in pixels: the screen the frame budget is stated at.</summary>
    internal const int Width = 2560;

    /// <summary>The frame's height in pixels.</summary>
    internal const int Height = 1440;

    /// <summary>
    /// The frames a pass draws before the measured ones: the 512 the engine's own drawn scenes take, because
    /// something of SDL's or the runtime's is paid once between the 64th and the 512th frame
    /// (<see cref="PresentationSuite"/>).
    /// </summary>
    internal const int Warmup = 512;

    /// <summary>
    /// The measured frames a pass draws: the 10,000 the epic asks of every drawn scene, rounded up to a whole
    /// power of two (work/m4-frame-bench/goal.md, <c>Done when</c>, item 1).
    /// </summary>
    internal const int Measured = 10_240;

    /// <summary>
    /// How many frames the GPU may have pending at once: the depth the game's own program runs at, which is
    /// what a player's frames are pipelined to.
    /// </summary>
    internal const int FramesInFlight = 2;

    // The game's own numbers for its host, as its program states them: one simulation worker beside the
    // thread that draws, and rings deep enough for the orders and speed controls a player's clicks become.
    private const int Workers = 1;
    private const int OrderCapacity = 16;
    private const int OrderPayloadBytes = 128;

    // The world's own tick timing, measured in the profiler's zones: one tick is in flight at a time.
    private const int ProfilerZones = 8;
    private const int TimedTicks = 1;

    // What the screens are read and drawn with, the game's own numbers again: room for a font file of any
    // size a pack ships, one atlas page wide enough for the two sizes the theme names, a frame's share of
    // rasterizing, and the frames a switch of the look may take to warm.
    private const int LargestFontBytes = 4 * 1024 * 1024;
    private const int AtlasPageSize = 1024;
    private const int GlyphPixelsPerFrame = 4096;
    private const int MostFramesAWarmingTakes = 60;

    // The one font the screens' theme names, which is the first and only one registered from the packs.
    private const int TheOnlyFont = 0;

    // The frames setup may take to bring the yard's pictures, the screen's glyphs and the first publication
    // in. Generous, as the sample scene's is: a scene that will never be ready fails here rather than
    // measuring a half-drawn frame.
    private const int MostSetupFrames = 4_096;

    // The crowd the budget is a promise about, and the folder of the pack that opens the game at it: the
    // same generated pack the game's tick scenarios open their world with, loaded here as a pack over the
    // game's own, exactly as a mod of a player's is (IdleGameLoad).
    private static readonly IdleGameCrowd Crowd = IdleGameCrowd.ANormalGame;

    private readonly JsonLinesLog _log = new(Stream.Null, world: 1, LogLevel.Information);
    private readonly MetricSampler _metrics = new(capacity: 8);

    private PackSet _packs = null!;
    private GameHost _host = null!;
    private WorkshopsView _workshops = null!;
    private GameReadings _readings = null!;
    private GameScreens _screens = null!;
    private ScreenLook _look = null!;
    private TextWorkThread? _glyphs;
    private World _world = null!;
    private FramePass? _pass;
    private FrameReport _render = null!;

    private int _appliedRate;
    private int _frames;
    private int _setupFrames;
    private int _measuredFrames;
    private int _framesWithNoPublicationTick;
    private int _framesWithViewsOnDifferentTicks;
    private int _framesShortOfTheYard;
    private int _frameWaits;
    private int _sprites;
    private int _screenSprites;
    private long _firstShownTick = -1;
    private long _lastShownTick = -1;

    /// <summary>What a frame is painted over where nothing of the game is drawn: the game's own background.</summary>
    private static Rgba Background => new(16, 16, 20, 255);

    /// <summary>
    /// Opens the game's packs, builds its world, view and screens, draws until the yard's pictures, the
    /// screen's glyphs and the first publication are all there, and answers with the frame the pass runs.
    /// </summary>
    /// <exception cref="InvalidOperationException">
    /// The game's content could not be read, or the scene was never ready, in which case the message names
    /// what was still missing.
    /// </exception>
    internal Action<long> Start(TimeProvider time)
    {
        _packs = OpenTheGamesPacks();
        var content = TheContentOfThePacks();
        _workshops = new WorkshopsView(
            Crowd.Workshops, PublicationHandover<long>.MinimumBufferCount, content.Materials);
        _readings = TheReadingsOf(content.Defs);
        _host = TheHost();
        _host.StartSimulation(
            Workers, OrderCapacity, OrderPayloadBytes, jobs => PlayTheGame(jobs, content));
        HostStart.Until(() => _host.Tick > 0);
        _host.QueueSpeed(CatchUp.TicksPerSecond);
        HostStart.Until(() => _host.TryReadSpeed(out _appliedRate, out _));

        // The screen is built out of the pack and the look is put on with it, both before the first frame and
        // on this thread: building a screen reads the loaded defs and never belongs on the thread that draws
        // (design section 4.2).
        _screens = new GameScreens(_look, _readings);
        _screens.Show(GameScreens.Workshops);
        _screens.Open(_host);
        _look.Switching.Begin(
            _look.Content.Switching(GameScreens.Dusk, _look.Texts.DefaultLanguage), UiScale.One);

        // The thread the glyphs are rasterized and carried to the GPU on, as the game's own program gives
        // them one: a frame asks for a pass and waits for none of it.
        _glyphs = new TextWorkThread(() => _screens.SendGlyphsToTheGpu());
        DrawUntilTheGameIsOnScreen();
        _pass = new FramePass(
            Frame, Evidence, () => _render.CompletedFrame, _host.CompletedFrameTime, Drain, time);

        // Every stage of the host's own frame is then recorded inside the pass's frame zone, so a captured
        // hitch says which part of the frame was slow (Economicon.Host.FrameZones).
        _host.Profiler = _pass.Zones;
        return _pass.Tick;
    }

    public void Dispose()
    {
        // The glyph thread first: its passes carry atlas pages into the host's own renderer, so it stops
        // before the host that owns them.
        _glyphs?.Dispose();
        _screens?.Dispose();
        _host?.Dispose();
        _packs?.Dispose();
        _metrics.Dispose();
        _log.Dispose();
    }

    // The game's packs in the order a player's machine loads them: the engine's navigation keys under
    // everything, then the game's own pack, its look, its screens and its keys, and last the generated pack
    // that opens the game at a normal crowd, which loads exactly where a mod does
    // (IdleGame.Run.IdleGameRun.TheRootsOf).
    private static PackSet OpenTheGamesPacks()
    {
        var beside = Path.Combine(AppContext.BaseDirectory, "samples");
        ImmutableArray<string> roots =
        [
            Path.Combine(beside, "economicon.ui"),
            Path.Combine(beside, "IdleGame", "pack"),
            Path.Combine(beside, "IdleGameLook"),
            Path.Combine(beside, "IdleGameScreens"),
            Path.Combine(beside, "IdleGameKeys"),
            IdleGameLoad.PackFolderOf(Crowd),
        ];
        var packs = PackSet.Open(roots);
        if (packs.Ok)
        {
            return packs;
        }

        var errors = string.Join("; ", packs.Errors.Select(error => error.Message));
        packs.Dispose();
        throw new InvalidOperationException(
            $"The idle game's packs under '{string.Join("', '", roots)}' could not be loaded: {errors}");
    }

    // What a screen shows and what a price chart plots, sized from the content just read, as the game's own
    // program sizes them: a pack that brings a good, a kind of workshop or an upgrade of its own is shown
    // like any other (IdleGame.Run.IdleGameRun.TheReadings).
    private static GameReadings TheReadingsOf(DefDatabase defs) =>
        new(PublicationHandover<long>.MinimumBufferCount,
            [.. defs.AllOf<GoodDef>().Select(good => good.Def.Label)],
            [.. defs.AllOf<WorkshopKindDef>().Select(kind => kind.Def.Label)],
            [.. defs.AllOf<UpgradeDef>()
                .Select(upgrade => new ShownUpgrade(upgrade.Def.Label, upgrade.Def.Cost))]);

    // Nothing the game's theme styles names an icon, so being asked for one means a style of some pack named
    // one and this scene has no renderer to read it with outside a frame.
    private static ArtTexture NoIconIsAsked(NamespacedId icon) =>
        throw new InvalidOperationException(
            $"A style of the idle game's theme names icon '{icon}', and the game draws no themed icons.");

    // Everything the packs said, read once on this thread: the defs and rules the world is built from, the
    // table a frame resolves the yard's material from, and the screens, their look and their wording. The
    // def types come from the game's own module and the two this binary brings for the look and the screens,
    // which is what the game's own program registers from its own side (IdleGameLookModule).
    private IdleGameContent TheContentOfThePacks()
    {
        IModule[] modules =
        [
            new IdleModule(), new IdleGameLookModule(), new PresentationDefsModule(),
        ];
        var materials = new PackMaterials();
        var themes = new ThemeLibrary();
        var texts = new TextLibrary(_log.CreateLogger("engine:text"));
        var screens = new ScreenLibrary(new WidgetTypes(), TheViewModelTheScreensRead());
        var bindings = new InputBindings();
        var load = ContentLoad.Of(
            _packs,
            ModuleDefTypes.Of(modules),
            ModuleRuleValues.Of(modules),
            materials.Load,
            bindings.Load,
            themes.Load,
            texts.Load,
            screens.Load);
        if (!load.Ok)
        {
            throw new InvalidOperationException(
                "The idle game's content could not be read: "
                + string.Join("; ", load.Errors.Select(error => error.Message)));
        }

        _look = TheLookOfTheScreens(themes, texts, screens);
        return new IdleGameContent(load.Database!, load.Rules, materials);
    }

    // The view model the game's layouts name, registered as the game's own program registers it: a widget
    // bound to a name the view model has not is a fault of the pack, caught when the layout loads.
    private static ViewModelTypes TheViewModelTheScreensRead()
    {
        var views = new ViewModelTypes();
        views.Register(new NamespacedId("idle.screens:screens"), ViewModelType.Of<GameReadings>(GameScreens.View));
        return views;
    }

    // Everything the screens are styled, worded and drawn with: the font the theme's styles name, read here
    // and not on a frame, and the switch that carries the look onto the screen.
    private ScreenLook TheLookOfTheScreens(
        ThemeLibrary themes, TextLibrary texts, ScreenLibrary screens)
    {
        var fonts = new FontLibrary(
            TrueTypeFonts.Read, LargestFontBytes, _log.CreateLogger("engine:text"));
        var presentation = new PresentationContent(themes, fonts, _packs.Lookup, NoIconIsAsked);
        var faults = new List<ContentError>();
        var registered = presentation.RegisterTheFontsTheStylesName(faults);
        if (faults.Count > 0)
        {
            throw new InvalidOperationException(
                "The fonts the idle game's theme names could not be read: "
                + string.Join("; ", faults.Select(fault => fault.Message)));
        }

        if (registered != 1)
        {
            throw new InvalidOperationException(
                $"The idle game's theme names {registered} fonts, and its screens are drawn from one.");
        }

        fonts.Load();
        if (!fonts.TryFace(TheOnlyFont, out var face))
        {
            throw new InvalidOperationException(
                $"The idle game's font '{GameScreens.BodyFont}' was registered but could not be read.");
        }

        var glyphs = new GlyphSupply(
            new GlyphAtlas(AtlasPageSize, pageCount: 1, padding: 1),
            fonts,
            GlyphPixelsPerFrame,
            _log.CreateLogger("engine:text"));
        return new ScreenLook
        {
            Screens = screens,
            Texts = texts,
            Content = presentation,
            Switching = new PresentationSwitch(
                texts, fonts, glyphs, MostFramesAWarmingTakes, _log.CreateLogger("engine:ui")),
            Glyphs = glyphs,
            Face = face,
        };
    }

    // The host the game draws through: an invisible target of the size the budget is stated at, with room
    // for every workshop a normal game stands and for the screen drawn over them, reading the pictures the
    // yard's materials name out of the game's own packs. The game's own program sizes its renderer the same
    // way (IdleGame.Run.IdleGameRun.TheHost).
    private GameHost TheHost() =>
        new(_log,
            new RendererSettings(
                FramesInFlight,
                Crowd.Workshops + GameScreens.MostSprites,
                RendererSettings.DefaultUploadBytesPerFrame),
            Width,
            Height,
            art: new PackArt(_packs.Lookup).Open);

    // The world, its views and the session behind them, built on the thread that owns the world, which is
    // where a module's own connect hook runs and the only place a view may subscribe before the first
    // publication.
    private SessionPort PlayTheGame(JobScheduler jobs, IdleGameContent content)
    {
        _world = new WorldBuilder([new IdleModule()])
        {
            // The seed the game's tick scenarios are measured with, so a pass draws the same game from one
            // run to the next.
            Seed = new WorldSeed(20_261_222),
            Time = TimeProvider.System,
            Log = _log,
            Metrics = _metrics,
            Jobs = jobs,
            Profiler = new Profiler(TimeProvider.System, ProfilerZones),
            Defs = content.Defs,
            Rules = content.Rules,
            ChunkSize = IdleGameLoad.ChunkSize,

            // Workshops are the only entities the game spawns, and the founding tick stands all of them at
            // once, so the world holds exactly the crowd's own and no tick has to grow a buffer.
            MaximumLiveEntityIds = Crowd.Workshops,
            StartingEntityRows = Crowd.Workshops,
            StartingEntityCommands = Crowd.Workshops,
            TimedTickCapacity = TimedTicks,
        }.Build();
        _workshops.Open(_host, _world);
        _readings.Open(_host, _world);
        var session = TheSessionOf(_world);
        return new SessionPort(session.TryAdvance, session.Submit, () => session.Tick, _world.StateHashNow);
    }

    // The session the game is advanced through, over a loopback transport of one peer, as the game's own
    // program builds it: this game is one player on one machine, and the frames are measured over the session
    // a player really plays through rather than over a bare world.
    private static PlaySession TheSessionOf(World world)
    {
        var network = new LoopbackNetwork(
            1, PlaySessionBuilder.DefaultMessageByteLimit, LoopbackNetwork.DefaultInboxByteCapacity);
        var types = new NamespacedId[world.CommandTypeCount];
        for (var order = 0; order < types.Length; order++)
        {
            types[order] = world.GetCommandType(order);
        }

        return new PlaySessionBuilder(world, network.PeerAt(0))
        {
            SlotCount = 1,
            TurnDelay = 1,
            CommandTypes = types,
        }.Build();
    }

    // Frames and glyph passes in turn until the yard's pictures are on the GPU, the screen is laid out in its
    // own look with every glyph its words asked for, and the session has published a tick. No frame waits for
    // any of it: each draws what has arrived and asks the glyph thread for the rest, which is the policy the
    // game itself keeps (design section 4.2). None of these frames is measured.
    private void DrawUntilTheGameIsOnScreen()
    {
        for (var frame = 0; frame < MostSetupFrames; frame++)
        {
            if (_glyphs!.Failure is { } failure)
            {
                throw new InvalidOperationException(
                    "The idle game's screen could not rasterize its glyphs.", failure);
            }

            if (WhatTheSceneIsMissing() is { Length: 0 })
            {
                _setupFrames = frame;

                // The last glyph pass asked for is waited out here and nowhere else: a measured frame never
                // waits, so the atlas has to be whole before the first of them.
                _glyphs.WaitForThePassAskedFor();
                return;
            }

            DrawOneFrame();
            _glyphs.Wake();
        }

        throw new InvalidOperationException(
            $"The idle game's frame was not ready after {MostSetupFrames} frames: {WhatTheSceneIsMissing()}");
    }

    // What a setup frame is still waiting for, in the words its failure prints. Empty once a frame holds the
    // whole game: the same state the game's own program calls played (IdleGame.Run.IdleGameRun.HasPlayed).
    private string WhatTheSceneIsMissing()
    {
        var missing = new List<string>(5);
        if (!_workshops.Ready)
        {
            missing.Add(
                _workshops.Failure is { } failure
                    ? $"the yard's pictures could not be read: {failure.Message}"
                    : "the yard's pictures had not reached the GPU");
        }

        if (_workshops.ShownTick is null)
        {
            missing.Add("the game had published no tick");
        }
        else if (_sprites != _workshops.Drawn)
        {
            missing.Add(FormattableString.Invariant(
                $"the frame drew {_sprites} of the yard's {_workshops.Drawn} workshops"));
        }

        if (_screens.LookInUse is null)
        {
            missing.Add("the screen was not yet drawn in its own look");
        }

        if (_screens.GlyphsPending != 0 || _screens.PagesWaitingForTheGpu != 0)
        {
            missing.Add(FormattableString.Invariant(
                $"{_screens.GlyphsPending} of the screen's glyphs were unrasterized and {_screens.PagesWaitingForTheGpu} atlas pages were still on their way"));
        }

        return string.Join("; ", missing);
    }

    // What one frame of the scene does: draw the yard and the screen over it from the publications the views
    // have taken, and observe the frame once the measured window has started. Nothing here allocates.
    private void Frame()
    {
        DrawOneFrame();

        // Asked for, never waited for: a measured frame that wanted a glyph it has not got draws without it
        // and the fault below reports that it did.
        _glyphs!.Wake();
        if (++_frames <= Warmup)
        {
            return;
        }

        _measuredFrames++;
        if (_render.CompletedFrame == _render.SubmittedFrame)
        {
            // The queue was drained when the frame ended, so this frame waited on the GPU for its own
            // submission instead of leaving it in flight (HeaviestWorldLoad counts the same thing).
            _frameWaits++;
        }

        if (_sprites != _workshops.Drawn)
        {
            _framesShortOfTheYard++;
        }

        // The yard's own view and not the host's common tick: this game draws through six views - the yard,
        // the four the screen's numbers come from and the screen itself - and on the frame a tick lands on
        // some of them have taken it and some still hold the one before, which the host reports as no common
        // tick at all (HostFrameReport.PublicationTick). The tick the frame drew the game at is the tick the
        // view that draws the game took.
        if (_workshops.ShownTick is not { } shown)
        {
            _framesWithNoPublicationTick++;
            return;
        }

        if (_host.Report.PublicationTick is null)
        {
            _framesWithViewsOnDifferentTicks++;
        }

        if (_firstShownTick < 0)
        {
            _firstShownTick = shown;
        }

        _lastShownTick = shown;
    }

    // One frame of the game, with what it drew copied out of the report the renderer refills every frame.
    private void DrawOneFrame()
    {
        _render = _host.NextFrame(Background);
        var scene = _render.Passes[(int)RenderPass.Scene];
        _sprites = scene.SpritesDrawn;
        _screenSprites = _render.Passes[(int)RenderPass.Ui].SpritesDrawn;
    }

    // Read straight after the frame the pass has just drawn, while the host's and the renderer's reports
    // still hold it: the pass keeps this until the GPU reports the frame finished (FrameEvidence).
    private FrameEvidence Evidence() => FrameEvidence.Of(_render, _workshops.ShownTick);

    // The pass ends with frames still in flight; draining them lets the last of them be measured too.
    private void Drain() => _host.WaitForFrame();

    // The defs, rules and materials one load of the game's packs gave, handed from the thread that read them
    // to the thread that owns the world.
    private sealed record IdleGameContent(DefDatabase Defs, CompiledRules Rules, PackMaterials Materials);
}
