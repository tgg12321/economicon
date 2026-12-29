// SPDX-License-Identifier: AGPL-3.0-only

using System.Numerics;
using Mercator.Core;
using Mercator.Platform;
using Mercator.Render;

namespace TestMod.Presentation;

/// <summary>
/// The stand-in presentation mod's tower: four walls cut from one generated mesh, each wall one cell of a
/// record set, shaded by a sun and an ambient light the mod hands the pass. The footprint is a square turned
/// a half-quarter, so the camera sees two walls side by side at different angles to the sun: one picture
/// holds a lit side and a dark side. Nothing here reaches past the engine's public render API, which is the
/// path the engine's own code takes.
/// </summary>
public sealed partial class WidgetTower : IDisposable
{
    /// <summary>The side of the square picture the tower is painted into, in pixels.</summary>
    public const int Side = 64;

    /// <summary>How many walls the tower has, which is how many cells its records hold.</summary>
    public const int Walls = 4;

    /// <summary>The wall the camera sees on the left of the picture.</summary>
    public const int WallOnTheLeft = 3;

    /// <summary>The wall the camera sees on the right of the picture.</summary>
    public const int WallOnTheRight = 0;

    // Half the width of the tower's footprint. Its near edge then stands 2 world units from the camera and
    // its left and right corners 4, which at a quarter-turn field of view puts the two walls facing the
    // camera across the middle half of the picture.
    private const float HalfFootprint = 2f;

    // Half the tower's height. Tall enough that both walls facing the camera cover every row of the picture.
    private const float HalfHeight = 20f;

    private const float QuarterTurn = float.Pi / 2f;

    private readonly Renderer _renderer;
    private readonly OffscreenTarget _front;
    private readonly Mesh _mesh;
    private readonly CellRecords _records;

    /// <summary>
    /// Raises the tower on the GPU device <paramref name="app"/> owns, with <paramref name="walls"/> as the
    /// first record of each of its walls. The mesh and the records are on their way to the GPU when this
    /// returns: paint frames until <see cref="IsReady"/>.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">A record for each wall was not given.</exception>
    public WidgetTower(App app, JsonLinesLog log, ReadOnlySpan<CellRecord> walls)
    {
        ArgumentOutOfRangeException.ThrowIfNotEqual(walls.Length, Walls, nameof(walls));
        _renderer = new Renderer(
            app,
            new RendererSettings(FramesInFlight: 1, SpritesPerFrame: 1, RendererSettings.DefaultUploadBytesPerFrame),
            log);
        _front = _renderer.CreateOffscreenTarget(Side, Side);
        _mesh = _renderer.CreateMesh(Walls * 4, Walls * 6, maxCells: Walls);
        var (corners, normals, cells, triangles) = Cut();
        _mesh.UpdateAsync(corners, normals, new Vector2[Walls * 4], triangles, cells).GetAwaiter().GetResult();
        _records = _renderer.CreateCellRecords(walls);
    }

    /// <summary>What the picture is painted over where the tower does not stand.</summary>
    public static Rgba Background => new(32, 64, 128, 255);

    /// <summary>Whether the mesh and the first set of records have both reached the GPU.</summary>
    public bool IsReady => _mesh.IsReady && _records.IsReady;

    /// <summary>Whether a set of colours handed to <see cref="Recolour"/> is still on its way.</summary>
    public bool IsRecolouring => _records.IsReplacing;

    /// <summary>
    /// Paints the tower under <paramref name="light"/> and reads its pixels back. A wall whose record has
    /// not arrived shows the record it held before, never half of each.
    /// </summary>
    public FrameReport Paint(in SceneLight light, Span<byte> pixels)
    {
        _renderer.BeginFrame(_front, Background, clears: 1);
        _renderer.UseCamera(RenderPass.Scene, Looking);
        _renderer.UseLight(RenderPass.Scene, light);
        _renderer.DrawMesh(
            _mesh,
            MeshMaterial.Lit(Opaque, opacity: 1),
            Matrix4x4.Identity,
            Opaque,
            cells: _records);
        var report = _renderer.EndFrame();

        // Retiring the frame is what lets a replacement's last chunk arrive, so painting alone carries one
        // through. The read back below waits for the GPU anyway, so this costs the frame nothing.
        _renderer.WaitForSubmittedFrames();
        _front.ReadPixels(pixels);
        return report;
    }

    /// <summary>
    /// Hands the walls a new record each, which later frames carry to the GPU without the mesh being sent
    /// again.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">A record for each wall was not given.</exception>
    public void Recolour(ReadOnlySpan<CellRecord> walls)
    {
        ArgumentOutOfRangeException.ThrowIfNotEqual(walls.Length, Walls, nameof(walls));
        _records.Replace(walls);
    }

    /// <summary>Takes the tower down.</summary>
    public void Dispose()
    {
        _records.Dispose();
        _mesh.Dispose();
        _front.Dispose();
        _renderer.Dispose();
    }

    // The material's and the instance's own colours, so what a wall shows is its cell's record alone.
    private static Rgba Opaque => new(255, 255, 255, 255);

    // Back from the tower along the world's -z axis, looking at its middle.
    private static PerspectiveCamera Looking =>
        new(new Vector3(0, 0, -2f - HalfFootprint), Vector3.Zero, Vector3.UnitY, QuarterTurn, 0.2f, 100f);

    // Cuts the four walls out of the footprint: each wall a rectangle of its own four corners, carrying the
    // outward normal of the footprint's edge it stands on and its own cell number.
    private static (Vector3[] Corners, Vector3[] Normals, uint[] Cells, uint[] Triangles) Cut()
    {
        // The footprint's corners, from the one nearest the camera and round. Wall i joins corner i to the
        // next, so the wall the camera sees on its right is the first and the one on its left is the last.
        Vector3[] footprint =
        [
            new(0, 0, -HalfFootprint),
            new(HalfFootprint, 0, 0),
            new(0, 0, HalfFootprint),
            new(-HalfFootprint, 0, 0),
        ];
        var corners = new Vector3[Walls * 4];
        var normals = new Vector3[Walls * 4];
        var cells = new uint[Walls * 4];
        var triangles = new uint[Walls * 6];
        for (var wall = 0; wall < Walls; wall++)
        {
            var start = footprint[wall];
            var end = footprint[(wall + 1) % Walls];

            // The footprint is centred on the world's origin, so the middle of an edge points out of it.
            var normal = Vector3.Normalize((start + end) / 2f);
            var corner = wall * 4;
            corners[corner] = start with { Y = -HalfHeight };
            corners[corner + 1] = end with { Y = -HalfHeight };
            corners[corner + 2] = end with { Y = HalfHeight };
            corners[corner + 3] = start with { Y = HalfHeight };
            for (var at = corner; at < corner + 4; at++)
            {
                normals[at] = normal;
                cells[at] = (uint)wall;
            }

            var triangle = wall * 6;
            triangles[triangle] = (uint)corner;
            triangles[triangle + 1] = (uint)(corner + 1);
            triangles[triangle + 2] = (uint)(corner + 2);
            triangles[triangle + 3] = (uint)corner;
            triangles[triangle + 4] = (uint)(corner + 2);
            triangles[triangle + 5] = (uint)(corner + 3);
        }

        return (corners, normals, cells, triangles);
    }
}
