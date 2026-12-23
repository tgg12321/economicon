// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Platform;
using Economicon.Render;
using Microsoft.Extensions.Logging;

namespace Economicon.Cli;

/// <summary>A moving field of curved tiles. The benchmark uses 100 columns and 100 rows.</summary>
public sealed class MeshLoad : IDisposable
{
    // The frame the upload run begins on, well inside the measured window: the maximum the run is held to is
    // a promise about the frames a mesh replacement lands in.
    private const long FrameTheUploadStartsAt = 100;

    private static readonly Rgba Night = new(9, 19, 35, 255);
    private readonly App _app;
    private readonly JsonLinesLog _log;
    private readonly Renderer _renderer;
    private readonly OffscreenTarget _target;
    private readonly MeshField _field;
    private readonly OrthographicCamera _camera;
    private FrameReport? _last;
    private long _drawn;
    private readonly UploadRun? _upload;

    /// <summary>Prepare the shape and line texture before the first timed submission.</summary>
    public MeshLoad(int columns, int rows) : this(columns, rows, null) { }

    internal MeshLoad(int columns, int rows, TimeProvider? upload)
    {
        // Before the App: a field nothing can draw is refused with no GPU device made and SDL never started.
        _field = new MeshField(columns, rows);
        _camera = OrthographicCamera.OverPixels(_field.Width, _field.Height);
        _app = new App();
        try
        {
            _log = new JsonLinesLog(Stream.Null, world: 0, LogLevel.Information);
            _renderer = new Renderer(_app, new RendererSettings(3, 16,
                upload is not null ? UploadRun.Allowance : RendererSettings.DefaultUploadBytesPerFrame)
            {
                MeshInstancesPerFrame = _field.Instances + (upload is not null ? UploadRun.Count : 0),
            }, _log);
            _target = _renderer.CreateOffscreenTarget(_field.Width, _field.Height);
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

    internal Action<long> FrameTick(TimeProvider time) => FramePass.Bind(RunTick, () => _last!, _renderer, time);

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
        if (FramesRun == FrameTheUploadStartsAt)
        {
            _upload?.Start();
        }

        _renderer.BeginFrame(_target, Night, 1);
        _renderer.UseCamera(RenderPass.Scene, _camera);
        _field.DrawTheTiles(_renderer, FramesRun);
        _upload?.Draw(_renderer, _field.FirstMaterial, _field.Centre);
        _renderer.UseCamera(RenderPass.Overlays, _camera);
        _field.DrawTheBrackets(_renderer);
        _last = _renderer.EndFrame();
        _upload?.Observe(_last);
        var extra = _upload?.Drawn ?? 0;
        if (_last.MeshInstancesDrawn != _field.Instances + extra
            || _last.MeshDrawCalls != MeshField.MaterialCount + extra)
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
        _field.Dispose();
        _target?.Dispose();
        _renderer?.Dispose();
        _log?.Dispose();
        _app.Dispose();
    }

    // The geometry and the line texture, carried to the GPU over frames of their own before the first timed
    // one: an instance of a mesh that has not arrived is skipped, so a measured frame would draw less.
    private UploadRun? Prepare(TimeProvider? upload)
    {
        _field.Prepare(_renderer);
        _field.ThrowIfTheGeometryFailed();
        while (!_field.Ready)
        {
            _renderer.BeginFrame(_target, Night, 1);
            _renderer.EndFrame();
            _renderer.WaitForSubmittedFrames();
            _field.ThrowIfTheGeometryFailed();
        }

        return upload is not null
            ? new UploadRun(
                upload, _renderer, _field.Mesh, _field.VertexPositions, _field.TexelCoordinates,
                _field.TriangleIndices, UploadRun.Allowance)
            : null;
    }
}
