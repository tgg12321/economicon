// SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics;
using Mercator.Platform;
using SDL;
using static SDL.SDL3;

namespace Mercator.Render;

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

    // The gate protects the staged ring's pulses and startup/shutdown. The event remembers a returned block
    // even if the worker hasn't begun waiting yet. On every wake the worker checks all blocks.
    private readonly AutoResetEvent _wake = new(false);
    private readonly object _gate = new();
    private readonly Thread? _thread;

    // Which kind gets the next free block when both are waiting. The upload thread's own, read and written
    // only there, so neither kind can take every block in a row.
    private bool _preferABuffer;

    // The same between a texture written to and one arriving for the first time.
    private bool _preferAnArrival;

    internal int MeshUploadedBytes { get; private set; }

    internal int CellRecordBytesUploaded { get; private set; }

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

    // The textures carried to the GPU by a thread that was not the one running frames, and which thread that
    // is. A frame waits nowhere in this handoff since T1 and T2, so a count of its waits could only ever be
    // zero; this is what a scenario reads in its place, and it stays behind the textures that reached the GPU
    // if ever a frame copies one itself (work/frame-handoff/goal.md, T6).
    private int _frameThread;
    private long _carriedOffTheFrameThread;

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
            Name = "mercator:texture-uploads",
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
    /// (<c>Mercator.Testing.Allocation.MeasureEveryThread</c>). It only ever rises, so a reading taken
    /// between two frames can never be too high.
    /// </summary>
    internal long AllocatedOnTheUploadThread => Volatile.Read(ref _allocated);

    /// <summary>
    /// The managed id of the thread that last copied a texture's pixels into staging memory, which a test
    /// compares with its own to show that no frame paid for the copy.
    /// </summary>
    internal int ThreadThatStagedTheLastTexture => Volatile.Read(ref _threadThatStaged);

    /// <summary>
    /// How many textures this handoff carried to the GPU on a thread other than the one running frames.
    /// </summary>
    internal long TexturesCarriedOffTheFrameThread => Volatile.Read(ref _carriedOffTheFrameThread);

    /// <summary>Tells the handoff which thread is running frames, as each frame begins.</summary>
    internal void FramesRunOn(int thread) => Volatile.Write(ref _frameThread, thread);

    /// <summary>
    /// The managed id of the thread running frames, which whatever was told to stay off it compares its own
    /// thread with (<see cref="CellRecords.RecordsCheckedOnTheFrameThread"/>).
    /// </summary>
    internal int FrameThread => Volatile.Read(ref _frameThread);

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
            while (_retry.Count == 0 && Volatile.Read(ref _stagedCount) < chunks && AnythingWaitingToStage && !_stopping)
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

    /// <summary>Whether anything is still to stage, staged or in a copy of a frame not seen finished.</summary>
    internal bool HoldsAnything
    {
        get
        {
            lock (_gate)
            {
                if (AnythingWaitingToStage || _stagedCount > 0 || _retry.Count > 0)
                {
                    return true;
                }

                foreach (var batch in _batches)
                {
                    if (batch.Count > 0)
                    {
                        return true;
                    }
                }

                return false;
            }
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

        CountTheBufferBytes(batch);
        if (batch.Count > 0)
        {
            Record(commands, batch);
        }

        return bytes;
    }

    // What of this frame's bytes were a mesh's own shape and what were per-cell records, which the frame
    // report keeps apart: the goal keeps the shape still while the records change (goal.md, Approach).
    private void CountTheBufferBytes(Batch batch)
    {
        MeshUploadedBytes = 0;
        CellRecordBytesUploaded = 0;
        for (var i = 0; i < batch.Count; i++)
        {
            if (batch.Chunks[i].Stream is { } stream)
            {
                if (stream.CarriesGeometry)
                {
                    MeshUploadedBytes += batch.Chunks[i].Bytes;
                }
                else
                {
                    CellRecordBytesUploaded += batch.Chunks[i].Bytes;
                }
            }
        }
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
            if (chunk.Stream is { } stream)
            {
                stream.Copied(chunk.Bytes);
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
        lock (_gate)
        {
            Volatile.Write(ref _stopping, true);
            Monitor.PulseAll(_gate);
        }

        // Every thread that read the flag as false before it was written is already inside a hand-over and
        // about to set the wake-up event, so the event cannot be freed until they are all out.
        //
        // The fence pairs the store of the flag with the read of the count below. A thread handing work over
        // does the mirror image - it raises the count with an interlocked increment and then reads the flag -
        // and without a full fence on this side too, a processor with a weaker memory model than x64 (the
        // engine targets ARM64 as well) may let this read of the count run before the store of the flag is
        // visible, so a hand-over neither side sees would set the event after it has been freed.
        Interlocked.MemoryBarrier();
        var spin = new SpinWait();
        while (Volatile.Read(ref _handingOver) > 0)
        {
            spin.SpinOnce();
        }

        if (_thread is not null)
        {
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
}
