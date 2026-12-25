// SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using NUnit.Framework;

namespace Economicon.Core.Tests;

public class RecentLinesTests
{
    private const int Lines = 8;

    [Test]
    public void Copy_OfLinesThatAllFit_HoldsThemInOrderAndSaysItKeptThemAll()
    {
        var recent = new RecentLines(byteCapacity: 1024, lineCapacity: Lines);

        Append(recent, "one", "two", "three");

        var (text, kept) = CopyOf(recent);
        Assert.That(text, Is.EqualTo("one\ntwo\nthree\n"));
        Assert.That(kept.FirstLine, Is.EqualTo(1));
        Assert.That(kept.LastLine, Is.EqualTo(3));
        Assert.That(kept.LinesNotKept, Is.Zero);
    }

    [Test]
    public void Copy_WhenMoreLinesCameThanTheRingHoldsSlotsFor_HoldsTheLastOnesAndCountsTheRest()
    {
        var recent = new RecentLines(byteCapacity: 1024, lineCapacity: 3);

        Append(recent, "one", "two", "three", "four", "five");

        var (text, kept) = CopyOf(recent);
        Assert.That(text, Is.EqualTo("three\nfour\nfive\n"));
        Assert.That(kept.FirstLine, Is.EqualTo(3));
        Assert.That(kept.LastLine, Is.EqualTo(5));
        Assert.That(kept.LinesNotKept, Is.EqualTo(2));
    }

    [Test]
    public void Copy_WhenTheLinesCameToMoreBytesThanTheRingHolds_HoldsTheLastWholeLines()
    {
        // Four bytes a line with its line feed: the ring holds two and a half of them, so it keeps two.
        var recent = new RecentLines(byteCapacity: 10, lineCapacity: Lines);

        Append(recent, "aaa", "bbb", "ccc", "ddd");

        var (text, kept) = CopyOf(recent);
        Assert.That(text, Is.EqualTo("ccc\nddd\n"));
        Assert.That(kept.FirstLine, Is.EqualTo(3));
        Assert.That(kept.LastLine, Is.EqualTo(4));
        Assert.That(kept.LinesNotKept, Is.EqualTo(2));
    }

    [Test]
    public void Copy_OfALineWrittenInPiecesAcrossTheRingsEnd_HoldsItWhole()
    {
        var recent = new RecentLines(byteCapacity: 12, lineCapacity: Lines);
        Append(recent, "aaaaaaa");

        // Written a piece at a time, as a log writes a line's field names and values.
        recent.Append("bb"u8);
        recent.Append("cc"u8);
        recent.Append("dd\n"u8);
        recent.LineEnded();

        var (text, kept) = CopyOf(recent);
        Assert.That(text, Is.EqualTo("bbccdd\n"));
        Assert.That(kept.FirstLine, Is.EqualTo(2));
        Assert.That(kept.LastLine, Is.EqualTo(2));
    }

    [Test]
    public void Copy_AfterALineLongerThanTheWholeRing_HoldsNothingOfItAndCountsItDropped()
    {
        var recent = new RecentLines(byteCapacity: 8, lineCapacity: Lines);

        Append(recent, "aaa", new string('b', 64));

        var (text, kept) = CopyOf(recent);
        Assert.That(text, Is.Empty);
        Assert.That(kept.FirstLine, Is.Zero);
        Assert.That(kept.LastLine, Is.Zero);
        Assert.That(kept.LinesNotKept, Is.EqualTo(2));
    }

    [Test]
    public void Copy_OfTheLineAfterOneLongerThanTheWholeRing_HoldsThatLineAlone()
    {
        var recent = new RecentLines(byteCapacity: 8, lineCapacity: Lines);

        Append(recent, "aaa", new string('b', 64), "ccc");

        var (text, kept) = CopyOf(recent);
        Assert.That(text, Is.EqualTo("ccc\n"));
        Assert.That(kept.FirstLine, Is.EqualTo(3));
        Assert.That(kept.LastLine, Is.EqualTo(3));
        Assert.That(kept.LinesNotKept, Is.EqualTo(2));
    }

    [Test]
    public void Copy_OfARingNothingHasBeenWrittenTo_HoldsNothingAndSaysSo()
    {
        var recent = new RecentLines(byteCapacity: 1024, lineCapacity: Lines);

        var (text, kept) = CopyOf(recent);

        Assert.That(text, Is.Empty);
        Assert.That(kept.FirstLine, Is.Zero);
        Assert.That(kept.LastLine, Is.Zero);
        Assert.That(kept.LinesNotKept, Is.Zero);
    }

    [Test]
    public void Constructor_WithNoBytesOrNoLines_ThrowsNamingWhatWasAskedFor()
    {
        Assert.That(
            () => new RecentLines(byteCapacity: 0, lineCapacity: Lines),
            Throws.TypeOf<ArgumentOutOfRangeException>().With.Property("ParamName").EqualTo("byteCapacity"));
        Assert.That(
            () => new RecentLines(byteCapacity: 1024, lineCapacity: 0),
            Throws.TypeOf<ArgumentOutOfRangeException>().With.Property("ParamName").EqualTo("lineCapacity"));
    }

    private static void Append(RecentLines recent, params string[] lines)
    {
        foreach (var line in lines)
        {
            recent.Append(Encoding.UTF8.GetBytes(line + "\n"));
            recent.LineEnded();
        }
    }

    private static (string Text, RecentLinesKept Kept) CopyOf(RecentLines recent)
    {
        using var output = new MemoryStream();
        var kept = recent.TryCopyTo(output, TimeSpan.FromSeconds(5));
        Assert.That(kept, Is.Not.Null);
        return (Encoding.UTF8.GetString(output.ToArray()), kept.Value);
    }
}
