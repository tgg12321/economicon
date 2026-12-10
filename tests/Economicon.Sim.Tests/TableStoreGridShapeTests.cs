// SPDX-License-Identifier: AGPL-3.0-only

using System.Buffers;
using Economicon.Core;
using NUnit.Framework;

namespace Economicon.Sim.Tests;

/// <summary>
/// A table store's optional grid shape: a width and a height that say its rows are a grid, so a column of it
/// can be drawn as a picture (work/m2-field-images/goal.md, "Grid shape on table stores"). The shape is
/// registration data and not state: it is in no byte of the store's form and changes no hash.
/// </summary>
public class TableStoreGridShapeTests
{
    private const int Rows = 6;
    private const int Width = 3;
    private const int Height = 2;

    private static readonly NamespacedId Heights = new("test:heights");

    [Test]
    public void Shape_OfATableMadeWithOne_IsTheShapeItWasMadeWith()
    {
        var table = new TableStore(Heights, Rows, new GridShape(Width, Height), typeof(long));

        Assert.That(table.Shape, Is.EqualTo(new GridShape(Width, Height)));
    }

    [Test]
    public void Shape_OfATableMadeWithoutOne_IsNone()
    {
        var table = new TableStore(Heights, Rows, typeof(long));

        Assert.That(table.Shape, Is.Null);
    }

    [Test]
    public void Constructor_GivenAShapeWhoseCellsAreNotTheRowCount_ThrowsNamingTheStoreTheShapeAndTheRowCount()
    {
        var thrown = Assert.Throws<ArgumentException>(
            () => new TableStore(Heights, Rows, new GridShape(4, 5), typeof(long)));

        Assert.That(thrown.ParamName, Is.EqualTo("shape"));
        Assert.That(
            thrown.Message,
            Does.Contain("test:heights").And.Contain("4 x 5").And.Contain("20").And.Contain("6 rows"));
    }

    // A dimension under 1 is no grid: there is nothing to draw, and no row count it could match.
    [TestCase(0, Height, "0 x 2")]
    [TestCase(Width, 0, "3 x 0")]
    [TestCase(-1, Height, "-1 x 2")]
    [TestCase(Width, -2, "3 x -2")]
    public void Constructor_GivenAShapeWithADimensionUnderOne_ThrowsNamingTheStoreTheShapeAndTheRowCount(
        int width, int height, string shapeInTheMessage)
    {
        var thrown = Assert.Throws<ArgumentOutOfRangeException>(
            () => new TableStore(Heights, Rows, new GridShape(width, height), typeof(long)));

        Assert.That(thrown.ParamName, Is.EqualTo("shape"));
        Assert.That(
            thrown.Message,
            Does.Contain("test:heights").And.Contain(shapeInTheMessage).And.Contain("6 rows"));
    }

    [Test]
    public void WriteBytes_OfATableWithAShape_AreTheBytesOfTheSameTableWithoutOne()
    {
        Assert.That(BytesOf(FilledTable(new GridShape(Width, Height))), Is.EqualTo(BytesOf(FilledTable(null))));
    }

    [Test]
    public void Hash_OfATableWithAShape_IsTheHashOfTheSameTableWithoutOne()
    {
        Assert.That(FilledTable(new GridShape(Width, Height)).Hash(), Is.EqualTo(FilledTable(null).Hash()));
    }

    [Test]
    public void AddTableStore_WithAGridShape_GivesTheWorldAStoreThatReportsThatShape()
    {
        using var host = new WorldHost();
        var module = new GridModule("test:land", Heights, new GridShape(Width, Height));

        var world = host.Build([module]);
        var store = (TableStore)world.GetStore(Heights);

        Assert.That(store, Is.SameAs(module.Made));
        Assert.That(store.Shape, Is.EqualTo(new GridShape(Width, Height)));
    }

    // The shape is refused where it is given, so the load fails naming the module that gave it, as any other
    // throw out of Register does (work/m1-world-schedule's WorldLoadException).
    [Test]
    public void Build_WhenAModuleRegistersAShapeThatIsNotItsRowCount_FailsNamingTheModuleTheStoreAndTheShape()
    {
        using var host = new WorldHost();
        var builder = host.Builder([new GridModule("test:land", Heights, new GridShape(4, 5))]);

        var error = Assert.Throws<WorldLoadException>(() => builder.Build());

        Assert.That(
            error.Message,
            Does.Contain("test:land").And.Contain("test:heights").And.Contain("4 x 5").And.Contain("6 rows"));
    }

    // The same values in the same columns, with the shape or without it: the only difference between the two
    // tables is registration data the form never sees.
    private static TableStore FilledTable(GridShape? shape)
    {
        var table = shape is null
            ? new TableStore(Heights, Rows, typeof(long), typeof(Fixed64))
            : new TableStore(Heights, Rows, shape.Value, typeof(long), typeof(Fixed64));
        var metres = table.Write<long>(0);
        var slopes = table.Write<Fixed64>(1);
        for (var row = 0; row < Rows; row++)
        {
            metres[row] = long.MinValue + row;
            slopes[row] = Fixed64.FromRaw(long.MaxValue - row);
        }

        return table;
    }

    private static byte[] BytesOf(TableStore table)
    {
        var writer = new ArrayBufferWriter<byte>();
        table.WriteBytes(writer);
        return writer.WrittenSpan.ToArray();
    }

    /// <summary>A module that registers one grid store, the way a mod would: the public registration call.</summary>
    private sealed class GridModule(string id, NamespacedId store, GridShape shape) : IModule
    {
        public NamespacedId Id { get; } = new(id);

        public ModuleVersion Version => new(1, 0, 0);

        public IReadOnlyList<NamespacedId> DependsOn => [];

        /// <summary>The store the module was handed back.</summary>
        internal TableStore? Made { get; private set; }

        public void Register(ModuleBuilder builder) =>
            Made = builder.AddTableStore(store, Rows, shape, typeof(long));
    }
}
