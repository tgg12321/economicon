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
    public void Over_ArithmeticOnAValueConvertedOutForDisplay_IsReported()
    {
        // Why a publication's conversion to the numbers a frame draws from is the reader's own code and not
        // the sim's (work/m4-publication/goal.md, item 2): the boundary is the conversion operator's own
        // declaration and nothing past it, so a tier L assembly that converts a value and then works on the
        // result is refused, wherever the operator was declared.
        const string source = """
            using Economicon.Core;

            namespace Scratch;

            public static class Rows
            {
                public static long Scaled(Fixed64 value) => (long)((float)value * 2f);
            }
            """;

        var reported = ReportedByRule.Over(new FloatingPointInTierLAnalyzer(), source, tier: "L");

        Assert.Multiple(() =>
        {
            Assert.That(reported.Select(found => found.Id), Is.All.EqualTo("ECON0100"));
            Assert.That(
                reported.Select(found => found.GetMessage()),
                Has.Some.StartWith("Floating-point arithmetic over a float"));
        });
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

    // A tier L class holding floating point inside another type, which no source of it names: the shape the
    // adversary's probe built (round 1, finding 1). System.Numerics.Vector3 is three floats, and Normalize
    // and the + operator are the hardware-dependent float arithmetic the rule exists to stop, with no
    // float-typed expression anywhere in this source for the rule to see by name.
    private const string TwoVector3Fields = """
        using System.Numerics;

        namespace Scratch;

        public class Course
        {
            private Vector3 from;
            private Vector3 towards;

            public Vector3 Heading() => this.from + this.towards;

            public Vector3 Unit() => Vector3.Normalize(this.from);
        }
        """;

    [Test]
    public void Over_FloatingPointHeldInsideAnotherTypeInATierLAssembly_IsReported()
    {
        var reported = ReportedByRule.IdsOver(new FloatingPointInTierLAnalyzer(), TwoVector3Fields, tier: "L");

        Assert.That(reported, Is.Not.Empty.And.All.EqualTo("ECON0100"));
    }

    [Test]
    public void Over_FloatingPointHeldInsideAnotherTypeInATierAAssembly_IsNotReported()
    {
        var reported = ReportedByRule.IdsOver(new FloatingPointInTierLAnalyzer(), TwoVector3Fields, tier: "A");

        Assert.That(reported, Is.Empty);
    }

    [Test]
    public void Over_FloatingPointHeldInsideAnotherTypeInAnAssemblyWithNoTier_IsNotReported()
    {
        var reported = ReportedByRule.IdsOver(new FloatingPointInTierLAnalyzer(), TwoVector3Fields, tier: null);

        Assert.That(reported, Is.Empty);
    }

    [Test]
    public void Over_ArithmeticOverAValueThatHoldsFloatingPoint_IsReportedNamingTheType()
    {
        var reported = ReportedByRule.Over(new FloatingPointInTierLAnalyzer(), TwoVector3Fields, tier: "L");

        Assert.That(
            reported.Select(found => found.GetMessage()),
            Has.Some.StartsWith("Floating-point arithmetic over a Vector3, which holds floating point in "
                + "Vector3.X"));
    }

    // The framework's own value types that carry floating point without naming it in the source that uses
    // them. Vector3 and the matrices carry it in public fields the rule reads; Complex hides its two doubles
    // behind a placeholder in the reference assemblies a real build compiles against, so it is named.
    [TestCase("System.Numerics.Vector2", "Vector2")]
    [TestCase("System.Numerics.Vector3", "Vector3")]
    [TestCase("System.Numerics.Vector4", "Vector4")]
    [TestCase("System.Numerics.Quaternion", "Quaternion")]
    [TestCase("System.Numerics.Matrix3x2", "Matrix3x2")]
    [TestCase("System.Numerics.Matrix4x4", "Matrix4x4")]
    [TestCase("System.Numerics.Complex", "Complex")]
    [TestCase("System.Numerics.Plane", "Plane")]
    [TestCase("System.Runtime.InteropServices.NFloat", "NFloat")]
    public void Over_AFieldOfAFrameworkTypeThatHoldsFloatingPoint_IsReportedNamingTheType(
        string type, string named)
    {
        var source = $$"""
            namespace Scratch;

            public class Course
            {
                private {{type}} heading;
            }
            """;

        var reported = ReportedByRule.Over(new FloatingPointInTierLAnalyzer(), source, tier: "L");

        Assert.That(
            reported.Single().GetMessage(), Does.StartWith($"The field 'heading' is a {named}, which holds"));
    }

    // Every construct the acceptance names, over a struct this source declares with a float field: the type
    // is the test's own, so nothing but the walk into its fields can find the float.
    [TestCase("private Spot place;", "The field 'place'")]
    [TestCase("public Spot Place { get; }", "The property 'Place'")]
    [TestCase("public long Scale(Spot place) => 0;", "The parameter 'place'")]
    [TestCase("public Spot Place() => default;", "The return type of 'Place'")]
    [TestCase("public long Scale(long amount) { Spot place = default; return 0; }", "The local 'place'")]
    [TestCase("public long Scale(long amount) { var place = new Spot(); return 0; }", "The local 'place'")]
    public void Over_EachConstructHoldingATypeWithAFloatField_IsReportedNamingIt(string member, string named)
    {
        var source = $$"""
            namespace Scratch;

            public struct Spot
            {
                public float X;
            }

            public class Course
            {
                {{member}}
            }
            """;

        var reported = ReportedByRule.Over(new FloatingPointInTierLAnalyzer(), source, tier: "L");

        // Spot's own field is a float this source names, which is a report of its own, and a member whose
        // declared type holds floating point reports again where its body hands one back, as T2's record
        // already says of a member whose declared type is floating point itself.
        Assert.That(reported.Select(found => found.GetMessage()), Has.Some.StartsWith(named));
    }

    [Test]
    public void Over_AFieldOfATypeThatInheritsFloatState_IsReported()
    {
        // The float is on the base type, so only a walk that reads an inherited field finds it.
        const string source = """
            namespace Scratch;

            public class Spot
            {
                protected float x;
            }

            public sealed class Place : Spot
            {
            }

            public class Course
            {
                private Place place;
            }
            """;

        var reported = ReportedByRule.Over(new FloatingPointInTierLAnalyzer(), source, tier: "L");

        Assert.That(
            reported.Select(found => found.GetMessage()),
            Has.Some.StartsWith("The field 'place' is a Place, which holds floating point in Spot.x"));
    }

    [Test]
    public void Over_AFieldOfAFloatBearingStructAnAssemblyWithNoTierCompiled_IsReported()
    {
        // A game or a mod can compile a float-bearing struct in an assembly that sets no tier, where no rule
        // runs, and hold one in tier L state. The rule reads the struct's fields out of that assembly.
        var noTier = StampedCompilation.Of("public struct Spot { public float X; }", tier: null);
        const string source = """
            namespace Scratch;

            public class Course
            {
                private Spot place;
            }
            """;

        var reported = ReportedByRule.Over(
            [new FloatingPointInTierLAnalyzer()],
            StampedCompilation.Of(source, "L", noTier.ToMetadataReference()));

        Assert.That(
            reported.Single().GetMessage(),
            Does.StartWith("The field 'place' is a Spot, which holds floating point in Spot.X"));
    }

    [Test]
    public void Over_AStructOfLongsAndFixedPoint_IsNotReported()
    {
        // The same state written the allowed way: the walk goes through every field of it and finds nothing.
        const string source = """
            using Economicon.Core;

            namespace Scratch;

            public struct Spot
            {
                public long X;
                public Fixed64 Rate;
                public string Name;
            }

            public class Course
            {
                private Spot place;

                public long Scale(long amount) => DMath.Scale(amount, this.place.Rate) + this.place.X;
            }
            """;

        var reported = ReportedByRule.IdsOver(new FloatingPointInTierLAnalyzer(), source, tier: "L");

        Assert.That(reported, Is.Empty);
    }

    [Test]
    public void Over_AnExplicitConversionOutToATypeThatHoldsFloatingPoint_IsNotReported()
    {
        // The presentation boundary is an explicit conversion out (design section 5), and handing a position
        // to a renderer as a Vector3 is that conversion as much as handing a price out as a double is.
        const string source = """
            using System.Numerics;

            namespace Scratch;

            public readonly struct Place
            {
                private readonly long raw;

                public static explicit operator Vector3(Place value) => new Vector3(value.raw, 0, 0);
            }
            """;

        var reported = ReportedByRule.IdsOver(new FloatingPointInTierLAnalyzer(), source, tier: "L");

        Assert.That(reported, Is.Empty);
    }

    [Test]
    public void Over_ATypeTheRuleCannotSeeInside_IsReportedSayingSo()
    {
        // dynamic is whatever it turns out to be at run time, so the rule cannot answer for it: it says so
        // rather than passing it silently.
        const string source = """
            namespace Scratch;

            public class Course
            {
                public long Scale(long amount)
                {
                    dynamic rate = amount;

                    return amount;
                }
            }
            """;

        var reported = ReportedByRule.Over(new FloatingPointInTierLAnalyzer(), source, tier: "L");

        Assert.That(
            reported.Single().GetMessage(),
            Does.StartWith("The local 'rate' is a dynamic, a type this rule cannot see inside"));
    }

    [Test]
    public void Over_AStructNestedDeeperThanTheWalkGoes_IsReportedSayingSo()
    {
        // The walk stops at a depth no type in the repo comes near, and says it stopped rather than
        // answering for what it did not read.
        var nested = string.Join(
            "\n",
            Enumerable.Range(0, 10).Select(level => $"public struct Spot{level} {{ public Spot{level + 1} In; }}"));
        var source = $$"""
            namespace Scratch;

            {{nested}}

            public struct Spot10
            {
                public long X;
            }

            public class Course
            {
                private Spot0 place;
            }
            """;

        var reported = ReportedByRule.Over(new FloatingPointInTierLAnalyzer(), source, tier: "L");

        Assert.That(
            reported.Select(found => found.GetMessage()),
            Has.Some.StartsWith("The field 'place' is a Spot0, a type this rule cannot see inside"));
    }
}
