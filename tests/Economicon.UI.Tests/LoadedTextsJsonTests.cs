// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using NUnit.Framework;

namespace Economicon.UI.Tests;

/// <summary>
/// The loaded texts as JSON (visibility rule): an agent reads which languages a load brought, which one is in
/// use, which one a text falls back to, and the wording of every text with the pack, file and line it came
/// from, without a window to look at.
/// </summary>
public class LoadedTextsJsonTests
{
    private static readonly string[] TheTwoLanguagesOfTheCommittedPack = ["en", "xx"];

    private static readonly string[] TheTwoWordingsOfThatText =
        ["Test text for {name}.", "{name}: test text, second language."];

    [Test]
    public void Write_TheCommittedPack_NamesTheLanguagesTheLanguageInUseAndTheOneTextsFallBackTo()
    {
        var written = TheJsonOf("xx");

        Assert.Multiple(() =>
        {
            Assert.That(written.GetProperty("language").GetString(), Is.EqualTo("xx"));
            Assert.That(written.GetProperty("defaultLanguage").GetString(), Is.EqualTo("en"));
            Assert.That(
                written.GetProperty("languages").EnumerateArray()
                    .Select(each => each.GetProperty("code").GetString()),
                Is.EqualTo(TheTwoLanguagesOfTheCommittedPack), "sorted by code, the content's own order");
        });
    }

    [Test]
    public void Write_ATextWordedInTwoLanguages_WritesBothWithTheDefTheFileAndTheLine()
    {
        var written = TheJsonOf("en");

        var wordings = TheText(written, "testpack.themes:with-a-name").GetProperty("wordings");
        Assert.Multiple(() =>
        {
            Assert.That(
                wordings.EnumerateArray().Select(each => each.GetProperty("value").GetString()),
                Is.EqualTo(TheTwoWordingsOfThatText));
            var first = wordings[0];
            Assert.That(first.GetProperty("def").GetString(), Is.EqualTo("testpack.themes:with-a-name.en"));
            Assert.That(first.GetProperty("pack").GetString(), Is.EqualTo("testpack.themes"));
            Assert.That(first.GetProperty("file").GetString(), Is.EqualTo("defs/texts.json"));
            Assert.That(first.GetProperty("line").GetInt32(), Is.Positive);
        });
    }

    [Test]
    public void Write_EveryText_CarriesTheNumberAWidgetReadsItBy()
    {
        var written = TheJsonOf("en");

        var numbers = written.GetProperty("texts").EnumerateArray()
            .Select(each => each.GetProperty("number").GetInt32())
            .ToList();
        Assert.That(numbers, Is.EqualTo(Enumerable.Range(0, numbers.Count)), "one number each, from zero");
    }

    [Test]
    public void Write_ALanguageAGameWritesNumbersForItself_SaysSoAndLeavesTheOthersOnTheDefault()
    {
        using var log = TextPacks.Log();
        var texts = TextPacks.Library(log);
        TextPacks.Loaded(texts, TextPacks.CommittedPack);
        texts.FormatNumbersOf("xx", static (TextNumber number, Span<char> into, out int written) =>
        {
            written = 0;
            return false;
        });

        var written = new MemoryStream();
        LoadedTextsJson.Write(texts, written);

        var languages = JsonDocument.Parse(written.ToArray()).RootElement.GetProperty("languages");
        Assert.Multiple(() =>
        {
            Assert.That(TheLanguage(languages, "en").GetProperty("ownNumberFormat").GetBoolean(), Is.False);
            Assert.That(TheLanguage(languages, "xx").GetProperty("ownNumberFormat").GetBoolean(), Is.True);
        });
    }

    private static JsonElement TheLanguage(JsonElement languages, string code) =>
        languages.EnumerateArray()
            .Single(each => string.Equals(each.GetProperty("code").GetString(), code, StringComparison.Ordinal));

    private static JsonElement TheText(JsonElement written, string text) =>
        written.GetProperty("texts").EnumerateArray()
            .Single(each => string.Equals(each.GetProperty("text").GetString(), text, StringComparison.Ordinal));

    private static JsonElement TheJsonOf(string language)
    {
        using var log = TextPacks.Log();
        var texts = TextPacks.Library(log);
        var load = TextPacks.Loaded(texts, TextPacks.CommittedPack);
        Assert.That(load.Errors, Is.Empty);
        texts.Choose(language);

        var written = new MemoryStream();
        LoadedTextsJson.Write(texts, written);
        return JsonDocument.Parse(written.ToArray()).RootElement.Clone();
    }
}
