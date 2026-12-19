// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;
using Economicon.Core;
using NUnit.Framework;
using SampleBasePack;

namespace Economicon.Sim.Tests;

/// <summary>
/// What the sample base pack's own rules leave in a running world when no pack comes after it: the rate its
/// defs write, the formula one of them carries, and the two columns a load with no modifier and no effect
/// leaves untouched (goal.md, "Data mod"). This is the half of the pair that stands still - what a pack
/// loaded over this one changes is in a file of its own, which this one may not name.
/// </summary>
public class SampleRulesTests
{
    // What each thing's def writes as its count, which is the stock the world starts the tick with.
    private static readonly long[] TheCountsTheDefsWrite = [1, 2];

    private static readonly Fixed64 Half = Fixed64.FromRaw(1L << 31);

    private static readonly Fixed64 OneAndAHalf = Fixed64.FromRaw(3L << 31);

    private WorldHost _host = null!;

    private TableStore _things = null!;

    [OneTimeSetUp]
    public void RunTheRulesOfThePackAlone()
    {
        _host = SampleContent.HostOf(BasePack.Folder);
        var world = _host.Build([new SampleModule()]);
        world.Advance();
        _things = (TableStore)world.GetStore(SampleModule.Things);
    }

    [OneTimeTearDown]
    public void CloseTheWorld() => _host.Dispose();

    // The bug this catches: the store the pack's module binds its rule values to holding something other than
    // what the pack's files write, which would make every reading below mean nothing.
    [Test]
    public void Advance_OfAWorldOfThePackAlone_HoldsTheRateEveryThingsFileWrites()
    {
        Assert.That(
            _things.Read<Fixed64>(SampleModule.RateColumn).ToArray(), Is.EqualTo(new[] { Half, OneAndAHalf }));
    }

    // The bug this catches: a def's own formula not being evaluated at all, or being evaluated over another
    // def's row, which a world of two rows would otherwise hide.
    [Test]
    public void Advance_OfAWorldOfThePackAlone_EvaluatesEachThingsOwnFormulaOverItsOwnRow()
    {
        Assert.That(
            _things.Read<Fixed64>(SampleModule.OutputColumn).ToArray(),
            Is.EqualTo(new[] { (Half * Fixed64.FromRaw(2L << 32)) + DMath.Sqrt(Half), default(Fixed64) }),
            "the first thing's formula over its own rate, and nothing for the thing that writes none");
    }

    // The bug this catches: a world with no modifier in its load combining something into the value anyway,
    // which would leave every reading of a modified value meaningless.
    [Test]
    public void Advance_OfAWorldOfThePackAlone_LeavesTheRateAsItIsWhereNoModifierIsLoaded()
    {
        Assert.That(
            _things.Read<Fixed64>(SampleModule.AdjustedColumn).ToArray(),
            Is.EqualTo(new[] { Half, OneAndAHalf }),
            "the rate itself, because the pack alone carries no modifier on it");
    }

    // The bug this catches: an effect reaching a value nothing in the load writes, which would overwrite the
    // stock the defs filled with whatever the rule machinery left behind.
    [Test]
    public void Advance_OfAWorldOfThePackAlone_LeavesTheStockTheDefsWroteWhereNoEffectIsLoaded()
    {
        Assert.That(_things.Read<long>(SampleModule.StockColumn).ToArray(), Is.EqualTo(TheCountsTheDefsWrite));
    }

    // The bug this catches: the pack's module leaving the reference field of its defs out of state, so that
    // nothing a save of this world holds would have to be put on another run's numbering at all.
    [Test]
    public void Advance_OfAWorldOfThePackAlone_StocksTheReferenceEachThingsFileWrites()
    {
        Assert.That(
            _things.Read<ContentRef>(SampleModule.NeedsColumn).ToArray(),
            Is.EqualTo(new[]
            {
                SampleContent.ReferenceTo(_host.Defs, BasePack.SecondThing),
                SampleContent.ReferenceTo(_host.Defs, BasePack.FirstThing),
            }),
            "each thing's row holds the def its own file says it needs");
    }
}
