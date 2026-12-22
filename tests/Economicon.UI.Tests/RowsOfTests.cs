// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;
using Economicon.Core;

using NUnit.Framework;

namespace Economicon.UI.Tests;

/// <summary>
/// What a list property reports changed when presentation hands it a fresh copy of the rows: a table
/// re-lays out a cell only when its row's change count moved, so a row whose values stood still must not
/// move its count.
/// </summary>
public class RowsOfTests
{
    private static Reading Reading(long entity, long degrees) =>
        new() { Entity = entity, Degrees = Fixed64.FromRaw(degrees) };

    private static int[] CountsOf(RowsOf<Reading> rows)
    {
        var counts = new int[rows.RowCount];
        for (var row = 0; row < counts.Length; row++)
        {
            counts[row] = rows.ChangeCountOf(row);
        }

        return counts;
    }

    [Test]
    public void Take_RowsWhoseValuesDidNotMove_ReportsNoneOfThemChanged()
    {
        var rows = new WarmthView().Readings;
        rows.Take([Reading(1, 10), Reading(2, 20), Reading(3, 30)]);
        var before = CountsOf(rows);

        rows.Take([Reading(1, 10), Reading(2, 20), Reading(3, 30)]);

        Assert.That(CountsOf(rows), Is.EqualTo(before));
    }

    [Test]
    public void Take_RowsScatteredThroughTheCopyThatMoved_ReportsOnlyThose()
    {
        var rows = new WarmthView().Readings;
        rows.Take([Reading(1, 10), Reading(2, 20), Reading(3, 30), Reading(4, 40), Reading(5, 50)]);
        var before = CountsOf(rows);

        rows.Take([Reading(1, 10), Reading(2, 21), Reading(3, 30), Reading(4, 40), Reading(5, 55)]);

        var after = CountsOf(rows);
        Assert.Multiple(() =>
        {
            Assert.That(after[0], Is.EqualTo(before[0]), "row 0 stood still");
            Assert.That(after[1], Is.Not.EqualTo(before[1]), "row 1 changed its degrees");
            Assert.That(after[2], Is.EqualTo(before[2]), "row 2 stood still");
            Assert.That(after[3], Is.EqualTo(before[3]), "row 3 stood still");
            Assert.That(after[4], Is.Not.EqualTo(before[4]), "row 4 changed its degrees");
        });
    }

    [Test]
    public void Take_ARowWhoseEntityChangedButNotItsValue_ReportsItChanged()
    {
        var rows = new WarmthView().Readings;
        rows.Take([Reading(1, 10)]);
        var before = CountsOf(rows);

        rows.Take([Reading(2, 10)]);

        Assert.That(CountsOf(rows)[0], Is.Not.EqualTo(before[0]));
    }

    [Test]
    public void Take_MoreRowsThanWereHeld_ReportsTheRowsPastTheOldCountChanged()
    {
        var rows = new WarmthView().Readings;
        rows.Take([Reading(1, 10), Reading(2, 20)]);
        var before = CountsOf(rows);

        rows.Take([Reading(1, 10), Reading(2, 20), Reading(3, 30), Reading(4, 40)]);

        var after = CountsOf(rows);
        Assert.Multiple(() =>
        {
            Assert.That(rows.RowCount, Is.EqualTo(4));
            Assert.That(after[0], Is.EqualTo(before[0]), "row 0 stood still");
            Assert.That(after[1], Is.EqualTo(before[1]), "row 1 stood still");
            Assert.That(after[2], Is.Not.Zero, "row 2 is new");
            Assert.That(after[3], Is.Not.Zero, "row 3 is new");
        });
    }

    [Test]
    public void Take_FewerRowsThanWereHeld_KeepsTheRowsThatStayedStill()
    {
        var rows = new WarmthView().Readings;
        rows.Take([Reading(1, 10), Reading(2, 20), Reading(3, 30), Reading(4, 40)]);
        var before = CountsOf(rows);

        rows.Take([Reading(1, 10), Reading(2, 20)]);

        var after = CountsOf(rows);
        Assert.Multiple(() =>
        {
            Assert.That(rows.RowCount, Is.EqualTo(2));
            Assert.That(after[0], Is.EqualTo(before[0]), "row 0 stood still");
            Assert.That(after[1], Is.EqualTo(before[1]), "row 1 stood still");
        });
    }

    // Reporting by position: a row taken out of the middle shifts every row after it, so each of those
    // positions now holds a different row and is reported changed, however little the list itself moved.
    [Test]
    public void Take_ARowRemovedFromTheMiddle_ReportsEveryPositionAfterItChanged()
    {
        var rows = new WarmthView().Readings;
        rows.Take([Reading(1, 10), Reading(2, 20), Reading(3, 30), Reading(4, 40)]);
        var before = CountsOf(rows);

        rows.Take([Reading(1, 10), Reading(3, 30), Reading(4, 40)]);

        var after = CountsOf(rows);
        Assert.Multiple(() =>
        {
            Assert.That(after[0], Is.EqualTo(before[0]), "row 0 stood still");
            Assert.That(after[1], Is.Not.EqualTo(before[1]), "row 1 holds what row 2 held");
            Assert.That(after[2], Is.Not.EqualTo(before[2]), "row 2 holds what row 3 held");
        });
    }

    // A later goal holds the row a player selected, which it can only do by the entity the row carries.
    [Test]
    public void Whole_TheEntityColumnAfterRowsWereAddedAndRemoved_ReadsTheEntityAtThatPosition()
    {
        var rows = new WarmthView().Readings;
        rows.Take([Reading(1, 10), Reading(2, 20), Reading(3, 30)]);
        rows.Take([Reading(1, 10), Reading(3, 30)]);
        rows.Take([Reading(1, 10), Reading(3, 30), Reading(9, 90)]);

        Assert.Multiple(() =>
        {
            Assert.That(rows.Whole(0, 0), Is.EqualTo(1));
            Assert.That(rows.Whole(1, 0), Is.EqualTo(3));
            Assert.That(rows.Whole(2, 0), Is.EqualTo(9));
        });
    }

    // Rows travel as bytes, so the bytes of a gap between a row's columns travel too. A comparison that read
    // whole rows as bytes would report a change nobody can see.
    [Test]
    public void Take_RowsWhoseGapBytesDifferButWhoseValuesDoNot_ReportsNoneOfThemChanged()
    {
        var rows = new GaugeView().Gauges;
        var noisy = Gauges(0xFF);
        var quiet = Gauges(0x00);
        Assert.That(
            MemoryMarshal.AsBytes(noisy.AsSpan()).SequenceEqual(MemoryMarshal.AsBytes(quiet.AsSpan())),
            Is.False,
            "the two copies hold the same values and different bytes");
        rows.Take(noisy);
        var before = rows.ChangeCountOf(0);

        rows.Take(quiet);

        Assert.That(rows.ChangeCountOf(0), Is.EqualTo(before));
    }

    private static Gauge[] Gauges(byte gap)
    {
        var gauges = new Gauge[1];
        MemoryMarshal.AsBytes(gauges.AsSpan()).Slice(8, 8).Fill(gap);
        gauges[0].Entity = 4;
        gauges[0].Pressure = Fixed64.FromRaw(400);

        return gauges;
    }

    [Test]
    public void Take_ASecondCopyOfTheSameSize_CountsEveryRowComparedAndOnlyTheMovedOnesApplied()
    {
        var rows = new WarmthView().Readings;
        rows.Take([Reading(1, 10), Reading(2, 20), Reading(3, 30), Reading(4, 40)]);

        rows.Take([Reading(1, 10), Reading(2, 21), Reading(3, 30), Reading(4, 44)]);

        Assert.Multiple(() =>
        {
            Assert.That(rows.RowsCompared, Is.EqualTo(4));
            Assert.That(rows.ChangesApplied, Is.EqualTo(2));
        });
    }

    [Test]
    public void Take_TheFirstCopy_ComparesNothingAndAppliesEveryRow()
    {
        var rows = new WarmthView().Readings;

        rows.Take([Reading(1, 10), Reading(2, 20), Reading(3, 30)]);

        Assert.Multiple(() =>
        {
            Assert.That(rows.RowsCompared, Is.Zero);
            Assert.That(rows.ChangesApplied, Is.EqualTo(3));
        });
    }
}
