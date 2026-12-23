// SPDX-License-Identifier: AGPL-3.0-only

using System.Numerics;
using System.Runtime.InteropServices;
using Economicon.Core;
using Economicon.Platform;
using Economicon.Render;
using Microsoft.Extensions.Logging;

namespace Economicon.Cli;

/// <summary>A moving field of curved tiles. The benchmark uses 100 columns and 100 rows.</summary>
public sealed class MeshLoad : IDisposable
{
    private const int Across = 25;
    private const int Down = 20;
    private const int Vertices = (Across + 1) * (Down + 1);
    private const int Indices = Across * Down * 6;
    private static readonly Rgba Night = new(9, 19, 35, 255);
    private static readonly Rgba White = new(255, 255, 255, 255);
    private readonly App _app;
    private readonly JsonLinesLog _log;
    private readonly Renderer _renderer;
    private readonly OffscreenTarget _target;
    private readonly Mesh _mesh;
    private readonly Texture _stripe;
    private readonly MeshMaterial[] _materials;
    private readonly Tile[] _tiles;
    private readonly OrthographicCamera _camera;
    private readonly Vector2 _centre;
    private FrameReport? _last;
    private long _drawn;
    private readonly UploadRun? _upload;

    /// <summary>Prepare the shape and line texture before the first timed submission.</summary>
    public MeshLoad(int columns, int rows) : this(columns, rows, null) { }

    internal MeshLoad(int columns, int rows, TimeProvider? upload)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(columns, 4);
        ArgumentOutOfRangeException.ThrowIfLessThan(rows, 4);
        var width = checked(columns * 128 / 5);
        var height = checked(rows * 72 / 5);
        _centre = new Vector2(width, height) / 2;
        _camera = OrthographicCamera.OverPixels(width, height);
        _tiles = Layout(columns, rows);
        _app = new App();
        try
        {
            _log = new JsonLinesLog(Stream.Null, world: 0, LogLevel.Information);
            _renderer = new Renderer(_app, new RendererSettings(3, 16,
                upload is not null ? UploadRun.Allowance : RendererSettings.DefaultUploadBytesPerFrame)
            {
                MeshInstancesPerFrame = _tiles.Length + (upload is not null ? UploadRun.Count : 0),
            }, _log);
            _target = _renderer.CreateOffscreenTarget(width, height);
            _mesh = _renderer.CreateMesh(Vertices, Indices);
            _stripe = _renderer.CreateTexture(1, 1, new byte[] { 255, 255, 255, 255 });
            _materials = [
                new(new Rgba(62, 162, 233, 255)),
                new(new Rgba(56, 237, 197, 255)),
                new(new Rgba(255, 205, 89, 255)),
                new(new Rgba(255, 102, 86, 255)),
            ];
            _upload = Prepare(upload);
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    /// <summary>Submitted scene frames, excluding setup.</summary>
    public long FramesRun { get; private set; }

    internal string Produced => FormattableString.Invariant(
        $"{_drawn} instances over {FramesRun} frames on {_app.GpuBackend}, {_app.GpuDevice}{_upload?.Summary()}");

    internal bool UploadFinished => _upload?.Finished ?? false;

    internal string LastFrameJson => _last?.ToJson() ?? "null";

    internal long UploadBytesAllocated => _renderer.BytesTheUploadThreadAllocated;

    internal Action<long> FrameTick() => FramePass.Bind(RunTick, () => _last!, _renderer);

    internal string SavePicture(string path)
    {
        using var pictures = new PictureWrites();
        pictures.Save(_target, path);
        pictures.WaitForEveryPicture();
        return path;
    }

    /// <summary>Update every transform and submit the frame, including its selection brackets.</summary>
    public void RunTick()
    {
        _upload?.Start(FramesRun);
        _renderer.BeginFrame(_target, Night, 1);
        _renderer.UseCamera(RenderPass.Scene, _camera);
        var phase = FramesRun % 360 * (MathF.PI / 180);
        var (sine, cosine) = MathF.SinCos(phase);
        foreach (ref readonly var tile in _tiles.AsSpan())
        {
            var sin = sine * tile.Cos + cosine * tile.Sin;
            var cos = cosine * tile.Cos - sine * tile.Sin;
            var transform = new Matrix4x4(
                tile.Length * cos, tile.Length * sin, 0, 0,
                -tile.Width * sin, tile.Width * cos, 0, 0,
                0, 0, 1, 0,
                tile.X, tile.Y, tile.Depth, 1);
            _renderer.DrawMesh(_mesh, _materials[tile.Material], transform, White);
        }

        _upload?.Draw(_renderer, _materials[0], _centre);

        // At depth .5, this line disappears behind nearer opaque tiles. The brackets stay on top.
        _renderer.DrawSprite(RenderPass.Scene, _stripe, default,
            new Sprite(new Vector2(0, _centre.Y - 1), new Vector2(_centre.X * 2, 2),
                new TexelRect(0, 0, 1, 1), White));
        _renderer.UseCamera(RenderPass.Overlays, _camera);
        for (var corner = 0; corner < 4; corner++)
        {
            var x = (corner & 1) == 0 ? -60 : 60;
            var y = corner < 2 ? -40 : 40;
            Mark(x > 0 ? x - 22 : x, y, 26, 4);
            Mark(x, y > 0 ? y - 22 : y, 4, 26);
        }

        _last = _renderer.EndFrame();
        _upload?.Observe(_last);
        var extra = _upload?.Drawn ?? 0;
        if (_last.MeshInstancesDrawn != _tiles.Length + extra || _last.MeshDrawCalls != 4 + extra)
        {
            throw new InvalidOperationException("The frame did not draw the entire mesh scene.");
        }

        _drawn += _last.MeshInstancesDrawn;
        FramesRun++;
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        _upload?.Dispose();
        _stripe?.Dispose();
        _mesh?.Dispose();
        _target?.Dispose();
        _renderer?.Dispose();
        _log?.Dispose();
        _app.Dispose();
    }

    private void Mark(int x, int y, int width, int height) =>
        _renderer.DrawSprite(RenderPass.Overlays, _stripe, default,
            new Sprite(_centre + new Vector2(x, y), new Vector2(width, height), new TexelRect(0, 0, 1, 1), White));

    private static Tile[] Layout(int columns, int rows)
    {
        var tiles = new Tile[checked(columns * rows)];
        for (var i = 0; i < tiles.Length; i++)
        {
            var x = (i % columns + .5f) * 25.6f;
            var y = 13 + (i / columns + .5f) * (rows * 14.4f - 26) / rows;
            var wave = MathF.Sin(x / 160) + MathF.Cos(y / 101 + x / 216);
            var material = (int)MathF.Floor(wave * 1.5f + 4) % 4;
            var (sin, cos) = MathF.SinCos(wave * .65f);
            tiles[i] = new Tile(x, y, sin, cos, 10 + wave, 5 + wave, .5f + wave * .2f, material);
        }

        // Keep a four-colour key in the top-left corner even on small targets.
        for (var i = 0; i < 4; i++)
        {
            tiles[i] = tiles[i] with { Material = i };
        }

        Array.Sort(tiles, static (a, b) => a.Material.CompareTo(b.Material));
        return tiles;
    }

    private UploadRun? Prepare(TimeProvider? upload)
    {
        var positions = new Vector3[Vertices];
        var uv = new Vector2[Vertices];
        var indices = new uint[Indices];
        const int block = 5;
        for (var i = 0; i < Vertices; i++)
        {
            var column = i % (Across + 1);
            var row = i / (Across + 1);
            uv[i] = new Vector2((float)column / Across, (float)row / Down);
            var x = 2 * uv[i].X - 1;
            positions[i] = new Vector3(x, (2 * uv[i].Y - 1) * (1 - .88f * x * x) + .3f * x * x, 0);
            if (column < Across && row < Down)
            {
                // Keep shared vertices close in the index stream across adjacent rows.
                var group = row / block * (Across / block) + column / block;
                var next = (group * block * block + row % block * block + column % block) * 6;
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

        _mesh.UpdateAsync(positions, new Vector3[Vertices], uv, indices).GetAwaiter().GetResult();
        while (!_mesh.IsReady || !_stripe.IsReady)
        {
            _renderer.BeginFrame(_target, Night, 1);
            _renderer.EndFrame();
            _renderer.WaitForSubmittedFrames();
        }

        return upload is not null ? new UploadRun(upload, _renderer, _mesh, positions, uv, indices) : null;
    }

    [StructLayout(LayoutKind.Auto)]
    private readonly record struct Tile(float X, float Y, float Sin, float Cos, float Length, float Width, float Depth, int Material);
}
