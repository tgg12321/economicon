// SPDX-License-Identifier: AGPL-3.0-only

using System.Numerics;
using Mercator.Core;
using Mercator.Platform;
using Microsoft.Extensions.Logging;
using SDL;

namespace Mercator.Render;

public sealed unsafe partial class Renderer
{
    /// <inheritdoc/>
    public Mesh CreateMesh(int maxVertices, int maxIndices)
    {
        MeshGeometry.CheckCount(nameof(maxVertices), maxVertices, 1, int.MaxValue / sizeof(MeshVertex));
        MeshGeometry.CheckCount(nameof(maxIndices), maxIndices, 3, int.MaxValue / sizeof(uint));
        ObjectDisposedException.ThrowIf(UploadsStopped, this);
        return new Mesh(this, maxVertices, maxIndices);
    }

    // Draining a fence can publish a replacement after DrawMesh captured the previous
    // version. SDL tracks submitted buffers, but cannot see our unrecorded draws. Keep
    // displaced versions linked through submission or cancellation without allocating.
    private MeshVersion? _retiredMeshes;

    internal void RetireMesh(MeshVersion version)
    {
        if (!InFrame)
        {
            version.Dispose();
            return;
        }

        version.NextToRelease = _retiredMeshes;
        _retiredMeshes = version;
    }

    private void ReleaseRetiredMeshes()
    {
        while (_retiredMeshes is { } version)
        {
            _retiredMeshes = version.NextToRelease;
            version.NextToRelease = null;
            version.Dispose();
        }
    }

    // How many meshes are being prepared off this thread, and whether the renderer still takes more. Shutting
    // down waits for them: a preparation makes GPU buffers, and one that outlived the device crashed the
    // program inside SDL_CreateGPUBuffer (work/m4-frame-bench/progress.md, 2026-12-25).
    private readonly Lock _preparing = new();
    private readonly ManualResetEventSlim _noneIsPreparing = new(initialState: true);
    private int _meshesPreparing;
    private bool _takesNoMoreMeshes;

    internal bool TryStartPreparingAMesh()
    {
        lock (_preparing)
        {
            if (_takesNoMoreMeshes)
            {
                return false;
            }

            _meshesPreparing++;
            _noneIsPreparing.Reset();
            return true;
        }
    }

    internal void FinishedPreparingAMesh()
    {
        lock (_preparing)
        {
            if (--_meshesPreparing == 0)
            {
                _noneIsPreparing.Set();
            }
        }
    }

    private void WaitForTheMeshesBeingPrepared()
    {
        lock (_preparing)
        {
            _takesNoMoreMeshes = true;
        }

        _noneIsPreparing.Wait();
    }

    internal int PendingMeshes;
    private int _meshesSkipped;

    internal bool InFrame => _commands is not null;

    /// <inheritdoc/>
    public void DrawMesh(Mesh mesh, MeshMaterial material, in Matrix4x4 transform, Rgba tint, int sortKey = 0)
    {
        ArgumentNullException.ThrowIfNull(mesh);
        ThrowIfNoFrameIsRunning();
        mesh.ThrowIfDisposed();
        if (mesh.Owner != this)
        {
            throw new ArgumentException("Mesh belongs to another renderer.", nameof(mesh));
        }

        if (!_cameras.Has(RenderPass.Scene))
        {
            throw new InvalidOperationException("Give Scene a camera before drawing a mesh.");
        }

        if (material.IsLit && !_lights.Has(RenderPass.Scene))
        {
            throw new InvalidOperationException(
                $"The {RenderPass.Scene} pass was given no light this frame: a pass is given its light before the first lit mesh drawn into it.");
        }

        material.Texture?.ThrowIfDisposed();
        if (mesh.Current is not { } version || material.Texture is { IsReady: false })
        {
            _meshesSkipped++;
            return;
        }

        _sprites.Add(
            version,
            material,
            transform * _cameras.WorldToClip(RenderPass.Scene),
            NormalRotation.Of(transform),
            tint,
            sortKey);
    }

    // The frame's share of the meshes being carried to the GPU, recorded into the frame's own command
    // buffer: a failure here is the renderer's to log before it reaches the caller.
    private int UploadMeshes(SDL_GPUCommandBuffer* commands)
    {
        try
        {
            return _uploads.UploadedBytesOf(commands, Index(_submitted));
        }
        catch (PlatformException error)
        {
            MeshFailed(error.Message);
            throw;
        }
    }

    private void ReportMeshes(Span<PassReport> passes)
    {
        ref var scene = ref passes[(int)RenderPass.Scene];
        scene = scene with
        {
            MeshInstancesSkipped = _meshesSkipped,
            MeshUploadedBytes = _uploads.MeshUploadedBytes,
            MeshesPending = Volatile.Read(ref PendingMeshes),
        };
    }

    internal Action? AfterMeshChunk { set => _uploads.AfterMeshChunk = value; }

    internal Action? BeforeMeshPreparation { get; set; }

    internal MeshVersion PrepareMesh(Mesh owner, MeshGeometry geometry) => new(_app, owner, geometry);

    internal void QueueMesh(MeshVersion version) => _uploads.Add(version);

    internal void MeshFailed(string reason) => MeshFailure(_logger, reason);

    [LogMessage(LogLevel.Error, "Mesh preparation or shared GPU upload failed: {Reason}")]
    private static partial void MeshFailure(JsonLinesLogger logger, string reason);
}
