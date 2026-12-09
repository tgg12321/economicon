// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Quality.Tests;

// An ID is an identity: its order and its equality are the bytes of its text and nothing else, because the
// schedule breaks ties between systems by that order (design section 4.4) and a tie broken one way on one
// machine and another way on another would be two different games.
public class OrdinalTextInNamespacedIdTests
{
    private const string ComparesByTheCurrentCulture = """
        namespace Scratch;

        public static class Id
        {
            public static int Order(string left, string right) =>
                string.Compare(left, right, StringComparison.CurrentCulture);
        }
        """;

    private const string ComparesByTheBytes = """
        namespace Scratch;

        public static class Id
        {
            public static int Order(string left, string right) => string.CompareOrdinal(left, right);

            public static bool Same(string left, string right) =>
                string.Equals(left, right, StringComparison.Ordinal);

            public static int Colon(string text) => text.IndexOf(':');
        }
        """;

    private const string OnlyTalksAboutCulturesInComments = """
        // Never ToLower: the Turkish dotless i lowercases to itself, so a CultureInfo decides the answer.
        /// <summary>Compared by the bytes, never by the CurrentCulture.</summary>
        public static string Name => "a CultureInfo and a ToUpper in text, not in code";
        """;

    private static readonly string[] TheComparisonOnLineSix =
        ["Id.cs:6: string.Compare(left, right, StringComparison.CurrentCulture);"];

    private static readonly string[] TheOneSourceFile = ["NamespacedId.cs"];

    [Test]
    public void NamespacedIdSources_CompareAndFoldTextByItsBytesAlone()
    {
        var uses = NamespacedIdSources.CultureSensitiveTextUses();

        Assert.That(
            uses,
            Is.Empty,
            $"A language's rules reach the identity of an ID:{Environment.NewLine}{string.Join(Environment.NewLine, uses)}");
    }

    [Test]
    public void NamespacedIdSources_AreFoundByTheDeclarationRatherThanListed()
    {
        Assert.That(NamespacedIdSources.Paths.Select(Path.GetFileName), Is.EqualTo(TheOneSourceFile));
    }

    [Test]
    public void In_ASourceThatComparesByTheCurrentCulture_NamesTheFileTheLineAndTheCode()
    {
        var uses = CultureSensitiveTextUse.In("Id.cs", ComparesByTheCurrentCulture);

        Assert.That(uses.Select(use => use.ToString()), Is.EqualTo(TheComparisonOnLineSix));
    }

    [Test]
    public void In_ASourceThatComparesByTheBytes_FindsNothing()
    {
        Assert.That(CultureSensitiveTextUse.In("Id.cs", ComparesByTheBytes), Is.Empty);
    }

    [Test]
    public void In_ASourceThatOnlyTalksAboutCulturesInCommentsAndText_FindsNothing()
    {
        Assert.That(CultureSensitiveTextUse.In("Name.cs", OnlyTalksAboutCulturesInComments), Is.Empty);
    }
}
