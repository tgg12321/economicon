// SPDX-License-Identifier: AGPL-3.0-only

using System.Numerics;
using Economicon.Core;
using Microsoft.Extensions.Logging;

namespace Economicon.Render;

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

    internal int PendingMeshes;
    private int _meshesSkipped;

    // A replacement makes its GPU buffers on the thread pool (Mesh.UpdateAsync), so the renderer may not
    // release the device while one is in flight: SDL_CreateGPUBuffer on a released device is an access
    // violation that kills the process rather than throwing, which is how a test host died under load
    // (work/m7-idle-mods/progress.md, T13). Counted under this lock, and read under it by the shutdown, so
    // a replacement cannot start between the shutdown stopping uploads and its wait for the ones running.
    private readonly object _preparations = new();
    private int _meshesBeingPrepared;

    /// <summary>
    /// Counts a replacement about to make its buffers, or answers false once uploads have stopped, in which
    /// case nothing was counted and the caller must not prepare one.
    /// </summary>
    internal bool StartPreparingAMesh()
    {
        lock (_preparations)
        {
            if (UploadsStopped)
            {
                return false;
            }

            _meshesBeingPrepared++;
            return true;
        }
    }

    /// <summary>Says a replacement has finished making its buffers, whether it succeeded or threw.</summary>
    internal void FinishedPreparingAMesh()
    {
        lock (_preparations)
        {
            _meshesBeingPrepared--;
            Monitor.PulseAll(_preparations);
        }
    }

    // Stops any further replacement and waits for the ones already making their buffers. Preparation is
    // work of its own on the pool and waits for no frame, so this returns once they are through.
    private void StopPreparingMeshes()
    {
        lock (_preparations)
        {
            UploadsStopped = true;
            while (_meshesBeingPrepared > 0)
            {
                Monitor.Wait(_preparations);
            }
        }
    }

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

        material.Texture?.ThrowIfDisposed();
        if (mesh.Current is not { } version || material.Texture is { IsReady: false })
        {
            _meshesSkipped++;
            return;
        }

        var view = _cameras.WorldToClip(RenderPass.Scene);
        var camera = Matrix4x4.CreateScale(view.X, view.Y, 1);
        camera.Translation = new Vector3(view.Z, view.W, 0);
        _sprites.Add(version, material, transform * camera, tint, sortKey);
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
