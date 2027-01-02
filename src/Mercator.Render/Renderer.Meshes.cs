// SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics;
using System.Numerics;
using Mercator.Core;
using Mercator.Platform;
using Microsoft.Extensions.Logging;
using SDL;

namespace Mercator.Render;

public sealed unsafe partial class Renderer
{
    internal MeshBufferPool VertexBuffers { get; }
    internal MeshBufferPool IndexBuffers { get; }
    internal long RetiredFrame => Volatile.Read(ref _retired);

    private const int MaxSpareGeometryBytes = 32 * 1024 * 1024;
    private MeshGeometry? _spareGeometry;

    internal MeshGeometry? TakeGeometry() => Interlocked.Exchange(ref _spareGeometry, null);

    internal void ReturnGeometry(MeshGeometry geometry)
    {
        if (geometry.CapacityBytes <= MaxSpareGeometryBytes)
        {
            Interlocked.Exchange(ref _spareGeometry, geometry);
        }
    }

    internal Action<MeshPhase, long, long>? MeshTiming { get; set; }

    internal long StartTiming() => MeshTiming is null ? 0 : Stopwatch.GetTimestamp();

    internal void Timed(MeshPhase phase, long start) => MeshTiming?.Invoke(phase, start, Stopwatch.GetTimestamp());

    /// <inheritdoc/>
    public Mesh CreateMesh(int maxVertices, int maxIndices, int maxCells = 0)
    {
        MeshGeometry.CheckCount(nameof(maxVertices), maxVertices, 1, int.MaxValue / sizeof(MeshVertex));
        MeshGeometry.CheckCount(nameof(maxIndices), maxIndices, 3, int.MaxValue / sizeof(uint));
        MeshGeometry.CheckCount(nameof(maxCells), maxCells, 0, int.MaxValue / sizeof(PackedCellRecord));
        ObjectDisposedException.ThrowIf(UploadsStopped, this);
        return new Mesh(this, maxVertices, maxIndices, maxCells);
    }

    /// <inheritdoc/>
    public CellRecords CreateCellRecords(ReadOnlySpan<CellRecord> records)
    {
        MeshGeometry.CheckCount(nameof(records), records.Length, 1, int.MaxValue / sizeof(PackedCellRecord));
        ObjectDisposedException.ThrowIf(UploadsStopped, this);
        var created = new CellRecords(_app, this, records);
        QueueCellRecords(created.Waiting!);
        return created;
    }

    // Draining a fence can publish a replacement after DrawMesh captured the previous
    // version. SDL tracks submitted buffers, but cannot see our unrecorded draws. Keep
    // displaced versions linked through submission or cancellation without allocating.
    private MeshVersion? _retiredMeshes;

    internal void RetireMesh(MeshVersion version)
    {
        if (!InFrame)
        {
            ReleaseMesh(version);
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
            ReleaseMesh(version);
        }
    }

    private void ReleaseMesh(MeshVersion version)
    {
        var start = StartTiming();
        var lastFrame = Math.Max(_submitted, _mayStillRead);
        version.Vertices.Retire(VertexBuffers, lastFrame);
        version.Indices.Retire(IndexBuffers, lastFrame);
        version.Extra?.Retire(VertexBuffers, lastFrame);
        Timed(MeshPhase.Retire, start);
    }

    // How many mesh shapes and sets of cell records are being prepared off this thread, and whether the
    // renderer still takes more. Shutting down waits for them: a mesh preparation makes GPU buffers, and one
    // that outlived the device crashed the program inside SDL_CreateGPUBuffer
    // (work/m4-frame-bench/progress.md, 2026-12-25); a record packing hands the upload thread a buffer of a
    // set, which must not be released while a thread is still on its way to queueing it (progress.md, T2).
    private readonly Lock _preparing = new();
    private readonly ManualResetEventSlim _noneIsPreparing = new(initialState: true);
    private int _beingPrepared;
    private bool _takesNoMorePreparations;

    internal bool TryStartPreparing()
    {
        var start = StartTiming();
        lock (_preparing)
        {
            Timed(MeshPhase.Gate, start);
            if (_takesNoMorePreparations)
            {
                return false;
            }

            _beingPrepared++;
            _noneIsPreparing.Reset();
            return true;
        }
    }

    internal void FinishedPreparing()
    {
        lock (_preparing)
        {
            if (--_beingPrepared == 0)
            {
                _noneIsPreparing.Set();
            }
        }
    }

    private void WaitForWhatIsBeingPrepared()
    {
        lock (_preparing)
        {
            _takesNoMorePreparations = true;
        }

        _noneIsPreparing.Wait();
    }

    internal int PendingMeshes;
    private int _meshesSkipped;

    // Which frame is running, so each record set's cells are counted once a frame however many draws read it.
    private long _frames;

    internal bool InFrame => _commands is not null;

    /// <inheritdoc/>
    public void DrawMesh(
        Mesh mesh, MeshMaterial material, in Matrix4x4 transform, Rgba tint, int sortKey = 0,
        CellRecords? cells = null, CellRecords? blendedWith = null, float blend = 0f)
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

        ThrowIfTheGlowIsOutOfRange(material);

        ThrowIfTheRecordsCannotShadeTheMesh(mesh, material, cells, blendedWith, blend);
        material.Texture?.ThrowIfDisposed();
        if (!Ready(material) || mesh.Current is not { } version || material.Texture is { IsReady: false }
            || cells is { IsReady: false } || blendedWith is { IsReady: false })
        {
            _meshesSkipped++;
            return;
        }

        if (material.Parameters?.Program.ExtraRows is > 0 and var rows && version.ExtraRows != rows)
        {
            throw new ArgumentException(
                $"This shader requires {rows} extra float4 per vertex, and the mesh has {version.ExtraRows}.", nameof(mesh));
        }

        CountTheCellsOnce(cells);
        CountTheCellsOnce(blendedWith);
        _sprites.Add(
            version,
            material,
            new CellSets(cells, blendedWith, blend),
            transform * _cameras.WorldToClip(RenderPass.Scene),
            transform,
            tint,
            sortKey);
    }

    // Only a lit material reads a record set (questions.md, A2), only a mesh carrying cell numbers has one to
    // read, and a set smaller than the mesh's highest cell number would leave those cells reading past its end
    // - all three silently draw the wrong surface, so the frame says which it was. A blend reads two sets by
    // a fraction between them, and either side of it missing is a surface shaded by one set where the caller
    // asked for both.
    private void ThrowIfTheRecordsCannotShadeTheMesh(
        Mesh mesh, MeshMaterial material, CellRecords? cells, CellRecords? blendedWith, float blend)
    {
        if (!float.IsFinite(blend))
        {
            throw new ArgumentOutOfRangeException(
                nameof(blend), blend, "A lit mesh stands between two record sets by a finite fraction.");
        }

        if (!(blend >= 0f && blend <= 1f))
        {
            throw new ArgumentOutOfRangeException(
                nameof(blend),
                blend,
                "A lit mesh stands between two record sets by a fraction from zero to one.");
        }

        if (blendedWith is null && blend != 0f)
        {
            throw new ArgumentException(
                "A lit mesh drawn from one set of cell records stands at no fraction between two: give the set it is blended to (blendedWith).",
                nameof(blend));
        }

        if (blendedWith is not null && cells is null)
        {
            throw new ArgumentException(
                "A lit mesh is blended from one set of cell records to another: give the set it is blended from (cells) as well.",
                nameof(blendedWith));
        }

        if (cells is null)
        {
            if (material.IsLit && mesh.HighestCell != MeshGeometry.NoCells)
            {
                throw new InvalidOperationException(
                    $"This mesh carries cell numbers up to {mesh.HighestCell} and was drawn from no record set: a lit mesh with cell numbers is drawn from the records they number.");
            }

            return;
        }

        ThrowIfTheSetCannotShadeTheMesh(mesh, material, cells, nameof(cells));
        if (blendedWith is not null)
        {
            ThrowIfTheSetCannotShadeTheMesh(mesh, material, blendedWith, nameof(blendedWith));
        }
    }

    private static void ThrowIfTheGlowIsOutOfRange(in MeshMaterial material)
    {
        if (!(material.Glow >= 0 && material.Glow <= MeshMaterial.MostGlow))
        {
            throw new ArgumentOutOfRangeException(
                nameof(material), material.Glow, $"A material's glow is from zero to {MeshMaterial.MostGlow}.");
        }
    }

    private void ThrowIfTheSetCannotShadeTheMesh(
        Mesh mesh, MeshMaterial material, CellRecords cells, string name)
    {
        cells.ThrowIfDisposed();
        if (cells.Owner != this)
        {
            throw new ArgumentException("These cell records belong to another renderer.", name);
        }

        if (!material.IsLit)
        {
            throw new ArgumentException(
                "Only a lit material reads a set of cell records (MeshMaterial.Lit).", name);
        }

        if (cells.Cells <= mesh.HighestCell)
        {
            throw new ArgumentException(
                $"This mesh carries cell numbers up to {mesh.HighestCell} and these records hold only {cells.Cells} cells.",
                name);
        }
    }

    // How many cells this frame's scene drew from, each record set counted once however many draws read it.
    private int _cellsInRecordSets;

    private void CountTheCellsOnce(CellRecords? cells)
    {
        if (cells is not null && cells.CountedInFrame != _frames)
        {
            cells.CountedInFrame = _frames;
            _cellsInRecordSets += cells.Cells;
        }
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

    // How many records this frame's own thread checked and packed, counted from the frame's start, and the
    // thread that did the last packing of any of this renderer's sets. The count is the frame's share of the
    // per-cell work the goal exists to take off it: a replacement handed over between two frames falls to the
    // frame after it, which is the frame whose thread did the work (goal.md, Done when).
    private int _recordsCheckedOnTheFrameThread;
    private int _threadThatPackedRecords;

    // How many hand-overs this renderer's sets have refused since it was made. A running total, as the
    // textures that failed to load are: a refusal is found on a thread of the pool, so counting it from a
    // frame's start would mean a refusal landing mid-frame belonging to no frame at all.
    private int _handOversRefused;

    /// <summary>How many hand-overs of records this renderer's sets have refused (<see cref="FrameReport.CellRecordHandOversRefused"/>).</summary>
    internal int HandOversRefused => Volatile.Read(ref _handOversRefused);

    /// <summary>The managed id of the thread running frames, which a packing compares its own thread with.</summary>
    internal int FrameThread => _uploads.FrameThread;

    // What the threads of the pool allocated checking and packing hand-overs of records. A sum of what each
    // packing allocated rather than a thread's own running count, as the upload thread's is: a packing runs on
    // whichever thread of the pool took it, and no thread can read another's count.
    private long _allocatedPackingRecords;

    /// <summary>
    /// The bytes the threads that checked and packed this renderer's hand-overs of cell records allocated
    /// doing it (<see cref="CellRecords.ReplaceOffTheFrame"/>). A measurement of a frame counts it beside
    /// <see cref="BytesTheUploadThreadAllocated"/>, because work pushed off the frame is still work the scene
    /// does. It only ever rises, and holds every packing that had finished when it was read.
    /// </summary>
    public long BytesPackingRecordsAllocated => Volatile.Read(ref _allocatedPackingRecords);

    // Told by a set of records, on whichever thread checked and packed them, what it has just done. Called
    // once a replacement, never per cell.
    internal void RecordsPacked(int records, int thread)
    {
        Volatile.Write(ref _threadThatPackedRecords, thread);
        if (thread == FrameThread)
        {
            _recordsCheckedOnTheFrameThread += records;
        }
    }

    // Told by a set of records, on the thread of the pool that found the bad record, that it has refused a
    // hand-over. The reason stays on the set, which names the cell; this is what a frame report says.
    internal void RecordsRefused() => Interlocked.Increment(ref _handOversRefused);

    // Told by a set of records, as a packing ends, what that packing cost the pool thread in memory. Once a
    // hand-over, never per cell, and interlocked because two sets may be packing on two threads at once.
    internal void PackingAllocated(long bytes) => Interlocked.Add(ref _allocatedPackingRecords, bytes);

    private void ReportMeshes(Span<PassReport> passes)
    {
        ref var scene = ref passes[(int)RenderPass.Scene];
        scene = scene with
        {
            MeshInstancesSkipped = _meshesSkipped,
            MeshUploadedBytes = _uploads.MeshUploadedBytes,
            MeshesPending = Volatile.Read(ref PendingMeshes),
            CellsInRecordSets = _cellsInRecordSets,
            CellRecordBytesUploaded = _uploads.CellRecordBytesUploaded,
            CellRecordsCheckedOnTheFrameThread = _recordsCheckedOnTheFrameThread,
            CellRecordsPackedOnThread = Volatile.Read(ref _threadThatPackedRecords),
        };
    }

    internal Action? AfterBufferChunk { set => _uploads.AfterBufferChunk = value; }

    internal Action? BeforeMeshPreparation { get; set; }

    internal Action? BeforeRecordPacking { get; set; }

    internal Action? BeforeWatching { get; set; }

    internal MeshVersion PrepareMesh(Mesh owner, MeshGeometry geometry) => new(_app, owner, geometry);

    internal void QueueMesh(MeshVersion version) => _uploads.Add(version);

    internal void QueueCellRecords(CellRecordUpload records) => _uploads.Add(records);

    internal void MeshFailed(string reason) => MeshFailure(_logger, reason);

    [LogMessage(LogLevel.Error, "Mesh preparation or shared GPU upload failed: {Reason}")]
    private static partial void MeshFailure(JsonLinesLogger logger, string reason);
}
