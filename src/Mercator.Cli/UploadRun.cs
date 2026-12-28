// SPDX-License-Identifier: AGPL-3.0-only

using System.Numerics;
using Mercator.Render;

namespace Mercator.Cli;

internal sealed class UploadRun : IDisposable
{
    internal const int Count = 16;

    /// <summary>The bytes a frame of the mesh-upload scene carries, which is its whole upload budget.</summary>
    internal const int Allowance = 65536;

    private readonly Mesh[] _new = new Mesh[Count];
    private readonly ManualResetEventSlim _start = new();
    private readonly Task _worker;
    private readonly int _expected;
    private readonly int _allowance;
    private int _uploaded;
    private int _peak;
    private int _pendingFrames;
    private TimeSpan _preparation;
    private bool _started;
    private bool _finished;
    private bool _published;

    internal UploadRun(
        TimeProvider time, IRenderer renderer, Mesh original, Vector3[] positions, Vector2[] uv, uint[] indices,
        int allowance)
    {
        // The engine's own bytes a vertex, never a copy of the number here: a vertex grew from 32 bytes to
        // 36 when it took a cell number, and a copy left behind here made this scene throw at the end of
        // every pass (progress.md, T8).
        _expected = (Count + 1) * ((Mesh.BytesPerVertex * positions.Length) + (4 * indices.Length));
        _allowance = allowance;
        for (var i = 0; i < Count; i++)
        {
            _new[i] = renderer.CreateMesh(positions.Length, indices.Length);
        }

        _worker = Task.Run(async () =>
        {
            _start.Wait();
            if (!_started)
            {
                return;
            }

            var start = time.GetTimestamp();
            var normals = new Vector3[positions.Length];
            for (var i = 0; i < positions.Length; i++)
            {
                positions[i].Y *= -1.6f;
            }

            Array.Reverse(indices);
            var tasks = new Task[Count + 1];
            for (var i = 0; i < Count; i++)
            {
                tasks[i] = _new[i].UpdateAsync(positions, normals, uv, indices);
            }

            tasks[Count] = original.UpdateAsync(positions, normals, uv, indices);
            await Task.WhenAll(tasks).ConfigureAwait(false);
            _preparation = time.GetElapsedTime(start);
        });
    }

    internal int Drawn { get; private set; }

    /// <summary>
    /// Whether the worker is still handing meshes to the renderer or any of them is still being carried to
    /// the GPU. The renderer refuses to release a mesh it is writing to, so a caller releasing a run that was
    /// cut short draws frames until this clears, after <see cref="StopTheWorker"/>. False for a run that
    /// never started: nothing was handed over, so there is nothing to wait for.
    /// </summary>
    internal bool Pending
    {
        get
        {
            if (!_started)
            {
                return false;
            }

            if (!_worker.IsCompleted)
            {
                return true;
            }

            foreach (var mesh in _new)
            {
                if (!mesh.IsReady)
                {
                    return true;
                }
            }

            return false;
        }
    }

    /// <summary>
    /// Lets a worker that is waiting for its frame go, so a run the caller never started stops waiting and
    /// can be released. A run already started is unaffected.
    /// </summary>
    internal void StopTheWorker() => _start.Set();

    /// <summary>Whether every new mesh and the replacement have been carried to the GPU and drawn.</summary>
    internal bool Finished => _finished;

    /// <summary>
    /// Lets the worker begin: it changes the geometry and carries every new mesh and the replacement to the
    /// GPU over the frames that follow. The caller decides which frame that is, because only the scene knows
    /// which of its frames are measured. Asking twice starts it once; nothing here reads a file or allocates.
    /// </summary>
    internal void Start()
    {
        _started = true;
        _start.Set();
    }

    internal void Draw(IRenderer renderer, MeshMaterial material, Vector2 centre)
    {
        Drawn = 0;
        for (var i = 0; i < Count; i++)
        {
            if (_new[i].IsReady)
            {
                var transform = Matrix4x4.CreateScale(16, 6, 1) *
                    Matrix4x4.CreateTranslation((i + .5f) * centre.X * 2 / Count, centre.Y + 20, 0);
                renderer.DrawMesh(_new[i], material, transform, new Rgba(255, 255, 255, 255));
                Drawn++;
            }
        }
    }

    internal void Observe(FrameReport frame)
    {
        _peak = Math.Max(_peak, frame.UploadedBytes);
        _uploaded += frame.MeshUploadedBytes;
        if (_peak > _allowance)
        {
            throw new InvalidOperationException("Frame exceeded the shared mesh and texture allowance.");
        }

        if (frame.MeshesPending > 0)
        {
            _pendingFrames++;
        }

        // Require another full draw after publication, even if the final transfer retired at EndFrame.
        _finished = _published && Drawn == Count;
        _published = _uploaded == _expected && frame.MeshesPending == 0 &&
            frame.MeshUploadedBytes == 0 && _worker.IsCompletedSuccessfully;
    }

    internal string Summary()
    {
        if (!_finished || _pendingFrames == 0)
        {
            throw new InvalidOperationException("Mesh uploads did not finish drawing during the pass.", _worker.Exception);
        }

        return FormattableString.Invariant(
            $", {Drawn} new meshes and 1 replacement, {_uploaded} bytes, peak {_peak}/{_allowance}, {_pendingFrames} pending frames, {_preparation.TotalMilliseconds:F3} ms preparation");
    }

    public void Dispose()
    {
        _start.Set();
        _worker.GetAwaiter().GetResult();
        _start.Dispose();
        foreach (var mesh in _new)
        {
            mesh.Dispose();
        }
    }
}
