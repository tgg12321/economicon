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
/// <para>
/// Two measured shapes, which differ only in where the records are prepared. On the frame
/// (<c>preparedOffTheFrame: false</c>) the frame itself writes a record for every cell and hands the set to
/// <see cref="CellRecords.Replace"/>, which checks and packs every one of them there too. Off the frame, the
/// shape a game runs, a thread of the scene's own writes the next set while the planet turns and the frame
/// only hands the finished set over (<see cref="CellRecords.ReplaceOffTheFrame"/>), so nothing the frame does
/// grows with the number of cells (goal.md, *Done when*).
/// </para>
/// </summary>
public sealed partial class PlanetLoad : IDisposable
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

    // What the two per-cell stretches of the on-the-frame shape's frame are recorded under, so a captured
    // hitch says how much of a slow frame the caller spent writing a record for every cell and how much the
    // engine spent checking and packing them (goal.md, *Why*). Both run inside the pass's own frame zone
    // (FramePass).
    private const string FillZone = "planet:fill";
    private const string ReplaceZone = "planet:replace";

    // What the off-the-frame shape's frame is recorded under instead: the hand-over alone, which is the whole
    // of what that frame does about the records. A capture of that shape holding a fill or a pack would mean
    // the per-cell work never left the frame at all.
    private const string HandOverZone = "planet:hand-over";

    // What the thread writing the next set of records is called, so a profiler and a captured thread id name
    // it rather than leaving a scene's own work looking like the pool's.
    private const string RecordWork = "Mercator planet records";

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
    // middle. Writing a replacement multiplies the rise by the swell and writes the pair into it.
    private readonly Rgba[] _colours;
    private readonly float[] _rise;

    // The thread writing the next set of records, in the off-the-frame shape only; null on the frame.
    private readonly SceneWorkThread? _prepare;

    // The two sets of records the shapes hand over. On the frame both names hold the one array the scene
    // fills and hands over. Off the frame they are two, because the engine goes on reading the set it was
    // handed until it has its own packed copy, so the next set has to be written somewhere else
    // (CellRecords.ReplaceOffTheFrame): the frame swaps the names over as it hands one set to the engine and
    // sets the other thread writing the one after it.
    private CellRecord[] _written;
    private CellRecord[] _beingWritten;

    private FrameReport? _last;
    private FramePass? _pass;
    private long _replacements;

    // The frame the next set of records is written for, which is what moves its swell. Written by the frame
    // before it wakes the thread that writes the set, and read by that thread.
    private long _writeForFrame;

    /// <summary>
    /// Raises the measured planet with its records prepared on the frame, its shape and first records already
    /// on the GPU.
    /// </summary>
    public PlanetLoad() : this(Frequency) { }

    /// <summary>
    /// Raises the measured planet in whichever of the two shapes <paramref name="preparedOffTheFrame"/> names:
    /// off the frame, a thread of the scene's own writes each set of records.
    /// </summary>
    public PlanetLoad(bool preparedOffTheFrame) : this(Frequency, preparedOffTheFrame) { }

    /// <summary>
    /// Raises a planet of <paramref name="frequency"/> subdivisions a side, for a test that cannot afford the
    /// measured one.
    /// </summary>
    /// <exception cref="PlatformException">SDL could not make the device, the target or the buffers.</exception>
    internal PlanetLoad(int frequency, bool preparedOffTheFrame = false)
    {
        // Before the App: a planet nothing can draw is refused with no GPU device made and SDL never started.
        _planet = new HexPlanet(frequency);
        _colours = new Rgba[_planet.Cells];
        _rise = new float[_planet.Cells];
        _written = new CellRecord[_planet.Cells];
        _beingWritten = preparedOffTheFrame ? new CellRecord[_planet.Cells] : _written;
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
            this.WriteTheRecords(_written, 0);
            _records = _renderer.CreateCellRecords(_written);
            _replacements++;
            this.CarryTheShapeToTheGpu();
            if (preparedOffTheFrame)
            {
                // Started last, and the first set asked for and waited for here, so the first measured frame
                // finds a set ready and hands it over as every frame after it does.
                _prepare = new SceneWorkThread(RecordWork, this.WriteTheNextRecords);
                _prepare.Wake();
                _prepare.WaitForThePassAskedFor();
            }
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

    // Says the shape apart from the budget's own numbers: how many of the last set's records the thread that
    // draws checked and packed itself, which is 0 for the shape a game runs and every record for the shape
    // that prepares on the frame. A reader of the bench report alone can then tell the two apart
    // (CellRecords.RecordsCheckedOnTheFrameThread).
    internal string Produced => FormattableString.Invariant(
        $"{_planet.Cells} cells and {_planet.Indices / 3} triangles over {FramesRun} frames, {_replacements} full replacements of {this.RecordBytes} bytes, {_records.RecordsCheckedOnTheFrameThread} records checked on the thread that draws, on {_app.GpuBackend}, {_app.GpuDevice}");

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
        _renderer.BytesTheUploadThreadAllocated
        + _renderer.BytesPackingRecordsAllocated
        + (_prepare?.BytesAllocated ?? 0);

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
    /// Hands a replacement of every record over whenever the last one has arrived, turns the planet and
    /// submits the frame. Nothing here allocates.
    /// </summary>
    /// <exception cref="InvalidOperationException">
    /// The frame did not draw the planet, or a hand-over was refused, which would leave the planet drawing
    /// the set it already holds while the scene went on reporting healthy frames.
    /// </exception>
    public void RunTick()
    {
        if (!_records.IsReplacing)
        {
            if (_prepare is null)
            {
                this.FillAndReplaceOnThisFrame();
            }
            else if (_prepare.PassFinished)
            {
                this.HandTheWrittenRecordsOver();
            }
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

        // A hand-over prepared off the frame is refused where there is no call to throw out of, so the reason
        // lands on the set instead (CellRecords.Refusal). A measured run whose records stopped changing is
        // not the scene the budget is about, so it ends here rather than reporting a healthy frame.
        if (_records.Refusal is { } refused)
        {
            throw new InvalidOperationException(refused);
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
        // Before the records it writes into and before the renderer: a pass still running would write into an
        // array a hand-over is reading, and a scene raised but never drawn has no thread to stop.
        _prepare?.Dispose();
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
