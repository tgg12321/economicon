// SPDX-License-Identifier: AGPL-3.0-only

using System.Numerics;
using Mercator.Core;
using Mercator.Platform;
using Mercator.Render;
using Microsoft.Extensions.Logging;
using NUnit.Framework;

namespace Mercator.Cli.Rendering.Tests;

/// <summary>
/// Whether anything behind the planet shows between its cells. Neighbouring cells stand at different heights,
/// the far side of the planet is a colour the near side never has, and the background is a third: a slit
/// between two cells, or an open corner where three meet, shows one of the two through a surface that is
/// meant to be closed. The planet is lit by an ambient light alone and every cell carries one of the two
/// colours, so a cap of the near side is exactly the near colour and a cap of the far side exactly the far
/// one, whatever the sun would otherwise have done to them.
/// </summary>
[NonParallelizable]
public class PlanetSeamTests
{
    // 10 * 8^2 + 2 = 642 cells, as the fast-tier planet scene uses: cells of five and of six corners, and
    // cells wide enough across the picture that a slit between two of them is many pixels wide.
    private const int Frequency = 8;

    // A square picture, so the field of view below is the same across as it is down.
    private const int Side = 512;

    private const float CameraRadii = 3f;
    private const float FieldOfView = float.Pi / 4f;

    // How far the raised cells stand over the rest, in planet radii, at rest and at the far end of the blend.
    // A cell is about 0.08 radii across at this frequency, so a raised cell stands well clear of its
    // neighbours and the slit it would leave is wide enough to see.
    private const float Raised = 0.06f;
    private const float RaisedLater = 0.12f;
    private const float FlatLater = 0.02f;

    private static readonly Rgba Space = new(6, 8, 14, 255);
    private static readonly Rgba NearSide = new(0, 255, 0, 255);
    private static readonly Rgba FarSide = new(255, 0, 255, 255);
    private static readonly Rgba Unshaded = new(255, 255, 255, 255);

    // No sun at all and an ambient light in full: a cell then shows its record's colour and nothing else.
    private static readonly SceneLight AmbientAlone = new(Vector3.UnitZ, new Rgba(0, 0, 0, 255), Unshaded);

    private App _app = null!;
    private JsonLinesLog _log = null!;
    private Renderer _renderer = null!;
    private OffscreenTarget _target = null!;
    private Mesh _mesh = null!;
    private CellRecords _atRest = null!;
    private CellRecords _later = null!;

    [OneTimeSetUp]
    public void RaiseThePlanet()
    {
        var planet = new HexPlanet(Frequency);
        _app = new App();
        _log = new JsonLinesLog(Stream.Null, world: 0, LogLevel.Information);
        _renderer = new Renderer(
            _app,
            new RendererSettings(1, 1, RendererSettings.DefaultUploadBytesPerFrame) { MeshInstancesPerFrame = 1 },
            _log);
        _target = _renderer.CreateOffscreenTarget(Side, Side);
        _mesh = _renderer.CreateMesh(planet.Vertices, planet.Indices, planet.Cells);
        _atRest = _renderer.CreateCellRecords(Records(planet, Raised, 0f));
        _later = _renderer.CreateCellRecords(Records(planet, RaisedLater, FlatLater));
        var shape = _mesh.UpdateAsync(
            planet.Positions, planet.Normals, planet.Uvs, planet.Triangles, planet.CellNumbers);
        while (!_mesh.IsReady || !_atRest.IsReady || !_later.IsReady)
        {
            _renderer.BeginFrame(_target, Space, 1);
            _renderer.EndFrame();
            _renderer.WaitForSubmittedFrames();
        }

        shape.GetAwaiter().GetResult();
    }

    [OneTimeTearDown]
    public void TakeThePlanetDown()
    {
        _atRest?.Dispose();
        _later?.Dispose();
        _mesh?.Dispose();
        _target?.Dispose();
        _renderer?.Dispose();
        _log?.Dispose();
        _app?.Dispose();
    }

    // Nothing behind the planet shows through it, at the sides the cells share and at the corners where three
    // of them meet. Two counts say so, and neither assumes where the planet was drawn or how ragged raised
    // cells leave its outline: the far side's colour never reaches the picture, because every cell carrying
    // it faces away from the camera far enough to be hidden by the near side, and no background is enclosed
    // by the planet, because a pocket of background the surface surrounds is a slit the picture can be seen
    // into. A hole between two cells shows one or the other.
    [TestCase(0f)]
    [TestCase(0.5f)]
    public void Frame_OfCellsAtDifferentHeights_ShowsNothingBehindThePlanet(float blend)
    {
        var pixels = Painted(blend);
        var outside = BackgroundReachedFromTheEdge(pixels);
        var drawn = 0;
        var enclosed = 0;
        var farSide = 0;
        for (var pixel = 0; pixel < Side * Side; pixel++)
        {
            if (Shows(pixels, pixel, FarSide))
            {
                farSide++;
            }

            if (!Shows(pixels, pixel, Space))
            {
                drawn++;
            }
            else if (!outside[pixel])
            {
                enclosed++;
            }
        }

        Assert.Multiple(() =>
        {
            Assert.That(farSide, Is.Zero, "pixels showing the far side of the planet");
            Assert.That(enclosed, Is.Zero, "pixels of background the planet encloses");

            // The planet really covers the picture these were counted over: one drawn too small, or not at
            // all, would have nothing behind it to find either.
            Assert.That(drawn, Is.GreaterThan(Side * Side / 4), "pixels the planet covers");
        });
    }

    // Every cell's colour and height: the cells the planet shows are raised one in two, so most neighbours
    // stand at different heights, and the cells behind carry the far side's colour. The later set raises the
    // same cells further and lifts the rest a little, so halfway between the two sets neighbouring cells
    // still stand apart rather than meeting in the middle.
    private static CellRecord[] Records(HexPlanet planet, float raised, float flat)
    {
        var records = new CellRecord[planet.Cells];
        for (var cell = 0; cell < records.Length; cell++)
        {
            var colour = planet.CellCentres[cell].Z < 0f ? NearSide : FarSide;
            records[cell] = new CellRecord(colour, cell % 2 == 0 ? raised : flat, 0f);
        }

        return records;
    }

    // Back along the world's -z axis, looking at the planet's middle, which puts the near side towards the
    // camera and the cells the far side's colour marks behind it.
    private static PerspectiveCamera Looking =>
        new(new Vector3(0, 0, -CameraRadii), Vector3.Zero, Vector3.UnitY, FieldOfView, 0.5f, 10f);

    private static bool Shows(byte[] pixels, int pixel, Rgba colour)
    {
        var at = pixel * 4;
        return pixels[at] == colour.Red && pixels[at + 1] == colour.Green && pixels[at + 2] == colour.Blue;
    }

    // Which background pixels the picture's edge can be walked to over background alone: the space around the
    // planet, however ragged raised cells leave its outline. Every other background pixel is one the planet
    // has closed around, which is what a slit between two of its cells leaves.
    private static bool[] BackgroundReachedFromTheEdge(byte[] pixels)
    {
        var reached = new bool[Side * Side];
        var walking = new Stack<int>();
        for (var pixel = 0; pixel < Side * Side; pixel++)
        {
            var atTheEdge = pixel < Side
                || pixel >= (Side - 1) * Side
                || pixel % Side == 0
                || pixel % Side == Side - 1;
            if (atTheEdge && Shows(pixels, pixel, Space))
            {
                reached[pixel] = true;
                walking.Push(pixel);
            }
        }

        while (walking.Count > 0)
        {
            var pixel = walking.Pop();
            var row = pixel / Side;
            var column = pixel % Side;
            Reach(pixels, reached, walking, row - 1, column);
            Reach(pixels, reached, walking, row + 1, column);
            Reach(pixels, reached, walking, row, column - 1);
            Reach(pixels, reached, walking, row, column + 1);
        }

        return reached;
    }

    private static void Reach(byte[] pixels, bool[] reached, Stack<int> walking, int row, int column)
    {
        if (row < 0 || row >= Side || column < 0 || column >= Side)
        {
            return;
        }

        var pixel = (row * Side) + column;
        if (reached[pixel] || !Shows(pixels, pixel, Space))
        {
            return;
        }

        reached[pixel] = true;
        walking.Push(pixel);
    }

    private byte[] Painted(float blend)
    {
        _renderer.BeginFrame(_target, Space, 1);
        _renderer.UseCamera(RenderPass.Scene, Looking);
        _renderer.UseLight(RenderPass.Scene, AmbientAlone);
        _renderer.DrawMesh(
            _mesh,
            MeshMaterial.Lit(Unshaded, opacity: 1),
            Matrix4x4.Identity,
            Unshaded,
            cells: _atRest,
            blendedWith: _later,
            blend: blend);
        _renderer.EndFrame();
        _renderer.WaitForSubmittedFrames();
        var pixels = new byte[Side * Side * 4];
        _target.ReadPixels(pixels);
        return pixels;
    }
}
