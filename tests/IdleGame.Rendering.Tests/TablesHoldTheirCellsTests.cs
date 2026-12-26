// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using NUnit.Framework;

namespace IdleGame.Rendering.Tests;

/// <summary>
/// Every cell of every table of the game holds its whole value inside its own column, at each interface size
/// a player may start the game at. A value wider than its column is cut at the column's edge, so the player
/// reads half a word: the upgrades screen showed 'bigger batches' running into the costs beside it, with the
/// name column written 150 units wide (work/idle-game-polish/progress.md, T8). The tree says so per cell, so
/// this reads the screen rather than the picture.
/// </summary>
/// <remarks>Each test opens a GPU device, so the fixture runs on its own.</remarks>
[TestFixture]
[NonParallelizable]
public sealed partial class TablesHoldTheirCellsTests
{
    private readonly AGameAtAnInterfaceSize _game = new();

    [OneTimeTearDown]
    public void RemoveTheSaves() => _game.Dispose();

    [TestCase("idle.screens:workshops", 50)]
    [TestCase("idle.screens:workshops", 100)]
    [TestCase("idle.screens:workshops", 200)]
    [TestCase("idle.screens:workshops", 300)]
    [TestCase("idle.screens:market", 50)]
    [TestCase("idle.screens:market", 100)]
    [TestCase("idle.screens:market", 200)]
    [TestCase("idle.screens:market", 300)]
    [TestCase("idle.screens:upgrades", 50)]
    [TestCase("idle.screens:upgrades", 100)]
    [TestCase("idle.screens:upgrades", 200)]
    [TestCase("idle.screens:upgrades", 300)]
    public void Start_AtAnInterfaceSize_DrawsEveryCellsWholeValueInsideItsColumn(string screen, int percent)
    {
        var tables = TablesOf(_game.Reported(screen, [], percent));

        Assert.Multiple(() =>
        {
            Assert.That(tables, Is.Not.Empty, "the tables the screen holds");
            Assert.That(CutOff(tables), Is.Empty, "the cells whose value does not fit its column");
        });
    }

    /// <summary>
    /// The same of the screens the data mod adds its own goods, workshops and upgrades to: the mod's content
    /// is named by longer words than the game's own, in the columns the game's screens were written with.
    /// </summary>
    [TestCase("idle.screens:workshops")]
    [TestCase("idle.screens:market")]
    [TestCase("idle.screens:upgrades")]
    public void Start_WithTheDataMod_DrawsEveryCellsWholeValueInsideItsColumn(string screen)
    {
        var tables = TablesOf(_game.Reported(screen, TheDataMod, 100));

        Assert.Multiple(() =>
        {
            Assert.That(tables, Is.Not.Empty, "the tables the screen holds");
            Assert.That(CutOff(tables), Is.Empty, "the cells whose value does not fit its column");
        });
    }

    private static JsonElement[] TablesOf(string reported)
    {
        using var json = JsonDocument.Parse(reported);
        return json.RootElement.GetProperty("screen").GetProperty("tree").GetProperty("widgets")
            .EnumerateArray()
            .Where(widget => widget.GetProperty("rows").ValueKind != JsonValueKind.Null)
            .Select(widget => widget.Clone())
            .ToArray();
    }

    /// <summary>Every shown cell the tree reports as holding only part of its value, named by where it is.</summary>
    private static IEnumerable<string> CutOff(IEnumerable<JsonElement> tables) =>
        from table in tables
        from row in table.GetProperty("rows").GetProperty("rows").EnumerateArray()
        from cell in row.GetProperty("cellsFit").EnumerateArray().Select((fits, column) => (fits, column))
        where !cell.fits.GetBoolean()
        select $"{table.GetProperty("id")} row {row.GetProperty("row")} column {cell.column}: "
            + $"'{row.GetProperty("cells")[cell.column]}'";
}
