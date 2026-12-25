// SPDX-License-Identifier: AGPL-3.0-only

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
    [Test]
    public void PublishedViewsKeepIndependentPairsAndExpireAfterDrawing()
    {
        using var log = new JsonLinesLog(Stream.Null, 0, LogLevel.Information);
        using var host = new GameHost(log, new RendererSettings(2, 1, RendererSettings.DefaultUploadBytesPerFrame), 8, 8);
        var fast = new PublicationHandover<long>(3, 1, true);
        var slow = new PublicationHandover<long>(3, 1, true);
        var id = new NamespacedId("test:fast");
        var other = new NamespacedId("test:slow");
        ViewLease<long> saved = default;
        var sample = (Tick: 0L, Value: 0L, Prior: 0L, Old: 0L, Blend: false);
        var prior = 0L;
        double midpoint = 0;
        var fail = false;
        var checkPriorDraw = false;
        void ReadSavedRows() => _ = saved.Rows.Length;
        host.OpenView(id, fast, () => { }, () => { }, (_, lease) =>
        {
            if (checkPriorDraw)
            {
                Assert.Throws<InvalidOperationException>(ReadSavedRows);
            }

            saved = lease;
            sample = (lease.Tick, lease.Rows.IsEmpty ? -1 : lease.Rows[0], lease.PreviousTick,
                lease.Previous.IsEmpty ? -1 : lease.Previous[0], lease.CanInterpolate);
            midpoint = lease.CanInterpolate ? (lease.Previous[0] + lease.Rows[0]) * 0.5 : sample.Value;
            if (fail)
            {
                throw new InvalidOperationException("draw");
            }
        }, interpolate: true);
        host.OpenView(other, slow, () => { }, () => { }, (_, lease) => prior = lease.PreviousTick);
        host.NextFrame(default);
        Assert.That(sample, Is.EqualTo((-1L, -1L, -1L, -1L, false)));
        Publish(fast, 0);
        Publish(slow, 0);
        host.NextFrame(default);
        Assert.That(sample, Is.EqualTo((0L, 10L, 0L, 10L, false)));
        Assert.That(prior, Is.EqualTo(-1));
        Publish(fast, 1);
        Publish(fast, 2);
        host.NextFrame(default);
        checkPriorDraw = true;
        host.NextFrame(default);
        checkPriorDraw = false;
        Assert.That(sample, Is.EqualTo((2L, 12L, 1L, 11L, true)));
        Assert.That(midpoint, Is.EqualTo(11.5));
        using var json = JsonDocument.Parse(host.Report.ToJson());
        var ticks = json.RootElement.GetProperty("publicationTicks");
        Assert.That(ticks.GetProperty("test:fast").GetInt64(), Is.EqualTo(2));
        Assert.That(ticks.GetProperty("test:slow").GetInt64(), Is.Zero);
        Assert.That(json.RootElement.GetProperty("publicationTick").ValueKind, Is.EqualTo(JsonValueKind.Null));
        Publish(fast, 5);
        fail = true;
        Assert.Throws<InvalidOperationException>(() => host.NextFrame(default));
        Assert.That(sample, Is.EqualTo((5L, 15L, 2L, 12L, false)));
        Assert.That(midpoint, Is.EqualTo(15));
        Assert.Throws<InvalidOperationException>(ReadSavedRows);
        fail = false;
        Assert.That(Allocation.Measure(10, 32, i =>
        {
            Publish(fast, i + 6);
            host.NextFrame(default);
        }), Is.Zero);
        host.CloseView(id);
        Assert.Throws<InvalidOperationException>(() =>
            host.OpenView(id, slow, () => { }, () => { }, (_, _) => { }));
        Assert.Throws<InvalidOperationException>(() =>
            host.OpenView(new NamespacedId("test:another"), fast, () => { }, () => { }, (_, _) => { }));
    }

    private static void Publish(PublicationHandover<long> buffer, long tick)
    {
        buffer.RowsToFill()[0] = 10 + tick;
        buffer.Publish(tick, 1);
    }

    [Test]
    public void PublishedViewsSubscribeOnOwnerWhileSecondTickIsHeld()
    {
        using var stream = new MemoryStream();
        using var log = new JsonLinesLog(stream, 0, LogLevel.Information);
        using var metrics = new MetricSampler(8);
        using var entered = new ManualResetEventSlim();
        using var release = new ManualResetEventSlim();
        using var host = new GameHost(log, new RendererSettings(2, 1, RendererSettings.DefaultUploadBytesPerFrame), 8, 8);
        var transport = new Gate { Hold = false };
        var probe = new Probe(entered, release) { HoldFrom = 1 };
        var id = new NamespacedId("test:published");
        var table = new NamespacedId("test:counts");
        probe.Publish = builder =>
        {
            builder.AddTableStore(table, 1, typeof(long));
            builder.AddPublication(new PublicationDeclaration(id, new PublishedColumn(table, 0)) { Reads = [table] });
        };
        var buffer = new PublicationHandover<long>(3, 1);
        var writer = new Counts();
        var publication = new Publication<long>(buffer, writer);
        long shown = -1;
        var owner = Environment.CurrentManagedThreadId;
        var closed = 0;
        probe.Connect = world => host.OpenView(id, buffer,
            () => world.Subscribe(id, publication),
            () =>
            {
                closed = Environment.CurrentManagedThreadId;
                world.Unsubscribe(id);
            },
            (_, lease) =>
            {
                shown = lease.Tick;
                Assert.That(lease.Rows.Length, Is.EqualTo(1));
            });
        host.StartSimulation(2, 1, 4, jobs => Build(log, metrics, jobs, transport, probe));
        try
        {
            Assert.That(entered.Wait(60_000), Is.True);
            Draw(host);
            Assert.That(shown, Is.Zero);
            TestContext.Out.WriteLine(host.Report.ToJson());
            Assert.That(host.CloseView(id), Is.True);
            Assert.That(closed, Is.EqualTo(owner));
        }
        finally
        {
            release.Set();
        }

        Assert.That(SpinWait.SpinUntil(() => host.Tick >= 4, 60_000), Is.True);
        host.Dispose();
        Assert.That(writer.Copies, Is.EqualTo(1));
        Assert.That(buffer.ReaderWaits + buffer.SimWaits, Is.Zero);
        log.Dispose();
        var messages = System.Text.Encoding.UTF8.GetString(stream.ToArray()).Split('\n', StringSplitOptions.RemoveEmptyEntries)
            .Select(line =>
            {
                using var entry = JsonDocument.Parse(line);
                return entry.RootElement.GetProperty("message").GetString();
            }).ToArray();
        Assert.That(messages, Does.Contain("Opened view test:published"));
        Assert.That(messages, Does.Contain("Closed view test:published"));
    }

    private sealed class Counts : IPublicationWriter<long>
    {
        internal int Copies;

        public void Write(int column, ReadOnlySpan<long> values, Span<long> rows)
        {
            Copies++;
            values.CopyTo(rows);
        }

        public void Write(int column, ReadOnlySpan<Fixed64> values, Span<long> rows) => throw new NotSupportedException();

        public void Write(ReadOnlySpan<EntityId> ids, Span<long> rows) => throw new NotSupportedException();
    }

}
