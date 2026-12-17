// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Testing;
using NUnit.Framework;

namespace Economicon.Core.Tests;

// An entity ID is written into logs, messages and later saves, and read back from them, so its text must be
// the same on a machine whose language writes numbers another way, and the order it sorts in must be the one
// a slot-indexed store iterates rather than the order the texts happen to fall in.
public class EntityIdTests
{
    // The three cultures goal.md names; the build runs with InvariantGlobalization on, so a named culture
    // behaves as the invariant one does (work/m1-rng-ids/questions.md, A6).
    private const string Invariant = WhileTheCultureIs.Invariant;
    private const string English = "en-US";
    private const string Turkish = "tr-TR";

    private static readonly string[] OutOfOrder = ["3#1", "1#5", "1#1", "10#1", "2#3", "1#3"];

    // By slot first and then by reuse counter - and slot 10 after slot 3, which the order of the texts alone
    // would have the other way round.
    private static readonly string[] InOrder = ["1#1", "1#3", "1#5", "2#3", "3#1", "10#1"];

    [TestCase(Invariant)]
    [TestCase(English)]
    [TestCase(Turkish)]
    public void ToString_WhateverTheCulture_IsTheSlotAndTheReuseCounterInPlainDigits(string culture)
    {
        var allocator = new EntityIdAllocator(8);
        allocator.Allocate();
        var second = allocator.Allocate();

        using var _ = new WhileTheCultureIs(culture);

        Assert.That(second.ToString(), Is.EqualTo("1#1"));
    }

    [TestCase(Invariant)]
    [TestCase(English)]
    [TestCase(Turkish)]
    public void Parse_OfTheTextAnIdPrints_GivesAnEqualId(string culture)
    {
        var allocator = new EntityIdAllocator(8);
        var allocated = allocator.Allocate();
        allocator.Remove(allocated);
        var reused = allocator.Allocate();

        using var _ = new WhileTheCultureIs(culture);

        Assert.That(EntityId.Parse(reused.ToString()), Is.EqualTo(reused));
    }

    [TestCase("", TestName = "Parse_OfNothing_Throws")]
    [TestCase("5", TestName = "Parse_WithNoMark_Throws")]
    [TestCase("1#2#3", TestName = "Parse_WithMoreThanOneMark_Throws")]
    [TestCase("#3", TestName = "Parse_WithNoSlot_Throws")]
    [TestCase("5#", TestName = "Parse_WithNoReuseCounter_Throws")]
    [TestCase("-1#2", TestName = "Parse_OfANegativeSlot_Throws")]
    [TestCase("1#-2", TestName = "Parse_OfANegativeReuseCounter_Throws")]
    [TestCase(" 1#2", TestName = "Parse_OfASlotWithSpaceAroundIt_Throws")]
    [TestCase("1 #2", TestName = "Parse_OfASlotWithSpaceAfterIt_Throws")]
    [TestCase("2147483648#1", TestName = "Parse_OfASlotOverWhatASlotCanBe_Throws")]
    [TestCase("1#4294967296", TestName = "Parse_OfAReuseCounterOverWhatOneCanBe_Throws")]
    public void Parse_OfTextThatIsNotASlotAndAReuseCounter_ThrowsQuotingTheText(string text)
    {
        var thrown = Assert.Throws<ArgumentException>(() => EntityId.Parse(text));

        Assert.That(thrown.Message, Does.Contain(text).And.Contain("slot#reuse"));
    }

    [Test]
    public void TryParse_OfTheTextAnIdPrints_GivesTrueAndAnEqualId()
    {
        var allocator = new EntityIdAllocator(8);
        var allocated = allocator.Allocate();

        var read = EntityId.TryParse(allocated.ToString(), out var parsed);

        Assert.That((read, parsed), Is.EqualTo((true, allocated)));
    }

    // Whatever Parse throws for, TryParse says no to: a caller that asks rather than catching gets the same
    // answer about the same text.
    [TestCase("", TestName = "TryParse_OfNothing_IsFalse")]
    [TestCase("5", TestName = "TryParse_WithNoMark_IsFalse")]
    [TestCase("1#2#3", TestName = "TryParse_WithMoreThanOneMark_IsFalse")]
    [TestCase("#3", TestName = "TryParse_WithNoSlot_IsFalse")]
    [TestCase("5#", TestName = "TryParse_WithNoReuseCounter_IsFalse")]
    [TestCase("-1#2", TestName = "TryParse_OfANegativeSlot_IsFalse")]
    [TestCase(" 1#2", TestName = "TryParse_OfASlotWithSpaceAroundIt_IsFalse")]
    [TestCase("2147483648#1", TestName = "TryParse_OfASlotOverWhatASlotCanBe_IsFalse")]
    public void TryParse_OfTextThatIsNotASlotAndAReuseCounter_IsFalseAndGivesNoId(string text)
    {
        var read = EntityId.TryParse(text, out var parsed);

        Assert.That((read, parsed), Is.EqualTo((false, default(EntityId))));
    }

    // One total order over IDs from different slots and from different reuses of one slot: later storage
    // iterates its rows in it, so it may not depend on how the IDs' texts compare.
    [Test]
    public void CompareTo_OverIdsOfDifferentSlotsAndReuses_OrdersBySlotAndThenByReuse()
    {
        var ids = Array.ConvertAll(OutOfOrder, EntityId.Parse);

        Array.Sort(ids);

        Assert.That(Array.ConvertAll(ids, id => id.ToString()), Is.EqualTo(InOrder));
    }

    [Test]
    public void CompareTo_TwoReusesOfOneSlot_PutsTheEarlierReuseFirst()
    {
        var earlier = EntityId.Parse("7#1");
        var later = EntityId.Parse("7#3");

        Assert.Multiple(() =>
        {
            Assert.That(earlier, Is.LessThan(later));
            Assert.That(later, Is.GreaterThan(earlier));
            Assert.That(earlier.CompareTo(earlier), Is.Zero);
        });
    }

    // Two IDs of one slot are two different things: the one that was there before and the one there now.
    [Test]
    public void Equals_TheSameSlotWithDifferentReuseCounters_IsFalse()
    {
        var before = EntityId.Parse("7#1");
        var now = EntityId.Parse("7#3");

        Assert.Multiple(() =>
        {
            Assert.That(before, Is.Not.EqualTo(now));
            Assert.That(before == EntityId.Parse("7#1"), Is.True);
            Assert.That(before.GetHashCode(), Is.EqualTo(EntityId.Parse("7#1").GetHashCode()));
        });
    }

    [Test]
    public void Slot_AndReuse_AreTheTwoHalvesTheTextShows()
    {
        var id = EntityId.Parse("7#3");

        Assert.Multiple(() =>
        {
            Assert.That(id.Slot, Is.EqualTo(7));
            Assert.That(id.Reuse, Is.EqualTo(3U));
        });
    }
}
