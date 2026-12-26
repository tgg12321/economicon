// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Render;
using Economicon.Sim;
using Microsoft.Extensions.Logging;
using NUnit.Framework;

namespace Economicon.Host.Tests;

public partial class GameHostTests
{
    private sealed class Clock : TimeProvider
    {
        private long _now;
        private int _reads;
        public override long TimestampFrequency => 1000;

        public override long GetTimestamp()
        {
            var now = Volatile.Read(ref _now);
            Interlocked.Increment(ref _reads);
            return now;
        }

        internal void Add(int milliseconds) => Interlocked.Add(ref _now, milliseconds);

        internal void Settle()
        {
            var reads = Volatile.Read(ref _reads);
            Assert.That(SpinWait.SpinUntil(() => Volatile.Read(ref _reads) >= reads + 4, 60_000), Is.True);
        }
    }

    private static void Applied(GameHost host, int expected, long tick)
    {
        int rate = -1;
        long boundary = -1;
        Assert.That(SpinWait.SpinUntil(() => host.TryReadSpeed(out rate, out boundary), 60_000), Is.True);
        Assert.That((rate, boundary), Is.EqualTo((expected, tick)));
    }

    /// <summary>
    /// The rates the schedule can keep: the simulation thread waits in whole milliseconds, so one tick a
    /// millisecond is as fast as a rate can be paced, and the tools' speeds are read out of that range
    /// (work/m5-devtools-console/progress.md, T4).
    /// </summary>
    [Test]
    public void QueueSpeed_OfARateTheScheduleCannotKeep_IsRefusedWithThatRate()
    {
        using var log = new JsonLinesLog(Stream.Null, 0, LogLevel.Information);
        using var host = new GameHost(log, new RendererSettings(2, 1, RendererSettings.DefaultUploadBytesPerFrame), 8, 8);
        host.StartSimulation(1, 2, 1, static _ => new SessionPort(
            static () => false, static (_, _, _) => 0, static () => 0, static () => 0ul), new Clock());

        Assert.Multiple(() =>
        {
            Assert.That(Assert.Throws<ArgumentOutOfRangeException>(() => host.QueueSpeed(1001))!.Message,
                Does.Contain("1001"));
            Assert.That(() => host.QueueSpeed(1000), Throws.Nothing);
            Assert.That(() => host.QueueSpeed(80), Throws.Nothing);
        });
    }

    [TestCase("close")]
    [TestCase("stop")]
    [TestCase("draw fault")]
    public void ShutdownWhilePaused(string cause)
    {
        using var log = new JsonLinesLog(Stream.Null, 0, LogLevel.Information);
        using var metrics = new MetricSampler(8);
        using var entered = new ManualResetEventSlim();
        using var release = new ManualResetEventSlim(true);
        using var host = new GameHost(log, new RendererSettings(2, 1, RendererSettings.DefaultUploadBytesPerFrame), 8, 8);
        var probe = new Probe(entered, release);
        var clock = new Clock();
        host.StartSimulation(2, 1, 4, jobs => Build(log, metrics, jobs, new Gate { Hold = false }, probe), clock);
        clock.Settle();
        clock.Add(50);
        Assert.That(entered.Wait(60_000), Is.True);
        host.QueueSpeed(0);
        Applied(host, 0, 1);

        var buffer = new PublicationHandover<long>(3, 1, true);
        ViewLease<long> saved = default;
        var closed = 0;
        host.OpenView(new NamespacedId("test:shutdown"), buffer, () => { }, () =>
        {
            Assert.That(probe.Driver!.IsAlive, Is.False);
            Assert.Throws<ObjectDisposedException>(() => probe.Scheduler!.Run(new Work(), 1, 1));
            closed++;
        }, (_, lease) =>
        {
            saved = lease;
            if (cause is "draw fault")
            {
                throw new ArithmeticException();
            }
        });
        Publish(buffer, 1);
        if (cause is "draw fault")
        {
            Assert.Throws<ArithmeticException>(() => host.NextFrame(default));
        }
        else
        {
            if (cause is "close")
            {
                host.Injection.RequestClose();
            }

            host.NextFrame(default);
            if (cause is "stop")
            {
                host.RequestStop();
            }

            Assert.That(host.StopRequested, Is.True);
            Assert.That(probe.Driver!.Join(60_000), Is.True);
        }

        Assert.Throws<InvalidOperationException>(() => _ = saved.Rows.Length);
        host.Dispose();
        Assert.That(closed, Is.EqualTo(1));
        Assert.That(host.Tick, Is.EqualTo(1));
    }

    [Test]
    public void SpeedControlsAtSlowTickBoundary()
    {
        using var stream = new MemoryStream();
        using var log = new JsonLinesLog(stream, 0, LogLevel.Information);
        using var metrics = new MetricSampler(8);
        using var entered = new ManualResetEventSlim();
        using var release = new ManualResetEventSlim();
        using var host = new GameHost(log, new RendererSettings(2, 1, RendererSettings.DefaultUploadBytesPerFrame), 8, 8);
        var clock = new Clock();
        var probe = new Probe(entered, release);
        var buffer = new PublicationHandover<long>(3, 1, true);
        var blend = false;
        host.OpenView(new NamespacedId("test:speed"), buffer, () => { }, () => { },
            (_, lease) => blend = lease.CanInterpolate, interpolate: true);
        host.StartSimulation(1, 2, 1, jobs => Build(log, metrics, jobs, new Gate { Hold = false }, probe), clock);
        try
        {
            clock.Settle();
            clock.Add(49);
            clock.Settle();
            Assert.That(host.Tick, Is.Zero);
            clock.Add(1);
            Assert.That(entered.Wait(60_000), Is.True);
            clock.Add(500);
            host.QueueSpeed(40);
            host.QueueSpeed(0);
            Assert.That(host.TryReadSpeed(out _, out _), Is.False);
            Assert.That(Assert.Throws<InvalidOperationException>(() => host.QueueSpeed(10))!.Message, Does.Contain("2"));
        }
        finally
        {
            release.Set();
        }

        Applied(host, 40, 1);
        Applied(host, 0, 1);
        clock.Add(5000);
        Publish(buffer, 0);
        Publish(buffer, 3);
        Draw(host);
        Assert.That(blend, Is.False);
        Assert.That(host.Report.HostFrame, Is.EqualTo(4));
        Assert.That(host.Tick, Is.EqualTo(1));
        Assert.That(Assert.Throws<ArgumentOutOfRangeException>(() => host.QueueSpeed(-5))!.Message, Does.Contain("-5"));
        host.QueueSpeed(10);
        Applied(host, 10, 1);
        clock.Add(99);
        clock.Settle();
        Assert.That(host.Tick, Is.EqualTo(1));
        clock.Add(1);
        clock.Settle();
        Assert.That(host.Tick, Is.EqualTo(2));
        clock.Add(1000);
        clock.Settle();
        Assert.That(host.Tick, Is.EqualTo(3));
        Publish(buffer, 4);
        Draw(host);
        Assert.That(blend, Is.True);
        host.Dispose();
        log.Dispose();
        var lines = System.Text.Encoding.UTF8.GetString(stream.ToArray());
        TestContext.Out.WriteLine(lines);
        Assert.That(lines, Does.Contain("Applied speed 0 at scheduled tick 1"));
        Assert.That(lines, Does.Contain("Refused").And.Contain("Applied"));
    }

    private sealed class SetValue(TableStore store) : IAction<byte>
    {
        public ActionVerdict Validate(in SystemContext context, in byte input) => ActionVerdict.Accepted;

        public void Apply(in SystemContext context, in byte input) => store.Write<long>(0)[0] = input;
    }

    [Test]
    [Category("Slow")]
    public void SpeedPreservesScheduledOrderHashes()
    {
        var normal = Trail(20, 1);
        Assert.That(Trail(10, 2), Is.EqualTo(normal));
        Assert.That(Trail(40, 4), Is.EqualTo(normal));
    }

    private static HashTrailEntry[] Trail(int rate, int workers)
    {
        using var log = new JsonLinesLog(Stream.Null, 0, LogLevel.Information);
        using var metrics = new MetricSampler(8);
        using var entered = new ManualResetEventSlim();
        using var release = new ManualResetEventSlim(true);
        using var host = new GameHost(log, new RendererSettings(2, 1, RendererSettings.DefaultUploadBytesPerFrame), 8, 8);
        var clock = new Clock();
        var probe = new Probe(entered, release);
        World? world = null;
        var id = new NamespacedId("test:value");
        probe.Connect = built => world = built;
        probe.Publish = builder =>
        {
            var table = builder.AddTableStore(id, 1, typeof(long));
            var action = builder.AddAction(new ActionDeclaration<byte>(new NamespacedId("test:set"), new SetValue(table))
            {
                Writes = [id],
            });
            builder.AddCommandType(probe.Id, action, static (ref ByteReader reader) => reader.ReadByte("value"));
        };
        host.StartSimulation(workers, 1, 1, jobs => Build(log, metrics, jobs, new Gate { Hold = false }, probe), clock);
        host.QueueOrder(1, probe.Id, [7]);
        long target = -1;
        Assert.That(SpinWait.SpinUntil(() => host.TryReadTarget(out target), 60_000), Is.True);
        if (rate != 20)
        {
            host.QueueSpeed(rate);
            Applied(host, rate, 0);
        }

        for (var i = 1; i <= 5; i++)
        {
            clock.Add(1000 / rate);
            clock.Settle();
            Assert.That(host.Tick, Is.EqualTo(i));
        }

        host.Dispose();
        var entries = Enumerable.Range(0, world!.HashTrail.Count).Select(i => world.HashTrail[i])
            .Where(entry => entry.Store == id).ToArray();
        Assert.That(entries, Has.Length.EqualTo(5));
        Assert.That(entries[target].Hash, Is.Not.EqualTo(entries[target - 1].Hash));
        return entries;
    }

    [Test]
    public void SpeedAfterOverrunHasNoBacklog()
    {
        using var log = new JsonLinesLog(Stream.Null, 0, LogLevel.Information);
        using var metrics = new MetricSampler(8);
        using var entered = new ManualResetEventSlim();
        using var release = new ManualResetEventSlim();
        using var host = new GameHost(log, new RendererSettings(2, 1, RendererSettings.DefaultUploadBytesPerFrame), 8, 8);
        var clock = new Clock();
        var probe = new Probe(entered, release);
        host.StartSimulation(1, 1, 1, jobs => Build(log, metrics, jobs, new Gate { Hold = false }, probe), clock);
        clock.Settle();
        clock.Add(50);
        try
        {
            Assert.That(entered.Wait(60_000), Is.True);
            clock.Add(500);
        }
        finally
        {
            release.Set();
        }

        clock.Settle();
        Assert.That(host.Tick, Is.EqualTo(1));
        clock.Add(50);
        clock.Settle();
        Assert.That(host.Tick, Is.EqualTo(2));
    }
}
