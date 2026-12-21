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
        var fail = false;
        host.OpenView(id, fast, () => { }, () => { }, (_, lease) =>
        {
            saved = lease;
            sample = (lease.Tick, lease.Rows.IsEmpty ? -1 : lease.Rows[0], lease.PreviousTick,
                lease.Previous.IsEmpty ? -1 : lease.Previous[0], lease.CanInterpolate);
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
        host.NextFrame(default);
        Assert.That(sample, Is.EqualTo((2L, 12L, 1L, 11L, true)));
        using var json = JsonDocument.Parse(host.Report.ToJson());
        var ticks = json.RootElement.GetProperty("publicationTicks");
        Assert.That(ticks.GetProperty("test:fast").GetInt64(), Is.EqualTo(2));
        Assert.That(ticks.GetProperty("test:slow").GetInt64(), Is.Zero);
        Assert.That(json.RootElement.GetProperty("publicationTick").ValueKind, Is.EqualTo(JsonValueKind.Null));
        Publish(fast, 5);
        fail = true;
        Assert.Throws<InvalidOperationException>(() => host.NextFrame(default));
        Assert.That(sample, Is.EqualTo((5L, 15L, 2L, 12L, false)));
        Assert.Throws<InvalidOperationException>(() => _ = saved.Rows.Length);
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
}
