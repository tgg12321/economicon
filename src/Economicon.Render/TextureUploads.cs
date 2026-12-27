// SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics;
using Economicon.Platform;
using SDL;
using static SDL.SDL3;

namespace Economicon.Render;

/// <summary>
/// Carries textures and meshes to the GPU without the frame paying for them (design section 4.2): a thread of
/// its own copies texture rows or mesh bytes into the GPU's staging memory, and each frame records the copy of at most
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

    // The worker owns the ring tail and the frame owns its head. Publishing the count transfers
    // ownership. A ring slot is always available to the worker because it holds a block of its own.
    private int _stagedNext;
    private readonly Batch _retry;

    // The gate protects the mesh queue and startup/shutdown. The event remembers a returned block
    // even if the worker hasn't begun waiting yet. On every wake the worker checks all blocks.
    private readonly AutoResetEvent _wake = new(false);
    private readonly object _gate = new();
    private readonly Thread? _thread;

    private readonly Queue<MeshVersion> _meshes = new();
    private bool _preferMesh;

    internal int MeshUploadedBytes { get; private set; }

    // Textures handed over and not yet taken, newest first: a thread adding one links it on with a single
    // compare-and-swap and the upload thread takes the whole list with one exchange, so no thread a frame
    // can be put behind ever holds this (Linux's llist, include/linux/llist.h; T1's decision record).
    private Texture? _handedOver;

    // The upload thread's own queue, oldest first, and how many textures it still has to finish staging.
    // Only the upload thread touches the queue; the count is what tells any other thread whether the
    // handoff still has texture work in it.
    private Texture? _waitingHead;
    private Texture? _waitingTail;
    private int _texturesWaiting;
    private int _stagedFirst;
    private int _stagedCount;
    private bool _stopping;
    private bool _disposed;

    // The upload thread's own numbers: whether it has counted what starting it cost, the bytes it has
    // allocated as of its start or the last chunk it finished, and what SDL said when a failure stopped it,
    // which the next frame throws.
    private bool _started;
    private long _allocated;
    private int _threadThatStaged;
    private string? _failure;

    // Only a mesh handed over during a frame still needs the queue lock; the texture handoff takes none.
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
        _retry = new Batch(Blocks);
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

    // Lets a test hold the worker's lock across a whole frame.
    internal object WorkerGate => _gate;

    /// <summary>Whether a test sees a recorded chunk still held away from the upload thread.</summary>
    internal bool HoldsBlock(int slot)
    {
        lock (_gate)
        {
            var batch = _batches[slot];
            return batch.Count > 0 && !_free[batch.Chunks[0].Block];
        }
    }

    internal void Add(MeshVersion version, bool duringFrame)
    {
        if (duringFrame)
        {
            TakeTheGateForAFrame();
        }
        else
        {
            Monitor.Enter(_gate);
        }

        try
        {
            _meshes.Enqueue(version);
        }
        finally
        {
            Monitor.Exit(_gate);
        }

        _wake.Set();
    }

    /// <summary>
    /// Takes a texture whose pixels are to be carried to the GPU, without taking a lock: a frame hands a
    /// texture over here and is never put behind the upload thread or behind another thread adding one.
    /// </summary>
    internal void Add(Texture texture)
    {
        texture.QueuedToUpload();
        Interlocked.Increment(ref _texturesWaiting);

        // The compare-and-swap fails only when another thread handed a texture over in between, and then
        // links this one on in front of that one: the order textures are staged in is the order these
        // swaps succeed in, which the upload thread restores when it takes the list.
        var newest = Volatile.Read(ref _handedOver);
        while (true)
        {
            texture.NextWaitingToUpload = newest;
            var seen = Interlocked.CompareExchange(ref _handedOver, texture, newest);
            if (ReferenceEquals(seen, newest))
            {
                break;
            }

            newest = seen;
        }

        _wake.Set();
    }

    /// <summary>
    /// Waits until a chunk is staged for the next frame, nothing is left to stage, or the upload thread has
    /// stopped, and says false if the time ran out first. Run between frames, when no frame holds a block, it
    /// lets a test tell a thread that is not staging from one the operating system has not run yet: on a busy
    /// machine the second can miss any number of short frames (CI, Linux under the nested gate).
    /// </summary>
    internal bool WaitUntilAChunkIsStaged(TimeSpan timeout, int chunks = 1)
    {
        var started = Stopwatch.GetTimestamp();
        lock (_gate)
        {
            while (_retry.Count == 0 && Volatile.Read(ref _stagedCount) < chunks && (Volatile.Read(ref _texturesWaiting) > 0 || _meshes.Count > 0) && !_stopping)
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

        // Retry the cancelled batch first. It fit this same byte limit and no second recording
        // can be cancelled until these chunks have been taken back.
        var bytes = 0;
        for (var i = 0; i < _retry.Count; i++)
        {
            var chunk = _retry.Chunks[i];
            batch.Chunks[batch.Count++] = chunk;
            bytes += chunk.Bytes;
            _retry.Chunks[i] = default;
        }

        _retry.Count = 0;
        while (Volatile.Read(ref _stagedCount) > 0)
        {
            var chunk = _staged[_stagedFirst];
            var chunkBytes = chunk.Bytes;
            if (chunkBytes > _bytesPerFrame - bytes)
            {
                break;
            }

            batch.Chunks[batch.Count++] = chunk;
            _staged[_stagedFirst] = default;
            bytes += chunkBytes;
            _stagedFirst = (_stagedFirst + 1) % Blocks;
            Interlocked.Decrement(ref _stagedCount);
        }

        MeshUploadedBytes = 0;
        for (var i = 0; i < batch.Count; i++)
        {
            if (batch.Chunks[i].Mesh is not null)
            {
                MeshUploadedBytes += batch.Chunks[i].Bytes;
            }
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

        for (var taken = 0; taken < batch.Count; taken++)
        {
            var chunk = batch.Chunks[taken];
            if (chunk.Mesh is { } mesh)
            {
                mesh.Copied(chunk.Bytes);
            }
            else
            {
                chunk.Texture!.RowsUploaded(chunk.Rows);
            }

            Volatile.Write(ref _free[chunk.Block], true);
        }

        Array.Clear(batch.Chunks, 0, batch.Count);
        batch.Count = 0;
        _wake.Set();
    }

    /// <summary>Keep cancelled rows on the frame thread so only the worker publishes to the ring.</summary>
    internal void FrameCancelled(int slot)
    {
        var batch = _batches[slot];
        if (batch.Count > 0)
        {
            Array.Copy(batch.Chunks, _retry.Chunks, batch.Count);
            _retry.Count = batch.Count;
            Array.Clear(batch.Chunks, 0, batch.Count);
            batch.Count = 0;
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        if (_thread is not null)
        {
            lock (_gate)
            {
                _stopping = true;
                Monitor.PulseAll(_gate);
            }

            _wake.Set();
            _thread.Join();
        }

        _wake.Dispose();

        for (var block = 0; block < Blocks; block++)
        {
            if (_blocks[block] != 0)
            {
                SDL_ReleaseGPUTransferBuffer(_app.Device, (SDL_GPUTransferBuffer*)_blocks[block]);
                _blocks[block] = 0;
            }
        }
    }

    private void TakeTheGateForAFrame()
    {
        if (Monitor.TryEnter(_gate))
        {
            return;
        }

        Interlocked.Increment(ref _framesBlocked);
        Monitor.Enter(_gate);
    }
}
