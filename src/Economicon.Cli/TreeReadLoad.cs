// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.UI;

namespace Economicon.Cli;

/// <summary>
/// The <c>tree-read</c> scene: a screen of widgets drawn frame after frame while an agent reads its whole
/// widget tree, one answer asked for at every frame, and drives an input by widget ID instead of reading
/// every so many asks (work/m5-ui-control/goal.md, <c>Performance</c>). What a frame costs here is laying the
/// screen out, taking the one copy of it the waiting agent is served from, and drawing it; what an answer
/// costs beyond that copy is paid on the agent's own thread, where no frame waits for it. The scene is the
/// test screen that goal's performance row asks for: a screenful of widgets whose whole tree fits in one
/// default answer.
/// </summary>
public sealed partial class TreeReadLoad : IDisposable
{
    /// <summary>
    /// The widgets the screen holds at the shape the budget was measured on, the root among them: a default
    /// answer's whole page, so the agent reads the whole tree in one and the answer is at its limit.
    /// </summary>
    public const int Widgets = ScreenCopy.DefaultLimit;

    /// <summary>The width in pixels of the target the budget was measured on.</summary>
    public const int SceneWidth = 2_560;

    /// <summary>The height in pixels of the target the budget was measured on.</summary>
    public const int SceneHeight = 1_440;

    /// <summary>The cadence the budget was measured on: an answer asked for at every frame.</summary>
    public const int ReadEveryFrame = 1;

    /// <summary>
    /// How many asks apart the inputs are at the shape the budget was measured on: often enough that a run
    /// holds inputs of its own, rare enough that the scene is what it says it is, a tree read every frame.
    /// </summary>
    public const int InputEveryAsks = 100;

    /// <summary>
    /// The longest an answer may take from the agent asking to the JSON being written, which the goal states
    /// apart from the frame's own budget (work/m5-ui-control/goal.md, <c>Performance</c>).
    /// </summary>
    public static readonly TimeSpan LongestAnswer = TimeSpan.FromMilliseconds(100);

    // Filling the atlas: a frame draws every panel, so the characters arrive in the first frames, and the
    // fill is judged done once that many frames in a row rasterized nothing new.
    private const int QuietFramesThatFillTheAtlas = 8;

    // The most frames the fill may take before the scene gives up, well above what it has needed.
    private const int MostFramesFillingTheAtlas = 256;

    // Answers before the first frame a caller runs, so the buffers the copy and the writer behind an answer
    // reuse have finished growing and no measured frame or answer pays for growing one
    // (Economicon.UI.Tests.ScreenReadsAllocationTests, which reads the same figure off a warmed mechanism).
    private const int AnswersThatWarmTheBuffers = 8;

    // How long the frames of a warm-up or a shutdown may go on waiting for the agent before the scene gives
    // up on it: a frame loop that is serving answers brings one in a frame, so this is only ever reached by
    // an agent that has stopped asking. The same patience ScreenReads itself waits with.
    private static readonly TimeSpan GiveUpOnTheAgent = TimeSpan.FromSeconds(30);

    private readonly UiScene _scene;
    private readonly WidgetTree _tree;
    private readonly WidgetPanels _panels;
    private readonly UiDrawList _list;
    private readonly ScreenReads _reads = new();
    private readonly TimeProvider _time;
    private readonly int _widthInPixels;
    private readonly int _heightInPixels;
    private readonly int _readEveryFrames;
    private readonly int _inputEveryAsks;

    // The IDs of the buttons the inputs are aimed at, read off the tree once: reading one builds a string,
    // and an answer asked for inside a measured window may allocate nothing.
    private readonly string[] _buttonIds;

    // The one input delegate every ask reuses: a delegate built per input would allocate on the agent's
    // thread, whose bytes the scenario's zero-byte rule holds too.
    private readonly DrivenInput _focusTheNextButton;

    private readonly SemaphoreSlim _mayAsk = new(0);
    private readonly Thread? _agent;

    // What the two threads share: whether the frames owe the agent an answer. The frame thread claims the
    // slot before releasing the agent, so a frame that reads it as free is a frame nobody is asking at.
    private int _askInFlight;
    private bool _stopping;

    private long _frame;
    private long _framesRun;
    private long _quietFrames;
    private long _bytesOfQuietFrames;
    private long _framesTheAgentWasBusyAt;

    private TreeReadLoad(
        string name,
        TimeProvider time,
        int widgets,
        int widthInPixels,
        int heightInPixels,
        int readEveryFrames,
        int inputEveryAsks)
    {
        ArgumentNullException.ThrowIfNull(time);
        ArgumentOutOfRangeException.ThrowIfLessThan(widgets, WidgetPanels.SmallestScene, nameof(widgets));
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(widthInPixels);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(heightInPixels);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(readEveryFrames);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(inputEveryAsks);

        _time = time;
        _widthInPixels = widthInPixels;
        _heightInPixels = heightInPixels;
        _readEveryFrames = readEveryFrames;
        _inputEveryAsks = inputEveryAsks;

        var panels = WidgetPanels.PanelsThatFit(widgets);
        var extraLabels = widgets - WidgetPanels.WidgetsOf(panels);
        _scene = UiScene.Of(
            name, widthInPixels, heightInPixels, WidgetPanels.SpritesOf(panels, extraLabels), UiScene.NoLines);
        try
        {
            _tree = new WidgetTree();
            _panels = new WidgetPanels(_tree, _scene.Face, widgets, widthInPixels);
            _list = new UiDrawList(
                new DrawQuad[WidgetPanels.QuadsOf(panels)],
                new DrawGlyphRun[WidgetPanels.GlyphRunsOf(panels, extraLabels)],
                new LaidOutGlyph[WidgetPanels.GlyphsOf(panels, extraLabels)]);

            _tree.LayOut(widthInPixels, heightInPixels);
            _buttonIds = ButtonIdsOf(_tree, _panels);
            _focusTheNextButton = screen => screen.Focus(_buttonIds[_nextButton]);
            FillTheAtlas();

            _agent = new Thread(ReadTheTreeOverAndOver) { IsBackground = true, Name = $"{name} agent" };
            _agent.Start();
            WarmTheAnswers();
        }
        catch
        {
            try
            {
                ReleaseTheAgent();
            }
            finally
            {
                _reads.Dispose();
                _scene.Dispose();
            }

            throw;
        }
    }

    /// <summary>The scene at the shape the goal's budget names (work/m5-ui-control/goal.md, <c>Performance</c>).</summary>
    /// <param name="time">The clock the scene times its answers by, which is the pass's own.</param>
    public static TreeReadLoad Full(TimeProvider time) =>
        new("tree-read", time, Widgets, SceneWidth, SceneHeight, ReadEveryFrame, InputEveryAsks);

    /// <summary>
    /// The same scene with fewer widgets in a smaller target and a cadence of the caller's, which is how the
    /// test suite runs it: the same panels, the same answers and the same inputs, through the same code.
    /// </summary>
    /// <param name="time">The clock the scene times its answers by.</param>
    /// <param name="widgets">The widgets the screen holds, the root among them.</param>
    /// <param name="areaWidth">The width in pixels of the target.</param>
    /// <param name="areaHeight">The height in pixels of the target.</param>
    /// <param name="readEveryFrames">
    /// How many frames apart the asks are. One asks at every frame, which is the full scene; more leaves
    /// frames nobody asks the tree at, which is where the no-byte promise about an idle screen is read.
    /// </param>
    /// <param name="inputEveryAsks">How many asks apart the inputs are, an input taking an ask's place.</param>
    public static TreeReadLoad AtSize(
        TimeProvider time, int widgets, int areaWidth, int areaHeight, int readEveryFrames, int inputEveryAsks) =>
        new("tree-read-small", time, widgets, areaWidth, areaHeight, readEveryFrames, inputEveryAsks);

    /// <summary>The widgets the screen holds, the root among them.</summary>
    public int WidgetCount => _tree.Count;

    /// <summary>The panels of every widget kind the screen holds.</summary>
    public int Panels => _panels.Panels;

    /// <summary>The draw calls the last frame's interface pass issued.</summary>
    public int UiDrawCalls => _scene.UiDrawCalls;

    /// <summary>The frames so far that nobody was asking the tree at.</summary>
    public long QuietFrames => _quietFrames;

    /// <summary>The bytes those frames allocated on the frame thread, which the goal holds to none.</summary>
    public long BytesOfQuietFrames => _bytesOfQuietFrames;

    /// <summary>
    /// The bytes the agent's thread and the scene's upload and glyph threads have allocated since the scene
    /// started. The agent's own are in here because writing an answer out is work a frame handed to another
    /// thread, and the bench holds a scenario's other threads to the same zero as its tick's.
    /// </summary>
    public long BytesTheOtherThreadsAllocated =>
        _scene.BytesTheOtherThreadsAllocated + Interlocked.Read(ref _bytesTheAgentAllocated);

    /// <summary>
    /// Claims the answer the next frame owes the agent, where the cadence asks for one and the agent is not
    /// still writing the last. It runs between frames, where it is not measured, because the asking is the
    /// agent's work and not the frame's.
    /// </summary>
    public void BeforeTick()
    {
        if (_frame % _readEveryFrames != 0)
        {
            return;
        }

        // Claimed before the agent is let go, so a frame that reads the slot as free is a frame no ask can
        // arrive at: the flag goes up before the ask and comes down after the answer.
        if (Interlocked.CompareExchange(ref _askInFlight, 1, 0) != 0)
        {
            _framesTheAgentWasBusyAt++;
            return;
        }

        var input = TheNextAskIsAnInput();
        _mayAsk.Release();
        if (input)
        {
            WaitForTheInputToReachTheScreen();
        }
    }

    /// <summary>
    /// One frame: the screen is laid out, served at the point where it stands still, written to a draw list
    /// and drawn. Serving comes after the layout, which is where a hosted screen serves its own frames
    /// (<see cref="ScreenReads.ServeTheFrame"/>).
    /// </summary>
    public void RunTick()
    {
        // Read before and after the frame: a frame nobody claimed the slot at, and nobody claimed it during,
        // is a frame of a host no agent is reading, and its bytes are the ones the goal holds to none.
        var nobodyWasAsking = Volatile.Read(ref _askInFlight) == 0;
        var bytesBefore = GC.GetAllocatedBytesForCurrentThread();

        _tree.LayOut(_widthInPixels, _heightInPixels);
        _reads.ServeTheFrame(_tree, _frame);
        _list.StartFrame(_tree.RectangleOf(WidgetTree.Root));
        _tree.WriteDrawList(_list);
        _scene.DrawOneFrame(_list, UiScale.One);

        if (nobodyWasAsking && Volatile.Read(ref _askInFlight) == 0)
        {
            _quietFrames++;
            _bytesOfQuietFrames += GC.GetAllocatedBytesForCurrentThread() - bytesBefore;
        }

        // Written where the agent can read it: the frame an input is answered at is read against the frame
        // that was running when it asked, and the two threads must agree on which that was.
        Volatile.Write(ref _frame, _frame + 1);
        _framesRun++;
    }

    /// <inheritdoc cref="ScreenReads.AnAskIsWaitingForAFrame"/>
    internal bool AnAskIsWaitingForAFrame => _reads.AnAskIsWaitingForAFrame;

    /// <inheritdoc cref="UiScene.MeasuredUnder"/>
    internal string MeasuredUnder => _scene.MeasuredUnder;

    /// <summary>One frame of the scene as a bench row times it (<see cref="UiScene.FrameTick"/>).</summary>
    internal Action<long> FrameTick(TimeProvider time) => _scene.FrameTick(RunTick, time);

    /// <summary>Stops the agent, releases the scene's GPU objects and shuts SDL down.</summary>
    public void Dispose()
    {
        // The scene goes even when the agent could not be let go. SDL is process-wide and only one App may
        // exist at a time, so an App left behind by a release that threw would stop every drawn scene after
        // it in the process from starting at all (Economicon.Platform.App).
        try
        {
            ReleaseTheAgent();
        }
        finally
        {
            _answer.Dispose();
            _reads.Dispose();
            _scene.Dispose();
        }
    }

    // Whether the ask the agent is about to be let go for is an input rather than a read, which only the
    // cadence decides and so both threads can work out (TreeReadLoad.Agent.cs, AskOnce).
    private bool TheNextAskIsAnInput() =>
        Volatile.Read(ref _asks) % _inputEveryAsks == _inputEveryAsks - 1;

    // Waits for the input to be lodged with the screen, between frames, where nothing is measured, so that
    // the frame counted as the one it was asked at is the frame that then runs. An offscreen scene draws
    // frames many times faster than a game at 144 fps does, so a frame started while the agent was still
    // being woken would put frames of wake-up into the count of frames the input waited, which is a number
    // about this machine's thread scheduling and not about the screen. Only an input is waited for: a read
    // never is, because the frame never waits for an agent (design section 9).
    private void WaitForTheInputToReachTheScreen()
    {
        var began = _time.GetTimestamp();
        while (!_reads.AnAskIsWaitingForAFrame && Volatile.Read(ref _askInFlight) != 0)
        {
            if (_time.GetElapsedTime(began) > GiveUpOnTheAgent)
            {
                throw new TimeoutException(
                    FormattableString.Invariant(
                        $"The agent did not reach the screen with an input after {GiveUpOnTheAgent}, with {_reads.InputsApplied} inputs applied."));
            }

            Thread.Yield();
        }
    }

    // The buttons an input is aimed at, one per panel, named by the IDs the screen gave them.
    private static string[] ButtonIdsOf(WidgetTree tree, WidgetPanels panels)
    {
        var ids = new string[panels.Panels];
        for (var panel = 0; panel < ids.Length; panel++)
        {
            ids[panel] = tree.IdOf(panels.ButtonOf(panel));
        }

        return ids;
    }

    // Lets the agent go: it is stopped, woken in case it is parked on an ask a frame lodged, and then served
    // frames until its thread has ended.
    private void ReleaseTheAgent()
    {
        Volatile.Write(ref _stopping, true);

        // Woken before the frames are served, not after: an agent still parked on the ask in flight gives no
        // answer back once it is stopped, so a release that served frames for that answer first would be
        // waiting for one nobody is going to write (TreeReadLoad.Agent.cs, ReadTheTreeOverAndOver).
        _mayAsk.Release();
        try
        {
            ServeUntilTheAgentHasStopped();
        }
        finally
        {
            _mayAsk.Dispose();
        }
    }

    // Frames of serving alone until the agent's thread has ended, which is the one condition that holds
    // whatever the agent was doing when it was stopped: an agent part way through an answer needs frames to
    // finish it, and an agent that was only waiting to be let go needs none.
    private void ServeUntilTheAgentHasStopped()
    {
        if (_agent is null)
        {
            return;
        }

        var began = _time.GetTimestamp();
        while (!_agent.Join(TimeSpan.Zero))
        {
            _reads.ServeTheFrame(_tree, _frame);
            if (_time.GetElapsedTime(began) > GiveUpOnTheAgent)
            {
                throw new TimeoutException(
                    FormattableString.Invariant(
                        $"The agent was still reading the tree after {GiveUpOnTheAgent} of frames, with {_reads.AnswersWritten} answers in."));
            }

            Thread.Yield();
        }
    }

    // Frames of serving alone, with nothing drawn, until the answer in flight is written: a frame's serve is
    // all an agent waiting for the tree needs, and these frames are no caller's measurement.
    private void ServeUntilTheAgentIsIdle()
    {
        var began = _time.GetTimestamp();
        while (Volatile.Read(ref _askInFlight) != 0)
        {
            _reads.ServeTheFrame(_tree, _frame);
            if (_time.GetElapsedTime(began) > GiveUpOnTheAgent)
            {
                throw new TimeoutException(
                    FormattableString.Invariant(
                        $"The agent was still waiting for an answer after {GiveUpOnTheAgent} of frames, with {_reads.AnswersWritten} answers in."));
            }

            Thread.Yield();
        }
    }

    // Answers before the first frame a caller runs, each served by frames of this thread, so the buffers an
    // answer reuses have finished growing by the time anything is measured.
    private void WarmTheAnswers()
    {
        for (var answer = 0; answer < AnswersThatWarmTheBuffers; answer++)
        {
            BeforeTick();
            RunTick();
            ServeUntilTheAgentIsIdle();
        }

        ForgetTheSetupFrames();
    }

    // Every character the screen draws reaches the atlas and the GPU before the first frame a caller runs, so
    // no frame of the pass rasterizes, uploads or allocates for a character it has not seen.
    private void FillTheAtlas()
    {
        var quiet = 0;
        var frames = 0;
        while (quiet < QuietFramesThatFillTheAtlas)
        {
            if (frames >= MostFramesFillingTheAtlas)
            {
                throw new InvalidOperationException(
                    FormattableString.Invariant(
                        $"The screen's glyphs were still arriving after {frames} frames of warm-up."));
            }

            var cached = _scene.LastText.Atlas.GlyphsCached;
            _tree.LayOut(_widthInPixels, _heightInPixels);
            _list.StartFrame(_tree.RectangleOf(WidgetTree.Root));
            _tree.WriteDrawList(_list);
            _scene.DrawOneFrame(_list, UiScale.One);
            _scene.FillTheAtlas(_list, UiScale.One);
            quiet = _scene.LastText.Atlas.GlyphsCached == cached ? quiet + 1 : 0;
            frames++;
        }
    }
}
