// SPDX-License-Identifier: AGPL-3.0-only

using System.Buffers;
using System.Text;
using System.Text.Json;
using Economicon.Core;
using Economicon.Core.Jobs;
using Economicon.Session;
using Economicon.Sim;
using Microsoft.Extensions.Logging;

namespace Economicon.Cli;

/// <summary>
/// The heaviest world the engine runs, played beside a drawn scene that draws none of it: full-size
/// <c>core-load</c> on eight simulation workers, with one tick in a hundred held open for at least 50 ms and
/// a snapshot of that world taken every hundred ticks, compressed and written on a thread of its own. The
/// acceptance measures every drawn scene while this runs in the same process
/// (work/m4-frame-bench/goal.md, "One documented presentation acceptance run covers the drawn workloads").
/// </summary>
/// <remarks>
/// No host and no renderer: the scene measured beside this owns the process's one window and graphics device,
/// and SDL allows one of those at a time. What a frame of the heaviest world draws, and that it draws the
/// session's own publications without waiting, is <see cref="HeaviestWorldLoad"/>'s to prove; the world, its
/// heavy ticks and its saves are that scene's own, built through the same call
/// (<see cref="HeaviestWorldLoad.ACoreLoadWorldFilledToSize"/>). Nothing here publishes: a sidecar nothing
/// draws has no reader, and a publication with no reader would measure a hand-over no frame made.
/// </remarks>
internal sealed class HeaviestSimulation : IDisposable
{
    private readonly JsonLinesLog _log = new(Stream.Null, world: 0, LogLevel.Information);
    private readonly MetricSampler _metrics = new(8);
    private readonly CoreLoadModule _core = new();
    private readonly SaveToNowhereStream _saveTo = new();
    private readonly TimeProvider _time;
    private readonly JobScheduler _jobs;
    private readonly HeavyTicks _heavy;
    private readonly World _world;
    private readonly SnapshotWriteThread _saves;
    private readonly PlaySession _session;
    private readonly Thread _thread;

    private readonly ManualResetEventSlim _wake = new(false);

    private volatile bool _stopped;
    private long _ticksPlayed;
    private int _savesRequested;
    private int _savesTaken;

    /// <summary>
    /// Builds the world, fills it to size and starts turning it. The fill is on the calling thread and the
    /// ticks are on one of its own, so a scene made after this is measured against a world already at size.
    /// </summary>
    internal HeaviestSimulation(TimeProvider time)
    {
        _time = time;
        _jobs = new JobScheduler(HeaviestWorldLoad.Workers);
        try
        {
            _heavy = new HeavyTicks(
                _core.Id,
                CoreLoadModule.TotalId,
                0,
                HeaviestWorldLoad.HeavyEveryTicks,
                HeaviestWorldLoad.HeavyTickLength);
            _world = HeaviestWorldLoad.ACoreLoadWorldFilledToSize(_core, _heavy, _jobs, time, _log, _metrics);

            // After the fill, so every pooled copy takes its buffers from the world at the size it is turned
            // at and no save has to grow one (HeaviestWorldLoad.PlayTheWorld).
            _saves = new SnapshotWriteThread(
                _world,
                HeaviestWorldLoad.PooledCopies,
                HeaviestWorldLoad.ChunkSizeBytes,
                time,
                HeaviestWorldLoad.MostSavesRemembered);
            _session = OnePlayerSession.Over(_world, null);

            // From here on, and not during the fill: holding a tick of the fill would hold up the setup
            // rather than the simulation a scene is measured beside (HeavyTicks.StartHoldingTicks).
            _heavy.StartHoldingTicks();
            _thread = new Thread(Play) { IsBackground = true, Name = "heaviest-simulation" };
            _thread.Start();
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    /// <summary>The ticks the simulation has played since it started, read from any thread.</summary>
    internal long TicksPlayed => Interlocked.Read(ref _ticksPlayed);

    /// <summary>The heavy ticks it has begun, one of which it may be inside now.</summary>
    internal int HeavyTicksStarted => _heavy.HeavyTicksStarted;

    /// <summary>The snapshots it asked for, and the ones the writing thread accepted.</summary>
    internal int SavesRequested => Volatile.Read(ref _savesRequested);

    internal int SavesTaken => Volatile.Read(ref _savesTaken);

    /// <summary>
    /// What the simulation beside a measured scene was and what it did, as one JSON object the scene's own
    /// report carries: the acceptance states which world the frames were drawn beside and that it really
    /// turned, not only that one was there (goal.md, *Visibility*). Read after the pass, so nothing it does
    /// is measured.
    /// </summary>
    internal string Json()
    {
        var bytes = new ArrayBufferWriter<byte>();
        using (var json = new Utf8JsonWriter(bytes))
        {
            json.WriteStartObject();
            json.WriteString("world", EngineSuite.CoreLoadName);
            json.WriteNumber("workers", HeaviestWorldLoad.Workers);
            json.WriteNumber("schedulerParticipants", _jobs.ThreadCount);
            json.WriteNumber("requestedRate", HeaviestWorldLoad.Rate);
            json.WriteNumber("ticksPlayed", this.TicksPlayed);
            json.WriteNumber("entitiesAlive", _world.Entities.LiveCount);
            json.WriteNumber("heavyEveryTicks", HeaviestWorldLoad.HeavyEveryTicks);
            json.WriteNumber("heavyTickMilliseconds", HeaviestWorldLoad.HeavyTickLength.TotalMilliseconds);
            json.WriteNumber("heavyTicksStarted", this.HeavyTicksStarted);
            json.WriteNumber("heavyTicksFinished", _heavy.HeavyTicksFinished);
            json.WriteNumber("savesRequested", this.SavesRequested);
            json.WriteNumber("savesTaken", this.SavesTaken);
            json.WriteEndObject();
        }

        return Encoding.UTF8.GetString(bytes.WrittenSpan);
    }

    /// <summary>
    /// What is wrong with the simulation a scene was measured beside, one line each: a world that never
    /// moved on, a heavy tick that never came, a save that was refused. Every one of them fails the scene
    /// that was measured beside it, because what the scene then measured is not the acceptance's load.
    /// </summary>
    internal IReadOnlyList<string> Faults()
    {
        var faults = new List<string>();
        if (this.TicksPlayed == 0)
        {
            faults.Add("the heaviest world beside the scene played no tick at all.");
            return faults;
        }

        if (this.HeavyTicksStarted == 0)
        {
            faults.Add(FormattableString.Invariant(
                $"the heaviest world beside the scene played {this.TicksPlayed} ticks and held none of them open, where it holds one in {HeaviestWorldLoad.HeavyEveryTicks}."));
        }

        if (this.SavesTaken != this.SavesRequested)
        {
            faults.Add(FormattableString.Invariant(
                $"the heaviest world beside the scene asked for {this.SavesRequested} snapshots and the writing thread took {this.SavesTaken}."));
        }

        if (this.SavesTaken == 0)
        {
            faults.Add(FormattableString.Invariant(
                $"the heaviest world beside the scene played {this.TicksPlayed} ticks and saved none of them, where it saves one in {HeaviestWorldLoad.HeavyEveryTicks}."));
        }

        return faults;
    }

    public void Dispose()
    {
        // The held tick ends first, so joining the thread does not wait one out, and the event it waits on
        // is disposed only once that thread is gone (HeaviestWorldLoad.Dispose does the same).
        _stopped = true;
        _wake.Set();
        _heavy?.ReleaseAHeldTick();
        _thread?.Join();
        _saves?.Dispose();
        _heavy?.Dispose();
        _jobs.Dispose();
        _wake.Dispose();
        _saveTo.Dispose();
        _metrics.Dispose();
        _log.Dispose();
    }

    // The tick loop: the session's own ticks at the rate the host runs this world at, waited out on the
    // event a stop sets rather than slept through, as the host's own driver waits
    // (Economicon.Host.SimulationDriver.Run). A tick held open for 50 ms outruns the rate by itself, so the
    // next interval is taken from the clock at the end of such a tick instead of from a schedule the loop
    // can never catch up with.
    private void Play()
    {
        var interval = TimeSpan.FromMilliseconds(1000 / HeaviestWorldLoad.Rate);
        var start = _time.GetTimestamp();
        while (!_stopped)
        {
            var now = _time.GetTimestamp();
            var remaining = interval - _time.GetElapsedTime(start, now);
            if (remaining > TimeSpan.Zero)
            {
                _wake.Wait(remaining);
                continue;
            }

            if (!_session.TryAdvance())
            {
                _wake.Wait(interval);
                continue;
            }

            var finished = _time.GetTimestamp();
            start = _time.GetElapsedTime(now, finished) >= interval ? finished : now;
            Interlocked.Increment(ref _ticksPlayed);

            // The tick just played, which is the one the heavy fixture held: a save therefore lands on the
            // tick after a held one, the heaviest pair of ticks the world has (HeaviestWorldLoad).
            if ((_world.Tick - 1) % HeaviestWorldLoad.HeavyEveryTicks == 0)
            {
                TakeASave();
            }
        }
    }

    // Every save is written and none is kept: what a snapshot of this world holds is the heaviest-world
    // scene's to read back, and this one is here to cost the machine what a save costs it.
    private void TakeASave()
    {
        Volatile.Write(ref _savesRequested, _savesRequested + 1);
        if (_saves.Writer.TrySave(_saveTo))
        {
            Volatile.Write(ref _savesTaken, _savesTaken + 1);
        }
    }
}
