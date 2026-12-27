// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Render;

// What a thread other than the upload thread touches to hand it work: the two queues of waiting work, the
// count of threads inside a hand-over that shutdown waits for, and the hand-over itself, which takes no lock
// (work/frame-handoff/progress.md, T1, T2 and T4).
internal sealed unsafe partial class TextureUploads
{
    // The two kinds of work waiting for the upload thread. Handing either over takes no lock at all, so no
    // thread a frame can be put behind ever stands in the way (T1 and T2's decision records).
    private readonly UploadHandoff<Texture> _textures = new();
    private readonly UploadHandoff<MeshVersion> _meshes = new();

    // How many threads are inside a hand-over right now. Shutdown stops taking work and then waits for this
    // to drain, because the wake-up event it frees is the one thing a thread handing work over touches; the
    // thread itself takes no lock to be told to stop (work/frame-handoff/progress.md, T4).
    private int _handingOver;

    /// <summary>
    /// Whether either handoff still holds something the upload thread has not finished with. Readable from
    /// any thread: the queues themselves are the upload thread's own.
    /// </summary>
    internal bool AnythingWaitingToStage => _textures.AnythingWaiting || _meshes.AnythingWaiting;

    /// <summary>
    /// Takes a changed mesh whose bytes are to be carried to the GPU, without taking a lock: the thread that
    /// prepared it is never put behind the upload thread or behind another thread handing work over. Once the
    /// handoff is shutting down the mesh is dropped, because nothing is left to stage it.
    /// </summary>
    internal void Add(MeshVersion version)
    {
        if (!TakeTheHandoff())
        {
            return;
        }

        try
        {
            _meshes.Add(version);
            _wake.Set();
        }
        finally
        {
            Interlocked.Decrement(ref _handingOver);
        }
    }

    /// <summary>
    /// Takes a texture whose pixels are to be carried to the GPU, without taking a lock: a frame hands a
    /// texture over here and is never put behind the upload thread or behind another thread adding one. Once
    /// the handoff is shutting down the texture is dropped, because nothing is left to stage it.
    /// </summary>
    internal void Add(Texture texture)
    {
        if (!TakeTheHandoff())
        {
            return;
        }

        try
        {
            texture.QueuedToUpload();
            _textures.Add(texture);
            _wake.Set();
        }
        finally
        {
            Interlocked.Decrement(ref _handingOver);
        }
    }

    // Counts the caller into the hand-over, or says the handoff takes no more work because it is shutting
    // down, in which case what was handed over is dropped rather than left waiting for a thread that has
    // stopped. Pair every true with one decrement of the count.
    private bool TakeTheHandoff()
    {
        Interlocked.Increment(ref _handingOver);
        if (!Volatile.Read(ref _stopping))
        {
            return true;
        }

        Interlocked.Decrement(ref _handingOver);
        return false;
    }
}
