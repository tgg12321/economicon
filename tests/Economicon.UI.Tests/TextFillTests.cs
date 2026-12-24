// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content.Tests;
using Economicon.Core;
using NUnit.Framework;

namespace Economicon.UI.Tests;

/// <summary>
/// Filling a text's placeholders from code (goal work/m5-themes-text, <i>Placeholders</i>): a wording is
/// parsed into literal parts and slots once at load, filling writes into a buffer the caller owns, a brace
/// of the wording's own is written doubled, and a result too long for the buffer is cut and counted.
/// </summary>
public class TextFillTests
{
    private const string WithAName = "testpack.themes:with-a-name";

    private const string WithBraces = "testpack.themes:with-braces";

    [Test]
    public void Fill_APlaceholderTheValuesName_PutsTheValueWhereTheWordingHasIt()
    {
        using var log = TextPacks.Log();
        var texts = TextPacks.Library(log);
        TextPacks.Loaded(texts, TextPacks.CommittedPack);

        var filled = TextPacks.Filled(texts, WithAName, ("name", "a value"));

        Assert.That(filled, Is.EqualTo("Test text for a value."));
    }

    [Test]
    public void Fill_AWordingWithTheSlotElsewhere_PutsTheValueWhereThatWordingHasIt()
    {
        using var log = TextPacks.Log();
        var texts = TextPacks.Library(log);
        TextPacks.Loaded(texts, TextPacks.CommittedPack);
        texts.Choose("xx");

        var filled = TextPacks.Filled(texts, WithAName, ("name", "a value"));

        Assert.That(filled, Is.EqualTo("a value: test text, second language."));
    }

    [Test]
    public void Fill_AWordingWithDoubledBraces_ShowsOneBraceOfItsOwn()
    {
        using var log = TextPacks.Log();
        var texts = TextPacks.Library(log);
        TextPacks.Loaded(texts, TextPacks.CommittedPack);

        var filled = TextPacks.Filled(texts, WithBraces);

        Assert.That(filled, Is.EqualTo("Test text with {braces} in it."));
    }

    [Test]
    public void Fill_APlaceholderNoValueNames_ShowsThePlaceholderItself()
    {
        using var log = TextPacks.Log();
        var texts = TextPacks.Library(log);
        TextPacks.Loaded(texts, TextPacks.CommittedPack);

        var filled = TextPacks.Filled(texts, WithAName);

        Assert.That(filled, Is.EqualTo("Test text for {name}."));
    }

    [Test]
    public void Fill_AResultLongerThanTheBuffer_IsCutToFitAndCounted()
    {
        using var log = TextPacks.Log();
        var texts = TextPacks.Library(log);
        TextPacks.Loaded(texts, TextPacks.CommittedPack);
        Span<char> into = new char[10];

        var written = texts.Fill(texts.NumberOf(new NamespacedId(WithAName)), into, new TextValue("name", "x"));

        var filled = new string(into[..written]);
        Assert.Multiple(() =>
        {
            Assert.That(filled, Is.EqualTo("Test text "));
            Assert.That(texts.CutTexts, Is.EqualTo(1));
        });
    }

    [Test]
    public void Fill_ACutResult_NeverEndsInsideACharacterWrittenAsTwo()
    {
        using var folder = TestFolder.Create();
        using var log = TextPacks.Log();
        var texts = TextPacks.Library(log);
        TextPacks.Written(
            texts,
            folder,
            """
            [
              { "type": "engine:ui-language", "id": "testpack.themes:first", "code": "en",
                "isDefault": true },
              { "type": "engine:ui-text", "id": "testpack.themes:a.en", "text": "testpack.themes:a",
                "language": "en", "value": "ab\uD83D\uDE00" }
            ]
            """);
        Span<char> into = new char[3];

        var written = texts.Fill(texts.NumberOf(new NamespacedId("testpack.themes:a")), into);

        var filled = new string(into[..written]);
        Assert.Multiple(() =>
        {
            Assert.That(filled, Is.EqualTo("ab"), "the half character is dropped");
            Assert.That(texts.CutTexts, Is.EqualTo(1));
        });
    }

    [Test]
    public void Fill_ATextNoPackWords_ShowsItsIdAndLogsItOnce()
    {
        var lines = new MemoryStream();
        using (var log = TextPacks.Log(lines))
        {
            var texts = TextPacks.Library(log);
            TextPacks.Loaded(texts, TextPacks.CommittedPack);

            var filled = TextPacks.Filled(texts, "testpack.themes:nothing-words-this");
            TextPacks.Filled(texts, "testpack.themes:nothing-words-this");

            Assert.That(filled, Is.EqualTo("testpack.themes:nothing-words-this"));
        }

        Assert.That(LoggedLines.Of(lines), Has.Length.EqualTo(1));
    }

    [Test]
    public void Fill_ATextWordedInNeitherTheChosenNorTheDefaultLanguage_ShowsItsIdAndLogsItOnce()
    {
        using var folder = TestFolder.Create();
        var lines = new MemoryStream();
        using (var log = TextPacks.Log(lines))
        {
            var texts = TextPacks.Library(log);
            TextPacks.Written(
                texts,
                folder,
                """
                [
                  { "type": "engine:ui-language", "id": "testpack.themes:first", "code": "en",
                    "isDefault": true },
                  { "type": "engine:ui-language", "id": "testpack.themes:second", "code": "xx",
                    "isDefault": false },
                  { "type": "engine:ui-language", "id": "testpack.themes:third", "code": "zz",
                    "isDefault": false },
                  { "type": "engine:ui-text", "id": "testpack.themes:a.zz", "text": "testpack.themes:a",
                    "language": "zz", "value": "Test text." }
                ]
                """);
            texts.Choose("xx");

            var filled = TextPacks.Filled(texts, "testpack.themes:a");
            TextPacks.Filled(texts, "testpack.themes:a");

            Assert.That(filled, Is.EqualTo("testpack.themes:a"));
        }

        Assert.That(LoggedLines.Of(lines), Has.Length.EqualTo(1));
    }
}
