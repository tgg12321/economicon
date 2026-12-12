// SPDX-License-Identifier: AGPL-3.0-only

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
internal sealed unsafe class TextureUploads : IDisposable
{
    // Two blocks of staging memory: a frame draws from one while the upload thread fills the other, so
    // neither thread waits for the other and the staging memory stays at twice the per-frame limit. A third
    // would buy nothing, because a frame carries at most one block's worth.
    private const int Blocks = 2;

    private readonly App _app;
    private readonly int _bytesPerFrame;

    // The staging blocks as SDL transfer buffers, which C# cannot hold as an array of pointers.
    private readonly nint[] _blocks = new nint[Blocks];
    private readonly bool[] _free = new bool[Blocks];

    // Chunks staged and waiting for a frame, as a ring; and the chunks this frame took, which become the
    // textures' rows once the GPU has run the frame. Both are made once, so a frame allocates nothing.
    private readonly Chunk[] _staged = new Chunk[Blocks];
    private readonly Chunk[] _taken = new Chunk[Blocks];

    // What the two threads share: the ring, the free blocks and the queue of textures waiting to be staged.
    // Held for index work alone, never while pixels are copied or SDL is called, so a frame never waits on
    // the upload thread's own work.
    private readonly object _gate = new();
    private readonly Thread? _thread;

    private Texture? _waitingHead;
    private Texture? _waitingTail;
    private int _stagedFirst;
    private int _stagedCount;
    private int _takenCount;
    private bool _stopping;

    // The upload thread's own numbers: whether it has counted what starting it cost, the bytes it has
    // allocated as of its start or the last chunk it finished, and what SDL said when a failure stopped it,
    // which the next frame throws.
    private bool _started;
    private long _allocated;
    private int _threadThatStaged;
    private string? _failure;

    /// <summary>Creates the staging blocks and starts the thread that fills them.</summary>
    /// <exception cref="PlatformException">SDL could not create a staging block.</exception>
    internal TextureUploads(App app, int bytesPerFrame)
    {
        _app = app;
        _bytesPerFrame = bytesPerFrame;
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

    /// <summary>Takes a texture whose pixels are to be carried to the GPU.</summary>
    internal void Add(Texture texture)
    {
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
            Monitor.Pulse(_gate);
        }
    }

    /// <summary>
    /// Records the copy of as many staged chunks as the per-frame limit allows into the frame's command
    /// buffer, and says how many bytes that was.
    /// </summary>
    /// <exception cref="PlatformException">
    /// SDL could not stage a texture's pixels, or could not begin the frame's copy pass.
    /// </exception>
    internal int UploadedBytesOf(SDL_GPUCommandBuffer* commands)
    {
        if (Volatile.Read(ref _failure) is { } failed)
        {
            throw new PlatformException(failed);
        }

        var bytes = 0;
        lock (_gate)
        {
            while (_stagedCount > 0)
            {
                var chunk = _staged[_stagedFirst];
                var chunkBytes = chunk.Rows * chunk.Texture.BytesPerRow;
                if (bytes + chunkBytes > _bytesPerFrame)
                {
                    break;
                }

                _taken[_takenCount++] = chunk;
                bytes += chunkBytes;
                _stagedFirst = (_stagedFirst + 1) % Blocks;
                _stagedCount--;
            }
        }

        if (_takenCount > 0)
        {
            Record(commands);
        }

        return bytes;
    }

    /// <summary>
    /// Hands the rows the GPU has now copied to their textures and frees the blocks they came in, which is
    /// what lets the upload thread fill them again.
    /// </summary>
    internal void FrameFinished()
    {
        if (_takenCount == 0)
        {
            return;
        }

        lock (_gate)
        {
            for (var taken = 0; taken < _takenCount; taken++)
            {
                var chunk = _taken[taken];
                chunk.Texture.RowsUploaded(chunk.Rows);
                _free[chunk.Block] = true;
            }

            _takenCount = 0;
            Monitor.Pulse(_gate);
        }
    }

    /// <summary>
    /// Gives the chunks of a frame that was thrown away back to the ring, so their rows are carried by the
    /// next frame instead and no texture is left with a gap in it.
    /// </summary>
    internal void FrameCancelled()
    {
        if (_takenCount == 0)
        {
            return;
        }

        lock (_gate)
        {
            // Back at the end of the ring, not where they came from: the upload thread may have staged into
            // the slots they left. A chunk carries the rows it holds, so the order they are recorded in does
            // not matter, and the ring always has room because each chunk still holds its own block.
            for (var taken = 0; taken < _takenCount; taken++)
            {
                _staged[(_stagedFirst + _stagedCount) % Blocks] = _taken[taken];
                _stagedCount++;
            }

            _takenCount = 0;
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

    private void Record(SDL_GPUCommandBuffer* commands)
    {
        var copy = SDL_BeginGPUCopyPass(commands);
        if (copy is null)
        {
            throw GpuCommands.Failure("begin the copy pass for the frame's texture uploads");
        }

        for (var taken = 0; taken < _takenCount; taken++)
        {
            var chunk = _taken[taken];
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

    // The upload thread: one texture's rows into one free block at a time, until the renderer is disposed.
    private void Stage()
    {
        lock (_gate)
        {
            CountWhatThisThreadAllocated();
            _started = true;
            Monitor.PulseAll(_gate);
        }

        while (true)
        {
            Texture texture;
            int block;
            lock (_gate)
            {
                while (!_stopping && (_waitingHead is null || FirstFreeBlock() < 0))
                {
                    Monitor.Wait(_gate);
                }

                if (_stopping)
                {
                    return;
                }

                texture = _waitingHead!;
                block = FirstFreeBlock();
                _free[block] = false;
            }

            if (!TryStage(texture, block))
            {
                return;
            }

            CountWhatThisThreadAllocated();
        }
    }

    // Read where no chunk is in flight on this thread, so an allocation test's two readings differ by what the
    // chunks between them allocated and by nothing else.
    private void CountWhatThisThreadAllocated() =>
        Volatile.Write(ref _allocated, GC.GetAllocatedBytesForCurrentThread());

    private bool TryStage(Texture texture, int block)
    {
        var buffer = (SDL_GPUTransferBuffer*)_blocks[block];
        var rows = Math.Min(texture.RowsLeftToStage, _bytesPerFrame / texture.BytesPerRow);
        var mapped = SDL_MapGPUTransferBuffer(_app.Device, buffer, cycle: false);
        if (mapped == 0)
        {
            Failed($"map a staging block for a {texture.Width} by {texture.Height} texture");
            return false;
        }

        var firstRow = texture.StageNextRows(new Span<byte>((void*)mapped, rows * texture.BytesPerRow), rows);
        Volatile.Write(ref _threadThatStaged, Environment.CurrentManagedThreadId);

        // SDL wants a transfer buffer unmapped before a copy of it is recorded, so this is where the block
        // passes to the frame thread.
        SDL_UnmapGPUTransferBuffer(_app.Device, buffer);

        lock (_gate)
        {
            _staged[(_stagedFirst + _stagedCount) % Blocks] = new Chunk(texture, block, firstRow, rows);
            _stagedCount++;
            if (texture.RowsLeftToStage == 0)
            {
                _waitingHead = texture.TakeTheNextWaitingToUpload();
                if (_waitingHead is null)
                {
                    _waitingTail = null;
                }
            }
        }

        return true;
    }

    // The upload thread cannot throw: an exception on it would take the process down, so what SDL said is
    // left for the next frame to throw on the thread that asked for the texture.
    private void Failed(string action)
    {
        Volatile.Write(ref _failure, GpuCommands.Failure(action).Message);
        lock (_gate)
        {
            _stopping = true;
        }
    }

    // The lowest block nothing is using, or -1 when a frame still holds them all.
    private int FirstFreeBlock()
    {
        for (var block = 0; block < Blocks; block++)
        {
            if (_free[block])
            {
                return block;
            }
        }

        return -1;
    }

    /// <summary>Rows of one texture staged in one block, waiting for a frame to record their copy.</summary>
    private readonly record struct Chunk(Texture Texture, int Block, int FirstRow, int Rows);
}
