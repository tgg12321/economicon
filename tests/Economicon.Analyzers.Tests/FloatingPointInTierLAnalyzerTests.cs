// SPDX-License-Identifier: AGPL-3.0-only

using Microsoft.CodeAnalysis;
using NUnit.Framework;

namespace Economicon.Analyzers.Tests;

/// <summary>
/// Design section 5: tier L state and arithmetic hold no <c>float</c> or <c>double</c>, which are allowed
/// only in an explicit conversion out for display. Tier A is float-heavy by design, so the rule is the one
/// of the six that is scoped to tier L alone.
/// </summary>
public class FloatingPointInTierLAnalyzerTests
{
    private const string ADoubleField = """
        namespace Scratch;

        public class Ledger
        {
            private double rate;

            public long Scale(long amount) => amount + (long)this.rate;
        }
        """;

    private const string TheSameStateInFixedPoint = """
        using Economicon.Core;

        namespace Scratch;

        public class Ledger
        {
            private Fixed64 rate;

            public long Scale(long amount) => DMath.Scale(amount, this.rate);
        }
        """;

    [Test]
    public void Over_ADoubleFieldInATierLAssembly_IsReported()
    {
        var reported = ReportedByRule.IdsOver(new FloatingPointInTierLAnalyzer(), ADoubleField, tier: "L");

        Assert.That(reported.Single(), Is.EqualTo("ECON0100"));
    }

    [Test]
    public void Over_ADoubleFieldInATierLAssembly_NamesTheFieldAndWhatToUseInstead()
    {
        var reported = ReportedByRule.Over(new FloatingPointInTierLAnalyzer(), ADoubleField, tier: "L");

        Assert.That(
            reported.Single().GetMessage(),
            Is.EqualTo(
                "The field 'rate' is a double, which tier L state must not be: a floating-point result is "
                + "not the same on every machine. Use long for counts and money, Fixed64 for prices, rates "
                + "and ratios, and DMath for the rest; a float or a double is allowed only in an explicit "
                + "conversion operator to one, for display."));
    }

    [Test]
    public void Over_TheSameStateWrittenInFixedPoint_IsNotReported()
    {
        var reported = ReportedByRule.IdsOver(
            new FloatingPointInTierLAnalyzer(), TheSameStateInFixedPoint, tier: "L");

        Assert.That(reported, Is.Empty);
    }

    [Test]
    public void Over_ADoubleFieldInATierAAssembly_IsNotReported()
    {
        var reported = ReportedByRule.IdsOver(new FloatingPointInTierLAnalyzer(), ADoubleField, tier: "A");

        Assert.That(reported, Is.Empty);
    }

    [Test]
    public void Over_ADoubleFieldInAnAssemblyWithNoTier_IsNotReported()
    {
        var reported = ReportedByRule.IdsOver(new FloatingPointInTierLAnalyzer(), ADoubleField, tier: null);

        Assert.That(reported, Is.Empty);
    }

    // One per construct the repo's own sources and a mod's would use, with what the message calls it. Each
    // is reported exactly once: the construct that introduces the floating point carries the error, and
    // nothing under it or reading it repeats it.
    [TestCase("private double rate;", "The field 'rate'")]
    [TestCase("public double Rate { get; }", "The property 'Rate'")]
    [TestCase("public float Rate { get; set; }", "The property 'Rate'")]
    [TestCase("public long Scale(double rate) => 0;", "The parameter 'rate'")]
    [TestCase("public double Scale(long amount) => 0;", "The return type of 'Scale'")]
    [TestCase("public long Scale(long amount) { double rate = 1; return 0; }", "The local 'rate'")]
    [TestCase("public long Scale(long amount) { var rate = 1.5; return 0; }", "The local 'rate'")]
    [TestCase("public long Scale(long amount) => (long)(amount * 1.5);", "Floating-point arithmetic")]
    [TestCase("public long Scale(long amount) => Take(1.5);", "The literal '1.5'")]
    [TestCase("public long Scale(long amount) => Take((double)amount);", "The conversion to double")]
    [TestCase("public long Scale(long amount) => Take(amount);", "The conversion to double")]
    [TestCase("public long Scale(long amount) => (long)double.Epsilon;", "'double.Epsilon'")]
    [TestCase("private double[] rates;", "The field 'rates'")]
    [TestCase("private System.Collections.Generic.List<double> rates;", "The field 'rates'")]
    [TestCase("private double? rate;", "The field 'rate'")]
    public void Over_EachConstructTheRepoUses_IsReportedOnceNamingIt(string member, string named)
    {
        var source = $$"""
            namespace Scratch;

            public class Ledger
            {
                {{member}}

                private static long Take(double scale) => 0;
            }
            """;

        var reported = ReportedByRule.Over(new FloatingPointInTierLAnalyzer(), source, tier: "L");
        // Take's own parameter is a double, which is itself one report, so the construct under test is the
        // one that is not it.
        var found = reported.Where(IsNotTakesOwnParameter).ToArray();

        Assert.That(found.Single().GetMessage(), Does.StartWith(named));
    }

    // Each source under test calls Take to make the double it holds go somewhere. Take's own parameter is a
    // double, so it is a report of its own, and the construct under test is the other one.
    private static bool IsNotTakesOwnParameter(Diagnostic reported) =>
        !reported.GetMessage().StartsWith("The parameter 'scale'", StringComparison.Ordinal);

    [Test]
    public void Over_Fixed64sOwnConversionOutForDisplay_IsNotReported()
    {
        // The shape src/Economicon.Core/Fixed64.Display.cs has: an explicit conversion operator to a double,
        // whose body does the one piece of floating-point arithmetic the engine allows.
        const string source = """
            namespace Scratch;

            public readonly struct Money
            {
                private const long RawOne = 1L << 32;

                private readonly long raw;

                public static explicit operator double(Money value) => value.raw / (double)RawOne;
            }
            """;

        var reported = ReportedByRule.IdsOver(new FloatingPointInTierLAnalyzer(), source, tier: "L");

        Assert.That(reported, Is.Empty);
    }

    [Test]
    public void Over_AnImplicitConversionOutToADouble_IsReported()
    {
        // Only an explicit conversion is the presentation boundary (design section 5): an implicit one lets a
        // double out of tier L wherever one is expected, with nothing written at the call site to see.
        const string source = """
            namespace Scratch;

            public readonly struct Money
            {
                private readonly long raw;

                public static implicit operator double(Money value) => value.raw;
            }
            """;

        var reported = ReportedByRule.Over(new FloatingPointInTierLAnalyzer(), source, tier: "L");

        Assert.That(reported.Single().GetMessage(), Does.StartWith("The conversion operator to double"));
    }

    [Test]
    public void Over_AConversionInFromADouble_IsReported()
    {
        // The presentation boundary is the way out. A double coming in is a double in tier L state, however
        // explicitly it is written.
        const string source = """
            namespace Scratch;

            public readonly struct Money
            {
                private readonly long raw;

                private Money(long raw) => this.raw = raw;

                public static explicit operator Money(double value) => new Money(0);
            }
            """;

        var reported = ReportedByRule.Over(new FloatingPointInTierLAnalyzer(), source, tier: "L");

        Assert.That(reported.Single().GetMessage(), Does.StartWith("The parameter 'value'"));
    }

    [Test]
    public void Over_Decimal_IsNotReported()
    {
        // src/Economicon.Core/ChromeTrace.cs:54 uses decimal on purpose, to scale a tick count without a
        // float and without overflowing a long. decimal is not one of the six rules: its arithmetic is
        // base-10 and specified, not IEEE-754 hardware floating point.
        const string source = """
            namespace Scratch;

            public static class Trace
            {
                private const decimal MicrosecondsPerSecond = 1_000_000m;

                public static decimal Microseconds(long units, long frequency) =>
                    units * MicrosecondsPerSecond / frequency;
            }
            """;

        var reported = ReportedByRule.IdsOver(new FloatingPointInTierLAnalyzer(), source, tier: "L");

        Assert.That(reported, Is.Empty);
    }

    [Test]
    public void Over_AHalf_IsReported()
    {
        // Half is IEEE-754 binary floating point exactly as float and double are, so leaving it out would be
        // a hole the rule cannot see rather than a boundary it reports.
        const string source = """
            namespace Scratch;

            public class Ledger
            {
                private System.Half rate;
            }
            """;

        var reported = ReportedByRule.Over(new FloatingPointInTierLAnalyzer(), source, tier: "L");

        Assert.That(reported.Single().GetMessage(), Does.StartWith("The field 'rate' is a Half"));
    }

    [Test]
    public void Over_AConstructTheRuleDoesNotClassify_IsReportedNamingTheConstruct()
    {
        // The boundary rule: the rule names the constructs the repo uses, and anything else holding a
        // floating-point value is still an error, saying what construct it is rather than passing silently.
        const string source = """
            namespace Scratch;

            public class Ledger
            {
                public long Scale(long amount) => Take(amount switch { 0 => 1.5, _ => 2.5 });

                private static long Take(double scale) => 0;
            }
            """;

        var reported = ReportedByRule.Over(new FloatingPointInTierLAnalyzer(), source, tier: "L");
        var unclassified = reported.Single(IsNotTakesOwnParameter);

        Assert.That(
            unclassified.GetMessage(),
            Does.StartWith(
                "A double appears in a switch expression, a construct this rule does not classify, which "
                + "tier L code must not hold"));
    }
}
