// SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics;
using System.Numerics;
using Mercator.Core;
using Mercator.Platform;
using Mercator.Render;
using Mercator.Render.Tests;
using Mercator.Testing;
using Microsoft.Extensions.Logging;
using NUnit.Framework;

namespace TestMod.Presentation.Tests;

/// <summary>
/// The stand-in presentation mod drawing a lit surface whose colours come out of a record per cell
/// (work/lit-planets/goal.md, *Moddability*): a four-walled tower turned so two of its walls face the
/// camera, one wall one cell, shaded by the sun and the ambient light the mod hands the pass. Everything
/// the mod does here goes through the engine's public render API, so a capability the engine kept to itself
/// would leave this fixture unable to compile or unable to draw.
/// </summary>
// One App at a time in a process, so this fixture never runs beside another.
[NonParallelizable]
public class WidgetTowerTests
{
    // Where the camera sees each of the two walls facing it, four columns clear of the near edge between
    // them and of the silhouette outside them. The tower is 4 world units across its footprint, so its near
    // edge stands 2 units from the camera and its left and right corners 4; at a quarter-turn field of view
    // that puts the left wall across columns 16 to 32 and the right wall across 32 to 48. Its walls are 40
    // units tall, which covers every row of the picture from either corner.
    private static readonly PixelBlock LeftWall = new(20, 0, 8, WidgetTower.Side);
    private static readonly PixelBlock RightWall = new(36, 0, 8, WidgetTower.Side);

    // A wall the sun reaches squarely enough and one it does not reach at all, so one picture holds both a
    // day side and a night side.
    private static readonly SceneLight SunFromTheLeft =
        new(new Vector3(-1, 0, 0), new Rgba(255, 255, 255, 255), Ambient);

    // The sun straight down the camera's own line of sight, which both walls facing it stand at the same
    // angle to: each then shows its own cell's colour at the same shade as the other.
    private static readonly SceneLight SunBehindTheCamera =
        new(new Vector3(0, 0, -1), new Rgba(255, 255, 255, 255), Ambient);

    // A record set carries its cells to the GPU over frames, as a mesh does; the clock bounds the wait so a
    // busy PC makes it longer rather than making it too small (WidgetShopfrontTests says why not a frame count).
    private static readonly TimeSpan LongestUploadWait = TimeSpan.FromSeconds(5);

    // The GPU computes the shading, so a channel may land either side of a half (work/lit-planets, T4).
    private const int Tolerance = 2;

    private const int WarmUpFrames = 4;

    private const int MeasuredFrames = 32;

    private App _app = null!;
    private JsonLinesLog _log = null!;
    private WidgetTower _tower = null!;
    private byte[] _pixels = [];

    private static Rgba Ambient => new(64, 64, 64, 255);

    private static Rgba White => new(255, 255, 255, 255);

    // A wall the sun reaches at a half-quarter turn takes the sun's whole colour by the cosine of that angle
    // on top of the ambient: 64 of 255 plus 0.7071, which is 244 of a white cell's 255.
    private static Rgba Sunlit => new(244, 244, 244, 255);

    // A wall the sun is behind takes the ambient light alone.
    private static Rgba Shaded => new(64, 64, 64, 255);

    // What a mod writes over its own array with once the engine has let go of it: a colour no wall was handed
    // over in, so a picture holding it is a picture drawn from memory the mod had taken back.
    private static Rgba WrittenOverAfterwards => new(255, 0, 255, 255);

    [SetUp]
    public void RaiseTheTowerAndCarryItToTheGpu()
    {
        _app = new App();
        _log = new JsonLinesLog(Stream.Null, world: 0, LogLevel.Information);
        _tower = new WidgetTower(_app, _log, PlainWalls(White));
        _pixels = new byte[WidgetTower.Side * WidgetTower.Side * OffscreenTarget.BytesPerPixel];

        var waited = Stopwatch.StartNew();
        while (!_tower.IsReady)
        {
            _tower.Paint(SunBehindTheCamera, _pixels);
            Assert.That(
                waited.Elapsed,
                Is.LessThan(LongestUploadWait),
                "the tower's mesh and its records never reached the GPU");
        }
    }

    [TearDown]
    public void TakeTheTowerDown()
    {
        _tower.Dispose();
        _log.Dispose();
        _app.Dispose();
    }

    [Test]
    public void Paint_WithTheSunToOneSide_LightsTheWallFacingItAndLeavesTheOtherTheAmbientAlone()
    {
        _tower.Paint(SunFromTheLeft, _pixels);
        SaveThePicture("mod-lit-tower-day-and-night");

        Assert.Multiple(() =>
        {
            Assert.That(
                Pixels.FurthestChannelFrom(_pixels, WidgetTower.Side, LeftWall, Sunlit),
                Is.LessThanOrEqualTo(Tolerance),
                "the wall the sun reaches");
            Assert.That(
                Pixels.FurthestChannelFrom(_pixels, WidgetTower.Side, RightWall, Shaded),
                Is.LessThanOrEqualTo(Tolerance),
                "the wall the sun is behind");
        });
    }

    // A cell that lights itself in full shows its own colour whatever the sun does, so this reads the
    // records themselves off the picture rather than a shade of them.
    [Test]
    public void Paint_WithAColourPerWall_DrawsEachWallInItsOwnCellsColour()
    {
        var left = new Rgba(0, 160, 240, 255);
        var right = new Rgba(240, 160, 0, 255);
        _tower.Recolour(GlowingWalls(left, right));
        CarryTheRecolouring();
        SaveThePicture("mod-lit-tower-cell-colours");

        Assert.Multiple(() =>
        {
            Assert.That(
                Pixels.CountOtherThan(_pixels, WidgetTower.Side, LeftWall, left),
                Is.Zero,
                "the wall the camera sees on the left");
            Assert.That(
                Pixels.CountOtherThan(_pixels, WidgetTower.Side, RightWall, right),
                Is.Zero,
                "the wall the camera sees on the right");
        });
    }

    // The mesh is sent once and never again: what a later set of records changes is the picture alone.
    [Test]
    public void Recolour_AfterTheWallsHaveBeenDrawnInOtherColours_DrawsTheNewOnesWithoutResendingTheMesh()
    {
        _tower.Recolour(GlowingWalls(new Rgba(0, 160, 240, 255), new Rgba(240, 160, 0, 255)));
        CarryTheRecolouring();
        var repainted = new Rgba(16, 200, 32, 255);

        _tower.Recolour(GlowingWalls(repainted, repainted));
        var carried = CarryTheRecolouring();

        Assert.Multiple(() =>
        {
            Assert.That(
                Pixels.CountOtherThan(_pixels, WidgetTower.Side, LeftWall, repainted), Is.Zero, "the left wall");
            Assert.That(
                Pixels.CountOtherThan(_pixels, WidgetTower.Side, RightWall, repainted), Is.Zero, "the right wall");
            Assert.That(carried.MeshUploadedBytes, Is.Zero, "the mesh was sent again");
        });
    }

    // The hand-over a game reaching 400,002 cells takes (docs/modding/a-planet-of-cells.md): the colours are
    // the mod's own array until the preparing clears, and from then on the engine draws its own copy of them -
    // so a mod that refills its array the moment the API says it may still sees the walls it handed over.
    [Test]
    public void RecolourOffTheFrame_WithTheWallsArrayRefilledOnceThePreparingClears_DrawsTheColoursHandedOver()
    {
        var left = new Rgba(0, 160, 240, 255);
        var right = new Rgba(240, 160, 0, 255);
        var walls = GlowingWalls(left, right);

        _tower.RecolourOffTheFrame(walls);
        PaintUntilTheWallsAreTheModsAgain();
        Array.Fill(walls, new CellRecord(WrittenOverAfterwards, 0f, 1f));
        CarryTheRecolouring();
        SaveThePicture("mod-lit-tower-handed-over-off-the-frame");

        Assert.Multiple(() =>
        {
            Assert.That(
                Pixels.CountOtherThan(_pixels, WidgetTower.Side, LeftWall, left),
                Is.Zero,
                "the wall the camera sees on the left");
            Assert.That(
                Pixels.CountOtherThan(_pixels, WidgetTower.Side, RightWall, right),
                Is.Zero,
                "the wall the camera sees on the right");
        });
    }

    // The point of the hand-over: the thread that draws checks and packs none of the cells itself
    // (work/cell-records-off-frame/goal.md, *Done when*). Held by where the work ran, not by a clock.
    [Test]
    public void RecolourOffTheFrame_OfEveryWall_ChecksAndPacksNoneOfThemOnTheThreadThatDraws()
    {
        _tower.RecolourOffTheFrame(GlowingWalls(new Rgba(0, 160, 240, 255), new Rgba(240, 160, 0, 255)));
        var carried = CarryTheRecolouring();

        Assert.Multiple(() =>
        {
            Assert.That(carried.CellRecordsCheckedOnTheFrameThread, Is.Zero, "walls checked on the frame");
            Assert.That(
                _tower.RecolouringPackedOnThread,
                Is.Not.EqualTo(carried.FrameThread),
                "the walls were packed on the thread that draws");
            Assert.That(_tower.RecolouringRefused, Is.Null);
        });
    }

    // A record no lit mesh can be drawn from is found where there is no call left to throw out of, so a mod
    // reads why off the tower instead and the picture it was drawing stands.
    [Test]
    public void RecolourOffTheFrame_WithAWallNoMeshCanDraw_NamesTheWallAndGoesOnDrawingTheColoursItHolds()
    {
        var left = new Rgba(0, 160, 240, 255);
        var right = new Rgba(240, 160, 0, 255);
        _tower.RecolourOffTheFrame(GlowingWalls(left, right));
        CarryTheRecolouring();
        var impossible = GlowingWalls(left, right);
        impossible[WidgetTower.WallOnTheLeft] = new CellRecord(left, float.NaN, 1f);

        _tower.RecolourOffTheFrame(impossible);
        CarryTheRecolouring();

        Assert.Multiple(() =>
        {
            Assert.That(
                _tower.RecolouringRefused,
                Does.Contain(FormattableString.Invariant($"Cell {WidgetTower.WallOnTheLeft}")),
                "the refusal names no wall");
            Assert.That(
                Pixels.CountOtherThan(_pixels, WidgetTower.Side, LeftWall, left),
                Is.Zero,
                "the wall the camera sees on the left");
        });
    }

    // What the mod drew is readable from the frame's own report, as the engine's own scenes are
    // (.claude/rules/visibility.md).
    [Test]
    public void Paint_OfTheTower_ReportsTheCellsItsRecordsHoldAndTheLightItWasGiven()
    {
        var report = _tower.Paint(SunFromTheLeft, _pixels);

        Assert.Multiple(() =>
        {
            Assert.That(report.CellsInRecordSets, Is.EqualTo(WidgetTower.Walls));
            Assert.That(report.SceneLight, Is.EqualTo(SunFromTheLeft));
            Assert.That(report.MeshInstancesDrawn, Is.EqualTo(1));
        });
    }

    // A mod's frame path is held to the engine's own budget (.claude/rules/performance.md).
    [Test]
    public void Paint_FrameAfterFrame_AllocatesNothing()
    {
        var allocated = Allocation.Measure(WarmUpFrames, MeasuredFrames, _ => _tower.Paint(SunFromTheLeft, _pixels));

        Assert.That(allocated, Is.Zero, $"{allocated} bytes over {MeasuredFrames} painted frames");
    }

    // Plain walls: the colour alone, standing at the footprint and lit by the sun and nothing else.
    private static CellRecord[] PlainWalls(Rgba colour) =>
        [.. Enumerable.Repeat(new CellRecord(colour, 0f, 0f), WidgetTower.Walls)];

    // The two walls the camera sees in their own colours, each lighting itself in full so the picture holds
    // the records rather than a shade of them; the two walls behind them are hidden whatever they hold.
    private static CellRecord[] GlowingWalls(Rgba left, Rgba right)
    {
        var walls = new CellRecord[WidgetTower.Walls];
        Array.Fill(walls, new CellRecord(White, 0f, 1f));
        walls[WidgetTower.WallOnTheLeft] = new CellRecord(left, 0f, 1f);
        walls[WidgetTower.WallOnTheRight] = new CellRecord(right, 0f, 1f);
        return walls;
    }

    // Paints until a hand-over has been checked and packed, which is the moment the array the mod handed
    // over is the mod's own again (CellRecords.IsPreparing).
    private void PaintUntilTheWallsAreTheModsAgain()
    {
        var waited = Stopwatch.StartNew();
        while (_tower.IsPreparingTheRecolouring)
        {
            _tower.Paint(SunBehindTheCamera, _pixels);
            Assert.That(
                waited.Elapsed, Is.LessThan(LongestUploadWait), "the new records were never checked and packed");
        }
    }

    // Paints until the replacement has reached the GPU, leaving the last frame's picture in _pixels.
    private FrameReport CarryTheRecolouring()
    {
        var waited = Stopwatch.StartNew();
        while (_tower.IsRecolouring)
        {
            _tower.Paint(SunBehindTheCamera, _pixels);
            Assert.That(
                waited.Elapsed, Is.LessThan(LongestUploadWait), "the new records never reached the GPU");
        }

        // One more, because the frame that carried the last of the records was drawn before they arrived.
        return _tower.Paint(SunBehindTheCamera, _pixels);
    }

    // The picture itself, so an agent can look at what the mod drew (.claude/rules/visibility.md).
    private void SaveThePicture(string name)
    {
        using var file = File.Create(Path.Combine(AppContext.BaseDirectory, name + ".png"));
        new PngEncoder().WriteRgba(file, WidgetTower.Side, WidgetTower.Side, _pixels);
    }
}
