// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Testing;
using NUnit.Framework;

namespace Economicon.UI.Tests;

/// <summary>
/// Numbers filled into a text (goal work/m5-themes-text, <i>Done when</i>: "Numbers print the same on every
/// machine"): the engine's default reads no culture from the operating system and writes an exact fraction
/// from its own bits, and a game or a mod puts its own writing in use for one language.
/// </summary>
// CultureInfo.CurrentCulture is the thread's, and WhileTheCultureIs sets it, so nothing else may run beside
// this fixture.
[NonParallelizable]
public class TextNumberTests
{
    private const string WithAName = "testpack.themes:with-a-name";

    [Test]
    public void Fill_AWholeNumberWhileTheCultureReadsNumbersDifferently_WritesItTheSameWayRegardless()
    {
        using var culture = new WhileTheCultureIs(WhileTheCultureIs.WhereNumbersReadDifferently());
        using var log = TextPacks.Log();
        var texts = TextPacks.Library(log);
        TextPacks.Loaded(texts, TextPacks.CommittedPack);

        var filled = TextPacks.FilledWith(texts, WithAName, TextValue.Of("name", -1234567L));

        Assert.That(filled, Is.EqualTo("Test text for -1234567."));
    }

    [Test]
    public void Fill_AnExactFractionWhileTheCultureReadsNumbersDifferently_WritesItTheSameWayRegardless()
    {
        using var culture = new WhileTheCultureIs(WhileTheCultureIs.WhereNumbersReadDifferently());
        using var log = TextPacks.Log();
        var texts = TextPacks.Library(log);
        TextPacks.Loaded(texts, TextPacks.CommittedPack);

        var filled = TextPacks.FilledWith(texts, WithAName, TextValue.Of("name", -Fixed64.One / 8));

        Assert.That(filled, Is.EqualTo("Test text for -0.125."));
    }

    // The value whose text a float would get wrong: 2147483647.9999999998 is not a double, and the nearest
    // one is the whole number above it, so a formatter that cast on the way would show 2147483648.
    [Test]
    public void Fill_TheLargestExactFraction_WritesEveryPlaceThatTellsItApartFromTheWholeNumberAbove()
    {
        using var log = TextPacks.Log();
        var texts = TextPacks.Library(log);
        TextPacks.Loaded(texts, TextPacks.CommittedPack);

        var filled = TextPacks.FilledWith(texts, WithAName, TextValue.Of("name", Fixed64.FromRaw(long.MaxValue)));

        Assert.That(filled, Is.EqualTo("Test text for 2147483647.9999999998."));
    }

    [Test]
    public void Fill_AnExactFractionWithNoFractionLeft_WritesNeitherThePointNorThePlaces()
    {
        using var log = TextPacks.Log();
        var texts = TextPacks.Library(log);
        TextPacks.Loaded(texts, TextPacks.CommittedPack);

        var filled = TextPacks.FilledWith(texts, WithAName, TextValue.Of("name", (Fixed64)(-40)));

        Assert.That(filled, Is.EqualTo("Test text for -40."));
    }

    [Test]
    public void FormatNumbersOf_TheLanguageInUse_WritesNumbersThatWayInsteadOfTheEngineDefault()
    {
        using var log = TextPacks.Log();
        var texts = TextPacks.Library(log);
        TextPacks.Loaded(texts, TextPacks.CommittedPack);
        texts.FormatNumbersOf("xx", InWords);
        texts.Choose("xx");

        var filled = TextPacks.FilledWith(texts, WithAName, TextValue.Of("name", 3L));

        Assert.That(filled, Is.EqualTo("three: test text, second language."));
    }

    [Test]
    public void FormatNumbersOf_OneLanguage_LeavesTheEngineDefaultInUseForEveryOther()
    {
        using var log = TextPacks.Log();
        var texts = TextPacks.Library(log);
        TextPacks.Loaded(texts, TextPacks.CommittedPack);
        texts.FormatNumbersOf("xx", InWords);

        var filled = TextPacks.FilledWith(texts, WithAName, TextValue.Of("name", 3L));

        Assert.That(filled, Is.EqualTo("Test text for 3."), "'en' is in use and keeps the default");
    }

    [Test]
    public void FormatNumbersOf_ALanguageNoPackHasDeclaredYet_IsInUseOnceALoadBringsIt()
    {
        using var log = TextPacks.Log();
        var texts = TextPacks.Library(log);
        texts.FormatNumbersOf("xx", InWords);
        TextPacks.Loaded(texts, TextPacks.CommittedPack);
        texts.Choose("xx");

        var filled = TextPacks.FilledWith(texts, WithAName, TextValue.Of("name", 3L));

        Assert.That(filled, Is.EqualTo("three: test text, second language."));
    }

    [Test]
    public void FormatNumbersOf_ALanguageRegisteredTwice_PutsTheLaterWritingInUse()
    {
        using var log = TextPacks.Log();
        var texts = TextPacks.Library(log);
        TextPacks.Loaded(texts, TextPacks.CommittedPack);
        texts.FormatNumbersOf("en", InWords);
        texts.FormatNumbersOf("en", AlwaysMany);

        var filled = TextPacks.FilledWith(texts, WithAName, TextValue.Of("name", 3L));

        Assert.That(filled, Is.EqualTo("Test text for many."));
    }

    [Test]
    public void Fill_ANumberWhoseWritingDoesNotFitTheBuffer_CutsTheTextAndCountsIt()
    {
        using var log = TextPacks.Log();
        var texts = TextPacks.Library(log);
        TextPacks.Loaded(texts, TextPacks.CommittedPack);
        Span<char> into = new char[16];

        var written = texts.Fill(
            texts.NumberOf(new NamespacedId(WithAName)), into, TextValue.Of("name", long.MinValue));

        var filled = new string(into[..written]);
        Assert.Multiple(() =>
        {
            Assert.That(filled, Is.EqualTo("Test text for -9"));
            Assert.That(texts.CutTexts, Is.EqualTo(1));
        });
    }

    [Test]
    public void FormatNumbersOf_NoWriting_SaysWhichArgumentWasNull()
    {
        using var log = TextPacks.Log();
        var texts = TextPacks.Library(log);

        Assert.Throws<ArgumentNullException>(() => texts.FormatNumbersOf("en", null!));
    }

    // A second writing, so a test can tell which of two registrations for one language is in use.
    private static bool AlwaysMany(TextNumber number, Span<char> into, out int written)
    {
        written = "many".TryCopyTo(into) ? 4 : 0;
        return written > 0;
    }

    // A game's own writing of a number, standing in for the one a language pack would ship with: it reads
    // nothing of the number but that it is there, which is enough to show whose writing was used.
    private static bool InWords(TextNumber number, Span<char> into, out int written)
    {
        var words = number.Raw == 3 ? "three" : "some";
        written = words.TryCopyTo(into) ? words.Length : 0;
        return written > 0;
    }
}
