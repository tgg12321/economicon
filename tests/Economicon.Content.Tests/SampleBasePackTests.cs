// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using NUnit.Framework;
using SampleBasePack;

namespace Economicon.Content.Tests;

/// <summary>
/// The sample base pack, loaded the way any pack is: opened through the one public call a mod's pack goes
/// through, its def types registered through the public registry, its files written in the layout a modder
/// writes, and every field kind the registry supports somewhere in it.
/// </summary>
public class SampleBasePackTests
{
    private static readonly long[] TheStepsOfThingOne = [1, 2, 3];
    private static readonly long[] TheLimitsOfTheGroup = [1, 2];
    private static readonly string[] TheLabelsOfTheGroup = ["one", "two"];
    private static readonly bool[] TheFlagsOfTheGroup = [true, false];
    private static readonly string[] TheMembersOfTheGroup = ["thing one", "thing two"];

    [Test]
    public void Register_TheSampleBasePack_RegistersItsDefTypesThroughThePublicCall()
    {
        var registry = new DefTypeRegistry();

        BasePack.Register(registry);

        Assert.That(() => registry.Add<SampleBasePack.ThingDef>(BasePack.ThingType, SampleDefs.Default),
            Throws.ArgumentException, "the pack's own type ID is taken, which is how we know it registered");
    }

    [Test]
    public void Load_TheSampleBasePack_HasNoFaultAndBindsEveryDefInIt()
    {
        var defs = Loaded();

        Assert.That(defs.Errors, Is.Empty, string.Join("; ", defs.Errors.Select(fault => fault.ToString())));
        Assert.Multiple(() =>
        {
            Assert.That(defs.Ok, Is.True);
            Assert.That(defs.Defs, Has.Length.EqualTo(3), "two things and one group");
            Assert.That(defs.Defs.Select(def => def.Where.Pack), Is.All.EqualTo("sample"));
        });
    }

    [Test]
    public void Load_TheSampleThingThatWritesEveryFieldKind_HasTheValueWrittenForEachOfThem()
    {
        var defs = Loaded();
        var database = DefDatabase.Of(defs.Defs, defs.Slots);

        var things = ThingsOf(defs);
        var thing = things[0];
        Assert.Multiple(() =>
        {
            Assert.That(thing.Count, Is.EqualTo(1));
            Assert.That(thing.Rate, Is.EqualTo(Fixed64.FromRaw(1L << 31)), "a half");
            Assert.That(thing.Enabled, Is.True);
            Assert.That(thing.Label, Is.EqualTo("thing one"));
            Assert.That(database.Get<SampleBasePack.ThingDef>(thing.Needs).Label, Is.EqualTo("thing two"),
                "the reference it writes holds the dense ID of the def that name belongs to");
            Assert.That(database.Get<SampleBasePack.ThingDef>(thing.Source!.From).Label, Is.EqualTo("thing two"),
                "and so does one written inside a nested record");
            Assert.That(thing.Steps, Is.EqualTo(TheStepsOfThingOne));
            Assert.That(thing.Measure.Weight, Is.EqualTo(Fixed64.FromRaw(1L << 30)), "a quarter");
            Assert.That(thing.Measure.Limit, Is.EqualTo(4));
            Assert.That(thing.Note, Is.EqualTo("a thing that leaves nothing out"));
            Assert.That(things[1].Note, Is.Null, "the second thing leaves it out, after a comment and a comma");
            Assert.That(things[1].Steps, Is.Empty);
        });
    }

    [Test]
    public void Load_TheSampleGroup_HasAListOfEveryKindAListCanHold()
    {
        var defs = Loaded();
        var database = DefDatabase.Of(defs.Defs, defs.Slots);

        var group = defs.Defs.Select(bound => bound.Value).OfType<GroupDef>().Single();
        Assert.Multiple(() =>
        {
            Assert.That(
                group.Members.Select(member => database.Get<SampleBasePack.ThingDef>(member).Label),
                Is.EqualTo(TheMembersOfTheGroup),
                "every reference in the list holds the dense ID of the def it names");
            Assert.That(group.Measures.Select(measure => measure.Limit), Is.EqualTo(TheLimitsOfTheGroup));
            Assert.That(group.Measures[1].Weight, Is.EqualTo(Fixed64.FromRaw(3L << 31)), "one and a half");
            Assert.That(group.Labels, Is.EqualTo(TheLabelsOfTheGroup));
            Assert.That(group.Flags, Is.EqualTo(TheFlagsOfTheGroup));
            Assert.That(group.Rates, Is.EqualTo(new[] { Fixed64.FromRaw(1L << 30), Fixed64.FromRaw(3L << 30) }));
        });
    }

    [Test]
    public void Load_ADefOfTheSamplePack_KeepsThePackFileAndLineEveryValueWasWrittenOn()
    {
        var thing = Loaded().Defs.First(bound => bound.Value is SampleBasePack.ThingDef);

        Assert.That(thing.WhereOf("count")?.Pack, Is.EqualTo("sample"));
        Assert.That(thing.WhereOf("count")?.Path, Is.EqualTo("defs/things.json"));
        Assert.That(thing.WhereOf("count")?.Line, Is.EqualTo(8),
            "the line that field is written on, three comment lines into the file");
    }

    private static List<SampleBasePack.ThingDef> ThingsOf(DefSet defs) =>
        [.. defs.Defs.Select(bound => bound.Value).OfType<SampleBasePack.ThingDef>()];

    /// <summary>
    /// The pack opened and its defs bound, through the two public calls a mod's pack goes through: the pack
    /// set a game loads with, and the defs of that set under the def types the pack registered.
    /// </summary>
    private static DefSet Loaded()
    {
        var registry = new DefTypeRegistry();
        BasePack.Register(registry);
        using var packs = PackSet.Open([BasePack.Folder]);
        Assert.That(packs.Errors, Is.Empty, string.Join("; ", packs.Errors.Select(fault => fault.ToString())));
        return DefSet.Of(packs.Lookup, registry);
    }
}
