// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content.Tests;
using Economicon.Platform;
using NUnit.Framework;

namespace Economicon.UI.Tests;

/// <summary>
/// The language as one of the player's own settings: declared over the languages the loaded packs bring,
/// saved with the rest, and put in use at the next start (work/window-settings/plan.json, T5).
/// </summary>
public class LanguageSettingTests
{
    private const string Default = "en";
    private const string Second = "xx";

    [Test]
    public void UseTheLanguageSetting_OverTheLoadedPacks_DeclaresOneOptionPerLanguageAndDefaultsToTheFallback()
    {
        using var log = TextPacks.Log();
        var texts = TextPacks.Library(log);
        TextPacks.Loaded(texts, TextPacks.CommittedPack);
        var settings = new PlayerSettings();

        var language = texts.UseTheLanguageSetting(settings);

        Assert.Multiple(() =>
        {
            Assert.That(language.Id, Is.EqualTo(TextLibrary.LanguageSettingId));
            Assert.That(language.Options, Is.EqualTo(new[] { Default, Second }));
            Assert.That(language.Default, Is.EqualTo(Default), "the language every text falls back to");
            Assert.That(language.Chosen, Is.EqualTo(Default));
        });
    }

    [Test]
    public void SetChoice_OfTheLanguage_SaysThePlayerSeesItAtTheNextStart()
    {
        using var log = TextPacks.Log();
        var texts = TextPacks.Library(log);
        TextPacks.Loaded(texts, TextPacks.CommittedPack);
        var settings = new PlayerSettings();
        var language = texts.UseTheLanguageSetting(settings);

        var effect = settings.SetChoice(TextLibrary.LanguageSettingId, Second);

        Assert.Multiple(() =>
        {
            Assert.That(effect, Is.EqualTo(SettingEffect.AtTheNextStart));
            Assert.That(language.Effect, Is.EqualTo(SettingEffect.AtTheNextStart));
            Assert.That(texts.Language, Is.EqualTo(Default), "every wording was loaded in the language in use");
        });
    }

    [Test]
    public void UseTheLanguageSetting_AtTheNextStartOverTheSameFolder_PutsTheLanguageTheLastRunChoseInUse()
    {
        using var folder = TestFolder.Create();
        var where = PlayerFolder.At(folder.Path);
        TheLastRunChose(Second, where);

        using var log = TextPacks.Log();
        var texts = TextPacks.Library(log);
        TextPacks.Loaded(texts, TextPacks.CommittedPack);
        var settings = new PlayerSettings();
        using var file = new SettingsFile(where, settings);
        var language = texts.UseTheLanguageSetting(settings, file);

        Assert.Multiple(() =>
        {
            Assert.That(language.Chosen, Is.EqualTo(Second));
            Assert.That(texts.Language, Is.EqualTo(Second), "the wording the player reads");
        });
    }

    [Test]
    public void UseTheLanguageSetting_WithNoFileToReadFrom_PutsTheLanguageEveryTextFallsBackToInUse()
    {
        using var log = TextPacks.Log();
        var texts = TextPacks.Library(log);
        TextPacks.Loaded(texts, TextPacks.CommittedPack);

        var language = texts.UseTheLanguageSetting(new PlayerSettings());

        Assert.Multiple(() =>
        {
            Assert.That(language.Chosen, Is.EqualTo(Default));
            Assert.That(texts.Language, Is.EqualTo(Default));
        });
    }

    [Test]
    public void UseTheLanguageSetting_BeforeAnyPackIsLoaded_IsRefusedSayingThereIsNoLanguageToChooseFrom()
    {
        using var log = TextPacks.Log();
        var texts = TextPacks.Library(log);

        var refused = Assert.Throws<InvalidOperationException>(
            () => texts.UseTheLanguageSetting(new PlayerSettings()));

        Assert.That(refused!.Message, Does.Contain("language"));
    }

    // A run that chose a language and closed, leaving its file in the player's folder.
    private static void TheLastRunChose(string language, PlayerFolder where)
    {
        using var log = TextPacks.Log();
        var texts = TextPacks.Library(log);
        TextPacks.Loaded(texts, TextPacks.CommittedPack);
        var settings = new PlayerSettings();
        using var file = new SettingsFile(where, settings);
        texts.UseTheLanguageSetting(settings, file);
        settings.SetChoice(TextLibrary.LanguageSettingId, language);
        file.SaveAnyChange();
        file.WaitForTheSave();
    }
}
