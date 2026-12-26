// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Core.Jobs;
using Economicon.Net;
using Economicon.Render;
using Economicon.Session;
using Economicon.Sim;
using Microsoft.Extensions.Logging;
using NUnit.Framework;

namespace Economicon.Host.Tests;

public partial class GameHostTests
{
    [Test]
    public void PumpAndDrawDuringWaitAndTick()
    {
        using var log = new JsonLinesLog(Stream.Null, 0, LogLevel.Information);
        using var metrics = new MetricSampler(8);
        using var entered = new ManualResetEventSlim();
        using var release = new ManualResetEventSlim();
        using var host = new GameHost(log, new RendererSettings(2, 1, RendererSettings.DefaultUploadBytesPerFrame), 8, 8);
        var transport = new Gate();
        var probe = new Probe(entered, release);
        var draws = 0;
        host.OpenView(new NamespacedId("test:draw"), frame => draws++);
        host.StartSimulation(2, 1, 4, jobs => Build(log, metrics, jobs, transport, probe));
        try
        {
            Assert.That(SpinWait.SpinUntil(() => host.WaitingOnTurn == 0, 60_000), Is.True);
            Draw(host);
            transport.Hold = false;
            Assert.That(entered.Wait(60_000), Is.True);
            Draw(host);
            Assert.That(draws, Is.EqualTo(8));
            Assert.That(host.Tick, Is.Zero);
            Assert.That(probe.Owner, Is.Not.EqualTo(Environment.CurrentManagedThreadId));
            Assert.That(probe.Threads, Is.EqualTo(2));
        }
        finally
        {
            release.Set();
        }

        Assert.That(SpinWait.SpinUntil(() => host.Tick >= 3, 60_000), Is.True);
        host.Dispose();
        Assert.That(probe.Count, Is.EqualTo(host.Tick));
    }

    [Test]
    public void OrderSurvivesHeldTickAndReturnsSessionTarget()
    {
        using var log = new JsonLinesLog(Stream.Null, 0, LogLevel.Information);
        using var metrics = new MetricSampler(8);
        using var entered = new ManualResetEventSlim();
        using var release = new ManualResetEventSlim();
        using var host = new GameHost(log, new RendererSettings(2, 1, RendererSettings.DefaultUploadBytesPerFrame), 8, 8);
        var transport = new Gate { Hold = false };
        var probe = new Probe(entered, release);
        host.StartSimulation(2, 1, 4, jobs => Build(log, metrics, jobs, transport, probe));
        try
        {
            Assert.That(entered.Wait(60_000), Is.True);
            byte[] data = [3, 7];
            host.QueueOrder(1, probe.Id, data);
            data[0] = 0;
            Assert.Throws<InvalidOperationException>(() => host.QueueOrder(1, probe.Id, data));
            Assert.Throws<ArgumentException>(() => host.QueueOrder(1, probe.Id, new byte[5]));
            Assert.That(host.TryReadTarget(out _), Is.False);
            transport.Hold = true;
        }
        finally
        {
            release.Set();
        }

        long target = -1;
        Assert.That(SpinWait.SpinUntil(() => host.TryReadTarget(out target), 60_000), Is.True);
        Assert.That(target, Is.EqualTo(2));
        Assert.That(transport.OrderOwner, Is.EqualTo(probe.Owner));
        var reader = new ByteReader(transport.Order);
        Assert.That(reader.ReadByte("kind"), Is.EqualTo(1));
        Assert.That(reader.ReadUInt64("type"), Is.EqualTo(probe.Id.Key));
        Assert.That(reader.ReadInt32("slot"), Is.EqualTo(1));
        Assert.That(reader.ReadInt64("tick"), Is.EqualTo(target));
        Assert.That(transport.Order![^2..], Is.EqualTo(new byte[] { 3, 7 }));
    }

    [Test]
    public void FaultStaysVisibleUntilStopAndJobsAreJoined()
    {
        using var log = new JsonLinesLog(Stream.Null, 0, LogLevel.Information);
        using var metrics = new MetricSampler(8);
        using var entered = new ManualResetEventSlim();
        using var release = new ManualResetEventSlim(true);
        using var host = new GameHost(log, new RendererSettings(2, 1, RendererSettings.DefaultUploadBytesPerFrame), 8, 8);
        var transport = new Gate { Hold = false };
        var failure = new ArithmeticException();
        var probe = new Probe(entered, release) { Failure = failure };
        host.StartSimulation(2, 1, 4, jobs => Build(log, metrics, jobs, transport, probe));
        Assert.That(entered.Wait(60_000), Is.True);
        Assert.That(probe.Driver!.Join(60_000), Is.True);
        for (var i = 0; i < 2; i++)
        {
            var error = Assert.Throws<InvalidOperationException>(() => host.NextFrame(default));
            Assert.That(error!.Message, Does.Contain("tick 1"));
            Assert.That(error.GetBaseException(), Is.SameAs(failure));
        }

        host.Dispose();
        Assert.Throws<ObjectDisposedException>(() => probe.Scheduler!.Run(new Work(), 1, 1));
    }

    private sealed class Work : ChunkJob
    {
        private readonly int[] _data = new int[65536];

        public override void RunChunk(in Chunk chunk)
        {
            for (var i = chunk.Start; i < chunk.End; i++)
            {
                _data[i] = unchecked((_data[i] * 31) + i);
            }
        }
    }

    [TestCase(1)]
    [TestCase(2)]
    [TestCase(4)]
    public void FramesAlongsidePool(int workers)
    {
        using var log = new JsonLinesLog(Stream.Null, 0, LogLevel.Information);
        using var metrics = new MetricSampler(8);
        using var entered = new ManualResetEventSlim();
        using var release = new ManualResetEventSlim(true);
        using var host = new GameHost(log, new RendererSettings(2, 1, RendererSettings.DefaultUploadBytesPerFrame), 8, 8);
        var transport = new Gate { Hold = false };
        var probe = new Probe(entered, release);
        host.StartSimulation(workers, 1, 4, jobs => Build(log, metrics, jobs, transport, probe));

        // A start-up deadline, not a speed check: the nested gate on CI starved this for over 1 s.
        Assert.That(SpinWait.SpinUntil(() => host.Tick >= 8, 60_000), Is.True);
        Draw(host);
        var start = host.Tick;
        var clock = System.Diagnostics.Stopwatch.StartNew();
        for (var i = 0; i < 64; i++)
        {
            Draw(host);
        }

        clock.Stop();
        TestContext.Out.WriteLine($"{workers} threads: 256 frames, {clock.Elapsed.TotalMilliseconds} ms, {host.Tick - start} ticks");
        host.Dispose();
        Assert.That(probe.Threads, Is.EqualTo(workers));
        Assert.That(probe.Driver!.IsAlive, Is.False);
        Assert.That(probe.Count, Is.EqualTo(host.Tick));
    }

    [Test]
    public void StopDuringTickFinishesOnlyThatTick()
    {
        using var log = new JsonLinesLog(Stream.Null, 0, LogLevel.Information);
        using var metrics = new MetricSampler(8);
        using var entered = new ManualResetEventSlim();
        using var release = new ManualResetEventSlim();
        using var host = new GameHost(log, new RendererSettings(2, 1, RendererSettings.DefaultUploadBytesPerFrame), 8, 8);
        var transport = new Gate { Hold = false };
        var probe = new Probe(entered, release);
        host.StartSimulation(2, 1, 4, jobs => Build(log, metrics, jobs, transport, probe));
        try
        {
            Assert.That(entered.Wait(60_000), Is.True);
            host.RequestStop();
            Assert.Throws<InvalidOperationException>(() => host.QueueOrder(1, probe.Id, []));
        }
        finally
        {
            release.Set();
        }

        Assert.That(probe.Driver!.Join(60_000), Is.True);
        host.Dispose();
        Assert.That(host.Tick, Is.EqualTo(1));
        Assert.Throws<ObjectDisposedException>(() => probe.Scheduler!.Run(new Work(), 1, 1));
    }

    private static void Draw(GameHost host)
    {
        for (var i = 0; i < 4; i++)
        {
            host.NextFrame(default);
        }
    }

    private static SessionPort Build(JsonLinesLog log, MetricSampler metrics, JobScheduler jobs, ITransport transport,
        Probe probe, IModule? extra = null, Action<long>? takeEvents = null, NamespacedId? command = null,
        WriteState? writeState = null)
    {
        var world = new WorldBuilder(extra is null ? [probe] : [probe, extra])
        {
            Seed = new WorldSeed(1),
            Time = TimeProvider.System,
            Log = log,
            Metrics = metrics,
            Profiler = new Profiler(TimeProvider.System, 8),
            Jobs = jobs,
            ChunkSize = 16,
            MaximumLiveEntityIds = 16,
            TimedTickCapacity = 1,
            HashTickCapacity = 64,
        }.Build();
        probe.Connect?.Invoke(world);
        var session = new PlaySessionBuilder(world, transport)
        {
            SlotCount = 2,
            TurnDelay = 2,
            CommandTypes = command is null ? [probe.Id] : [probe.Id, command.Value],
        }.Build();
        return new SessionPort(
            session.TryAdvance, session.Submit, () => session.Tick, world.StateHashNow, takeEvents, writeState);
    }

    private sealed class Probe(ManualResetEventSlim entered, ManualResetEventSlim release) : IModule, ISystem
    {
        public NamespacedId Id => new("test:tick");
        public ModuleVersion Version => new(1, 0, 0);
        public IReadOnlyList<NamespacedId> DependsOn => [];
        public void RegisterDefTypes(Content.DefTypeRegistry defTypes) =>
            defTypes.Add<Platform.InputBindingDef>(Platform.InputBindings.DefType, BindingMetadata.Default);

        internal int Owner;
        internal int Threads;
        internal long Count;
        internal Thread? Driver;
        internal JobScheduler? Scheduler;
        internal Exception? Failure;
        private readonly Work _work = new();

        internal Action<World>? Connect;
        internal Action<ModuleBuilder>? Publish;
        internal int HoldFrom;

        public void Register(ModuleBuilder builder)
        {
            Publish?.Invoke(builder);
            builder.AddSystem(new SystemDeclaration(Id, SystemPhase.Update, this));
        }

        // Set while a tick of this world is running, so a test can show what read its stores read them
        // between two ticks and never while one was changing them.
        internal volatile bool InTick;

        public void Run(in SystemContext context)
        {
            InTick = true;
            try
            {
                RunTheTick(context);
            }
            finally
            {
                InTick = false;
            }
        }

        private void RunTheTick(in SystemContext context)
        {
            if (context.Tick != Count++)
            {
                throw new InvalidOperationException("Skipped a tick.");
            }

            Owner = Environment.CurrentManagedThreadId;
            Threads = context.Jobs.ThreadCount;
            Driver = Thread.CurrentThread;
            Scheduler = context.Jobs;
            Scheduler.Run(_work, 65536, 1024);
            if (context.Tick < HoldFrom)
            {
                return;
            }

            entered.Set();
            if (context.Tick == 1 && Failure is not null)
            {
                throw Failure;
            }

            if (!release.Wait(60_000))
            {
                throw new TimeoutException();
            }
        }
    }

    private sealed class Gate : ITransport
    {
        private readonly ITransport _peer = new LoopbackNetwork(1, PlaySessionBuilder.DefaultMessageByteLimit,
            LoopbackNetwork.DefaultInboxByteCapacity).PeerAt(0);
        internal volatile bool Hold = true;
        public int PeerCount => 1;
        public int LocalPeer => 0;
        public int MessageByteLimit => _peer.MessageByteLimit;
        internal byte[]? Order;
        internal int OrderOwner;
        internal int Orders;

        public void Send(int toPeer, ReadOnlySpan<byte> message)
        {
            if (message[0] == 1)
            {
                OrderOwner = Environment.CurrentManagedThreadId;
                Order = message.ToArray();
                Orders++;
            }

            _peer.Send(toPeer, message);
        }

        public bool TryReceive(Span<byte> into, out int fromPeer, out int byteCount)
        {
            fromPeer = -1;
            byteCount = 0;
            return !Hold && _peer.TryReceive(into, out fromPeer, out byteCount);
        }
    }
}
