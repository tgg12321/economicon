// SPDX-License-Identifier: AGPL-3.0-only

using System.Numerics;
using Mercator.Platform;

namespace Mercator.Render;

/// <summary>
/// Indexed triangles in local coordinates (+X right, +Y up, clip depth 0 near to 1 far).
/// Use counter-clockwise fronts (both sides drawn), UV (0,0) at top left, V increasing down.
/// Use on the renderer thread between frames. Dispose before the App, after upload or renderer shutdown.
/// </summary>
public sealed class Mesh : IDisposable
{
    /// <summary>
    /// How many bytes of a frame's upload allowance each vertex of a mesh costs: a position, a normal, a
    /// texel coordinate and a cell number (<see cref="RendererSettings.UploadBytesPerFrame"/>). Whoever
    /// budgets for a mesh reads it here, so no second copy of the number can go stale when a vertex grows
    /// (work/lit-planets/progress.md, T8).
    /// </summary>
    public const int BytesPerVertex = 36;

    private readonly int _maxVertices;
    private readonly int _maxIndices;
    private readonly int _maxCells;
    private bool _disposed;
    private bool _pending;
    private MeshVersion? _replacement;

    internal Renderer Owner { get; }

    internal Mesh(Renderer owner, int maxVertices, int maxIndices, int maxCells)
    {
        Owner = owner;
        _maxVertices = maxVertices;
        _maxIndices = maxIndices;
        _maxCells = maxCells;
    }

    internal MeshVersion? Current { get; private set; }

    /// <summary>True after the first complete pair reaches the GPU. Earlier draws skip this mesh.</summary>
    public bool IsReady => Current is not null;

    /// <summary>True during preparation and upload. The previous complete version stays drawable.</summary>
    public bool IsPending => Volatile.Read(ref _pending);

    /// <summary>
    /// The highest cell number any of this mesh's vertices carries, or -1 for a mesh that carries none. A lit
    /// mesh is drawn from a record set holding more cells than this (<see cref="CellRecords"/>).
    /// </summary>
    public int HighestCell => Current?.HighestCell ?? MeshGeometry.NoCells;

    /// <summary>
    /// Replaces both streams. Positions, normals and UVs must have equal counts and finite components.
    /// Each group of three zero-based indices references positions in this replacement. A mesh created with
    /// cells takes one cell number per position, each below the cell count it was created with, and a mesh
    /// created without takes none.
    /// Keep inputs unchanged until the task finishes preparing a private copy. Never wait inside a frame.
    /// Run frames until IsPending clears before replacing again or disposing. Shutting down the renderer waits
    /// for the preparation. Invalid input faults the task and leaves the previous version intact.
    /// </summary>
    public Task UpdateAsync(ReadOnlyMemory<Vector3> positions, ReadOnlyMemory<Vector3> normals,
        ReadOnlyMemory<Vector2> uvs, ReadOnlyMemory<uint> indices, ReadOnlyMemory<uint> cells = default) =>
        UpdateWithAttributesAsync(positions, normals, uvs, indices, default, cells);

    /// <summary>
    /// As UpdateAsync, with one to three finite float4s per position for a pack shader, those of a position side by side,
    /// or empty to omit them.
    /// </summary>
    public Task UpdateWithAttributesAsync(ReadOnlyMemory<Vector3> positions, ReadOnlyMemory<Vector3> normals,
        ReadOnlyMemory<Vector2> uvs, ReadOnlyMemory<uint> indices, ReadOnlyMemory<Vector4> extra,
        ReadOnlyMemory<uint> cells = default)
    {
        ObjectDisposedException.ThrowIf(_disposed || Owner.UploadsStopped, this);
        if (Interlocked.Exchange(ref _pending, true))
        {
            throw new InvalidOperationException("A mesh replacement is still pending.");
        }

        if (!Owner.TryStartPreparing())
        {
            Volatile.Write(ref _pending, false);
            throw new ObjectDisposedException(nameof(Renderer));
        }

        Interlocked.Increment(ref Owner.PendingMeshes);
        return Task.Run(() =>
        {
            var queued = false;
            try
            {
                Owner.BeforeMeshPreparation?.Invoke();
                var start = Owner.StartTiming();
                var geometry = MeshGeometry.Prepare(_maxVertices, _maxIndices, _maxCells,
                    positions.Span, normals.Span, uvs.Span, indices.Span, cells.Span, Owner.TakeGeometry(), extra.Span);
                Owner.Timed(MeshPhase.Pack, start);
                _replacement = Owner.PrepareMesh(this, geometry);
                Owner.QueueMesh(_replacement);
                queued = true;
            }
            catch (ArgumentException error)
            {
                Owner.MeshFailed(error.Message);
                throw;
            }
            catch (PlatformException error)
            {
                Owner.MeshFailed(error.Message);
                throw;
            }
            finally
            {
                if (!queued)
                {
                    FinishReplacement();
                }

                Owner.FinishedPreparing();
            }
        });
    }

    internal void Publish(MeshVersion version)
    {
        if (Current is { } previous)
        {
            Owner.RetireMesh(previous);
        }

        Current = version;
        _replacement = null;
        FinishReplacement();
    }

    private void FinishReplacement()
    {
        Interlocked.Decrement(ref Owner.PendingMeshes);
        Volatile.Write(ref _pending, false);
    }

    internal void ThrowIfDisposed() => ObjectDisposedException.ThrowIf(_disposed, this);

    public void Dispose()
    {
        if (IsPending && !Owner.UploadsStopped)
        {
            throw new InvalidOperationException("Run frames until the mesh replacement completes before disposing it.");
        }

        if (Owner.InFrame)
        {
            throw new InvalidOperationException("Dispose a mesh between frames.");
        }

        _disposed = true;
        Current?.Dispose();
        Current = null;
        _replacement?.Dispose();
        _replacement = null;
    }
}
