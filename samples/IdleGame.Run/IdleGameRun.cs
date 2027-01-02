// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using System.Diagnostics;
using Mercator.Content;
using Mercator.Core;
using Mercator.Core.Jobs;
using Mercator.Host;
using Mercator.Mods;
using Mercator.Net;
using Mercator.Persistence;
using Mercator.Platform;
using Mercator.Render;
using Mercator.Session;
using Mercator.Sim;
using Mercator.UI;
using IdleGame.Presentation;
using Microsoft.Extensions.Logging;

namespace IdleGame.Run;

/// <summary>
/// The idle game, composed the way a game's own executable composes one: the pack beside the program, a
/// world holding the game's module, a session the sim advances through, and a host whose window the frames
/// are drawn into. A run is driven a frame at a time by whoever opened it. The window is shown, can be typed
/// into and carries the player's own input only where the line asked for one; every other run draws into a
/// target no display shows and takes the keyboard from nothing, so it disturbs nothing on the machine it
/// plays on.
/// </summary>
internal sealed class IdleGameRun : IDisposable
{
    /// <summary>
    /// How many workshops one game may stand at once, which is how many entities the world keeps room for:
    /// the normal game the frame budget is stated at (work/m7-idle-game/goal.md, *Performance*).
    /// </summary>
    public const int MostWorkshops = 1_000;

    // What the sim is advanced with: one worker beside the frame thread, and rings deep enough for the
    // orders and the speed controls a player's clicks become (the sizes the sample's own host uses).
    private const int Workers = 1;
    private const int OrderCapacity = 16;
    private const int OrderPayloadBytes = 128;

    // The world's own tick timing, measured in the profiler's zones: one tick is in flight at a time.
    private const int ProfilerZones = 8;
    private const int TimedTicks = 1;

    // The game's content is read into chunks of this many rows, the size every other load of the game uses
    // (src/Mercator.Cli/IdleGameLoad.cs).
    private const int ChunkSize = CoreLoadModule.ScenarioChunkSize;

    // What the screens are read and drawn with. The atlas holds one page wide enough for the two sizes the
    // theme names at the one font it names; the pixel budget is a frame's share of rasterizing, which runs
    // off the thread that draws; and a switch of the look may take up to a second of frames to warm.
    private const int LargestFontBytes = 4 * 1024 * 1024;
    private const int AtlasPageSize = 1024;
    private const int GlyphPixelsPerFrame = 4096;
    private const int MostFramesAWarmingTakes = 60;

    // How long a run draws on at its end while the atlas's last rows reach the GPU. A write lands a frame or
    // two after it is given (Mercator.Render, Texture), but on a busy PC the thread that carries it may not
    // run for many frames, so this is a time and not a count: it bounds a GPU that has stopped answering.
    private const int SecondsAnAtlasPageMayTakeToLand = 10;

    /// <summary>
    /// The one font the screens' theme names, which is the first and only one registered from the packs, so
    /// it is numbered zero. The text a frame draws is drawn from the number the theme's own style gives
    /// (<see cref="GameScreens"/>); this is the face the widgets measure their text with until it does.
    /// </summary>
    private const int TheOnlyFont = 0;

    /// <summary>
    /// The folder this game keeps one player's own files in, under whatever the system calls its per-user
    /// place. A plain name and not a path, because that is what a player sees
    /// (<see cref="PlayerFolder.ForGame"/>); the saves have a nesting of their own
    /// (<see cref="SaveSlots.DefaultFolder"/>), which predates the player folder.
    /// </summary>
    private const string TheGamesOwnFolder = "MercatorIdleGame";

    /// <summary>
    /// The earliest tick a frame can have drawn the game at. Before the world's first publication a frame is
    /// handed a lease of tick -1 with no rows at all (<see cref="ViewLease{T}"/>), which is a frame that drew
    /// no game rather than a game with nothing in it.
    /// </summary>
    private const long FirstPublishedTick = 0;

    private readonly JsonLinesLog _log;
    private readonly MetricSampler _metrics;
    private readonly PackSet _packs;
    private readonly GameHost _host;
    private readonly WorkshopsView _workshops;
    private readonly GameScreens _screens;
    private readonly ScreenLoadingThread _loading;
    private readonly GameReadings _readings;
    private readonly PriceHistory _prices;
    private readonly SaveSlots _slots;
    private readonly SavedGames _saves;
    private readonly PlayerChoices _choices;
    private readonly SettingsFile _settings;
    private readonly string _contentRoot;
    private readonly TimeAway _away;
    private readonly string? _loadRefused;

    // The screens the run's packs brought, which take the newest publication of their own once a frame.
    // Empty for a run with no pack of its own loaded, which is every run of the game alone.
    private readonly ImmutableArray<IPackScreens> _fromThePacks;

    private readonly DateTimeOffset? _savedAt;

    // Null where the run started a new game or the save it carried on had missed no tick at all.
    private readonly CatchingUp? _catchingUp;

    // The clock the screen's pointer is timed by, which is what a hover and a double click rest against.
    // Monotonic and the run's own, so nothing of the world's time reaches a screen, and one clock for both
    // hands: a click a client drives and a click of the real pointer are timed the same way.
    private readonly Stopwatch _since = Stopwatch.StartNew();

    // Where the interface's own copying, cutting and pasting go. A player cutting and pasting inside the
    // game's one field is cutting and pasting inside the game, as a developer in the engine's tools is
    // (src/Mercator.DevTools/DevelopmentTools.cs); reaching the PC's clipboard needs a seam the engine does
    // not have yet (work/m7-idle-game/questions.md, A17).
    private readonly InMemoryClipboard _clipboard = new();

    // The last frame's counts, copied out of the report the renderer refills every frame.
    private int _sprites;
    private int _spriteDrawCalls;
    private int _patches;
    private int _patchDrawCalls;
    private int _screenSprites;
    private int _screenDrawCalls;

    private IdleGameRun(
        JsonLinesLog log, MetricSampler metrics, PackSet packs, GameHost host, WorkshopsView workshops,
        GameScreens screens, ScreenLoadingThread loading, GameReadings readings, PriceHistory prices,
        SaveSlots slots, SavedGames saves, PlayerChoices choices, SettingsFile settings, string contentRoot,
        IdleGameArguments arguments, CarriedOn carriedOn, ImmutableArray<IPackScreens> fromThePacks)
    {
        _log = log;
        _metrics = metrics;
        _packs = packs;
        _host = host;
        _workshops = workshops;
        _screens = screens;
        _loading = loading;
        _readings = readings;
        _prices = prices;
        _slots = slots;
        _saves = saves;
        _choices = choices;
        _settings = settings;
        _contentRoot = contentRoot;
        this.Arguments = arguments;
        _fromThePacks = fromThePacks;
        (_away, _loadRefused, _savedAt, _catchingUp) = carriedOn;

        // Here and not beside the other presses (WhatAPressAsksFor), which are wired before a run exists: a
        // press on the stop button goes through the run's own StopCatchingUp, so whatever stops a catch-up
        // stops it by one path whether the press came from the screen, a key or an agent. It is wired
        // whether or not this run carried anything on, because the button is on the screen either way and a
        // press on it in a new game must do nothing rather than fail.
        _readings.StopsTheCatchUpWith(this.StopCatchingUp);

        // Last, and here rather than beside the screens themselves, which are built before a run exists: from
        // here every pointer move, press, release, wheel turn, navigation key, editing key and typed
        // character of the window reaches whatever screen is in front of the player, and a press the screen
        // used never also reaches the yard behind it.
        _screens.TakeTheWindowsInput(host, _clipboard, () => _since.ElapsedMilliseconds);
    }

    /// <summary>
    /// The view the price chart records in, which draws nothing itself: it is the point of the frame where
    /// the price of the publication the other views have just taken goes into the series.
    /// </summary>
    public static NamespacedId PriceChart => new("idle:price-chart");

    /// <summary>What a frame is painted over where nothing of the game is drawn.</summary>
    public static Rgba Background => new(16, 16, 20, 255);

    /// <summary>What the player sees in the title bar of a run that was asked to show its window.</summary>
    public static string WindowTitle => "Mercator idle game";

    /// <summary>
    /// Where the program's content sits: beside the program itself, never relative to the folder it was
    /// started from, so a run from anywhere finds the same pack.
    /// </summary>
    public static string BesideTheProgram => Path.Combine(AppContext.BaseDirectory, "samples");

    /// <summary>The line this run was opened for.</summary>
    public IdleGameArguments Arguments { get; }

    /// <summary>
    /// Every mod installed beside the program this run would not load, each the fault that says why: one a
    /// player should not have installed is left out and named rather than stopping the game from starting,
    /// which on a player's machine is a game that does nothing when it is double-clicked
    /// (<see cref="InstalledMods"/>). Empty for a run with no mods folder beside it, which is every build as
    /// it is downloaded.
    /// </summary>
    public ImmutableArray<ContentError> RefusedMods { get; private init; } = [];

    /// <summary>
    /// What the game's screens show and what a bound button of them gives: the purse, the goods, the kinds
    /// of workshop and the upgrades as the newest publication left them, and the five player commands.
    /// </summary>
    public GameReadings Readings => _readings;

    /// <summary>How many frames this run has drawn.</summary>
    public long Frames { get; private set; }

    /// <summary>The tick the world would run next, which says how far the game has got.</summary>
    public long Tick => _host.Tick;

    /// <summary>
    /// How long this run has been open, in milliseconds: the clock its screen's pointer is timed by, which
    /// is what a hover and a double click rest against. Monotonic and read nowhere near the simulation.
    /// </summary>
    public long Milliseconds => _since.ElapsedMilliseconds;

    /// <summary>
    /// The host whose window, frames and simulation this run owns, which is what a control serve drives
    /// (<see cref="ControlledPlay"/>). Nothing else reaches past the run for it.
    /// </summary>
    public GameHost Host => _host;

    /// <summary>Whether the run has been asked to stop, by its own frame count or by its window closing.</summary>
    public bool StopRequested => _host.StopRequested;

    /// <summary>
    /// Whether the run has played what it was asked for: its world has reached <paramref name="ticks"/>, a
    /// frame has drawn every workshop the game published at that tick or a later one - the world ticks on
    /// while a slow frame is still drawing an earlier one - each on its own patch of yard, and the screen over
    /// them has been drawn in its own look with every glyph its words asked for. Reaching the tick is not
    /// enough, because the picture, the yard's geometry and the screen's glyphs all arrive in the background
    /// and no frame waits for them (design section 4.2): a run that stopped on the tick alone would report a
    /// picture its frames had never finished and a screen whose words had not been rasterized yet. A screen
    /// of no words asks for no glyph, so it is played as soon as its look is on it. Costs nothing and waits
    /// for nothing.
    /// </summary>
    public bool HasPlayed(long ticks) =>
        _host.Tick >= ticks
        && _workshops.ShownTick is { } shown
        && shown >= Math.Max(ticks, FirstPublishedTick)
        && _workshops.Ready
        && _sprites == _workshops.Drawn
        && _patches == _workshops.Drawn
        && _screens.LookInUse is not null
        && _screens.GlyphsPending == 0;

    /// <summary>
    /// Opens the game as <paramref name="arguments"/> asks for, with its pack read out of
    /// <paramref name="contentRoot"/>, and starts its simulation. Nothing is drawn until
    /// <see cref="Frame"/> is called.
    /// </summary>
    /// <exception cref="ArgumentNullException">Any argument is null.</exception>
    /// <exception cref="InvalidOperationException">
    /// The pack in that folder could not be loaded or its defs did not pass their checks, in which case the
    /// message names where it was looked for and what was wrong with it.
    /// </exception>
    public static IdleGameRun Open(IdleGameArguments arguments, string contentRoot)
    {
        ArgumentNullException.ThrowIfNull(arguments);
        ArgumentNullException.ThrowIfNull(contentRoot);
        return Open(arguments, contentRoot, InstalledMods.Beside(AppContext.BaseDirectory));
    }

    /// <summary>
    /// The same, with the mods a player installed handed in rather than read from beside the program, which
    /// is what lets a test put a mods folder of its own in front of the game.
    /// </summary>
    /// <remarks>What a caller hands in is checked by the overload above, which is every run's way in.</remarks>
    internal static IdleGameRun Open(
        IdleGameArguments arguments, string contentRoot, InstalledMods installed)
    {
        var log = new JsonLinesLog(Stream.Null, world: 1, LogLevel.Information);
        var metrics = new MetricSampler(capacity: 8);

        // First of all, because the window opens at the size the player left and the keys the packs bound
        // give way to the keys the player moved them onto.
        var (choices, settings) = ThePlayersChoices(log, arguments);

        var (packs, refusedMods) = OpenThePacksAndTheModsInstalled(contentRoot, arguments.Mods, installed);
        var host = TheHost(log, packs, arguments, choices);
        var content = TheContent(packs, log, host.Bindings);

        // The look is read here, on the thread that opened the packs, and the view is handed the table it
        // resolves a material from: reading packs is heavy one-off work and never belongs on the thread that
        // draws (design section 4.2).
        var workshops = new WorkshopsView(
            MostWorkshops, PublicationHandover<long>.MinimumBufferCount, content.Materials);

        // Before the world: a line that named a screen no pack declares is refused here, before a simulation
        // has been started for a run that can show nothing.
        var screen = TheScreenAskedFor(content.Look, arguments.Screen, packs, metrics, log, host, settings);

        var readings = TheReadings(content.Defs);
        var prices = new PriceHistory();
        prices.Follow(readings);

        // From here the host puts a change to the player's settings into force at the top of each frame and
        // hands it to the file to be written on a thread of its own.
        host.UsePlayerSettings(choices.Engine, settings);

        var slots = new SaveSlots(arguments.Saves ?? SaveSlots.DefaultFolder);
        var (saves, carriedOn) = StartTheSimulation(
            log, metrics, content, host, workshops, readings, slots, arguments);

        WhatAPressAsksFor(host, readings, prices, saves!, arguments);

        // After the content load, which is where the packs' key bindings reached the host's table: the
        // settings screen walks that table to say which of the game's actions a player may move onto a key
        // of their own.
        readings.ChangesSettingsWith(choices, host.Bindings);

        var screens = TheScreensOf(
            content, readings, screen, host, TheLanguageChosen(content.Look, choices));
        var loading = new ScreenLoadingThread(() => screens.SendGlyphsToTheGpu());
        return new IdleGameRun(
            log, metrics, packs, host, workshops, screens, loading, readings, prices, slots, saves!, choices,
            settings, TheContentRootUnder(contentRoot), arguments, carriedOn, content.Screens)
        {
            RefusedMods = refusedMods,
        };
    }

    /// <summary>
    /// Draws one frame and gives what it drew. The frame pumps the window's own events, so a window that was
    /// closed asks the run to stop here and nothing of that is this program's to repeat.
    /// </summary>
    public FrameReport Frame()
    {
        // First, which is between frames: a click reported at the last frame's serve point asks the game for
        // the command it was bound to and the screen it opens, and opening one reads the loaded defs and
        // allocates, which never belongs inside a frame (design section 4.2). Nothing was clicked in a run
        // nobody drives, where this reads one field and leaves.
        _ = _screens.PressWhatWasClicked();

        // Before the frame and on this thread: the wall clock is read here and never inside the simulation,
        // so what the world runs stays the same on every machine. The ask costs a clock reading and the
        // copying happens on the world's own thread at the next tick boundary.
        _saves.AskIfItIsTime();

        // On this thread and off it: the slice is asked for here and run on the simulation's own thread, so
        // the frame below is drawn while the game catches up rather than after it.
        _catchingUp?.CarryOn();
        this.ShowHowFarTheCatchUpHasGot();

        // Before the frame draws, as the game's own views take theirs inside it: a screen of a pack shows
        // the numbers of the newest publication its own simulation side handed over. Allocates nothing, and
        // a run with no pack of its own loaded reads one length and leaves.
        foreach (var brought in _fromThePacks)
        {
            brought.TakeTheNewest();
        }

        var drawn = _host.NextFrame(Background);
        this.Frames++;

        // Asked for, never waited for: the glyphs this frame wanted are rasterized and carried to the GPU on
        // the loading thread, and the next frames draw them once that thread has caught up. Setting the
        // event allocates nothing, so a frame may ask on every pass.
        _loading.Wake();

        // Copied out rather than kept: the renderer refills one report every frame, so the numbers of this
        // one are gone as soon as the next frame ends. The scene's own pass and not the whole frame, because
        // the screen drawn over the yard reaches the GPU as sprites of the interface pass.
        var scene = drawn.Passes[(int)RenderPass.Scene];
        _sprites = scene.SpritesDrawn;
        _spriteDrawCalls = scene.DrawCalls - scene.MeshDrawCalls - scene.LineDrawCalls;
        _patches = scene.MeshInstancesDrawn;
        _patchDrawCalls = scene.MeshDrawCalls;
        var ui = drawn.Passes[(int)RenderPass.Ui];
        _screenSprites = ui.SpritesDrawn;
        _screenDrawCalls = ui.DrawCalls;
        return drawn;
    }

    /// <summary>Asks the run to stop. The frame loop leaves at the frame it is on.</summary>
    public void RequestStop() => _host.RequestStop();

    /// <summary>What the run has on screen and the screen itself, which is how it is read and driven.</summary>
    public GameScreens Screens => _screens;

    /// <summary>
    /// What the player chose about the program itself: the window size and mode, the interface scale and the
    /// keys the game answers. Read so an agent sees what a run opened with without a window
    /// (.claude/rules/visibility.md).
    /// </summary>
    public PlayerChoices Choices => _choices;

    /// <summary>
    /// Asks for a save of <paramref name="slot"/>, taken at the next tick boundary and written on the
    /// saving thread. Called from the thread that draws; it waits for nothing.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">There is no such slot.</exception>
    public void AskForASave(int slot) => _saves.AskForASave(slot);

    /// <summary>
    /// Whether a tick the game missed is still to run or to finish. While it is true the game is carrying on
    /// the time it was away; once it is false the world stands on a whole tick with nothing outstanding.
    /// </summary>
    public bool CatchingUpStill => _catchingUp?.Running ?? false;

    /// <summary>
    /// Asks the catch-up to stop. The slice already asked for runs to its end, so the world is left on a
    /// whole tick and a save of it can be taken and carried on from; the ticks never run stay in the report.
    /// </summary>
    public void StopCatchingUp() => _catchingUp?.Stop();

    /// <summary>
    /// How many of the ticks the game missed have been run. Read once a frame by the loop that draws, so it
    /// counts rather than gathering a report: a frame of this game allocates nothing
    /// (.claude/rules/performance.md).
    /// </summary>
    public long TicksCaughtUp => _catchingUp?.Progress.TicksDone ?? 0;

    /// <summary>
    /// Asks the simulation for the hash of its state at its next tick boundary, running no tick for it, so a
    /// run can be compared with another without any other thread reading stores a tick is changing.
    /// </summary>
    public void AskForTheStateHash() => _host.QueueStateHash();

    /// <summary>Reads a state hash the simulation has answered, and the tick it was taken at, once.</summary>
    public bool TryReadTheStateHash(out long tick, out ulong hash) =>
        _host.TryReadStateHash(out tick, out hash);

    /// <summary>How many saves the run has written in full.</summary>
    public long SavesWritten => _saves.Written;

    /// <summary>
    /// Waits for the saves already asked for to be written, which a program does before it reports: a run
    /// that stopped while a save was in flight would otherwise report fewer saves than it wrote.
    /// </summary>
    public void WaitForTheSavesAskedFor() => _saves.WaitForTheSavesAskedFor();

    /// <summary>What the slots hold, read off the head of each file with nothing restored.</summary>
    public SavesShown Saves() =>
        new(_slots.Folder,
            this.Arguments.AutosaveSeconds,
            _saves.Written,
            _saves.Failure?.Message,
            _slots.List());

    /// <summary>What the run made of the time its saved game was put down for.</summary>
    public TimeAwayShown Away()
    {
        var progress = _catchingUp?.Progress ?? default;
        return new TimeAwayShown(
            this.Arguments.LoadSlot,
            _loadRefused,
            _savedAt,
            _away.Away.TotalSeconds,
            this.Arguments.AwayCapSeconds,
            _away.TicksMissed,
            progress.TicksDone,
            _away.TicksMissed - progress.TicksDone,
            progress.SlicesDone,
            _catchingUp?.Stopped ?? false);
    }

    /// <summary>What the run has drawn and how far the game got, as a report an agent reads.</summary>
    public IdleGameReport Report() =>
        new(_contentRoot,
            [.. _packs.Packs.Select(pack => pack.Manifest.Id)],
            this.Arguments.Seed,
            _host.Size.Width,
            _host.Size.Height,
            this.Arguments.Window,
            this.Frames,
            this.Arguments.Ticks,
            _host.Tick,
            _host.GpuBackend,
            _host.Report.ToJson(),
            new WorkshopsDrawn(
                WorkshopsView.WorkshopPicture,
                WorkshopsView.YardMaterial,
                _workshops.ShownTick,
                _workshops.Drawn,
                _sprites,
                _spriteDrawCalls,
                _patches,
                _patchDrawCalls,
                _workshops.Ready),
            new ReadingsShown(
                _readings.ShownTick < FirstPublishedTick ? null : _readings.ShownTick,
                _readings.Purse,
                _readings.Goods.RowCount,
                _readings.Kinds.RowCount,
                _readings.Upgrades.RowCount,
                _readings.BoughtUpgrades,
                _readings.ChosenGood,
                (double)_readings.ShownPrice,
                _prices.PointsHeld),
            new ScreenShown(
                _screens.Screen?.ToString(),
                _screens.LookInUse?.ToString(),
                _screens.LanguageInUse,
                _screens.Focused,
                _screens.Widgets,
                _screens.GlyphsDrawn,
                _screens.GlyphsPending,
                _screenSprites,
                _screenDrawCalls,
                _screens.TreeAsJson(this.Frames)),
            Saves(),
            Away())
        {
            // Where each was found and what was wrong with it, which is the engine's own sentence about the
            // pack: an agent reads the mods a build left out without a window and without the log
            // (.claude/rules/visibility.md).
            RefusedMods = [.. this.RefusedMods.Select(fault => $"{fault.Where}: {fault.Message}")],
        };

    // The world the game plays in, built on the thread that owns it.
    // The language the player chose, over the languages the packs brought: a pack that adds one adds an
    // option here, and a choice of a language this run's packs do not hold is kept for a run that does hold
    // it (TextLibrary.UseTheLanguageSetting). It is declared after the content load, and so after the
    // player's file was read, because its options are the languages that load brought.
    private static string TheLanguageChosen(ScreenLook look, PlayerChoices choices) =>
        look.Texts.UseTheLanguageSetting(choices.Settings).Chosen;

    // The screen the run opens on, built out of the pack before the first frame and on the thread that read
    // the packs: building one reads the loaded defs and never belongs on the thread that draws (design
    // section 4.2). The look it is drawn in is put on with it, so the first frame styles and words it.
    private static GameScreens TheScreensOf(
        GameContent content, GameReadings readings, NamespacedId screen, GameHost host, string language)
    {
        var look = content.Look;
        var screens = new GameScreens(look, readings, content.ScreenBindings);
        screens.Show(screen);
        screens.Open(host);
        look.Switching.Begin(look.Content.Switching(GameScreens.Dusk, language), UiScale.One);
        return screens;
    }

    private static World TheWorld(
        JsonLinesLog log, MetricSampler metrics, GameContent content, JobScheduler jobs, int seed) =>
        new WorldBuilder(content.Modules)
        {
            // A line names a seed as a whole number; the world takes the whole range, of which that is part.
            Seed = new WorldSeed((ulong)seed),
            Time = TimeProvider.System,
            Log = log,
            Metrics = metrics,
            Jobs = jobs,
            Profiler = new Profiler(TimeProvider.System, ProfilerZones),
            Defs = content.Defs,
            Rules = content.Rules,
            ChunkSize = ChunkSize,
            MaximumLiveEntityIds = MostWorkshops,
            TimedTickCapacity = TimedTicks,
        }.Build();

    // The session the world is advanced through, over a loopback transport of one peer: this game is one
    // player on one machine, and a session is what records its commands and carries them in a save.
    private static PlaySession TheSession(World world)
    {
        var network = new LoopbackNetwork(
            1, PlaySessionBuilder.DefaultMessageByteLimit, LoopbackNetwork.DefaultInboxByteCapacity);
        return new PlaySessionBuilder(world, network.PeerAt(0))
        {
            SlotCount = 1,
            TurnDelay = 1,

            // Every command type the world's own modules registered, the game's and whatever its packs'
            // code brought. Read off the world rather than written out here, because a session carries only
            // the command types it was built with: a list of the game's own would leave a mod's own order
            // refused by the session that was supposed to carry it.
            CommandTypes = TheCommandTypesOf(world),
        }.Build();
    }

    // The command types a world's modules registered, as a session is handed them and as a command log's
    // header names them.
    private static NamespacedId[] TheCommandTypesOf(World world)
    {
        var types = new NamespacedId[world.CommandTypeCount];
        for (var order = 0; order < types.Length; order++)
        {
            types[order] = world.GetCommandType(order);
        }

        return types;
    }

    public void Dispose()
    {
        // The saving first: its thread holds a copy of the world and writes to a disk, and the host below
        // stops the simulation whose tick boundaries hand that copy over.
        _saves.Dispose();

        // The loading thread next, and the screens' atlas pages after it: a pass carries pages to the GPU,
        // and the pages are textures of the host's own renderer, so both go before the host below.
        _loading.Dispose();
        try
        {
            DrawUntilTheAtlasPagesHaveLanded();
            _screens.Dispose();
        }
        finally
        {
            // The host next, whatever became of the pages: it stops the simulation that reads the packs'
            // content and writes to the log, it shuts SDL down, which one process may have open once, and it
            // is the host that hands a setting change to the file below.
            _host.Dispose();
            _settings.Dispose();
            _packs.Dispose();
            _metrics.Dispose();
            _log.Dispose();
        }
    }

    // How far the catch-up has got, in the seconds a player reads, written into the numbers the screen's own
    // wording is filled from. Called on the thread that draws, once a frame, before the frame fills its
    // bound values: a number that has not moved bumps no version, so a frame where no slice finished lays
    // the wording out no second time. Seconds and not ticks, because the wording is the player's
    // (samples/IdleGameScreens/defs/texts.json); the exact ticks stay in the report an agent reads.
    private void ShowHowFarTheCatchUpHasGot()
    {
        // A run that started a new game, or carried on a save that missed no tick, has no time away to show
        // and leaves the screen's two numbers at nil.
        if (_catchingUp is not { } catchingUp)
        {
            return;
        }

        var progress = catchingUp.Progress;
        _readings.SecondsCaughtUp = progress.TicksDone / CatchUp.TicksPerSecond;
        _readings.SecondsAway = progress.TicksMissed / CatchUp.TicksPerSecond;

        // Which is what takes the line and its stop button off the screen the moment there is nothing left to
        // carry on: the layout shows them only while this reads true.
        _readings.CatchingUp = catchingUp.Running;
    }

    // Draws frames until the glyph atlas is carrying nothing to the GPU, which is what lets its pages be
    // given up: a page whose rows are still in flight refuses, because a frame the GPU has not finished may
    // be reading those pixels (Mercator.Render, Texture.Dispose). The loading thread has stopped by the
    // time this runs, so no new rows are written and the count only falls. A run that drew its last frame
    // moments after the atlas was refilled is the case this is here for: the frames below are the ones it
    // would have drawn had it played on.
    private void DrawUntilTheAtlasPagesHaveLanded()
    {
        var started = TimeProvider.System.GetTimestamp();
        while (_screens.PagesWaitingForTheGpu > 0
            && TimeProvider.System.GetElapsedTime(started).TotalSeconds < SecondsAnAtlasPageMayTakeToLand)
        {
            _host.NextFrame(Background);
        }
    }

    // What a run carried on from, gathered in Open and handed to the constructor whole: what the clock made
    // of the time away, what was wrong with the slot, when it was written, and the catch-up itself.
    private readonly record struct CarriedOn(
        TimeAway Away, string? Refused, DateTimeOffset? SavedAt, CatchingUp? CatchingUp);

    // What a screen shows and what a price chart plots, sized from the content that was just read: a pack
    // that brings a good, a kind of workshop or an upgrade of its own is shown like any other.
    internal static GameReadings TheReadings(DefDatabase defs) =>
        new(PublicationHandover<long>.MinimumBufferCount,
            [.. defs.AllOf<GoodDef>().Select(good => good.Def.Label)],
            [.. defs.AllOf<WorkshopKindDef>().Select(kind => kind.Def.Label)],
            [.. defs.AllOf<UpgradeDef>()
                .Select(upgrade => new ShownUpgrade(upgrade.Def.Label, upgrade.Def.Cost))]);

    // What a press on a bound button or a bound key asks the game for, wired once the simulation has
    // started: that is where the host's map of actions to commands is made, so from here a click and a key
    // bound to the same action queue one order with one payload. A press on the save button goes to the slot
    // the line names, or the first, which is the slot a player with no command line plays into; saving is
    // the program's own and never the world's. The price chart's view is opened after the views the screen's
    // numbers come from and before the screen itself, so a frame plots the publication they have just taken.
    private static void WhatAPressAsksFor(
        GameHost host, GameReadings readings, PriceHistory prices, SavedGames saves,
        IdleGameArguments arguments)
    {
        readings.MapCommands(host.Commands);
        readings.SavesWith(() => saves.AskForASave(arguments.SaveSlot ?? SaveSlots.FirstChosenSlot));
        host.OpenView(PriceChart, frame => frame.ReportBinding(
            prices.Record(readings.ShownTick) ? 1 : 0, rowsCompared: 0, rowsRebuilt: 0));
    }

    // What the player chose about the program, and the file it is kept in: the settings are declared first
    // and the file is read by opening it, because a setting declared after the file was read would be
    // written twice (work/window-settings/summary.md, T10). The folder is the one the line named, or the
    // place this system keeps a game's per-user files; a run handed a folder never reaches the real one,
    // which is what every test of this game uses (work/m7-idle-game/plan.json, T8).
    private static (PlayerChoices Choices, SettingsFile File) ThePlayersChoices(
        JsonLinesLog log, IdleGameArguments arguments)
    {
        var choices = new PlayerChoices(new PlayerSettings(), GameHost.GpuDrivers);
        var folder = ThePlayerFolder(arguments);
        return (choices, new SettingsFile(folder, choices.Settings, log.CreateLogger("idle:settings")));
    }

    /// <summary>
    /// Where this run keeps the player's own settings: the folder the line named, or the place this system
    /// keeps a game's per-user files. A run handed a folder reaches the real one on no path at all, which is
    /// what every test of this game relies on (work/m7-idle-game/plan.json, T8).
    /// </summary>
    internal static PlayerFolder ThePlayerFolder(IdleGameArguments arguments) =>
        arguments.PlayerFolder is { } named
            ? PlayerFolder.At(named)
            : PlayerFolder.ForGame(TheGamesOwnFolder);

    // The window the frames are drawn into. A line that asked for one gets a real window with a title, shown
    // and able to take the keyboard, which is how a person sits down and plays; every other line draws into
    // a target no display shows and takes the keyboard from nothing, so a run disturbs nothing on the
    // machine it plays on. It opens at the size the line asked for, or at the size the player's settings
    // hold, which is why the settings are read before the host (work/m7-idle-game/goal.md, *Settings survive
    // a restart*).
    private static GameHost TheHost(
        JsonLinesLog log, PackSet packs, IdleGameArguments arguments, PlayerChoices choices)
    {
        // Room for every workshop a game stands and for the screen drawn over them: a quad and a glyph of
        // the interface reach the GPU as sprites of the same frame. Upright squares on whole pixels look the same at
        // one sample a pixel.
        var renderer = new RendererSettings(
            FramesInFlight: 2,
            MostWorkshops + GameScreens.MostSprites,
            RendererSettings.DefaultUploadBytesPerFrame)
        {
            SamplesPerPixel = 1,
        };
        var (width, height) = TheWindowSize(arguments, choices);
        return new GameHost(
            log,
            renderer,
            width,
            height,
            windowTitle: arguments.Window ? WindowTitle : null,
            visible: arguments.Window,
            focusable: arguments.Window,
            art: new PackArt(packs.Lookup).Open,
            playerSettings: choices.Settings,
            chosenGpuDriver: choices.GpuDriver);
    }

    // The size this run's window opens at: the one the line named, or the one the player's settings hold.
    // A line wins over the setting, so an agent and a test name the size they want whatever a player chose.
    private static (int Width, int Height) TheWindowSize(IdleGameArguments arguments, PlayerChoices choices)
    {
        var chosen = choices.WindowSize;
        return (arguments.Width ?? chosen.Width, arguments.Height ?? chosen.Height);
    }

    /// <summary>Where the game's own pack sits under a content folder.</summary>
    private static string TheContentRootUnder(string contentRoot) =>
        Path.Combine(contentRoot, "IdleGame", "pack");

    /// <summary>Where the pack that holds the look of the workshops sits under a content folder.</summary>
    private static string TheLookRootUnder(string contentRoot) => Path.Combine(contentRoot, "IdleGameLook");

    /// <summary>Where the pack that holds the game's screens sits under a content folder.</summary>
    private static string TheScreensRootUnder(string contentRoot) =>
        Path.Combine(contentRoot, "IdleGameScreens");

    /// <summary>Where the pack that holds the keys the game answers sits under a content folder.</summary>
    private static string TheKeysRootUnder(string contentRoot) => Path.Combine(contentRoot, "IdleGameKeys");

    /// <summary>
    /// Where the engine's own navigation keys sit under a content folder. They ship as an ordinary data
    /// pack, so a game that wants its screens walked by the keyboard names the folder in its load order and
    /// a mod or a player patches those keys like any other pack's (packs/mercator.ui/pack.json).
    /// </summary>
    private static string TheNavigationRootUnder(string contentRoot) =>
        Path.Combine(contentRoot, "mercator.ui");

    // The packs named here and nothing else, or a failure naming where they were looked for and what was
    // wrong with them: nothing else the run does makes sense without its content. The look and the screens
    // are packs of their own over the game's, because a load that runs the simulation alone registers
    // neither a material nor a screen def type (samples/IdleGameLook/pack.json,
    // samples/IdleGameScreens/pack.json). A run of the game as a player has it goes through
    // OpenThePacksAndTheModsInstalled, which adds whatever the player installed beside the program.
    internal static PackSet OpenThePacks(string contentRoot, ImmutableArray<string> mods)
    {
        var roots = TheRootsOf(contentRoot, mods);
        var packs = PackSet.Open(roots);
        return packs.Ok ? packs : throw TheLoadRefused(packs, roots);
    }

    /// <summary>
    /// The packs a player's machine plays out of: the game's own, then the mods installed beside the program
    /// in the order <see cref="InstalledMods"/> found them, then the folders the line named. A mod the load
    /// itself refuses - one built for another version of the game, or one needing a mod the player has not
    /// got - is left out and handed back with the fault that says why, and the game plays on without it. A
    /// fault about the game's own content, or about a folder the line named, stops the run: a run was asked
    /// for exactly that content.
    /// </summary>
    /// <returns>The packs, and every installed mod that is not among them with the fault about it.</returns>
    internal static (PackSet Packs, ImmutableArray<ContentError> RefusedMods) OpenThePacksAndTheModsInstalled(
        string contentRoot, ImmutableArray<string> mods, InstalledMods installed)
    {
        var carried = installed.Packs;
        var refused = installed.Refused;
        while (true)
        {
            var roots = TheRootsOf(contentRoot, [.. carried.Select(pack => pack.Folder), .. mods]);
            var packs = PackSet.Open(roots);
            if (packs.Ok)
            {
                return (packs, refused);
            }

            // Every installed mod a fault blames, by the ID its manifest declares, which is what a fault
            // of the ordering stage names a pack by. Each round leaves out at least one, so a load that
            // keeps refusing mods ends with none installed rather than going round for ever.
            var blamed = carried
                .Where(pack => packs.Errors.Any(fault => BlamesThePack(fault, pack.Id)))
                .Select(pack => pack.Id)
                .ToImmutableArray();

            if (blamed.IsEmpty)
            {
                throw TheLoadRefused(packs, roots);
            }

            refused = refused.AddRange(
                packs.Errors.Where(fault => blamed.Any(id => BlamesThePack(fault, id))));
            carried = [.. carried.Where(pack => !blamed.Contains(pack.Id, StringComparer.Ordinal))];
            packs.Dispose();
        }
    }

    // Where every pack of one load is looked for, in the order they load in. The engine's navigation keys
    // come first, under everything, so the game's own keys and a player's rebinding both land over them; the
    // mods come last, because a pack that patches another loads after it.
    private static ImmutableArray<string> TheRootsOf(string contentRoot, ImmutableArray<string> mods) =>
    [
        TheNavigationRootUnder(contentRoot),
        TheContentRootUnder(contentRoot),
        TheLookRootUnder(contentRoot),
        TheScreensRootUnder(contentRoot),
        TheKeysRootUnder(contentRoot),
        .. mods,
    ];

    // Whether a fault is one to leave the pack of this ID out of the load for: the manifest it is written
    // in, the second place it has, or - for a fault about several packs at once, one ID claimed twice or a
    // circle none of whose packs can load first - any pack it is about. A dependency fault is about two
    // packs as well, but only the one declaring the entry got anything wrong: the pack it asked for loads
    // on, so a mod a player installed is never taken out for being named by somebody else's dependency
    // entry (work/m7-release-build/progress.md, adversary round 3).
    private static bool BlamesThePack(ContentError fault, string id) =>
        string.Equals(fault.Where.Pack, id, StringComparison.Ordinal)
        || string.Equals(fault.Also?.Pack, id, StringComparison.Ordinal)
        || (!IsADependencyEntrysOwnFault(fault) && fault.Ids.Contains(id, StringComparer.Ordinal));

    // Whether a fault is one pack's dependency entry gone wrong, which names the pack asked for beside the
    // pack that asked: a dependency the set has not, or one it has at a version outside the entry's range.
    private static bool IsADependencyEntrysOwnFault(ContentError fault) =>
        fault.Kind is ContentErrorKind.MissingDependency or ContentErrorKind.DependencyVersionMismatch;

    // What a load nobody can make says: where every pack was looked for and what was wrong with them. The
    // set is closed here, because a set with a fault holds nothing open and is never handed on.
    private static InvalidOperationException TheLoadRefused(PackSet packs, ImmutableArray<string> roots)
    {
        var errors = string.Join("; ", packs.Errors.Select(error => error.Message));
        packs.Dispose();
        return new InvalidOperationException(
            $"The idle game's packs under '{string.Join("', '", roots)}' could not be loaded: {errors}");
    }

    // Everything the packs say, read once on the thread that opened them: the defs and rules the world is
    // built from, the material defs a frame draws the yard with, and the fingerprint of the lot, which is
    // what a save of this game records so a load can say what it was saved with and what it needs.
    internal static GameContent TheContent(PackSet packs, JsonLinesLog log, InputBindings bindings)
    {
        // Both halves of whatever code the packs carry, because this run draws: the modules a mod adds to the
        // world and the screens it adds to the interface come out of one load, in one resolved order, so the
        // same packs bring the same code in the same order on every machine.
        var code = TheCodeThePacksCarry(packs);
        var brought = ThatCodesModules(code);
        var broughtScreens = ThatCodesScreens(code);
        IModule[] modules =
        [
            new IdleModule(), new IdleLookModule(), new IdleScreensModule(), new IdleKeysModule(),

            // After the game's own, so a mod's module registers over a world the game's module has already
            // put the goods, the workshops and the coins into.
            .. brought,
        ];
        var defTypes = ModuleDefTypes.Of(modules);
        var materials = new PackMaterials();
        var themes = new ThemeLibrary();
        var texts = new TextLibrary(log.CreateLogger("engine:text"));
        var screens = new ScreenLibrary(new WidgetTypes(), TheViewModelsTheScreensRead(broughtScreens));

        var content = TheLoadOf(packs, defTypes, modules, materials, bindings, themes, texts, screens);
        return new GameContent
        {
            Defs = content.Database!,
            Rules = content.Rules,
            Materials = materials,
            Look = TheLookOfTheScreens(packs, log, themes, texts, screens),

            // Taken here, while the pack set is still open: the fingerprint is of the load, the packs and
            // whatever code they carry together, so a save of this game names its packs, their versions and
            // the assemblies it needs (docs/formats/save-file.md, *A save says what it needs*).
            Fingerprint = ContentFingerprint.Of(
                content,
                packs,
                defTypes,
                [.. modules.Select(module => new FingerprintedModule(module.Id, module.Version))],
                code.Fingerprinted),

            // The game's own module and the packs' own, which is what the world is built from. The other
            // three of the load bring def types and no state, so no world is built with them.
            Modules = [new IdleModule(), .. brought],
            Screens = broughtScreens,
            ScreenBindings = [.. broughtScreens.Select(screens => TheViewAndItsBindings(screens, texts))],
        };
    }

    // Everything the packs' files say, read in one load. The look and the wording stages run before the
    // screens', because a layout names the style classes and the texts they declare and the screens' own
    // stage checks a name against them.
    private static ContentLoad TheLoadOf(
        PackSet packs,
        DefTypeRegistry defTypes,
        IModule[] modules,
        PackMaterials materials,
        InputBindings bindings,
        ThemeLibrary themes,
        TextLibrary texts,
        ScreenLibrary screens)
    {
        var content = ContentLoad.Of(
            packs,
            defTypes,
            ModuleRuleValues.Of(modules),
            materials.Load,
            bindings.Load,
            themes.Load,
            texts.Load,
            screens.Load);
        if (content.Ok)
        {
            return content;
        }

        throw new InvalidOperationException(
            "The idle game's content could not be read: "
            + string.Join("; ", content.Errors.Select(error => error.Message)));
    }

    // One pack's screens as the game's own screens take them: the view model they read, and bindings of it
    // made afresh for each opening. The view is read off a set of bindings made here and thrown away, which
    // is the pack's own word for what its screens read; a pack is asked rather than its manifest believed,
    // exactly as the loader asks a module for its own ID.
    private static ScreensOfAPack TheViewAndItsBindings(IPackScreens screens, TextLibrary texts) =>
        new(screens.Bindings(texts).View, () => screens.Bindings(texts));

    // Both halves of the code the packs carry, loaded because this run draws: a headless run of the same
    // packs opens the simulation half alone and says why it opened no other (LoadedCode.Of).
    private static LoadedCode TheCodeThePacksCarry(PackSet packs)
    {
        var code = LoadedCode.Of(packs, draws: true);
        if (code.Ok)
        {
            return code;
        }

        throw new InvalidOperationException(
            "The code the idle game's packs carry could not be loaded: "
            + string.Join("; ", code.Errors.Select(error => error.Message)));
    }

    // The modules that code brings, made once: the same instances register the def types, the rule values,
    // the world's own stores and systems and the fingerprint, so nothing of a mod is made twice.
    private static ImmutableArray<IModule> ThatCodesModules(LoadedCode code)
    {
        var brought = PackModules.Of(code);
        if (!brought.Ok)
        {
            throw new InvalidOperationException(
                "The modules the idle game's packs bring could not be read: "
                + string.Join("; ", brought.Errors.Select(error => error.Message)));
        }

        return [.. brought.Modules.Select(module => module.New())];
    }

    // The screens that code brings, made once, in the packs' own load order.
    private static ImmutableArray<IPackScreens> ThatCodesScreens(LoadedCode code)
    {
        var brought = PackScreens.Of(code);
        if (!brought.Ok)
        {
            throw new InvalidOperationException(
                "The screens the idle game's packs bring could not be read: "
                + string.Join("; ", brought.Errors.Select(error => error.Message)));
        }

        return brought.Screens;
    }

    // The view models the screens' layouts may name, which is the one this game has. A screen's view and
    // every binding of its widgets is checked against these when the layout loads, so a name the view model
    // has not is a fault of the pack rather than a widget that opens showing nothing.
    private static ViewModelTypes TheViewModelsTheScreensRead(ImmutableArray<IPackScreens> fromThePacks)
    {
        var views = new ViewModelTypes();
        views.Register(new NamespacedId("idle.screens:screens"), ViewModelType.Of<GameReadings>(GameScreens.View));

        // Through the same call, so a mod's layout file reaches a mod's data the way the game's layout
        // reaches the game's: a screen naming a view model nothing registered is a fault of the pack either
        // way. Before the content load, which is what checks the layouts against this registry.
        foreach (var brought in fromThePacks)
        {
            brought.Register(views);
        }

        return views;
    }

    // Everything the screens are styled, worded and drawn with, read on the thread that opened the packs: the
    // font the theme's styles name is registered and read here, and the switch that carries a look onto the
    // screen is given a thread of its own to load on.
    private static ScreenLook TheLookOfTheScreens(
        PackSet packs, JsonLinesLog log, ThemeLibrary themes, TextLibrary texts, ScreenLibrary screens)
    {
        var fonts = new FontLibrary(TrueTypeFonts.Read, LargestFontBytes, log.CreateLogger("engine:text"));
        var presentation = new PresentationContent(themes, fonts, packs.Lookup, NoIconIsAsked);
        var faults = new List<ContentError>();
        var registered = presentation.RegisterTheFontsTheStylesName(faults);
        if (faults.Count > 0)
        {
            throw new InvalidOperationException(
                "The fonts the idle game's theme names could not be read: "
                + string.Join("; ", faults.Select(fault => fault.Message)));
        }

        // One font, so the number the face is read by is zero and one draw list draws the whole screen.
        if (registered != 1)
        {
            throw new InvalidOperationException(
                $"The idle game's theme names {registered} fonts, and its screens are drawn from one.");
        }

        ScreenLoadingThread.Once(() => fonts.Load());
        if (!fonts.TryFace(TheOnlyFont, out var face))
        {
            throw new InvalidOperationException(
                $"The idle game's font '{GameScreens.BodyFont}' was registered but could not be read.");
        }

        var glyphs = new GlyphSupply(
            new GlyphAtlas(AtlasPageSize, pageCount: 1, padding: 1),
            fonts,
            GlyphPixelsPerFrame,
            log.CreateLogger("engine:text"));
        return new ScreenLook
        {
            Screens = screens,
            Texts = texts,
            Content = presentation,
            // The load of a switch runs where the engine puts it by default, off the thread that draws: a
            // game that owns a thread for it would have to keep that thread idle for the one switch this
            // game makes (PresentationSwitch).
            Switching = new PresentationSwitch(
                texts, fonts, glyphs, MostFramesAWarmingTakes, log.CreateLogger("engine:ui")),
            Glyphs = glyphs,
            Face = face,
        };
    }

    // Nothing the game's theme styles names an icon, so being asked for one means a style of some pack named
    // one and the game has no renderer to read it with outside a frame. The switch catches what its load
    // throws and throws it again on the thread that draws, so this is a fault a run reports rather than a
    // thread that dies quietly (PresentationSwitch.Advance).
    private static ArtTexture NoIconIsAsked(NamespacedId icon) =>
        throw new InvalidOperationException(
            $"A style of the idle game's theme names icon '{icon}', and the game draws no themed icons.");

    // The screen the line asked for, checked against the screens the load published: which screens there are
    // is the pack's to say, so a line naming one no pack declares is told what there is.
    private static NamespacedId TheScreenAskedFor(
        ScreenLook look, string asked, PackSet packs, MetricSampler metrics, JsonLinesLog log, GameHost host,
        SettingsFile settings)
    {
        if (look.Screens.Screens.FirstOrDefault(
            screen => string.Equals(screen.Id.ToString(), asked, StringComparison.Ordinal)) is { } found)
        {
            return found.Id;
        }

        // What was opened before the packs were read is given up on the way out, so a refused line leaves no
        // window, thread or file handle of a run that never opened.
        var declared = string.Join(", ", look.Screens.Screens.Select(screen => screen.Id.ToString()));
        host.Dispose();
        settings.Dispose();
        packs.Dispose();
        metrics.Dispose();
        log.Dispose();
        throw new InvalidOperationException(
            $"The idle game's packs declare no screen called '{asked}'. They declare: {declared}.");
    }

    // Starts the simulation and gives back the saving it built and what the run carries on from. The time
    // away is worked out here, on the thread that opened the run and never inside a tick: the slot's own
    // file says when the game was put down and the wall clock says what time it is now, and the two become a
    // number of ticks (work/m7-idle-game/goal.md, *Decisions already made*). The saving is made inside the
    // build, on the thread that owns the world, because the first copy of the world is taken there, between
    // two ticks; StartSimulation has run that build by the time it returns, so what it made is here to keep.
    private static (SavedGames Saves, CarriedOn CarriedOn) StartTheSimulation(
        JsonLinesLog log,
        MetricSampler metrics,
        GameContent content,
        GameHost host,
        WorkshopsView workshops,
        GameReadings readings,
        SaveSlots slots,
        IdleGameArguments arguments)
    {
        var savedAt = arguments.LoadSlot is { } loading ? slots.Listed(loading).WrittenAt : null;
        var away = savedAt is { } written
            ? TimeAway.Since(written, DateTimeOffset.UtcNow, arguments.AwayCapSeconds)
            : default;

        SavedGames? saves = null;
        string? refused = null;
        host.StartSimulation(
            Workers,
            OrderCapacity,
            OrderPayloadBytes,
            jobs => TheGame(
                log, metrics, content, jobs, host, workshops, readings, slots, arguments,
                out saves, out refused));

        // The rate this game plays at, named here rather than left to whatever the host schedules by
        // default: TimeAway counts the missed ticks at this rate, so the two must be the same number.
        host.QueueSpeed(CatchUp.TicksPerSecond);

        // After the simulation has started and before the first frame: the catch-up pauses the schedule, so
        // the only ticks that run are the ones the game really missed. A game that was away no time at all,
        // or whose slot was refused, has none.
        var catchingUp = away.TicksMissed > 0 && refused is null
            ? new CatchingUp(host, away.TicksMissed)
            : null;
        return (saves!, new CarriedOn(away, refused, savedAt, catchingUp));
    }

    // The world and the session behind it, built on the thread that owns the world, which is where a
    // module's own connect hook runs.
    private static SessionPort TheGame(
        JsonLinesLog log,
        MetricSampler metrics,
        GameContent content,
        JobScheduler jobs,
        GameHost host,
        WorkshopsView workshops,
        GameReadings readings,
        SaveSlots slots,
        IdleGameArguments arguments,
        out SavedGames saves,
        out string? refused)
    {
        var world = TheWorld(log, metrics, content, jobs, arguments.Seed);

        // Before the views and before anything is published: a save restores the stores whole, so a view
        // subscribed first would publish the new game the save is about to replace. A slot that is refused
        // leaves the world exactly as it was and its message goes to the report; the game plays on as a new
        // one (work/m7-idle-game/goal.md, *Done when*, a damaged save).
        SaveSession? restored = null;
        refused = arguments.LoadSlot is { } slot ? slots.Load(slot, world, out restored) : null;

        // Here, on the thread that owns the world: the subscription has to be in place before the world's
        // first publish, and the view reads the buffers it is handed and never the world itself.
        workshops.Open(host, world);
        readings.Open(host, world);

        // And a mod's own screens to a mod's own publications, through the same call on the same thread and
        // for the same reason: a screen of a pack reads the buffers the simulation handed it and never the
        // world itself.
        foreach (var brought in content.Screens)
        {
            brought.Subscribe(world);
        }

        var session = TheSession(world);

        // The session the save was taken in, given back to this one: a world restored without it would be a
        // tick ahead of the session playing it, and the turn the save was holding would be lost.
        if (restored is { } savedSession)
        {
            session.RestoreFrom(savedSession);
        }

        // Here too, and not above: the first copy of the world is taken on the thread that owns it, between
        // two ticks, which is the only place a snapshot may be taken at all.
        saves = new SavedGames(
            world, session, slots, content.Fingerprint, TimeProvider.System,
            TimeSpan.FromSeconds(arguments.AutosaveSeconds));

        // The save is taken through the hook the host runs on the simulation thread after every tick that
        // closed, which is the tick boundary a snapshot belongs at. The tick itself is not wanted: the copy
        // carries the tick it was taken at.
        var takeASaveIfOneWasAskedFor = saves.TakeWhatWasAskedFor;
        return new SessionPort(
            session.TryAdvance,
            session.Submit,
            () => session.Tick,
            world.StateHashNow,
            _ => takeASaveIfOneWasAskedFor());
    }
}
