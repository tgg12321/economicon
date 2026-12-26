// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Render;
using Economicon.Sim;
using Microsoft.Extensions.Logging;
using NUnit.Framework;

namespace Economicon.Host.Tests;

public partial class GameHostTests
{
    private const int DialCount = 4;

    // The whole hand-over, end to end: a simulation on its own thread publishes a tick, the frame takes the
    // newest publication there is and fills a view model's list from it, and the rows report what moved. The
    // simulation runs on past the first frame, so the second frame skips the ticks between the two.
    [Test]
    public void BoundRowsShowTheNewestPublicationAndReportOnlyTheRowsThatMoved()
    {
        using var log = new JsonLinesLog(Stream.Null, 0, LogLevel.Information);
        using var metrics = new MetricSampler(8);
        using var entered = new ManualResetEventSlim();
        using var release = new ManualResetEventSlim();
        using var host = new GameHost(log, new RendererSettings(2, 1, RendererSettings.DefaultUploadBytesPerFrame), 8, 8);
        var transport = new Gate { Hold = false };
        var probe = new Probe(entered, release) { HoldFrom = 1 };
        var id = new NamespacedId("test:dial-view");
        var store = new NamespacedId("test:dials");
        probe.Publish = builder =>
        {
            var dials = builder.AddTableStore(store, DialCount, typeof(long), typeof(Fixed64));
            builder.AddSystem(
                new SystemDeclaration(new NamespacedId("test:dial"), SystemPhase.Update, new TurnTheDials(dials))
                {
                    Writes = [store],
                });
            builder.AddPublication(
                new PublicationDeclaration(id, new PublishedColumn(store, 0), new PublishedColumn(store, 1))
                {
                    Reads = [store],
                });
        };
        var buffer = new PublicationHandover<Dial>(3, DialCount);
        var publication = new Publication<Dial>(buffer, new DialRows());
        var view = new DialView();
        var shown = -1L;
        probe.Connect = world => host.OpenView(id, buffer,
            () => world.Subscribe(id, publication),
            () => world.Unsubscribe(id),
            (_, lease) =>
            {
                if (lease.Rows.IsEmpty)
                {
                    return;
                }

                shown = lease.Tick;
                view.Dials.Take(lease.Rows);
            });
        host.StartSimulation(2, 1, 4, jobs => Build(log, metrics, jobs, transport, probe));
        Assert.That(entered.Wait(60_000), Is.True, "the simulation reached the tick it is held at");
        Draw(host);
        Assert.Multiple(() =>
        {
            Assert.That(shown, Is.Zero, "the frame took the only tick published so far");
            Assert.That(view.Dials.RowCount, Is.EqualTo(DialCount));
            Assert.That(view.Dials.Whole(0, 0), Is.EqualTo(1), "each row carries the dial it came from");
            Assert.That(view.Dials.Whole(3, 0), Is.EqualTo(4));
            Assert.That(view.Dials.FixedPoint(0, 1), Is.EqualTo(Fixed64.FromRaw(Still)));
            Assert.That(view.Dials.FixedPoint(1, 1), Is.EqualTo(Fixed64.FromRaw(1)), "dial 1 at tick 0");
            Assert.That(view.Dials.ChangeCountOf(0), Is.Not.Zero, "every row is new on the first frame");
            Assert.That(view.Dials.ChangeCountOf(3), Is.Not.Zero);
        });
        var still = view.Dials.ChangeCountOf(0);
        var moved = view.Dials.ChangeCountOf(1);

        release.Set();
        Assert.That(SpinWait.SpinUntil(() => host.Tick >= 4, 60_000), Is.True, "the simulation ran on");
        host.NextFrame(default);

        Assert.Multiple(() =>
        {
            Assert.That(shown, Is.GreaterThan(0), "the frame took a publication of a later tick");
            Assert.That(view.Dials.FixedPoint(1, 1), Is.EqualTo(Fixed64.FromRaw(shown * Turn + 1)),
                "the values are the ones that tick published, not those of a tick in between");
            Assert.That(view.Dials.FixedPoint(3, 1), Is.EqualTo(Fixed64.FromRaw(shown * Turn + 3)));
            Assert.That(view.Dials.ChangeCountOf(0), Is.EqualTo(still), "dial 0 never moved");
            Assert.That(view.Dials.ChangeCountOf(1), Is.Not.EqualTo(moved), "dial 1 moved every tick");
        });
        host.Dispose();
        Assert.That(buffer.ReaderWaits + buffer.SimWaits, Is.Zero, "neither side ever waited for the other");
    }

    // Dial 0 is pinned so a row that stands still is told from one that moves; the rest turn every tick.
    private const long Still = 100;
    private const long Turn = 10;

    private sealed class TurnTheDials(TableStore dials) : ISystem
    {
        public void Run(in SystemContext context)
        {
            var sensors = dials.Write<long>(0);
            var pressures = dials.Write<Fixed64>(1);
            for (var row = 0; row < sensors.Length; row++)
            {
                sensors[row] = row + 1;
                pressures[row] = Fixed64.FromRaw(row == 0 ? Still : (context.Tick * Turn) + row);
            }
        }
    }

    private sealed class DialRows : IPublicationWriter<Dial>
    {
        public void Write(int column, ReadOnlySpan<long> values, Span<Dial> rows)
        {
            for (var row = 0; row < values.Length; row++)
            {
                rows[row].Sensor = values[row];
            }
        }

        public void Write(int column, ReadOnlySpan<Fixed64> values, Span<Dial> rows)
        {
            for (var row = 0; row < values.Length; row++)
            {
                rows[row].Pressure = values[row];
            }
        }

        public void Write(ReadOnlySpan<EntityId> ids, Span<Dial> rows) => throw new NotSupportedException();
    }
}
