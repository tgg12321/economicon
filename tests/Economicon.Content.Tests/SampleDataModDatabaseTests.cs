// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using NUnit.Framework;
using SampleBasePack;
using SampleThing = SampleBasePack.ThingDef;

namespace Economicon.Content.Tests;

/// <summary>
/// The sample data mod again, this time through the whole load a game runs - <see cref="ContentLoad.Of"/> -
/// and read back out of the database the worlds read, by <c>pack:name</c> and by the dense ID a name resolves
/// to (goal.md, "In the database, and visible"). What the mod decided must be what a world finds, not only
/// what the bound set holds.
/// </summary>
public class SampleDataModDatabaseTests
{
    private const string Removed = "sample:thing-spare";

    private static readonly long[] TheStepsOfTheReplacedDef = [5];

    [Test]
    public void Of_TheBasePackAndTheDataMod_GiveEveryDefTheModLeavesASlotUnderItsOwnName()
    {
        var database = Database();

        Assert.Multiple(() =>
        {
            Assert.That(database.Count, Is.EqualTo(SampleDataModTests.WhatTheSetLeaves.Length));
            Assert.That(
                SampleDataModTests.WhatTheSetLeaves.Select(id => Slot(database, id)),
                Is.EquivalentTo(Enumerable.Range(0, SampleDataModTests.WhatTheSetLeaves.Length)),
                "a slot apiece, dense: the numbers run from nothing missing to nothing twice");
        });
    }

    // A def a pack took away is gone from the database as well: it has no slot at all rather than a slot
    // holding nothing, so nothing can read it by name or by number.
    [Test]
    public void Of_TheDefTheModRemoves_HasNoSlotAtAll()
    {
        var database = Database();

        Assert.Multiple(() =>
        {
            Assert.That(database.TryGetSlot(new NamespacedId(Removed), out var slot), Is.False);
            Assert.That(
                () => database.Get<SampleThing>(slot),
                Throws.InstanceOf<ArgumentOutOfRangeException>(),
                "the slot a failed lookup leaves is one no def has");
        });
    }

    [Test]
    public void Of_TheDefTheModBringsIn_ReadsBackFromTheDatabaseWithTheModsFields()
    {
        var added = Named("sample.mod:thing-added");

        Assert.Multiple(() =>
        {
            Assert.That(added.Count, Is.EqualTo(2));
            Assert.That(added.Rate, Is.EqualTo(Fixed64.FromRaw(5L << 30)), "one and a quarter");
            Assert.That(added.Measure.Limit, Is.EqualTo(3));
        });
    }

    [Test]
    public void Of_TheDefTheModReplaces_ReadsBackWithTheModsFieldsAndNoneOfThoseItReplaced()
    {
        var replaced = Named("sample:thing-swap");

        Assert.Multiple(() =>
        {
            Assert.That(replaced.Count, Is.EqualTo(5), "the mod's, where the base pack wrote three");
            Assert.That(replaced.Steps, Is.EqualTo(TheStepsOfTheReplacedDef));
            Assert.That(replaced.Note, Is.Null, "the note the base pack wrote is not kept");
        });
    }

    [Test]
    public void Of_TheDefTheModPatches_ReadsBackWithThePatchedFieldAndEveryFieldThePatchLeftAlone()
    {
        var patched = Named("sample:thing-001");

        Assert.Multiple(() =>
        {
            Assert.That(patched.Count, Is.EqualTo(9), "the mod's");
            Assert.That(patched.Rate, Is.EqualTo(Fixed64.FromRaw(1L << 31)), "the base pack's half");
            Assert.That(patched.Label, Is.EqualTo("thing one"), "the base pack's");
            Assert.That(patched.Note, Is.EqualTo("a thing that leaves nothing out"), "the base pack's");
        });
    }

    [Test]
    public void Of_TheChildThatLeavesThePatchedFieldOut_ReadsBackWithTheModsValue()
    {
        var heir = Named("sample:thing-heir");

        Assert.Multiple(() =>
        {
            Assert.That(heir.Rate, Is.EqualTo(Fixed64.FromRaw(7L << 31)), "three and a half");
            Assert.That(heir.Count, Is.EqualTo(4), "still its parent's");
        });
    }

    [Test]
    public void Of_TheChildThatWritesThePatchedFieldItself_ReadsBackWithItsOwnValue()
    {
        var own = Named("sample:thing-own");

        Assert.That(own.Rate, Is.EqualTo(Fixed64.FromRaw(5L << 31)), "its own two and a half");
    }

    // The mod's own def refers to a def of the pack it depends on by name, and the name was resolved to a
    // dense ID while the content loaded: what a world holds is the number, and the number reads back the
    // def the patch of that same load changed.
    [Test]
    public void Of_TheReferenceTheModsOwnDefHolds_ReadsBackThePatchedDefByItsDenseId()
    {
        var database = Database();
        var added = database.Get<SampleThing>(Slot(database, "sample.mod:thing-added"));

        var needed = database.Get<SampleThing>(added.Needs);

        Assert.Multiple(() =>
        {
            Assert.That(added.Needs.DenseId, Is.EqualTo(Slot(database, "sample:thing-001")));
            Assert.That(needed.Count, Is.EqualTo(9), "the def as the mod's patch left it");
        });
    }

    private static SampleThing Named(string id)
    {
        var database = Database();
        return database.Get<SampleThing>(Slot(database, id));
    }

    private static int Slot(DefDatabase database, string id)
    {
        Assert.That(database.TryGetSlot(new NamespacedId(id), out var slot), Is.True, $"no def called '{id}'");
        return slot;
    }

    /// <summary>
    /// The base pack and the mod, loaded through the one public call a game makes, with the def types the
    /// base pack registers through the public registry and no rule values: this content carries no rule that
    /// reads one.
    /// </summary>
    private static DefDatabase Database()
    {
        var registry = new DefTypeRegistry();
        SamplePackTypes.Register(registry);
        using var packs = PackSet.Open([BasePack.Folder, SampleDataModTests.Folder]);
        Assert.That(packs.Errors, Is.Empty, string.Join("; ", packs.Errors.Select(fault => fault.ToString())));
        var load = ContentLoad.Of(packs, registry, new RuleValueCatalogue([]));
        Assert.That(load.Errors, Is.Empty, string.Join("; ", load.Errors.Select(fault => fault.ToString())));
        return load.Database!;
    }
}
