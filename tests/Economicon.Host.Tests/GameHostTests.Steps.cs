// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Render;
using Economicon.Sim;
using Microsoft.Extensions.Logging;
using NUnit.Framework;

namespace Economicon.Host.Tests;

public partial class GameHostTests
{
    private static void Stepped(GameHost host, long tick)
    {
        long reached = -1;
        Assert.That(SpinWait.SpinUntil(() => host.TryReadStep(out reached), 60_000), Is.True);
        Assert.That(reached, Is.EqualTo(tick));
    }

    private static void StepOneTickAtATime(GameHost host, int times, long from)
    {
        for (var i = 1; i <= times; i++)
        {
            host.QueueStep(1);
            Stepped(host, from + i);
        }
    }

    [Test]
    public void StepFromAPausedBoundaryAdvancesExactlyAndStaysPaused()
    {
        using var log = new JsonLinesLog(Stream.Null, 0, LogLevel.Information);
        using var metrics = new MetricSampler(8);
        using var entered = new ManualResetEventSlim();
        using var release = new ManualResetEventSlim(true);
        using var host = new GameHost(log, new RendererSettings(2, 1, RendererSettings.DefaultUploadBytesPerFrame), 8, 8);
        var clock = new Clock();
        var probe = new Probe(entered, release);
        host.StartSimulation(1, 1, 1, jobs => Build(log, metrics, jobs, new Gate { Hold = false }, probe), clock);
        host.QueueSpeed(0);
        Applied(host, 0, 0);

        StepOneTickAtATime(host, 10, 0);

        Assert.That(host.Tick, Is.EqualTo(10));
        // Time passing is what would run an eleventh tick: the pause still holds, so waking the simulation
        // to acknowledge another pause names tick 10 again rather than a tick the clock jump ran.
        clock.Add(5000);
        host.QueueSpeed(0);
        Applied(host, 0, 10);
        host.Dispose();
        Assert.That(probe.Count, Is.EqualTo(10));
    }

    [Test]
    public void StepCarriesTheEventsOfEveryTickItRuns()
    {
        using var log = new JsonLinesLog(Stream.Null, 0, LogLevel.Information);
        using var metrics = new MetricSampler(8);
        using var entered = new ManualResetEventSlim();
        using var release = new ManualResetEventSlim(true);
        using var host = new GameHost(log, new RendererSettings(2, 1, RendererSettings.DefaultUploadBytesPerFrame), 8, 8);
        var probe = new Probe(entered, release);
        var ticker = new Ticker();
        var events = host.OpenEvents<long>(Ticked);
        var arrived = new List<(long Tick, long Payload)>(16);
        host.OpenView(Drain, _ => DrainInto(events, arrived));
        host.StartSimulation(1, 1, 4, jobs => Build(log, metrics, jobs, new Gate { Hold = false }, probe, ticker,
            tick => events.Take(tick, ticker.Made!.OutboundLastTick)), new Clock());
        host.QueueSpeed(0);
        Applied(host, 0, 0);

        host.QueueStep(2);
        Stepped(host, 2);
        host.NextFrame(default);

        Assert.That(arrived, Is.EqualTo(new[] { (0L, 0L), (0L, 1L), (1L, 10L), (1L, 11L) }));
    }

    [Test]
    public void StepAskedDuringATickRunsAtTheNextBoundaryOnce()
    {
        using var log = new JsonLinesLog(Stream.Null, 0, LogLevel.Information);
        using var metrics = new MetricSampler(8);
        using var entered = new ManualResetEventSlim();
        using var release = new ManualResetEventSlim();
        using var host = new GameHost(log, new RendererSettings(2, 1, RendererSettings.DefaultUploadBytesPerFrame), 8, 8);
        var clock = new Clock();
        var probe = new Probe(entered, release);
        host.StartSimulation(1, 2, 1, jobs => Build(log, metrics, jobs, new Gate { Hold = false }, probe), clock);
        clock.Settle();
        clock.Add(50);
        Assert.That(entered.Wait(60_000), Is.True);

        host.QueueSpeed(0);
        host.QueueStep(2);
        Assert.Multiple(() =>
        {
            // Tick 0 is still running: neither control is acknowledged until it finishes, and a second step
            // is refused rather than queued behind the first.
            Assert.That(host.TryReadSpeed(out _, out _), Is.False);
            Assert.That(host.TryReadStep(out _), Is.False);
            Assert.That(Assert.Throws<InvalidOperationException>(() => host.QueueStep(1))!.Message,
                Does.Contain("stepping"));
        });
        release.Set();

        Applied(host, 0, 1);
        Stepped(host, 3);
        host.QueueSpeed(0);
        Applied(host, 0, 3);
        host.Dispose();
        Assert.That(probe.Count, Is.EqualTo(3));
    }

    // A query and a step asked together while a tick is still running: both wait for that tick, and the
    // query then answers the boundary the step starts from rather than the one it ends at.
    [Test]
    public void StateHashAskedWithAStepAnswersTheBoundaryTheStepStartedFrom()
    {
        using var log = new JsonLinesLog(Stream.Null, 0, LogLevel.Information);
        using var metrics = new MetricSampler(8);
        using var entered = new ManualResetEventSlim();
        using var release = new ManualResetEventSlim();
        using var host = new GameHost(log, new RendererSettings(2, 1, RendererSettings.DefaultUploadBytesPerFrame), 8, 8);
        var clock = new Clock();
        var probe = new Probe(entered, release);
        host.StartSimulation(1, 2, 1, jobs => Build(log, metrics, jobs, new Gate { Hold = false }, probe), clock);
        clock.Settle();
        clock.Add(50);
        Assert.That(entered.Wait(60_000), Is.True);

        host.QueueStateHash();
        host.QueueStep(2);
        release.Set();

        long asked = -1;
        Assert.That(SpinWait.SpinUntil(() => host.TryReadStateHash(out asked, out _), 60_000), Is.True);
        Assert.That(asked, Is.EqualTo(1));
        Stepped(host, 3);
        host.QueueSpeed(0);
        Applied(host, 0, 3);
        host.Dispose();
        Assert.That(probe.Count, Is.EqualTo(3));
    }

    [TestCase(0)]
    [TestCase(-1)]
    public void StepOfNoTicksIsRefused(long ticks)
    {
        using var log = new JsonLinesLog(Stream.Null, 0, LogLevel.Information);
        using var metrics = new MetricSampler(8);
        using var entered = new ManualResetEventSlim();
        using var release = new ManualResetEventSlim(true);
        using var host = new GameHost(log, new RendererSettings(2, 1, RendererSettings.DefaultUploadBytesPerFrame), 8, 8);
        var probe = new Probe(entered, release);
        host.StartSimulation(1, 1, 1, jobs => Build(log, metrics, jobs, new Gate { Hold = false }, probe), new Clock());

        Assert.That(Assert.Throws<ArgumentOutOfRangeException>(() => host.QueueStep(ticks))!.Message,
            Does.Contain("at least one tick"));
    }

    [Test]
    public void StateHashAnswersTheBoundaryItWasAskedAtWithoutAdvancing()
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
        host.StartSimulation(1, 1, 1, jobs => Build(log, metrics, jobs, new Gate { Hold = false }, probe), clock);
        host.QueueSpeed(0);
        Applied(host, 0, 0);
        host.QueueStep(3);
        Stepped(host, 3);

        host.QueueStateHash();
        long tick = -1;
        ulong hash = 0;
        Assert.That(SpinWait.SpinUntil(() => host.TryReadStateHash(out tick, out hash), 60_000), Is.True);

        Assert.Multiple(() =>
        {
            Assert.That(tick, Is.EqualTo(3));
            // Read once, like every other answer the simulation publishes.
            Assert.That(host.TryReadStateHash(out _, out _), Is.False);
        });
        host.QueueSpeed(0);
        Applied(host, 0, 3);
        host.Dispose();
        Assert.Multiple(() =>
        {
            Assert.That(probe.Count, Is.EqualTo(3));
            Assert.That(hash, Is.EqualTo(world!.StateHashNow()));
        });
    }
}
