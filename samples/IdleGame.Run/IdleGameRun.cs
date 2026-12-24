// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using Economicon.Content;
using Economicon.Core;
using Economicon.Core.Jobs;
using Economicon.Host;
using Economicon.Net;
using Economicon.Render;
using Economicon.Session;
using Economicon.Sim;
using IdleGame.Presentation;
using Microsoft.Extensions.Logging;

namespace IdleGame.Run;

/// <summary>
/// The idle game, composed the way a game's own executable composes one: the pack beside the program, a
/// world holding the game's module, a session the sim advances through, and a host whose window the frames
/// are drawn into. The window is hidden and takes the keyboard from nothing, so a run disturbs nothing on
/// the machine it plays on, and a run is driven a frame at a time by whoever opened it.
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
    // (src/Economicon.Cli/IdleGameLoad.cs).
    private const int ChunkSize = CoreLoadModule.ScenarioChunkSize;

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
    private readonly GameReadings _readings;
    private readonly PriceHistory _prices;
    private readonly string _contentRoot;

    // The last frame's counts, copied out of the report the renderer refills every frame.
    private int _sprites;
    private int _spriteDrawCalls;
    private int _patches;
    private int _patchDrawCalls;

    private IdleGameRun(
        JsonLinesLog log, MetricSampler metrics, PackSet packs, GameHost host, WorkshopsView workshops,
        GameReadings readings, PriceHistory prices, string contentRoot, IdleGameArguments arguments)
    {
        _log = log;
        _metrics = metrics;
        _packs = packs;
        _host = host;
        _workshops = workshops;
        _readings = readings;
        _prices = prices;
        _contentRoot = contentRoot;
        this.Arguments = arguments;
    }

    /// <summary>
    /// The view the price chart records in, which draws nothing itself: it is the point of the frame where
    /// the price of the publication the other views have just taken goes into the series.
    /// </summary>
    public static NamespacedId PriceChart => new("idle:price-chart");

    /// <summary>What a frame is painted over where nothing of the game is drawn.</summary>
    public static Rgba Background => new(16, 16, 20, 255);

    /// <summary>
    /// Where the program's content sits: beside the program itself, never relative to the folder it was
    /// started from, so a run from anywhere finds the same pack.
    /// </summary>
    public static string BesideTheProgram => Path.Combine(AppContext.BaseDirectory, "samples");

    /// <summary>The line this run was opened for.</summary>
    public IdleGameArguments Arguments { get; }

    /// <summary>
    /// What the game's screens show and what a bound button of them gives: the purse, the goods, the kinds
    /// of workshop and the upgrades as the newest publication left them, and the five player commands.
    /// </summary>
    public GameReadings Readings => _readings;

    /// <summary>How many frames this run has drawn.</summary>
    public long Frames { get; private set; }

    /// <summary>The tick the world would run next, which says how far the game has got.</summary>
    public long Tick => _host.Tick;

    /// <summary>Whether the run has been asked to stop, by its own frame count or by its window closing.</summary>
    public bool StopRequested => _host.StopRequested;

    /// <summary>
    /// Whether the run has played what it was asked for: its world has reached <paramref name="ticks"/> and a
    /// frame has drawn every workshop the game published, each on its own patch of yard. Reaching the tick is
    /// not enough, because the picture and the yard's geometry arrive in the background and no frame waits
    /// for them (design section 4.2): a run that stopped on the tick alone would report a picture its frames
    /// had never finished. Costs nothing and waits for nothing.
    /// </summary>
    public bool HasPlayed(long ticks) =>
        _host.Tick >= ticks
        && _workshops.ShownTick is >= FirstPublishedTick
        && _workshops.Ready
        && _sprites == _workshops.Drawn
        && _patches == _workshops.Drawn;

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
        var log = new JsonLinesLog(Stream.Null, world: 1, LogLevel.Information);
        var metrics = new MetricSampler(capacity: 8);
        var packs = OpenThePacks(contentRoot);
        var (defs, rules, materials) = TheContent(packs);

        // The look is read here, on the thread that opened the packs, and the view is handed the table it
        // resolves a material from: reading packs is heavy one-off work and never belongs on the thread that
        // draws (design section 4.2).
        var workshops = new WorkshopsView(
            MostWorkshops, PublicationHandover<long>.MinimumBufferCount, materials);

        // What a screen shows and what a price chart plots, sized from the content that was just read: a
        // pack that brings a good, a kind of workshop or an upgrade of its own is shown like any other.
        var readings = new GameReadings(
            PublicationHandover<long>.MinimumBufferCount,
            defs.AllOf<GoodDef>().Length,
            defs.AllOf<WorkshopKindDef>().Length,
            [.. defs.AllOf<UpgradeDef>().Select(upgrade => upgrade.Def.Cost)]);
        var prices = new PriceHistory();
        prices.Follow(readings);
        var host = new GameHost(
            log,
            // Room for every workshop a game stands, which is the most sprites one frame of it draws.
            new RendererSettings(
                FramesInFlight: 2, MostWorkshops, RendererSettings.DefaultUploadBytesPerFrame),
            arguments.Width,
            arguments.Height,
            windowTitle: null,
            visible: false,
            focusable: false,
            art: new PackArt(packs.Lookup).Open);
        host.StartSimulation(
            Workers,
            OrderCapacity,
            OrderPayloadBytes,
            jobs => TheGame(log, metrics, defs, rules, arguments.Seed, jobs, host, workshops, readings));

        // After the simulation has started, because that is where the host's map of actions to commands is
        // made: from here a click on a bound button, and a key bound to the same action, queue one order.
        readings.MapCommands(host.Commands);

        // Last of the views, so the frame records the price of a publication the views before it have taken.
        host.OpenView(PriceChart, frame => frame.ReportBinding(
            prices.Record(readings.ShownTick) ? 1 : 0, rowsCompared: 0, rowsRebuilt: 0));
        return new IdleGameRun(
            log, metrics, packs, host, workshops, readings, prices, TheContentRootUnder(contentRoot),
            arguments);
    }

    /// <summary>
    /// Draws one frame and gives what it drew. The frame pumps the window's own events, so a window that was
    /// closed asks the run to stop here and nothing of that is this program's to repeat.
    /// </summary>
    public FrameReport Frame()
    {
        var drawn = _host.NextFrame(Background);
        this.Frames++;

        // Copied out rather than kept: the renderer refills one report every frame, so the numbers of this
        // one are gone as soon as the next frame ends.
        _sprites = drawn.SpritesDrawn;
        _spriteDrawCalls = drawn.DrawCalls - drawn.MeshDrawCalls - drawn.LineDrawCalls;
        _patches = drawn.MeshInstancesDrawn;
        _patchDrawCalls = drawn.MeshDrawCalls;
        return drawn;
    }

    /// <summary>Asks the run to stop. The frame loop leaves at the frame it is on.</summary>
    public void RequestStop() => _host.RequestStop();

    /// <summary>What the run has drawn and how far the game got, as a report an agent reads.</summary>
    public IdleGameReport Report() =>
        new(_contentRoot,
            [.. _packs.Packs.Select(pack => pack.Manifest.Id)],
            this.Arguments.Seed,
            this.Arguments.Width,
            this.Arguments.Height,
            Visible: false,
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
                _prices.PointsHeld));

    public void Dispose()
    {
        // The host first: it stops the simulation that reads the packs' content and writes to the log.
        _host.Dispose();
        _packs.Dispose();
        _metrics.Dispose();
        _log.Dispose();
    }

    /// <summary>Where the game's own pack sits under a content folder.</summary>
    private static string TheContentRootUnder(string contentRoot) =>
        Path.Combine(contentRoot, "IdleGame", "pack");

    /// <summary>Where the pack that holds the look of the workshops sits under a content folder.</summary>
    private static string TheLookRootUnder(string contentRoot) => Path.Combine(contentRoot, "IdleGameLook");

    // The packs the game plays out of, or a failure naming where they were looked for and what was wrong
    // with them: nothing else the run does makes sense without its content. The look is a pack of its own
    // over the game's, because a load that runs the simulation alone registers no material def type
    // (samples/IdleGameLook/pack.json).
    private static PackSet OpenThePacks(string contentRoot)
    {
        ImmutableArray<string> roots = [TheContentRootUnder(contentRoot), TheLookRootUnder(contentRoot)];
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

    // Everything the packs say, read once on the thread that opened them: the defs and rules the world is
    // built from, and the material defs a frame draws the yard with.
    private static (DefDatabase Defs, CompiledRules Rules, PackMaterials Materials) TheContent(PackSet packs)
    {
        IModule[] modules = [new IdleModule(), new IdleLookModule()];
        var materials = new PackMaterials();
        var content = ContentLoad.Of(
            packs, ModuleDefTypes.Of(modules), ModuleRuleValues.Of(modules), materials.Load);
        if (!content.Ok)
        {
            throw new InvalidOperationException(
                "The idle game's content could not be read: "
                + string.Join("; ", content.Errors.Select(error => error.Message)));
        }

        return (content.Database!, content.Rules, materials);
    }

    // The world and the session behind it, built on the thread that owns the world, which is where a
    // module's own connect hook runs.
    private static SessionPort TheGame(
        JsonLinesLog log,
        MetricSampler metrics,
        DefDatabase defs,
        CompiledRules rules,
        int seed,
        JobScheduler jobs,
        GameHost host,
        WorkshopsView workshops,
        GameReadings readings)
    {
        var world = new WorldBuilder([new IdleModule()])
        {
            // A line names a seed as a whole number; the world takes the whole range, of which that is part.
            Seed = new WorldSeed((ulong)seed),
            Time = TimeProvider.System,
            Log = log,
            Metrics = metrics,
            Jobs = jobs,
            Profiler = new Profiler(TimeProvider.System, ProfilerZones),
            Defs = defs,
            Rules = rules,
            ChunkSize = ChunkSize,
            MaximumLiveEntityIds = MostWorkshops,
            TimedTickCapacity = TimedTicks,
        }.Build();

        // Here, on the thread that owns the world: the subscription has to be in place before the world's
        // first publish, and the view reads the buffers it is handed and never the world itself.
        workshops.Open(host, world);
        readings.Open(host, world);
        var network = new LoopbackNetwork(
            1, PlaySessionBuilder.DefaultMessageByteLimit, LoopbackNetwork.DefaultInboxByteCapacity);
        var session = new PlaySessionBuilder(world, network.PeerAt(0))
        {
            SlotCount = 1,
            TurnDelay = 1,

            // Every command a player of this game gives. They are declared here, where the session is built,
            // because a session carries only the command types it was built with.
            CommandTypes =
            [
                IdleModule.Sell, IdleModule.SwitchAutoSell, IdleModule.BuyWorkshop, IdleModule.BuyUpgrade,
                IdleModule.Restart,
            ],
        }.Build();
        return new SessionPort(session.TryAdvance, session.Submit, () => session.Tick, world.StateHashNow);
    }
}
