// SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics;
using Economicon.Platform;
using SDL;
using static SDL.SDL3;

namespace Economicon.Render;

/// <summary>
/// Carries textures' pixels to the GPU without the frame paying for them (design section 4.2): a thread of
/// its own copies a texture's rows into the GPU's staging memory, and each frame records the copy of at most
/// the per-frame limit of those bytes into its own command buffer
/// (work/m4-render-core/progress.md, T7).
/// </summary>
internal sealed unsafe partial class TextureUploads : IDisposable
{
    // One full block per outstanding submission and one for the upload thread to fill ahead.
    // Small textures can share a frame but each chunk still owns a whole block.
    private int Blocks => _blocks.Length;

    private readonly App _app;
    private readonly int _bytesPerFrame;

    // The staging blocks as SDL transfer buffers, which C# cannot hold as an array of pointers.
    private readonly nint[] _blocks;
    private readonly bool[] _free;

    // Chunks staged and waiting for a frame, as a ring; and the chunks this frame took, which become the
    // textures' rows once the GPU has run the frame. Both are made once, so a frame allocates nothing.
    private readonly Chunk[] _staged;
    private readonly Batch[] _batches;

    // What the two threads share: the ring, the free blocks and the queue of textures waiting to be staged.
    // Held for index work alone, never while pixels are copied or SDL is called, so a frame never waits on
    // the upload thread's own work.
    private readonly object _gate = new();
    private readonly Thread? _thread;

    private Texture? _waitingHead;
    private Texture? _waitingTail;
    private int _stagedFirst;
    private int _stagedCount;
    private bool _stopping;

    // The upload thread's own numbers: whether it has counted what starting it cost, the bytes it has
    // allocated as of its start or the last chunk it finished, and what SDL said when a failure stopped it,
    // which the next frame throws.
    private bool _started;
    private long _allocated;
    private int _threadThatStaged;
    private string? _failure;

    // The times a frame found the handoff gate held by another thread. No load work happens under the gate
    // (a file is read, decoded and copied into staging outside it), so a frame blocked here never waits for
    // a load (design doc, section 4.2); the count is reported as evidence of how often it collides at all.
    private long _framesBlocked;

    /// <summary>Creates the staging blocks and starts the thread that fills them.</summary>
    /// <exception cref="PlatformException">SDL could not create a staging block.</exception>
    internal TextureUploads(App app, int bytesPerFrame, int depth)
    {
        _app = app;
        _bytesPerFrame = bytesPerFrame;
        _blocks = new nint[depth + 1];
        _free = new bool[Blocks];
        _staged = new Chunk[Blocks];
        _batches = new Batch[depth];
        for (var slot = 0; slot < depth; slot++)
        {
            _batches[slot] = new Batch(Blocks);
        }

        for (var block = 0; block < Blocks; block++)
        {
            var staging = new SDL_GPUTransferBufferCreateInfo
            {
                usage = SDL_GPUTransferBufferUsage.SDL_GPU_TRANSFERBUFFERUSAGE_UPLOAD,
                size = (uint)bytesPerFrame,
            };
            var created = SDL_CreateGPUTransferBuffer(app.Device, &staging);
            if (created is null)
            {
                Dispose();
                throw GpuCommands.Failure($"create a texture staging block of {bytesPerFrame} bytes");
            }

            _blocks[block] = (nint)created;
            _free[block] = true;
        }

        _thread = new Thread(Stage)
        {
            IsBackground = true,
            Name = "economicon:texture-uploads",
        };
        _thread.Start();

        // Starting a thread allocates on it, once (200 bytes on Windows). Until the thread has
        // counted that, its count reads 0, and an allocation test whose frames began before the thread got
        // round to it would charge the start to the frames it measured (CI, after adversary round 2). Waiting
        // here costs the renderer's creation a thread start, and no frame anything.
        lock (_gate)
        {
            while (!_started)
            {
                Monitor.Wait(_gate);
            }
        }
    }

    /// <summary>
    /// The bytes the upload thread had allocated when it started, or later when it last finished copying a
    /// texture's rows, so an allocation test counts its bytes beside the frame thread's
    /// (<c>Economicon.Testing.Allocation.MeasureEveryThread</c>). It only ever rises, so a reading taken
    /// between two frames can never be too high.
    /// </summary>
    internal long AllocatedOnTheUploadThread => Volatile.Read(ref _allocated);

    /// <summary>
    /// The managed id of the thread that last copied a texture's pixels into staging memory, which a test
    /// compares with its own to show that no frame paid for the copy.
    /// </summary>
    internal int ThreadThatStagedTheLastTexture => Volatile.Read(ref _threadThatStaged);

    /// <summary>The times a frame found the handoff gate held and waited for the index work under it.</summary>
    internal long TimesAFrameBlockedOnTheHandoff => Volatile.Read(ref _framesBlocked);

    /// <summary>Whether a test sees a recorded chunk still held away from the upload thread.</summary>
    internal bool HoldsBlock(int slot)
    {
        lock (_gate)
        {
            var batch = _batches[slot];
            return batch.Count > 0 && !_free[batch.Chunks[0].Block];
        }
    }

    /// <summary>Takes a texture whose pixels are to be carried to the GPU.</summary>
    internal void Add(Texture texture)
    {
        texture.QueuedToUpload();
        lock (_gate)
        {
            if (_waitingTail is null)
            {
                _waitingHead = texture;
            }
            else
            {
                _waitingTail.NextWaitingToUpload = texture;
            }

            _waitingTail = texture;

            // All, because a test may be waiting on the gate beside the upload thread
            // (WaitUntilAChunkIsStaged), and a single pulse could wake the test instead of the thread.
            Monitor.PulseAll(_gate);
        }
    }

    /// <summary>
    /// Waits until a chunk is staged for the next frame, nothing is left to stage, or the upload thread has
    /// stopped, and says false if the time ran out first. Run between frames, when no frame holds a block, it
    /// lets a test tell a thread that is not staging from one the operating system has not run yet: on a busy
    /// machine the second can miss any number of short frames (CI, Linux under the nested gate).
    /// </summary>
    internal bool WaitUntilAChunkIsStaged(TimeSpan timeout)
    {
        var started = Stopwatch.GetTimestamp();
        lock (_gate)
        {
            while (_stagedCount == 0 && _waitingHead is not null && !_stopping)
            {
                var left = timeout - Stopwatch.GetElapsedTime(started);
                if (left <= TimeSpan.Zero)
                {
                    return false;
                }

                Monitor.Wait(_gate, left);
            }

            return true;
        }
    }

    /// <summary>
    /// Records the copy of as many staged chunks as the per-frame limit allows into the frame's command
    /// buffer, and says how many bytes that was.
    /// </summary>
    /// <exception cref="PlatformException">
    /// SDL could not stage a texture's pixels, or could not begin the frame's copy pass.
    /// </exception>
    internal int UploadedBytesOf(SDL_GPUCommandBuffer* commands, int slot)
    {
        var batch = _batches[slot];
        if (Volatile.Read(ref _failure) is { } failed)
        {
            throw new PlatformException(failed);
        }

        var bytes = 0;
        TakeTheGateForAFrame();
        try
        {
            while (_stagedCount > 0)
            {
                var chunk = _staged[_stagedFirst];
                var chunkBytes = chunk.Rows * chunk.Texture.BytesPerRow;
                if (chunkBytes > _bytesPerFrame - bytes)
                {
                    break;
                }

                batch.Chunks[batch.Count++] = chunk;
                _staged[_stagedFirst] = default;
                bytes += chunkBytes;
                _stagedFirst = (_stagedFirst + 1) % Blocks;
                _stagedCount--;
            }
        }
        finally
        {
            Monitor.Exit(_gate);
        }

        if (batch.Count > 0)
        {
            Record(commands, batch);
        }

        return bytes;
    }

    /// <summary>
    /// Hands the rows the GPU has now copied to their textures and frees the blocks they came in, which is
    /// what lets the upload thread fill them again.
    /// </summary>
    internal void FrameFinished(int slot)
    {
        var batch = _batches[slot];
        if (batch.Count == 0)
        {
            return;
        }

        TakeTheGateForAFrame();
        try
        {
            for (var taken = 0; taken < batch.Count; taken++)
            {
                var chunk = batch.Chunks[taken];
                chunk.Texture.RowsUploaded(chunk.Rows);
                _free[chunk.Block] = true;
            }

            Array.Clear(batch.Chunks, 0, batch.Count);
            batch.Count = 0;
            Monitor.Pulse(_gate);
        }
        finally
        {
            Monitor.Exit(_gate);
        }
    }

    /// <summary>
    /// Gives the chunks of a frame that was thrown away back to the ring, so their rows are carried by the
    /// next frame instead and no texture is left with a gap in it.
    /// </summary>
    internal void FrameCancelled(int slot)
    {
        var batch = _batches[slot];
        if (batch.Count == 0)
        {
            return;
        }

        TakeTheGateForAFrame();
        try
        {
            // Back at the end of the ring, not where they came from: the upload thread may have staged into
            // the slots they left. A chunk carries the rows it holds, so the order they are recorded in does
            // not matter, and the ring always has room because each chunk still holds its own block.
            for (var taken = 0; taken < batch.Count; taken++)
            {
                _staged[(_stagedFirst + _stagedCount) % Blocks] = batch.Chunks[taken];
                _stagedCount++;
            }

            Array.Clear(batch.Chunks, 0, batch.Count);
            batch.Count = 0;
        }
        finally
        {
            Monitor.Exit(_gate);
        }
    }

    public void Dispose()
    {
        if (_thread is not null)
        {
            lock (_gate)
            {
                _stopping = true;
                Monitor.PulseAll(_gate);
            }

            _thread.Join();
        }

        for (var block = 0; block < Blocks; block++)
        {
            if (_blocks[block] != 0)
            {
                SDL_ReleaseGPUTransferBuffer(_app.Device, (SDL_GPUTransferBuffer*)_blocks[block]);
                _blocks[block] = 0;
            }
        }
    }

    // Takes the queue for a frame and counts the times it was already held. The gate is only ever held for
    // index work, never while pixels are copied or a file is read, so a frame that waits here waits for
    // nanoseconds and never for a load; TryEnter on a free lock is the same compare-and-swap Enter is, so
    // counting costs an uncontended frame nothing.
    private void TakeTheGateForAFrame()
    {
        if (Monitor.TryEnter(_gate))
        {
            return;
        }

        Interlocked.Increment(ref _framesBlocked);
        Monitor.Enter(_gate);
    }

    private void Record(SDL_GPUCommandBuffer* commands, Batch batch)
    {
        var copy = SDL_BeginGPUCopyPass(commands);
        if (copy is null)
        {
            throw GpuCommands.Failure("begin the copy pass for the frame's texture uploads");
        }

        for (var taken = 0; taken < batch.Count; taken++)
        {
            var chunk = batch.Chunks[taken];
            var source = new SDL_GPUTextureTransferInfo
            {
                transfer_buffer = (SDL_GPUTransferBuffer*)_blocks[chunk.Block],
            };
            var destination = new SDL_GPUTextureRegion
            {
                texture = chunk.Texture.Handle,
                y = (uint)chunk.FirstRow,
                w = (uint)chunk.Texture.Width,
                h = (uint)chunk.Rows,
                d = 1,
            };

            // A block holds one chunk, from its first byte, so the offset SDL's Direct3D 12 backend wants
            // aligned is always 0 and no realignment copy is made for it (progress.md, T7).
            SDL_UploadToGPUTexture(copy, &source, &destination, cycle: false);
        }

        SDL_EndGPUCopyPass(copy);
    }

    // Only the frame thread touches a batch. Its slot stays reserved from recording through
    // cancellation or fence retirement, even if other submissions finish in the meantime.
    private sealed class Batch(int capacity)
    {
        internal Chunk[] Chunks { get; } = new Chunk[capacity];

        internal int Count { get; set; }
    }

    /// <summary>Rows of one texture staged in one block, waiting for a frame to record their copy.</summary>
    private readonly record struct Chunk(Texture Texture, int Block, int FirstRow, int Rows);
}
