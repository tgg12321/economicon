// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;
using Economicon.Core;
using Economicon.Platform;
using Economicon.Render;
using Economicon.Sim;
using Microsoft.Extensions.Logging;
using NUnit.Framework;

namespace Economicon.Host.Tests;

public partial class GameHostTests
{
    [Test]
    public void MappedOrder()
    {
        using var log = new JsonLinesLog(Stream.Null, 0, LogLevel.Information);
        using var metrics = new MetricSampler(8);
        using var entered = new ManualResetEventSlim();
        using var release = new ManualResetEventSlim(true);
        using var host = new GameHost(log, new RendererSettings(2, 1, RendererSettings.DefaultUploadBytesPerFrame), 8, 8);
        var probe = new Probe(entered, release);
        var gate = new Gate { Hold = false };
        using var packs = PackSet.Open([Path.Combine(AppContext.BaseDirectory, "bindings")]);
        var load = ContentLoad.Of(packs, ModuleDefTypes.Of(probe), new RuleValueCatalogue([]), host.Bindings.Load);
        Assert.That(load.Errors, Is.Empty);
        var clock = new Clock();
        host.StartSimulation(1, 1, 1, jobs => Build(log, metrics, jobs, gate, probe), clock, playerSlot: 1);
        host.Commands.Add(new NamespacedId("testpack.bindings:fire"), probe.Id, writer => writer.WriteByte(61));
        host.Injection.PressKey(Key.Space);
        Draw(host);
        long target = -1;
        Assert.That(SpinWait.SpinUntil(() => host.TryReadTarget(out target), 2000), Is.True, "Missing press receipt");
        Assert.That(gate.Order![^1], Is.EqualTo(61));
    }
}
