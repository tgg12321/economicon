// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using NUnit.Framework;

namespace Economicon.UI.Tests;

/// <summary>
/// Reading a wording by ID from code, which is what a screen holding an ID shows instead of it: the name of
/// an action a key answers to, or anything else content names rather than the game's own code
/// (work/idle-game-polish/plan.json, T6).
/// </summary>
public class TextWordingTests
{
    private const string Plain = "testpack.themes:plain-line";

    private const string WithAName = "testpack.themes:with-a-name";

    private const string NoPackWordsIt = "testpack.themes:worded-by-nobody";

    [Test]
    public void Wording_ATextAPackWords_AnswersTheCharactersThatPackGaveIt()
    {
        using var log = TextPacks.Log();
        var texts = TextPacks.Library(log);
        TextPacks.Loaded(texts, TextPacks.CommittedPack);

        Assert.That(texts.Wording(new NamespacedId(Plain)), Is.EqualTo("Test text one."));
    }

    [Test]
    public void Wording_ATextInTheLanguageInUse_AnswersThatLanguagesWording()
    {
        using var log = TextPacks.Log();
        var texts = TextPacks.Library(log);
        TextPacks.Loaded(texts, TextPacks.CommittedPack);
        texts.Choose("xx");

        Assert.That(texts.Wording(new NamespacedId(Plain)), Is.EqualTo("Test text one, second language."));
    }

    /// <summary>
    /// A mod's own action is read as its ID until that mod words it, which is what the settings screen showed
    /// for every action before this task: it must be the ID and never nothing.
    /// </summary>
    [Test]
    public void Wording_ATextNoPackWords_AnswersTheIdItself()
    {
        using var log = TextPacks.Log();
        var texts = TextPacks.Library(log);
        TextPacks.Loaded(texts, TextPacks.CommittedPack);

        Assert.That(texts.Wording(new NamespacedId(NoPackWordsIt)), Is.EqualTo(NoPackWordsIt));
    }

    /// <summary>
    /// Nothing fills a placeholder of a wording read this way, so it is shown with its braces, exactly as a
    /// widget saying a wording nothing fills shows it, rather than silently leaving a gap.
    /// </summary>
    [Test]
    public void Wording_AWordingWithAPlaceholder_ShowsThePlaceholderWithItsBraces()
    {
        using var log = TextPacks.Log();
        var texts = TextPacks.Library(log);
        TextPacks.Loaded(texts, TextPacks.CommittedPack);

        Assert.That(texts.Wording(new NamespacedId(WithAName)), Is.EqualTo("Test text for {name}."));
    }

    /// <summary>
    /// A plain wording is the string the load already holds, so a screen that reads one whenever its reading
    /// moves takes nothing from the heap for it.
    /// </summary>
    [Test]
    public void Wording_ThePlainWordingTwice_AnswersTheSameStringBothTimes()
    {
        using var log = TextPacks.Log();
        var texts = TextPacks.Library(log);
        TextPacks.Loaded(texts, TextPacks.CommittedPack);

        Assert.That(
            texts.Wording(new NamespacedId(Plain)),
            Is.SameAs(texts.Wording(new NamespacedId(Plain))));
    }
}
