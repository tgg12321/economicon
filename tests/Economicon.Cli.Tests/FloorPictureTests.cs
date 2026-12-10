// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Core.Jobs;
using Economicon.Sim;
using Microsoft.Extensions.Logging;
using NUnit.Framework;
using TestMod;

namespace Economicon.Cli.Tests;

/// <summary>
/// A mod's own map-like state drawn as a picture (testmods/TestMod, FloorModule): a grid table store the mod
/// registers with a width and a height through the public API alone, asked for by its <c>pack:name</c>, and
/// the rasterizer called straight on a plain array of the mod's own. What a mod gets is what the engine gets
/// (work/m2-field-images/goal.md, "A mod can use it").
/// </summary>
public class FloorPictureTests
{
    private const int Ticks = 2;

    // The stove's own cell gains the most each tick and the far western cells the least, so after two ticks
    // of heating the floor's warmth runs from 16 to 26: both ends of the ramp are in the picture.
    private const long Coldest = 16;
    private const long Warmest = 26;

    [Test]
    public void Of_TheModsFloor_ColoursThePixelAtXAndYByTheCellInRowYTimesWidthPlusX()
    {
        using var metrics = new MetricSampler(capacity: 1);
        var world = WorldOf(metrics);
        Advance(world, Ticks);

        var pixels = GridStoreImage
            .Of(new FieldRasterizer(), world, FloorModule.Floor, FloorModule.WarmthColumn)
            .Pixels.ToArray();

        Assert.That(pixels, Is.EqualTo(PixelsOf(FloorModule.WarmthAfter(Ticks))));
    }

    [Test]
    public void Of_TheModsFloor_DescribesTheGridAndNamesTheModsStoreAndItsColumn()
    {
        using var metrics = new MetricSampler(capacity: 1);
        var world = WorldOf(metrics);
        Advance(world, Ticks);

        var description = GridStoreImage
            .Of(new FieldRasterizer(), world, FloorModule.Floor, FloorModule.WarmthColumn)
            .Description;

        Assert.That(description.Store, Is.EqualTo(FloorModule.Floor));
        Assert.That(description.Column, Is.EqualTo(FloorModule.WarmthColumn));
        Assert.That(description.Width, Is.EqualTo(FloorModule.Width));
        Assert.That(description.Height, Is.EqualTo(FloorModule.Height));
        Assert.That(description.ElementType, Is.EqualTo(FieldElementType.Whole));
        Assert.That(description.Minimum, Is.EqualTo(Coldest));
        Assert.That(description.Maximum, Is.EqualTo(Warmest));
        Assert.That(description.Mapping, Is.EqualTo(FieldRamp.Name));
    }

    // The other half of what a mod can draw: no world and no store, just an array the mod built itself.
    [Test]
    public void Render_TheModsOwnPlainArrayOfWarmth_ColoursEveryCellByTheMappingAndNamesNoStore()
    {
        var warmth = FloorModule.WarmthAfter(Ticks);

        var image = new FieldRasterizer().Render(FloorModule.Width, FloorModule.Height, warmth);

        Assert.That(image.Pixels.ToArray(), Is.EqualTo(PixelsOf(warmth)));
        Assert.That(image.Description.Minimum, Is.EqualTo(Coldest));
        Assert.That(image.Description.Maximum, Is.EqualTo(Warmest));
        Assert.That(image.Description.Store, Is.EqualTo(default(NamespacedId)));
    }

    // The cells coloured one by one through the public mapping, which is what a picture of them must agree
    // with: pixel (x, y) is the colour of the cell in row y * Width + x.
    private static byte[] PixelsOf(long[] cells)
    {
        var pixels = new byte[cells.Length * 3];
        for (var cell = 0; cell < cells.Length; cell++)
        {
            var colour = FieldRamp.ColourOf(cells[cell], Coldest, Warmest);
            pixels[cell * 3] = colour.Red;
            pixels[(cell * 3) + 1] = colour.Green;
            pixels[(cell * 3) + 2] = colour.Blue;
        }

        return pixels;
    }

    private static void Advance(World world, int ticks)
    {
        for (var tick = 0; tick < ticks; tick++)
        {
            world.Advance();
        }
    }

    // A world of the mod's floor alone, built the way any host builds one.
    private static World WorldOf(MetricSampler metrics)
    {
        var time = TimeProvider.System;
        return new WorldBuilder([new FloorModule()])
        {
            Seed = new WorldSeed(7),
            Time = time,
            Log = new JsonLinesLog(Stream.Null, world: 1, LogLevel.Information),
            Metrics = metrics,
            Profiler = new Profiler(time, capacity: 64),
            // No system of this world splits its work: a scheduler of the calling thread alone makes no
            // thread, so nothing is left to dispose.
            Jobs = new JobScheduler(threadCount: 1),
            ChunkSize = 1,
            MaximumLiveEntityIds = 1,
            TimedTickCapacity = 8,
        }.Build();
    }
}
