// SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using System.Text.Json;
using Economicon.Core;
using Economicon.Render;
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

    // Small enough that a page of the probe world's ID table is a few hundred bytes, which is what the
    // answer buffer these tests start the host with is sized against.
    private static StatePage ThePage(int limit) => StatePage.Of(StateLimits.Of(4, 64), from: 0, limit);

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
    private sealed class StateReads(Func<World> world)
    {
        internal int Thread;
        internal int Reads;

        internal void Write(StateQuery query, StatePage page, Stream output)
        {
            Thread = Environment.CurrentManagedThreadId;
            Reads++;
            WorldStateJson.Write(world(), query, page, output);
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
        var reads = new StateReads(() => world!);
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
}
