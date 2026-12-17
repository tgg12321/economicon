// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;
using Economicon.Core;
using NUnit.Framework;

namespace Economicon.Sim.Tests;

/// <summary>
/// A world says which of its stores hold decimal numbers, so a host can tell a single-machine world from one
/// whose results hold on every machine before it runs a tick (work/m2-tier-a-stores/goal.md, "The world knows
/// it is single-machine").
/// </summary>
public class WorldDecimalStoreTests
{
    private static readonly NamespacedId Drift = new("a:drift");
    private static readonly NamespacedId Stock = new("a:stock");
    private static readonly NamespacedId Rate = new("a:rate");
    private static readonly NamespacedId NarrowRate = new("a:narrow-rate");
    private static readonly NamespacedId Tons = new("a:tons");

    /// <summary>
    /// Catches a read that misses a kind of decimal state or lists it in registration order: a host that
    /// trusted it would run a single-machine world as a lockstep one, and two hosts that listed the same
    /// stores in different orders would refuse to agree on what a world is.
    /// </summary>
    [Test]
    public void StoresOfDecimalNumbers_OfAWorldOfDecimalTablesAndComponents_ListsThemInOrdinalIdOrder()
    {
        using var host = new WorldHost();

        var world = host.Build([new RegisteringModule("a:mod", builder =>
        {
            builder.AddTableStore(Stock, 1, typeof(long));
            builder.AddTableStore(Drift, 1, typeof(long), typeof(double));
            builder.AddComponent<long>(Tons);
            builder.AddComponent<float>(NarrowRate);
            builder.AddComponent<double>(Rate);
        })]);

        Assert.That(world.StoresOfDecimalNumbers.ToArray(), Is.EqualTo(new[] { Drift, NarrowRate, Rate }));
    }

    /// <summary>
    /// Catches a read that calls any store decimal, which would have a host refuse every world as
    /// single-machine.
    /// </summary>
    [Test]
    public void StoresOfDecimalNumbers_OfAWorldOfWholeNumbersOnly_IsEmpty()
    {
        using var host = new WorldHost();

        var world = host.Build([new RegisteringModule("a:mod", builder =>
        {
            builder.AddTableStore(Stock, 1, typeof(long), typeof(Fixed64), typeof(ContentRef));
            builder.AddComponent<long>(Tons);
        })]);

        Assert.That(world.StoresOfDecimalNumbers.ToArray(), Is.Empty);
    }
}
