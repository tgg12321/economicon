// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;
using Economicon.Content.Tests;
using NUnit.Framework;

namespace Economicon.UI.Tests;

/// <summary>
/// What a pack of texts is refused for (goal work/m5-themes-text, <i>Done when</i>): a text worded twice in
/// one language, a placeholder that is not written the way one is, and a wording filling a placeholder the
/// language it falls back to has not. Each names the pack, the file and the line the value was written on.
/// </summary>
public class TextFaultTests
{
    private const string OneLanguage =
        """{ "type": "engine:ui-language", "id": "testpack.themes:first", "code": "en", "isDefault": true },""";

    [Test]
    public void Load_ATextWordedTwiceInOneLanguage_SaysSoAndNamesBothDefs()
    {
        var fault = TheFaultOf(
            $$"""
            [
              {{OneLanguage}}
              { "type": "engine:ui-text", "id": "testpack.themes:a.en", "text": "testpack.themes:a",
                "language": "en", "value": "Test text." },
              { "type": "engine:ui-text", "id": "testpack.themes:again.en", "text": "testpack.themes:a",
                "language": "en", "value": "Test text again." }
            ]
            """);

        Assert.Multiple(() =>
        {
            Assert.That(fault.Kind, Is.EqualTo(ContentErrorKind.TextWordedTwiceInOneLanguage));
            Assert.That(fault.Message, Does.Contain("testpack.themes:a.en"));
            Assert.That(fault.Where.Pack, Is.EqualTo(TextPacks.Pack));
            Assert.That(fault.Where.Path, Is.EqualTo(TextPacks.DefsFile));
            Assert.That(fault.Where.Line, Is.EqualTo(5), "the second def's own text field");
        });
    }

    [TestCase("Test text for {name.", "never closes")]
    [TestCase("Test text }for name.", "closing brace with no placeholder open")]
    [TestCase("Test text for {}.", "names a value between its braces")]
    [TestCase("Test text for {a{b}.", "holds no brace of its own")]
    public void Load_APlaceholderNotWrittenAsOne_SaysSoWithThePackFileAndLine(string value, string says)
    {
        var fault = TheFaultOf(
            $$"""
            [
              {{OneLanguage}}
              { "type": "engine:ui-text", "id": "testpack.themes:a.en", "text": "testpack.themes:a",
                "language": "en", "value": "{{value}}" }
            ]
            """);

        Assert.Multiple(() =>
        {
            Assert.That(fault.Kind, Is.EqualTo(ContentErrorKind.MalformedPlaceholder));
            Assert.That(fault.Message, Does.Contain(says));
            Assert.That(fault.Where.Pack, Is.EqualTo(TextPacks.Pack));
            Assert.That(fault.Where.Line, Is.EqualTo(4), "the value field of the def that holds it");
        });
    }

    [Test]
    public void Load_AWordingUsingAPlaceholderTheFallbackLacks_SaysSoAndNamesTheOnesItHas()
    {
        var fault = TheFaultOf(
            """
            [
              { "type": "engine:ui-language", "id": "testpack.themes:first", "code": "en",
                "isDefault": true },
              { "type": "engine:ui-language", "id": "testpack.themes:second", "code": "xx",
                "isDefault": false },
              { "type": "engine:ui-text", "id": "testpack.themes:a.en", "text": "testpack.themes:a",
                "language": "en", "value": "Test text for {name}." },
              { "type": "engine:ui-text", "id": "testpack.themes:a.xx", "text": "testpack.themes:a",
                "language": "xx", "value": "Test text for {name} of {count}." }
            ]
            """);

        Assert.Multiple(() =>
        {
            Assert.That(fault.Kind, Is.EqualTo(ContentErrorKind.PlaceholderTheFallbackLacks));
            Assert.That(fault.Message, Does.Contain("{count}"));
            Assert.That(fault.Message, Does.Contain("{name}"), "the placeholders the fallback does have");
            Assert.That(fault.Where.Line, Is.EqualTo(9), "the value field of the wording that uses it");
        });
    }

    [TestCase("EN", "does not start with a letter")]
    [TestCase("", "it is empty")]
    [TestCase("en_gb", "is no character a code holds")]
    public void Load_ALanguageCodeThatIsNoCode_SaysSoWithThePackFileAndLine(string code, string says)
    {
        var fault = TheFaultOf(
            $$"""
            [
              { "type": "engine:ui-language", "id": "testpack.themes:first", "code": "{{code}}",
                "isDefault": true }
            ]
            """);

        Assert.Multiple(() =>
        {
            Assert.That(fault.Kind, Is.EqualTo(ContentErrorKind.WrongFieldType));
            Assert.That(fault.Message, Does.Contain(says));
            Assert.That(fault.Where.Line, Is.EqualTo(2), "the code field of the def that holds it");
        });
    }

    [Test]
    public void Load_AModPatchingOneWording_TakesThePatchedWordingAndLeavesTheRest()
    {
        using var folder = TestFolder.Create();
        using var log = TextPacks.Log();
        var texts = TextPacks.Library(log);

        var load = TextPacks.Written(
            texts,
            folder,
            (TextPacks.Pack,
                $$"""
                [
                  {{OneLanguage}}
                  { "type": "engine:ui-text", "id": "testpack.themes:a.en", "text": "testpack.themes:a",
                    "language": "en", "value": "Test text." },
                  { "type": "engine:ui-text", "id": "testpack.themes:b.en", "text": "testpack.themes:b",
                    "language": "en", "value": "Test text two." }
                ]
                """),
            ("testpack.mod",
                """
                [
                  { "type": "engine:ui-text", "id": "testpack.themes:a.en",
                    "patch": { "value": "Test text the mod words." } }
                ]
                """));

        Assert.That(load.Errors, Is.Empty);
        Assert.Multiple(() =>
        {
            Assert.That(
                TextPacks.Filled(texts, "testpack.themes:a"), Is.EqualTo("Test text the mod words."));
            Assert.That(TextPacks.Filled(texts, "testpack.themes:b"), Is.EqualTo("Test text two."));
        });
    }

    private static ContentError TheFaultOf(string defs)
    {
        using var folder = TestFolder.Create();
        using var log = TextPacks.Log();
        var texts = TextPacks.Library(log);
        var load = TextPacks.Written(texts, folder, defs);
        return load.Errors.Single();
    }
}
