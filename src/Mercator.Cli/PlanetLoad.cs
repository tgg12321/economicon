// SPDX-License-Identifier: AGPL-3.0-only

using System.Numerics;
using Mercator.Core;
using Mercator.Platform;
using Mercator.Render;
using Microsoft.Extensions.Logging;

namespace Mercator.Cli;

/// <summary>
/// A lit hex planet turning under one sun while a full set of per-cell records is replaced over and over: the
/// shape is carried to the GPU once, before the first measured frame, and nothing but the records moves after
/// that (goal.md, *Performance*). The benchmark uses 400,002 cells.
/// </summary>
public sealed class PlanetLoad : IDisposable
{
    /// <summary>How wide the planet's own target is, in pixels: the frame budget's own width.</summary>
    public const int SceneWidth = 2_560;

    /// <summary>How tall it is, in pixels.</summary>
    public const int SceneHeight = 1_440;

    /// <summary>
    /// How many times an icosahedron's side is subdivided for the measured scene: 10 x 200 x 200 + 2 is the
    /// 400,002 cells the goal states its budget at.
    /// </summary>
    public const int Frequency = 200;

    // How far back the camera stands, in planet radii, and how much of the world it takes in: the planet then
    // fills about seven eighths of the picture's height, so the frame pays for the fill a planet view costs.
    private const float CameraRadii = 3f;
    private const float FieldOfView = float.Pi / 4f;

    // The land's height over the sea, in planet radii, and how much of it the swell takes away and back. A
    // cell is about 0.006 radii across at the measured frequency, so this is a rise of about two cells: relief
    // the picture shows at the limb without the cells standing apart like towers.
    private const float LandOverSea = 0.0125f;
    private const float Swell = 0.2f;

    // How many frames the swell and the turn each take. The swell is what makes every replacement a different
    // set of records, and the turn is what carries the land through the terminator.
    private const int SwellFrames = 64;
    private const int TurnFrames = 1_024;

    // What the two per-cell stretches of this scene's frame are recorded under, so a captured hitch says how
    // much of a slow frame the caller spent writing a record for every cell and how much the engine spent
    // checking and packing them (goal.md, *Why*). Both run inside the pass's own frame zone (FramePass).
    private const string FillZone = "planet:fill";
    private const string ReplaceZone = "planet:replace";

    private static readonly Rgba Space = new(6, 8, 14, 255);
    private static readonly Rgba Unshaded = new(255, 255, 255, 255);

    private readonly App _app;
    private readonly JsonLinesLog _log;
    private readonly Renderer _renderer;
    private readonly OffscreenTarget _target;
    private readonly HexPlanet _planet;
    private readonly Mesh _mesh;
    private readonly CellRecords _records;

    // The surface the records describe, made once: each cell's colour and how far it rises at the swell's
    // middle. A frame multiplies the rise by the swell and writes the pair into the replacement it arms.
    private readonly Rgba[] _colours;
    private readonly float[] _rise;
    private readonly CellRecord[] _replacement;

    private FrameReport? _last;
    private FramePass? _pass;
    private long _replacements;

    /// <summary>Raises the measured planet, with its shape and first records already on the GPU.</summary>
    public PlanetLoad() : this(Frequency) { }

    /// <summary>
    /// Raises a planet of <paramref name="frequency"/> subdivisions a side, for a test that cannot afford the
    /// measured one.
    /// </summary>
    /// <exception cref="PlatformException">SDL could not make the device, the target or the buffers.</exception>
    internal PlanetLoad(int frequency)
    {
        // Before the App: a planet nothing can draw is refused with no GPU device made and SDL never started.
        _planet = new HexPlanet(frequency);
        _colours = new Rgba[_planet.Cells];
        _rise = new float[_planet.Cells];
        _replacement = new CellRecord[_planet.Cells];
        LayOutTheSurface();
        _app = new App();
        try
        {
            _log = new JsonLinesLog(Stream.Null, world: 0, LogLevel.Information);

            // The frames in flight a game ships with, and an allowance that carries a whole set of records in
            // one frame: a replacement then waits only for the frame carrying it to retire, which is what
            // paces the scene at a full set every five frames or so (progress.md, T8).
            _renderer = new Renderer(
                _app,
                new RendererSettings(
                    RendererSettings.DefaultFramesInFlight,
                    16,
                    Math.Max(RendererSettings.DefaultUploadBytesPerFrame, this.RecordBytes))
                {
                    MeshInstancesPerFrame = 1,
                },
                _log);
            _target = _renderer.CreateOffscreenTarget(SceneWidth, SceneHeight);
            _mesh = _renderer.CreateMesh(_planet.Vertices, _planet.Indices, _planet.Cells);
            this.FillTheReplacement(0);
            _records = _renderer.CreateCellRecords(_replacement);
            _replacements++;
            this.CarryTheShapeToTheGpu();
        }
        catch
        {
            this.Dispose();
            throw;
        }
    }

    /// <summary>Submitted scene frames, excluding the ones that carried the shape.</summary>
    public long FramesRun { get; private set; }

    /// <summary>How many cells the planet's surface holds, which is how many records a replacement carries.</summary>
    public int Cells => _planet.Cells;

    /// <summary>Full sets of records this scene has handed the GPU, the first one included.</summary>
    public long Replacements => _replacements;

    /// <summary>How many bytes of records one full replacement carries.</summary>
    internal int RecordBytes => _planet.Cells * CellRecords.BytesPerCell;

    internal string Produced => FormattableString.Invariant(
        $"{_planet.Cells} cells and {_planet.Indices / 3} triangles over {FramesRun} frames, {_replacements} full replacements of {this.RecordBytes} bytes, on {_app.GpuBackend}, {_app.GpuDevice}");

    internal string LastFrameJson => _last?.ToJson() ?? "null";

    /// <summary>
    /// What the pass was measured under beyond the machine, which its baseline is stored under: the backend
    /// the frames were really drawn on, the size of the frame and the frames it left in flight. All three
    /// move the planet's numbers, the frames in flight most of all, because they are what paces the
    /// replacements (progress.md, T8).
    /// </summary>
    internal string MeasuredUnder() =>
        DrawnUnder.Line(_app.GpuBackend, SceneWidth, SceneHeight, RendererSettings.DefaultFramesInFlight);

    /// <summary>
    /// What the scene allocated away from the thread that draws, which a measurement counts beside the frame
    /// thread's own bytes: the upload thread carrying records, and the threads of the pool that check and
    /// pack a hand-over of them (<see cref="CellRecords.ReplaceOffTheFrame"/>). Work pushed off the frame is
    /// still work the scene does, so a scene that prepared its records elsewhere must still read zero.
    /// </summary>
    internal long BytesAllocatedOffTheFrame =>
        _renderer.BytesTheUploadThreadAllocated + _renderer.BytesPackingRecordsAllocated;

    /// <summary>
    /// The pass driving the scene, once <see cref="FrameTick"/> has bound one: whose profiler the scene's own
    /// zones are opened in, and whose capture holds them for the frames that went over its threshold.
    /// </summary>
    internal FramePass? Frames => _pass;

    internal Action<long> FrameTick(TimeProvider time)
    {
        _pass = FramePass.Bind(this.RunTick, () => _last!, _renderer, time);
        return _pass.Tick;
    }

    /// <summary>
    /// Arms a replacement of every record whenever the last one has arrived, turns the planet and submits the
    /// frame. Nothing here allocates.
    /// </summary>
    /// <exception cref="InvalidOperationException">The frame did not draw the planet.</exception>
    public void RunTick()
    {
        if (!_records.IsReplacing)
        {
            using (this.OpenZone(FillZone))
            {
                this.FillTheReplacement(FramesRun);
            }

            using (this.OpenZone(ReplaceZone))
            {
                _records.Replace(_replacement);
            }

            _replacements++;
        }

        _renderer.BeginFrame(_target, Space, 1);
        _renderer.UseCamera(RenderPass.Scene, Looking);
        _renderer.UseLight(RenderPass.Scene, Sunlight);
        _renderer.DrawMesh(
            _mesh, MeshMaterial.Lit(Unshaded, opacity: 1), Turned(FramesRun), Unshaded, cells: _records);
        _last = _renderer.EndFrame();
        if (_last.MeshInstancesDrawn != 1)
        {
            throw new InvalidOperationException("The frame did not draw the planet.");
        }

        FramesRun++;
    }

    /// <summary>Writes the latest frame's picture to <paramref name="path"/> and answers the path.</summary>
    internal string SavePicture(string path)
    {
        using var pictures = new PictureWrites();
        pictures.Save(_target, path);
        pictures.WaitForEveryPicture();
        return path;
    }

    /// <summary>Reads the latest frame's picture back, four bytes a pixel, for a test that checks it.</summary>
    internal void ReadThePicture(Span<byte> pixels)
    {
        _renderer.WaitForSubmittedFrames();
        _target.ReadPixels(pixels);
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        this.DrainTheRecords();
        _records?.Dispose();
        _mesh?.Dispose();
        _target?.Dispose();
        _renderer?.Dispose();
        _log?.Dispose();
        _app.Dispose();
    }

    // A replacement is carried by a frame and arrives as that frame retires, so a scene thrown away with one
    // still on its way submits empty frames until it has landed: the renderer refuses to release a set of
    // records it is still writing to.
    private void DrainTheRecords()
    {
        while (_target is not null && _records is { IsReplacing: true })
        {
            _renderer.BeginFrame(_target, Space, 1);
            _renderer.EndFrame();
            _renderer.WaitForSubmittedFrames();
        }
    }

    // Back from the planet along the world's -z axis, looking at its middle.
    private static PerspectiveCamera Looking =>
        new(new Vector3(0, 0, -CameraRadii), Vector3.Zero, Vector3.UnitY, FieldOfView, 0.5f, 10f);

    // One sun over the camera's left shoulder, so the picture holds a day side, a night side and the
    // terminator between them, and an ambient light the night side is read by.
    private static SceneLight Sunlight => new(
        Vector3.Normalize(new Vector3(-0.78f, 0.34f, -0.52f)), new Rgba(255, 248, 230, 255), new Rgba(26, 30, 46, 255));

    private static Matrix4x4 Turned(long frame) =>
        Matrix4x4.CreateRotationY(frame % TurnFrames * (2f * float.Pi / TurnFrames));

    // Which cells are land and what colour each cell is, from the cell's own direction alone: three waves
    // across the sphere and three finer ones over them, which break the land into continents, coasts and
    // islands without the surface repeating. Nothing about the pattern is the game's; it is a shape to
    // measure the frame over and to look at.
    private void LayOutTheSurface()
    {
        for (var cell = 0; cell < _planet.Cells; cell++)
        {
            var at = _planet.CellCentres[cell];
            var ground = MathF.Sin((3f * at.X) + 1.3f)
                + MathF.Sin((2.7f * at.Y) - 0.6f)
                + MathF.Sin((2.2f * at.Z) + 2.1f)
                + (0.7f * MathF.Sin((6.1f * at.X) - (4.3f * at.Z) + 0.9f))
                + (0.5f * MathF.Sin((9.7f * at.Y) + (5.3f * at.X) - 2.4f))
                + (0.4f * MathF.Sin(17f * at.X * at.Y * at.Z));
            if (ground > 0f)
            {
                _rise[cell] = LandOverSea;

                // Greener the higher the ground stands, which gives the continents an inside and a coast.
                var green = (byte)(110 + (40 * MathF.Min(ground, 1f)));
                _colours[cell] = new Rgba(70, green, 60, 255);
            }
            else
            {
                _colours[cell] = new Rgba(14, 42, 96, 255);
            }
        }
    }

    // The records as they stand on this frame: every cell's colour, and its land raised by the swell, which
    // makes each replacement a set the GPU has not held before. Writes into the one array the scene owns.
    private void FillTheReplacement(long frame)
    {
        var swell = 1f + (Swell * MathF.Sin(frame % SwellFrames * (2f * float.Pi / SwellFrames)));
        for (var cell = 0; cell < _replacement.Length; cell++)
        {
            _replacement[cell] = new CellRecord(_colours[cell], _rise[cell] * swell, 0f);
        }
    }

    // A scene no measuring pass drives - a test calling RunTick itself - records nothing: the zone holds no
    // ring, so neither opening nor closing it reads the clock (Mercator.Core.Zone).
    private Zone OpenZone(string name) => _pass is null ? default : _pass.Zones.OpenZone(name);

    // The shape and the first records, carried over frames of their own before the first measured one: a mesh
    // or a record set that has not arrived is skipped, so a measured frame would draw nothing.
    private void CarryTheShapeToTheGpu()
    {
        var shape = _mesh.UpdateAsync(
            _planet.Positions, _planet.Normals, _planet.Uvs, _planet.Triangles, _planet.CellNumbers);
        while (!_mesh.IsReady || !_records.IsReady)
        {
            if (shape.IsCompleted)
            {
                shape.GetAwaiter().GetResult();
            }

            _renderer.BeginFrame(_target, Space, 1);
            _renderer.EndFrame();
            _renderer.WaitForSubmittedFrames();
        }

        shape.GetAwaiter().GetResult();
    }
}
