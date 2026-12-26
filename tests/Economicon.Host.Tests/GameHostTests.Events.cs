// SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using System.Text.Json;
using Economicon.Core;
using Economicon.Render;
using Economicon.Sim;
using Economicon.Testing;
using Microsoft.Extensions.Logging;
using NUnit.Framework;

namespace Economicon.Host.Tests;

public partial class GameHostTests
{
    private static readonly NamespacedId Ticked = new("test:ticked");
    private static readonly NamespacedId Drain = new("test:drain");
    private static readonly long[] TwoEvents = [1, 2];
    private static readonly long[] SixEvents = [1, 2, 3, 4, 5, 6];
    private static readonly long[] FiveMoreEvents = [7, 8, 9, 10, 11];
    private static readonly string[] OneDropLogged =
        ["Dropped 2 outbound events of test:ticked with capacity 4. Later drops are counted, not logged"];

    [Test]
    public void OutboundEvents_PublishedInSeveralTicksBetweenTwoFrames_ReachTheFrameOnceInTickAndPublishOrder()
    {
        using var log = new JsonLinesLog(Stream.Null, 0, LogLevel.Information);
        using var metrics = new MetricSampler(8);
        using var entered = new ManualResetEventSlim();
        using var release = new ManualResetEventSlim();
        using var host = new GameHost(log, new RendererSettings(2, 1, RendererSettings.DefaultUploadBytesPerFrame), 8, 8);
        var transport = new Gate();
        var probe = new Probe(entered, release) { HoldFrom = 3 };
        var ticker = new Ticker();
        var events = host.OpenEvents<long>(Ticked);
        var arrived = new List<(long Tick, long Payload)>(64);
        host.OpenView(Drain, _ => DrainInto(events, arrived));
        host.StartSimulation(2, 1, 4, jobs => Build(log, metrics, jobs, transport, probe, ticker,
            tick => events.Take(tick, ticker.Made!.OutboundLastTick)));
        try
        {
            Draw(host);
            Assert.That(arrived, Is.Empty, "A frame with no tick behind it carried events");
            transport.Hold = false;
            Assert.That(entered.Wait(60_000), Is.True, "The fourth tick never started");
            host.NextFrame(default);

            // Ticks 1 and 2 swapped the world's two event buffers under tick 0's span while these waited to
            // be read: payloads that still read as their own tick's prove the buffer copied the span out.
            Assert.That(arrived, Is.EqualTo(new[]
            {
                (0L, 0L), (0L, 1L), (1L, 10L), (1L, 11L), (2L, 20L), (2L, 21L),
            }));
            host.NextFrame(default);
            Assert.That(arrived, Has.Count.EqualTo(6), "An event reached a second frame");
        }
        finally
        {
            release.Set();
        }

        Assert.That(SpinWait.SpinUntil(() => host.Tick >= 5, 60_000), Is.True, "The simulation stopped advancing");
        host.NextFrame(default);
        Assert.That(arrived.GetRange(6, 4), Is.EqualTo(new[] { (3L, 30L), (3L, 31L), (4L, 40L), (4L, 41L) }));
        Assert.That(host.Report.DroppedEvents, Is.Zero);
    }

    [Test]
    public void OutboundEvents_TakenPastTheirCapacity_DropTheNewestAndAreCountedAndLoggedOnce()
    {
        using var stream = new MemoryStream();
        using var log = new JsonLinesLog(stream, 0, LogLevel.Information);
        var host = new GameHost(log, new RendererSettings(2, 1, RendererSettings.DefaultUploadBytesPerFrame), 8, 8);
        var events = host.OpenEvents<long>(Ticked, capacity: 4);
        var arrived = new List<(long Tick, long Payload)>(1024);
        host.OpenView(Drain, _ => DrainInto(events, arrived));
        events.Take(0, SixEvents);
        host.NextFrame(default);
        Assert.That(arrived, Is.EqualTo(new[] { (0L, 1L), (0L, 2L), (0L, 3L), (0L, 4L) }));
        Assert.That(host.Report.DroppedEvents, Is.EqualTo(2));

        events.Take(1, FiveMoreEvents);
        host.NextFrame(default);
        Assert.That(host.Report.DroppedEvents, Is.EqualTo(3));
        using (var json = JsonDocument.Parse(host.Report.ToJson()))
        {
            Assert.That(json.RootElement.GetProperty("droppedEvents").GetInt64(), Is.EqualTo(3));
        }

        Assert.That(Allocation.Measure(10, 32, i =>
        {
            events.Take(i, TwoEvents);
            host.NextFrame(default);
        }), Is.Zero);
        host.Dispose();
        log.Dispose();
        Assert.That(Messages(stream, "Dropped"), Is.EqualTo(OneDropLogged));
    }

    [Test]
    public void OutboundEvents_WithAFullBufferNoFrameDrains_DoNotStopTheSimulationAdvancing()
    {
        using var log = new JsonLinesLog(Stream.Null, 0, LogLevel.Information);
        using var metrics = new MetricSampler(8);
        using var entered = new ManualResetEventSlim();
        using var release = new ManualResetEventSlim();
        using var host = new GameHost(log, new RendererSettings(2, 1, RendererSettings.DefaultUploadBytesPerFrame), 8, 8);
        var probe = new Probe(entered, release) { HoldFrom = int.MaxValue };
        var ticker = new Ticker();
        var events = host.OpenEvents<long>(Ticked, capacity: 2);
        var arrived = new List<(long Tick, long Payload)>(64);
        host.OpenView(Drain, _ => DrainInto(events, arrived));
        host.StartSimulation(2, 1, 4, jobs => Build(log, metrics, jobs, new Gate { Hold = false }, probe, ticker,
            tick => events.Take(tick, ticker.Made!.OutboundLastTick)));
        host.QueueSpeed(40);
        Assert.That(SpinWait.SpinUntil(() => host.Tick >= 10, 60_000), Is.True, "A full buffer stopped the simulation");
        host.NextFrame(default);
        Assert.That(arrived, Is.EqualTo(new[] { (0L, 0L), (0L, 1L) }), "A full buffer dropped the oldest events");
        Assert.That(host.Report.DroppedEvents, Is.GreaterThan(0));
    }

    [Test]
    public void OutboundEvents_SubscribedToTheRejectionType_ReadARejectionOnTheFrameAfterTheTickThatRejectedIt()
    {
        using var log = new JsonLinesLog(Stream.Null, 0, LogLevel.Information);
        using var metrics = new MetricSampler(8);
        using var entered = new ManualResetEventSlim();
        using var release = new ManualResetEventSlim();
        using var host = new GameHost(log, new RendererSettings(2, 1, RendererSettings.DefaultUploadBytesPerFrame), 8, 8);
        var probe = new Probe(entered, release) { HoldFrom = int.MaxValue };
        WorldEvent<CommandRejected>? rejections = null;
        probe.Publish = builder =>
            rejections = builder.GetEventType<CommandRejected>(new NamespacedId(CommandRejections.EventType));
        var events = host.OpenEvents<CommandRejected>(new NamespacedId(CommandRejections.EventType));
        var arrived = new List<(long Tick, CommandRejected Payload)>(8);
        host.OpenView(Drain, _ => DrainInto(events, arrived));
        host.StartSimulation(2, 1, 4, jobs => Build(log, metrics, jobs, new Gate { Hold = false }, probe,
            takeEvents: tick => events.Take(tick, rejections!.OutboundLastTick)));

        // The session carries this command type, but no module registered a command under it: the step that
        // reads a tick's commands refuses it for the engine's own reason and publishes the refusal.
        host.QueueOrder(0, probe.Id, [7]);
        var target = -1L;
        Assert.That(SpinWait.SpinUntil(() => host.TryReadTarget(out target), 60_000), Is.True, "Missing receipt");
        Assert.That(SpinWait.SpinUntil(() => host.Tick > target, 60_000), Is.True, "The targeted tick never closed");
        host.NextFrame(default);
        Assert.That(arrived, Has.Count.EqualTo(1));
        Assert.That(arrived[0].Tick, Is.EqualTo(target));
        Assert.That(arrived[0].Payload, Is.EqualTo(new CommandRejected(probe.Id.Key, 0, target, 0,
            new NamespacedId(CommandRejections.NoSuchCommandType).Key)));
    }

    private static void DrainInto<T>(OutboundEvents<T> events, List<(long Tick, T Payload)> arrived)
        where T : unmanaged
    {
        while (events.TryRead(out var tick, out var payload))
        {
            arrived.Add((tick, payload));
        }
    }

    private static string?[] Messages(MemoryStream stream, string startingWith) =>
        Encoding.UTF8.GetString(stream.ToArray()).Split('\n', StringSplitOptions.RemoveEmptyEntries)
            .Select(line =>
            {
                using var entry = JsonDocument.Parse(line);
                return entry.RootElement.GetProperty("message").GetString();
            })
            .Where(message => message?.StartsWith(startingWith, StringComparison.Ordinal) == true)
            .ToArray();

    private sealed class Ticker : IModule, ISystem
    {
        /// <summary>The store the ticker counts its ticks in, so the world's state hash moves with them.</summary>
        internal static NamespacedId Counted => new("test:ticks-counted");

        internal WorldEvent<long>? Made;

        private TableStore? _counts;

        public NamespacedId Id => new("test:ticker");

        public ModuleVersion Version => new(1, 0, 0);

        public IReadOnlyList<NamespacedId> DependsOn => [];

        public void RegisterDefTypes(Content.DefTypeRegistry defTypes)
        {
        }

        public void Register(ModuleBuilder builder)
        {
            Made = builder.AddOutboundEventType<long>(Ticked);
            _counts = builder.AddTableStore(Counted, rowCount: 1, typeof(long));
            builder.AddSystem(new SystemDeclaration(Id, SystemPhase.Update, this) { Writes = [Counted] });
        }

        public void Run(in SystemContext context)
        {
            // State that moves with the tick, so a run's state hash is a number two runs can really differ
            // on (GameHostTests.Sound.cs, the run with sound and the run without).
            _counts!.Write<long>(0)[0] = context.Tick + 1;
            Made!.Publish(in context, context.Tick * 10);
            Made.Publish(in context, (context.Tick * 10) + 1);
        }
    }
}
