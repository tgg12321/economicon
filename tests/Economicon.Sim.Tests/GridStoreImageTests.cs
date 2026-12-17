// SPDX-License-Identifier: AGPL-3.0-only

using System.Buffers;
using Economicon.Core;
using NUnit.Framework;

namespace Economicon.Sim.Tests;

/// <summary>
/// One column of a grid table store drawn as a picture: the world, the store's <c>pack:name</c> and the
/// column in, the pixels and their description out (work/m2-field-images/goal.md, "A grid store to a
/// picture"). Making a picture only reads: it writes nothing to the world.
/// </summary>
public class GridStoreImageTests
{
    private const int Width = 3;
    private const int Height = 2;
    private const int Metres = 0;
    private const int Slopes = 1;
    private const int Warmths = 2;

    private static readonly NamespacedId Heights = new("test:heights");

    // Six distinct values spanning 0..8, each landing on a stop exactly: the highest in the top-left cell and
    // the lowest in the bottom-right, so no flip of the image survives.
    private static readonly long[] Cells = [8, 1, 2, 3, 4, 0];

    [Test]
    public void Of_AColumnOfWholeNumbers_ColoursThePixelAtXAndYByTheCellInRowYTimesWidthPlusX()
    {
        using var host = new WorldHost();
        var world = host.Build([new GridModule(Heights, new GridShape(Width, Height), Cells)]);
        world.Advance();

        var pixels = GridStoreImage.Of(new FieldRasterizer(), world, Heights, Metres).Pixels.ToArray();

        Assert.That(pixels, Is.EqualTo(PixelsOf(Cells)));
    }

    [Test]
    public void Of_AColumn_DescribesTheGridAndNamesTheStoreAndTheColumn()
    {
        using var host = new WorldHost();
        var world = host.Build([new GridModule(Heights, new GridShape(Width, Height), Cells)]);
        world.Advance();

        var description = GridStoreImage.Of(new FieldRasterizer(), world, Heights, Metres).Description;

        Assert.That(description.Store, Is.EqualTo(Heights));
        Assert.That(description.Column, Is.EqualTo(Metres));
        Assert.That(description.Width, Is.EqualTo(Width));
        Assert.That(description.Height, Is.EqualTo(Height));
        Assert.That(description.ElementType, Is.EqualTo(FieldElementType.Whole));
        Assert.That(description.Minimum, Is.EqualTo(0));
        Assert.That(description.Maximum, Is.EqualTo(8));
        Assert.That(description.Mapping, Is.EqualTo(FieldRamp.Name));
    }

    // A Fixed64 column is drawn by its raw counts of 2⁻³² steps, so the same numbers held as Fixed64 values
    // give the same picture as the whole-number column beside them.
    [Test]
    public void Of_AColumnOfFixed64_DrawsItsRawValuesAndSaysSo()
    {
        using var host = new WorldHost();
        var world = host.Build([new GridModule(Heights, new GridShape(Width, Height), Cells)]);
        world.Advance();

        var image = GridStoreImage.Of(new FieldRasterizer(), world, Heights, Slopes);

        Assert.That(image.Description.ElementType, Is.EqualTo(FieldElementType.Fixed64));
        Assert.That(image.Description.Column, Is.EqualTo(Slopes));
        Assert.That(image.Description.Minimum, Is.EqualTo(Fixed64.Zero.Raw));
        Assert.That(image.Description.Maximum, Is.EqualTo(((Fixed64)8).Raw));
        Assert.That(image.Pixels.ToArray(), Is.EqualTo(PixelsOf(Cells)));
    }

    [Test]
    public void Of_AStoreNoModuleRegistered_ThrowsNamingTheStore() =>
        Assert.That(
            () => OfTheWorldsGridStore(new NamespacedId("test:absent"), Metres),
            Throws.ArgumentException.With.Message.Contains("test:absent"));

    [Test]
    public void Of_ATableStoreWithNoGridShape_ThrowsNamingTheStore()
    {
        using var host = new WorldHost();
        var world = host.Build([new GridModule(Heights, shape: null, Cells)]);

        Assert.That(
            () => GridStoreImage.Of(new FieldRasterizer(), world, Heights, Metres),
            Throws.ArgumentException.With.Message.Contains("test:heights").And.Message.Contains("grid"));
    }

    [TestCase(7, "column 7")]
    [TestCase(-1, "column -1")]
    public void Of_AColumnTheStoreHasNot_ThrowsNamingTheStoreAndTheColumn(int column, string columnInTheMessage) =>
        Assert.That(
            () => OfTheWorldsGridStore(Heights, column),
            Throws.InstanceOf<ArgumentOutOfRangeException>()
                .With.Message.Contains("test:heights").And.Message.Contains(columnInTheMessage));

    // A picture is a read and nothing else, so the store it was drawn from is not hashed for it.
    [Test]
    public void Of_AColumn_HashesTheStoreNoFurther()
    {
        using var host = new WorldHost();
        var world = host.Build([new GridModule(Heights, new GridShape(Width, Height), Cells)]);
        world.Advance();
        var store = world.GetStore(Heights);
        var hashes = store.HashCount;

        _ = GridStoreImage.Of(new FieldRasterizer(), world, Heights, Metres);

        Assert.That(store.HashCount, Is.EqualTo(hashes));
    }

    [Test]
    public void Of_AColumn_LeavesTheTrailAndTheFinalHashAsIfNoPictureHadBeenDrawn()
    {
        var (trail, hash) = TwoTicks(drawingAPicture: true);
        var (trailWithout, hashWithout) = TwoTicks(drawingAPicture: false);

        Assert.That(trail, Is.EqualTo(trailWithout));
        Assert.That(hash, Is.EqualTo(hashWithout));
    }

    // Reached by no world: every store a module can register is a table store, and a table store's columns
    // hold long or Fixed64. Both guards are checked here through the assembly's own view of them, so the
    // message a third kind of store or of column would get is the one written for it.
    [Test]
    public void Of_AStoreThatIsNotATableStore_ThrowsNamingTheStore() =>
        Assert.That(
            () => GridStoreImage.Of(new FieldRasterizer(), new StoreOfNoTable(Heights), Metres),
            Throws.ArgumentException.With.Message.Contains("test:heights").And.Message.Contains("table store"));

    // A column of decimal numbers is handed to the drawing the caller supplied, because no simulation
    // assembly may do the arithmetic a decimal scale needs (goal.md, "Agents decide"). What comes back is
    // still told which store and column it was of, exactly as a picture this class drew itself.
    [Test]
    public void Of_ADecimalColumn_HandsTheGridToTheDrawingItWasGiven()
    {
        using var host = new WorldHost();
        var world = host.Build([new GridModule(Heights, new GridShape(Width, Height), Cells)]);
        world.Advance();
        var asked = new List<string>();

        var description = GridStoreImage.Of(
            new FieldRasterizer(),
            world,
            Heights,
            Warmths,
            (rasterizer, table, column, shape) =>
            {
                asked.Add(FormattableString.Invariant($"{table.Id} {column} {shape.Width}x{shape.Height}"));
                return new FieldImage(
                    rasterizer.Canvas(shape.Width, shape.Height),
                    FieldRamp.DescriptionOf(shape.Width, shape.Height, FieldElementType.Binary64) with
                    {
                        MinimumText = "0",
                        MaximumText = "4",
                    });
            }).Description;

        Assert.That(asked, Is.EqualTo(new[] { FormattableString.Invariant($"{Heights} {Warmths} {Width}x{Height}") }));
        Assert.That(description.Store, Is.EqualTo(Heights));
        Assert.That(description.Column, Is.EqualTo(Warmths));
        Assert.That(description.ElementType, Is.EqualTo(FieldElementType.Binary64));
        Assert.That(description.MaximumText, Is.EqualTo("4"));
    }

    [Test]
    public void Of_ADecimalColumnAndNoDrawingForOne_ThrowsNamingTheStoreAndTheColumn() =>
        Assert.That(
            () => OfTheWorldsGridStore(Heights, Warmths),
            Throws.ArgumentException.With.Message.Contains("test:heights")
                .And.Message.Contains("column 2").And.Message.Contains("decimal numbers"));

    [Test]
    public void DrawableTypeOf_AColumnOfNeitherLongNorFixed64_ThrowsNamingTheStoreTheColumnAndTheType() =>
        Assert.That(
            () => GridStoreImage.DrawableTypeOf(Heights, column: 1, typeof(int)),
            Throws.ArgumentException.With.Message.Contains("test:heights")
                .And.Message.Contains("1").And.Message.Contains("Int32")
                .And.Message.Contains("Int64").And.Message.Contains("Fixed64")
                .And.Message.Contains("Double").And.Message.Contains("Single"));

    [TestCase(typeof(long), FieldElementType.Whole)]
    [TestCase(typeof(Fixed64), FieldElementType.Fixed64)]
    [TestCase(typeof(double), FieldElementType.Binary64)]
    [TestCase(typeof(float), FieldElementType.Binary32)]
    public void DrawableTypeOf_AColumnTheRampCanDraw_IsItsElementType(Type columnType, FieldElementType expected) =>
        Assert.That(GridStoreImage.DrawableTypeOf(Heights, column: 0, columnType), Is.EqualTo(expected));

    // The cells coloured one by one through the public mapping, which is what the picture must agree with:
    // pixel (x, y) is the colour of the cell in row y * Width + x.
    private static byte[] PixelsOf(long[] cells)
    {
        var pixels = new byte[cells.Length * 3];
        for (var cell = 0; cell < cells.Length; cell++)
        {
            var colour = FieldRamp.ColourOf(cells[cell], minimum: 0, maximum: 8);
            pixels[cell * 3] = colour.Red;
            pixels[(cell * 3) + 1] = colour.Green;
            pixels[(cell * 3) + 2] = colour.Blue;
        }

        return pixels;
    }

    private static FieldImageDescription OfTheWorldsGridStore(NamespacedId store, int column)
    {
        using var host = new WorldHost();
        var world = host.Build([new GridModule(Heights, new GridShape(Width, Height), Cells)]);
        return GridStoreImage.Of(new FieldRasterizer(), world, store, column).Description;
    }

    // Two ticks of the same world, with a picture drawn between them or not: everything the world records of
    // itself has to be the same either way.
    private static (HashTrailEntry[] Trail, ulong Hash) TwoTicks(bool drawingAPicture)
    {
        using var host = new WorldHost();
        var world = host.Build([new GridModule(Heights, new GridShape(Width, Height), Cells)]);
        world.Advance();
        if (drawingAPicture)
        {
            _ = GridStoreImage.Of(new FieldRasterizer(), world, Heights, Metres);
        }

        world.Advance();
        var trail = new HashTrailEntry[world.HashTrail.Count];
        for (var i = 0; i < trail.Length; i++)
        {
            trail[i] = world.HashTrail[i];
        }

        return (trail, world.FinalStateHash());
    }

    /// <summary>
    /// A module that registers one grid store of three columns, the way a mod would, and a system that fills
    /// all three from the values it was given: the whole numbers as they are, the same numbers as
    /// <see cref="Fixed64"/> values, and their halves as decimal numbers.
    /// </summary>
    private sealed class GridModule(NamespacedId store, GridShape? shape, long[] cells) : IModule
    {
        public NamespacedId Id { get; } = new("test:land");

        public ModuleVersion Version => new(1, 0, 0);

        public IReadOnlyList<NamespacedId> DependsOn => [];

        public void Register(ModuleBuilder builder)
        {
            var table = shape is { } grid
                ? builder.AddTableStore(store, cells.Length, grid, typeof(long), typeof(Fixed64), typeof(double))
                : builder.AddTableStore(store, cells.Length, typeof(long), typeof(Fixed64), typeof(double));
            builder.AddSystem(
                new SystemDeclaration(new NamespacedId("test:fill"), SystemPhase.Update, new Filling(table, cells))
                {
                    Writes = [store],
                });
        }
    }

    private sealed class Filling(TableStore table, long[] cells) : ISystem
    {
        public void Run(in SystemContext context)
        {
            var metres = table.Write<long>(Metres);
            var slopes = table.Write<Fixed64>(Slopes);
            var warmths = table.Write<double>(Warmths);
            for (var row = 0; row < cells.Length; row++)
            {
                metres[row] = cells[row];
                slopes[row] = (Fixed64)(int)cells[row];
                warmths[row] = cells[row] / 2.0;
            }
        }
    }

    /// <summary>A store that is no table of columns: what a picture cannot be drawn from.</summary>
    private sealed class StoreOfNoTable(NamespacedId id) : IStateStore
    {
        public NamespacedId Id { get; } = id;

        public long HashCount => 0;

        public bool WrittenSinceItsLastHash => false;

        public ulong Hash() => 0;

        public void WriteBytes(IBufferWriter<byte> writer) => writer.Advance(0);
    }
}
