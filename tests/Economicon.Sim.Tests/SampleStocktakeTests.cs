// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using NUnit.Framework;

namespace Economicon.Sim.Tests;

/// <summary>
/// What a world reads of the sample base pack's own defs when nothing comes after it: the values its files
/// write, and the rate a def that leaves the field out takes from the def above it (goal.md, "Data mod").
/// This is the half of the pair that stands still - the other half, the same pack with a pack over it, is in
/// a file of that pack's own, which this one may not name.
/// </summary>
public class SampleStocktakeTests
{
    private static readonly NamespacedId Declared = new("sample:thing-001");

    private static readonly NamespacedId BroughtWholeLater = new("sample:thing-swap");

    private static readonly NamespacedId NothingRefersTo = new("sample:thing-spare");

    private static readonly NamespacedId Parent = new("sample:thing-parent");

    private static readonly NamespacedId Heir = new("sample:thing-heir");

    private static readonly NamespacedId HasARateOfItsOwn = new("sample:thing-own");

    private static readonly NamespacedId[] TheThingsOfThePack =
        [Declared, BroughtWholeLater, NothingRefersTo, Parent, Heir, HasARateOfItsOwn];

    private WorldHost _host = null!;

    private StocktakeModule _stocktake = null!;

    [OneTimeSetUp]
    public void TakeStockOfAWorldOfThePackAlone()
    {
        _host = new WorldHost { Defs = SampleContent.Loaded() };
        _stocktake = new StocktakeModule(TheThingsOfThePack);
        var world = _host.Build([_stocktake]);
        world.Advance();
    }

    [OneTimeTearDown]
    public void CloseTheWorld() => _host.Dispose();

    // The bug this catches: a world reading defs that were changed by something, where nothing came after
    // the pack at all, which would make the pair's other half prove nothing.
    [Test]
    public void Advance_OfAWorldOfThePackAlone_ReadsEveryThingAsThePacksOwnFilesWriteIt()
    {
        Assert.Multiple(() =>
        {
            Assert.That(_stocktake.CountOf(Declared), Is.EqualTo(1));
            Assert.That(_stocktake.CountOf(BroughtWholeLater), Is.EqualTo(3));
            Assert.That(
                _stocktake.HasNote(BroughtWholeLater), Is.True,
                "the note written where that def was declared");
            Assert.That(_stocktake.Holds(NothingRefersTo), Is.True, "the def nothing else refers to");
        });
    }

    // The bug this catches: a child read with the field it leaves out standing empty rather than holding
    // what the def above it says, which would make the same reading under a later pack mean nothing.
    [Test]
    public void Advance_OfAWorldOfThePackAlone_ReadsTheParentsRateOnTheChildThatLeavesItOut()
    {
        Assert.Multiple(() =>
        {
            Assert.That(
                _stocktake.RateOf(Parent), Is.EqualTo(Fixed64.FromRaw(3L << 30)), "three quarters");
            Assert.That(_stocktake.RateOf(Heir), Is.EqualTo(_stocktake.RateOf(Parent)));
            Assert.That(
                _stocktake.RateOf(HasARateOfItsOwn), Is.EqualTo(Fixed64.FromRaw(5L << 31)), "two and a half");
        });
    }
}
