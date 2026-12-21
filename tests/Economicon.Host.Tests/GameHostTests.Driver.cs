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
            Assert.That(SpinWait.SpinUntil(() => host.WaitingOnTurn == 0, 1000), Is.True);
            Draw(host);
            transport.Hold = false;
            Assert.That(entered.Wait(1000), Is.True);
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

        Assert.That(SpinWait.SpinUntil(() => host.Tick >= 3, 1000), Is.True);
        host.Dispose();
        Assert.That(probe.Count, Is.EqualTo(host.Tick));
    }

    private static void Draw(GameHost host)
    {
        for (var i = 0; i < 4; i++)
        {
            host.NextFrame(default);
        }
    }

    private static SessionPort Build(JsonLinesLog log, MetricSampler metrics, JobScheduler jobs, ITransport transport, Probe probe)
    {
        var world = new WorldBuilder([probe])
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
        var session = new PlaySessionBuilder(world, transport)
        {
            SlotCount = 2,
            TurnDelay = 2,
            CommandTypes = [probe.Id],
        }.Build();
        return new SessionPort(session.TryAdvance, session.Submit, () => session.Tick);
    }

    private sealed class Probe(ManualResetEventSlim entered, ManualResetEventSlim release) : IModule, ISystem
    {
        public NamespacedId Id => new("test:tick");
        public ModuleVersion Version => new(1, 0, 0);
        public IReadOnlyList<NamespacedId> DependsOn => [];
        internal int Owner;
        internal int Threads;
        internal long Count;

        public void Register(ModuleBuilder builder) =>
            builder.AddSystem(new SystemDeclaration(Id, SystemPhase.Update, this));

        public void Run(in SystemContext context)
        {
            if (context.Tick != Count++)
            {
                throw new InvalidOperationException("Skipped a tick.");
            }

            Owner = Environment.CurrentManagedThreadId;
            Threads = context.Jobs.ThreadCount;
            entered.Set();
            if (!release.Wait(2000))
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
        public void Send(int toPeer, ReadOnlySpan<byte> message) => _peer.Send(toPeer, message);

        public bool TryReceive(Span<byte> into, out int fromPeer, out int byteCount)
        {
            fromPeer = -1;
            byteCount = 0;
            return !Hold && _peer.TryReceive(into, out fromPeer, out byteCount);
        }
    }
}
