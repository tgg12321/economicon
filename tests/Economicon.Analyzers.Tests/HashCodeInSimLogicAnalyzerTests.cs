// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Analyzers.Tests;

/// <summary>
/// Design section 5: simulation logic never asks for the hash code of a string or an object. The framework
/// documents both as values of one process only, so a tick that branches on one can branch differently in the
/// next run, let alone on another PC.
/// </summary>
public class HashCodeInSimLogicAnalyzerTests
{
    private const string TheHashCodeOfAString = """
        namespace Scratch;

        public static class Ledger
        {
            public static int Bucket(string good) => good.GetHashCode();
        }
        """;

    private const string TheHashCodeOfAnObject = """
        namespace Scratch;

        public sealed class Market
        {
            public int Bucket(object good) => good.GetHashCode();
        }
        """;

    // What Fixed64 and EntityId do: the hash of the one integer the value is made of, which is the same
    // number in every process.
    private const string TheHashCodeOfTheIntegerAValueIsMadeOf = """
        namespace Scratch;

        public readonly struct Price
        {
            private readonly long _raw;

            public Price(long raw) => _raw = raw;

            public override int GetHashCode() => _raw.GetHashCode();

            public override bool Equals(object? other) => other is Price price && price._raw == _raw;
        }
        """;

    // What NamespacedId does: its own arithmetic over the bits it holds, with no call to hash anything.
    private const string AHashOfItsOwnBits = """
        namespace Scratch;

        public readonly struct Good
        {
            private readonly long _key;

            public Good(long key) => _key = key;

            public override int GetHashCode() => unchecked((int)(_key ^ (_key >> 32)));

            public override bool Equals(object? other) => other is Good good && good._key == _key;
        }
        """;

    [TestCase("L")]
    [TestCase("A")]
    public void Over_TheHashCodeOfAStringInASimAssembly_IsReported(string tier)
    {
        var reported = ReportedByRule.IdsOver(new HashCodeInSimLogicAnalyzer(), TheHashCodeOfAString, tier);

        Assert.That(reported.Single(), Is.EqualTo("ECON0104"));
    }

    [Test]
    public void Over_TheHashCodeOfAString_SaysItIsAStringAndWhatToDoInstead()
    {
        var reported = ReportedByRule.Over(new HashCodeInSimLogicAnalyzer(), TheHashCodeOfAString, tier: "L");

        Assert.That(
            reported.Single().GetMessage(),
            Is.EqualTo(
                "The hash code of a string is taken, which tier L simulation logic must not do: a hash code "
                + "is the same only inside one process. Compare the values themselves, or key by a stable ID."));
    }

    [Test]
    public void Over_TheHashCodeOfAnObject_SaysWhichTypeTheObjectIs()
    {
        var reported = ReportedByRule.Over(new HashCodeInSimLogicAnalyzer(), TheHashCodeOfAnObject, tier: "L");

        Assert.That(
            reported.Single().GetMessage(),
            Does.StartWith("The hash code of object, an object, is taken"));
    }

    [Test]
    public void Over_TheHashCodeOfAStringInAProjectWithNoTier_IsNotReported()
    {
        var reported =
            ReportedByRule.IdsOver(new HashCodeInSimLogicAnalyzer(), TheHashCodeOfAString, tier: null);

        Assert.That(reported, Is.Empty);
    }

    [TestCase(TheHashCodeOfTheIntegerAValueIsMadeOf)]
    [TestCase(AHashOfItsOwnBits)]
    public void Over_AHashOfTheBitsAValueHolds_IsNotReported(string source)
    {
        var reported = ReportedByRule.IdsOver(new HashCodeInSimLogicAnalyzer(), source, tier: "L");

        Assert.That(reported, Is.Empty);
    }

    // ZoneRecord's shape. A record's Equals, GetHashCode and ToString are written by the compiler itself
    // rather than into a source document, so no rule of ours can see or report them.
    [Test]
    public void Over_ARecordStructWithAStringField_IsNotReported()
    {
        var reported = ReportedByRule.IdsOver(
            new HashCodeInSimLogicAnalyzer(),
            """
            namespace Scratch;

            public readonly record struct Zone(string Name, long Start);
            """,
            tier: "L");

        Assert.That(reported, Is.Empty);
    }

    [Test]
    public void Over_TheHashCodeOfAnEnum_IsNotReported()
    {
        var reported = ReportedByRule.IdsOver(
            new HashCodeInSimLogicAnalyzer(),
            """
            namespace Scratch;

            public enum Phase { Open, Closed }

            public static class Ledger
            {
                public static int Bucket(Phase phase) => phase.GetHashCode();
            }
            """,
            tier: "L");

        Assert.That(reported, Is.Empty);
    }

    [Test]
    public void Over_HashCodeCombine_SaysItsSeedIsNewInEveryProcess()
    {
        var reported = ReportedByRule.Over(
            new HashCodeInSimLogicAnalyzer(),
            """
            namespace Scratch;

            public static class Ledger
            {
                public static int Bucket(long slot, long reuse) => System.HashCode.Combine(slot, reuse);
            }
            """,
            tier: "L");

        Assert.That(
            reported.Single().GetMessage(),
            Does.StartWith("HashCode.Combine is called, whose seed is new in every process"));
    }

    [Test]
    public void Over_AComparerAskedForTheHashCodeOfAString_SaysItWentThroughAComparer()
    {
        var reported = ReportedByRule.Over(
            new HashCodeInSimLogicAnalyzer(),
            """
            using System;

            namespace Scratch;

            public static class Ledger
            {
                public static int Bucket(string good) => StringComparer.Ordinal.GetHashCode(good);
            }
            """,
            tier: "L");

        Assert.That(
            reported.Single().GetMessage(),
            Does.StartWith("A comparer is asked for the hash code of a string"));
    }

    [Test]
    public void Over_GetHashCodeHandedOnAsADelegate_IsReported()
    {
        var reported = ReportedByRule.IdsOver(
            new HashCodeInSimLogicAnalyzer(),
            """
            using System;

            namespace Scratch;

            public static class Ledger
            {
                public static Func<int> Bucket(string good) => good.GetHashCode;
            }
            """,
            tier: "L");

        Assert.That(reported.Single(), Is.EqualTo("ECON0104"));
    }

    // The boundary (workflow doc: handle what the repo uses, fail clearly on the rest). A type whose hash the
    // framework does not document as a function of its value is reported by name rather than passed over.
    [Test]
    public void Over_TheHashCodeOfATypeTheRuleCannotVouchFor_NamesTheTypeAndWhyItIsReported()
    {
        var reported = ReportedByRule.Over(
            new HashCodeInSimLogicAnalyzer(),
            """
            using System;

            namespace Scratch;

            public static class Ledger
            {
                public static int Bucket(TimeSpan span) => span.GetHashCode();
            }
            """,
            tier: "L");

        Assert.That(
            reported.Single().GetMessage(),
            Does.StartWith(
                "The hash code of TimeSpan is taken, a type whose hash the framework does not document as a "
                + "function of its value"));
    }

    [Test]
    public void Over_TheHashCodeOfAString_PointsAtTheCall()
    {
        var reported = ReportedByRule.Over(new HashCodeInSimLogicAnalyzer(), TheHashCodeOfAString, tier: "L");

        var line = reported.Single().Location.GetLineSpan().StartLinePosition;

        Assert.Multiple(() =>
        {
            Assert.That(line.Line, Is.EqualTo(4));
            Assert.That(line.Character, Is.EqualTo(45));
        });
    }
}
