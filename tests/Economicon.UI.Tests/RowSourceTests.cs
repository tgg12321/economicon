// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using Economicon.Core;
using NUnit.Framework;

namespace Economicon.UI.Tests;

/// <summary>
/// The checks a row source makes on every read, so that a source written by game or mod code answers an
/// error rather than another row's value.
/// </summary>
public class RowSourceTests
{
    private static readonly string[] Names = ["Grain", "Iron", "Cloth"];
    private static readonly long[] Stock = [120L, 4L, 0L];

    private static readonly Fixed64[] Prices =
        [Fixed64.FromRaw(1L << 32), Fixed64.FromRaw(3L << 31), Fixed64.FromRaw(0L)];

    private readonly WrittenRows _rows = new([Names, Stock, Prices]);

    [Test]
    public void RowCount_ASourceOfThreeRows_IsThree()
    {
        Assert.That(_rows.RowCount, Is.EqualTo(3));
    }

    [TestCase(0, ColumnKind.Text)]
    [TestCase(1, ColumnKind.Whole)]
    [TestCase(2, ColumnKind.FixedPoint)]
    public void KindOf_AColumnOfTheSource_IsTheKindItHolds(int column, ColumnKind kind)
    {
        Assert.That(_rows.KindOf(column), Is.EqualTo(kind));
    }

    [TestCase(0, "Grain")]
    [TestCase(2, "Cloth")]
    public void Text_ARowOfATextColumn_IsThatRowsValue(int row, string value)
    {
        Assert.That(_rows.Text(row, 0).ToString(), Is.EqualTo(value));
    }

    [Test]
    public void Whole_ARowOfAWholeColumn_IsThatRowsValue()
    {
        Assert.That(_rows.Whole(1, 1), Is.EqualTo(4L));
    }

    [Test]
    public void FixedPoint_ARowOfAFixedPointColumn_IsThatRowsValue()
    {
        Assert.That(_rows.FixedPoint(1, 2), Is.EqualTo(Fixed64.FromRaw(3L << 31)));
    }

    [TestCase(3)]
    [TestCase(400)]
    [TestCase(-1)]
    public void Text_ARowOutsideTheSource_ThrowsNamingTheRowAndTheCount(int row)
    {
        Assert.That(
            () => _rows.Text(row, 0).ToString(),
            Throws.InstanceOf<ArgumentOutOfRangeException>()
                .With.Message.Contains(row.ToString(CultureInfo.InvariantCulture))
                .And.Message.Contains("3"));
    }

    [TestCase(3)]
    [TestCase(-1)]
    public void KindOf_AColumnTheSourceHasNot_ThrowsNamingTheColumnAndTheCount(int column)
    {
        Assert.That(
            () => _rows.KindOf(column),
            Throws.InstanceOf<ArgumentOutOfRangeException>()
                .With.Message.Contains(column.ToString(CultureInfo.InvariantCulture))
                .And.Message.Contains("3"));
    }

    [Test]
    public void Whole_AColumnTheSourceHasNot_ThrowsNamingTheColumnAndTheCount()
    {
        Assert.That(
            () => _rows.Whole(0, 7),
            Throws.InstanceOf<ArgumentOutOfRangeException>()
                .With.Message.Contains("7").And.Message.Contains("3"));
    }

    [Test]
    public void Text_AColumnOfAnotherKind_ThrowsNamingBothKinds()
    {
        Assert.That(
            () => _rows.Text(0, 1).ToString(),
            Throws.InstanceOf<ArgumentException>()
                .With.Message.Contains("Whole").And.Message.Contains("Text"));
    }

    [Test]
    public void Text_AnEmptySource_ThrowsForEveryRow()
    {
        var empty = new WrittenRows([]);

        Assert.That(empty.RowCount, Is.Zero);
        Assert.That(() => empty.Text(0, 0).ToString(), Throws.InstanceOf<ArgumentOutOfRangeException>());
    }
}
