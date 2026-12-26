// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;
using Economicon.Core;
using Economicon.Core.Jobs;
using Economicon.Host;
using Economicon.Moments;
using Economicon.Persistence;
using Economicon.Render;
using Economicon.Reports;
using Economicon.Sim;
using Economicon.UI;
using Economicon.UI.Tests;
using Microsoft.Extensions.Logging;
using NUnit.Framework;

namespace TestMod.Presentation.Tests;

/// <summary>
/// A second game a moment can be reported from, composed the way a game's program composes one and sharing
/// nothing with the engine's own report fixture: its world is the mod's two stores, the only view it opens is
/// the mod's floor, its save is written through the engine's persistence path, and the report is asked for by
/// the mod's own code rather than by a key (goal.md, "Prove integration with two independently configured
/// hosted worlds through public APIs").
/// </summary>
/// <remarks>
/// The simulation is paused and stepped rather than paced, so the warmth the floor publishes is exactly the
/// mod's own arithmetic for the ticks that were asked for and a picture of it can be read pixel by pixel.
/// </remarks>
internal sealed class GameOnTheModsFloor : IDisposable
{
    /// <summary>
    /// How large the window is. The floor draws one pixel a cell at the window's corner, so this only has to
    /// be larger than the floor; everything beyond it is what the frame was cleared to.
    /// </summary>
    internal const int WindowSize = 32;

    /// <summary>
    /// How warm a cell has to be drawn before the mod reports the moment. Above what two ticks of heating
    /// bring the warmest cell to (the stove's own reaches 26) and under what three bring it to (39), so the
    /// floor passes the mark on the third tick and on no earlier one.
    /// </summary>
    internal const float WarmthWorthReporting = 30f;

    /// <summary>The ticks the floor is heated for before the picture is taken.</summary>
    internal const int TicksOfHeating = 3;

    /// <summary>How long the fixture waits on the simulation thread before calling it a hang.</summary>
    private const int LongEnoughForABoundary = 60_000;

    /// <summary>
    /// How many sprites a frame may hold: one for each cell of the mod's floor, with room over. The box is
    /// never drawn here, so no glyph is ever asked for.
    /// </summary>
    private const int SpritesTheFloorDraws = 256;

    /// <summary>The size the note box's text is measured at, which no test here depends on.</summary>
    private const int PixelSize = 13;

    /// <summary>
    /// How long a report is given to end before a test calls it a hang. A report takes milliseconds on a
    /// quiet PC; this is far past what one takes on a PC whose cores are mostly the owner's game's.
    /// </summary>
    private static readonly TimeSpan HowLongAReportMayTake = TimeSpan.FromSeconds(30);

    private readonly MemoryStream _written =
        new(new byte[1024 * 1024], 0, 1024 * 1024, writable: true, publiclyVisible: true);

    private readonly JsonLinesLog _log;
    private readonly GameHost _host;
    private readonly MetricSampler _metrics = new(capacity: 8);
    private readonly FloorView _floor = new(PublicationHandover<FloorCell>.MinimumBufferCount);
    private World? _world;

    /// <summary>
    /// A started game whose reports go under <paramref name="reportsFolder"/>, heated for
    /// <see cref="TicksOfHeating"/> ticks and drawn, so the frame the window last showed holds the mod's
    /// floor at exactly that warmth.
    /// </summary>
    internal GameOnTheModsFloor(string reportsFolder)
    {
        var limits = new MomentReportLimits();
        this.RecentLog = limits.NewRecentLog();
        _log = new JsonLinesLog(_written, world: 0, LogLevel.Information, linesPerTick: 64, this.RecentLog);
        try
        {
            _host = new GameHost(
                _log,
                new RendererSettings(
                    2, SpritesTheFloorDraws, RendererSettings.DefaultUploadBytesPerFrame),
                WindowSize,
                WindowSize);
            // A clock that never moves: the simulation paces its ticks by it, so nothing has ticked when
            // the pause below is applied and the ticks this fixture asks for are the only ones the floor is
            // heated by. Stepping does not read the clock.
            _host.StartSimulation(1, 4, 1, this.TheModsWorld, new AClockThatStandsStill());
            this.Box = this.TheNoteBoxOutOfTheReportPack();
            this.Requests = new MomentRequests(
                reportsFolder, TimeProvider.System, limits, this.RecentLog);
            this.Reporting = new MomentReporting(
                _host,
                this.Requests,
                this.Box,
                new RunFacts
                {
                    Game = "the mod's floor 1.0.0",
                    Mods = [new VersionedId("testmod", "1.0.0")],
                    Packs = [new VersionedId("economicon.moments", "1.0.0")],
                },
                new MachineFacts { System = "a test machine" },
                this.CopyTheWorld,
                _log.CreateLogger("economicon.moments"));
            this.Moment = new FloorMoment(this.Reporting, _log, WarmthWorthReporting);

            // The game's own interface step: the report surface reads the frame, and then the mod is asked
            // whether its floor is worth a report of this one. Both belong to the thread that draws.
            _host.InputStep = input =>
            {
                var taken = this.Reporting.WhatTheReportTook(input);
                _ = this.Moment.ReportTheFloorIfItGotTooHot();
                return taken;
            };

            this.HeatTheFloorAndDrawIt();
        }
        catch
        {
            this.Dispose();
            throw;
        }
    }

    /// <summary>The report surface itself, which this game's program composed and handed the mod.</summary>
    internal MomentReporting Reporting { get; } = null!;

    /// <summary>The run's outstanding reports, which the game owns and the surface asks for one from.</summary>
    internal MomentRequests Requests { get; } = null!;

    /// <summary>The box the note would be typed in, which the mod submits over rather than typing into.</summary>
    internal NoteBox Box { get; } = null!;

    /// <summary>The mod's own watch on its floor, which asks the engine for the report.</summary>
    internal FloorMoment Moment { get; } = null!;

    /// <summary>The ring the run's log appends to, which a report copies its recent lines out of.</summary>
    internal RecentLines RecentLog { get; } = null!;

    /// <summary>The world the mod's modules built, which the save in a report is a copy of.</summary>
    internal World World => _world ?? throw new InvalidOperationException("The world was never built.");

    /// <summary>The modules this game's world is built from, which a reader of its save needs.</summary>
    internal static IModule[] TheModsModules() => [new FloorModule(), new StockroomModule()];

    /// <summary>Pumps one frame, which is where the report surface reads the keyboard.</summary>
    internal void Frame() => _host.NextFrame(default);

    /// <summary>Pumps <paramref name="frames"/> frames, for whatever a frame carries onward.</summary>
    internal void Frames(int frames)
    {
        for (var more = 0; more < frames; more++)
        {
            this.Frame();
        }
    }

    /// <summary>Pumps frames until the request that was collecting has ended, or fails the test.</summary>
    internal void FramesUntilTheReportEnds() =>
        Assert.That(
            SpinWait.SpinUntil(
                () =>
                {
                    this.Frame();
                    return this.Reporting.Collecting is null;
                },
                HowLongAReportMayTake),
            Is.True,
            "the report ended");

    /// <summary>What the run has written to its log, which is where the mod's own lines land.</summary>
    internal string TheLog()
    {
        _log.Flush();
        return System.Text.Encoding.UTF8.GetString(_written.GetBuffer(), 0, (int)_written.Position);
    }

    public void Dispose()
    {
        this.Requests?.Dispose();
        _host?.Dispose();
        _metrics.Dispose();
        _log?.Dispose();
        _written.Dispose();
    }

    // The mod's own world, built on the simulation's thread from the scheduler the host made for it: the
    // floor and the stockroom, both registered by modules of the mod's own pack. The session is the world
    // itself, because this game has one player and no transport.
    private SessionPort TheModsWorld(JobScheduler jobs)
    {
        var world = new WorldBuilder(TheModsModules())
        {
            Seed = new WorldSeed(20_261_225),
            Time = TimeProvider.System,
            Log = _log,
            Metrics = _metrics,
            Profiler = new Profiler(TimeProvider.System, capacity: 8),
            Jobs = jobs,
            ChunkSize = 16,
            MaximumLiveEntityIds = 8,
            TimedTickCapacity = 8,
            HashTickCapacity = 64,
        }.Build();
        Volatile.Write(ref _world, world);
        return new SessionPort(
            () =>
            {
                world.Advance();
                return true;
            },
            static (_, _, _) => 0,
            () => world.Tick,
            world.StateHashNow);
    }

    // The note box out of the engine's own report pack, loaded the way a game loads it: the folder the pack
    // travels in opened through PackSet.Open, the def types registered by a module as a host registers them,
    // and the theme and screen libraries' own stages attached to the load. Measured in a face that
    // rasterizes nothing, because no test here draws the box.
    private NoteBox TheNoteBoxOutOfTheReportPack()
    {
        var views = new ViewModelTypes();
        NoteBox.RegisterTheViewModel(views);
        var screens = new ScreenLibrary(new WidgetTypes(), views);
        var themes = new ThemeLibrary();
        using var packs = PackSet.Open([MomentReporting.PackFolder]);
        var load = ContentLoad.Of(
            packs,
            ModuleDefTypes.Of(new ReportPackDefsModule()),
            new RuleValueCatalogue([]),
            themes.Load,
            screens.Load,
            _host.Bindings.Load);
        Assert.That(
            load.Errors,
            Is.Empty,
            string.Join("; ", load.Errors.Select(fault => fault.Message)));
        return new NoteBox(screens, themes, TimeProvider.System, new FixedAdvanceFontFace(), PixelSize);
    }

    // Opens the mod's floor, heats it for the ticks a picture is read against, and draws it: the simulation
    // is stepped rather than paced, so the warmth the frame shows is the mod's own arithmetic for exactly
    // those ticks. The first step is its own, because a world publishes only to a reader already listening
    // and the view subscribes at the boundary after it was opened.
    private void HeatTheFloorAndDrawIt()
    {
        Assert.That(
            SpinWait.SpinUntil(() => Volatile.Read(ref _world) is not null, LongEnoughForABoundary),
            Is.True,
            "the mod's world was built");
        _host.QueueSpeed(0);
        this.PausedAt(0);
        _floor.Open(_host, this.World, this.Moment);
        this.Frames(2);
        this.StepTo(1);
        this.Frames(2);
        this.StepTo(TicksOfHeating);
        this.FramesUntilTheModReports();
    }

    // Frames until the mod has asked for its report. It asks on the interface step of the frame after the
    // one that drew the warmth it decided by, so this is two frames on a PC that hands the publication over
    // at once and a few more on one that does not; a floor that never reaches the mark fails here.
    private void FramesUntilTheModReports() =>
        Assert.That(
            SpinWait.SpinUntil(
                () =>
                {
                    this.Frame();
                    return this.Moment.Note is not null;
                },
                HowLongAReportMayTake),
            Is.True,
            "the mod reported the moment its floor got too hot");

    private void PausedAt(long tick)
    {
        var rate = -1;
        var boundary = -1L;
        Assert.That(
            SpinWait.SpinUntil(() => _host.TryReadSpeed(out rate, out boundary), LongEnoughForABoundary),
            Is.True,
            "the pause was applied");
        Assert.That((rate, boundary), Is.EqualTo((0, tick)));
    }

    private void StepTo(long tick)
    {
        _host.QueueStep((int)(tick - this.World.Tick));
        var reached = -1L;
        Assert.That(
            SpinWait.SpinUntil(() => _host.TryReadStep(out reached), LongEnoughForABoundary),
            Is.True,
            "the step was taken");
        Assert.That(reached, Is.EqualTo(tick));
    }

    // The game's own copy of its world, taken on the simulation's thread between two ticks: the snapshot is
    // made here, where no tick is running, and the writing of it is the delegate's, which the report runs on
    // a thread of its own (work/report-hotkey/progress.md, T7).
    private StateOfTheMoment CopyTheWorld(long tick)
    {
        var world = this.World;
        var contents = new SaveContents
        {
            Snapshot = WorldSnapshot.Of(world),
            Modules = SavedModule.AllOf(world),
            Stores = SavedStoreVersion.AllOf(world),
        };

        return new StateOfTheMoment(tick, to => SaveWriter.Write(to, contents), NotCopied: null);
    }

    // A clock whose time never passes, so the simulation's pacing never fires a tick of its own.
    private sealed class AClockThatStandsStill : TimeProvider
    {
        public override long TimestampFrequency => 1000;

        public override long GetTimestamp() => 0;
    }
}
