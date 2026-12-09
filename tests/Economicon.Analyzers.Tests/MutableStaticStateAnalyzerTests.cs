// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Analyzers.Tests;

/// <summary>
/// Design section 5: simulation code holds no mutable static state. A static is shared by every world in the
/// process and outlives a run, so a tick that reads one can depend on what ran before it; a
/// <c>[ThreadStatic]</c> depends on which thread did the work.
/// </summary>
public class MutableStaticStateAnalyzerTests
{
    private const string AStaticFieldThatCanBeReassigned = """
        namespace Scratch;

        public static class Ledger
        {
            private static long _settled;

            public static long Settle(long amount) => _settled += amount;
        }
        """;

    private const string AThreadStaticField = """
        using System;

        namespace Scratch;

        public static class Ledger
        {
            [ThreadStatic]
            private static long _settled;

            public static long Settle(long amount) => _settled += amount;
        }
        """;

    private const string AStaticDictionary = """
        using System.Collections.Generic;

        namespace Scratch;

        public static class Ledger
        {
            private static readonly Dictionary<long, long> Settled = new();

            public static long Of(long account) => Settled[account];
        }
        """;

    private const string AStaticArray = """
        namespace Scratch;

        public static class Ledger
        {
            private static readonly long[] Reciprocals = [1, 2, 3];

            public static long Of(int index) => Reciprocals[index];
        }
        """;

    private const string TheSameTableAsAnImmutableArray = """
        using System.Collections.Immutable;

        namespace Scratch;

        public static class Ledger
        {
            private static readonly ImmutableArray<long> Reciprocals = [1, 2, 3];

            public static long Of(int index) => Reciprocals[index];
        }
        """;

    private const string AStaticSearchValues = """
        using System;
        using System.Buffers;

        namespace Scratch;

        public static class Ledger
        {
            private static readonly SearchValues<char> Braces = SearchValues.Create("{}");

            public static int FirstBrace(string text) => text.AsSpan().IndexOfAny(Braces);
        }
        """;

    private const string ConstantsAndReadonlyValues = """
        namespace Scratch;

        public readonly struct Money
        {
            private readonly long _units;

            public Money(long units) => _units = units;

            public long Units => _units;
        }

        public static class Ledger
        {
            private const long Opening = 100;

            private const string Name = "ledger";

            private static readonly Money Fee = new(5);

            public static long Total() => Opening + Fee.Units + Name.Length;
        }
        """;

    private const string AStaticPropertyWithASetter = """
        namespace Scratch;

        public static class Ledger
        {
            public static long Settled { get; set; }
        }
        """;

    private const string AStaticEvent = """
        using System;

        namespace Scratch;

        public static class Ledger
        {
            public static event Action? Settling;

            public static void Settle() => Settling?.Invoke();
        }
        """;

    private const string AStaticPropertyOverADictionary = """
        using System.Collections.Generic;

        namespace Scratch;

        public static class Ledger
        {
            public static Dictionary<long, long> Settled { get; } = new();
        }
        """;

    private const string AComputedStaticPropertyAndAReadonlyValueProperty = """
        namespace Scratch;

        public readonly struct Money
        {
            private readonly long _units;

            public Money(long units) => _units = units;

            public long Units => _units;
        }

        public static class Ledger
        {
            public static long Opening => 100;

            public static Money Fee { get; } = new(5);
        }
        """;

    private const string AStaticCallback = """
        using System;

        namespace Scratch;

        public static class Ledger
        {
            private static readonly Func<long, long> Doubled = amount => amount * 2;

            public static long Settle(long amount) => Doubled(amount);
        }
        """;

    private const string AnImmutableArrayOfSomethingThatChanges = """
        using System.Collections.Generic;
        using System.Collections.Immutable;

        namespace Scratch;

        public static class Ledger
        {
            private static readonly ImmutableArray<Dictionary<long, long>> Books = [];

            public static int Count() => Books.Length;
        }
        """;

    private const string AStaticAbstractProperty = """
        namespace Scratch;

        public interface IScale<TSelf>
            where TSelf : IScale<TSelf>
        {
            static abstract TSelf One { get; }

            static abstract long Steps { get; }
        }
        """;

    [TestCase("L")]
    [TestCase("A")]
    public void Over_AStaticFieldThatCanBeReassignedInASimAssembly_IsReported(string tier)
    {
        var reported = ReportedByRule.IdsOver(
            new MutableStaticStateAnalyzer(), AStaticFieldThatCanBeReassigned, tier);

        Assert.That(reported.Single(), Is.EqualTo("ECON0102"));
    }

    [Test]
    public void Over_AStaticFieldThatCanBeReassigned_NamesTheFieldTheTierAndWhatToDoInstead()
    {
        var reported = ReportedByRule.Over(
            new MutableStaticStateAnalyzer(), AStaticFieldThatCanBeReassigned, tier: "L");

        Assert.That(
            reported.Single().GetMessage(),
            Is.EqualTo(
                "'_settled' is a static field that can be reassigned, which a tier L simulation assembly "
                + "must not have: a static is shared by every world in the process and outlives a run, so "
                + "what a tick computes can depend on what ran before it. State belongs to a world: hold it "
                + "there and pass it in. A table that never changes can be a const, a readonly field of a "
                + "value type, or an immutable collection such as ImmutableArray or FrozenDictionary."));
    }

    [Test]
    public void Over_AStaticFieldThatCanBeReassigned_PointsAtTheFieldsName()
    {
        var reported = ReportedByRule.Over(
            new MutableStaticStateAnalyzer(), AStaticFieldThatCanBeReassigned, tier: "L").Single();

        Assert.That(
            reported.Location.SourceTree!.GetText().ToString(reported.Location.SourceSpan),
            Is.EqualTo("_settled"));
    }

    [TestCase("L")]
    [TestCase("A")]
    public void Over_AThreadStaticFieldInASimAssembly_IsReported(string tier)
    {
        var reported = ReportedByRule.IdsOver(new MutableStaticStateAnalyzer(), AThreadStaticField, tier);

        Assert.That(reported.Single(), Is.EqualTo("ECON0102"));
    }

    [Test]
    public void Over_AThreadStaticField_SaysTheWorkIsHandedItsOwnScratchSpaceInstead()
    {
        var reported = ReportedByRule.Over(
            new MutableStaticStateAnalyzer(), AThreadStaticField, tier: "L");

        Assert.That(
            reported.Single().GetMessage(),
            Is.EqualTo(
                "'_settled' is a [ThreadStatic] field, which a tier L simulation assembly must not have: "
                + "each thread gets its own copy, so what a tick computes can depend on which thread did the "
                + "work. State belongs to a world: hold it there and pass it in. Scratch space a thread "
                + "needs is handed to the work as an argument."));
    }

    [TestCase("L")]
    [TestCase("A")]
    public void Over_AStaticDictionaryInASimAssembly_IsReported(string tier)
    {
        var reported = ReportedByRule.IdsOver(new MutableStaticStateAnalyzer(), AStaticDictionary, tier);

        Assert.That(reported.Single(), Is.EqualTo("ECON0102"));
    }

    [Test]
    public void Over_AStaticDictionary_NamesTheTypeThatCanChange()
    {
        var reported = ReportedByRule.Over(new MutableStaticStateAnalyzer(), AStaticDictionary, tier: "L");

        Assert.That(
            reported.Single().GetMessage(),
            Does.StartWith(
                "'Settled' is a static field of Dictionary<long, long>, which can change after it is "
                + "created, which a tier L simulation assembly must not have:"));
    }

    [TestCase("L")]
    [TestCase("A")]
    public void Over_AStaticArrayInASimAssembly_IsReported(string tier)
    {
        var reported = ReportedByRule.IdsOver(new MutableStaticStateAnalyzer(), AStaticArray, tier);

        Assert.That(reported.Single(), Is.EqualTo("ECON0102"));
    }

    [Test]
    public void Over_AStaticArray_SaysItsElementsCanBeChangedThroughIt()
    {
        var reported = ReportedByRule.Over(new MutableStaticStateAnalyzer(), AStaticArray, tier: "L");

        Assert.That(
            reported.Single().GetMessage(),
            Does.StartWith(
                "'Reciprocals' is a static field of long[], whose elements can be changed through it, which "
                + "a tier L simulation assembly must not have:"));
    }

    [Test]
    public void Over_TheSameTableAsAnImmutableArray_IsNotReported()
    {
        var reported = ReportedByRule.IdsOver(
            new MutableStaticStateAnalyzer(), TheSameTableAsAnImmutableArray, tier: "L");

        Assert.That(reported, Is.Empty);
    }

    [Test]
    public void Over_AStaticSetOfValuesToSearchFor_IsNotReported()
    {
        var reported = ReportedByRule.IdsOver(
            new MutableStaticStateAnalyzer(), AStaticSearchValues, tier: "L");

        Assert.That(reported, Is.Empty);
    }

    [Test]
    public void Over_ConstantsAndReadonlyValues_IsNotReported()
    {
        var reported = ReportedByRule.IdsOver(
            new MutableStaticStateAnalyzer(), ConstantsAndReadonlyValues, tier: "L");

        Assert.That(reported, Is.Empty);
    }

    [TestCase("L")]
    [TestCase("A")]
    public void Over_AStaticPropertyWithASetterInASimAssembly_IsReported(string tier)
    {
        var reported = ReportedByRule.IdsOver(
            new MutableStaticStateAnalyzer(), AStaticPropertyWithASetter, tier);

        Assert.That(reported.Single(), Is.EqualTo("ECON0102"));
    }

    [Test]
    public void Over_AStaticPropertyWithASetter_NamesTheProperty()
    {
        var reported = ReportedByRule.Over(
            new MutableStaticStateAnalyzer(), AStaticPropertyWithASetter, tier: "L");

        Assert.That(
            reported.Single().GetMessage(),
            Does.StartWith(
                "'Settled' is a static property with a setter, which a tier L simulation assembly must not "
                + "have:"));
    }

    [TestCase("L")]
    [TestCase("A")]
    public void Over_AStaticEventInASimAssembly_IsReported(string tier)
    {
        var reported = ReportedByRule.IdsOver(new MutableStaticStateAnalyzer(), AStaticEvent, tier);

        Assert.That(reported.Single(), Is.EqualTo("ECON0102"));
    }

    [Test]
    public void Over_AStaticEvent_NamesTheEvent()
    {
        var reported = ReportedByRule.Over(new MutableStaticStateAnalyzer(), AStaticEvent, tier: "L");

        Assert.That(
            reported.Single().GetMessage(),
            Does.StartWith(
                "'Settling' is a static event, which a tier L simulation assembly must not have:"));
    }

    [Test]
    public void Over_AStaticPropertyThatKeepsADictionary_IsReported()
    {
        var reported = ReportedByRule.Over(
            new MutableStaticStateAnalyzer(), AStaticPropertyOverADictionary, tier: "L");

        Assert.That(
            reported.Single().GetMessage(),
            Does.StartWith(
                "'Settled' is a static property of Dictionary<long, long>, which can change after it is "
                + "created, which a tier L simulation assembly must not have:"));
    }

    [Test]
    public void Over_AComputedStaticPropertyAndOneOverAReadonlyValue_IsNotReported()
    {
        var reported = ReportedByRule.IdsOver(
            new MutableStaticStateAnalyzer(), AComputedStaticPropertyAndAReadonlyValueProperty, tier: "L");

        Assert.That(reported, Is.Empty);
    }

    // A delegate cannot be changed once it is made, which is why the logging package's own generator holds
    // one in a static field in every assembly that declares a log method.
    [Test]
    public void Over_AStaticCallback_IsNotReported()
    {
        var reported = ReportedByRule.IdsOver(new MutableStaticStateAnalyzer(), AStaticCallback, tier: "L");

        Assert.That(reported, Is.Empty);
    }

    // The promise an immutable collection makes is about itself: the objects it holds can still change, and
    // a static holding them is as much shared state as the collection would have been.
    [Test]
    public void Over_AnImmutableArrayOfSomethingThatChanges_IsReported()
    {
        var reported = ReportedByRule.Over(
            new MutableStaticStateAnalyzer(), AnImmutableArrayOfSomethingThatChanges, tier: "L");

        Assert.That(
            reported.Single().GetMessage(),
            Does.StartWith(
                "'Books' is a static field of ImmutableArray<Dictionary<long, long>>, which can change "
                + "after it is created, which a tier L simulation assembly must not have:"));
    }

    // A static abstract member is a contract a type must meet, not state: nothing is stored by the
    // declaration, which is how generic maths interfaces are written.
    [Test]
    public void Over_AStaticAbstractProperty_IsNotReported()
    {
        var reported = ReportedByRule.IdsOver(
            new MutableStaticStateAnalyzer(), AStaticAbstractProperty, tier: "L");

        Assert.That(reported, Is.Empty);
    }

    [TestCase(AStaticFieldThatCanBeReassigned)]
    [TestCase(AThreadStaticField)]
    [TestCase(AStaticDictionary)]
    [TestCase(AStaticArray)]
    [TestCase(AStaticPropertyWithASetter)]
    [TestCase(AStaticEvent)]
    public void Over_AStaticInAnAssemblyWithNoTier_IsNotReported(string source)
    {
        var reported = ReportedByRule.IdsOver(new MutableStaticStateAnalyzer(), source, tier: null);

        Assert.That(reported, Is.Empty);
    }
}
