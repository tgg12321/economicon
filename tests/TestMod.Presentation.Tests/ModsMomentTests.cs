// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Economicon.Core;
using Economicon.Core.Jobs;
using Economicon.Core.Tests;
using Economicon.Persistence;
using Economicon.Render;
using Economicon.Reports;
using Economicon.Sim;
using Microsoft.Extensions.Logging;
using NUnit.Framework;

namespace TestMod.Presentation.Tests;

/// <summary>
/// A moment reported by the mod itself, out of a game composed around the mod and nothing else: the picture
/// holds what the mod drew, the save holds the store the mod registered, the recent log holds the lines the
/// mod wrote, and the bundle is complete (goal.md, "The feature works through mods and across games").
/// </summary>
/// <remarks>
/// Not run beside another fixture: these tests open a game host and draw into it, and one process holds one
/// SDL app, whose event queue every host in it reads.
/// </remarks>
[NonParallelizable]
public class ModsMomentTests
{
    /// <summary>How long a written file is waited for, which the report's own thread closes.</summary>
    private const int LongEnoughForAFileToBeClosed = 10_000;

    private string _reports = string.Empty;

    [SetUp]
    public void MakeAReportsFolder() =>
        _reports = Directory.CreateTempSubdirectory("testmod-floor-moment-").FullName;

    [TearDown]
    public void RemoveTheReportsFolder() => Directory.Delete(_reports, recursive: true);

    /// <summary>
    /// The picture of the moment the mod reported holds what the mod drew: every cell of its floor in the
    /// red its own arithmetic says that cell had reached. A picture of the wrong frame, of a window the view
    /// never drew into, or of a floor laid out for some other size cannot pass this, because the three cells
    /// read are three different reds and one of them is the stove's own.
    /// </summary>
    [Test]
    public void ThePicture_OfTheMomentTheModReported_HoldsTheWarmthTheModsOwnViewDrew()
    {
        using var game = new GameOnTheModsFloor(_reports);
        var folder = game.Reporting.Collecting!.Report.Folder;

        game.FramesUntilTheReportEnds();

        var picture = PngFile.Read(TheFileWritten(Path.Combine(folder, MomentReport.PictureFileName)));
        Assert.Multiple(() =>
        {
            Assert.That(
                (picture.Width, picture.Height),
                Is.EqualTo((GameOnTheModsFloor.WindowSize, GameOnTheModsFloor.WindowSize)));
            Assert.That(At(picture, 5, 1), Is.EqualTo(WarmthAt(5, 1)), "the stove's own cell");
            Assert.That(At(picture, 0, 4), Is.EqualTo(WarmthAt(0, 4)), "the floor's far corner");
            Assert.That(At(picture, 7, 0), Is.EqualTo(WarmthAt(7, 0)), "a cell two away from the stove");
        });
    }

    /// <summary>
    /// The note in the bundle is the mod's own words: the mod asked for the report through the same surface
    /// a game's code asks through and submitted a note of its own, so what a reader of the report sees is
    /// what the mod said about its floor and not something the engine made up for it.
    /// </summary>
    [Test]
    public void TheNote_OfTheMomentTheModReported_IsTheModsOwnWords()
    {
        using var game = new GameOnTheModsFloor(_reports);
        var folder = game.Reporting.Collecting!.Report.Folder;

        game.FramesUntilTheReportEnds();

        var manifest = TheManifestIn(folder);
        Assert.Multiple(() =>
        {
            Assert.That(game.Moment.Note, Is.Not.Null, "the mod submitted a note");
            Assert.That(manifest.GetProperty("note").GetString(), Is.EqualTo(game.Moment.Note));
            Assert.That(
                manifest.GetProperty("mods")[0].GetProperty("id").GetString(),
                Is.EqualTo("testmod"),
                "and the report names the mod a reader of it needs");
        });
    }

    /// <summary>
    /// The save in the bundle carries the store the mod registered: restored into a world of the mod's own
    /// modules it stands at the tick the copy was taken at, with the stockroom holding exactly the crates the
    /// reporting world's stockroom held. A save that carried only the engine's own stores would leave the
    /// restored shelves empty.
    /// </summary>
    [Test]
    public void TheSave_OfTheMomentTheModReported_CarriesTheStoreTheModRegistered()
    {
        using var game = new GameOnTheModsFloor(_reports);
        var folder = game.Reporting.Collecting!.Report.Folder;
        game.FramesUntilTheReportEnds();
        var crates = CratesOnTheShelvesOf(game.World).ToArray();

        using var reader = new AWorldOfTheModsOwn();
        var restored = reader.Build();
        using var save = File.OpenRead(TheFileClosed(Path.Combine(folder, MomentReport.SaveFileName)));
        var load = new SaveLoad(save, restored, new SaveReadLimits());
        Assert.That(load.ReadTheSave(), Is.Null, "nothing the save needs is missing");
        load.RestoreTheWorld();

        Assert.Multiple(() =>
        {
            Assert.That(crates, Has.Some.GreaterThan(0), "the reporting world's stockroom had taken deliveries");
            Assert.That(
                CratesOnTheShelvesOf(restored).ToArray(),
                Is.EqualTo(crates),
                "and the restored world's shelves hold the same");
            Assert.That(
                restored.Tick,
                Is.EqualTo(GameOnTheModsFloor.TicksOfHeating),
                "at the tick the copy of the world was taken at");
        });
    }

    /// <summary>
    /// The recent log in the bundle holds the mod's own lines: the mod says why it thought the moment worth
    /// keeping, under a category of its own, and that line travels with the report. Without it a reader has
    /// the picture and the state but not the mod's reason for either.
    /// </summary>
    [Test]
    public void TheRecentLog_OfTheMomentTheModReported_HoldsTheLinesTheModWrote()
    {
        using var game = new GameOnTheModsFloor(_reports);
        var folder = game.Reporting.Collecting!.Report.Folder;

        game.FramesUntilTheReportEnds();

        var lines = File.ReadAllLines(TheFileClosed(Path.Combine(folder, MomentReport.LogFileName)));
        var mods = lines.Where(line => line.Contains(FloorMoment.LogCategory, StringComparison.Ordinal));
        Assert.Multiple(() =>
        {
            Assert.That(mods, Is.Not.Empty, "the mod's own lines are in the log the report carries");
            Assert.That(
                mods.First(),
                Does.Contain("warmth"),
                "and they say what the mod saw, not only that it said something");
        });
    }

    /// <summary>
    /// A second game, configured around nothing but the mod, produces a whole report through the public
    /// surface alone: the manifest says it was published and names every artifact beside it, and each of
    /// those files is on disk and readable. The engine's own report fixture proves the same for the first
    /// game, and neither game is named anywhere in the engine's own sources
    /// (Economicon.Quality.Tests.PresentationArchitectureTests).
    /// </summary>
    [Test]
    public void TheBundle_OfAMomentASecondGameReported_HoldsEveryArtifactItsManifestNames()
    {
        using var game = new GameOnTheModsFloor(_reports);
        var folder = game.Reporting.Collecting!.Report.Folder;

        game.FramesUntilTheReportEnds();

        var manifest = TheManifestIn(folder);
        Assert.Multiple(() =>
        {
            Assert.That(
                game.Reporting.TheReport!.Value.Ended,
                Is.EqualTo(HowAMomentEnded.Published),
                "the report was published");
            Assert.That(
                manifest.GetProperty("picture").GetProperty("file").GetString(),
                Is.EqualTo(MomentReport.PictureFileName));
            Assert.That(
                manifest.GetProperty("save").GetProperty("file").GetString(),
                Is.EqualTo(MomentReport.SaveFileName));
            Assert.That(
                manifest.GetProperty("recentLog").GetProperty("file").GetString(),
                Is.EqualTo(MomentReport.LogFileName));
            Assert.That(
                Directory.GetFiles(folder).Select(Path.GetFileName),
                Is.EquivalentTo(new[]
                {
                    MomentReport.FileName,
                    MomentReport.PictureFileName,
                    MomentReport.SaveFileName,
                    MomentReport.LogFileName,
                }),
                "and the bundle holds those files and nothing else");
            Assert.That(
                new FileInfo(Path.Combine(folder, MomentReport.PictureFileName)).Length,
                Is.GreaterThan(0),
                "with a picture in it");
            Assert.That(
                Directory.GetDirectories(_reports),
                Has.Length.EqualTo(1),
                "one report for one moment: a floor that stays hot is the same moment, and the mod asked "
                + "on every frame of the collection");
        });
    }

    // What the mod's own arithmetic says a cell holds after the heating, in the red its view paints with.
    private static Rgba WarmthAt(int x, int y) => new(
        byte.CreateSaturating(
            FloorModule.WarmthAfter(GameOnTheModsFloor.TicksOfHeating)[(y * FloorModule.Width) + x]),
        0,
        0,
        255);

    private static Rgba At(PngFile picture, int x, int y)
    {
        var pixels = picture.Pixels;
        var at = ((y * picture.Width) + x) * 4;
        return new Rgba(pixels[at], pixels[at + 1], pixels[at + 2], pixels[at + 3]);
    }

    // The crates on each shelf of the mod's own stockroom, read through the public API of the table store
    // the mod registered. Read from this thread only because the reporting game's simulation is paused at a
    // boundary with no step outstanding, so no tick is changing the store while it is read.
    private static ReadOnlySpan<long> CratesOnTheShelvesOf(World world) =>
        ((TableStore)world.GetStore(StockroomModule.Stock)).Read<long>(StockroomModule.CratesColumn);

    private static JsonElement TheManifestIn(string folder) =>
        JsonDocument.Parse(TheFileWritten(Path.Combine(folder, MomentReport.FileName))).RootElement;

    // The bytes of a file the report's own thread wrote and closed. A report is published only once every
    // file in it is closed, so the wait is for the publication having reached this thread and no longer.
    private static byte[] TheFileWritten(string path) => File.ReadAllBytes(TheFileClosed(path));

    private static string TheFileClosed(string path)
    {
        Assert.That(
            SpinWait.SpinUntil(() => File.Exists(path), LongEnoughForAFileToBeClosed),
            Is.True,
            $"{Path.GetFileName(path)} was written");
        return path;
    }

    // A world of the mod's own modules to read a report's save into, with the scheduler, metrics and log one
    // needs around it. What a reader of the report brings: the mod, and nothing of the game that wrote it.
    private sealed class AWorldOfTheModsOwn : IDisposable
    {
        private readonly JobScheduler _jobs = new(threadCount: 1);
        private readonly MetricSampler _metrics = new(capacity: 8);
        private readonly JsonLinesLog _log = new(Stream.Null, world: 2, LogLevel.Information);

        internal World Build() =>
            new WorldBuilder(GameOnTheModsFloor.TheModsModules())
            {
                Seed = new WorldSeed(20_261_225),
                Time = TimeProvider.System,
                Log = _log,
                Metrics = _metrics,
                Profiler = new Profiler(TimeProvider.System, capacity: 8),
                Jobs = _jobs,
                ChunkSize = 16,
                MaximumLiveEntityIds = 8,
                TimedTickCapacity = 8,
                HashTickCapacity = 64,
            }.Build();

        public void Dispose()
        {
            _jobs.Dispose();
            _metrics.Dispose();
            _log.Dispose();
        }
    }
}
