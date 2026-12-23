// SPDX-License-Identifier: AGPL-3.0-only

using System.Numerics;
using Economicon.Core;
using Economicon.Core.Jobs;
using Economicon.Host;
using Economicon.Persistence;
using Economicon.Render;
using Economicon.Session;
using Economicon.Sim;
using Microsoft.Extensions.Logging;

namespace Economicon.Cli;

/// <summary>
/// The heaviest world the engine measures a frame beside: full-size <c>core-load</c> played through the
/// host's loopback session on eight simulation workers, with one tick in a hundred held open for at least
/// 50 ms and a snapshot of that world taken every hundred ticks, compressed and written on a thread of its
/// own (work/m4-frame-bench/goal.md, <c>Heaviest tick</c>). Every measured frame draws what the session
/// published; none of them waits for it.
/// </summary>
/// <remarks>
/// The world is built here with its own numbers rather than through the engine suite's start, as
/// <see cref="AutosaveLoad"/> builds its own: the three worlds share <see cref="CoreLoadModule"/> and differ
/// in their pool, their modules and their tick capacity, and the host owns this one's pool.
/// </remarks>
internal sealed partial class HeaviestWorldLoad(int framesInFlight, int heavyEveryTicks, TimeSpan heavyTickLength)
    : IDisposable
{
    /// <summary>
    /// The frames a pass draws before the measured ones. Eight times the 64 the host rows began at, for the
    /// frame scenario's reason: something of SDL's or the runtime's is paid once between the 64th and the
    /// 512th frame (<see cref="PresentationSuite"/>).
    /// </summary>
    internal const int Warmup = 512;

    /// <summary>
    /// The measured frames a pass runs before it asks whether the simulation's own events have happened: the
    /// 10,000 the goal's acceptance asks of every drawn scene, rounded up to a whole power of two.
    /// </summary>
    internal const int Measured = 10_240;

    /// <summary>
    /// The most measured frames one pass may run. The window has to hold a heavy tick and an autosave, which
    /// come every hundred ticks, so at the host's 40 ticks a second it may have to span 2.5 seconds; on the
    /// owner's PC a frame of this scene is tens of microseconds, which puts that span at tens of thousands of
    /// frames. This leaves room for a machine twice as fast as that before a pass stops without its events,
    /// and the pass faults when it does rather than passing quietly (<see cref="Faults"/>). A megabyte of
    /// times, made once a pass.
    /// </summary>
    internal const int MostMeasured = 131_072;

    /// <summary>
    /// The simulation workers the host starts: the eight threads <c>core-load</c> is measured on
    /// (<see cref="EngineSuite.CoreLoadThreads"/>). The frame thread is none of them - it never enters the
    /// scheduler - so the participants the scheduler counts are these alone
    /// (<see cref="JobScheduler.ThreadCount"/>).
    /// </summary>
    internal const int Workers = EngineSuite.CoreLoadThreads;

    /// <summary>The ticks a second the host runs the session at: the fastest speed it allows.</summary>
    internal const int Rate = 40;

    /// <summary>
    /// One tick in this many the scene holds open, and the tick after each of those takes a snapshot: the
    /// cadence the goal names. A caller hands its own, so a test can hold a tick open long enough to drive
    /// frames through it by hand.
    /// </summary>
    internal const int HeavyEveryTicks = 100;

    /// <summary>How long a held tick lasts at least (goal.md, <c>Heaviest tick</c>).</summary>
    internal static readonly TimeSpan HeavyTickLength = TimeSpan.FromMilliseconds(50);

    private const int Width = 2560;
    private const int Height = 1440;

    // A pooled copy for every save the writing thread can be behind on. A snapshot of this world is a few
    // megabytes and the ticks between two saves are seconds, so the thread is never behind by more than one
    // on any machine the engine runs on; four leave room for a runner whose cores the eight workers have, and
    // a refusal fails the pass rather than quietly saving less than it says (Faults).
    internal const int PooledCopies = 4;

    // The chunk size T6 of the snapshot goal measured fastest, and read limits sized from this world: a chunk
    // may decompress to its own stated size and no more (work/m2-snapshots/progress.md, T1 and T6).
    internal const int ChunkSizeBytes = 256 * 1024;
    private const int MostUncompressedBytes = 150_000_000;

    // The saves the writing thread remembers the cost of, which is where the report reads the background cost
    // of a save from. A run of a few thousand ticks takes tens of saves at the cadence above.
    internal const int MostSavesRemembered = 64;

    private readonly JsonLinesLog _log = new(Stream.Null, 1, LogLevel.Information);
    private readonly MetricSampler _metrics = new(8);
    private readonly PublicationHandover<long> _buffer = new(PublicationHandover<long>.MinimumBufferCount, 1);
    private readonly MemoryStream _keptSave = new();
    private readonly SaveToNowhereStream _otherSaves = new();
    private readonly CoreLoadModule _core = new();

    private TimeProvider _time = null!;
    private GameHost _host = null!;
    private HeavyTicks _heavy = null!;
    private World _world = null!;
    private SnapshotWriteThread _saves = null!;
    private SavedWorld? _readBack;
    private FramePass? _pass;
    private FrameReport _render = null!;
    private int _schedulerParticipants;
    private int _appliedRate;
    private long _scheduledTick;
    private long _firstPlayedTick;
    private bool _stopped;

    // Written by the frame thread and read by the simulation thread, which is what makes the first save of
    // the measured window the one whose bytes are kept.
    private volatile bool _measuring;
    private volatile bool _keptSaveTaken;

    private int _frames;
    private int _measuredFrames;
    private int _frameWaits;
    private int _framesWithNoPublicationTick;
    private int _heavyTicksBeforeTheWindow;
    private int _savesBeforeTheWindow;
    private int _savesRequested;
    private int _savesTaken;
    private long _firstShownTick = -1;
    private long _lastShownTick = -1;
    private long _tickAtTheStartOfTheWindow;

    /// <summary>
    /// Builds the host, the world and the session, fills the world to size and answers with the frame the
    /// pass runs. The session is playing by the time it answers, so the first measured frame draws a
    /// publication and not an empty one.
    /// </summary>
    internal Action<long> Start(TimeProvider time)
    {
        _time = time;
        _host = new GameHost(
            _log,
            new RendererSettings(framesInFlight, 2, RendererSettings.DefaultUploadBytesPerFrame),
            Width,
            Height);
        HostStart.CarryTheRectangleTexelToTheGpu(_host, Width, Height);
        _host.StartSimulation(Workers, 80, 1, jobs => PlayTheWorld(jobs, time));
        HostStart.Until(() => _host.Tick > _firstPlayedTick);

        // From here on, and not during the fill or that first played tick: holding either of those would hold
        // up the setup rather than a frame (HeavyTicks.StartHoldingTicks).
        _heavy.StartHoldingTicks();
        _host.QueueSpeed(Rate);
        HostStart.Until(() => _host.TryReadSpeed(out _appliedRate, out _scheduledTick));
        _pass = new FramePass(Frame, Evidence, () => _render.CompletedFrame, _host.CompletedFrameTime, Drain, time);

        // Every stage of the host's own frame is then recorded inside the pass's frame zone, so a captured
        // hitch says which part of the frame was slow (Economicon.Host.FrameZones).
        _host.Profiler = _pass.Zones;
        return _pass.Tick;
    }

    /// <summary>The heavy ticks the simulation thread has begun, one of which it may be inside now.</summary>
    internal int HeavyTicksStarted => _heavy.HeavyTicksStarted;

    /// <summary>The heavy ticks that have ended.</summary>
    internal int HeavyTicksFinished => _heavy.HeavyTicksFinished;

    /// <summary>The next tick the session will run, as the host reads it.</summary>
    internal long SessionTick => _host.Tick;

    /// <summary>
    /// The entities the world holds, which full-size <c>core-load</c> churns without changing. Read where
    /// the simulation is not inside a tick - after the session has been paused, or while a tick is held open
    /// - because it is the world's own count and the churn moves it inside a tick.
    /// </summary>
    internal int LiveEntityCount => _world.Entities.LiveCount;

    /// <summary>The publication tick the latest measured frame drew, or -1 before any drew one.</summary>
    internal long LastShownTick => _lastShownTick;

    /// <summary>Measured frames that waited on the GPU for their own submission instead of leaving it in flight.</summary>
    internal int FrameWaits => _frameWaits;

    /// <summary>Measured frames that found no published tick to draw.</summary>
    internal int FramesWithNoPublicationTick => _framesWithNoPublicationTick;

    /// <summary>How often either side of the publication blocked, spun or retried handing it over.</summary>
    internal long PublicationWaits => _buffer.ReaderWaits + _buffer.SimWaits;

    /// <summary>
    /// Whether the measured window still needs more frames: it is over once it has held a heavy tick and a
    /// save of its own, which is what the goal asks the window to contain
    /// (<see cref="BenchmarkScenario.MoreMeasuredTicksNeeded"/>). Reads counters and allocates nothing, as a
    /// measured frame's thread must.
    /// </summary>
    internal bool MoreFramesNeeded() => HeavyTicksInTheWindow == 0 || SavesTakenInTheWindow == 0;

    public void Dispose()
    {
        // The held tick ends first, so disposing the host does not wait one out, and the event it waits on is
        // disposed only once the simulation thread has been joined (HostLoad.Dispose does the same).
        _heavy?.ReleaseAHeldTick();
        _host?.Dispose();
        _saves?.Dispose();
        _heavy?.Dispose();
        _keptSave.Dispose();
        _otherSaves.Dispose();
        _metrics.Dispose();
        _log.Dispose();
    }

    // The session the host drives: the world, its publication and the view that draws it, built on the pool
    // the host made for the simulation. Runs on the frame thread, before the simulation thread starts.
    private SessionPort PlayTheWorld(JobScheduler jobs, TimeProvider time)
    {
        _schedulerParticipants = jobs.ThreadCount;
        _heavy = new HeavyTicks(_core.Id, CoreLoadModule.TotalId, 0, heavyEveryTicks, heavyTickLength);
        _world = ACoreLoadWorldFilledToSize(_core, _heavy, jobs, time, _log, _metrics);
        _firstPlayedTick = _world.Tick;

        // After the fill, so every pooled copy takes its buffers from the world at the size the measured
        // frames hold it at and no save has to grow one (AutosaveLoad).
        _saves = new SnapshotWriteThread(_world, PooledCopies, ChunkSizeBytes, time, MostSavesRemembered);
        var publication = new Publication<long>(_buffer, _heavy);
        _host.OpenView(
            _heavy.Id,
            _buffer,
            () => _world.Subscribe(_heavy.Id, publication),
            () => _world.Unsubscribe(_heavy.Id),
            Draw);

        // No command log: this world's modules register no command type, so a log would record nothing and
        // what a tick pays for the session is the turn alone (EngineSuite.CoreLoadInSession.cs).
        var session = OnePlayerSession.Over(_world, null);
        return new SessionPort(() => AdvanceAndSave(session), session.Submit, () => session.Tick);
    }

    /// <summary>
    /// core-load at the size the epic names, with the heavy-tick fixture beside it, filled to size. The flags
    /// are the engine suite's own: a pass measures the tick players get, which leaves out the check on which
    /// stores a system touches and the per-store hash of a tick no checkpoint falls on, and every tick here
    /// is a checkpoint. Static because the acceptance plays this same world beside a drawn scene with no host
    /// and no renderer of its own (<see cref="HeaviestSimulation"/>): one definition of the heaviest world,
    /// whichever thread turns it.
    /// </summary>
    internal static World ACoreLoadWorldFilledToSize(
        CoreLoadModule core, HeavyTicks heavy, JobScheduler jobs, TimeProvider time, JsonLinesLog log,
        MetricSampler metrics)
    {
        var world = new WorldBuilder([core, heavy])
        {
            Seed = new WorldSeed(1),
            Time = time,
            Log = log,
            Metrics = metrics,
            Profiler = new Profiler(time, capacity: 8, jobs.ThreadCount),
            Jobs = jobs,
            ChunkSize = CoreLoadModule.ScenarioChunkSize,
            MaximumLiveEntityIds = core.Entities,
            StartingEntityRows = core.EntitiesPerArchetype,
            StartingEntityCommands = core.ChurnPerTick,
            TimedTickCapacity = 1,
            CheckpointInterval = 1,
            HashTickCapacity = 1,
            ChecksStoreAccess = false,
            HashesEveryStoreEveryTick = false,
        }.Build();
        for (var fill = 0; fill < core.FillTicks; fill++)
        {
            world.Advance();
        }

        return world;
    }

    // One tick of the session, with the snapshot of the tick just played taken after it: the copy is on this
    // thread, the compressing and the writing on the saving thread's (goal.md, Heaviest tick).
    private bool AdvanceAndSave(PlaySession session)
    {
        if (!session.TryAdvance())
        {
            return false;
        }

        // The tick just played, which is the one the heavy fixture held: a save therefore lands on the tick
        // after a held one, the heaviest pair of ticks the scene has.
        if ((_world.Tick - 1) % heavyEveryTicks == 0)
        {
            TakeASave();
        }

        return true;
    }

    // The first save of the measured window keeps its bytes, for the report to read back through the reader;
    // every other save counts its bytes and keeps none, as autosave-load's measured saves do.
    private void TakeASave()
    {
        var keep = _measuring && !_keptSaveTaken;
        Volatile.Write(ref _savesRequested, _savesRequested + 1);
        if (!_saves.Writer.TrySave(keep ? _keptSave : _otherSaves))
        {
            return;
        }

        // The count last, as every cross-thread count of a save is: the frame thread reads it to tell what
        // the measured window held.
        Volatile.Write(ref _savesTaken, _savesTaken + 1);
        if (keep)
        {
            _keptSaveTaken = true;
        }
    }

    // What one frame of the scene does: pump, draw what the session published, and observe the frame once the
    // measured window has started. Nothing here allocates.
    private void Frame()
    {
        if (++_frames == Warmup + 1)
        {
            OpenTheMeasuredWindow();
        }

        _render = _host.NextFrame(default);
        if (_frames <= Warmup)
        {
            return;
        }

        _measuredFrames++;
        if (_render.CompletedFrame == _render.SubmittedFrame)
        {
            // The queue was drained when the frame ended, so this frame waited on the GPU for its own
            // submission instead of leaving it in flight (HostLoad's pressed frames check the same thing).
            _frameWaits++;
        }

        ObserveTheTickThisFrameShowed();
    }

    // Read on the frame thread as the first measured frame begins, before it draws: what the window reports
    // of the simulation is what happened inside it, not what the warm-up and the fill did.
    private void OpenTheMeasuredWindow()
    {
        _heavyTicksBeforeTheWindow = _heavy.HeavyTicksFinished;
        _savesBeforeTheWindow = Volatile.Read(ref _savesTaken);
        _tickAtTheStartOfTheWindow = _host.Tick;
        _measuring = true;
    }

    private void ObserveTheTickThisFrameShowed()
    {
        if (_host.Report.PublicationTick is not { } shown)
        {
            _framesWithNoPublicationTick++;
            return;
        }

        if (_firstShownTick < 0)
        {
            _firstShownTick = shown;
        }

        _lastShownTick = shown;
    }

    // Read straight after the frame the pass has just drawn, while the host's and the renderer's reports still
    // hold it: the pass keeps this until the GPU reports the frame finished (FrameEvidence).
    private FrameEvidence Evidence() => new(
        _render.SubmittedFrame,
        _host.Report.PublicationTick,
        _render.CpuTimeToSubmit,
        CpuFrameTime: default,
        _render.DrawCalls,
        _render.SpritesDrawn,
        _render.MeshInstancesDrawn);

    // The pass ends with frames still in flight; draining them lets the last of them be measured too.
    private void Drain() => _host.WaitForFrame();

    // What a measured frame draws: a rectangle whose colour comes from the published total, so a tick that
    // changed the world changes the picture (HeavyTicksTests proves the publication carries each tick's own).
    private void Draw(ViewFrame frame, ViewLease<long> lease)
    {
        frame.Renderer.UseCamera(RenderPass.Overlays, OrthographicCamera.OverPixels(Width, Height));
        var total = lease.Rows[0];
        frame.Renderer.DrawRectangle(
            RenderPass.Overlays,
            Vector2.Zero,
            new Vector2(Width, Height),
            new Rgba((byte)total, (byte)(total >> 8), (byte)(total >> 16), 255));
    }
}
