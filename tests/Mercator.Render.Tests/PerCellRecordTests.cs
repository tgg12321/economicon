// SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Text.Json;
using Mercator.Core;
using Mercator.Platform;
using Microsoft.Extensions.Logging;
using NUnit.Framework;
using SDL;

namespace Mercator.Render.Tests;

// One App at a time in a process, so this fixture never runs beside another.
[NonParallelizable]
public class PerCellRecordTests
{
    // A square target, so the camera's field of view spans the same world angle both ways.
    private const int Side = 64;

    private const float QuarterTurn = float.Pi / 2f;

    // A camera 4 world units back from the surfaces, which at a quarter-turn field of view sees 8 units of
    // the z = 0 plane across and down: one world unit is 8 pixels there.
    private const float Back = 4f;

    // Wide enough that the two half-surfaces together cover every pixel of the target.
    private const float Across = 10f;

    private App _app;
    private JsonLinesLog _log;

    [OneTimeSetUp]
    public void CreateTheAppAndTheLog()
    {
        try
        {
            _app = new App();
            _log = new JsonLinesLog(Stream.Null, world: 0, LogLevel.Information);
        }
        catch
        {
            DisposeTheLogAndTheApp();
            throw;
        }
    }

    [OneTimeTearDown]
    public void DisposeTheLogAndTheApp()
    {
        try
        {
            _log?.Dispose();
        }
        finally
        {
            _app?.Dispose();
        }
    }

    private static Rgba White => new(255, 255, 255, 255);

    private static Rgba Ambient => new(64, 64, 64, 255);

    private static Rgba ClearColour => new(32, 64, 128, 255);

    // The sun shines straight along the world's +z axis, which is the way the camera looks: a surface whose
    // normal points back at the camera faces it squarely.
    private static SceneLight SunBehindTheCamera => new(new Vector3(0, 0, -1), White, Ambient);

    private static PerspectiveCamera Camera =>
        new(new Vector3(0, 0, -Back), Vector3.Zero, Vector3.UnitY, QuarterTurn, 0.2f, 100f);

    private static CellRecord Plain(Rgba colour) => new(colour, 0f, 0f);

    // A mesh created with cells takes one cell number per vertex, as it takes one normal: a vertex with no
    // record to read would be shaded by whatever record 0 happened to hold.
    [Test]
    public void UpdateAsync_WithACellNumberCountThatIsNotThePositions_NamesTheCount()
    {
        using var renderer = NewRenderer();
        using var mesh = renderer.CreateMesh(4, 6, maxCells: 2);

        var fault = Assert.Throws<ArgumentOutOfRangeException>(() =>
            mesh.UpdateAsync(Corners, Facing(4), new Vector2[4], Triangles, new uint[] { 0, 1, 1 })
                .GetAwaiter().GetResult());

        Assert.That(fault!.Message, Does.Contain("cells").And.Contain("3"));
    }

    [Test]
    public void UpdateAsync_WithACellNumberPastTheEndOfTheRecords_NamesTheNumber()
    {
        using var renderer = NewRenderer();
        using var mesh = renderer.CreateMesh(4, 6, maxCells: 2);

        var fault = Assert.Throws<ArgumentOutOfRangeException>(() =>
            mesh.UpdateAsync(Corners, Facing(4), new Vector2[4], Triangles, new uint[] { 0, 1, 2, 0 })
                .GetAwaiter().GetResult());

        Assert.That(fault!.Message, Does.Contain("cells"));
    }

    [Test]
    public void UpdateAsync_WithCellNumbersOnAMeshMadeWithoutCells_RefusesThem()
    {
        using var renderer = NewRenderer();
        using var mesh = renderer.CreateMesh(4, 6);

        Assert.Throws<ArgumentOutOfRangeException>(() =>
            mesh.UpdateAsync(Corners, Facing(4), new Vector2[4], Triangles, new uint[] { 0, 0, 0, 0 })
                .GetAwaiter().GetResult());
    }

    [TestCase(float.NaN, 0f, "finite", TestName = "AHeightThatIsNotANumber")]
    [TestCase(float.PositiveInfinity, 0f, "finite", TestName = "AHeightWithoutEnd")]
    [TestCase(0f, 1.5f, "fraction", TestName = "AGlowOverOne")]
    [TestCase(0f, -0.1f, "fraction", TestName = "AGlowBelowNothing")]
    public void CreateCellRecords_WithSuchARecord_NamesTheCellAndThePartAtFault(
        float height, float glow, string detail)
    {
        using var renderer = NewRenderer();
        CellRecord[] records = [Plain(White), new(White, height, glow)];

        var fault = Assert.Throws<ArgumentOutOfRangeException>(() => renderer.CreateCellRecords(records));

        Assert.That(fault!.Message, Does.Contain("Cell 1").And.Contain(detail));
    }

    [Test]
    public void CreateCellRecords_WithNoCellsAtAll_RefusesTheSet() =>
        Assert.Throws<ArgumentOutOfRangeException>(() =>
        {
            using var renderer = NewRenderer();
            renderer.CreateCellRecords([]);
        });

    // The colour of the cell a vertex belongs to is the colour its surface takes: two halves of one mesh
    // numbered differently are two colours, with no second mesh and no second material.
    [Test]
    public void DrawMesh_FromARecordSet_TakesEachCellsOwnColourAsItsSurfaceColour()
    {
        using var renderer = NewRenderer();
        using var target = renderer.CreateOffscreenTarget(Side, Side);
        using var halves = TwoHalves(renderer, target);
        var red = new Rgba(255, 0, 0, 255);
        var green = new Rgba(0, 255, 0, 255);
        using var records = Carry(renderer, target, [Plain(red), Plain(green)]);

        var pixels = DrawTheHalves(renderer, target, halves, records, "cell-colours");

        Assert.Multiple(() =>
        {
            Assert.That(
                Pixels.CountOtherThan(pixels, Side, new PixelBlock(0, 0, Side / 2, Side), red),
                Is.Zero,
                "the half numbered as the first cell");
            Assert.That(
                Pixels.CountOtherThan(pixels, Side, new PixelBlock(Side / 2, 0, Side / 2, Side), green),
                Is.Zero,
                "the half numbered as the second cell");
        });
    }

    // A cell's height moves its vertices along their own normals, which here point back at the camera: the
    // raised surface stands nearer and so covers more of the picture, by exactly what the perspective says.
    // A height sent the other way, or left out, leaves it the size it was flat.
    [TestCase(0f, 16, TestName = "Flat")]
    [TestCase(1f, 21, TestName = "RaisedOneUnitTowardsTheCamera")]
    public void DrawMesh_FromARecordSetWithAHeight_StandsTheCellOutAlongItsNormal(float height, int expected)
    {
        using var renderer = NewRenderer();
        using var target = renderer.CreateOffscreenTarget(Side, Side);
        using var quad = Quad(renderer, target, new Vector3(0, 0, -1));
        using var records = Carry(renderer, target, [new CellRecord(White, height, 0f)]);

        renderer.BeginFrame(target, ClearColour, clears: 1);
        renderer.UseCamera(RenderPass.Scene, Camera);
        renderer.UseLight(RenderPass.Scene, SunBehindTheCamera);
        renderer.DrawMesh(quad, MeshMaterial.Lit(White, opacity: 1), Matrix4x4.Identity, White, cells: records);
        renderer.EndFrame();

        var pixels = new byte[Side * Side * OffscreenTarget.BytesPerPixel];
        target.ReadPixels(pixels);

        // The quad is 2 world units across. Flat it sits 4 units from the camera, which is 8 pixels a unit;
        // raised by 1 it sits 3 units away, where a unit is 64 / 6 pixels.
        Assert.That(SurfaceAcrossTheMiddleRow(pixels), Is.EqualTo(expected).Within(1));
    }

    // A cell's glow is how much of its own colour it shows where the sun does not reach: a surface facing
    // away takes the ambient alone without one, and its colour in full at a glow of 1.
    [TestCase(0f, 64, TestName = "NoGlow")]
    [TestCase(0.5f, 191, TestName = "HalfAGlow")]
    [TestCase(1f, 255, TestName = "AFullGlow")]
    public void DrawMesh_FromARecordSetWithAGlow_LightsTheCellWhereTheSunDoesNot(float glow, int expected)
    {
        using var renderer = NewRenderer();
        using var target = renderer.CreateOffscreenTarget(Side, Side);
        using var away = Quad(renderer, target, new Vector3(0, 0, 1));
        using var records = Carry(renderer, target, [new CellRecord(White, 0f, glow)]);

        renderer.BeginFrame(target, ClearColour, clears: 1);
        renderer.UseCamera(RenderPass.Scene, Camera);
        renderer.UseLight(RenderPass.Scene, SunBehindTheCamera);
        renderer.DrawMesh(
            away, MeshMaterial.Lit(White, opacity: 1), Matrix4x4.CreateScale(Across / 2f), White, cells: records);
        renderer.EndFrame();

        var pixels = new byte[Side * Side * OffscreenTarget.BytesPerPixel];
        target.ReadPixels(pixels);

        // The GPU computes the shading, so a channel may land either side of a half (progress.md, T4).
        Assert.That(
            Pixels.FurthestChannelFrom(
                pixels, Side, new PixelBlock(0, 0, Side, Side),
                new Rgba((byte)expected, (byte)expected, (byte)expected, 255)),
            Is.LessThanOrEqualTo(1));
    }

    // A lit mesh carrying cell numbers and drawn from no records would read the engine's one identity record
    // for every cell, which is a flat surface where the caller asked for a shaped one.
    [Test]
    public void DrawMesh_WithCellNumbersAndNoRecordSet_NamesTheFault()
    {
        using var renderer = NewRenderer();
        using var target = renderer.CreateOffscreenTarget(Side, Side);
        using var halves = TwoHalves(renderer, target);

        renderer.BeginFrame(target, ClearColour, clears: 1);
        renderer.UseCamera(RenderPass.Scene, Camera);
        renderer.UseLight(RenderPass.Scene, SunBehindTheCamera);

        var fault = Assert.Throws<InvalidOperationException>(
            () => renderer.DrawMesh(halves, MeshMaterial.Lit(White, opacity: 1), Covering, White));
        renderer.EndFrame();

        Assert.That(fault!.Message, Does.Contain("cell numbers up to 1").And.Contain("no record set"));
    }

    [Test]
    public void DrawMesh_FromFewerRecordsThanTheMeshsHighestCellNumber_NamesBothCounts()
    {
        using var renderer = NewRenderer();
        using var target = renderer.CreateOffscreenTarget(Side, Side);
        using var halves = TwoHalves(renderer, target);
        using var records = Carry(renderer, target, [Plain(White)]);

        renderer.BeginFrame(target, ClearColour, clears: 1);
        renderer.UseCamera(RenderPass.Scene, Camera);
        renderer.UseLight(RenderPass.Scene, SunBehindTheCamera);

        var fault = Assert.Throws<ArgumentException>(
            () => renderer.DrawMesh(
                halves, MeshMaterial.Lit(White, opacity: 1), Covering, White, cells: records));
        renderer.EndFrame();

        Assert.That(fault!.Message, Does.Contain("up to 1").And.Contain("only 1 cells"));
    }

    // Per-cell records are the lit material's alone (questions.md, A2): an unlit shader has no lookup to read
    // them with, so a mesh handed both would be drawn with the records silently ignored.
    [Test]
    public void DrawMesh_FromARecordSetWithAnUnlitMaterial_NamesTheFault()
    {
        using var renderer = NewRenderer();
        using var target = renderer.CreateOffscreenTarget(Side, Side);
        using var halves = TwoHalves(renderer, target);
        using var records = Carry(renderer, target, [Plain(White), Plain(White)]);

        renderer.BeginFrame(target, ClearColour, clears: 1);
        renderer.UseCamera(RenderPass.Scene, Camera);

        var fault = Assert.Throws<ArgumentException>(
            () => renderer.DrawMesh(halves, new MeshMaterial(White), Covering, White, cells: records));
        renderer.EndFrame();

        Assert.That(fault!.Message, Does.Contain("lit material"));
    }

    // What the scene's per-cell records cost and hold has to be readable without a window
    // (.claude/rules/visibility.md): the frame's own report carries both, and keeps the record bytes apart
    // from the mesh shape's, because the goal is a shape that stays still while the records change.
    [Test]
    public void FrameReport_OfASceneDrawnFromRecordSets_CarriesTheirCellsAndTheBytesTheFrameCarried()
    {
        using var renderer = NewRenderer();
        using var target = renderer.CreateOffscreenTarget(Side, Side);
        using var halves = TwoHalves(renderer, target);
        var carried = 0;
        using var records = Carry(renderer, target, [Plain(White), Plain(White)], bytes => carried += bytes);

        renderer.BeginFrame(target, ClearColour, clears: 1);
        renderer.UseCamera(RenderPass.Scene, Camera);
        renderer.UseLight(RenderPass.Scene, SunBehindTheCamera);
        var lit = MeshMaterial.Lit(White, opacity: 1);
        renderer.DrawMesh(halves, lit, Covering, White, cells: records);
        renderer.DrawMesh(halves, lit, Covering, White, sortKey: 1, cells: records);
        var report = renderer.EndFrame();

        using var json = JsonDocument.Parse(report.ToJson());

        Assert.Multiple(() =>
        {
            // Two draws from one set of two cells: the set's cells are counted once, not twice.
            Assert.That(report.CellsInRecordSets, Is.EqualTo(2));
            Assert.That(json.RootElement.GetProperty("cellsInRecordSets").GetInt32(), Is.EqualTo(2));
            Assert.That(
                json.RootElement.GetProperty("passes")[1].GetProperty("cellsInRecordSets").GetInt32(),
                Is.EqualTo(2));

            // Two records of twelve bytes each, and not one byte of them counted as the mesh's own shape.
            Assert.That(carried, Is.EqualTo(24));
            Assert.That(report.CellRecordBytesUploaded, Is.Zero, "the frame after they had all arrived");
            Assert.That(
                json.RootElement.GetProperty("cellRecordBytesUploaded").GetInt32(),
                Is.Zero);
        });
    }

    // A record set reaches the graphics card over the frames after it is made, and until it has, the buffer
    // behind it holds nothing this set wrote: shading a surface from it would read undefined colours and
    // undefined heights, and an undefined height flings the surface across the scene. The mesh waits instead,
    // which is what a mod relies on when it makes a set and draws from it in the same breath (goal.md, Done
    // when: never shows half of an update).
    [Test]
    public void DrawMesh_FromARecordSetThatHasNotArrived_SkipsTheMesh()
    {
        using var renderer = NewRenderer();
        using var target = renderer.CreateOffscreenTarget(Side, Side);
        using var halves = TwoHalves(renderer, target);

        renderer.BeginFrame(target, ClearColour, clears: 1);
        renderer.UseCamera(RenderPass.Scene, Camera);
        renderer.UseLight(RenderPass.Scene, SunBehindTheCamera);
        using var waiting = renderer.CreateCellRecords([Plain(White), Plain(White)]);
        renderer.DrawMesh(halves, MeshMaterial.Lit(White, opacity: 1), Covering, White, cells: waiting);
        var report = renderer.EndFrame();

        using var json = JsonDocument.Parse(report.ToJson());

        Assert.Multiple(() =>
        {
            Assert.That(waiting.IsReady, Is.False, "the set had not been carried when the mesh was drawn");
            Assert.That(report.MeshInstancesDrawn, Is.Zero);
            Assert.That(report.MeshInstancesSkipped, Is.EqualTo(1));

            // The frame says so itself, so an agent can see the wait (.claude/rules/visibility.md).
            Assert.That(
                json.RootElement.GetProperty("passes")[1].GetProperty("meshInstancesSkipped").GetInt32(),
                Is.EqualTo(1));
        });

        CarryUntilItIsReady(renderer, target, waiting);
    }

    // Both sides of a blend are read by every shaded cell, so a surface standing between an arrived set and
    // one still on its way waits on the second exactly as it waits on the first.
    [Test]
    public void DrawMesh_BlendedTowardsARecordSetThatHasNotArrived_SkipsTheMesh()
    {
        using var renderer = NewRenderer();
        using var target = renderer.CreateOffscreenTarget(Side, Side);
        using var halves = TwoHalves(renderer, target);
        using var arrived = Carry(renderer, target, [Plain(White), Plain(White)]);

        renderer.BeginFrame(target, ClearColour, clears: 1);
        renderer.UseCamera(RenderPass.Scene, Camera);
        renderer.UseLight(RenderPass.Scene, SunBehindTheCamera);
        using var waiting = renderer.CreateCellRecords([Plain(White), Plain(White)]);
        renderer.DrawMesh(
            halves,
            MeshMaterial.Lit(White, opacity: 1),
            Covering,
            White,
            cells: arrived,
            blendedWith: waiting,
            blend: 0.5f);
        var report = renderer.EndFrame();

        Assert.Multiple(() =>
        {
            Assert.That(arrived.IsReady, Is.True, "the side the blend starts from had arrived");
            Assert.That(waiting.IsReady, Is.False, "the side it blends towards had not");
            Assert.That(report.MeshInstancesDrawn, Is.Zero);
            Assert.That(report.MeshInstancesSkipped, Is.EqualTo(1));
        });

        CarryUntilItIsReady(renderer, target, waiting);
    }

    // The engine binds its own identity record for a lit mesh that carries no cell numbers, so the material's
    // colour reaches the picture untouched by any record (LitMeshTests covers the shading itself).
    [Test]
    public void DrawMesh_WithALitMaterialAndNoCellNumbers_DrawsTheMaterialsOwnColour()
    {
        using var renderer = NewRenderer();
        using var target = renderer.CreateOffscreenTarget(Side, Side);
        using var quad = Quad(renderer, target, new Vector3(0, 0, -1));
        var paint = new Rgba(128, 64, 32, 255);

        renderer.BeginFrame(target, ClearColour, clears: 1);
        renderer.UseCamera(RenderPass.Scene, Camera);
        renderer.UseLight(RenderPass.Scene, SunBehindTheCamera);
        renderer.DrawMesh(quad, MeshMaterial.Lit(paint, opacity: 1), Covering, White);
        renderer.EndFrame();

        var pixels = new byte[Side * Side * OffscreenTarget.BytesPerPixel];
        target.ReadPixels(pixels);

        Assert.That(Pixels.CountOtherThan(pixels, paint.Red, paint.Green, paint.Blue, paint.Alpha), Is.Zero);
    }

    // The engine's identity cell is sent once, in the first frame that draws anything; a frame the GPU never
    // ran sent it nowhere, so the next frame has to send it again or every lit surface without records of its
    // own reads whatever that buffer holds.
    [Test]
    public unsafe void DrawMesh_WithALitMaterialAfterAFrameTheGpuNeverRan_StillDrawsTheMaterialsOwnColour()
    {
        using var renderer = NewRenderer();
        using var target = renderer.CreateOffscreenTarget(Side, Side);
        var paint = new Rgba(128, 64, 32, 255);

        // The renderer's very first frame, which is the one that would have carried the identity cell.
        renderer.BeginFrame(target, ClearColour, clears: 1);
        Assert.That(
            () => renderer.EndFrame(commands =>
            {
                SDL3.SDL_CancelGPUCommandBuffer(commands);
                return null;
            }),
            Throws.InstanceOf<PlatformException>());

        using var quad = Quad(renderer, target, new Vector3(0, 0, -1));
        renderer.BeginFrame(target, ClearColour, clears: 1);
        renderer.UseCamera(RenderPass.Scene, Camera);
        renderer.UseLight(RenderPass.Scene, SunBehindTheCamera);
        renderer.DrawMesh(quad, MeshMaterial.Lit(paint, opacity: 1), Covering, White);
        renderer.EndFrame();

        var pixels = new byte[Side * Side * OffscreenTarget.BytesPerPixel];
        target.ReadPixels(pixels);

        Assert.That(Pixels.CountOtherThan(pixels, paint.Red, paint.Green, paint.Blue, paint.Alpha), Is.Zero);
    }

    // Drawing from records is frame work, and a frame that allocates is a hitch waiting to happen
    // (.claude/rules/performance.md).
    [Test]
    public void DrawMesh_FromARecordSetFrameAfterFrame_AllocatesNothing()
    {
        using var renderer = NewRenderer();
        using var target = renderer.CreateOffscreenTarget(Side, Side);
        using var halves = TwoHalves(renderer, target);
        using var records = Carry(renderer, target, [Plain(White), Plain(White)]);
        DrawALitFrame(renderer, target, halves, records);

        var before = GC.GetAllocatedBytesForCurrentThread();
        for (var frame = 0; frame < 16; frame++)
        {
            DrawALitFrame(renderer, target, halves, records);
        }

        Assert.That(GC.GetAllocatedBytesForCurrentThread() - before, Is.Zero);
    }

    // Replacing a whole set changes what the surface looks like while the mesh itself is never sent again:
    // that is the goal's whole approach (goal.md, Approach), and the frame's own report is what shows it.
    [Test]
    public void Replace_WithOtherRecords_RedrawsTheSurfaceAndCarriesNoMeshBytes()
    {
        using var renderer = NewRenderer();
        using var target = renderer.CreateOffscreenTarget(Side, Side);
        using var halves = TwoHalves(renderer, target);
        var blue = new Rgba(0, 0, 255, 255);
        var yellow = new Rgba(255, 255, 0, 255);
        using var records = Carry(
            renderer, target, [Plain(new Rgba(255, 0, 0, 255)), Plain(new Rgba(0, 255, 0, 255))]);

        records.Replace([Plain(blue), Plain(yellow)]);
        var carried = CarryTheReplacement(renderer, target, halves, records);
        var pixels = DrawTheHalves(renderer, target, halves, records, "replaced-cell-colours");

        Assert.Multiple(() =>
        {
            Assert.That(
                Pixels.CountOtherThan(pixels, Side, new PixelBlock(0, 0, Side / 2, Side), blue),
                Is.Zero,
                "the half numbered as the first cell");
            Assert.That(
                Pixels.CountOtherThan(pixels, Side, new PixelBlock(Side / 2, 0, Side / 2, Side), yellow),
                Is.Zero,
                "the half numbered as the second cell");

            // Two records of twelve bytes, and not one byte of the mesh's own shape sent a second time.
            Assert.That(carried.RecordBytes, Is.EqualTo(24));
            Assert.That(carried.MeshBytes, Is.Zero, "the mesh was sent again");
        });
    }

    // A replacement larger than one frame's share of the shared upload allowance is carried over as many
    // frames as it takes, exactly as a texture or a mesh is: no frame pays for all of it.
    [Test]
    public void Replace_WithMoreRecordsThanOneFrameCarries_SpreadsThemOverFramesInsideTheAllowance()
    {
        using var renderer = NewRenderer();
        using var target = renderer.CreateOffscreenTarget(Side, Side);
        using var halves = TwoHalves(renderer, target);
        using var records = Carry(renderer, target, SameColour(new Rgba(255, 0, 0, 255), CellsPastOneFrame));

        records.Replace(SameColour(new Rgba(0, 0, 255, 255), CellsPastOneFrame));
        var carried = CarryTheReplacement(renderer, target, halves, records);

        Assert.Multiple(() =>
        {
            Assert.That(carried.RecordBytes, Is.EqualTo(CellsPastOneFrame * BytesPerRecord));
            Assert.That(carried.Frames, Is.GreaterThan(1), "the replacement fitted in one frame after all");
            Assert.That(carried.Most, Is.LessThanOrEqualTo(UploadBytesPerFrame));
        });
    }

    // While a replacement is on its way the set still draws the records it holds: a frame that read a
    // half-written buffer would show cells of two different worlds at once.
    [Test]
    public void Replace_WhileItIsStillBeingCarried_DrawsOnlyTheRecordsTheSetAlreadyHeld()
    {
        using var renderer = NewRenderer();
        using var target = renderer.CreateOffscreenTarget(Side, Side);
        using var halves = TwoHalves(renderer, target);
        var red = new Rgba(255, 0, 0, 255);
        var blue = new Rgba(0, 0, 255, 255);
        using var records = Carry(renderer, target, SameColour(red, CellsPastOneFrame));
        var mixed = 0;

        records.Replace(SameColour(blue, CellsPastOneFrame));
        var carried = CarryTheReplacement(
            renderer, target, halves, records,
            pixels => mixed += Pixels.CountOtherThan(pixels, red.Red, red.Green, red.Blue, red.Alpha));
        var after = DrawTheHalves(renderer, target, halves, records, "replacement-arrived");

        Assert.Multiple(() =>
        {
            Assert.That(carried.Frames, Is.GreaterThan(1), "the replacement fitted in one frame after all");
            Assert.That(mixed, Is.Zero, "a frame drew some of the replacement before all of it had arrived");
            Assert.That(
                Pixels.CountOtherThan(after, blue.Red, blue.Green, blue.Blue, blue.Alpha),
                Is.Zero,
                "the frame after the replacement arrived");
        });
    }

    // Two replacements at once would have the second writing over the first's half-filled buffer, so the
    // caller is told to run frames rather than left with a set holding a mixture of the two.
    [Test]
    public void Replace_WhileAReplacementIsStillBeingCarried_NamesTheFault()
    {
        using var renderer = NewRenderer();
        using var target = renderer.CreateOffscreenTarget(Side, Side);
        using var records = Carry(renderer, target, [Plain(White)]);
        records.Replace([Plain(White)]);

        var fault = Assert.Throws<InvalidOperationException>(() => records.Replace([Plain(White)]));
        CarryTheReplacement(renderer, target, records);

        Assert.That(fault!.Message, Does.Contain("reached the GPU"));
    }

    // The set's cells are the mesh's cell numbers: a replacement holding fewer would leave the cells past it
    // reading whatever the buffer held before, and one holding more would lose its tail.
    [Test]
    public void Replace_WithADifferentNumberOfCells_NamesBothCounts()
    {
        using var renderer = NewRenderer();
        using var target = renderer.CreateOffscreenTarget(Side, Side);
        using var records = Carry(renderer, target, [Plain(White), Plain(White)]);

        var fault = Assert.Throws<ArgumentOutOfRangeException>(() => records.Replace([Plain(White)]));

        Assert.That(fault!.Message, Does.Contain("2 cells").And.Contain("1"));
    }

    [TestCase(float.NaN, 0f, "finite", TestName = "AHeightThatIsNotANumber")]
    [TestCase(0f, 1.5f, "fraction", TestName = "AGlowOverOne")]
    public void Replace_WithSuchARecord_NamesTheCellAndThePartAtFault(float height, float glow, string detail)
    {
        using var renderer = NewRenderer();
        using var target = renderer.CreateOffscreenTarget(Side, Side);
        using var records = Carry(renderer, target, [Plain(White), Plain(White)]);

        var fault = Assert.Throws<ArgumentOutOfRangeException>(
            () => records.Replace([Plain(White), new CellRecord(White, height, glow)]));

        Assert.That(fault!.Message, Does.Contain("Cell 1").And.Contain(detail));
    }

    // Replacing is frame work in the goal's own scene - a world recorded in steps replaces its records again
    // and again - and a frame that allocates is a hitch waiting to happen (.claude/rules/performance.md).
    [Test]
    public void Replace_FrameAfterFrame_AllocatesNothing()
    {
        using var renderer = NewRenderer();
        using var target = renderer.CreateOffscreenTarget(Side, Side);
        using var halves = TwoHalves(renderer, target);
        CellRecord[] blue = [Plain(new Rgba(0, 0, 255, 255)), Plain(new Rgba(0, 0, 255, 255))];
        CellRecord[] red = [Plain(new Rgba(255, 0, 0, 255)), Plain(new Rgba(255, 0, 0, 255))];
        using var records = Carry(renderer, target, red);
        DrawALitFrame(renderer, target, halves, records);
        renderer.WaitForSubmittedFrames();

        var before = GC.GetAllocatedBytesForCurrentThread();
        var replacements = 0;
        var most = FramesReplacingRecords * 10;
        for (var frame = 0;
            frame < FramesReplacingRecords || (replacements < FramesReplacingRecords / 4 && frame < most);
            frame++)
        {
            if (!records.IsReplacing)
            {
                records.Replace(frame % 2 == 0 ? blue : red);
                replacements++;
            }

            DrawALitFrame(renderer, target, halves, records);
            renderer.WaitForSubmittedFrames();
        }

        var allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        CarryTheReplacement(renderer, target, halves, records);

        Assert.Multiple(() =>
        {
            Assert.That(allocated, Is.Zero);
            Assert.That(
                replacements,
                Is.GreaterThanOrEqualTo(FramesReplacingRecords / 4),
                "too few of the frames carried a replacement to have measured the path");
        });
    }

    // The whole point of the hand-over: a replacement whose checking and packing never touch the thread that
    // draws still reaches the picture, cell for cell (goal.md, Done when).
    [Test]
    public void ReplaceOffTheFrame_WithOtherRecords_RedrawsTheSurfaceAndCarriesNoMeshBytes()
    {
        using var renderer = NewRenderer();
        using var target = renderer.CreateOffscreenTarget(Side, Side);
        using var halves = TwoHalves(renderer, target);
        var blue = new Rgba(0, 0, 255, 255);
        var yellow = new Rgba(255, 255, 0, 255);
        using var records = Carry(
            renderer, target, [Plain(new Rgba(255, 0, 0, 255)), Plain(new Rgba(0, 255, 0, 255))]);

        records.ReplaceOffTheFrame(new CellRecord[] { Plain(blue), Plain(yellow) });
        var carried = CarryTheReplacement(renderer, target, halves, records);
        var pixels = DrawTheHalves(renderer, target, halves, records, "handed-over-cell-colours");

        Assert.Multiple(() =>
        {
            Assert.That(
                Pixels.CountOtherThan(pixels, Side, new PixelBlock(0, 0, Side / 2, Side), blue),
                Is.Zero,
                "the half numbered as the first cell");
            Assert.That(
                Pixels.CountOtherThan(pixels, Side, new PixelBlock(Side / 2, 0, Side / 2, Side), yellow),
                Is.Zero,
                "the half numbered as the second cell");

            // Two records of twelve bytes, and not one byte of the mesh's own shape sent a second time.
            Assert.That(carried.RecordBytes, Is.EqualTo(24));
            Assert.That(carried.MeshBytes, Is.Zero, "the mesh was sent again");
        });
    }

    // What the API promises about the caller's own memory: once the set has stopped preparing, every record
    // handed over has been read into the engine's own copy, so the caller may fill its array for the next
    // world while this one is still being carried. A set that read the caller's array during the carry
    // instead would draw the next world's colours here.
    [Test]
    public void ReplaceOffTheFrame_OncePreparingHasFinished_DrawsWhatWasHandedOverThoughTheCallerRefilledItsArray()
    {
        using var renderer = NewRenderer();
        using var target = renderer.CreateOffscreenTarget(Side, Side);
        using var halves = TwoHalves(renderer, target);
        var blue = new Rgba(0, 0, 255, 255);
        var red = new Rgba(255, 0, 0, 255);
        using var records = Carry(renderer, target, SameColour(new Rgba(0, 255, 0, 255), CellsPastOneFrame));
        var handedOver = SameColour(blue, CellsPastOneFrame);

        records.ReplaceOffTheFrame(handedOver);
        Assert.That(
            SpinWait.SpinUntil(() => !records.IsPreparing, LongestWaitForAChunk),
            Is.True,
            "the hand-over never finished preparing");
        Array.Fill(handedOver, Plain(red));
        CarryTheReplacement(renderer, target, halves, records);
        var pixels = DrawTheHalves(renderer, target, halves, records, "handed-over-and-refilled");

        Assert.That(
            Pixels.CountOtherThan(pixels, blue.Red, blue.Green, blue.Blue, blue.Alpha),
            Is.Zero,
            "the set read the caller's array after it had stopped preparing");
    }

    // The frame that hands a replacement over must allocate nothing: a garbage collection is a hitch, and
    // this path exists to take hitches out of the frame (.claude/rules/performance.md). The thread that draws,
    // the pool thread that packs and the upload thread are each held to zero over every frame. The whole
    // process is read too, so a work item or a wrapper allocated per replacement anywhere else is caught.
    //
    // That last count holds what the runtime does on threads of its own: on the hosted Linux machines it
    // allocates 168 bytes now and then, in frames that hand nothing over as well, which is what its pool pays
    // to start a thread. A count only ever rises, and every window hands several replacements over, so an
    // allocation per replacement is in every window while the runtime's own misses some: one window at zero
    // is proof.
    [Test]
    public void ReplaceOffTheFrame_FrameAfterFrame_AllocatesNothing()
    {
        using var renderer = NewRenderer();
        using var target = renderer.CreateOffscreenTarget(Side, Side);
        using var halves = TwoHalves(renderer, target);
        CellRecord[] blue = [Plain(new Rgba(0, 0, 255, 255)), Plain(new Rgba(0, 0, 255, 255))];
        CellRecord[] red = [Plain(new Rgba(255, 0, 0, 255)), Plain(new Rgba(255, 0, 0, 255))];
        using var records = Carry(renderer, target, red);
        DrawALitFrame(renderer, target, halves, records);
        renderer.WaitForSubmittedFrames();

        var uploading = renderer.BytesTheUploadThreadAllocated;
        var packing = renderer.BytesPackingRecordsAllocated;
        var drawing = 0L;
        var quietest = long.MaxValue;
        var fewestHandedOver = int.MaxValue;
        for (var window = 0; window < MostWindowsToFindAQuietOne && quietest > 0; window++)
        {
            var everywhereBefore = GC.GetTotalAllocatedBytes(precise: true);
            var drawingBefore = GC.GetAllocatedBytesForCurrentThread();
            var handedOver = 0;
            for (var frame = 0;
                frame < FramesReplacingRecords
                    || (handedOver < LeastHandedOverInAWindow && frame < MostFramesInAWindow);
                frame++)
            {
                if (!records.IsReplacing)
                {
                    records.ReplaceOffTheFrame(frame % 2 == 0 ? blue : red);
                    handedOver++;
                }

                DrawALitFrame(renderer, target, halves, records);
                renderer.WaitForSubmittedFrames();
            }

            drawing += GC.GetAllocatedBytesForCurrentThread() - drawingBefore;
            quietest = Math.Min(quietest, GC.GetTotalAllocatedBytes(precise: true) - everywhereBefore);
            fewestHandedOver = Math.Min(fewestHandedOver, handedOver);
        }

        CarryTheReplacement(renderer, target, halves, records);
        packing = renderer.BytesPackingRecordsAllocated - packing;
        uploading = renderer.BytesTheUploadThreadAllocated - uploading;

        Assert.Multiple(() =>
        {
            Assert.That(drawing, Is.Zero, "the thread that draws");
            Assert.That(packing, Is.Zero, "the thread that packs");
            Assert.That(uploading, Is.Zero, "the upload thread");
            Assert.That(quietest, Is.Zero, "every thread of the process, in the quietest window");
            Assert.That(
                fewestHandedOver,
                Is.GreaterThanOrEqualTo(LeastHandedOverInAWindow),
                "too few of the frames handed a replacement over to have measured the path");
        });
    }

    // A second hand-over while the first is still being checked and packed would have two threads writing the
    // one packed copy, so the caller is told to run frames instead.
    [Test]
    public void ReplaceOffTheFrame_WhileAReplacementIsStillBeingPrepared_NamesTheFault()
    {
        using var renderer = NewRenderer();
        using var target = renderer.CreateOffscreenTarget(Side, Side);
        using var records = Carry(renderer, target, [Plain(White)]);
        using var held = new ManualResetEventSlim();
        using var release = new ManualResetEventSlim();
        renderer.BeforeRecordPacking = () =>
        {
            held.Set();
            release.Wait(TimeSpan.FromSeconds(60));
        };

        records.ReplaceOffTheFrame(new CellRecord[] { Plain(White) });
        InvalidOperationException? fault;
        bool preparing;
        try
        {
            Assert.That(held.Wait(TimeSpan.FromSeconds(60)), Is.True, "the packing never started");
            preparing = records.IsPreparing && records.IsReplacing;
            fault = Assert.Throws<InvalidOperationException>(
                () => records.ReplaceOffTheFrame(new CellRecord[] { Plain(White) }));
        }
        finally
        {
            release.Set();
        }

        CarryTheReplacement(renderer, target, records);

        Assert.Multiple(() =>
        {
            Assert.That(preparing, Is.True, "the set did not say it was preparing a replacement");
            Assert.That(fault!.Message, Does.Contain("reached the GPU"));
            Assert.That(records.IsPreparing, Is.False, "the set never stopped preparing");
        });
    }

    // The two ways of replacing share the one packed copy and the one journey, so each refuses while the
    // other is still under way.
    [Test]
    public void Replace_WhileAHandOverIsStillBeingPrepared_NamesTheFault()
    {
        using var renderer = NewRenderer();
        using var target = renderer.CreateOffscreenTarget(Side, Side);
        using var records = Carry(renderer, target, [Plain(White)]);
        using var held = new ManualResetEventSlim();
        using var release = new ManualResetEventSlim();
        renderer.BeforeRecordPacking = () =>
        {
            held.Set();
            release.Wait(TimeSpan.FromSeconds(60));
        };

        records.ReplaceOffTheFrame(new CellRecord[] { Plain(White) });
        InvalidOperationException? fault;
        bool preparing;
        try
        {
            Assert.That(held.Wait(TimeSpan.FromSeconds(60)), Is.True, "the packing never started");
            fault = Assert.Throws<InvalidOperationException>(() => records.Replace([Plain(White)]));
            preparing = records.IsPreparing;
        }
        finally
        {
            release.Set();
        }

        CarryTheReplacement(renderer, target, records);

        Assert.Multiple(() =>
        {
            Assert.That(preparing, Is.True, "the hand-over was no longer being prepared when it was refused");
            Assert.That(fault!.Message, Does.Contain("reached the GPU"));
        });
    }

    [Test]
    public void ReplaceOffTheFrame_WhileAReplacementIsStillBeingCarried_NamesTheFault()
    {
        using var renderer = NewRenderer();
        using var target = renderer.CreateOffscreenTarget(Side, Side);
        using var records = Carry(renderer, target, [Plain(White)]);
        records.Replace([Plain(White)]);

        var fault = Assert.Throws<InvalidOperationException>(
            () => records.ReplaceOffTheFrame(new CellRecord[] { Plain(White) }));
        CarryTheReplacement(renderer, target, records);

        Assert.That(fault!.Message, Does.Contain("reached the GPU"));
    }

    // The count is the one thing checked on the caller's own thread: a hand-over of the wrong size is the
    // caller's mistake about this set rather than about a record, so nothing of it is queued at all.
    [Test]
    public void ReplaceOffTheFrame_WithADifferentNumberOfCells_NamesBothCounts()
    {
        using var renderer = NewRenderer();
        using var target = renderer.CreateOffscreenTarget(Side, Side);
        using var records = Carry(renderer, target, [Plain(White), Plain(White)]);

        var fault = Assert.Throws<ArgumentOutOfRangeException>(
            () => records.ReplaceOffTheFrame(new CellRecord[] { Plain(White) }));

        Assert.Multiple(() =>
        {
            Assert.That(fault!.Message, Does.Contain("2 cells").And.Contain("1"));
            Assert.That(records.IsReplacing, Is.False, "the set took the hand-over anyway");
        });
    }

    // A record no lit mesh can be drawn from is found off the frame's thread, where there is no call left to
    // throw out of: the reason waits on the set, named by cell, and the set goes on drawing the records it
    // holds rather than half a world (goal.md, Done when).
    [TestCase(float.NaN, 0f, "finite", TestName = "AHeightThatIsNotANumber")]
    [TestCase(float.PositiveInfinity, 0f, "finite", TestName = "AHeightWithoutEnd")]
    [TestCase(0f, 1.5f, "fraction", TestName = "AGlowOverOne")]
    [TestCase(0f, -0.5f, "fraction", TestName = "AGlowBelowZero")]
    public void ReplaceOffTheFrame_WithSuchARecord_NamesTheCellAndGoesOnDrawingWhatItHolds(
        float height, float glow, string detail)
    {
        using var renderer = NewRenderer();
        using var target = renderer.CreateOffscreenTarget(Side, Side);
        using var halves = TwoHalves(renderer, target);
        var green = new Rgba(0, 255, 0, 255);
        using var records = Carry(renderer, target, [Plain(green), Plain(green)]);

        records.ReplaceOffTheFrame(new CellRecord[] { Plain(White), new(White, height, glow) });
        Assert.That(
            SpinWait.SpinUntil(() => records.Refusal is not null, LongestWaitForAChunk),
            Is.True,
            "the refusal never reached the set");
        var carrying = records.IsReplacing;
        var bytes = RecordBytesOverFrames(renderer, target, halves, records, FramesAfterARefusal);
        var pixels = DrawTheHalves(renderer, target, halves, records, $"refused-{detail}");

        Assert.Multiple(() =>
        {
            Assert.That(records.Refusal, Does.Contain("Cell 1").And.Contain(detail));
            Assert.That(carrying, Is.False, "the set took a refused replacement on its way to the GPU");
            Assert.That(
                Pixels.CountOtherThan(pixels, green.Red, green.Green, green.Blue, green.Alpha),
                Is.Zero,
                "the frame drew some of the refused replacement");
            Assert.That(bytes, Is.Zero, "bytes of the refused hand-over the frames after it carried");
        });
    }

    // A refused hand-over leaves the picture as it was, so a frame report is all an agent watching a run has
    // to see it by (.claude/rules/visibility.md): the report says how many this renderer's sets have refused,
    // and the set names the cell.
    [Test]
    public void FrameReport_OfAFrameAfterARefusedHandOver_SaysOneWasRefused()
    {
        using var renderer = NewRenderer();
        using var target = renderer.CreateOffscreenTarget(Side, Side);
        using var halves = TwoHalves(renderer, target);
        using var records = Carry(renderer, target, [Plain(White), Plain(White)]);
        var before = DrawALitFrame(renderer, target, halves, records).CellRecordHandOversRefused;

        records.ReplaceOffTheFrame(new CellRecord[] { Plain(White), new(White, float.NaN, 0f) });
        Assert.That(
            SpinWait.SpinUntil(() => records.Refusal is not null, LongestWaitForAChunk),
            Is.True,
            "the refusal never reached the set");
        var report = DrawALitFrame(renderer, target, halves, records);
        using var json = JsonDocument.Parse(report.ToJson());

        Assert.Multiple(() =>
        {
            Assert.That(before, Is.Zero, "a frame before any hand-over was refused");
            Assert.That(report.CellRecordHandOversRefused, Is.EqualTo(1));
            Assert.That(
                json.RootElement.GetProperty("cellRecordHandOversRefused").GetInt32(),
                Is.EqualTo(1),
                "the report's own JSON, which is all an agent reads");
            Assert.That(records.Refusal, Does.Contain("Cell 1"));
        });
    }

    // A refused hand-over leaves the set as it was, ready to take another: the reason stands only until the
    // set takes a replacement, so a caller that fixed its records is not left reading a stale refusal.
    [Test]
    public void ReplaceOffTheFrame_AfterARefusedHandOver_TakesAnotherAndClearsTheRefusal()
    {
        using var renderer = NewRenderer();
        using var target = renderer.CreateOffscreenTarget(Side, Side);
        using var halves = TwoHalves(renderer, target);
        var blue = new Rgba(0, 0, 255, 255);
        using var records = Carry(renderer, target, [Plain(White), Plain(White)]);
        records.ReplaceOffTheFrame(new CellRecord[] { Plain(White), new(White, float.NaN, 0f) });
        Assert.That(
            SpinWait.SpinUntil(() => records.Refusal is not null, LongestWaitForAChunk),
            Is.True,
            "the refusal never reached the set");

        records.ReplaceOffTheFrame(new CellRecord[] { Plain(blue), Plain(blue) });
        CarryTheReplacement(renderer, target, halves, records);
        var pixels = DrawTheHalves(renderer, target, halves, records, "handed-over-after-a-refusal");

        Assert.Multiple(() =>
        {
            Assert.That(records.Refusal, Is.Null);
            Assert.That(
                Pixels.CountOtherThan(pixels, blue.Red, blue.Green, blue.Blue, blue.Alpha),
                Is.Zero,
                "the replacement after the refused one");
        });
    }

    // The reason is written on a thread of the pool a moment before that thread is done with the hand-over. A set
    // that showed it in between would refuse the replacement its caller answers the refusal with, so many
    // refusals are read here the instant they appear.
    [Test]
    public void Refusal_TheMomentItCanBeRead_LeavesTheSetReadyForAnotherReplacement()
    {
        using var renderer = NewRenderer();
        using var target = renderer.CreateOffscreenTarget(Side, Side);
        using var halves = TwoHalves(renderer, target);
        using var records = Carry(renderer, target, [Plain(White), Plain(White)]);
        var refused = new CellRecord[] { Plain(White), new(White, float.NaN, 0f) };
        var stillReplacing = 0;

        for (var time = 0; time < RefusalsReadAtOnce; time++)
        {
            records.ReplaceOffTheFrame(refused);
            var clock = Stopwatch.StartNew();
            while (records.Refusal is null)
            {
                Assert.That(clock.Elapsed, Is.LessThan(LongestWaitForAChunk), "the refusal never reached the set");
            }

            stillReplacing += records.IsReplacing ? 1 : 0;
            SpinWait.SpinUntil(() => !records.IsReplacing, LongestWaitForAChunk);
        }

        Assert.That(stillReplacing, Is.Zero, "refusals read while the set would still refuse a replacement");
    }

    // While a hand-over is being prepared and carried, the set still draws the records it holds: a frame that
    // read the buffer the replacement is being copied into would show cells of two different worlds at once.
    [Test]
    public void ReplaceOffTheFrame_WhileItIsStillBeingCarried_DrawsOnlyTheRecordsTheSetAlreadyHeld()
    {
        using var renderer = NewRenderer();
        using var target = renderer.CreateOffscreenTarget(Side, Side);
        using var halves = TwoHalves(renderer, target);
        var red = new Rgba(255, 0, 0, 255);
        var blue = new Rgba(0, 0, 255, 255);
        using var records = Carry(renderer, target, SameColour(red, CellsPastOneFrame));
        var mixed = 0;

        records.ReplaceOffTheFrame(SameColour(blue, CellsPastOneFrame));
        var carried = CarryTheReplacement(
            renderer, target, halves, records,
            pixels => mixed += Pixels.CountOtherThan(pixels, red.Red, red.Green, red.Blue, red.Alpha));
        var after = DrawTheHalves(renderer, target, halves, records, "handed-over-and-carried");

        Assert.Multiple(() =>
        {
            Assert.That(carried.Frames, Is.GreaterThan(1), "the hand-over fitted in one frame after all");
            Assert.That(mixed, Is.Zero, "a frame drew some of the hand-over before all of it had arrived");
            Assert.That(
                Pixels.CountOtherThan(after, blue.Red, blue.Green, blue.Blue, blue.Alpha),
                Is.Zero,
                "the frame after the hand-over arrived");
        });
    }

    // The rotation's own argument, walked (the comment in CellRecords.cs): three hand-overs in a row are
    // written into three different buffers, and the fourth comes back round to the first. With two buffers
    // the third would write the one the frames submitted before the second's arrival are still reading.
    [Test]
    public void ReplaceOffTheFrame_OneAfterAnother_WritesEachIntoTheNextBufferOfTheRotation()
    {
        using var renderer = NewRenderer();
        using var target = renderer.CreateOffscreenTarget(Side, Side);
        using var halves = TwoHalves(renderer, target);
        using var records = Carry(renderer, target, SameColour(White, CellsPastOneFrame));
        Rgba[] worlds =
            [new(255, 0, 0, 255), new(0, 255, 0, 255), new(0, 0, 255, 255), new(255, 255, 0, 255)];

        var arrivals = HandOverEachWorld(renderer, target, halves, records, worlds);

        Assert.Multiple(() =>
        {
            Assert.That(
                Array.ConvertAll(arrivals, arrival => arrival.NotItsColour),
                Is.All.EqualTo(0),
                "pixels of a world that were not its colour once it had arrived");
            Assert.That(
                new[] { arrivals[0].DrawnFrom, arrivals[1].DrawnFrom, arrivals[2].DrawnFrom },
                Is.Unique,
                "three hand-overs in a row did not use the three buffers of the rotation");
            Assert.That(
                arrivals[3].DrawnFrom,
                Is.SameAs(arrivals[0].DrawnFrom),
                "the fourth hand-over did not come back round to the first buffer");
        });
    }

    // The wrong use of the caller's own memory this API can catch: handing the same array over again while
    // the first hand-over is still reading it. Were it taken, two threads would read one array into one
    // packed copy and the picture would mix two worlds; refused, the first world arrives whole.
    [Test]
    public void ReplaceOffTheFrame_OfAnArrayStillBeingRead_RefusesItAndLeavesThePictureWhole()
    {
        using var renderer = NewRenderer();
        using var target = renderer.CreateOffscreenTarget(Side, Side);
        using var halves = TwoHalves(renderer, target);
        var blue = new Rgba(0, 0, 255, 255);
        using var records = Carry(renderer, target, SameColour(White, CellsPastOneFrame));
        var handedOver = SameColour(blue, CellsPastOneFrame);
        using var held = new ManualResetEventSlim();
        using var release = new ManualResetEventSlim();
        renderer.BeforeRecordPacking = () =>
        {
            held.Set();
            release.Wait(TimeSpan.FromSeconds(60));
        };

        records.ReplaceOffTheFrame(handedOver);
        InvalidOperationException? fault;
        try
        {
            Assert.That(held.Wait(TimeSpan.FromSeconds(60)), Is.True, "the packing never started");
            fault = Assert.Throws<InvalidOperationException>(() => records.ReplaceOffTheFrame(handedOver));
        }
        finally
        {
            release.Set();
        }

        CarryTheReplacement(renderer, target, halves, records);
        var pixels = DrawTheHalves(renderer, target, halves, records, "refused-a-second-hand-over");

        Assert.Multiple(() =>
        {
            Assert.That(fault!.Message, Does.Contain("reached the GPU"));
            Assert.That(
                Pixels.CountOtherThan(pixels, blue.Red, blue.Green, blue.Blue, blue.Alpha),
                Is.Zero,
                "the picture after the second hand-over was refused");
        });
    }

    // The frames' upload allowance is one budget for everything the upload thread carries: a hand-over larger
    // than one frame's share is spread over frames beside a texture and a mesh handed over with it, no frame
    // carries more than the allowance, and the texture and the mesh still arrive (goal.md, Risks and unknowns).
    [Test]
    public void ReplaceOffTheFrame_BesideATextureAndAMesh_KeepsEveryFrameInsideTheSharedAllowance()
    {
        using var renderer = NewRenderer();
        using var target = renderer.CreateOffscreenTarget(Side, Side);
        using var halves = TwoHalves(renderer, target);
        using var records = Carry(renderer, target, SameColour(White, CellsPastOneFrame));

        var carried = CarryATextureAndAMeshBeside(
            renderer, target, halves, records, handedOver => records.ReplaceOffTheFrame(handedOver)).Carried;

        Assert.Multiple(() =>
        {
            Assert.That(carried.RecordBytes, Is.EqualTo(CellsPastOneFrame * BytesPerRecord));
            Assert.That(carried.MeshBytes, Is.GreaterThan(0), "the mesh travelled beside the hand-over");
            Assert.That(carried.Frames, Is.GreaterThan(1), "it all fitted in one frame after all");
            Assert.That(carried.Most, Is.LessThanOrEqualTo(UploadBytesPerFrame));
        });
    }

    // The upload thread carries textures and meshes beside the records (goal.md, Risks and unknowns), and the
    // checking and packing of a hand-over runs on a thread of the pool, never on that one. So a texture and a
    // mesh take the same frames to arrive whichever way the records were packed: the same bytes travel in the
    // same allowance, and nothing of the packing stands in the upload thread's way. Were the packing done on
    // the upload thread, a frame of the hand-over's run would find nothing staged and carry nothing.
    [Test]
    public void ReplaceOffTheFrame_BesideATextureAndAMesh_HoldsThemUpNoLongerThanReplacingOnTheFrameDoes()
    {
        using var renderer = NewRenderer();
        using var target = renderer.CreateOffscreenTarget(Side, Side);
        using var halves = TwoHalves(renderer, target);
        using var records = Carry(renderer, target, SameColour(White, CellsPastOneFrame));

        // One round first, whose time is the staging path's warm-up rather than either way of replacing: a
        // first round costs about seven times a warm one, whichever way it replaces.
        CarryATextureAndAMeshBeside(
            renderer, target, halves, records, handedOver => records.Replace(handedOver));
        var onTheFrame = CarryATextureAndAMeshBeside(
            renderer, target, halves, records, handedOver => records.Replace(handedOver));
        var offTheFrame = CarryATextureAndAMeshBeside(
            renderer, target, halves, records, handedOver => records.ReplaceOffTheFrame(handedOver));

        // The numbers themselves, for the measurement the goal asks progress.md to report.
        TestContext.Out.WriteLine(
            $"on the frame's thread: {onTheFrame.Carried.Frames} frames, {onTheFrame.Took.TotalMilliseconds:F1} ms; "
            + $"off it: {offTheFrame.Carried.Frames} frames, {offTheFrame.Took.TotalMilliseconds:F1} ms");
        Assert.Multiple(() =>
        {
            Assert.That(
                offTheFrame.Carried.Frames,
                Is.EqualTo(onTheFrame.Carried.Frames),
                "frames the texture, the mesh and the records took to arrive");
            Assert.That(offTheFrame.Carried.Most, Is.LessThanOrEqualTo(UploadBytesPerFrame));
            Assert.That(
                offTheFrame.Carried.MeshBytes,
                Is.EqualTo(onTheFrame.Carried.MeshBytes),
                "bytes of the mesh that arrived");
        });
    }

    // The size the goal measures, where the checking and packing of a hand-over is tens of milliseconds of
    // work: while it runs on its thread of the pool, the upload thread goes on carrying the texture and the
    // mesh handed over beside it, and not one byte of the records themselves travels before all of them are
    // packed (goal.md, Risks and unknowns). Slow: 4.8 MB of records make the GPU buffers and travel to the card.
    [Test]
    [Category("Slow")]
    public void ReplaceOffTheFrame_OfTheMeasuredPlanetsRecords_CarriesATextureAndAMeshWhileTheyArePrepared()
    {
        using var renderer = new Renderer(
            _app,
            new RendererSettings(
                RendererSettings.DefaultFramesInFlight, SpritesPerFrame: 1, BytesPerFrameForThePlanet),
            _log);
        using var target = renderer.CreateOffscreenTarget(Side, Side);
        using var records = Carry(renderer, target, SameColour(White, CellsOfTheMeasuredPlanet));
        using var texture = renderer.CreateTexture(
            TextureSide, TextureSide, new byte[TextureSide * TextureSide * OffscreenTarget.BytesPerPixel]);
        using var quad = renderer.CreateMesh(4, 6);
        quad.UpdateAsync(Corners, Facing(4), new Vector2[4], Triangles).GetAwaiter().GetResult();

        records.ReplaceOffTheFrame(SameColour(new Rgba(0, 0, 255, 255), CellsOfTheMeasuredPlanet));
        var whilePreparing = CarryWhileItIsPrepared(renderer, target, records);
        CarryTheReplacement(renderer, target, records);
        Uploads.Finish(renderer, target, texture);

        // The numbers themselves, for the measurement the goal asks progress.md to report.
        TestContext.Out.WriteLine(
            $"preparing {CellsOfTheMeasuredPlanet} records took {whilePreparing.Took.TotalMilliseconds:F1} ms "
            + $"over {whilePreparing.Frames} frames, which carried {whilePreparing.OtherBytes} bytes of the "
            + $"texture and the mesh and {whilePreparing.RecordBytes} of the records");
        Assert.Multiple(() =>
        {
            Assert.That(
                whilePreparing.OtherBytes,
                Is.GreaterThan(0),
                "bytes of the texture and the mesh the upload thread carried while the records were packed");
            Assert.That(
                whilePreparing.RecordBytes,
                Is.Zero,
                "bytes of a replacement that travelled before all of it was packed");
            Assert.That(records.Refusal, Is.Null);
            Assert.That(quad.IsReady && !quad.IsPending, Is.True, "the mesh never arrived");
        });
    }

    // The promise the whole goal rests on: the thread that draws does no work that grows with the number of
    // cells (goal.md, Done when). The set says how many of its records that thread checked and packed and
    // which thread really did it, so a test holds the promise by where the work ran and not by a clock.
    [Test]
    public void ReplaceOffTheFrame_OfEveryRecord_LeavesEveryOneOfThemToAnotherThread()
    {
        using var renderer = NewRenderer();
        using var target = renderer.CreateOffscreenTarget(Side, Side);
        using var halves = TwoHalves(renderer, target);
        using var records = Carry(renderer, target, SameColour(White, CellsPastOneFrame));

        records.ReplaceOffTheFrame(SameColour(new Rgba(0, 0, 255, 255), CellsPastOneFrame));
        Assert.That(
            SpinWait.SpinUntil(() => !records.IsPreparing, LongestWaitForAChunk),
            Is.True,
            "the hand-over never finished preparing");
        CarryTheReplacement(renderer, target, halves, records);

        Assert.Multiple(() =>
        {
            Assert.That(
                records.RecordsCheckedOnTheFrameThread,
                Is.Zero,
                "records the thread that draws checked and packed itself");
            Assert.That(
                records.ThreadThatPacked,
                Is.Not.EqualTo(Environment.CurrentManagedThreadId),
                "the thread that draws packed the hand-over");
        });
    }

    // The size the goal names, so the size that is proved is the size that was measured (goal.md,
    // Performance): 400,002 records checked and packed for one hand-over, and not one of them on the thread
    // that draws. Slow: 4.8 MB of records make the GPU buffers and travel to the card.
    [Test]
    [Category("Slow")]
    public void ReplaceOffTheFrame_OfTheMeasuredPlanetsRecords_LeavesAllOfThemToAnotherThread()
    {
        using var renderer = new Renderer(
            _app,
            new RendererSettings(
                RendererSettings.DefaultFramesInFlight,
                SpritesPerFrame: 1,
                CellsOfTheMeasuredPlanet * BytesPerRecord),
            _log);
        using var target = renderer.CreateOffscreenTarget(Side, Side);
        using var records = Carry(renderer, target, SameColour(White, CellsOfTheMeasuredPlanet));

        records.ReplaceOffTheFrame(SameColour(new Rgba(0, 0, 255, 255), CellsOfTheMeasuredPlanet));
        Assert.That(
            SpinWait.SpinUntil(() => !records.IsPreparing, LongestWaitForAChunk),
            Is.True,
            "the hand-over never finished preparing");
        CarryTheReplacement(renderer, target, records);

        Assert.Multiple(() =>
        {
            Assert.That(records.Cells, Is.EqualTo(CellsOfTheMeasuredPlanet));
            Assert.That(records.Refusal, Is.Null);
            Assert.That(
                records.RecordsCheckedOnTheFrameThread,
                Is.Zero,
                "records the thread that draws checked and packed itself");
            Assert.That(
                records.ThreadThatPacked,
                Is.Not.EqualTo(Environment.CurrentManagedThreadId),
                "the thread that draws packed the hand-over");
        });
    }

    // The same two numbers for the way that packs where it is called, which is what makes the test above mean
    // something: a set that always said nobody checked anything would pass it.
    [Test]
    public void Replace_OnTheThreadThatDraws_ChecksAndPacksEveryRecordThere()
    {
        using var renderer = NewRenderer();
        using var target = renderer.CreateOffscreenTarget(Side, Side);
        using var halves = TwoHalves(renderer, target);
        using var records = Carry(renderer, target, [Plain(White), Plain(White)]);
        var blue = new Rgba(0, 0, 255, 255);

        records.Replace([Plain(blue), Plain(blue)]);
        CarryTheReplacement(renderer, target, halves, records);

        Assert.Multiple(() =>
        {
            Assert.That(records.RecordsCheckedOnTheFrameThread, Is.EqualTo(records.Cells));
            Assert.That(records.ThreadThatPacked, Is.EqualTo(Environment.CurrentManagedThreadId));
        });
    }

    // Where the per-cell work ran has to be readable without a window, so an agent watching a run can see a
    // frame hand a replacement over and do none of it (.claude/rules/visibility.md). The frame that hands one
    // over says it checked no record; the frame after the packing has finished names the thread that did.
    [Test]
    public void FrameReport_OfAFrameHandingRecordsOverOffTheFrame_SaysWhereTheirPackingRan()
    {
        using var renderer = NewRenderer();
        using var target = renderer.CreateOffscreenTarget(Side, Side);
        using var halves = TwoHalves(renderer, target);
        using var records = Carry(renderer, target, [Plain(White), Plain(White)]);
        var blue = new Rgba(0, 0, 255, 255);

        renderer.BeginFrame(target, ClearColour, clears: 1);
        renderer.UseCamera(RenderPass.Scene, Camera);
        renderer.UseLight(RenderPass.Scene, SunBehindTheCamera);
        renderer.DrawMesh(halves, MeshMaterial.Lit(White, opacity: 1), Covering, White, cells: records);
        records.ReplaceOffTheFrame(new CellRecord[] { Plain(blue), Plain(blue) });
        using var handedOver = JsonDocument.Parse(renderer.EndFrame().ToJson());
        renderer.WaitForSubmittedFrames();

        Assert.That(
            SpinWait.SpinUntil(() => !records.IsPreparing, LongestWaitForAChunk),
            Is.True,
            "the hand-over never finished preparing");
        CarryTheReplacement(renderer, target, halves, records);
        renderer.BeginFrame(target, ClearColour, clears: 1);
        renderer.UseCamera(RenderPass.Scene, Camera);
        renderer.UseLight(RenderPass.Scene, SunBehindTheCamera);
        renderer.DrawMesh(halves, MeshMaterial.Lit(White, opacity: 1), Covering, White, cells: records);
        using var afterwards = JsonDocument.Parse(renderer.EndFrame().ToJson());

        Assert.Multiple(() =>
        {
            Assert.That(
                handedOver.RootElement.GetProperty("frameThread").GetInt32(),
                Is.EqualTo(Environment.CurrentManagedThreadId));
            Assert.That(
                handedOver.RootElement.GetProperty("cellRecordsCheckedOnTheFrameThread").GetInt32(),
                Is.Zero,
                "records the frame that handed them over checked itself");
            Assert.That(
                afterwards.RootElement.GetProperty("cellRecordsPackedOnThread").GetInt32(),
                Is.EqualTo(records.ThreadThatPacked));
            Assert.That(
                records.ThreadThatPacked,
                Is.Not.EqualTo(afterwards.RootElement.GetProperty("frameThread").GetInt32()),
                "the thread that draws packed the hand-over");
        });
    }

    // A world recorded in steps stands between two of them: every cell is shaded between the record it holds
    // in one set and the record it holds in the other, by the same fraction (goal.md, Done when).
    [TestCase(0f, 255, 0, 0, 255, TestName = "AtTheSetItIsBlendedFrom")]
    [TestCase(0.5f, 128, 128, 128, 128, TestName = "HalfWayBetweenThem")]
    [TestCase(1f, 0, 255, 255, 0, TestName = "AtTheSetItIsBlendedTo")]
    public void DrawMesh_BlendedBetweenTwoRecordSets_ShadesEachCellBetweenItsTwoRecords(
        float blend, int leftRed, int leftGreen, int rightRed, int rightGreen)
    {
        using var renderer = NewRenderer();
        using var target = renderer.CreateOffscreenTarget(Side, Side);
        using var halves = TwoHalves(renderer, target);
        var red = new Rgba(255, 0, 0, 255);
        var green = new Rgba(0, 255, 0, 255);
        using var winter = Carry(renderer, target, [Plain(red), Plain(green)]);
        using var summer = Carry(renderer, target, [Plain(green), Plain(red)]);

        var pixels = DrawTheHalvesBlended(renderer, target, halves, winter, summer, blend);

        Assert.Multiple(() =>
        {
            Assert.That(
                Pixels.FurthestChannelFrom(
                    pixels, Side, new PixelBlock(0, 0, Side / 2, Side),
                    new Rgba((byte)leftRed, (byte)leftGreen, 0, 255)),
                Is.LessThanOrEqualTo(1),
                "the half numbered as the first cell");
            Assert.That(
                Pixels.FurthestChannelFrom(
                    pixels, Side, new PixelBlock(Side / 2, 0, Side / 2, Side),
                    new Rgba((byte)rightRed, (byte)rightGreen, 0, 255)),
                Is.LessThanOrEqualTo(1),
                "the half numbered as the second cell");
        });
    }

    [TestCase(float.NaN, "finite", TestName = "AFractionThatIsNotANumber")]
    [TestCase(float.PositiveInfinity, "finite", TestName = "AFractionWithoutEnd")]
    [TestCase(1.5f, "zero to one", TestName = "AFractionOverOne")]
    [TestCase(-0.1f, "zero to one", TestName = "AFractionBelowNothing")]
    public void DrawMesh_BlendedBySuchAFraction_NamesTheFault(float blend, string detail)
    {
        using var renderer = NewRenderer();
        using var target = renderer.CreateOffscreenTarget(Side, Side);
        using var halves = TwoHalves(renderer, target);
        using var winter = Carry(renderer, target, [Plain(White), Plain(White)]);
        using var summer = Carry(renderer, target, [Plain(White), Plain(White)]);

        renderer.BeginFrame(target, ClearColour, clears: 1);
        renderer.UseCamera(RenderPass.Scene, Camera);
        renderer.UseLight(RenderPass.Scene, SunBehindTheCamera);

        var fault = Assert.Throws<ArgumentOutOfRangeException>(() => renderer.DrawMesh(
            halves, MeshMaterial.Lit(White, opacity: 1), Covering, White,
            cells: winter, blendedWith: summer, blend: blend));
        renderer.EndFrame();

        Assert.That(fault!.Message, Does.Contain(detail));
    }

    // A fraction with only one set to read is a caller who meant to blend and gave one side of it: the
    // surface would be shaded by the one set alone, which is not what was asked for.
    [Test]
    public void DrawMesh_BlendedByAFractionWithNoSecondRecordSet_NamesTheFault()
    {
        using var renderer = NewRenderer();
        using var target = renderer.CreateOffscreenTarget(Side, Side);
        using var halves = TwoHalves(renderer, target);
        using var winter = Carry(renderer, target, [Plain(White), Plain(White)]);

        renderer.BeginFrame(target, ClearColour, clears: 1);
        renderer.UseCamera(RenderPass.Scene, Camera);
        renderer.UseLight(RenderPass.Scene, SunBehindTheCamera);

        var fault = Assert.Throws<ArgumentException>(() => renderer.DrawMesh(
            halves, MeshMaterial.Lit(White, opacity: 1), Covering, White, cells: winter, blend: 0.5f));
        renderer.EndFrame();

        Assert.That(fault!.Message, Does.Contain("blendedWith"));
    }

    [Test]
    public void DrawMesh_BlendedTowardsARecordSetWithNoneToBlendFrom_NamesTheFault()
    {
        using var renderer = NewRenderer();
        using var target = renderer.CreateOffscreenTarget(Side, Side);
        using var halves = TwoHalves(renderer, target);
        using var summer = Carry(renderer, target, [Plain(White), Plain(White)]);

        renderer.BeginFrame(target, ClearColour, clears: 1);
        renderer.UseCamera(RenderPass.Scene, Camera);
        renderer.UseLight(RenderPass.Scene, SunBehindTheCamera);

        var fault = Assert.Throws<ArgumentException>(() => renderer.DrawMesh(
            halves, MeshMaterial.Lit(White, opacity: 1), Covering, White, blendedWith: summer));
        renderer.EndFrame();

        Assert.That(fault!.Message, Does.Contain("cells"));
    }

    // Both sets a blended draw reads are cells the frame drew from, so the report says what the scene cost
    // (.claude/rules/visibility.md).
    [Test]
    public void FrameReport_OfASceneBlendingTwoRecordSets_CountsTheCellsOfBoth()
    {
        using var renderer = NewRenderer();
        using var target = renderer.CreateOffscreenTarget(Side, Side);
        using var halves = TwoHalves(renderer, target);
        using var winter = Carry(renderer, target, [Plain(White), Plain(White)]);
        using var summer = Carry(renderer, target, [Plain(White), Plain(White)]);

        renderer.BeginFrame(target, ClearColour, clears: 1);
        renderer.UseCamera(RenderPass.Scene, Camera);
        renderer.UseLight(RenderPass.Scene, SunBehindTheCamera);
        renderer.DrawMesh(
            halves, MeshMaterial.Lit(White, opacity: 1), Covering, White,
            cells: winter, blendedWith: summer, blend: 0.5f);
        var report = renderer.EndFrame();

        Assert.That(report.CellsInRecordSets, Is.EqualTo(4));
    }

    private const int BytesPerRecord = CellRecords.BytesPerCell;

    private const int UploadBytesPerFrame = 16384;

    // How many cells it takes for a replacement not to fit in one frame's share of the shared allowance.
    private const int CellsPastOneFrame = (UploadBytesPerFrame / BytesPerRecord) + 1;

    // The cells of the planet the goal measures, 10 x 200 x 200 + 2 (goal.md, Performance).
    private const int CellsOfTheMeasuredPlanet = 400_002;

    // Enough frames that a machine which starves the upload thread for some of them still carries several
    // replacements, and few enough that the test stays in the fast tier.
    private const int FramesReplacingRecords = 32;

    // The hand-overs every window has to hold to have measured the path. A machine slow to start a thread of
    // the pool takes more frames over each of them, so a window goes on until it holds them, up to a bound
    // that only a path which hands nothing over reaches.
    private const int LeastHandedOverInAWindow = FramesReplacingRecords / 4;
    private const int MostFramesInAWindow = 4_096;

    // How many windows of that many frames a run may take to find one the runtime allocated nothing in. The
    // first is nearly always it; a path that allocates per replacement goes through all of them and fails.
    private const int MostWindowsToFindAQuietOne = 32;

    // A bound on an upload thread that never runs, so a test fails rather than hangs.
    private const int MostFramesForAReplacement = 256;

    // A texture of several frames' worth of bytes, so the records and it share the allowance over frames.
    private const int TextureSide = 128;

    // A frame's share of the allowance for the measured planet's 4.8 MB of records: enough that they are
    // carried in the frames a test runs (37 of them), and little enough that they still take many.
    private const int BytesPerFrameForThePlanet = UploadBytesPerFrame * 8;

    // A bound on a packing that never finishes, so a test fails rather than hangs. Empty frames run in tens
    // of microseconds, so this is far more than the tens of milliseconds a planet's packing takes.
    private const int MostFramesWhileAPlanetIsPacked = 20_000;

    // Frames run after a refused hand-over to show that none of it reaches the card: more than the frames in
    // flight, so a frame that had queued some of it would have carried it by the last of them.
    private const int FramesAfterARefusal = 8;

    private const int RefusalsReadAtOnce = 500;
    private static readonly TimeSpan LongestWaitForAChunk = TimeSpan.FromSeconds(30);

    private static CellRecord[] SameColour(Rgba colour, int cells) =>
        [.. Enumerable.Repeat(Plain(colour), cells)];

    // How many bytes of records a run of frames drawing the set carried, for a test that nothing of a refused
    // hand-over reaches the card.
    private static int RecordBytesOverFrames(
        Renderer renderer, OffscreenTarget target, Mesh mesh, CellRecords records, int frames)
    {
        var carried = 0;
        for (var frame = 0; frame < frames; frame++)
        {
            carried += DrawALitFrame(renderer, target, mesh, records).CellRecordBytesUploaded;
            renderer.WaitForSubmittedFrames();
        }

        return carried;
    }

    // Hands each world's records over in turn and carries every one to the GPU, saying for each which buffer
    // the draws read once it had arrived and how many pixels of the frame after it were not that world's
    // colour.
    private static (MeshBuffer<PackedCellRecord> DrawnFrom, int NotItsColour)[] HandOverEachWorld(
        Renderer renderer, OffscreenTarget target, Mesh halves, CellRecords records, Rgba[] worlds)
    {
        var arrivals = new (MeshBuffer<PackedCellRecord> DrawnFrom, int NotItsColour)[worlds.Length];
        for (var world = 0; world < worlds.Length; world++)
        {
            var colour = worlds[world];
            records.ReplaceOffTheFrame(SameColour(colour, records.Cells));
            CarryTheReplacement(renderer, target, halves, records);
            var pixels = DrawTheHalves(renderer, target, halves, records, $"rotation-{world}");
            arrivals[world] = (
                records.Buffer,
                Pixels.CountOtherThan(pixels, colour.Red, colour.Green, colour.Blue, colour.Alpha));
        }

        return arrivals;
    }

    // Runs frames while a hand-over is still being checked and packed, saying what those frames carried of
    // the texture and the mesh travelling beside it and of the records themselves.
    private static (int Frames, int OtherBytes, int RecordBytes, TimeSpan Took) CarryWhileItIsPrepared(
        Renderer renderer, OffscreenTarget target, CellRecords records)
    {
        var started = Stopwatch.GetTimestamp();
        var frames = 0;
        var other = 0;
        var ofTheRecords = 0;
        while (records.IsPreparing && frames < MostFramesWhileAPlanetIsPacked)
        {
            renderer.BeginFrame(target, ClearColour, clears: 1);
            var report = renderer.EndFrame();

            // EndFrame picks up what the frame carries. The set names this thread, which made it, until the
            // pool has packed the last record, so while it still does any byte was too early. Asked before the
            // frame, a set packed in between would be blamed for a rightful byte; asked after the wait, packing
            // that ended during it would hide an early one.
            var stillPacking = records.ThreadThatPacked == Environment.CurrentManagedThreadId;
            renderer.WaitForSubmittedFrames();
            frames++;
            other += report.UploadedBytes - report.CellRecordBytesUploaded;

            if (stillPacking)
            {
                ofTheRecords += report.CellRecordBytesUploaded;
            }
        }

        Assert.That(records.IsPreparing, Is.False, "the hand-over never finished being prepared");
        return (frames, other, ofTheRecords, Stopwatch.GetElapsedTime(started));
    }

    // Hands a texture, a mesh and a replacement over together and runs frames until all three have reached
    // the GPU, saying what the frames carried and how long they took. The replacement is handed over the way
    // the caller chooses, so the two ways of replacing are measured against each other.
    private static (Carried Carried, TimeSpan Took) CarryATextureAndAMeshBeside(
        Renderer renderer, OffscreenTarget target, Mesh mesh, CellRecords records, Action<CellRecord[]> replace)
    {
        using var texture = renderer.CreateTexture(
            TextureSide, TextureSide, new byte[TextureSide * TextureSide * OffscreenTarget.BytesPerPixel]);
        using var quad = renderer.CreateMesh(4, 6);
        quad.UpdateAsync(Corners, Facing(4), new Vector2[4], Triangles).GetAwaiter().GetResult();

        var started = Stopwatch.GetTimestamp();
        replace(SameColour(new Rgba(0, 0, 255, 255), records.Cells));
        var carried = CarryEverything(renderer, target, mesh, records, texture, quad);
        return (carried, Stopwatch.GetElapsedTime(started));
    }

    // Runs frames drawing the mesh from the set until the hand-over, the texture and the updated mesh beside
    // it have all reached the GPU, saying what those frames carried in all.
    private static Carried CarryEverything(
        Renderer renderer, OffscreenTarget target, Mesh mesh, CellRecords records, Texture texture, Mesh updated)
    {
        var carried = default(Carried);
        for (var frame = 0; frame < MostFramesForAReplacement && StillOnItsWay(records, texture, updated); frame++)
        {
            // Once the texture and the mesh are there and the pool has not yet packed the records, there is
            // nothing any frame could carry and nobody left to hold up: frames run then would count how late
            // the machine started a thread. While either is still on its way every frame counts.
            if (!StillOnTheirWay(texture, updated))
            {
                Assert.That(
                    SpinWait.SpinUntil(() => !records.IsPreparing, LongestWaitForAChunk),
                    Is.True,
                    "the hand-over never finished preparing");
            }

            Assert.That(renderer.WaitUntilATextureChunkIsStaged(LongestWaitForAChunk), Is.True);
            carried = carried.And(DrawALitFrame(renderer, target, mesh, records));
            renderer.WaitForSubmittedFrames();
        }

        Assert.Multiple(() =>
        {
            Assert.That(records.IsReplacing, Is.False, "the hand-over never reached the GPU");
            Assert.That(texture.IsReady && !texture.IsCarryingAWrite, Is.True, "the texture never arrived");
            Assert.That(updated.IsReady && !updated.IsPending, Is.True, "the mesh never arrived");
        });
        return carried;
    }

    private static bool StillOnItsWay(CellRecords records, Texture texture, Mesh updated) =>
        records.IsReplacing || StillOnTheirWay(texture, updated);

    private static bool StillOnTheirWay(Texture texture, Mesh updated) =>
        !texture.IsReady || texture.IsCarryingAWrite || !updated.IsReady || updated.IsPending;

    // What a run of frames carried to the GPU, so a test can show a replacement arrived whole and stayed
    // inside the frames' shared allowance.
    [StructLayout(LayoutKind.Auto)]
    private readonly record struct Carried(int RecordBytes, int MeshBytes, int Frames, int Most)
    {
        internal Carried And(FrameReport report) => new(
            RecordBytes + report.CellRecordBytesUploaded,
            MeshBytes + report.MeshUploadedBytes,
            Frames + 1,
            Math.Max(Most, report.UploadedBytes));
    }

    // Runs frames that draw the mesh from the set until the replacement has reached the GPU, handing the
    // caller each frame's picture: what every frame of a spread replacement drew is the point of the test.
    private static Carried CarryTheReplacement(
        Renderer renderer, OffscreenTarget target, Mesh mesh, CellRecords records,
        Action<byte[]>? sawAFrame = null)
    {
        var pixels = new byte[Side * Side * OffscreenTarget.BytesPerPixel];
        var carried = default(Carried);

        // Only frames that could have carried something are counted: one run while the pool is still packing,
        // or before the upload thread has staged anything, says how late the machine ran those threads.
        var started = Stopwatch.GetTimestamp();
        for (var frame = 0; frame < MostFramesForAReplacement && records.IsReplacing;)
        {
            frame += records.IsPreparing && Stopwatch.GetElapsedTime(started) < LongestWaitForAChunk ? 0 : 1;
            Assert.That(renderer.WaitUntilATextureChunkIsStaged(LongestWaitForAChunk), Is.True);
            renderer.BeginFrame(target, ClearColour, clears: 1);
            renderer.UseCamera(RenderPass.Scene, Camera);
            renderer.UseLight(RenderPass.Scene, SunBehindTheCamera);
            renderer.DrawMesh(mesh, MeshMaterial.Lit(White, opacity: 1), Covering, White, cells: records);
            carried = carried.And(renderer.EndFrame());
            renderer.WaitForSubmittedFrames();
            target.ReadPixels(pixels);
            sawAFrame?.Invoke(pixels);
        }

        Assert.That(records.IsReplacing, Is.False, "the replacement never reached the GPU");
        return carried;
    }

    // The same for a set no mesh is drawn from, which is all a test of the refusals needs.
    private static void CarryTheReplacement(Renderer renderer, OffscreenTarget target, CellRecords records)
    {
        // Only frames that could have carried something are counted: one run while the pool is still packing,
        // or before the upload thread has staged anything, says how late the machine ran those threads.
        var started = Stopwatch.GetTimestamp();
        for (var frame = 0; frame < MostFramesForAReplacement && records.IsReplacing;)
        {
            frame += records.IsPreparing && Stopwatch.GetElapsedTime(started) < LongestWaitForAChunk ? 0 : 1;
            Assert.That(renderer.WaitUntilATextureChunkIsStaged(LongestWaitForAChunk), Is.True);
            renderer.BeginFrame(target, ClearColour, clears: 1);
            renderer.EndFrame();
            renderer.WaitForSubmittedFrames();
        }

        Assert.That(records.IsReplacing, Is.False, "the replacement never reached the GPU");
    }

    private static byte[] DrawTheHalvesBlended(
        Renderer renderer, OffscreenTarget target, Mesh halves, CellRecords from, CellRecords to, float blend)
    {
        renderer.BeginFrame(target, ClearColour, clears: 1);
        renderer.UseCamera(RenderPass.Scene, Camera);
        renderer.UseLight(RenderPass.Scene, SunBehindTheCamera);
        renderer.DrawMesh(
            halves, MeshMaterial.Lit(White, opacity: 1), Covering, White,
            cells: from, blendedWith: to, blend: blend);
        renderer.EndFrame();

        var pixels = new byte[Side * Side * OffscreenTarget.BytesPerPixel];
        target.ReadPixels(pixels);

        // The picture itself, so an agent can look at the blend (.claude/rules/visibility.md).
        using var writes = new PictureWrites();
        writes.Save(target, Path.Combine(AppContext.BaseDirectory, $"lit-mesh-blended-{blend}.png"));
        writes.WaitForEveryPicture();
        return pixels;
    }

    private static FrameReport DrawALitFrame(
        Renderer renderer, OffscreenTarget target, Mesh mesh, CellRecords records)
    {
        renderer.BeginFrame(target, ClearColour, clears: 1);
        renderer.UseCamera(RenderPass.Scene, Camera);
        renderer.UseLight(RenderPass.Scene, SunBehindTheCamera);
        renderer.DrawMesh(mesh, MeshMaterial.Lit(White, opacity: 1), Covering, White, cells: records);
        return renderer.EndFrame();
    }

    // How many pixels of the picture's middle row the surface covers, which is anything that is not the
    // colour the frame was cleared to.
    private static int SurfaceAcrossTheMiddleRow(byte[] pixels)
    {
        var row = Side / 2 * Side * OffscreenTarget.BytesPerPixel;
        var covered = 0;
        for (var column = 0; column < Side; column++)
        {
            var pixel = row + (column * OffscreenTarget.BytesPerPixel);
            if (pixels[pixel] != ClearColour.Red || pixels[pixel + 1] != ClearColour.Green
                || pixels[pixel + 2] != ClearColour.Blue)
            {
                covered++;
            }
        }

        return covered;
    }

    private static byte[] DrawTheHalves(
        Renderer renderer, OffscreenTarget target, Mesh halves, CellRecords records, string picture)
    {
        renderer.BeginFrame(target, ClearColour, clears: 1);
        renderer.UseCamera(RenderPass.Scene, Camera);
        renderer.UseLight(RenderPass.Scene, SunBehindTheCamera);
        renderer.DrawMesh(halves, MeshMaterial.Lit(White, opacity: 1), Covering, White, cells: records);
        renderer.EndFrame();

        var pixels = new byte[Side * Side * OffscreenTarget.BytesPerPixel];
        target.ReadPixels(pixels);

        // The picture itself, so an agent can look at the cells (.claude/rules/visibility.md).
        using var writes = new PictureWrites();
        writes.Save(target, Path.Combine(AppContext.BaseDirectory, $"lit-mesh-{picture}.png"));
        writes.WaitForEveryPicture();
        return pixels;
    }

    // Runs frames until every record has reached the GPU, telling the caller what each frame carried.
    private static CellRecords Carry(
        Renderer renderer, OffscreenTarget target, CellRecord[] records, Action<int>? carried = null)
    {
        var made = renderer.CreateCellRecords(records);
        CarryUntilItIsReady(renderer, target, made, carried);
        return made;
    }

    // A set that has not reached the GPU cannot be let go, so a test that draws from one while it is still on
    // its way carries it here before the set is disposed.
    private static void CarryUntilItIsReady(
        Renderer renderer, OffscreenTarget target, CellRecords made, Action<int>? carried = null)
    {
        for (var frame = 0; frame < 64 && !made.IsReady; frame++)
        {
            // A frame run before the upload thread has staged anything only counts how late that thread is.
            Assert.That(renderer.WaitUntilATextureChunkIsStaged(LongestWaitForAChunk), Is.True);
            renderer.BeginFrame(target, ClearColour, clears: 1);
            var bytes = renderer.EndFrame().CellRecordBytesUploaded;
            carried?.Invoke(bytes);
            renderer.WaitForSubmittedFrames();
        }

        Assert.That(made.IsReady, Is.True, "the records never reached the GPU");
    }

    private Renderer NewRenderer() => new(
        _app,
        new RendererSettings(RendererSettings.DefaultFramesInFlight, SpritesPerFrame: 1, 16384),
        _log);

    private static Vector3[] Corners =>
        [new(-1, -1, 0), new(1, -1, 0), new(1, 1, 0), new(-1, 1, 0)];

    private static uint[] Triangles => [0, 1, 2, 0, 2, 3];

    private static Vector3[] Facing(int corners) => [.. Enumerable.Repeat(new Vector3(0, 0, -1), corners)];

    // Big enough that the surface covers every pixel of the target, so no pixel reads the clear colour.
    private static Matrix4x4 Covering => Matrix4x4.CreateScale(Across / 2f);

    // A square in the world's z = 0 plane, two units across, carrying no cell numbers.
    private static Mesh Quad(Renderer renderer, OffscreenTarget target, Vector3 normal)
    {
        var quad = renderer.CreateMesh(4, 6);
        Vector3[] normals = [normal, normal, normal, normal];
        quad.UpdateAsync(Corners, normals, new Vector2[4], Triangles).GetAwaiter().GetResult();
        WaitUntilItIsOnTheGpu(renderer, target, quad);
        return quad;
    }

    // Two squares side by side in the world's z = 0 plane, the left numbered as cell 0 and the right as cell
    // 1, which together cover the picture: one mesh whose halves read two different records.
    private static Mesh TwoHalves(Renderer renderer, OffscreenTarget target)
    {
        var halves = renderer.CreateMesh(8, 12, maxCells: 2);
        Vector3[] corners =
        [
            new(-1, -1, 0), new(0, -1, 0), new(0, 1, 0), new(-1, 1, 0),
            new(0, -1, 0), new(1, -1, 0), new(1, 1, 0), new(0, 1, 0),
        ];
        uint[] triangles = [0, 1, 2, 0, 2, 3, 4, 5, 6, 4, 6, 7];
        uint[] cells = [0, 0, 0, 0, 1, 1, 1, 1];
        halves.UpdateAsync(corners, Facing(8), new Vector2[8], triangles, cells).GetAwaiter().GetResult();
        WaitUntilItIsOnTheGpu(renderer, target, halves);
        return halves;
    }

    private static void WaitUntilItIsOnTheGpu(Renderer renderer, OffscreenTarget target, Mesh mesh)
    {
        for (var frame = 0; frame < 64 && !mesh.IsReady; frame++)
        {
            Assert.That(renderer.WaitUntilATextureChunkIsStaged(LongestWaitForAChunk), Is.True);
            renderer.BeginFrame(target, ClearColour, clears: 1);
            renderer.EndFrame();
            renderer.WaitForSubmittedFrames();
        }

        Assert.That(mesh.IsReady, Is.True, "the mesh never reached the GPU");
    }
}
