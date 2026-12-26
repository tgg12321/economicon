// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Core.Jobs;
using Economicon.Host;
using Economicon.Persistence;
using Economicon.Sim;
using SampleBasePack;
using SampleScene.Presentation;

namespace SampleScene.Run;

/// <summary>
/// What a scrubbing run of the sample has instead of a world of its own: a recording it made of itself in
/// the run folder the line named, and the playback of that recording its host's simulation is. The whole of
/// what a game's own program writes to scrub a recording - record it, open it, take it to a tick, and say
/// where it stands - is here (work/m5-replay-scrubber/plan.json, T7).
/// </summary>
/// <remarks>
/// The engine's playback owns the thread that re-simulates and publishes where it stands without a lock
/// (<see cref="ReplayScrub"/>), so nothing here waits for a tick: the panel asks for a tick between two
/// frames and reads <see cref="Report"/> on each of them.
/// <para>
/// A run folder's own two names are written here rather than taken from the engine, because the folder a
/// game writes its recordings into is the game's own business; they are the names <c>econ run</c> writes, so
/// the folder of any run of the sample's own content is one this panel opens.
/// </para>
/// </remarks>
internal sealed class TheRecordingTheSampleScrubs : IDisposable
{
    /// <summary>The recording itself, under the name a run folder holds it by.</summary>
    internal const string RecordingFile = "replay.erpl";

    /// <summary>And the commands its ticks applied, written beside it as a run folder holds them.</summary>
    internal const string CommandLogFile = "commands.ecmd";

    /// <summary>
    /// How many ticks of itself a scrubbing run records: enough that a jump forward and a jump back are
    /// each over several ticks, and few enough that recording them is part of starting up.
    /// </summary>
    internal const int TicksRecorded = 32;

    /// <summary>
    /// The tick the recorded run recolours its scene on, which is what makes the halves of the recording
    /// different worlds: a jump across it lands on another state, so a jump that went nowhere cannot read
    /// as one that landed.
    /// </summary>
    internal const long TheRecolourTick = TicksRecorded / 2;

    /// <summary>The slot the recorded run's own orders come from, which is the one player of a sample run.</summary>
    private const int ThePlayersSlot = 0;

    // How many samples of a metric each world of this run keeps, which nothing here reads: the samplers
    // exist because a world registers its metric series into the one it is given.
    private const int SamplesKept = 8;

    // The ticks of its own systems' times a world keeps, as every world of the sample keeps.
    private const int TheProfilersTicks = 8;

    // The threads the recording pass splits a tick across: one, as the sample's own run uses, and its own
    // pool because the recording is made before the host has started the one its frames share.
    private const int RecordingWorkers = 1;

    private readonly string _folder;
    private readonly JsonLinesLog _log;
    private readonly ReplayScrub _scrub;

    // A world registers its metric series into the sampler it is given and a sampler takes the series of one
    // world only, so every playback gets one of its own (questions.md, A2). They are made on the scrub's own
    // thread and let go here, once it has been joined.
    private readonly List<MetricSampler> _samplers = [];

    private SceneContent? _content;
    private JobScheduler? _jobs;
    private Action<World>? _subscribe;
    private Replay? _recorded;
    private string _recordingOpen = string.Empty;
    private string? _refusal;

    /// <summary>
    /// A scrubbing run's playback, with nothing recorded or open yet and its folder made, so that a path
    /// the program cannot write is refused before the run opens a device. The playback's own thread waits
    /// here until <see cref="PlayItOn"/> opens a recording on it.
    /// </summary>
    /// <param name="runFolder">The folder the line named, which the recording is written into.</param>
    /// <param name="log">Where the worlds of its playbacks write their lines.</param>
    /// <exception cref="InvalidOperationException">That folder cannot be made, naming the path.</exception>
    internal TheRecordingTheSampleScrubs(string runFolder, JsonLinesLog log)
    {
        _folder = runFolder;
        _log = log;
        Made(runFolder);
        _scrub = new ReplayScrub(this.TheRunOf);
    }

    /// <inheritdoc cref="ReplayScrub.Tick"/>
    internal long Tick => _scrub.Tick;

    /// <inheritdoc cref="ReplayScrub.LastTick"/>
    internal long LastTick => _scrub.LastTick;

    /// <inheritdoc cref="ReplayScrub.NextTick"/>
    internal long NextTick => _scrub.NextTick;

    /// <summary>
    /// Where the playback stands, as the run reports it with no window open: the recording it opened, the
    /// tick it stands at, the tick it is going to, whether a jump is still running, why it stopped and
    /// whatever the last opening was refused with (.claude/rules/visibility.md).
    /// </summary>
    internal ScrubbedRecording Report
    {
        get
        {
            var stop = _scrub.Stop;
            return new ScrubbedRecording(
                _recordingOpen,
                _scrub.Tick,
                _scrub.LastTick,
                _scrub.GoingTo,
                _scrub.Jumping,
                stop?.Reason,
                stop?.Tick ?? ReplayScrub.BeforeTheFirstTick,
                _refusal);
        }
    }

    /// <summary>How many orders the playback has carried, which the tools follow its world by.</summary>
    internal long OrdersCarried => _scrub.OrdersCarried;

    /// <summary>
    /// Records a run of the sample's own world into the run folder - the recording and the command log of
    /// its ticks - and reads the recording back, ready for <see cref="PlayItOn"/> to open. The world is the
    /// one this program plays on <paramref name="seed"/>, built from <paramref name="content"/>, so the
    /// playback of it is a playback of the sample and not of something written for recording.
    /// </summary>
    /// <exception cref="InvalidOperationException">
    /// The recording could not be written or read back, naming the path and how the program is called, or
    /// the session the recorded run played inside waited on a turn its own peer gathers.
    /// </exception>
    internal void RecordTheRun(SceneContent content, int seed)
    {
        _content = content;
        using var jobs = new JobScheduler(RecordingWorkers);
        using var metrics = new MetricSampler(SamplesKept);
        var builder = SampleSceneRun.TheWorldOfTheScene(content, seed, _log, metrics, jobs, TheProfilerOf());
        var world = builder.Build();
        var recording = Path.Combine(_folder, RecordingFile);
        try
        {
            using (var commands = File.Create(Path.Combine(_folder, CommandLogFile)))
            using (var file = File.Create(recording))
            {
                Record(world, builder, file, commands, content);
            }

            using var written = File.OpenRead(recording);
            _recorded = Replay.ReadFrom(written, new ReplayReadLimits());
        }
        catch (Exception refused) when (IsAboutThePath(refused))
        {
            throw Refused(recording, refused);
        }
    }

    /// <summary>
    /// Opens the recording on the playback and answers the port a host plays it through: every delegate of
    /// it is a member of the playback, so a host whose simulation is this plays, holds and steps the
    /// recording with the time controls it already has and refuses every command submitted to it.
    /// <paramref name="jobs"/> is the pool its worlds split a tick across and
    /// <paramref name="subscribe"/> is called with every world a playback builds, a jump backward building
    /// another, so whatever draws that world follows the playback wherever it goes.
    /// </summary>
    /// <exception cref="InvalidOperationException">Nothing was recorded yet.</exception>
    internal SessionPort PlayItOn(JobScheduler jobs, Action<World> subscribe)
    {
        if (_recorded is not { } recorded)
        {
            throw new InvalidOperationException("The run has recorded nothing to play back yet.");
        }

        _jobs = jobs;
        _subscribe = subscribe;

        // Waited out here, on the thread that starts the simulation and before the thread that advances it
        // exists: the world the host's first tick plays and the view draws has to be built before either
        // reaches it. Nothing waits for a jump after this.
        _scrub.Open(recorded);
        _scrub.WaitUntilItStands();
        _recordingOpen = _folder;
        return new SessionPort(
            _scrub.TryPlayTheNextTick,
            (_, type, _) => _scrub.RefuseACommand(type),
            () => _scrub.NextTick,
            _scrub.StateHashNow,
            takeEvents: null,
            _scrub.WriteTheState);
    }

    /// <summary>
    /// What the scrubber panel's own field names: a run folder, which is untrusted text, whose recording is
    /// read and opened on the playback. A folder holding none, or one this program cannot read, is answered
    /// with the path it looked for, as many of its characters as <paramref name="answer"/> holds, and leaves
    /// the recording that was open open. A recording that opened answers nothing, which is 0 characters.
    /// </summary>
    internal int OpenTheRecordingNamed(ReadOnlySpan<char> named, Span<char> answer)
    {
        var folder = new string(named).Trim();
        var recording = folder.Length == 0 ? folder : Path.Combine(folder, RecordingFile);
        try
        {
            using var file = File.OpenRead(recording);
            _scrub.Open(Replay.ReadFrom(file, new ReplayReadLimits()));
        }
        catch (Exception refused) when (IsAboutThePath(refused))
        {
            return this.Refusing($"No recording could be read from '{recording}': {refused.Message}", answer);
        }

        _refusal = null;
        _recordingOpen = folder;
        return 0;
    }

    /// <inheritdoc cref="ReplayScrub.JumpTo"/>
    internal void JumpTo(long tick) => _scrub.JumpTo(tick);

    /// <inheritdoc cref="ReplayScrub.WaitUntilItStands"/>
    internal void WaitUntilItStands() => _scrub.WaitUntilItStands();

    /// <inheritdoc cref="ReplayScrub.StateHashNow"/>
    internal ulong StateHashNow() => _scrub.StateHashNow();

    public void Dispose()
    {
        _scrub.Dispose();
        foreach (var sampler in _samplers)
        {
            sampler.Dispose();
        }
    }

    // The folder the recording goes in, made where it is not there yet. A path the program cannot make is
    // refused here, before the run opens a device, because it came off the command line.
    private static void Made(string folder)
    {
        try
        {
            _ = Directory.CreateDirectory(folder);
        }
        catch (Exception refused) when (IsAboutThePath(refused))
        {
            throw Refused(folder, refused);
        }
    }

    // What the file system says about a path the line or the panel named, as against a fault of the engine's:
    // a folder that is a file, a name the platform refuses, a file another program holds, a denied write, and
    // a file that is not a recording at all.
    private static bool IsAboutThePath(Exception refused) =>
        refused is IOException or UnauthorizedAccessException or NotSupportedException
            or ArgumentException or ByteFormatException;

    // A path refusal as the program prints it: what was wrong with it, and how the program is called, which
    // is what whoever typed the path has to go on.
    private static InvalidOperationException Refused(string path, Exception refused) =>
        new($"The sample cannot keep its recording in '{path}': {refused.Message} {SampleSceneArguments.Usage}");

    // The recorded run itself: the sample's own session over the world, every command of every turn into the
    // replay's own command log, and the hash of each tick recorded as a checkpoint, which is what a jump's
    // landing is checked against. The world hashes every tick (WorldBuilder.CheckpointInterval), so every
    // tick of the recording is a checkpoint and the panel's hash is checkable wherever a jump lands.
    private static void Record(
        World world, WorldBuilder builder, Stream file, Stream commands, SceneContent content)
    {
        var inputs = ReplayWorldInputs.Of(builder);
        using var replay = new ReplayWriter(
            file,
            inputs,
            TheModulesOfTheRecording(),
            SampleSceneRun.TheCommandTypesOfItsWorld,
            commands,
            content: content.Fingerprint);
        var session = SampleSceneRun.TheSessionOver(
            world, replay.CommandLog, inputs.CommandPayloadByteLimit);
        for (var tick = 0; tick < TicksRecorded; tick++)
        {
            if (tick == TheRecolourTick)
            {
                _ = session.Submit(ThePlayersSlot, SampleSceneModule.Recolour, TheRecolour());
            }

            if (!session.TryAdvance())
            {
                throw new InvalidOperationException(
                    FormattableString.Invariant(
                        $"The recorded run waited on the turn for tick {session.Tick}, which its own peer gathers."));
            }

            replay.Checkpoint(tick, world.FinalStateHash());
        }

        replay.Flush();
    }

    // The modules the recording names, which a playback builds its world from: this program's own, at the
    // versions this build of them is.
    private static ReplayModule[] TheModulesOfTheRecording() =>
        [.. SampleSceneRun.TheModulesOfItsWorld().Select(module => new ReplayModule(module.Id, module.Version))];

    private static Profiler TheProfilerOf() => new(TimeProvider.System, TheProfilersTicks);

    // The payload of the recorded run's one command, written as the key bound to it writes it
    // (SceneView.MapTheRecolour): the recording carries the command a player's own press would have.
    private static ReadOnlySpan<byte> TheRecolour()
    {
        var payload = new ByteWriter(SceneRecolour.ByteCount);
        SceneRecolour.Write(payload, new SceneRecolour(SceneView.RecolourStep));
        return payload.Written;
    }

    // One refusal written where the panel asked for it, cut to the room it gave, and kept for the run's own
    // report so an agent reads it with no window open.
    private int Refusing(string why, Span<char> answer)
    {
        _refusal = why;
        var written = why.AsSpan()[..Math.Min(why.Length, answer.Length)];
        written.CopyTo(answer);
        return written.Length;
    }

    // Every world a playback of the recording is played in, built on the scrub's own thread: the sample's
    // own modules under the ids the recording names, the content the run loaded, and a metric sampler of its
    // own. Whatever draws the world is subscribed here, where the world is nothing else's yet, because a
    // jump backward builds another one and a view bound to the world before it would show a world nobody is
    // playing (goal.md, Risks and unknowns).
    private ReplayedRun TheRunOf(Replay recording)
    {
        var metrics = new MetricSampler(SamplesKept);
        _samplers.Add(metrics);
        var run = ReplayedRun.Of(
            recording,
            SampleSceneRun.TheModuleNamed,
            new ReplayWorldHost
            {
                Time = TimeProvider.System,
                Log = _log,
                Metrics = metrics,
                Profiler = TheProfilerOf(),
                Jobs = _jobs!,
                Defs = _content!.Defs,
                Rules = _content.Rules,
                Content = _content.Fingerprint,
            });
        _subscribe!(run.World);
        return run;
    }
}
