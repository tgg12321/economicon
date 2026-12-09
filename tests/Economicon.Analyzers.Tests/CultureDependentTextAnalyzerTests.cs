// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Analyzers.Tests;

/// <summary>
/// Design section 5: parsing, formatting and comparing text in simulation code are culture-invariant. A
/// number written or read by the machine's language, and text ordered by a language's rules, differ between
/// two PCs whose users chose different languages - and linguistic comparison differs with the Unicode library
/// the OS ships even when the language is the same.
/// </summary>
public class CultureDependentTextAnalyzerTests
{
    private const string ANumberFormattedWithoutACulture = """
        namespace Scratch;

        public static class Ledger
        {
            public static string Show(long amount) => amount.ToString();
        }
        """;

    // EntityId.Parse and EntityId.ToString, which say which culture they mean at every call.
    private const string TheInvariantForm = """
        using System;
        using System.Globalization;

        namespace Scratch;

        public static class Ledger
        {
            public static string Show(long amount) =>
                FormattableString.Invariant($"{amount} in {Mark}");

            public static string Padded(long amount) => amount.ToString("D4", CultureInfo.InvariantCulture);

            public static long Read(string text) =>
                long.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var amount)
                    ? amount
                    : 0;

            private static string Mark => "coin";
        }
        """;

    // NamespacedId and MetricSampler: every search and comparison says ordinal, and a character search is
    // ordinal with nothing to say.
    private const string TheOrdinalForm = """
        using System;

        namespace Scratch;

        public static class Ledger
        {
            public static bool Same(string left, string right) =>
                string.Equals(left, right, StringComparison.Ordinal);

            public static int Order(string left, string right) => string.CompareOrdinal(left, right);

            public static int Colon(string text) => text.IndexOf(':');

            public static int Mark(string text) => text.IndexOf("#", StringComparison.Ordinal);

            public static bool Owned(string text) => text.StartsWith("base", StringComparison.Ordinal);
        }
        """;

    [TestCase("L")]
    [TestCase("A")]
    public void Over_ANumberFormattedWithoutACultureInASimAssembly_IsReported(string tier)
    {
        var reported = ReportedByRule.IdsOver(
            new CultureDependentTextAnalyzer(), ANumberFormattedWithoutACulture, tier);

        Assert.That(reported.Single(), Is.EqualTo("ECON0105"));
    }

    [Test]
    public void Over_ANumberFormattedWithoutACulture_NamesTheCallAndTheInvariantFormToUse()
    {
        var reported = ReportedByRule.Over(
            new CultureDependentTextAnalyzer(), ANumberFormattedWithoutACulture, tier: "L");

        Assert.That(
            reported.Single().GetMessage(),
            Is.EqualTo(
                "'long.ToString()' is called without a culture, which tier L simulation code must not do: "
                + "the machine's language would decide the result. Pass CultureInfo.InvariantCulture to "
                + "format or parse, StringComparison.Ordinal to compare, and wrap an interpolated string in "
                + "FormattableString.Invariant."));
    }

    [Test]
    public void Over_ANumberFormattedWithoutACultureInAProjectWithNoTier_IsNotReported()
    {
        var reported = ReportedByRule.IdsOver(
            new CultureDependentTextAnalyzer(), ANumberFormattedWithoutACulture, tier: null);

        Assert.That(reported, Is.Empty);
    }

    [TestCase(TheInvariantForm)]
    [TestCase(TheOrdinalForm)]
    public void Over_TheFormThatSaysWhichCultureItMeans_IsNotReported(string source)
    {
        var reported = ReportedByRule.IdsOver(new CultureDependentTextAnalyzer(), source, tier: "L");

        Assert.That(reported, Is.Empty);
    }

    [TestCase("long.Parse(text)")]
    [TestCase("long.TryParse(text, out var amount) ? amount : 0")]
    public void Over_ANumberReadWithoutACulture_IsReported(string read)
    {
        var reported = ReportedByRule.IdsOver(
            new CultureDependentTextAnalyzer(),
            $$"""
            namespace Scratch;

            public static class Ledger
            {
                public static long Read(string text) => {{read}};
            }
            """,
            tier: "L");

        Assert.That(reported.Single(), Is.EqualTo("ECON0105"));
    }

    // The overloads that take a start index are linguistic too, which is the trap: EntityId.Parse searches
    // for its mark with the character overload, where the same arguments are ordinal and nothing is
    // reported (see TheOrdinalForm).
    [TestCase("text.IndexOf(\"#\", 1)", "string.IndexOf(string, int)")]
    [TestCase("text.LastIndexOf(\"#\")", "string.LastIndexOf(string)")]
    [TestCase("string.Compare(text, \"#\")", "string.Compare(string, string)")]
    [TestCase("text.CompareTo(\"#\")", "string.CompareTo(string)")]
    public void Over_TextComparedByALanguagesRules_NamesTheCall(string compared, string named)
    {
        var reported = ReportedByRule.Over(
            new CultureDependentTextAnalyzer(),
            $$"""
            namespace Scratch;

            public static class Ledger
            {
                public static int Mark(string text) => {{compared}};
            }
            """,
            tier: "L");

        Assert.That(
            reported.Single().GetMessage(),
            Does.StartWith($"'{named}' compares text by a language's rules"));
    }

    [TestCase("text.StartsWith(\"base\")")]
    [TestCase("text.EndsWith(\"mod\")")]
    public void Over_AStringSearchedForByALanguagesRules_IsReported(string searched)
    {
        var reported = ReportedByRule.IdsOver(
            new CultureDependentTextAnalyzer(),
            $$"""
            namespace Scratch;

            public static class Ledger
            {
                public static bool Mark(string text) => {{searched}};
            }
            """,
            tier: "L");

        Assert.That(reported.Single(), Is.EqualTo("ECON0105"));
    }

    [TestCase("text.ToLower()", 1)]
    [TestCase("text.ToUpper()", 1)]
    [TestCase("text.ToLowerInvariant()", 0)]
    [TestCase("text.ToUpperInvariant()", 0)]
    public void Over_TextFolded_IsReportedOnlyWithoutAnInvariantForm(string folded, int reports)
    {
        var reported = ReportedByRule.IdsOver(
            new CultureDependentTextAnalyzer(),
            $$"""
            namespace Scratch;

            public static class Ledger
            {
                public static string Fold(string text) => {{folded}};
            }
            """,
            tier: "L");

        Assert.That(reported, Has.Length.EqualTo(reports));
    }

    // StringComparison.InvariantCulture is reported with the rest: it still asks the OS's Unicode library
    // for a linguistic order, which differs with the library's version.
    [TestCase("StringComparison.CurrentCulture")]
    [TestCase("StringComparison.CurrentCultureIgnoreCase")]
    [TestCase("StringComparison.InvariantCulture")]
    public void Over_AComparisonThatIsNotOrdinal_NamesTheValue(string comparison)
    {
        var reported = ReportedByRule.Over(
            new CultureDependentTextAnalyzer(),
            $$"""
            using System;

            namespace Scratch;

            public static class Ledger
            {
                public static bool Same(string left, string right) =>
                    string.Equals(left, right, {{comparison}});
            }
            """,
            tier: "L");

        Assert.That(reported.Single().GetMessage(), Does.StartWith($"'{comparison}' is named"));
    }

    [TestCase("StringComparison.Ordinal")]
    [TestCase("StringComparison.OrdinalIgnoreCase")]
    public void Over_AnOrdinalComparison_IsNotReported(string comparison)
    {
        var reported = ReportedByRule.IdsOver(
            new CultureDependentTextAnalyzer(),
            $$"""
            using System;

            namespace Scratch;

            public static class Ledger
            {
                public static bool Same(string left, string right) =>
                    string.Equals(left, right, {{comparison}});
            }
            """,
            tier: "L");

        Assert.That(reported, Is.Empty);
    }

    [TestCase("CultureInfo.CurrentCulture", "'CultureInfo.CurrentCulture' is named")]
    [TestCase("new CultureInfo(\"de-DE\")", "A CultureInfo is made for a named language")]
    public void Over_ACultureThatIsNotTheInvariantOne_SaysWhichCultureItFound(
        string culture, string finding)
    {
        var reported = ReportedByRule.Over(
            new CultureDependentTextAnalyzer(),
            $$"""
            using System.Globalization;

            namespace Scratch;

            public static class Ledger
            {
                public static string Show(long amount) => amount.ToString({{culture}});
            }
            """,
            tier: "L");

        Assert.That(reported.Select(found => found.GetMessage()), Has.Some.StartsWith(finding));
    }

    [Test]
    public void Over_AComparerThatIsNotOrdinal_IsReported()
    {
        var reported = ReportedByRule.Over(
            new CultureDependentTextAnalyzer(),
            """
            using System;

            namespace Scratch;

            public static class Ledger
            {
                public static int Order(string left, string right) =>
                    StringComparer.CurrentCulture.Compare(left, right);
            }
            """,
            tier: "L");

        Assert.That(
            reported.Single().GetMessage(), Does.StartWith("'StringComparer.CurrentCulture' is named"));
    }

    [TestCase("long", "a long")]
    [TestCase("int", "an int")]
    public void Over_AnInterpolatedStringHoldingANumber_NamesTheHoleAndItsType(string held, string named)
    {
        var reported = ReportedByRule.Over(
            new CultureDependentTextAnalyzer(),
            $$"""
            namespace Scratch;

            public static class Ledger
            {
                public static string Show({{held}} amount) => $"{amount} coins";
            }
            """,
            tier: "L");

        Assert.That(
            reported.Single().GetMessage(),
            Does.StartWith($"The hole 'amount' of an interpolated string formats {named} without a culture"));
    }

    [TestCase("""FormattableString.Invariant($"{amount} coins")""")]
    [TestCase("""string.Create(CultureInfo.InvariantCulture, $"{amount} coins")""")]
    public void Over_AnInterpolatedStringHandedTheInvariantCulture_IsNotReported(string written)
    {
        var reported = ReportedByRule.IdsOver(
            new CultureDependentTextAnalyzer(),
            $$"""
            using System;
            using System.Globalization;

            namespace Scratch;

            public static class Ledger
            {
                public static string Show(long amount) => {{written}};
            }
            """,
            tier: "L");

        Assert.That(reported, Is.Empty);
    }

    // What the engine's own exception messages hold: text, a character, an enum member and a type whose
    // ToString is its own. None of them asks a culture for anything.
    [Test]
    public void Over_AnInterpolatedStringHoldingNothingACultureFormats_IsNotReported()
    {
        var reported = ReportedByRule.IdsOver(
            new CultureDependentTextAnalyzer(),
            """
            namespace Scratch;

            public enum Phase { Open, Closed }

            public readonly struct Good
            {
                public override string ToString() => "good";
            }

            public static class Ledger
            {
                public static string Show(string pack, char mark, Phase phase, Good good) =>
                    $"{pack}{mark} is {phase} for {good}";
            }
            """,
            tier: "L");

        Assert.That(reported, Is.Empty);
    }

    // Enum.ToString's overload taking a culture is obsolete because the culture is ignored, so the enum is
    // the same text everywhere and there is nothing to report. Exception.ToString has no such overload at all.
    [TestCase("phase.ToString()")]
    [TestCase("error.ToString()")]
    public void Over_AToStringNoCultureReaches_IsNotReported(string shown)
    {
        var reported = ReportedByRule.IdsOver(
            new CultureDependentTextAnalyzer(),
            $$"""
            using System;

            namespace Scratch;

            public enum Phase { Open, Closed }

            public static class Ledger
            {
                public static string Show(Phase phase, Exception error) => {{shown}};
            }
            """,
            tier: "L");

        Assert.That(reported, Is.Empty);
    }
}
