// SPDX-License-Identifier: AGPL-3.0-only

namespace Mercator.Render;

// What a thread other than the upload thread touches to hand it work: the queues of waiting work, the
// count of threads inside a hand-over that shutdown waits for, and the hand-over itself, which takes no lock
// (work/frame-handoff/progress.md, T1, T2 and T4).
internal sealed unsafe partial class TextureUploads
{
    // The kinds of work waiting for the upload thread. Handing any of them over takes no lock at all, so no
    // thread a frame can be put behind ever stands in the way (T1 and T2's decision records). Rows written to
    // a texture already on screen wait apart from textures arriving for the first time, so a page of text that
    // changed does not wait for all the art asked for before it.
    private readonly UploadHandoff<Texture> _textures = new();
    private readonly UploadHandoff<Texture> _writes = new();
    private readonly UploadHandoff<BufferUpload> _buffers = new();

    // How many threads are inside a hand-over right now. Shutdown stops taking work and then waits for this
    // to drain, because the wake-up event it frees is the one thing a thread handing work over touches; the
    // thread itself takes no lock to be told to stop (work/frame-handoff/progress.md, T4).
    private int _handingOver;

    /// <summary>
    /// Whether any handoff still holds something the upload thread has not finished with. Readable from
    /// any thread: the queues themselves are the upload thread's own.
    /// </summary>
    internal bool AnythingWaitingToStage =>
        _textures.AnythingWaiting || _writes.AnythingWaiting || _buffers.AnythingWaiting;

    /// <summary>
    /// Takes a mesh's shape or a surface's per-cell records, whose bytes are to be carried to the GPU,
    /// without taking a lock: the thread that prepared them is never put behind the upload thread or behind
    /// another thread handing work over. Once the handoff is shutting down they are dropped, because nothing
    /// is left to stage them.
    /// </summary>
    internal void Add(BufferUpload stream)
    {
        if (!TakeTheHandoff())
        {
            return;
        }

        try
        {
            _buffers.Add(stream);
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
    internal void Add(Texture texture) => Add(texture, _textures);

    /// <summary>
    /// Takes rows written to a texture that is already on the GPU, on the same terms as a new texture, and
    /// ahead of the textures still arriving for the first time.
    /// </summary>
    internal void AddWrite(Texture texture) => Add(texture, _writes);

    private void Add(Texture texture, UploadHandoff<Texture> waiting)
    {
        if (!TakeTheHandoff())
        {
            return;
        }

        try
        {
            texture.QueuedToUpload();
            waiting.Add(texture);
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
