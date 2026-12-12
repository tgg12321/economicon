// SPDX-License-Identifier: AGPL-3.0-only

using System.Buffers;
using Economicon.Core;
using NUnit.Framework;

namespace Economicon.Sim.Tests;

/// <summary>
/// A world's tunables live in a table store of the engine's own, so a snapshot keeps their values and a
/// loaded world reads back the values the saved world was set to (work/m2-snapshots/progress.md, T3).
/// </summary>
public class TunablesStoreReadBackTests
{
    private const long NewRate = 5;

    private static readonly NamespacedId Store = new(Tunables.Store);

    [Test]
    public void ReadBytes_OfASetWorldsTunablesStore_GivesTheLoadedWorldTheValuesThatWereSet()
    {
        using var host = new WorldHost();
        using var loadedHost = new WorldHost();
        var saved = host.Build([new TunablesModule(withASystem: false)]);
        var loadedModule = new TunablesModule(withASystem: false);
        var loaded = loadedHost.Build([loadedModule]);
        SetTheRate(saved, NewRate);

        TunablesOf(loaded).ReadBytes(BytesOf(saved));

        Assert.That(loadedModule.RateOfTheWorld!.Value, Is.EqualTo(NewRate));
        Assert.That(loaded.GetStore(Store).Hash(), Is.EqualTo(saved.GetStore(Store).Hash()));
    }

    // The bug this catches: a loaded world whose tunable rows are not the saved world's, so a value lands on
    // the wrong tunable. The rows are in ordinal ID order whatever order the modules registered in, so the
    // two worlds agree however their packs were loaded.
    [Test]
    public void ReadBytes_OfTheTunablesStoreOfAWorldWhoseModulesRegisteredInAnotherOrder_GivesTheSameValues()
    {
        using var host = new WorldHost();
        using var loadedHost = new WorldHost();
        var saved = host.Build([new TunablesModule(withASystem: false), new TunableClaimModule()]);
        var loadedModule = new TunablesModule(withASystem: false);
        var loaded = loadedHost.Build([new TunableClaimModule(), loadedModule]);
        SetTheRate(saved, NewRate);

        TunablesOf(loaded).ReadBytes(BytesOf(saved));

        Assert.That(loadedModule.RateOfTheWorld!.Value, Is.EqualTo(NewRate));
        Assert.That(loaded.GetStore(Store).Hash(), Is.EqualTo(saved.GetStore(Store).Hash()));
    }

    private static void SetTheRate(World world, long rate)
    {
        world.Submit(
            new NamespacedId(Tunables.CommandType),
            playerSlot: 0,
            targetTick: 0,
            sequence: 0,
            SetTunable.Of(new NamespacedId(TunablesModule.Rate), rate),
            SetTunable.Write);
        world.Advance();
    }

    private static TableStore TunablesOf(World world) => (TableStore)world.GetStore(Store);

    private static byte[] BytesOf(World world)
    {
        var writer = new ArrayBufferWriter<byte>();
        world.GetStore(Store).WriteBytes(writer);
        return writer.WrittenSpan.ToArray();
    }
}
