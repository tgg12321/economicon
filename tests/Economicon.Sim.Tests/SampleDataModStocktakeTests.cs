// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using SampleBasePack;
using NUnit.Framework;

namespace Economicon.Sim.Tests;

/// <summary>
/// Every change the sample data mod makes, seen where it has to be seen: in a running world, read by a
/// system of that world out of the one database its host handed it (goal.md, "Data mod"). The world is built
/// from the sample base pack with the mod loaded after it, and a module takes stock of the defs the mod
/// touched, so what a modder did reaches a world's own state and not only the load that read his files. The
/// base pack on its own is in <see cref="SampleStocktakeTests"/>, which may not name a mod.
/// </summary>
public class SampleDataModStocktakeTests
{
    private static readonly NamespacedId Added = new("sample.mod:thing-added");

    private static readonly NamespacedId Replaced = new("sample:thing-swap");

    private static readonly NamespacedId Patched = new("sample:thing-001");

    private static readonly NamespacedId Removed = new("sample:thing-spare");

    private static readonly NamespacedId PatchedParent = new("sample:thing-parent");

    private static readonly NamespacedId Heir = new("sample:thing-heir");

    private static readonly NamespacedId HasARateOfItsOwn = new("sample:thing-own");

    private static readonly NamespacedId[] WhatTheModTouched =
        [Added, Replaced, Patched, Removed, PatchedParent, Heir, HasARateOfItsOwn];

    private WorldHost _host = null!;

    private StocktakeModule _stocktake = null!;

    /// <summary>
    /// One world of the base pack with the mod over it, taken stock of once: every test below reads another
    /// part of the same stocktake, which is the one thing a world does with content.
    /// </summary>
    /// <summary>
    /// Where the mod's files are read from: it carries no code, so they are copied beside these tests rather
    /// than arriving through a project reference the way the pack it changes does.
    /// </summary>
    private static string Folder =>
        Path.Combine(AppContext.BaseDirectory, "samplepacks", "SampleDataMod", "pack");

    [OneTimeSetUp]
    public void TakeStockOfAWorldLoadedWithTheMod()
    {
        _host = new WorldHost { Defs = SampleContent.Of(BasePack.Folder, Folder) };
        _stocktake = new StocktakeModule(WhatTheModTouched);
        var world = _host.Build([_stocktake]);
        world.Advance();
    }

    [OneTimeTearDown]
    public void CloseTheWorld() => _host.Dispose();

    // The bug this catches: a world handed the database of a load that read a mod, and built from the defs
    // of the first pack that declared each of them, so nothing the mod did is in the world that runs.
    [Test]
    public void Advance_OfAWorldLoadedWithTheMod_ReadsTheDefTheModBringsIn()
    {
        Assert.Multiple(() =>
        {
            Assert.That(_stocktake.Holds(Added), Is.True, "the def the mod's own file writes");
            Assert.That(_stocktake.CountOf(Added), Is.EqualTo(2));
            Assert.That(_stocktake.RateOf(Added), Is.EqualTo(Fixed64.FromRaw(5L << 30)), "one and a quarter");
        });
    }

    // The bug this catches: a replace merged over the def that was there, which leaves the fields the
    // replacement did not write standing and so is a patch under another name.
    [Test]
    public void Advance_OfAWorldLoadedWithTheMod_ReadsTheReplacedDefWithOnlyTheReplacementsFields()
    {
        Assert.Multiple(() =>
        {
            Assert.That(_stocktake.CountOf(Replaced), Is.EqualTo(5), "the replacement's own number");
            Assert.That(_stocktake.RateOf(Replaced), Is.EqualTo(Fixed64.FromRaw(7L << 30)), "one and three quarters");
            Assert.That(
                _stocktake.HasNote(Replaced), Is.False,
                "the note written where the def was declared, which the replacement does not write");
        });
    }

    // The bug this catches: a patch taken for a replacement, which would leave the def holding the one field
    // the patch wrote and nothing else the pack it came from gave it.
    [Test]
    public void Advance_OfAWorldLoadedWithTheMod_ReadsThePatchedDefsOneFieldAndItsOtherValuesFromThePack()
    {
        Assert.Multiple(() =>
        {
            Assert.That(_stocktake.CountOf(Patched), Is.EqualTo(9), "the field the patch writes");
            Assert.That(
                _stocktake.RateOf(Patched), Is.EqualTo(Fixed64.FromRaw(1L << 31)),
                "the base pack's half, which the patch does not touch");
            Assert.That(_stocktake.HasNote(Patched), Is.True, "and the note the base pack wrote");
        });
    }

    // The bug this catches: a remove that only hides the def from the load's own listing, leaving a world
    // able to read a def a modder cut out of the game.
    [Test]
    public void Advance_OfAWorldLoadedWithTheMod_FindsNoDefWhereTheModRemovedOne()
    {
        Assert.That(_stocktake.Holds(Removed), Is.False);
    }

    // The bug this catches: a child bound against the parent as its own pack wrote it, so a later pack's
    // patch of the parent never reaches the defs that build on it.
    [Test]
    public void Advance_OfAWorldLoadedWithTheMod_ReadsThePatchedParentsRateOnTheChildThatLeavesItOut()
    {
        Assert.Multiple(() =>
        {
            Assert.That(
                _stocktake.RateOf(PatchedParent), Is.EqualTo(Fixed64.FromRaw(7L << 31)),
                "three and a half, the field the patch writes");
            Assert.That(_stocktake.RateOf(Heir), Is.EqualTo(_stocktake.RateOf(PatchedParent)));
        });
    }

    // The bug this catches: a parent's patched field pushed down onto every child, which would overwrite a
    // field a child wrote for itself.
    [Test]
    public void Advance_OfAWorldLoadedWithTheMod_LeavesTheChildThatWritesARateOfItsOwnWithThatRate()
    {
        Assert.That(
            _stocktake.RateOf(HasARateOfItsOwn), Is.EqualTo(Fixed64.FromRaw(5L << 31)), "two and a half");
    }
}
