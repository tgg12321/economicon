// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using NUnit.Framework;
using SampleBasePack;
using SampleThing = SampleBasePack.ThingDef;

namespace Economicon.Content.Tests;

/// <summary>
/// The sample data mod: a pack of files alone, depending on the sample base pack, which brings a def of its
/// own in, replaces one of the base pack's whole, writes one field of another, takes one away, and writes a
/// field of the def two others build on. Everything here goes through the two public calls a game makes -
/// <see cref="PackSet.Open"/> and <see cref="DefSet.Of(ContentLookup, DefTypeRegistry)"/> - with the mod
/// handed in as one source among the others and no code of its own (goal.md, "Sample data mod").
/// </summary>
public class SampleDataModTests
{
    private const string ModPack = "sample.mod";

    private const string Changes = "defs/changes.json";

    private const string BasePacksThings = "defs/things.json";

    private const string BasePacksVariants = "defs/variants.json";

    private static readonly long[] TheStepsOfTheReplacedDef = [5];

    private static readonly long[] TheBasePacksStepsOfThePatchedDef = [1, 2, 3];

    internal static readonly string[] WhatTheSetLeaves =
    [
        "sample:group-001", "sample:thing-001", "sample:thing-002", "sample:thing-parent", "sample:thing-heir",
        "sample:thing-own", "sample:world", "sample:autosave-fill-step-default", "sample.mod:thing-added",
        "sample.mod:thing-gated", "sample:thing-swap",
    ];

    [Test]
    public void Of_TheBasePackAndTheDataMod_LoadWithNoFaultAndLeaveTheDefsTheModDecided()
    {
        var defs = Loaded();

        Assert.That(defs.Errors, Is.Empty, Faults(defs));
        Assert.Multiple(() =>
        {
            Assert.That(defs.Ok, Is.True);
            Assert.That(
                defs.Defs.Select(def => def.Id.ToString()),
                Is.EqualTo(WhatTheSetLeaves),
                "each def where the pack that last declared it put it");
        });
    }

    // The load order comes off the mod's manifest and not off the order a host happens to hand the packs in
    // (goal.md, "Sample data mod"): handed in first, the mod still acts on the defs the base pack left.
    [Test]
    public void Of_TheDataModHandedInBeforeThePackItDependsOn_LoadsAfterItAllTheSame()
    {
        var handedInFirst = Loaded(modFirst: true);

        Assert.That(handedInFirst.Errors, Is.Empty, Faults(handedInFirst));
        Assert.That(
            handedInFirst.Defs.Select(def => def.Id.ToString()),
            Is.EqualTo(WhatTheSetLeaves));
    }

    [Test]
    public void Of_TheDefTheModBringsIn_HasEveryFieldFromTheModsOwnFile()
    {
        var added = Named("sample.mod:thing-added");

        var thing = (SampleThing)added.Value;
        Assert.Multiple(() =>
        {
            Assert.That(thing.Count, Is.EqualTo(2));
            Assert.That(thing.Rate, Is.EqualTo(Fixed64.FromRaw(5L << 30)), "one and a quarter");
            Assert.That(thing.Enabled, Is.True);
            Assert.That(thing.Measure.Limit, Is.EqualTo(3));
            Assert.That(added.Where.Pack, Is.EqualTo(ModPack));
            Assert.That(added.WhereOf("count")?.Pack, Is.EqualTo(ModPack));
            Assert.That(added.WhereOf("count")?.Path, Is.EqualTo(Changes));
        });
    }

    // A replace brings the def whole, so what the base pack wrote for it is gone rather than merged: the
    // def that comes out is the mod's, field for field and place for place.
    [Test]
    public void Of_TheDefTheModReplaces_HasTheModsFieldsAndNoneOfThoseItReplaced()
    {
        var replaced = Named("sample:thing-swap");

        var thing = (SampleThing)replaced.Value;
        Assert.Multiple(() =>
        {
            Assert.That(thing.Count, Is.EqualTo(5), "the mod's, where the base pack wrote three");
            Assert.That(thing.Steps, Is.EqualTo(TheStepsOfTheReplacedDef));
            Assert.That(thing.Note, Is.Null, "the note the base pack wrote is not kept");
            Assert.That(replaced.Where.Pack, Is.EqualTo(ModPack));
            Assert.That(replaced.WhereOf("count")?.Pack, Is.EqualTo(ModPack));
            Assert.That(replaced.WhereOf("measure.limit")?.Path, Is.EqualTo(Changes));
        });
    }

    [Test]
    public void Of_TheDefTheModPatches_HasThePatchedFieldAndKeepsEveryFieldThePatchLeftAlone()
    {
        var patched = Named("sample:thing-001");

        var thing = (SampleThing)patched.Value;
        Assert.Multiple(() =>
        {
            Assert.That(thing.Count, Is.EqualTo(9), "the mod's");
            Assert.That(thing.Rate, Is.EqualTo(Fixed64.FromRaw(1L << 31)), "the base pack's half");
            Assert.That(thing.Label, Is.EqualTo("thing one"), "the base pack's");
            Assert.That(thing.Steps, Is.EqualTo(TheBasePacksStepsOfThePatchedDef), "the base pack's");
            Assert.That(thing.Measure.Limit, Is.EqualTo(4), "the base pack's, nested record and all");
            Assert.That(thing.Note, Is.EqualTo("a thing that leaves nothing out"), "the base pack's");
            Assert.That(patched.WhereOf("count")?.Pack, Is.EqualTo(ModPack), "the patch wrote it");
            Assert.That(patched.WhereOf("count")?.Path, Is.EqualTo(Changes));
            Assert.That(patched.WhereOf("rate")?.Pack, Is.EqualTo("sample"), "the base pack wrote it");
            Assert.That(patched.WhereOf("rate")?.Path, Is.EqualTo(BasePacksThings));
        });
    }

    [Test]
    public void Of_TheDefTheModRemoves_IsNotInTheResult()
    {
        var defs = Loaded();

        Assert.That(defs.Errors, Is.Empty, Faults(defs));
        Assert.That(
            defs.Defs.Select(def => def.Id.ToString()),
            Has.None.EqualTo("sample:thing-spare"));
    }

    // The mod writes a field of the def two others build on, and inheritance is resolved once every pack has
    // had its say (questions.md, A4), so the child that leaves that field out has the mod's value - and the
    // place it reads back is the mod's patch, not the file its parent is written in.
    [Test]
    public void Of_TheChildThatLeavesThePatchedFieldOut_HasTheModsValueAndTheModsPlace()
    {
        var heir = Named("sample:thing-heir");

        Assert.Multiple(() =>
        {
            Assert.That(((SampleThing)heir.Value).Rate, Is.EqualTo(Fixed64.FromRaw(7L << 31)), "three and a half");
            Assert.That(heir.WhereOf("rate")?.Pack, Is.EqualTo(ModPack));
            Assert.That(heir.WhereOf("rate")?.Path, Is.EqualTo(Changes));
            Assert.That(((SampleThing)heir.Value).Count, Is.EqualTo(4), "still its parent's");
            Assert.That(heir.WhereOf("count")?.Path, Is.EqualTo(BasePacksVariants));
        });
    }

    [Test]
    public void Of_TheChildThatWritesThePatchedFieldItself_KeepsItsOwnValueAndItsOwnPlace()
    {
        var own = Named("sample:thing-own");

        Assert.Multiple(() =>
        {
            Assert.That(((SampleThing)own.Value).Rate, Is.EqualTo(Fixed64.FromRaw(5L << 31)), "its own two and a half");
            Assert.That(own.WhereOf("rate")?.Pack, Is.EqualTo("sample"));
            Assert.That(own.WhereOf("rate")?.Path, Is.EqualTo(BasePacksVariants));
        });
    }

    /// <summary>
    /// Where the mod's files are: copied beside the tests, as the committed test packs are, so a load reads
    /// the same bytes on every machine from a path no checkout layout decides.
    /// </summary>
    internal static string Folder =>
        Path.Combine(AppContext.BaseDirectory, "samplepacks", "SampleDataMod", "pack");

    private static BoundDef Named(string id)
    {
        var defs = Loaded();
        Assert.That(defs.Errors, Is.Empty, Faults(defs));
        var found = defs.Defs.SingleOrDefault(
            def => string.Equals(def.Id.ToString(), id, StringComparison.Ordinal));
        Assert.That(found, Is.Not.Null, $"no def called '{id}' was bound");
        return found!;
    }

    /// <summary>
    /// The base pack and the mod, opened and bound through the two public calls a game makes, with the def
    /// types the base pack registers through the public registry.
    /// </summary>
    private static DefSet Loaded(bool modFirst = false)
    {
        var registry = new DefTypeRegistry();
        SamplePackTypes.Register(registry);
        using var packs = PackSet.Open(modFirst ? [Folder, BasePack.Folder] : [BasePack.Folder, Folder]);
        Assert.That(packs.Errors, Is.Empty, string.Join("; ", packs.Errors.Select(fault => fault.ToString())));
        return DefSet.Of(packs.Lookup, registry);
    }

    private static string Faults(DefSet defs) =>
        string.Join("; ", defs.Errors.Select(fault => fault.ToString()));
}
