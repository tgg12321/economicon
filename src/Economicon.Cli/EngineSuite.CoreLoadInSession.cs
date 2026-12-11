// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using Economicon.Core;
using Economicon.Core.Jobs;
using Economicon.Net;
using Economicon.Persistence;
using Economicon.Session;
using Economicon.Sim;
using Microsoft.Extensions.Logging;

namespace Economicon.Cli;

/// <summary>
/// The suite's session scenario, <c>engine:core-load-in-session</c>: the <c>core-load</c> world played the
/// way a multiplayer game plays it - one player slot over a loopback transport at a turn delay of one tick,
/// with the command log recording - rather than stepped with <c>World.Advance</c>
/// (work/m2-play-sessions/goal.md, *Performance*). What it promises is the difference between the two
/// medians of one run: the session path may add 50 µs to a tick of that world. In a file of its own, as
/// core-load and command-load are.
/// </summary>
/// <remarks>
/// The world's modules register no command type, so no command is submitted and the log records none: what
/// a tick pays here is the turn - gathering it, putting it on the transport, polling it back and reading it -
/// and the log's look at the tick's commands. A tick of a session carrying commands from every slot is the
/// multi-slot scenario's own measurement.
/// </remarks>
public sealed partial class EngineSuite
{
    /// <summary>The name of the scenario, whose pair with <c>core-load</c> its allowance is read against.</summary>
    public const string CoreLoadInSessionName = $"{Name}:core-load-in-session";

    // The report's names for what the pass really played, each a field of its own: a tick that ran without a
    // turn, or a log that recorded something this world has no command type for, shows here.
    private const string TurnsGatheredCountName = "turnsGathered";
    private const string CommandsRecordedCountName = "commandsRecorded";

    // The peers, the slots and the turn delay of a one-player run: one peer, which gathers its own turns,
    // one player slot, and a command applying on the next tick (goal.md, *Decisions already made*).
    private const int OnePlayerPeerCount = 1;
    private const int OnePlayerSlotCount = 1;
    private const int OnePlayerTurnDelay = 1;

    // What the session path may add to core-load's median, from goal.md's *Performance* table: 50 µs, in the
    // same run. A time and not a share of that median, because the number is a promise about the frame and
    // not about core-load. Provisional, set by the owner's epic; it may be tightened and never loosened
    // (goal.md, *Performance*).
    private static readonly TimeSpan TheSessionMayAdd = TimeSpan.FromMicroseconds(50);

    private static readonly AddedCostLimit AtMost50MicrosecondsOverCoreLoad =
        new(CoreLoadName, TheSessionMayAdd);

    // The scenario's own three times: core-load's budget plus the 50 µs above, since the goal gives it no
    // budget of its own beyond what it may add. The median and the 99th percentile are then what
    // core-load's tick may cost played rather than stepped, and the slowest tick two frames and the 50 µs -
    // the most any frame may cost during play, plus what the session adds (docs/design, section 9). A budget
    // may be tightened and never loosened. Its size and budget are here rather than beside the other
    // scenarios' (EngineSuite.Budgets.cs) because that file is at the length the guard scan allows; the
    // eight-world variants' ticks are in their own file for the same reason. Its warm-up and measured ticks
    // are core-load's, because what it promises is the difference between the two medians of one pass: a
    // pair measured over different ticks would differ by the ticks as well as by the session. Read where it
    // is used rather than held in a static field, since a field of this file cannot be built from one of
    // another file of the same class: which of the two the runtime fills first is not said.
    private static TickBudget CoreLoadInSessionBudget => new(
        Median: CoreLoadBudget.Median + TheSessionMayAdd,
        Percentile99: CoreLoadBudget.Percentile99 + TheSessionMayAdd,
        Maximum: CoreLoadBudget.Maximum + TheSessionMayAdd);

    private MetricSampler? _coreLoadInSessionMetrics;
    private JsonLinesLog? _coreLoadInSessionLog;
    private CommandLogWriter? _coreLoadInSessionCommandLog;
    private PlaySession? _coreLoadInSession;
    private World? _coreLoadInSessionWorld;
    private WorkerBytes? _coreLoadInSessionWorkers;

    // The world's tick when the session took it over: the fill ticks before it are the world's setup, and
    // they were stepped and not played, so the turns of a pass are counted from here.
    private long _coreLoadInSessionFirstPlayedTick;

    /// <summary>
    /// The player slots the session of the latest pass holds; none until it has started. One: a single-player
    /// run is a one-player session (principle 6).
    /// </summary>
    public int CoreLoadInSessionSlotCount => _coreLoadInSession?.SlotCount ?? 0;

    /// <summary>
    /// How many ticks ahead a command of the session of the latest pass would target - k of design
    /// section 8 - and none until it has started. One: over loopback a command applies on the next tick.
    /// </summary>
    public int CoreLoadInSessionTurnDelay => _coreLoadInSession?.TurnDelay ?? 0;

    /// <summary>
    /// The turns the session of the latest pass gathered, the warm-up ticks' among them; none until it has
    /// run. Every tick of the pass is gated by its turn, so a tick that ran without one shows here.
    /// </summary>
    public long CoreLoadInSessionTurnsGathered =>
        _coreLoadInSession is { LastGatheredTurnTick: >= 0 } session
            ? session.LastGatheredTurnTick - _coreLoadInSessionFirstPlayedTick + 1
            : 0;

    /// <summary>
    /// The commands the command log of the latest pass holds; none until it has run, and none after it
    /// either: this world's modules register no command type, so its turns are empty and a tick with no
    /// commands writes nothing.
    /// </summary>
    public long CoreLoadInSessionCommandsRecorded => _coreLoadInSessionCommandLog?.RecordedCommandCount ?? 0;

    /// <summary>
    /// Whether the session of the latest pass records its commands in a command log; false until it has
    /// started. True: the goal measures the tick of a run that is recording (goal.md, *Performance*), and a
    /// log of no commands is not the same thing as no log at all.
    /// </summary>
    public bool CoreLoadInSessionRecordsCommands => _coreLoadInSession?.RecordsCommands ?? false;

    // The scenario as the suite hands it over, as core-load's is. Beside that scenario's own fields it
    // carries what the session played and the 50 µs its median may add to core-load's.
    private BenchmarkScenario CoreLoadInSessionScenario() =>
        new(CoreLoadInSessionName, CoreLoadWarmUpTicks, CoreLoadMeasuredTicks, CoreLoadInSessionBudget,
            StartCoreLoadInSession)
        {
            ParallelWork = CoreLoadWork,
            Systems = () => SystemTimesOf(_coreLoadInSessionWorld),

            // The tick hands its chunks to the suite's pool, as core-load's does, and the verb holds those
            // threads' bytes to the zero-byte rule with the tick thread's own.
            AllocatedOnOtherThreads = () => _coreLoadInSessionWorkers?.Read() ?? 0,
            StateHashes = () => StateHashesOf(_coreLoadInSessionWorld),
            Counts = CoreLoadInSessionCounts,
            AddedCostLimit = AtMost50MicrosecondsOverCoreLoad,
        };

    // Out of the scenario above so its list of fields stays short, as core-load's counts are.
    private Dictionary<string, long> CoreLoadInSessionCounts() =>
        new(StringComparer.Ordinal)
        {
            [TurnsGatheredCountName] = CoreLoadInSessionTurnsGathered,
            [CommandsRecordedCountName] = CoreLoadInSessionCommandsRecorded,
        };

    // A pass of its own for every start, as core-load's is: the world a pass churns, the network its peer
    // talks through, its session and its command log are all made in its own start, so the first measured
    // tick costs what the last one does.
    private Action<long> StartCoreLoadInSession(TimeProvider time)
    {
        var module = new CoreLoadModule();
        var metrics = new MetricSampler(RingCapacity);
        var log = new JsonLinesLog(Stream.Null, WorldId, LogLevel.Information);
        var world = ACoreLoadWorldFilledToSize(time, module, metrics, log);

        // The log's records go to Stream.Null, as every world scenario's lines do: a tick pays for writing
        // its records and for the writer's flushes, and not for a disk. The world carries no command type,
        // so the header names none and every tick records nothing.
        var commandLog = new CommandLogWriter(
            Stream.Null,
            [],
            PlaySessionBuilder.DefaultCommandPayloadByteLimit,
            CommandLogWriter.DefaultBufferByteCapacity);

        // The network, the slots, the delay and the limits a one-player run uses, every one of them a number
        // the host passes in (goal.md, *Decisions already made*).
        var network = new LoopbackNetwork(
            OnePlayerPeerCount,
            LoopbackNetwork.DefaultMessageByteLimit,
            LoopbackNetwork.DefaultInboxByteCapacity);
        var session = new PlaySessionBuilder(world, network.PeerAt(0))
        {
            SlotCount = OnePlayerSlotCount,
            TurnDelay = OnePlayerTurnDelay,
            CommandTypes = [],
            CommandLog = commandLog,
        }.Build();

        // A pass of its own for every start, as core-load has: the sampler holds its meters and the log its
        // thread until they are disposed, so the pass before this one goes now and the last one on dispose.
        // The command log holds the bytes of the pass before it until it is disposed too.
        _coreLoadInSessionMetrics?.Dispose();
        _coreLoadInSessionLog?.Dispose();
        _coreLoadInSessionCommandLog?.Dispose();
        _coreLoadInSessionMetrics = metrics;
        _coreLoadInSessionLog = log;
        _coreLoadInSessionCommandLog = commandLog;
        _coreLoadInSession = session;
        _coreLoadInSessionWorld = world;
        _coreLoadInSessionFirstPlayedTick = world.Tick;

        // One reading of the pool for every pass, made after the fill ticks, so the threads it meets are the
        // threads that will run the measured ticks.
        _coreLoadInSessionWorkers = new WorkerBytes(_coreLoadJobs, CoreLoadThreads);

        return _ => PlayOneTick(session);
    }

    // One tick of the scenario: the session gathers the tick's turn, puts it on the transport, polls it back
    // and runs the tick with it. A peer that gathers its own turns never waits for one, so a tick that did
    // not run is the engine and not a late peer.
    private static void PlayOneTick(PlaySession session)
    {
        if (!session.TryAdvance())
        {
            throw new InvalidOperationException(string.Create(
                CultureInfo.InvariantCulture,
                $"The session waited on the turn for tick {session.Tick}, which its own peer gathers."));
        }
    }

    // The last pass's session holds a log and a command log whose writers end with the suite.
    private void DisposeCoreLoadInSession()
    {
        _coreLoadInSessionMetrics?.Dispose();
        _coreLoadInSessionLog?.Dispose();
        _coreLoadInSessionCommandLog?.Dispose();
    }
}
