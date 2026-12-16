// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using NUnit.Framework;

namespace Economicon.Sim.Tests;

/// <summary>
/// What a component says about the fields of the values it holds, and how one entity's field is read without
/// knowing the type: the number of fields, each field's own type, and the field's value widened to 64 bits.
/// This is how anything that names state as text - a scenario's claim, a query, a watch - reaches an
/// entity's component the way it already reaches a table's row (work/m2-run-reports/progress.md, T8).
/// </summary>
public class ComponentFieldTests
{
    private const long AgeOfTheTree = 7;

    // A load of every width, each value telling its field apart: the signed ones negative, so a field read
    // as unsigned by mistake is not the number the test expects.
    private static readonly Widths WidthsOfTheLoad = new(
        Whole: -1_000_000_000_000,
        Unsigned: 4_000_000_000,
        Signed: -2_000_000_000,
        SmallUnsigned: 60_000,
        Small: -30_000,
        TinyUnsigned: 200,
        Tiny: -100,
        Filler: 0);

    /// <summary>A component of one whole number has one field: the value itself.</summary>
    [Test]
    public void FieldCount_OfAComponentOfOneWholeNumber_IsOne()
    {
        using var host = new WorldHost();
        var herd = new HerdModule();
        host.Build([herd]);

        Assert.That(herd.Age.FieldCount, Is.EqualTo(1));
    }

    [Test]
    public void FieldCount_OfAComponentOfAStruct_IsTheFieldsThatStructDeclares()
    {
        using var host = new WorldHost();
        var herd = new HerdModule();
        host.Build([herd]);

        Assert.That(herd.Load.FieldCount, Is.EqualTo(3));
    }

    // Numbered in the order the value type declares them, which is the order their bytes are in: the same
    // numbering on every machine and in every run.
    [Test]
    public void FieldTypeAt_OfEachFieldOfAStruct_IsTheTypeThatFieldHolds()
    {
        using var host = new WorldHost();
        var herd = new HerdModule();
        host.Build([herd]);

        Assert.That(
            Enumerable.Range(0, herd.Load.FieldCount).Select(field => herd.Load.FieldTypeAt(field)),
            Is.EqualTo(new[] { typeof(long), typeof(int), typeof(int) }));
    }

    [Test]
    public void FieldTypeAt_OfAComponentOfOneValue_IsThatValuesType()
    {
        using var host = new WorldHost();
        var herd = new HerdModule();
        host.Build([herd]);

        Assert.That(herd.Age.FieldTypeAt(0), Is.EqualTo(typeof(long)));
    }

    [TestCase(-1)]
    [TestCase(3)]
    public void FieldTypeAt_OfAFieldTheComponentHasNot_Throws(int field)
    {
        using var host = new WorldHost();
        var herd = new HerdModule();
        host.Build([herd]);

        Assert.Throws<ArgumentOutOfRangeException>(() => herd.Load.FieldTypeAt(field));
    }

    [Test]
    public void TryReadField_OfALiveEntitysOnlyField_GivesTheValueItHolds()
    {
        using var host = new WorldHost();
        var herd = new HerdModule();
        var world = host.Build([herd]);
        var trees = Herding.SpawnTrees(world, herd, AgeOfTheTree);

        var read = herd.Age.TryReadField(trees[0], field: 0, out var value);

        Assert.That((read, value), Is.EqualTo((true, AgeOfTheTree)));
    }

    [Test]
    public void TryReadField_OfEachFieldOfAStruct_GivesThatFieldsOwnValue()
    {
        var load = new Load(Tons: 12, Crates: 3, Hold: -4);
        using var host = new WorldHost();
        var herd = new HerdModule();
        var world = host.Build([herd]);
        var mule = SpawnedMule(world, herd, load);

        var values = Enumerable.Range(0, herd.Load.FieldCount)
            .Select(field => herd.Load.TryReadField(mule, field, out var value) ? value : long.MinValue);

        Assert.That(values, Is.EqualTo(new long[] { load.Tons, load.Crates, load.Hold }));
    }

    // Each field is widened to 64 bits as its own type says: a signed field keeps its sign, an unsigned one
    // never comes back negative. A field read at the wrong width or the wrong signedness would give another
    // number for at least one of these.
    [Test]
    public void TryReadField_OfFieldsOfEveryWidth_WidensEachAsItsOwnTypeSays()
    {
        using var host = new WorldHost();
        Component<Widths> widths = null!;
        Archetype loaded = null!;
        var world = host.Build([new RegisteringModule("a:widths", builder =>
        {
            widths = builder.AddComponent<Widths>(new NamespacedId("a:width"));
            loaded = builder.AddArchetype(widths);
        })]);
        var staged = world.EntityTables.Stage(loaded);
        widths.Stage(staged, WidthsOfTheLoad);
        var entity = StructuralChanges.Apply(world, [], staged)[0];

        var values = Enumerable.Range(0, widths.FieldCount)
            .Select(field => widths.TryReadField(entity, field, out var value) ? value : long.MinValue);

        Assert.That(values, Is.EqualTo(new long[]
        {
            WidthsOfTheLoad.Whole,
            WidthsOfTheLoad.Unsigned,
            WidthsOfTheLoad.Signed,
            WidthsOfTheLoad.SmallUnsigned,
            WidthsOfTheLoad.Small,
            WidthsOfTheLoad.TinyUnsigned,
            WidthsOfTheLoad.Tiny,
            WidthsOfTheLoad.Filler,
        }));
    }

    // An exact fraction is read as the whole number of steps it is, which is the form every exact comparison
    // of one is made in (Fixed64).
    [Test]
    public void TryReadField_OfAFieldOfExactFractions_GivesItsStepCount()
    {
        var reading = Fixed64.FromRaw(3L << 31);
        using var host = new WorldHost();
        Component<Fixed64> scale = null!;
        Archetype weighed = null!;
        var world = host.Build([new RegisteringModule("a:scales", builder =>
        {
            scale = builder.AddComponent<Fixed64>(new NamespacedId("a:scale"));
            weighed = builder.AddArchetype(scale);
        })]);
        var staged = world.EntityTables.Stage(weighed);
        scale.Stage(staged, reading);
        var entity = StructuralChanges.Apply(world, [], staged)[0];

        var read = scale.TryReadField(entity, field: 0, out var value);

        Assert.Multiple(() =>
        {
            Assert.That(scale.FieldTypeAt(0), Is.EqualTo(typeof(Fixed64)));
            Assert.That((read, value), Is.EqualTo((true, reading.Raw)));
        });
    }

    // A binary64 field is read as the bits it holds, which is what a decimal value is stored, hashed and
    // compared as (work/m2-tier-a-stores/goal.md, "Bits, not values"). Read as anything else, a value this
    // close to zero would come back as another number.
    [Test]
    public void TryReadField_OfAFieldOfBinary64_GivesTheBitsItHolds()
    {
        const double drift = -2.5e-9;
        using var host = new WorldHost();
        Component<double> rate = null!;
        Archetype drifting = null!;
        var world = host.Build([new RegisteringModule("a:drift", builder =>
        {
            rate = builder.AddComponent<double>(new NamespacedId("a:rate"));
            drifting = builder.AddArchetype(rate);
        })]);
        var staged = world.EntityTables.Stage(drifting);
        rate.Stage(staged, drift);
        var entity = StructuralChanges.Apply(world, [], staged)[0];

        var read = rate.TryReadField(entity, field: 0, out var value);

        Assert.Multiple(() =>
        {
            Assert.That(rate.FieldTypeAt(0), Is.EqualTo(typeof(double)));
            Assert.That((read, value), Is.EqualTo((true, BitConverter.DoubleToInt64Bits(drift))));
        });
    }

    // Each binary32 field comes from its own four bytes, widened by zero and not by its sign: a negative
    // field has its sign bit set, so were it widened by sign its bits would come back as a negative number
    // with the top 32 bits all ones, and a field read at the wrong offset would give another field's bits.
    [Test]
    public void TryReadField_OfEachFieldOfAVectorOfBinary32_GivesThatFieldsBitsWidenedByZero()
    {
        var flight = new Velocity(East: 1.5f, North: -0.25f, Up: 3.0e-15f);
        using var host = new WorldHost();
        Component<Velocity> velocity = null!;
        Archetype flying = null!;
        var world = host.Build([new RegisteringModule("a:flight", builder =>
        {
            velocity = builder.AddComponent<Velocity>(new NamespacedId("a:velocity"));
            flying = builder.AddArchetype(velocity);
        })]);
        var staged = world.EntityTables.Stage(flying);
        velocity.Stage(staged, flight);
        var entity = StructuralChanges.Apply(world, [], staged)[0];

        var values = Enumerable.Range(0, velocity.FieldCount)
            .Select(field => velocity.TryReadField(entity, field, out var value) ? value : long.MinValue);

        Assert.Multiple(() =>
        {
            Assert.That(
                Enumerable.Range(0, velocity.FieldCount).Select(field => velocity.FieldTypeAt(field)),
                Is.EqualTo(new[] { typeof(float), typeof(float), typeof(float) }));
            Assert.That(values, Is.EqualTo(new long[]
            {
                BitConverter.SingleToUInt32Bits(flight.East),
                BitConverter.SingleToUInt32Bits(flight.North),
                BitConverter.SingleToUInt32Bits(flight.Up),
            }));
        });
    }

    // Nothing throws for an entity that is not there: a caller naming state as text asks whether the value
    // is there and says so, rather than letting an exception out of a report.
    [Test]
    public void TryReadField_OfAnEntityThatWasRemoved_GivesFalseAndNoValue()
    {
        using var host = new WorldHost();
        var herd = new HerdModule();
        var world = host.Build([herd]);
        var trees = Herding.SpawnTrees(world, herd, AgeOfTheTree);
        StructuralChanges.Apply(world, [trees[0]]);

        var read = herd.Age.TryReadField(trees[0], field: 0, out var value);

        Assert.That((read, value), Is.EqualTo((false, 0L)));
    }

    [Test]
    public void TryReadField_OfAnEntityNothingEverSpawned_GivesFalseAndNoValue()
    {
        using var host = new WorldHost();
        var herd = new HerdModule();
        host.Build([herd]);

        var read = herd.Age.TryReadField(EntityId.Parse("3#1"), field: 0, out var value);

        Assert.That((read, value), Is.EqualTo((false, 0L)));
    }

    // A live entity whose archetype has not the component: the stones have a place and no age.
    [Test]
    public void TryReadField_OfAnEntityWhoseArchetypeHasNotTheComponent_GivesFalseAndNoValue()
    {
        using var host = new WorldHost();
        var herd = new HerdModule();
        var world = host.Build([herd]);
        var stone = StructuralChanges.Apply(world, [], world.EntityTables.Stage(herd.Stones))[0];

        var read = herd.Age.TryReadField(stone, field: 0, out var value);

        Assert.That((read, value), Is.EqualTo((false, 0L)));
    }

    [TestCase(-1)]
    [TestCase(3)]
    public void TryReadField_OfAFieldTheComponentHasNot_Throws(int field)
    {
        using var host = new WorldHost();
        var herd = new HerdModule();
        var world = host.Build([herd]);
        var mule = SpawnedMule(world, herd, new Load(Tons: 1, Crates: 1, Hold: 1));

        Assert.Throws<ArgumentOutOfRangeException>(() => herd.Load.TryReadField(mule, field, out _));
    }

    private static EntityId SpawnedMule(World world, HerdModule herd, Load load)
    {
        var staged = world.EntityTables.Stage(herd.Mules);
        herd.Load.Stage(staged, load);
        return StructuralChanges.Apply(world, [], staged)[0];
    }
}
