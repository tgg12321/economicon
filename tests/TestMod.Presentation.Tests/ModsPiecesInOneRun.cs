// SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using System.Text.Json;
using Economicon.Content;
using Economicon.Core;
using Economicon.Core.Jobs;
using Economicon.DevTools;
using Economicon.DrivenHost;
using Economicon.Host;
using Economicon.Platform;
using Economicon.Render;
using Economicon.Sim;
using Economicon.UI;
using Economicon.UI.Tests;
using Microsoft.Extensions.Logging;
using NUnit.Framework;

namespace TestMod.Presentation.Tests;

/// <summary>
/// One game with every piece of the stand-in presentation mod in it, composed the way a game's program
/// composes one: the mod's own world turning under a host, its generated view model subscribed to the
/// publication that world's module registers, its screen opened out of its own pack and styled by its own
/// theme, and the engine's development tools open over the lot with the mod's panel in them. Both screens are
/// read and driven through the control methods a game's program hands its own screens to, so every piece is
/// reachable with no window at all (goal.md, <i>A mod end to end</i>).
/// </summary>
internal sealed class ModsPiecesInOneRun : IDisposable
{
    /// <summary>The screen the mod's own pack declares, which this run opens.</summary>
    internal const string FloorScreen = "testmod.floor:warmth";

    /// <summary>The widget of the mod's own kind on that screen, which its own pack declares by ID.</summary>
    internal const string TheBar = "testmod.floor:bar";

    /// <summary>The table that screen binds to the mod's view model, a row a floor cell.</summary>
    internal const string TheCells = "testmod.floor:cells";

    /// <summary>The label that screen binds to the tick the mod's view model was filled from.</summary>
    internal const string TakenAt = "testmod.floor:taken-at";

    /// <summary>The panel the mod declares on the tools' own screen, and the bar of its own kind in it.</summary>
    internal const string ThePanel = "testmod.devtools:panel";

    internal const string ThePanelsBar = "testmod.devtools:warmth";

    /// <summary>The size the two screens' text is measured at, which no test here depends on.</summary>
    private const int PixelSize = 13;

    /// <summary>
    /// The window the run draws into, large enough that the tools' own strip of panels lays out where a
    /// click by ID reaches it, as a developer's own window is.
    /// </summary>
    private const int Width = 2560;

    private const int Height = 1440;

    /// <summary>How long the fixture waits on the simulation thread before calling it a hang.</summary>
    private const int LongEnoughForAPublication = 60_000;

    /// <summary>
    /// The ticks the floor is stepped for before anything is read off the screen: enough that the warmest
    /// cells differ from the coldest, so the table shows numbers that differ from row to row.
    /// </summary>
    private const int TicksOfHeating = 3;

    /// <summary>How many quads and glyph runs the mod's screen can put in one frame's draw list.</summary>
    private const int DrawListRoom = 1024;

    private readonly JsonLinesLog _log = new(Stream.Null, world: 0, LogLevel.Information);
    private readonly GameHost _host;
    private readonly FloorScreens _floor = new();
    private readonly ScreenLibrary _screens;
    private readonly ThemeLibrary _themes = new();
    private readonly WidgetTree _tree;
    private readonly ScreenBindings _bindings;
    private readonly ScreenReads _floorReads = new();
    private readonly ScreenReads _toolsReads = new();
    private readonly ToolsScreen _tools;
    private readonly IReadOnlyList<(string Name, ControlMethod Method)> _methods;
    private readonly UiDrawList _drawn = new(
        new DrawQuad[DrawListRoom], new DrawGlyphRun[DrawListRoom], new LaidOutGlyph[DrawListRoom * 8]);

    private readonly MetricSampler _metrics = new(capacity: 8);
    private readonly MemoryStream _written = new();
    private World? _world;
    private long _frame;
    private long _milliseconds;

    internal ModsPiecesInOneRun()
    {
        var views = new ViewModelTypes();
        _floor.Register(views);
        ToolsScreen.RegisterTheViewModel(views);
        var widgets = WarmthBarType.RegisteredBesideTheEngineKinds();
        _screens = new ScreenLibrary(widgets, views);
        _tree = new WidgetTree(widgets);
        try
        {
            _host = new GameHost(
                _log, new RendererSettings(2, 1, RendererSettings.DefaultUploadBytesPerFrame), Width, Height);
            _host.StartSimulation(1, 4, 1, this.TheModsWorld, new AClockThatStandsStill());
            Assert.That(
                SpinWait.SpinUntil(() => Volatile.Read(ref _world) is not null, LongEnoughForAPublication),
                Is.True,
                "the mod's world was built");

            // Held before anything subscribes, so the only ticks the floor publishes are the ones stepped
            // below and the warmth the screen shows is the mod's own arithmetic for exactly those.
            _host.QueueSpeed(0);
            this.WaitForThePause();
            this.Load();
            _floor.Subscribe(this.World);
            _bindings = _floor.Bindings(new TextLibrary(_log.CreateLogger("testmod.floor")));
            _screens.Open(_tree, new NamespacedId(FloorScreen), new FixedAdvanceFontFace(), PixelSize, _bindings);
            _tree.Restyle(_themes.Resolve(TheModsTheme));

            _tools = new ToolsScreen(
                _screens,
                _themes,
                new TimeControls(_host),
                WhatTheConsoleAnswers,
                WhatTheTunablesAnswer,
                new StateQueries(_host));
            _methods = ScreenControl.MethodsFor(
                () => _tools.IsOpen ? _toolsReads : _floorReads,
                () => ++_milliseconds,
                this.DrawAFrame,
                static (screen, id, at) => screen.Click(id, at));
            this.Frames(2);
            this.StepTo(TicksOfHeating);
            this.FramesUntilTheFloorHasPublished();
        }
        catch
        {
            this.Dispose();
            throw;
        }
    }

    /// <summary>The theme the mod's own pack declares, which its screen is drawn in.</summary>
    internal static NamespacedId TheModsTheme => new("testmod.floor:workshop");

    /// <summary>The style class that theme gives the bar on the mod's own screen.</summary>
    internal static string TheBarsStyleClass => "stove";

    /// <summary>The world the mod's modules built, which its view model reads the publications of.</summary>
    internal World World => _world ?? throw new InvalidOperationException("The world was never built.");

    /// <summary>The mod's view model, filled from the publication its simulation side registers.</summary>
    internal WarmthReadings Readings => _floor.Readings;

    /// <summary>What a frame of the mod's own screen put in the draw list, read after the last frame.</summary>
    internal UiDrawList Drawn => _drawn;

    /// <summary>Opens the engine's development tools over the running screen, as a bound key does.</summary>
    internal void OpenTheTools()
    {
        _tools.Open(new FixedAdvanceFontFace(), PixelSize);
        this.DrawAFrame();
    }

    /// <summary>
    /// Asks one of the control methods for something and answers the JSON it wrote, exactly as a control
    /// client reads it off the wire.
    /// </summary>
    /// <param name="method">The method's name, as <c>econ call</c> spells it.</param>
    /// <param name="arguments">The arguments object's JSON, or null where the method takes none.</param>
    internal string Ask(string method, string? arguments = null)
    {
        var found = _methods.Single(entry => string.Equals(entry.Name, method, StringComparison.Ordinal));
        _written.SetLength(0);
        var writer = new Utf8JsonWriter(_written);
        found.Method(
            new ControlRequest(
                method, default, arguments is null ? default : Encoding.UTF8.GetBytes(arguments)),
            writer);
        writer.Flush();
        return Encoding.UTF8.GetString(_written.GetBuffer(), 0, (int)_written.Length);
    }

    /// <summary>The widgets of the screen the run is showing, as the control answer writes them.</summary>
    internal static JsonElement[] WidgetsOf(JsonDocument tree) =>
        [.. tree.RootElement.GetProperty("widgets").EnumerateArray()];

    /// <summary>One widget of that answer by its ID, which fails the test where the tree holds no such one.</summary>
    internal static JsonElement Widget(JsonElement[] widgets, string id) =>
        widgets.Single(widget => string.Equals(
            widget.GetProperty("id").GetString(), id, StringComparison.Ordinal));

    public void Dispose()
    {
        _toolsReads.Dispose();
        _floorReads.Dispose();
        _host?.Dispose();
        _metrics.Dispose();
        _written.Dispose();
        _log.Dispose();
    }

    // What the console and the tunables panel of the tools answer: a game's program hands each of them one
    // delegate, and this run hands back what it was asked about. Neither is a piece of the mod, and what the
    // engine's own tools make of an answer is held to by their own tests.
    private static int WhatTheConsoleAnswers(ReadOnlySpan<char> line, Span<char> answer) =>
        Echoed(line, answer);

    private static int WhatTheTunablesAnswer(
        ReadOnlySpan<char> tunable, ReadOnlySpan<char> value, Span<char> answer) =>
        Echoed(tunable, answer);

    private static int Echoed(ReadOnlySpan<char> asked, Span<char> answer)
    {
        var written = Math.Min(asked.Length, answer.Length);
        asked[..written].CopyTo(answer);
        return written;
    }

    // The mod's own packs in a game's load order, after the pack the engine's tools arrive in: the folders
    // opened through PackSet.Open, the mod's own def type brought by its own module beside the host's, and
    // the theme and screen libraries' own stages attached to the load, exactly as a game loads a code mod.
    private void Load()
    {
        using var packs = PackSet.Open(
            [ToolsScreen.PackFolder, PackAt("testpack-mod-screens"), PackAt("testpack-devtools-mod-panel")]);
        var load = ContentLoad.Of(
            packs,
            ModuleDefTypes.Of(new EngineScreenDefsModule(), new ScreenModule()),
            new RuleValueCatalogue([]),
            _themes.Load,
            _screens.Load,
            new InputBindings().Load);
        Assert.That(
            load.Errors,
            Is.Empty,
            string.Join("; ", load.Errors.Select(fault => $"{fault.Where}: {fault.Message}")));
    }

    private static string PackAt(string pack) =>
        Path.Combine(AppContext.BaseDirectory, "testpacks", pack);

    // The mod's own world, built on the simulation's thread from the scheduler the host made for it: the
    // floor and the stockroom, both registered by modules of the mod's own pack.
    private SessionPort TheModsWorld(JobScheduler jobs)
    {
        var world = new WorldBuilder([new FloorModule(), new StockroomModule()])
        {
            Seed = new WorldSeed(20_261_226),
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

    // The run is held at tick 0 before anything subscribes to the floor, so a reader is listening before the
    // first tick it is to be handed.
    private void WaitForThePause()
    {
        var rate = -1;
        var boundary = -1L;
        Assert.That(
            SpinWait.SpinUntil(
                () => _host.TryReadSpeed(out rate, out boundary), LongEnoughForAPublication),
            Is.True,
            "the pause was applied");
        Assert.That((rate, boundary), Is.EqualTo((0, 0L)));
    }

    // Pumps frames, which is where the view subscribes at a boundary and what a publication is handed over on.
    private void Frames(int frames)
    {
        for (var more = 0; more < frames; more++)
        {
            this.DrawAFrame();
        }
    }

    private void StepTo(long tick)
    {
        _host.QueueStep((int)(tick - this.World.Tick));
        var reached = -1L;
        Assert.That(
            SpinWait.SpinUntil(() => _host.TryReadStep(out reached), LongEnoughForAPublication),
            Is.True,
            "the step was taken");
        Assert.That(reached, Is.EqualTo(tick));
    }

    // Frames until the mod's view model holds a publication of the floor, which is what its table and its
    // label show. A floor that never publishes fails here rather than leaving the screen empty; nothing ticks
    // past this point, so what the view model holds is what every read of this run answers.
    private void FramesUntilTheFloorHasPublished() =>
        Assert.That(
            SpinWait.SpinUntil(
                () =>
                {
                    this.DrawAFrame();
                    return this.Readings.Tick >= 0;
                },
                LongEnoughForAPublication),
            Is.True,
            "the mod's floor published a tick its view model took");

    // One frame of the game's own loop: the newest publication into the view model, the bound widgets
    // refreshed from it, both trees laid out and drawn, and the point of the frame where an agent's read is
    // taken and its input applied.
    private void DrawAFrame()
    {
        _floor.TakeTheNewest();
        _ = _bindings.Refresh(_host.Tick);
        _tree.LayOut(Width, Height);
        _drawn.StartFrame(_tree.RectangleOf(WidgetTree.Root));
        _tree.WriteDrawList(_drawn);
        _frame++;
        _floorReads.ServeTheFrame(_tree, _frame);
        if (_tools.IsOpen)
        {
            _ = _tools.Refresh(_host.Tick);
            _tools.Tree.LayOut(Width, Height);
            _toolsReads.ServeTheFrame(_tools.Tree, _frame);
        }
    }
}
