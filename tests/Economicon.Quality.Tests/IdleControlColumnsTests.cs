// SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Reflection;
using IdleGame.Presentation;
using NUnit.Framework;

namespace Economicon.Quality.Tests;

/// <summary>
/// The columns CI's driven game reads the kinds' and the upgrades' numbers out of
/// (<c>.github/idle-control.ps1</c>). A row of either table shows the name content gave it first and its
/// numbers after, so every column the script reads has to be the one the row struct holds that number in.
/// Held here as text and in the fast suite because the driven run itself is three quarters of an hour of CI:
/// a column read one place along dies in its first seconds asking for a whole number and being handed a name,
/// and the gate would otherwise learn that only from a timed-out slow test.
/// </summary>
public class IdleControlColumnsTests
{
    /// <summary>The script's own name for each column it reads, which is what every read is written in.</summary>
    private const string StandingColumn = "$standingColumn";
    private const string NextCostColumn = "$nextCostColumn";
    private const string UpgradeCostColumn = "$upgradeCostColumn";
    private const string UpgradeBoughtColumn = "$upgradeBoughtColumn";

    private static readonly string[] NamedColumns =
        [StandingColumn, NextCostColumn, UpgradeCostColumn, UpgradeBoughtColumn];

    private static readonly string[] Script =
        File.ReadAllLines(Path.Combine(Worktree.Root, ".github", "idle-control.ps1"));

    /// <summary>
    /// Each number the driven game holds the game to, read from the column its row declares it in: the
    /// standing count and the next workshop's cost of a kind, and an upgrade's cost and whether it is bought.
    /// </summary>
    [TestCase(StandingColumn, typeof(KindRow), nameof(KindRow.Standing))]
    [TestCase(NextCostColumn, typeof(KindRow), nameof(KindRow.NextCost))]
    [TestCase(UpgradeCostColumn, typeof(UpgradeRow), nameof(UpgradeRow.Cost))]
    [TestCase(UpgradeBoughtColumn, typeof(UpgradeRow), nameof(UpgradeRow.Bought))]
    public void IdleControl_ReadsATablesNumber_FromTheColumnItsRowHoldsItIn(
        string named,
        [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicFields)] Type row,
        string field) =>
        Assert.That(ColumnNamed(named), Is.EqualTo(ColumnOf(row, field)), $"{row.Name}.{field}");

    /// <summary>
    /// Every cell the script reads is read through one of those names, so a column that moves is changed in
    /// one place and a read left counting columns by hand is a failure here rather than in CI.
    /// </summary>
    [Test]
    public void IdleControl_NamesEveryColumnItReads_RatherThanCountingThemByHand() =>
        Assert.That(ColumnsRead().Distinct(StringComparer.Ordinal), Is.EquivalentTo(NamedColumns));

    /// <summary>
    /// The column a table shows a row's field in, which is the order the struct declares its fields in:
    /// sequential layout, read the way a component's own layout is read (Economicon.Sim, ComponentLayout).
    /// </summary>
    private static int ColumnOf(
        [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicFields)] Type row,
        string field)
    {
        var declared = row.GetFields(BindingFlags.Instance | BindingFlags.Public);
        var at = Array.FindIndex(declared, each => string.Equals(each.Name, field, StringComparison.Ordinal));

        Assert.That(at, Is.GreaterThanOrEqualTo(0), $"{row.Name} declares no field '{field}'");
        return at;
    }

    /// <summary>The column the script's own name for it stands for.</summary>
    private static int ColumnNamed(string variable)
    {
        var assigned = $"{variable} = ";
        var lines = Script.Where(line => line.StartsWith(assigned, StringComparison.Ordinal)).ToArray();

        Assert.That(lines, Has.Length.EqualTo(1), $"'{assigned}<column>' in the script");
        return int.Parse(lines[0][assigned.Length..], CultureInfo.InvariantCulture);
    }

    /// <summary>What every read of a cell was given as its column, one per read.</summary>
    private static string[] ColumnsRead()
    {
        string[] read =
        [
            .. Script
                .Where(line => line.Contains("-Column ", StringComparison.Ordinal))
                .Select(line => WordAfter(line, "-Column")),
        ];

        Assert.That(read, Is.Not.Empty, "the cells the driven game reads");
        return read;
    }

    private static string WordAfter(string line, string argument)
    {
        var words = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var named = Array.IndexOf(words, argument);

        Assert.That(named, Is.InRange(0, words.Length - 2), $"{argument} in '{line}'");
        return words[named + 1];
    }
}
