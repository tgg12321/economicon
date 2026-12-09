// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using NUnit.Framework;
using SampleBasePack;

namespace Economicon.Content.Tests;

/// <summary>
/// The sample base pack, read and bound the way any pack is: its def types are registered through the public
/// registry, its files are written in the layout a modder writes, and every field kind the registry supports
/// is somewhere in it.
/// </summary>
public class SampleBasePackTests
{
    private static readonly long[] TheStepsOfThingOne = [1, 2, 3];
    private static readonly long[] TheLimitsOfTheGroup = [1, 2];
    private static readonly string[] TheLabelsOfTheGroup = ["one", "two"];
    private static readonly bool[] TheFlagsOfTheGroup = [true, false];

    [Test]
    public void Register_TheSampleBasePack_RegistersItsDefTypesThroughThePublicCall()
    {
        var registry = new DefTypeRegistry();

        BasePack.Register(registry);

        Assert.That(() => registry.Add<SampleBasePack.ThingDef>(BasePack.ThingType, SampleDefs.Default),
            Throws.ArgumentException, "the pack's own type ID is taken, which is how we know it registered");
    }

    [Test]
    public void Bind_EveryDefOfTheSampleBasePack_BindsWithNoFault()
    {
        var pack = ReadThePack();

        Assert.Multiple(() =>
        {
            Assert.That(pack.Faults, Is.Empty);
            Assert.That(pack.Bound, Has.Count.EqualTo(3), "two things and one group");
        });
    }

    [Test]
    public void Bind_TheSampleThingThatWritesEveryFieldKind_HasTheValueWrittenForEachOfThem()
    {
        var things = ReadThePack().Bound
            .Select(bound => bound.Value)
            .OfType<SampleBasePack.ThingDef>()
            .ToList();

        var thing = things[0];
        Assert.Multiple(() =>
        {
            Assert.That(thing.Count, Is.EqualTo(1));
            Assert.That(thing.Rate, Is.EqualTo(Fixed64.FromRaw(1L << 31)), "a half");
            Assert.That(thing.Enabled, Is.True);
            Assert.That(thing.Label, Is.EqualTo("thing one"));
            Assert.That(thing.Needs, Is.EqualTo(new NamespacedId("sample:thing-002")));
            Assert.That(thing.Steps, Is.EqualTo(TheStepsOfThingOne));
            Assert.That(thing.Measure.Weight, Is.EqualTo(Fixed64.FromRaw(1L << 30)), "a quarter");
            Assert.That(thing.Measure.Limit, Is.EqualTo(4));
            Assert.That(thing.Note, Is.EqualTo("a thing that leaves nothing out"));
            Assert.That(things[1].Note, Is.Null, "the second thing leaves it out, after a comment and a comma");
            Assert.That(things[1].Steps, Is.Empty);
        });
    }

    [Test]
    public void Bind_TheSampleGroup_HasAListOfEveryKindAListCanHold()
    {
        var group = ReadThePack().Bound.Select(bound => bound.Value).OfType<GroupDef>().Single();

        Assert.Multiple(() =>
        {
            Assert.That(group.Members, Is.EqualTo(new[]
            {
                new NamespacedId("sample:thing-001"),
                new NamespacedId("sample:thing-002"),
            }));
            Assert.That(group.Measures.Select(measure => measure.Limit), Is.EqualTo(TheLimitsOfTheGroup));
            Assert.That(group.Measures[1].Weight, Is.EqualTo(Fixed64.FromRaw(3L << 31)), "one and a half");
            Assert.That(group.Labels, Is.EqualTo(TheLabelsOfTheGroup));
            Assert.That(group.Flags, Is.EqualTo(TheFlagsOfTheGroup));
            Assert.That(group.Rates, Is.EqualTo(new[] { Fixed64.FromRaw(1L << 30), Fixed64.FromRaw(3L << 30) }));
        });
    }

    [Test]
    public void Bind_ADefOfTheSamplePack_KeepsTheFileAndLineEveryValueWasWrittenOn()
    {
        var thing = ReadThePack().Bound.First(bound => bound.Value is SampleBasePack.ThingDef);

        Assert.That(thing.TryGetPosition("count", out var position), Is.True);
        Assert.That(position, Is.EqualTo(new ContentPosition("sample", "things.json", 8)),
            "the line that field is written on, three comment lines into the file");
    }

    private static (List<BoundDef> Bound, List<DefFault> Faults) ReadThePack()
    {
        var registry = new DefTypeRegistry();
        BasePack.Register(registry);
        var binder = registry.Binder();
        var faults = new List<DefFault>();
        var bound = new List<BoundDef>();
        foreach (var file in Directory
            .EnumerateFiles(Path.Combine(BasePack.Folder, "defs"), "*.json")
            .OrderBy(path => path, StringComparer.Ordinal))
        {
            foreach (var def in DefFile.Read("sample", Path.GetFileName(file), File.ReadAllText(file)))
            {
                var one = binder.Bind(TypeOf(def), def, faults);
                if (one is not null)
                {
                    bound.Add(one);
                }
            }
        }

        return (bound, faults);
    }

    private static NamespacedId TypeOf(DefValue def) => new(def.Fields
        .Single(field => string.Equals(field.Name, "type", StringComparison.Ordinal))
        .Value.Text);
}
