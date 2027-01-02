// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using Mercator.Content;
using Mercator.Core;
using Mercator.Core.Jobs;
using Mercator.Host;
using Mercator.Net;
using Mercator.Platform;
using Mercator.Render;
using Mercator.Session;
using Mercator.Sim;
using Mercator.UI;
using IdleGame;
using IdleGame.Presentation;

namespace Mercator.Cli;

/// <summary>
/// How the idle game is composed for its drawn scene, and brought to the point where a frame of it can be
/// measured: its packs, the defs, rules, materials, screens, look and wording they hold, the host its frames
/// are drawn through, and the world, views and session behind them. Every part of it is the game's own,
/// reached through the public API a game in a repository of its own reaches it by; none of it runs on a
/// measured frame (<see cref="IdleGameFrameLoad.Start"/>).
/// </summary>
internal sealed partial class IdleGameFrameLoad
{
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

    // The game's packs in the order a player's machine loads them: the engine's navigation keys under
    // everything, then the game's own pack, its look, its screens and its keys, and last the generated pack
    // that opens the game at a normal crowd, which loads exactly where a mod does
    // (IdleGame.Run.IdleGameRun.TheRootsOf).
    private static PackSet OpenTheGamesPacks()
    {
        var beside = Path.Combine(AppContext.BaseDirectory, "samples");
        ImmutableArray<string> roots =
        [
            Path.Combine(beside, "mercator.ui"),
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

        return new IdleGameContent(
            load.Database!, load.Rules, materials, TheLookOfTheScreens(themes, texts, screens));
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
                RendererSettings.DefaultUploadBytesPerFrame)
            {
                SamplesPerPixel = 1,
            },
            Width,
            Height,
            art: new PackArt(_packs.Lookup).Open);

    // The world, its views and the session behind them, built on the thread that owns the world, which is
    // where a module's own connect hook runs and the only place a view may subscribe before the first
    // publication.
    private SessionPort PlayTheGame(JobScheduler jobs, IdleGameContent content)
    {
        var world = new WorldBuilder([new IdleModule()])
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
        _workshops.Open(_host, world);
        _readings.Open(_host, world);
        var session = TheSessionOf(world);
        return new SessionPort(session.TryAdvance, session.Submit, () => session.Tick, world.StateHashNow);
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

    // What one load of the game's packs gave: the defs and rules the world is built from, the table a frame
    // resolves the yard's material from, and everything the screens are read, styled, worded and drawn with.
    private sealed record IdleGameContent(
        DefDatabase Defs, CompiledRules Rules, PackMaterials Materials, ScreenLook Look);
}
