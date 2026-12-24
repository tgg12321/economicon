// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using Economicon.Core;
using Economicon.Core.Jobs;
using Economicon.Sim;
using Economicon.UI;
using Economicon.UI.Tests;
using Microsoft.Extensions.Logging;
using NUnit.Framework;

namespace TestMod.Presentation.Tests;

/// <summary>
/// The stand-in presentation mod binding a table to a view model of its own (goal.md, <c>Moddability</c>):
/// the generator writes the by-name lookup into the mod's assembly, the mod fills the bound list from the
/// publication its simulation side registered, and the warmth the simulation published is read back out of
/// the cells a layout placed, through the engine's public API alone.
/// </summary>
public class WarmthTableTests
{
    private const int Buffers = 3;

    // The stove's cell and the two after it: the cells whose warmth is the mod's own, so the table shows
    // numbers that differ from row to row rather than a column of zeros.
    private const int FirstCellShown = (1 * FloorModule.Width) + 5;

    private const int RowHeight = 20;

    private const int PixelSize = 6;

    // A megabyte holds the font the mod commits several times over.
    private const int LargestFontBytes = 1024 * 1024;

    private const int RowsShown = 3;

    private static readonly int[] ColumnWidths = [40, 60];

    [Test]
    public void LayOut_ATableBoundToTheModsWarmthByName_ShowsTheCellsThePublicationHandedOver()
    {
        using var metrics = new MetricSampler(capacity: 1);
        var world = WorldOf(metrics);
        var readings = new WarmthReadings(Buffers);
        readings.Subscribe(world);
        world.Advance();
        world.Advance();

        Assert.That(readings.TakeTheNewest(), Is.True);

        var bound = new BoundValues<WarmthReadings>(readings);
        var table = new TableWidget(
            bound.Rows("Cells", readings.Rows), ColumnWidths, RowHeight, FaceOfTheModsFont(), PixelSize);
        var tree = new WidgetTree();
        tree.Add(WidgetTree.Root, tree.KindFor(WidgetTree.Table), new WidgetLayout { Grow = 1 }, table);
        table.ScrollOffset = FirstCellShown * RowHeight;
        tree.LayOut(ColumnWidths[0] + ColumnWidths[1], RowsShown * RowHeight);

        // A tick's heating runs before the publish step of the same tick, so the publication of tick t
        // carries the warmth after t + 1 ticks of it (work/m4-publication, TestModPublicationTests).
        var warmth = FloorModule.WarmthAfter(readings.Tick + 1);
        Assert.Multiple(() =>
        {
            Assert.That(warmth[FirstCellShown], Is.GreaterThan(0), "the stove's cell warmed");
            Assert.That(table.Rows.RowCount, Is.EqualTo(FloorModule.Width * FloorModule.Height));
            Assert.That(TextsOf(table), Is.EqualTo(new[]
            {
                Written(FirstCellShown), Written(warmth[FirstCellShown]),
                Written(FirstCellShown + 1), Written(warmth[FirstCellShown + 1]),
                Written(FirstCellShown + 2), Written(warmth[FirstCellShown + 2]),
            }));
        });
    }

    // The other three kinds, over the same publication: a label and a checkbox bound to the view model's own
    // scalars by name, read back out of the text the layout placed and the box the frame would draw.
    [Test]
    public void Refresh_ALabelAndACheckboxBoundToTheModsViewModelByName_ShowWhatThePublicationHandedOver()
    {
        using var metrics = new MetricSampler(capacity: 1);
        var world = WorldOf(metrics);
        var readings = new WarmthReadings(Buffers);
        readings.Subscribe(world);
        world.Advance();
        world.Advance();
        Assert.That(readings.TakeTheNewest(), Is.True);

        var bound = new BoundValues<WarmthReadings>(readings);
        var face = FaceOfTheModsFont();
        var label = new TextWidget("", face, PixelSize);
        var whole = new CheckboxWidget("Whole floor", face, PixelSize);
        bound.Shows(label, "TakenAt", readings.Text);
        bound.Shows(whole, "WholeFloor", readings.Truth);
        var tree = new WidgetTree();
        tree.Add(WidgetTree.Root, tree.KindFor(WidgetTree.Text), new WidgetLayout { Grow = 1 }, label);
        tree.Add(WidgetTree.Root, tree.KindFor(WidgetTree.Checkbox), new WidgetLayout { Grow = 1 }, whole);
        bound.Refresh(tick: 0);
        tree.LayOut(ColumnWidths[0] + ColumnWidths[1], RowsShown * RowHeight);

        Assert.Multiple(() =>
        {
            Assert.That(label.Text, Is.EqualTo(Written(readings.Tick)));
            Assert.That(label.LaidOut.GlyphCount, Is.EqualTo(label.Text.Length));
            Assert.That(whole.Checked, Is.True);
        });
    }

    [Test]
    public void Rows_ANameNoBoundListOfTheViewModelHas_RefusesNamingTheViewModelAndTheNamesItHas()
    {
        var readings = new WarmthReadings(Buffers);
        var bound = new BoundValues<WarmthReadings>(readings);

        var thrown = Assert.Throws<ArgumentException>(() => bound.Rows("Warmth", readings.Rows));

        Assert.That(
            thrown!.Message, Does.Contain("WarmthReadings").And.Contain("Warmth").And.Contain("Cells"));
    }

    // The mod's own font, read the way a mod reads one: registered with the engine's library and loaded off
    // the drawing thread, so the table measures its cells against a real face.
    private static IFontFace FaceOfTheModsFont()
    {
        var log = new JsonLinesLog(Stream.Null, world: 1, LogLevel.Information);
        var fonts = new FontLibrary(
            TrueTypeFonts.Read, LargestFontBytes, log.CreateLogger(Nameplate.FontId.ToString()));
        var font = fonts.Register(Nameplate.FontId, TestFonts.Syncopate());
        new ThreadOfItsOwn(() => fonts.Load()).Join();
        Assert.That(fonts.TryFace(font, out var face), Is.True, "the mod's font is ready to measure with");

        return face!;
    }

    private static string Written(long value) => value.ToString(CultureInfo.InvariantCulture);

    private static string[] TextsOf(TableWidget table)
    {
        var texts = new string[table.Cells.Length];
        for (var cell = 0; cell < texts.Length; cell++)
        {
            texts[cell] = table.TextOf(table.Cells[cell]).ToString();
        }

        return texts;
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
