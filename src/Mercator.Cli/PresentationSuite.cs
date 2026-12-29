// SPDX-License-Identifier: AGPL-3.0-only

using Mercator.Core;

namespace Mercator.Cli;

/// <summary>
/// The benchmark scenarios of the engine's presentation: the suite <c>presentation</c>, which measures a
/// frame rather than a tick - the event pump, the input state and, as later goals land, what is drawn. It is
/// a suite of its own because its scenarios open a window and start SDL, and <c>econ bench engine</c> must
/// stay free of both: <c>econ bench</c> makes a suite only once the command line has named it
/// (<see cref="BenchCommand"/>). The suite keeps what the latest pass of a scenario made, as the engine's own
/// suite does, so what really ran can be read after the pass. Public so the tests can run it.
/// </summary>
public sealed partial class PresentationSuite : IDisposable
{
    /// <summary>The suite's name: the pack part of every scenario name below.</summary>
    public const string Name = "presentation";

    // Measured frames enough that a stray allocation of a few bytes a frame cannot hide in the count and the
    // median sits on a frame of its own, which is the count the allocation test runs with
    // (EventPumpAllocationTests). The warm-up is eight times the 64 frames it began as, because something of
    // SDL's or the runtime's is paid once between the 64th and the 512th frame: with 64 warm-up frames
    // every pass on the owner's PC read a maximum of 0.70 to 0.95 ms against a median of 0.0026 ms, and with
    // 512 the maximum is 0.0049 to 0.0132 ms (progress.md, T6). A pass is milliseconds either way.
    private const int InputFrameWarmUpFrames = 512;
    private const int InputFrameMeasuredFrames = 1_024;

    // The epic's provisional budget was a median of 0.1 ms, a seventieth of the 6.9 ms frame a game at
    // 144 fps has (goal.md, *Performance*; design section 9). Seven Release passes on the owner's PC, while
    // another lane was measuring beside them, read medians of 0.0026 to 0.0044 ms, 99th percentiles of
    // 0.0042 to 0.0109 ms and a slowest frame of 0.0298 ms (progress.md, T6), so the median is tightened to
    // four and a half times the slowest median measured and the 99th percentile to four and a half times the
    // worst, which leaves room for the owner's own game beside a run. The slowest frame keeps the frame
    // instead: on the same PC it read between 0.0049 and 1.07 ms over the task's runs, by how loaded the
    // machine was, so a maximum in microseconds would fail on the load of the moment rather than on a slower
    // pump, while a frame of input that cost a whole frame at 144 fps is a hitch whatever the load (design
    // section 9). A provisional budget may be tightened from a measurement and never loosened.
    private static readonly TickBudget InputFrameBudget = new(
        Median: TimeSpan.FromMilliseconds(0.02),
        Percentile99: TimeSpan.FromMilliseconds(0.05),
        Maximum: TimeSpan.FromMilliseconds(6.9));

    // The run length of the interface scenes, which is the text scene's for the same reasons: an odd count of
    // at least a thousand frames, after sixty that let the GPU's clocks climb (PresentationSuite.TextLoad.cs).
    private const int InterfaceWarmUpFrames = TextLoadWarmUpFrames;
    private const int InterfaceMeasuredFrames = TextLoadMeasuredFrames;

    private InputFrameLoad? _inputFrame;

    // Whichever interface scene ran last (widgets, typing, charts, layout, the drawn table, the switch,
    // binding, the sample screen, the tree read and the development tools over the table): only
    // one of them can exist at a time, so one place holds the one there is.
    private IDisposable? _interfaceLoad;

    // Whether a pass has ever been started on this suite, which is what says whether there is anything to
    // release (ReleaseTheLatestPass).
    private bool _aPassHasRun;

    /// <summary>
    /// The events the frame scenario injects before every frame, for a test and a report to read the number
    /// off the load itself.
    /// </summary>
    public static int InputFrameEventsPerFrame => InputFrameLoad.EventsPerFrame;

    /// <summary>The name of the gamepad the frame scenario plugs in, which its frame's state reads back.</summary>
    public static string InputFramePadName => InputFrameLoad.PadName;

    /// <summary>The pack the frame scenario's bindings and the actions they name are declared in.</summary>
    public static string InputFrameActionPack => InputFrameBindings.PackId;

    /// <summary>How many bindings a frame of the frame scenario resolves.</summary>
    public static int InputFrameBindingCount => InputFrameBindings.Count;

    /// <summary>The frames one pass of the frame scenario pumps, warm-up and measured together.</summary>
    public static int InputFrameFrames => InputFrameWarmUpFrames + InputFrameMeasuredFrames;

    /// <summary>The suite's scenarios, in the order a pass runs them. Nothing of them runs until one starts.</summary>
    public BenchmarkScenario[] Scenarios() =>
        [InputFrameScenario(), MeshLoadScenario(false), MeshLoadScenario(true),
         PlanetLoadScenario(offTheFrame: false), PlanetLoadScenario(offTheFrame: true),
         TextLoadScenario(), TextLoadRefillScenario(),
         HostScenario(10), HostScenario(20), HostScenario(40), HostScenario(0), HeaviestWorldScenario(),
         FrameLoadScenario(), LayoutLoadScenario(), LayoutLoadFrameScenario(), TableLoadScenario(), ThemeSwitchScenario(),
         BindLoadTickScenario(watched: false), BindLoadTickScenario(watched: true), BindLoadScenario(),
         WidgetsLoadScenario(), TypingLoadScenario(), ChartLoadScenario(), UiFrameLoadScenario(),
         TreeReadScenario(),
         DevToolsConsoleScenario(toolsOpen: false), DevToolsConsoleScenario(toolsOpen: true),
         DevToolsInspectorScenario(),
         ModDevModeScenario(modeIsOn: false), ModDevModeScenario(modeIsOn: true),
         MomentReportScenario(), ReplayScrubScenario()];

    /// <summary>Closes the window or GPU device of the latest pass and shuts SDL down.</summary>
    public void Dispose()
    {
        // Only a suite a pass has run on goes near the release path. Releasing a pass disposes whichever
        // scene ran and every drawn scene owns a GPU device of its own, so that path names SDL and the
        // runtime loads the binding the moment it compiles it - before a line of it runs, and whether or not
        // there is a scene to dispose. A reader of this suite's scenario list makes and drops one without
        // ever drawing, and a verb of econ that does not render must start no SDL
        // (SdlStaysUnloadedTests, work/m4-platform-input/goal.md, *Done when*).
        if (_aPassHasRun)
        {
            ReleaseTheLatestPass();
        }

        // The generated textures outlive a pass, as the engine suite's do: they end with the suite.
        _frameLoadArt?.Dispose();
        _frameLoadArt = null;
    }

    // Every scenario here owns SDL's process-wide state for the life of its pass, and only one App may exist
    // at a time, so a start releases whichever scenario ran before it and not only its own kind. Internal
    // because the acceptance suite measures these scenes beside the engine suite's own drawn scenes, and a
    // pass of either has to go before a pass of the other starts (PresentationAcceptance).
    internal void ReleaseTheLatestPass()
    {
        // Every start of a pass comes through here before it takes SDL's state, so this is where the suite
        // learns it has been drawn on (Dispose).
        _aPassHasRun = true;
        _inputFrame?.Dispose();
        _inputFrame = null;
        _meshLoad?.Dispose();
        _meshLoad = null;
        _planetLoad?.Dispose();
        _planetLoad = null;
        DisposeTextLoad();
        _hostLoad?.Dispose();
        _hostLoad = null;
        _heaviestWorld?.Dispose();
        _heaviestWorld = null;
        _frameLoad?.Dispose();
        _frameLoad = null;
        _interfaceLoad?.Dispose();
        _interfaceLoad = null;
    }

    // A scene of its own for every start, made only once the pass before it has let SDL go.
    private T StartInterfaceLoad<T>(Func<T> scene)
        where T : IDisposable
    {
        ReleaseTheLatestPass();
        var load = scene();
        _interfaceLoad = load;
        return load;
    }

    private BenchmarkScenario InputFrameScenario() =>
        new(
            $"{Name}:input-frame", InputFrameWarmUpFrames, InputFrameMeasuredFrames, InputFrameBudget,
            StartInputFrame)
        {
            // The burst is injected between frames, where it is not timed: what the budget is a promise about
            // is the pump and the input state, from the start of the frame to the state being complete
            // (goal.md, *Performance*).
            BeforeEachTick = frame => _inputFrame?.InjectAFrameOfPlay(frame),

            // The frames the pass pumped and the last one's input state, which says the frames really ran and
            // what the burst came to: a pass that skipped a frame would reach another count, and a burst that
            // stopped arriving another state (goal.md, *Visibility*).
            Produced = () => _inputFrame is { } load
                ? $"{load.Frames} frames, {load.LastFrameJson()}"
                : "no pass",
        };

    // A load of its own for every start, as the engine suite's scenarios have: SDL, the window, the pump and
    // the pad are made here, so a measured frame only pumps. The pass before it is shut down first, because
    // one App owns SDL's process-wide state and only one may exist at a time; the last pass goes on dispose.
    private Action<long> StartInputFrame(TimeProvider time)
    {
        ReleaseTheLatestPass();

        var load = new InputFrameLoad();
        _inputFrame = load;

        return _ => load.RunFrame();
    }
}
