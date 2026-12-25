// SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using System.Text.Json;
using Economicon.Core;
using Economicon.Render;
using Economicon.Testing;
using Economicon.Sim;
using Microsoft.Extensions.Logging;
using NUnit.Framework;

namespace Economicon.Host.Tests;

/// <summary>
/// A state query answered by the host's own simulation owner: queued on the frame thread, answered between
/// two ticks where anything may read a store, and read back once like a queued step.
/// </summary>
public partial class GameHostTests
{
    // The ID table of whatever stores and defs a world holds: the one query every world answers, so a test
    // of the asking needs no store of its own.
    private static StateQuery TheIdTable()
    {
        Assert.That(StateQuery.ReasonItIsNotAQuery("ids", out var query), Is.Null);
        return query;
    }

    // What one answer of this test's query may cost the simulation thread to write. Measured at 451 bytes an
    // answer in Debug (progress.md, T3); the allowance is the next whole kibibyte above it, so an answer that
    // regrew the host's buffer - tens of kibibytes - fails here rather than passing as normal.
    private const int AnswerBytesAllowed = 1_024;

    // A page of the probe world's ID table, which holds one store and no defs, so every answer of it is a
    // few hundred bytes whatever the limit asked for.
    private static StatePage ThePage(int limit) => StatePage.Of(StateLimits.Of(4, 64), from: 0, limit);

    // Queue one query and read its answer with no lambda of its own, so an allocation measurement counts the
    // asking and not a closure the measured code made. Frames are drawn while it waits, as a game's would be.
    private static void AskAndRead(GameHost host, StateQuery query, StatePage page)
    {
        host.QueueStateQuery(query, page);
        for (var frame = 0; frame < 1_000; frame++)
        {
            if (host.TryReadStateQuery(out _, out _))
            {
                return;
            }

            host.NextFrame(default);
        }

        throw new TimeoutException("The simulation answered no query in a thousand frames.");
    }

    // The answer as text, waited for the way every other answer the simulation publishes is waited for.
    private static string StateAnswer(GameHost host, out long tick)
    {
        long at = -1;
        string? read = null;
        Assert.That(SpinWait.SpinUntil(() =>
        {
            if (!host.TryReadStateQuery(out var boundary, out var answer))
            {
                return false;
            }

            at = boundary;
            read = Encoding.UTF8.GetString(answer);
            return true;
        }, 2000), Is.True);
        tick = at;
        return read!;
    }

    // How a game's composition code hands the host a reader of its world's state: the engine's own writer,
    // called on whichever thread the host answers queries on. That thread and the reads are recorded, so a
    // test can show where the stores were read.
    private sealed class StateReads(Func<World> world, Probe ticking)
    {
        internal int Thread;
        internal int Reads;
        internal bool DuringATick;

        // What writing the answers cost the simulation thread, counted there: an answer whose buffer grew
        // would cost it the whole new buffer, so this stays flat while the host holds one sized at start.
        internal long BytesAnswering;

        internal void Write(StateQuery query, StatePage page, Stream output)
        {
            Thread = Environment.CurrentManagedThreadId;
            DuringATick |= ticking.InTick;
            Reads++;
            var before = GC.GetAllocatedBytesForCurrentThread();
            WorldStateJson.Write(world(), query, page, output);
            BytesAnswering += GC.GetAllocatedBytesForCurrentThread() - before;
        }
    }

    [Test]
    public void StateQueryAnswersTheBoundaryItWasAskedAtWithoutAdvancing()
    {
        using var log = new JsonLinesLog(Stream.Null, 0, LogLevel.Information);
        using var metrics = new MetricSampler(8);
        using var entered = new ManualResetEventSlim();
        using var release = new ManualResetEventSlim(true);
        using var host = new GameHost(log, new RendererSettings(2, 1, RendererSettings.DefaultUploadBytesPerFrame), 8, 8);
        var clock = new Clock();
        var probe = new Probe(entered, release);
        World? world = null;
        probe.Connect = built => world = built;
        var reads = new StateReads(() => world!, probe);
        host.StartSimulation(1, 1, 1,
            jobs => Build(log, metrics, jobs, new Gate { Hold = false }, probe, writeState: reads.Write),
            clock);
        host.QueueSpeed(0);
        Applied(host, 0, 0);
        host.QueueStep(3);
        Stepped(host, 3);

        host.QueueStateQuery(TheIdTable(), ThePage(4));
        var answer = StateAnswer(host, out var tick);

        Assert.Multiple(() =>
        {
            Assert.That(tick, Is.EqualTo(3));
            // Read once, like every other answer the simulation publishes.
            Assert.That(host.TryReadStateQuery(out _, out _), Is.False);
        });
        using var read = JsonDocument.Parse(answer);
        Assert.Multiple(() =>
        {
            Assert.That(read.RootElement.GetProperty("query").GetString(), Is.EqualTo("ids"));
            Assert.That(read.RootElement.GetProperty("total").GetInt32(), Is.EqualTo(1));
            Assert.That(read.RootElement.GetProperty("ids")[0].GetProperty("name").GetString(),
                Is.EqualTo("engine:entity-ids"));
        });
        host.QueueSpeed(0);
        Applied(host, 0, 3);
        host.Dispose();
        Assert.That(probe.Count, Is.EqualTo(3));
    }

    [TestCase(0)]
    [TestCase(10)]
    [TestCase(20)]
    [TestCase(40)]
    public void StateQueryIsAnsweredAtEverySpeedAndWhilePaused(int rate)
    {
        using var log = new JsonLinesLog(Stream.Null, 0, LogLevel.Information);
        using var metrics = new MetricSampler(8);
        using var entered = new ManualResetEventSlim();
        using var release = new ManualResetEventSlim(true);
        using var host = new GameHost(log, new RendererSettings(2, 1, RendererSettings.DefaultUploadBytesPerFrame), 8, 8);
        var clock = new Clock();
        var probe = new Probe(entered, release);
        World? world = null;
        probe.Connect = built => world = built;
        var reads = new StateReads(() => world!, probe);
        host.StartSimulation(1, 1, 1,
            jobs => Build(log, metrics, jobs, new Gate { Hold = false }, probe, writeState: reads.Write),
            clock);
        host.QueueSpeed(rate);
        Applied(host, rate, 0);
        // One jump of the clock runs one tick at every speed: the schedule is left a whole interval away
        // after a tick, so a paused run reaches tick 0 and a running one tick 1.
        clock.Add(200);
        var expected = rate == 0 ? 0 : 1;
        Assert.That(SpinWait.SpinUntil(() => host.Tick == expected, 2000), Is.True);

        host.QueueStateQuery(TheIdTable(), ThePage(4));
        var answer = StateAnswer(host, out var tick);

        Assert.Multiple(() =>
        {
            Assert.That(tick, Is.EqualTo(expected));
            Assert.That(reads.DuringATick, Is.False);
        });
        using var read = JsonDocument.Parse(answer);
        Assert.That(read.RootElement.GetProperty("query").GetString(), Is.EqualTo("ids"));
        host.Dispose();
    }

    [Test]
    public void StateIsReadBetweenTicksOnTheSimulationThreadAlone()
    {
        using var log = new JsonLinesLog(Stream.Null, 0, LogLevel.Information);
        using var metrics = new MetricSampler(8);
        using var entered = new ManualResetEventSlim();
        using var release = new ManualResetEventSlim(true);
        using var host = new GameHost(log, new RendererSettings(2, 1, RendererSettings.DefaultUploadBytesPerFrame), 8, 8);
        var clock = new Clock();
        var probe = new Probe(entered, release);
        World? world = null;
        probe.Connect = built => world = built;
        var reads = new StateReads(() => world!, probe);
        host.StartSimulation(1, 1, 1,
            jobs => Build(log, metrics, jobs, new Gate { Hold = false }, probe, writeState: reads.Write),
            clock);
        host.QueueSpeed(0);
        Applied(host, 0, 0);
        host.QueueStep(2);
        Stepped(host, 2);

        host.QueueStateQuery(TheIdTable(), ThePage(4));
        StateAnswer(host, out _);

        Assert.Multiple(() =>
        {
            // The stores were read on the thread that runs the ticks and nowhere else: a read that moved
            // onto the frame path would be charged to the thread this test drives frames on.
            Assert.That(reads.Thread, Is.EqualTo(probe.Driver!.ManagedThreadId));
            Assert.That(reads.Thread, Is.Not.EqualTo(Environment.CurrentManagedThreadId));
            Assert.That(reads.DuringATick, Is.False);
            Assert.That(reads.Reads, Is.EqualTo(1));
        });
        host.Dispose();
    }

    [Test]
    public void FramesGoOnWithTheAnswerTheyHaveWhileATickIsHeld()
    {
        using var log = new JsonLinesLog(Stream.Null, 0, LogLevel.Information);
        using var metrics = new MetricSampler(8);
        using var entered = new ManualResetEventSlim();
        using var release = new ManualResetEventSlim(true);
        using var host = new GameHost(log, new RendererSettings(2, 1, RendererSettings.DefaultUploadBytesPerFrame), 8, 8);
        var clock = new Clock();
        var probe = new Probe(entered, release);
        World? world = null;
        probe.Connect = built => world = built;
        var reads = new StateReads(() => world!, probe);
        host.StartSimulation(1, 1, 1,
            jobs => Build(log, metrics, jobs, new Gate { Hold = false }, probe, writeState: reads.Write),
            clock);
        host.QueueSpeed(0);
        Applied(host, 0, 0);
        host.QueueStep(1);
        Stepped(host, 1);
        host.QueueStateQuery(TheIdTable(), ThePage(4));
        StateAnswer(host, out var shown);
        host.NextFrame(default);
        Assert.That(host.Report.StateAnswerTick, Is.EqualTo(shown));

        // Hold the simulation inside the next tick and ask again: the query cannot be answered until that
        // tick closes, and the frames go on meanwhile with the answer they already have.
        release.Reset();
        entered.Reset();
        host.QueueStep(1);
        Assert.That(entered.Wait(2000), Is.True);
        host.QueueStateQuery(TheIdTable(), ThePage(4));
        var before = host.Report.HostFrame;
        Draw(host);

        Assert.Multiple(() =>
        {
            Assert.That(host.Report.HostFrame, Is.EqualTo(before + 4));
            Assert.That(host.TryReadStateQuery(out _, out _), Is.False);
            Assert.That(host.Report.StateAnswerTick, Is.EqualTo(1));
        });
        release.Set();
        Stepped(host, 2);
        StateAnswer(host, out var later);
        host.NextFrame(default);

        Assert.Multiple(() =>
        {
            Assert.That(later, Is.EqualTo(2));
            Assert.That(host.Report.StateAnswerTick, Is.EqualTo(2));
            Assert.That(JsonDocument.Parse(host.Report.ToJson()).RootElement
                .GetProperty("stateAnswerTick").GetInt64(), Is.EqualTo(2));
        });
        host.Dispose();
    }

    [Test]
    public void SecondStateQueryBeforeTheFirstIsAnsweredIsRefusedWithTheReason()
    {
        using var log = new JsonLinesLog(Stream.Null, 0, LogLevel.Information);
        using var metrics = new MetricSampler(8);
        using var entered = new ManualResetEventSlim();
        using var release = new ManualResetEventSlim(true);
        using var host = new GameHost(log, new RendererSettings(2, 1, RendererSettings.DefaultUploadBytesPerFrame), 8, 8);
        var clock = new Clock();
        var probe = new Probe(entered, release);
        World? world = null;
        probe.Connect = built => world = built;
        var reads = new StateReads(() => world!, probe);
        host.StartSimulation(1, 1, 1,
            jobs => Build(log, metrics, jobs, new Gate { Hold = false }, probe, writeState: reads.Write),
            clock);
        host.QueueSpeed(0);
        Applied(host, 0, 0);
        release.Reset();
        entered.Reset();
        host.QueueStep(1);
        Assert.That(entered.Wait(2000), Is.True);

        host.QueueStateQuery(TheIdTable(), ThePage(4));

        Assert.That(
            Assert.Throws<InvalidOperationException>(() => host.QueueStateQuery(TheIdTable(), ThePage(4)))!.Message,
            Does.Contain("already queued"));
        release.Set();
        Stepped(host, 1);
        StateAnswer(host, out var tick);
        Assert.Multiple(() =>
        {
            // The first query was neither dropped nor answered twice: the one answer is of the boundary the
            // held tick closed at, and the slot is free again afterwards.
            Assert.That(tick, Is.EqualTo(1));
            Assert.That(reads.Reads, Is.EqualTo(1));
        });
        host.QueueStateQuery(TheIdTable(), ThePage(4));
        StateAnswer(host, out _);
        Assert.That(reads.Reads, Is.EqualTo(2));
        host.Dispose();
    }

    [Test]
    public void StateAnswerLargerThanTheBufferIsRefusedWithTheLimit()
    {
        using var log = new JsonLinesLog(Stream.Null, 0, LogLevel.Information);
        using var metrics = new MetricSampler(8);
        using var entered = new ManualResetEventSlim();
        using var release = new ManualResetEventSlim(true);
        using var host = new GameHost(log, new RendererSettings(2, 1, RendererSettings.DefaultUploadBytesPerFrame), 8, 8);
        var clock = new Clock();
        var probe = new Probe(entered, release);
        World? world = null;
        probe.Connect = built => world = built;
        var reads = new StateReads(() => world!, probe);
        host.StartSimulation(1, 1, 1,
            jobs => Build(log, metrics, jobs, new Gate { Hold = false }, probe, writeState: reads.Write),
            clock, stateAnswerBytes: 64);
        host.QueueSpeed(0);
        Applied(host, 0, 0);

        host.QueueStateQuery(TheIdTable(), ThePage(4));

        var refused = Assert.Throws<InvalidOperationException>(() => StateAnswer(host, out _));
        Assert.That(refused!.Message, Does.Contain("above the 64 this host holds at once"));

        // The slot is free again, so a client can ask for less rather than being left with a dead host.
        host.QueueStateQuery(TheIdTable(), ThePage(4));
        Assert.That(Assert.Throws<InvalidOperationException>(() => StateAnswer(host, out _))!.Message,
            Does.Contain("Ask for a smaller page"));
        host.Dispose();
    }

    [Test]
    public void StateQueryOfWhatTheWorldDoesNotHoldIsRefusedWithoutFaultingTheSimulation()
    {
        using var log = new JsonLinesLog(Stream.Null, 0, LogLevel.Information);
        using var metrics = new MetricSampler(8);
        using var entered = new ManualResetEventSlim();
        using var release = new ManualResetEventSlim(true);
        using var host = new GameHost(log, new RendererSettings(2, 1, RendererSettings.DefaultUploadBytesPerFrame), 8, 8);
        var clock = new Clock();
        var probe = new Probe(entered, release);
        World? world = null;
        probe.Connect = built => world = built;
        var reads = new StateReads(() => world!, probe);
        host.StartSimulation(1, 1, 1,
            jobs => Build(log, metrics, jobs, new Gate { Hold = false }, probe, writeState: reads.Write),
            clock);
        host.QueueSpeed(0);
        Applied(host, 0, 0);
        Assert.That(StateQuery.ReasonItIsNotAQuery("nosuch:store", out var missing), Is.Null);

        host.QueueStateQuery(missing, ThePage(4));

        Assert.That(Assert.Throws<InvalidOperationException>(() => StateAnswer(host, out _))!.Message,
            Does.Contain("nosuch:store"));

        // The run is still there to be stepped: a client's own bad query is refused, not a fault of the world.
        host.QueueStep(1);
        Stepped(host, 1);
        host.Dispose();
    }

    [Test]
    public void AskingAndReadingAStateQueryEveryFrameAllocatesNothingOnTheFrameThread()
    {
        using var log = new JsonLinesLog(Stream.Null, 0, LogLevel.Information);
        using var metrics = new MetricSampler(8);
        using var entered = new ManualResetEventSlim();
        using var release = new ManualResetEventSlim(true);
        using var host = new GameHost(log, new RendererSettings(2, 1, RendererSettings.DefaultUploadBytesPerFrame), 8, 8);
        var clock = new Clock();
        var probe = new Probe(entered, release);
        World? world = null;
        probe.Connect = built => world = built;
        var reads = new StateReads(() => world!, probe);
        host.StartSimulation(1, 1, 1,
            jobs => Build(log, metrics, jobs, new Gate { Hold = false }, probe, writeState: reads.Write),
            clock);
        host.QueueSpeed(0);
        Applied(host, 0, 0);
        var query = TheIdTable();
        var page = ThePage(4);

        var bytes = Allocation.Measure(8, 64, _ => AskAndRead(host, query, page));

        Assert.Multiple(() =>
        {
            Assert.That(bytes, Is.Zero);
            Assert.That(reads.Reads, Is.EqualTo(72));

            // The simulation thread writes each answer through a Utf8JsonWriter the engine's query API makes
            // per call, which the zero-byte rule does not cover (it is a tool path between two ticks, not a
            // tick: Economicon.Cli.EngineSuite.LiveQuery). What it must not do is grow the host's one answer
            // buffer, which would cost tens of kibibytes an answer rather than the hundreds of bytes here.
            Assert.That(reads.BytesAnswering / reads.Reads, Is.LessThan(AnswerBytesAllowed));
        });
        host.Dispose();
    }
}
