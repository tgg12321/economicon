// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Testing;
using NUnit.Framework;

namespace Economicon.Core.Tests;

// An ID is an identity, so two of them are compared byte by byte and never by a language's rules: the
// schedule breaks ties between systems by this order (design section 4.4), and a tie broken one way on the
// owner's PC and another on a player's would be two different games.
public class NamespacedIdOrderTests
{
    // The three cultures goal.md names. The build runs with InvariantGlobalization on, so a named culture
    // behaves as the invariant one does; these cases say which cultures the answer must not depend on, and
    // they gain their teeth the day the engine is built with globalization on.
    private const string Invariant = WhileTheCultureIs.Invariant;
    private const string English = "en-US";
    private const string Turkish = "tr-TR";

    private static readonly string[] OutOfOrder =
        ["engine:z", "engine-x:a", "a:b", "engine:a", "engine:_a", "0:0"];

    private static readonly string[] InByteOrder =
        ["0:0", "a:b", "engine-x:a", "engine:_a", "engine:a", "engine:z"];

    [Test]
    public void CompareTo_AnIdAndItself_IsZero()
    {
        var id = new NamespacedId("engine:rng-draws");

        Assert.That(id.CompareTo(id), Is.Zero);
    }

    // Each pair orders one way byte by byte and the other way under a language's rules, which weigh '_', '.'
    // and '-' as lesser marks and sort digits after letters in some of them. The left one comes first here.
    [TestCase("engine:_a", "engine:aa")]
    [TestCase("engine:a.b", "engine:ab")]
    [TestCase("engine:a-b", "engine:ab")]
    [TestCase("engine:1a", "engine:aa")]
    public void CompareTo_WhereAByteOrderAndALanguagesOrderDisagree_FollowsTheBytes(string first, string second)
    {
        var order = new NamespacedId(first).CompareTo(new NamespacedId(second));

        Assert.That(order, Is.Negative);
        Assert.That(Math.Sign(string.CompareOrdinal(first, second)), Is.EqualTo(Math.Sign(order)));
    }

    // Which bytes are compared: the whole text, colon included, not the pack and then the name. The two
    // orders disagree here, because '-' comes before ':' - so this pair pins the choice.
    [Test]
    public void CompareTo_APackThatExtendsAnotherPacksName_ComparesTheWholeTextIncludingTheColon()
    {
        var order = new NamespacedId("engine-x:a").CompareTo(new NamespacedId("engine:z"));

        Assert.That(order, Is.Negative);
    }

    [Test]
    public void Sort_IdsOutOfOrder_PutsThemInTheByteOrderOfTheirText()
    {
        var ids = Array.ConvertAll(OutOfOrder, text => new NamespacedId(text));

        Array.Sort(ids);

        Assert.That(Array.ConvertAll(ids, id => id.ToString()), Is.EqualTo(InByteOrder));
    }

    // The analyzers ask a comparable type for these, so they are part of the surface and are tested as one.
    [Test]
    public void TheComparisonOperators_TwoIdsAndAnIdWithItself_AgreeWithTheOrder()
    {
        var first = new NamespacedId("engine:_a");
        var second = new NamespacedId("engine:aa");
        var sameAsFirst = new NamespacedId("engine:_a");

        // Each comparison is parenthesised because a tuple of a '<' and a '>' otherwise reads as a generic type.
        Assert.That(
            ((first < second), (first <= second), (first > second), (first >= second)),
            Is.EqualTo((true, true, false, false)));
        Assert.That(
            ((first <= sameAsFirst), (first >= sameAsFirst), (first < sameAsFirst), (first > sameAsFirst)),
            Is.EqualTo((true, true, false, false)));
    }

    [TestCase(Invariant)]
    [TestCase(English)]
    [TestCase(Turkish)]
    public void CompareTo_UnderACulture_IsTheSameOrderAsUnderAnyOther(string culture)
    {
        using var _ = new WhileTheCultureIs(culture);

        Assert.That(new NamespacedId("engine:_a").CompareTo(new NamespacedId("engine:aa")), Is.Negative);
        Assert.That(new NamespacedId("engine:aa").CompareTo(new NamespacedId("engine:_a")), Is.Positive);
    }

    [TestCase(Invariant)]
    [TestCase(English)]
    [TestCase(Turkish)]
    public void Equals_UnderACulture_IsTheSameAnswerAsUnderAnyOther(string culture)
    {
        using var _ = new WhileTheCultureIs(culture);

        Assert.That(new NamespacedId("engine:tick") == new NamespacedId("engine:tick"));
        Assert.That(new NamespacedId("engine:tick") != new NamespacedId("engine:tock"));
    }

    // The Turkish dotless i (u0131) and its capital dotted I (u0130) are the classic trap: a rule written as "the text equals its own
    // lowercase" accepts both, because under the Turkish rules each is already lowercase or lowercases to a
    // letter with a mark. The rule here asks whether a character is a lowercase ASCII letter, which no
    // culture can answer differently.
    [TestCase(Invariant, "engine:\u0131d")]
    [TestCase(English, "engine:\u0131d")]
    [TestCase(Turkish, "engine:\u0131d")]
    [TestCase(Turkish, "engine:\u0130d")]
    public void Constructor_TheTurkishDotlessIUnderACulture_IsRejected(string culture, string text)
    {
        using var _ = new WhileTheCultureIs(culture);

        Assert.Throws<ArgumentException>(() => new NamespacedId(text));
    }
}
