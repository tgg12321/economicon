// SPDX-License-Identifier: AGPL-3.0-only

using System.Numerics;
using Economicon.Platform;

namespace Economicon.Render;

/// <summary>
/// Indexed triangles in local coordinates (+X right, +Y up, clip depth 0 near to 1 far).
/// Use counter-clockwise fronts (both sides drawn), UV (0,0) at top left, V increasing down.
/// Use on the renderer thread between frames. Dispose before the App, after upload or renderer shutdown.
/// </summary>
public sealed class Mesh : IDisposable
{
    private readonly int _maxVertices;
    private readonly int _maxIndices;
    private bool _disposed;
    private bool _pending;
    private MeshVersion? _replacement;

    internal Renderer Owner { get; }

    internal Mesh(Renderer owner, int maxVertices, int maxIndices)
    {
        Owner = owner;
        _maxVertices = maxVertices;
        _maxIndices = maxIndices;
    }

    internal MeshVersion? Current { get; private set; }

    /// <summary>True after the first complete pair reaches the GPU. Earlier draws skip this mesh.</summary>
    public bool IsReady => Current is not null;

    /// <summary>True during preparation and upload. The previous complete version stays drawable.</summary>
    public bool IsPending => Volatile.Read(ref _pending);

    /// <summary>
    /// Replaces both streams. Positions, normals and UVs must have equal counts and finite components.
    /// Each group of three zero-based indices references positions in this replacement.
    /// Keep inputs unchanged until the task finishes preparing a private copy. Never wait inside a frame.
    /// Run frames until IsPending clears before replacing again or disposing. Finish preparation before
    /// shutting down the renderer. Invalid input faults the task and leaves the previous version intact.
    /// </summary>
    public Task UpdateAsync(ReadOnlyMemory<Vector3> positions, ReadOnlyMemory<Vector3> normals,
        ReadOnlyMemory<Vector2> uvs, ReadOnlyMemory<uint> indices)
    {
        ObjectDisposedException.ThrowIf(_disposed || Owner.UploadsStopped, this);
        if (Interlocked.Exchange(ref _pending, true))
        {
            throw new InvalidOperationException("A mesh replacement is still pending.");
        }

        // Counted before the task starts, so a shutdown that begins now waits for the buffers this makes
        // rather than releasing the device under them (Renderer.Meshes.cs, StartPreparingAMesh).
        if (!Owner.StartPreparingAMesh())
        {
            Volatile.Write(ref _pending, false);
            throw new ObjectDisposedException(nameof(Mesh));
        }

        Interlocked.Increment(ref Owner.PendingMeshes);
        return Task.Run(() =>
        {
            var queued = false;
            try
            {
                Owner.BeforeMeshPreparation?.Invoke();
                var geometry = MeshGeometry.Prepare(_maxVertices, _maxIndices,
                    positions.Span, normals.Span, uvs.Span, indices.Span);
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
                Owner.FinishedPreparingAMesh();
                if (!queued)
                {
                    FinishReplacement();
                }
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
