// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Text;
using Economicon.Core;
using Economicon.Core.Jobs;
using Economicon.Core.Tests;
using Economicon.Sim;
using Microsoft.Extensions.Logging;
using NUnit.Framework;
using TestMod;

namespace Economicon.Cli.Tests;

/// <summary>
/// What <c>econ inspect &lt;snapshot&gt; &lt;store&gt; --image &lt;file&gt;</c> draws: the picture of one
/// column of a grid store the snapshot holds, written where the command line asked, coloured cell by cell
/// the way the public mapping colours a value, described as the public call describes it, and refused with
/// the reason where the store or the column is not one a picture can be drawn from.
/// </summary>
[TestFixture]
internal sealed class InspectImageTests
{
    private const int Ok = 0;
    private const int NothingInTheSnapshot = 1;
    private const int UsageError = 2;
    private const int EngineError = 3;
    private const int ChunkSizeBytes = 256;
    private const int FewTicks = 4;
    private const int WidgetsInspectedATick = 8;

    [Test]
    public void Inspect_OfAGridStoreWithAnImage_ExitsOk_WritingThePngWhereTheCommandLineAsked()
    {
        using var folder = SnapshotFolder.Create();
        var snapshot = TheSnapshotOfTheModsWorld(folder);
        var picture = folder.PathOfOneToBeWritten("floor.png");

        var code = TheBinary(TheModsCatalog(), [snapshot, "testmod:floor", "--image", picture], out _, out var error);

        Assert.Multiple(() =>
        {
            Assert.That(code, Is.EqualTo(Ok), error);
            Assert.That(File.Exists(picture), Is.True);
        });
        var png = PngFile.Read(File.ReadAllBytes(picture));
        Assert.Multiple(() =>
        {
            Assert.That(png.Width, Is.EqualTo(FloorModule.Width));
            Assert.That(png.Height, Is.EqualTo(FloorModule.Height));
        });
    }

    [Test]
    public void Inspect_OfAGridStoreWithAnImage_ColoursEveryPixelAsThePublicMappingColoursThatCell()
    {
        using var folder = SnapshotFolder.Create();
        var snapshot = TheSnapshotOfTheModsWorld(folder);
        var picture = folder.PathOfOneToBeWritten("floor.png");

        var code = TheBinary(TheModsCatalog(), [snapshot, "testmod:floor", "--image", picture], out _, out var error);

        Assert.That(code, Is.EqualTo(Ok), error);
        var png = PngFile.Read(File.ReadAllBytes(picture));
        Assert.That(png.Pixels, Is.EqualTo(PixelsOf(FloorModule.WarmthAfter(FewTicks))));
    }

    [Test]
    public void Inspect_OfAnImageWithJson_WritesWhatThePublicCallDescribesThePictureWith()
    {
        using var folder = SnapshotFolder.Create();
        var snapshot = TheSnapshotOfTheModsWorld(folder);
        var picture = folder.PathOfOneToBeWritten("floor.png");

        var code = TheBinary(
            TheModsCatalog(),
            [snapshot, "testmod:floor", "--image", picture, "--json"],
            out var output,
            out var error);

        Assert.Multiple(() =>
        {
            Assert.That(code, Is.EqualTo(Ok), error);
            Assert.That(output, Is.EqualTo(ThePublicCallsDescription()));
        });
    }

    [Test]
    public void Inspect_OfAnImageAsText_PrintsTheFileItWroteAndEveryFieldOfTheDescription()
    {
        using var folder = SnapshotFolder.Create();
        var snapshot = TheSnapshotOfTheModsWorld(folder);
        var picture = folder.PathOfOneToBeWritten("floor.png");

        var code = TheBinary(TheModsCatalog(), [snapshot, "testmod:floor", "--image", picture], out var output, out var error);

        Assert.Multiple(() =>
        {
            Assert.That(code, Is.EqualTo(Ok), error);
            Assert.That(output, Does.Contain($"image {picture}"));
            Assert.That(output, Does.Contain("store testmod:floor"));
            Assert.That(output, Does.Contain("column 0"));
            Assert.That(output, Does.Contain($"width {FloorModule.Width}"));
            Assert.That(output, Does.Contain($"height {FloorModule.Height}"));
            Assert.That(output, Does.Contain("elementType long"));
            Assert.That(output, Does.Contain($"mapping {FieldRamp.Name}"));
        });
    }

    [Test]
    public void Inspect_OfAColumnOfFixed64Values_DrawsThatColumnAndSaysWhatItHolds()
    {
        using var folder = SnapshotFolder.Create();
        var snapshot = ThePriceMapSnapshot(folder);
        var picture = folder.PathOfOneToBeWritten("prices.png");

        var code = TheBinary(
            ThePriceMapsCatalog(),
            [snapshot, "pricemap:cells", "--image", picture, "--column", "1", "--json"],
            out var output,
            out var error);

        Assert.Multiple(() =>
        {
            Assert.That(code, Is.EqualTo(Ok), error);
            Assert.That(output, Does.Contain("\"store\":\"pricemap:cells\""));
            Assert.That(output, Does.Contain("\"column\":1"));
            Assert.That(output, Does.Contain("\"elementType\":\"Fixed64\""));
            Assert.That(output, Does.Contain("\"minimum\":1.0000000000"));
            Assert.That(output, Does.Contain("\"maximum\":6.0000000000"));
        });
        var png = PngFile.Read(File.ReadAllBytes(picture));
        Assert.Multiple(() =>
        {
            Assert.That(png.Width, Is.EqualTo(PriceMapModule.Width));
            Assert.That(png.Height, Is.EqualTo(PriceMapModule.Height));
        });
    }

    [TestCase("testmod:desk", TestName = "a table store registered with no grid shape")]
    [TestCase("testmod:order", TestName = "a store that is no table of columns")]
    public void Inspect_OfAnImageOfAStoreThatIsNoGrid_ExitsOne_SayingWhyNothingCanBeDrawnFromIt(string store)
    {
        using var folder = SnapshotFolder.Create();
        var snapshot = TheSnapshotOfTheModsWorld(folder);
        var picture = folder.PathOf("nothing.png");

        var code = TheBinary(TheModsCatalog(), [snapshot, store, "--image", picture], out var output, out var error);

        Assert.Multiple(() =>
        {
            Assert.That(code, Is.EqualTo(NothingInTheSnapshot));
            Assert.That(error, Does.Contain(store));
            Assert.That(output, Is.Empty);
            Assert.That(File.Exists(picture), Is.False);
        });
    }

    // A column of decimal numbers is drawn by the verb as well, through the drawing the binary hands the
    // engine: the range beside the picture is the decimal range of the cells, not the whole numbers nearest
    // it, so a grid whose cells are halves of a degree says so.
    [Test]
    public void Inspect_OfAColumnOfDecimalNumbers_DrawsThatColumnAndSaysItsDecimalRange()
    {
        using var folder = SnapshotFolder.Create();
        var snapshot = ThePriceMapSnapshot(folder);
        var picture = folder.PathOfOneToBeWritten("warmths.png");

        var code = TheBinary(
            ThePriceMapsCatalog(),
            [
                snapshot,
                "pricemap:cells",
                "--image",
                picture,
                "--column",
                PriceMapModule.WarmthColumn.ToString(CultureInfo.InvariantCulture),
                "--json",
            ],
            out var output,
            out var error);

        Assert.Multiple(() =>
        {
            Assert.That(code, Is.EqualTo(Ok), error);
            Assert.That(output, Does.Contain("\"store\":\"pricemap:cells\""));
            Assert.That(output, Does.Contain("\"elementType\":\"double\""));
            Assert.That(output, Does.Contain("\"minimum\":0.5"));
            Assert.That(output, Does.Contain("\"maximum\":3"));
            Assert.That(output, Does.Contain("\"notANumberCells\":0"));
            Assert.That(output, Does.Contain("\"infiniteCells\":0"));
        });
        var png = PngFile.Read(File.ReadAllBytes(picture));
        Assert.Multiple(() =>
        {
            Assert.That(png.Width, Is.EqualTo(PriceMapModule.Width));
            Assert.That(png.Height, Is.EqualTo(PriceMapModule.Height));
        });
    }

    [TestCase("2", TestName = "a column no picture can be drawn from")]
    [TestCase("4", TestName = "a column the store has not")]
    public void Inspect_OfAnImageOfAColumnThatCannotBeDrawn_ExitsOne_SayingWhichColumn(string column)
    {
        using var folder = SnapshotFolder.Create();
        var snapshot = ThePriceMapSnapshot(folder);
        var picture = folder.PathOf("nothing.png");

        var code = TheBinary(
            ThePriceMapsCatalog(),
            [snapshot, "pricemap:cells", "--image", picture, "--column", column],
            out var output,
            out var error);

        Assert.Multiple(() =>
        {
            Assert.That(code, Is.EqualTo(NothingInTheSnapshot));
            Assert.That(error, Does.Contain(column));
            Assert.That(output, Is.Empty);
            Assert.That(File.Exists(picture), Is.False);
        });
    }

    [Test]
    public void Inspect_OfAnImageOfAStoreTheSnapshotHasNot_ExitsOne_NamingTheStore()
    {
        using var folder = SnapshotFolder.Create();
        var snapshot = TheSnapshotOfTheModsWorld(folder);
        var picture = folder.PathOf("nothing.png");

        var code = TheBinary(
            TheModsCatalog(), [snapshot, "testmod:nothing", "--image", picture], out var output, out var error);

        Assert.Multiple(() =>
        {
            Assert.That(code, Is.EqualTo(NothingInTheSnapshot));
            Assert.That(error, Does.Contain("testmod:nothing"));
            Assert.That(output, Is.Empty);
            Assert.That(File.Exists(picture), Is.False);
        });
    }

    [TestCase("--image", TestName = "a picture of no store at all")]
    [TestCase("testmod:floor/0", "--image", TestName = "a picture of a row and not a store")]
    [TestCase("testmod:floor/0/warmth", "--image", TestName = "a picture of a field and not a store")]
    public void Inspect_OfAnImageOfAnythingButAStore_ExitsTwo_SayingAPictureIsOfAStore(params string[] asked)
    {
        using var folder = SnapshotFolder.Create();
        var snapshot = TheSnapshotOfTheModsWorld(folder);
        var picture = folder.PathOf("nothing.png");

        var code = TheBinary(TheModsCatalog(), [snapshot, .. asked, picture], out var output, out var error);

        Assert.Multiple(() =>
        {
            Assert.That(code, Is.EqualTo(UsageError));
            Assert.That(error, Does.Contain("--image"));
            Assert.That(output, Is.Empty);
            Assert.That(File.Exists(picture), Is.False);
        });
    }

    [Test]
    public void Inspect_OfAColumnWithNoImage_ExitsTwo_SayingAColumnOnlyPicksWhatAPictureIsOf()
    {
        using var folder = SnapshotFolder.Create();
        var snapshot = TheSnapshotOfTheModsWorld(folder);

        var code = TheBinary(
            TheModsCatalog(), [snapshot, "testmod:floor", "--column", "0"], out var output, out var error);

        Assert.Multiple(() =>
        {
            Assert.That(code, Is.EqualTo(UsageError));
            Assert.That(error, Does.Contain("--column"));
            Assert.That(output, Is.Empty);
        });
    }

    [Test]
    public void Inspect_OfAnImageIntoAFolderThatIsNotThere_ExitsThree_SayingTheFileCannotBeWritten()
    {
        using var folder = SnapshotFolder.Create();
        var snapshot = TheSnapshotOfTheModsWorld(folder);
        var picture = folder.PathOf(Path.Combine("nowhere", "floor.png"));

        var code = TheBinary(
            TheModsCatalog(), [snapshot, "testmod:floor", "--image", picture], out var output, out var error);

        Assert.Multiple(() =>
        {
            Assert.That(code, Is.EqualTo(EngineError));
            Assert.That(error, Does.Contain(picture));
            Assert.That(output, Is.Empty);
        });
    }

    // The cells coloured one by one through the public mapping, which a picture of the store's column has to
    // agree with: pixel (x, y) is the colour of the cell in row y * width + x, over the range the grid holds.
    private static byte[] PixelsOf(long[] cells)
    {
        var pixels = new byte[cells.Length * 3];
        var coldest = cells.Min();
        var warmest = cells.Max();
        for (var cell = 0; cell < cells.Length; cell++)
        {
            var colour = FieldRamp.ColourOf(cells[cell], coldest, warmest);
            pixels[cell * 3] = colour.Red;
            pixels[(cell * 3) + 1] = colour.Green;
            pixels[(cell * 3) + 2] = colour.Blue;
        }

        return pixels;
    }

    // The mod's own world, four ticks in, as the query tests build it.
    private static string TheSnapshotOfTheModsWorld(SnapshotFolder folder)
    {
        using var world = new ModWorld();
        world.Advance(FewTicks);
        return folder.Write("world.snapshot", world.World, ChunkSizeBytes);
    }

    private static ModuleCatalog TheModsCatalog() =>
        new(
            () => new DispatchModule(),
            () => new OrdersModule(),
            () => new FloorModule(),
            () => new StockroomModule(),
            () => new InspectionModule(WidgetsInspectedATick));

    // A world of the price map alone, whose grid store holds a column of each kind a table store can.
    private static string ThePriceMapSnapshot(SnapshotFolder folder)
    {
        using var metrics = new MetricSampler(capacity: 1);
        using var jobs = new JobScheduler(threadCount: 1);
        var time = TimeProvider.System;
        var world = new WorldBuilder([new PriceMapModule()])
        {
            Seed = new WorldSeed(11),
            Time = time,
            Log = new JsonLinesLog(Stream.Null, world: 1, LogLevel.Information),
            Metrics = metrics,
            Profiler = new Profiler(time, capacity: 64),
            Jobs = jobs,
            ChunkSize = 1,
            MaximumLiveEntityIds = 1,
            TimedTickCapacity = 8,
        }.Build();
        return folder.Write("price-map.snapshot", world, ChunkSizeBytes);
    }

    private static ModuleCatalog ThePriceMapsCatalog() => new(() => new PriceMapModule());

    // The description the public call gives for the same store and column on a world of the same state,
    // which is what the verb prints.
    private static string ThePublicCallsDescription()
    {
        using var world = new ModWorld();
        world.Advance(FewTicks);
        var description = GridStoreImage
            .Of(new FieldRasterizer(), world.World, FloorModule.Floor, FloorModule.WarmthColumn)
            .Description;
        using var written = new MemoryStream();
        FieldImageJson.Write(description, written);
        return Encoding.UTF8.GetString(written.ToArray()) + "\n";
    }

    private static int TheBinary(ModuleCatalog catalog, string[] args, out string output, out string error)
    {
        using var written = new StringWriter();
        using var problems = new StringWriter();
        var code = Program.Run(["inspect", .. args], written, problems, TimeProvider.System, catalog);
        output = written.ToString();
        error = problems.ToString();
        return code;
    }
}
