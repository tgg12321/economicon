// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Text;
using Economicon.Core;
using Economicon.Testing;
using NUnit.Framework;

namespace Economicon.Sim.Tests;

// A store of the authority tier holds decimal numbers, and an agent looks at state through a query, so a
// query must print them (visibility rule: new state is queryable). The digits are worked out by whoever reads
// the answer: no assembly of the lockstep tier may do decimal arithmetic (determinism rule, "Tier L"), so a
// reader that hands in no printer is refused rather than given a wrong number.
public class DecimalStateQueryTests
{
    private const string Readings = "test:readings";

    private const string Counters = "test:counters";

    private const string Rate = "test:rate";

    private const string NarrowRate = "test:narrow-rate";

    private const string TheReadings = """
        {"query":"test:readings","shape":"store","store":"test:readings","columns":["double","float"],"total":6,"from":0,"rows":[[0,0],[-0,-0],["Infinity","Infinity"],["-Infinity","-Infinity"],["NaN","NaN"],[5E-324,1E-45]],"next":null}
        """;

    // Every width a column can be, read back as the whole number it holds and not as the bytes beside it:
    // the signed ones keep their sign and the unsigned ones stay positive.
    private const string TheCounters = """
        {"query":"test:counters","shape":"store","store":"test:counters","columns":["long","long","long","long","long","long"],"total":1,"from":0,"rows":[[-2147483648,-32768,-128,255,4294967295,65535]],"next":null}
        """;

    private const string TheDrifter = """
        {"query":"0#1","shape":"entity","entity":"0#1","total":2,"from":0,"components":[{"store":"test:narrow-rate","columns":["float"],"values":[1E-45]},{"store":"test:rate","columns":["double"],"values":["NaN"]}],"next":null}
        """;

    private static readonly StateLimits Limits = StateLimits.Of(defaultPageSize: 8, largestPageSize: 100);

    [Test]
    public void Write_AStoreOfDecimalColumns_PrintsEachValueAsTheShortestTextItReadsBackFrom()
    {
        using var host = new WorldHost();
        var world = Drifting(host);

        Assert.That(JsonOf(world, Readings, Limits.FirstPage), Is.EqualTo(TheReadings));
    }

    [TestCase(WhileTheCultureIs.Invariant)]
    [TestCase("tr-TR")]
    public void Write_AStoreOfDecimalColumns_PrintsTheSameTextWhateverTheCulture(string culture)
    {
        using var host = new WorldHost();
        var world = Drifting(host);
        using var holding = new WhileTheCultureIs(culture);

        Assert.That(JsonOf(world, Readings, Limits.FirstPage), Is.EqualTo(TheReadings));
    }

    [TestCase(Readings, TestName = "a page of the store")]
    [TestCase(Readings + "/0", TestName = "one row of it")]
    [TestCase(Readings + "/0/0", TestName = "one field of one row")]
    public void Write_AStoreOfDecimalColumnsAndNoPrinterOfThem_IsRefusedNamingTheStoreAndTheField(string query)
    {
        using var host = new WorldHost();
        var world = Drifting(host);

        var refusal = Assert.Throws<ArgumentException>(() => JsonOf(world, query, Limits.FirstPage, asText: null));
        Assert.That(
            refusal!.Message,
            Does.Contain(Readings).And.Contain("field 0").And.Contain("decimal"));
    }

    // A column of whole numbers in the same store is answerable, so the refusal is about what was asked and
    // not about the store: asking for that one field prints it.
    [Test]
    public void Write_AWholeNumberFieldOfAStoreThatAlsoHoldsDecimals_IsPrintedWithNoPrinterOfDecimals()
    {
        using var host = new WorldHost();
        var world = Drifting(host);

        Assert.That(
            JsonOf(world, Counters + "/0/0", Limits.FirstPage, asText: null),
            Does.Contain("-2147483648"));
    }

    [Test]
    public void Write_AStoreOfEveryNarrowerWidth_PrintsEachValueWithItsSign()
    {
        using var host = new WorldHost();
        var world = Drifting(host);

        Assert.That(JsonOf(world, Counters, Limits.FirstPage), Is.EqualTo(TheCounters));
    }

    [Test]
    public void Write_AnEntityOfDecimalComponents_PrintsEachFieldAsItsText()
    {
        using var host = new WorldHost();
        var world = Drifting(host);

        Assert.That(JsonOf(world, "0#1", Limits.FirstPage), Is.EqualTo(TheDrifter));
    }

    // The entity's own query names the first of its components holding decimal numbers, whichever that is.
    [TestCase("0#1", NarrowRate, TestName = "every component of the entity")]
    [TestCase(Rate + "/0#1", Rate, TestName = "one component of it")]
    [TestCase(Rate + "/0#1/0", Rate, TestName = "one field of one component")]
    public void Write_ADecimalComponentAndNoPrinterOfDecimals_IsRefusedNamingTheComponentAndTheField(
        string query, string component)
    {
        using var host = new WorldHost();
        var world = Drifting(host);

        var refusal = Assert.Throws<ArgumentException>(() => JsonOf(world, query, Limits.FirstPage, asText: null));
        Assert.That(refusal!.Message, Does.Contain(component).And.Contain("field 0").And.Contain("decimal"));
    }

    [Test]
    public void Watch_ADecimalField_IsRefusedNamingTheStoreAndTheField()
    {
        using var host = new WorldHost();
        var world = Drifting(host);

        var refusal = Assert.Throws<ArgumentException>(
            () => world.Watch(StateQuery.OfAField(new NamespacedId(Readings), row: 0, field: 0)));
        Assert.That(refusal!.Message, Does.Contain(Readings).And.Contain("field 0").And.Contain("decimal"));
    }

    // The digits of a decimal number are worked out here, outside the lockstep tier, from the bits the store
    // kept: the shortest text that reads back to the same bits is what .NET's own formatter gives.
    private static string TextOfADecimal(StoredValueKind kind, long bits) => kind == StoredValueKind.Binary64
        ? BitConverter.Int64BitsToDouble(bits).ToString(null, CultureInfo.InvariantCulture)
        : BitConverter.Int32BitsToSingle((int)bits).ToString(null, CultureInfo.InvariantCulture);

    private static World Drifting(WorldHost host)
    {
        var module = new DriftingModule();
        var world = host.Build([module]);
        var staged = world.EntityTables.Stage(module.Drifting);
        module.Rate.Stage(staged, BitConverter.UInt64BitsToDouble(SpecialDecimals.NaNBits));
        module.NarrowRate.Stage(staged, float.Epsilon);
        _ = StructuralChanges.Apply(world, [], staged);
        world.Advance();

        return world;
    }

    private static string JsonOf(World world, string query, StatePage page) =>
        JsonOf(world, query, page, TextOfADecimal);

    private static string JsonOf(World world, string query, StatePage page, DecimalNumberText? asText)
    {
        Assert.That(StateQuery.ReasonItIsNotAQuery(query, out var parsed), Is.Null, query);
        using var output = new MemoryStream();
        WorldStateJson.Write(world, parsed, page, output, asText);

        return Encoding.UTF8.GetString(output.ToArray());
    }

    // One table store of both decimal widths, one of every narrower whole-number width, and a component of
    // each decimal width: what a module of the authority tier registers.
    private sealed class DriftingModule : IModule
    {
        public NamespacedId Id { get; } = new("test:drifters");

        public ModuleVersion Version => new(1, 0, 0);

        public IReadOnlyList<NamespacedId> DependsOn => [];

        public Component<double> Rate { get; private set; } = null!;

        public Component<float> NarrowRate { get; private set; } = null!;

        public Archetype Drifting { get; private set; } = null!;

        public void Register(ModuleBuilder builder)
        {
            var readings = builder.AddTableStore(
                new NamespacedId(Readings), SpecialDecimals.Count, typeof(double), typeof(float));
            var counters = builder.AddTableStore(
                new NamespacedId(Counters),
                1,
                typeof(int),
                typeof(short),
                typeof(sbyte),
                typeof(byte),
                typeof(uint),
                typeof(ushort));
            Rate = builder.AddComponent<double>(new NamespacedId(DecimalStateQueryTests.Rate));
            NarrowRate = builder.AddComponent<float>(new NamespacedId(DecimalStateQueryTests.NarrowRate));
            Drifting = builder.AddArchetype(Rate, NarrowRate);
            builder.AddSystem(
                new SystemDeclaration(
                    new NamespacedId("test:drift"), SystemPhase.Update, new FillingTheReadings(readings, counters))
                {
                    Writes = [new NamespacedId(Readings), new NamespacedId(Counters)],
                });
        }
    }

    private sealed class FillingTheReadings(TableStore readings, TableStore counters) : ISystem
    {
        public void Run(in SystemContext context)
        {
            SpecialDecimals.Binary64.CopyTo(readings.Write<double>(0));
            SpecialDecimals.Binary32.CopyTo(readings.Write<float>(1));
            counters.Write<int>(0)[0] = int.MinValue;
            counters.Write<short>(1)[0] = short.MinValue;
            counters.Write<sbyte>(2)[0] = sbyte.MinValue;
            counters.Write<byte>(3)[0] = byte.MaxValue;
            counters.Write<uint>(4)[0] = uint.MaxValue;
            counters.Write<ushort>(5)[0] = ushort.MaxValue;
        }
    }
}
