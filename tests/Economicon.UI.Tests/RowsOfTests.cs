// SPDX-License-Identifier: AGPL-3.0-only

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
}
