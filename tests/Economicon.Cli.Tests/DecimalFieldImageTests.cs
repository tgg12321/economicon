// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Core.Jobs;
using Economicon.Sim;
using Microsoft.Extensions.Logging;
using NUnit.Framework;

namespace Economicon.Cli.Tests;

/// <summary>
/// A grid column of decimal numbers drawn as a picture: the colour of a cell is where its value falls between
/// the grid's lowest and highest finite cell, and a cell that is no number or an endless one takes the ramp's
/// off-scale colour and is counted (work/m2-tier-a-stores/goal.md, T6). The arithmetic runs here, in an
/// assembly with no tier, and reaches a world through the drawing <see cref="GridStoreImage"/> is handed.
/// </summary>
public class DecimalFieldImageTests
{
    private const int Width = 3;
    private const int Height = 2;
    private const int Warmths = 0;
    private const int Breezes = 1;

    private static readonly NamespacedId Climate = new("test:climate");

    // Quarters of the way from 1 to 2, in no order a flip of the image would survive, with the halfway value
    // twice: the picture of them must be the picture of 0 to 4 as whole numbers.
    private static readonly double[] Quarters = [1.0, 1.25, 1.5, 1.75, 2.0, 1.5];
    private static readonly long[] QuartersAsWholes = [0, 1, 2, 3, 4, 2];

    [Test]
    public void Of_AColumnOfDecimals_ColoursEachCellWhereItsValueFallsBetweenTheLowestAndTheHighest()
    {
        var pixels = TheImageOf(Quarters, Warmths, picture => picture.Pixels.ToArray());

        Assert.That(pixels, Is.EqualTo(PixelsOf(QuartersAsWholes)));
    }

    [Test]
    public void Of_AColumnOfDecimals_DescribesTheGridAndItsRangeAsText()
    {
        var description = TheImageOf(Quarters, Warmths, picture => picture.Description);

        Assert.That(description.Store, Is.EqualTo(Climate));
        Assert.That(description.Column, Is.EqualTo(Warmths));
        Assert.That(description.Width, Is.EqualTo(Width));
        Assert.That(description.Height, Is.EqualTo(Height));
        Assert.That(description.ElementType, Is.EqualTo(FieldElementType.Binary64));
        Assert.That(description.MinimumText, Is.EqualTo("1"));
        Assert.That(description.MaximumText, Is.EqualTo("2"));
        Assert.That(description.NotANumberCells, Is.EqualTo(0));
        Assert.That(description.InfiniteCells, Is.EqualTo(0));
        Assert.That(description.Mapping, Is.EqualTo(FieldRamp.Name));
    }

    [Test]
    public void Of_AColumnOfNarrowDecimals_DrawsItTheSameWayAndSaysItWasNarrow()
    {
        var pixels = TheImageOf(Quarters, Breezes, picture => picture.Pixels.ToArray());
        var description = TheImageOf(Quarters, Breezes, picture => picture.Description);

        Assert.That(pixels, Is.EqualTo(PixelsOf(QuartersAsWholes)));
        Assert.That(description.ElementType, Is.EqualTo(FieldElementType.Binary32));
        Assert.That(description.MinimumText, Is.EqualTo("1"));
        Assert.That(description.MaximumText, Is.EqualTo("2"));
    }

    [Test]
    public void Of_AColumnOfCellsThatAreNoNumberOrEndless_PaintsThemOffScaleAndLeavesThemOutOfTheRange()
    {
        double[] cells =
            [double.NaN, double.PositiveInfinity, double.NegativeInfinity, 1.0, 2.0, double.NaN];

        var pixels = TheImageOf(cells, Warmths, picture => picture.Pixels.ToArray());
        var description = TheImageOf(cells, Warmths, picture => picture.Description);

        Assert.That(
            pixels,
            Is.EqualTo(Painted(
                FieldRamp.OffScale,
                FieldRamp.OffScale,
                FieldRamp.OffScale,
                FieldRamp.Stops[0],
                FieldRamp.Stops[^1],
                FieldRamp.OffScale)));
        Assert.That(description.MinimumText, Is.EqualTo("1"));
        Assert.That(description.MaximumText, Is.EqualTo("2"));
        Assert.That(description.NotANumberCells, Is.EqualTo(2));
        Assert.That(description.InfiniteCells, Is.EqualTo(2));
    }

    [Test]
    public void Of_AColumnOfNoFiniteCell_PaintsEveryCellOffScaleAndGivesNoRange()
    {
        var cells = new[]
        {
            double.NaN, double.NaN, double.PositiveInfinity, double.NaN, double.NaN, double.NaN,
        };

        var pixels = TheImageOf(cells, Warmths, picture => picture.Pixels.ToArray());
        var description = TheImageOf(cells, Warmths, picture => picture.Description);

        Assert.That(pixels, Is.EqualTo(Painted(Enumerable.Repeat(FieldRamp.OffScale, Width * Height).ToArray())));
        Assert.That(description.MinimumText, Is.Null);
        Assert.That(description.MaximumText, Is.Null);
        Assert.That(description.NotANumberCells, Is.EqualTo(5));
        Assert.That(description.InfiniteCells, Is.EqualTo(1));
    }

    // The ramp's own answer when every value is the same, which a decimal grid of one value must give too.
    [Test]
    public void Of_AColumnWhoseFiniteCellsAreAllTheSame_PaintsThemTheLowestColour()
    {
        var cells = new[] { 3.5, 3.5, 3.5, 3.5, 3.5, 3.5 };

        var pixels = TheImageOf(cells, Warmths, picture => picture.Pixels.ToArray());
        var description = TheImageOf(cells, Warmths, picture => picture.Description);

        Assert.That(pixels, Is.EqualTo(Painted(Enumerable.Repeat(FieldRamp.Stops[0], Width * Height).ToArray())));
        Assert.That(description.MinimumText, Is.EqualTo("3.5"));
        Assert.That(description.MaximumText, Is.EqualTo("3.5"));
    }

    // A span no decimal number can hold: the ends still take the ends of the ramp and the middle value the
    // middle stop, so a grid of the widest range there is draws as any other.
    [Test]
    public void Of_AColumnSpanningTheWholeDecimalRange_ColoursItsEndsAndItsMiddleAllTheSame()
    {
        var cells = new[] { double.MinValue, 0.0, double.MaxValue, 0.0, 0.0, 0.0 };

        var pixels = TheImageOf(cells, Warmths, picture => picture.Pixels.ToArray());

        Assert.That(
            pixels,
            Is.EqualTo(Painted(
                FieldRamp.Stops[0],
                FieldRamp.Stops[4],
                FieldRamp.Stops[^1],
                FieldRamp.Stops[4],
                FieldRamp.Stops[4],
                FieldRamp.Stops[4])));
    }

    // A picture of a decimal column is a read and nothing else: the store it was drawn from is not hashed for
    // it, and the world goes on hashing what it would have hashed.
    [Test]
    public void Of_ADecimalColumn_LeavesTheTrailAndTheFinalHashAsIfNoPictureHadBeenDrawn()
    {
        var (trail, hash, hashes) = TwoTicks(drawingAPicture: true);
        var (trailWithout, hashWithout, hashesWithout) = TwoTicks(drawingAPicture: false);

        Assert.That(trail, Is.EqualTo(trailWithout));
        Assert.That(hash, Is.EqualTo(hashWithout));
        Assert.That(hashes, Is.EqualTo(hashesWithout));
    }

    // The cells coloured one by one through the public mapping, as whole numbers at the same places on the
    // scale: pixel (x, y) is the colour of the cell in row y * Width + x.
    private static byte[] PixelsOf(long[] cells)
    {
        var colours = new FieldColour[cells.Length];
        for (var cell = 0; cell < cells.Length; cell++)
        {
            colours[cell] = FieldRamp.ColourOf(cells[cell], minimum: 0, maximum: 4);
        }

        return Painted(colours);
    }

    private static byte[] Painted(params FieldColour[] colours)
    {
        var pixels = new byte[colours.Length * 3];
        for (var cell = 0; cell < colours.Length; cell++)
        {
            pixels[cell * 3] = colours[cell].Red;
            pixels[(cell * 3) + 1] = colours[cell].Green;
            pixels[(cell * 3) + 2] = colours[cell].Blue;
        }

        return pixels;
    }

    // A ref struct cannot leave the scope it was drawn in, so each test takes what it needs out of the
    // picture here.
    private static T TheImageOf<T>(double[] cells, int column, ImageReading<T> reading)
    {
        using var metrics = new MetricSampler(capacity: 1);
        using var jobs = new JobScheduler(threadCount: 1);
        var world = WorldOf(cells, metrics, jobs);
        world.Advance();

        return reading(GridStoreImage.Of(new FieldRasterizer(), world, Climate, column, DecimalFieldImage.Of));
    }

    // Two ticks of the same world, with a picture of its decimal column drawn between them or not.
    private static (HashTrailEntry[] Trail, ulong Hash, long Hashes) TwoTicks(bool drawingAPicture)
    {
        using var metrics = new MetricSampler(capacity: 1);
        using var jobs = new JobScheduler(threadCount: 1);
        var world = WorldOf(Quarters, metrics, jobs);
        world.Advance();
        if (drawingAPicture)
        {
            _ = GridStoreImage.Of(new FieldRasterizer(), world, Climate, Warmths, DecimalFieldImage.Of);
        }

        world.Advance();
        var trail = new HashTrailEntry[world.HashTrail.Count];
        for (var i = 0; i < trail.Length; i++)
        {
            trail[i] = world.HashTrail[i];
        }

        return (trail, world.FinalStateHash(), world.GetStore(Climate).HashCount);
    }

    private static World WorldOf(double[] cells, MetricSampler metrics, JobScheduler jobs)
    {
        var time = TimeProvider.System;
        return new WorldBuilder([new ClimateGrid(cells)])
        {
            Seed = new WorldSeed(7),
            Time = time,
            Log = new JsonLinesLog(Stream.Null, world: 1, LogLevel.Information),
            Metrics = metrics,
            Profiler = new Profiler(time, capacity: 64),
            Jobs = jobs,
            ChunkSize = 1,
            MaximumLiveEntityIds = 1,
            TimedTickCapacity = 8,
        }.Build();
    }

    private delegate T ImageReading<out T>(FieldImage picture);

    /// <summary>
    /// A module that registers one grid store of a wide and a narrow decimal column, the way a tier A mod
    /// would, and a system that fills both from the values it was given.
    /// </summary>
    private sealed class ClimateGrid(double[] cells) : IModule
    {
        public NamespacedId Id { get; } = new("test:weather");

        public ModuleVersion Version => new(1, 0, 0);

        public IReadOnlyList<NamespacedId> DependsOn => [];

        public void Register(ModuleBuilder builder)
        {
            ArgumentNullException.ThrowIfNull(builder);
            var table = builder.AddTableStore(
                Climate, cells.Length, new GridShape(Width, Height), typeof(double), typeof(float));
            builder.AddSystem(
                new SystemDeclaration(new NamespacedId("test:weather"), SystemPhase.Update, new Filling(table, cells))
                {
                    Writes = [Climate],
                });
        }
    }

    private sealed class Filling(TableStore table, double[] cells) : ISystem
    {
        public void Run(in SystemContext context)
        {
            var warmths = table.Write<double>(Warmths);
            var breezes = table.Write<float>(Breezes);
            for (var row = 0; row < cells.Length; row++)
            {
                warmths[row] = cells[row];
                breezes[row] = (float)cells[row];
            }
        }
    }
}
