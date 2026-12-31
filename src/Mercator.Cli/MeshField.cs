// SPDX-License-Identifier: AGPL-3.0-only

using System.Numerics;
using System.Runtime.InteropServices;
using Mercator.Render;

namespace Mercator.Cli;

/// <summary>
/// The moving field of curved tiles the drawn benchmarks measure: one mesh of 1,000 triangles drawn as an
/// instance per tile over four materials, every transform changed each frame, with the horizon line and the
/// selection brackets that go with it. It owns the geometry, the mesh and the line texture and draws through
/// <see cref="IRenderer"/> alone, so the same field is the whole of <see cref="MeshLoad"/>'s scene and one
/// part of the combined <c>frame-load</c> frame (work/m4-frame-bench/goal.md, <c>frame-load</c>).
/// </summary>
/// <remarks>
/// The tiles and the geometry are laid out when the field is, before any GPU device exists. The mesh and the
/// texture are made when a renderer first offers itself (<see cref="Prepare"/>), because that is the earliest
/// a host hands one over, and the geometry goes to the GPU on the renderer's own thread: a frame drawn before
/// it arrives skips the instances, so a caller waits for <see cref="Ready"/> before it measures.
/// </remarks>
internal sealed class MeshField : IDisposable
{
    /// <summary>The columns and rows of one tile's own mesh: 25 by 20 quads is 1,000 triangles.</summary>
    internal const int Across = 25;

    /// <inheritdoc cref="Across"/>
    internal const int Down = 20;

    /// <summary>The materials the tiles are drawn with, which is also the field's draw calls a frame.</summary>
    internal const int MaterialCount = 4;

    private const int Vertices = (Across + 1) * (Down + 1);
    private const int Indices = Across * Down * 6;

    // The pixels one column and one row of tiles cover, from the shape goal.md's budget was measured at: 100
    // by 100 tiles is exactly the 2,560 by 1,440 target the acceptance draws into.
    private const int PixelsAColumn = 128;
    private const int PixelsARow = 72;
    private const int TilesAStep = 5;

    // The fewest tiles the field has on a side: four, so its four-colour key is on it at any size.
    private const int FewestTiles = 4;

    private static readonly Rgba White = new(255, 255, 255, 255);

    private readonly Tile[] _tiles;
    private readonly MeshMaterial[] _materials =
    [
        new(new Rgba(62, 162, 233, 255)),
        new(new Rgba(56, 237, 197, 255)),
        new(new Rgba(255, 205, 89, 255)),
        new(new Rgba(255, 102, 86, 255)),
    ];

    private readonly Vector3[] _positions = new Vector3[Vertices];
    private readonly Vector3[] _normals = new Vector3[Vertices];
    private readonly Vector2[] _uv = new Vector2[Vertices];
    private readonly uint[] _indices = new uint[Indices];

    private Mesh? _mesh;
    private Texture? _stripe;
    private Task? _geometry;

    /// <summary>
    /// A field laid out over a <paramref name="width"/> by <paramref name="height"/> target: as many tiles
    /// as cover it, which is the shape the combined frame draws beside content sized in pixels.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">A target too small for four tiles on a side.</exception>
    internal static MeshField OverPixels(int width, int height) =>
        new(ColumnsOver(width), RowsOver(height));

    /// <summary>How many instances a field laid out over that target draws, one a tile.</summary>
    /// <exception cref="ArgumentOutOfRangeException">A target too small for four tiles on a side.</exception>
    internal static int InstancesOver(int width, int height)
    {
        var columns = ColumnsOver(width);
        var rows = RowsOver(height);
        if (columns < FewestTiles || rows < FewestTiles)
        {
            throw new ArgumentOutOfRangeException(
                nameof(width),
                $"{width} by {height}",
                $"A tile of this field is {PixelsAColumn / TilesAStep} by {PixelsARow / TilesAStep} pixels "
                + $"and the field is never fewer than {FewestTiles} of them on a side, so the target has to "
                + "be larger than that.");
        }

        return checked(columns * rows);
    }

    /// <summary>
    /// A field of <paramref name="columns"/> by <paramref name="rows"/> tiles. No GPU resource is made here.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">Fewer than four columns or four rows.</exception>
    internal MeshField(int columns, int rows)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(columns, FewestTiles);
        ArgumentOutOfRangeException.ThrowIfLessThan(rows, FewestTiles);
        this.Width = checked(columns * PixelsAColumn / TilesAStep);
        this.Height = checked(rows * PixelsARow / TilesAStep);
        this.Centre = new Vector2(this.Width, this.Height) / 2;
        _tiles = Layout(columns, rows);
        LayOutTheGeometry(_positions, _uv, _indices);
    }

    /// <summary>How wide the field's own target is, in pixels.</summary>
    internal int Width { get; }

    /// <summary>How tall the field's own target is, in pixels.</summary>
    internal int Height { get; }

    /// <summary>The middle of the field, where the horizon and the brackets are placed.</summary>
    internal Vector2 Centre { get; }

    /// <summary>How many mesh instances one frame of the field draws, one a tile.</summary>
    internal int Instances => _tiles.Length;

    /// <summary>
    /// The mesh every instance is drawn from, for a caller that replaces its geometry while frames draw.
    /// </summary>
    /// <exception cref="InvalidOperationException">No renderer has been offered yet.</exception>
    internal Mesh Mesh =>
        _mesh ?? throw new InvalidOperationException("The mesh field has not been given a renderer yet.");

    /// <summary>The vertex positions the mesh was filled from, which a replacement is measured against.</summary>
    internal Vector3[] VertexPositions => _positions;

    /// <inheritdoc cref="VertexPositions"/>
    internal Vector2[] TexelCoordinates => _uv;

    /// <inheritdoc cref="VertexPositions"/>
    internal uint[] TriangleIndices => _indices;

    /// <summary>The first of the field's materials, which a caller draws its own instances with.</summary>
    internal MeshMaterial FirstMaterial => _materials[0];

    /// <summary>
    /// Whether the geometry and the line texture have reached the GPU. An instance of a mesh that has not
    /// arrived is skipped and counted, so a pass that measured before this holds would draw less than the
    /// field says.
    /// </summary>
    internal bool Ready =>
        _mesh is { IsReady: true } && _stripe is { IsReady: true } && _geometry is { IsCompleted: true };

    /// <summary>
    /// Whether the renderer is still carrying the field's geometry to the GPU, the first time or any later
    /// one. It refuses to release a mesh it is writing to, so a caller that throws the field away this early
    /// draws frames until this clears. A replacement leaves the earlier version drawable, so
    /// <see cref="Ready"/> alone says nothing about one: the measured window of the combined scene replaces
    /// this mesh while it draws (<see cref="UploadRun"/>), and a pass cut short there would otherwise release
    /// a mesh the renderer is still writing to.
    /// </summary>
    internal bool Pending => _mesh is not null && (!this.Ready || _mesh.IsPending);

    /// <summary>
    /// Makes the field's mesh and line texture on <paramref name="renderer"/>, once, and asks for the
    /// geometry to be carried to the GPU. Neither call waits: a host hands a renderer over inside a frame
    /// alone, so a view calls this on the frame it first draws.
    /// </summary>
    internal void Prepare(IRenderer renderer)
    {
        ArgumentNullException.ThrowIfNull(renderer);
        if (_mesh is not null)
        {
            return;
        }

        _mesh = renderer.CreateMesh(Vertices, Indices);
        _stripe = renderer.CreateTexture(1, 1, new byte[] { 255, 255, 255, 255 });
        SendTheGeometry();
    }

    /// <summary>
    /// Asks for the field's geometry to be carried to the GPU, the first time or in place of the version there.
    /// Frames drawn until <see cref="Pending"/> clears carry it, and nothing here waits for them.
    /// </summary>
    internal void SendTheGeometry() =>
        _geometry = this.Mesh.UpdateAsync(_positions, _normals, _uv, _indices);

    /// <summary>
    /// Throws whatever the geometry's upload threw, once it has finished. A mesh the renderer refused would
    /// otherwise be lost as one that merely never arrives.
    /// </summary>
    internal void ThrowIfTheGeometryFailed()
    {
        if (_geometry is { IsCompleted: true } upload)
        {
            upload.GetAwaiter().GetResult();
        }
    }

    /// <summary>
    /// Draws every tile as its own instance of the one mesh, turned by the frame's own phase so each
    /// transform differs from the frame before, and the horizon line under them. The caller gives the scene
    /// pass its camera; nothing here allocates.
    /// </summary>
    internal void DrawTheTiles(IRenderer renderer, long frame)
    {
        var phase = frame % 360 * (MathF.PI / 180);
        var (sine, cosine) = MathF.SinCos(phase);
        foreach (ref readonly var tile in _tiles.AsSpan())
        {
            var sin = (sine * tile.Cos) + (cosine * tile.Sin);
            var cos = (cosine * tile.Cos) - (sine * tile.Sin);
            var transform = new Matrix4x4(
                tile.Length * cos, tile.Length * sin, 0, 0,
                -tile.Width * sin, tile.Width * cos, 0, 0,
                0, 0, 1, 0,
                tile.X, tile.Y, tile.Depth, 1);
            renderer.DrawMesh(this.Mesh, _materials[tile.Material], transform, White);
        }

        // At depth .5, this line disappears behind nearer opaque tiles. The brackets stay on top.
        renderer.DrawSprite(RenderPass.Scene, _stripe!, default,
            new Sprite(new Vector2(0, this.Centre.Y - 1), new Vector2(this.Centre.X * 2, 2),
                new TexelRect(0, 0, 1, 1), White));
    }

    /// <summary>
    /// Draws the selection brackets over the tiles, in the pass overlays belong in. The caller gives that
    /// pass its camera.
    /// </summary>
    internal void DrawTheBrackets(IRenderer renderer)
    {
        for (var corner = 0; corner < 4; corner++)
        {
            var x = (corner & 1) == 0 ? -60 : 60;
            var y = corner < 2 ? -40 : 40;
            this.Mark(renderer, x > 0 ? x - 22 : x, y, 26, 4);
            this.Mark(renderer, x, y > 0 ? y - 22 : y, 4, 26);
        }
    }

    /// <summary>How many sprites one frame of the field draws: the horizon line and the brackets.</summary>
    internal const int SpritesAFrame = 1 + 8;

    /// <summary>How many sprites of that count the field draws into the scene pass: the horizon line.</summary>
    internal const int SpritesInTheScenePass = 1;

    public void Dispose()
    {
        _stripe?.Dispose();
        _mesh?.Dispose();
    }

    private static int ColumnsOver(int width) => width * TilesAStep / PixelsAColumn;

    private static int RowsOver(int height) => height * TilesAStep / PixelsARow;

    private void Mark(IRenderer renderer, int x, int y, int width, int height) =>
        renderer.DrawSprite(RenderPass.Overlays, _stripe!, default,
            new Sprite(this.Centre + new Vector2(x, y), new Vector2(width, height), new TexelRect(0, 0, 1, 1), White));

    private static Tile[] Layout(int columns, int rows)
    {
        var tiles = new Tile[checked(columns * rows)];
        for (var i = 0; i < tiles.Length; i++)
        {
            var x = ((i % columns) + .5f) * 25.6f;
            var y = 13 + (((i / columns) + .5f) * ((rows * 14.4f) - 26) / rows);
            var wave = MathF.Sin(x / 160) + MathF.Cos((y / 101) + (x / 216));
            var material = (int)MathF.Floor((wave * 1.5f) + 4) % MaterialCount;
            var (sin, cos) = MathF.SinCos(wave * .65f);
            tiles[i] = new Tile(x, y, sin, cos, 10 + wave, 5 + wave, .5f + (wave * .2f), material);
        }

        // Keep a four-colour key in the top-left corner even on small targets.
        for (var i = 0; i < MaterialCount; i++)
        {
            tiles[i] = tiles[i] with { Material = i };
        }

        Array.Sort(tiles, static (a, b) => a.Material.CompareTo(b.Material));
        return tiles;
    }

    private static void LayOutTheGeometry(Vector3[] positions, Vector2[] uv, uint[] indices)
    {
        const int block = 5;
        for (var i = 0; i < Vertices; i++)
        {
            var column = i % (Across + 1);
            var row = i / (Across + 1);
            uv[i] = new Vector2((float)column / Across, (float)row / Down);
            var x = (2 * uv[i].X) - 1;
            positions[i] = new Vector3(x, (((2 * uv[i].Y) - 1) * (1 - (.88f * x * x))) + (.3f * x * x), 0);
            if (column >= Across || row >= Down)
            {
                continue;
            }

            // Keep shared vertices close in the index stream across adjacent rows.
            var group = ((row / block) * (Across / block)) + (column / block);
            var next = ((group * block * block) + ((row % block) * block) + (column % block)) * 6;
            var top = (uint)i;
            var bottom = top + Across + 1;
            indices[next++] = top;
            indices[next++] = bottom;
            indices[next++] = top + 1;
            indices[next++] = bottom;
            indices[next++] = bottom + 1;
            indices[next] = top + 1;
        }
    }

    [StructLayout(LayoutKind.Auto)]
    private readonly record struct Tile(
        float X, float Y, float Sin, float Cos, float Length, float Width, float Depth, int Material);
}
