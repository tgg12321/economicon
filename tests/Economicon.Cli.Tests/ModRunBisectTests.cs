// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Persistence;
using Economicon.Sim;
using NUnit.Framework;
using TestMod;

namespace Economicon.Cli.Tests;

/// <summary>
/// A bisect of two runs of the stand-in mod's world, in process and through the public API alone: two
/// recordings of the same mod, one of which a pack outside the mod took an order off the bench in at one
/// tick, compared as <c>econ bisect</c> compares two recordings of a scenario. What the engine names in the
/// report is the mod's own: the tick the runs part ways at and the mod's component, under the ID the mod
/// registered it with.
/// </summary>
[TestFixture]
internal sealed class ModRunBisectTests
{
    // Long enough that the runs hold several checkpoints after they part ways, which is what a bisect
    // narrows; the mod's bench places three orders a tick and takes each off two ticks later throughout.
    private const int Ticks = 6;

    // The order is lost before the bench has any order old enough for the mod's own system to take off, so
    // the only entity either run removes that tick is the one this pack took.
    private const long TheLostTick = 1;

    private static readonly StateLimits Limits = StateLimits.Of(defaultPageSize: 20, largestPageSize: 100);

    // Taking an entity out of the world also changes the engine's own store of live entity IDs, so a bisect
    // of these two runs names it beside the mod's: both stores really do differ from that tick on.
    private static readonly NamespacedId TheEnginesEntityIds = new("engine:entity-ids");

    [Test]
    public void Between_TwoModRunsOneOfWhichLostAnOrder_ReportsThatTickAndTheModsStore()
    {
        var kept = TheRunOf(lost: null);
        var lostOne = TheRunOf(lost: new LostOrderModule(TheLostTick));
        using var keptHost = new PlaybackHost();
        using var lostHost = new PlaybackHost();

        var diverged = RunDivergence.Between(
            kept,
            lostOne,
            TheModAndThePackBesideIt,
            keptHost.Services,
            lostHost.Services,
            StatePage.Of(Limits, from: 0, limit: null));

        Assert.Multiple(() =>
        {
            Assert.That(diverged.Tick, Is.EqualTo(TheLostTick));
            Assert.That(diverged.Stores, Does.Contain(OrdersModule.OrderId), "the mod's own store is named");
            Assert.That(
                diverged.Stores,
                Is.EqualTo(new[] { TheEnginesEntityIds, OrdersModule.OrderId }),
                "and nothing else differs");
            Assert.That(diverged.ReSimulations, Is.EqualTo(2));
        });
    }

    // The catalog a host hands a playback: the mod's own modules under the IDs they registered, and the pack
    // the planted run was recorded beside, which only that run's module list names.
    private static IModule? TheModAndThePackBesideIt(NamespacedId id) =>
        TheCatalog().FirstOrDefault(module => module.Id == id);

    private static IModule[] TheCatalog() =>
    [
        new DispatchModule(),
        new OrdersModule(),
        new FloorModule(),
        new StockroomModule(),
        new InspectionModule(8),
        new LostOrderModule(TheLostTick),
    ];

    // A run of the mod's world as a host records one: every tick's hash, which is what a bisect's trails are.
    private static Replay TheRunOf(IModule? lost)
    {
        using var mod = new ModWorld(alsoLoading: lost);
        using var written = new MemoryStream();
        using (var replay = new ReplayWriter(
            written, mod.Inputs, ModulesOf(mod), [DispatchModule.Dispatch], commandLogCopy: null))
        {
            for (var tick = 0; tick < Ticks; tick++)
            {
                mod.World.Advance();
                replay.Checkpoint(tick, mod.World.FinalStateHash());
            }
        }

        using var read = new MemoryStream(written.ToArray());
        return Replay.ReadFrom(read, new ReplayReadLimits());
    }

    private static ReplayModule[] ModulesOf(ModWorld mod) =>
        [.. mod.Modules.Select(module => new ReplayModule(module.Id, module.Version))];
}
