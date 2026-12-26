// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;
using Economicon.Content.Tests;
using Economicon.Core;
using NUnit.Framework;

namespace Economicon.UI.Tests;

/// <summary>
/// Texts and languages as pack content (design section 10, goal work/m5-themes-text): one def per text and
/// language, loaded through the def registry and checked by the library's own stage. A text is reached by
/// ID in the language in use and falls back to the default language when that language has no wording for it.
/// </summary>
public class TextLoadTests
{
    private const string PlainLine = "testpack.themes:plain-line";

    private const string DefaultOnly = "testpack.themes:default-only";

    [Test]
    public void Load_AFolderPacksTexts_ReadsEveryValueOfTheOneWrittenAndWhereItCameFrom()
    {
        using var log = TextPacks.Log();
        var texts = TextPacks.Library(log);

        var load = TextPacks.Loaded(texts, TextPacks.CommittedPack);

        Assert.That(load.Errors, Is.Empty);
        var line = TextPacks.Text(texts, "testpack.themes:plain-line.en");
        Assert.Multiple(() =>
        {
            Assert.That(line.Text, Is.EqualTo(new NamespacedId(PlainLine)));
            Assert.That(line.Language, Is.EqualTo("en"));
            Assert.That(line.Value, Is.EqualTo("Test text one."));
            Assert.That(line.Where.Pack, Is.EqualTo("testpack.themes"));
            Assert.That(line.Where.Path, Is.EqualTo("defs/texts.json"));
        });
    }

    [Test]
    public void Load_ALanguageMarkedDefault_IsTheLanguageEveryTextFallsBackTo()
    {
        using var log = TextPacks.Log();
        var texts = TextPacks.Library(log);

        TextPacks.Loaded(texts, TextPacks.CommittedPack);

        Assert.Multiple(() =>
        {
            Assert.That(texts.DefaultLanguage, Is.EqualTo("en"));
            Assert.That(texts.Language, Is.EqualTo("en"), "nothing chosen yet, so the default is in use");
        });
    }

    [Test]
    public void Choose_ALanguageThePacksDeclare_PutsItsWordingInUse()
    {
        using var log = TextPacks.Log();
        var texts = TextPacks.Library(log);
        TextPacks.Loaded(texts, TextPacks.CommittedPack);

        texts.Choose("xx");

        Assert.That(TextPacks.Filled(texts, PlainLine), Is.EqualTo("Test text one, second language."));
    }

    [Test]
    public void Choose_ALanguageWithNoWordingForAText_FallsBackToTheDefaultLanguage()
    {
        using var log = TextPacks.Log();
        var texts = TextPacks.Library(log);
        TextPacks.Loaded(texts, TextPacks.CommittedPack);

        texts.Choose("xx");

        Assert.That(
            TextPacks.Filled(texts, DefaultOnly),
            Is.EqualTo("Test text only the default language has."));
    }

    [Test]
    public void Choose_ALanguageNoPackDeclares_Refuses()
    {
        using var log = TextPacks.Log();
        var texts = TextPacks.Library(log);
        TextPacks.Loaded(texts, TextPacks.CommittedPack);

        var refused = Assert.Throws<ArgumentException>(() => texts.Choose("qq"));

        Assert.That(refused!.Message, Does.Contain("qq"));
    }

    [Test]
    public void Load_NoPackNamesADefaultLanguage_TakesTheFirstLanguageDeclared()
    {
        using var folder = TestFolder.Create();
        using var log = TextPacks.Log();
        var texts = TextPacks.Library(log);

        var load = TextPacks.Written(
            texts,
            folder,
            """
            [
              { "type": "engine:ui-language", "id": "testpack.themes:second", "code": "xx",
                "isDefault": false },
              { "type": "engine:ui-language", "id": "testpack.themes:first", "code": "en",
                "isDefault": false }
            ]
            """);

        Assert.That(load.Errors, Is.Empty);
        Assert.That(texts.DefaultLanguage, Is.EqualTo("xx"));
    }

    [Test]
    public void Load_TwoPacksNamingADefaultLanguage_TakesTheLaterOneInLoadOrder()
    {
        using var folder = TestFolder.Create();
        using var log = TextPacks.Log();
        var texts = TextPacks.Library(log);

        var load = TextPacks.Written(
            texts,
            folder,
            ("testpack.themes",
                """
                [
                  { "type": "engine:ui-language", "id": "testpack.themes:first", "code": "en",
                    "isDefault": true }
                ]
                """),
            ("testpack.mod",
                """
                [
                  { "type": "engine:ui-language", "id": "testpack.mod:second", "code": "xx",
                    "isDefault": true }
                ]
                """));

        Assert.That(load.Errors, Is.Empty);
        Assert.That(texts.DefaultLanguage, Is.EqualTo("xx"));
    }

    [Test]
    public void Load_ATextNamingALanguageNoPackDeclares_SaysSoWithThePackFileAndLine()
    {
        using var folder = TestFolder.Create();
        using var log = TextPacks.Log();
        var texts = TextPacks.Library(log);

        var load = TextPacks.Written(
            texts,
            folder,
            """
            [
              { "type": "engine:ui-language", "id": "testpack.themes:first", "code": "en",
                "isDefault": true },
              {
                "type": "engine:ui-text",
                "id": "testpack.themes:a.qq",
                "text": "testpack.themes:a",
                "language": "qq",
                "value": "Test text."
              }
            ]
            """);

        var fault = load.Errors.Single();
        Assert.Multiple(() =>
        {
            Assert.That(fault.Kind, Is.EqualTo(ContentErrorKind.MissingReference));
            Assert.That(fault.Message, Does.Contain("qq"));
            Assert.That(fault.Where.Pack, Is.EqualTo("testpack.themes"));
            Assert.That(fault.Where.Path, Is.EqualTo("defs/texts.json"));
            Assert.That(fault.Where.Line, Is.EqualTo(8));
        });
    }

    [Test]
    public void Load_AFaultedLoad_LeavesTheLanguageAndTheTextsAlreadyInUseInUse()
    {
        using var folder = TestFolder.Create();
        using var log = TextPacks.Log();
        var texts = TextPacks.Library(log);
        TextPacks.Loaded(texts, TextPacks.CommittedPack);
        texts.Choose("xx");

        var load = TextPacks.Written(
            texts,
            folder,
            """
            [
              { "type": "engine:ui-text", "id": "testpack.themes:a.qq", "text": "testpack.themes:a",
                "language": "qq", "value": "Test text." }
            ]
            """);

        Assert.That(load.Errors, Is.Not.Empty);
        Assert.Multiple(() =>
        {
            Assert.That(texts.Language, Is.EqualTo("xx"));
            Assert.That(TextPacks.Filled(texts, PlainLine), Is.EqualTo("Test text one, second language."));
        });
    }
}
